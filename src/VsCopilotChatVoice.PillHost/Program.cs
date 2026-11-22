#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using VsCopilotChatVoice.Pill;

namespace VsCopilotChatVoice.PillHost;

// External pill host process: never loaded into devenv.exe and never bundled into the VSIX. It reads the line protocol of
// PillHostProtocol from standard input, draws the pill through PillWindow on its single STA dispatcher, and exits (hiding
// the pill first) when input ends, on `quit`, or on any failure. Exit codes: 0 normal, 2 the controller faulted, 3 an
// unhandled error, 4 a refused argument.
//
// Until a measurer for the real chat prompt textbox exists the host has no anchor, so the pill stays hidden. For gated
// manual checks, `--test-anchor <left,top,right,bottom>` supplies a fixed textbox rectangle in device pixels; it is refused
// unless VSCOPILOTCHATVOICE_PILL_UI=1 is set, so the pill cannot be painted by accident.
internal static class Program
{
    private const double LevelFloor = 0;

    [STAThread]
    private static int Main(string[] args)
    {
        PillChatMeasurement? fixedAnchor = null;
        if (args.Length != 0)
        {
            if (args.Length != 2 || args[0] != "--test-anchor" || Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_PILL_UI") != "1") return 4;
            fixedAnchor = ParseAnchor(args[1]);
            if (fixedAnchor == null) return 4;
        }

        int exitCode = 0;
        PillWindow? window = null;
        try
        {
            window = new PillWindow();
            double level = LevelFloor;
            Stopwatch clock = Stopwatch.StartNew();
            PillAppearanceResult appearance = PillAppearance.Resolve(null, PillAppearance.DefaultOpacity, SystemParameters.HighContrast);
            PillHostController controller = new PillHostController(window,
                () => PillAnchorMapper.ToPlacementInput(fixedAnchor),
                () => Volatile.Read(ref level),
                appearance, PillWindow.WidthDipFor, PillWindow.PillHeightDip);

            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            void Finish(int code)
            {
                if (exitCode == 0) exitCode = code;
                controller.Shutdown();
                dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
            }

            dispatcher.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                Finish(3);
            };

            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = TimeSpan.FromMilliseconds(PillLevelPoller.DefaultIntervalMilliseconds) };
            timer.Tick += (_, _) =>
            {
                controller.Tick(clock.ElapsedMilliseconds);
                if (controller.Faulted) Finish(2);
            };
            timer.Start();

            Thread reader = new Thread(() =>
            {
                try
                {
                    string? line;
                    while ((line = ReadBoundedLine(Console.In)) != null)
                    {
                        string current = line;
                        dispatcher.BeginInvoke(new Action(() =>
                        {
                            if (!PillHostProtocol.TryParse(current, out PillHostCommand command)) return;
                            bool running = PillHostProtocol.Dispatch(controller, command, clock.ElapsedMilliseconds, v => Volatile.Write(ref level, v), () => SystemParameters.HighContrast);
                            if (!running) Finish(0);
                            else if (controller.Faulted) Finish(2);
                        }));
                    }
                }
                catch (Exception)
                {
                }
                // Input ended (the parent is gone or closed the pipe): hide and exit rather than linger on screen.
                dispatcher.BeginInvoke(new Action(() => Finish(0)));
            })
            { IsBackground = true, Name = "PillHostInput" };
            reader.Start();

            Dispatcher.Run();
            timer.Stop();
        }
        catch (Exception)
        {
            exitCode = exitCode == 0 ? 3 : exitCode;
        }
        finally
        {
            try { window?.HidePill(); } catch (Exception) { }
            try { window?.Close(); } catch (Exception) { }
        }
        return exitCode;
    }

    // Reads one line, discarding anything beyond the protocol limit so a hostile writer cannot grow memory; an over-long
    // line is returned truncated plus a marker character and is therefore refused by the parser.
    private static string? ReadBoundedLine(TextReader reader)
    {
        var text = new System.Text.StringBuilder();
        bool any = false;
        int next;
        while ((next = reader.Read()) >= 0)
        {
            any = true;
            char c = (char)next;
            if (c == '\n') return Trim(text);
            if (text.Length <= PillHostProtocol.MaximumLineLength) text.Append(c);
        }
        return any ? Trim(text) : null;
    }

    private static string Trim(System.Text.StringBuilder text) =>
        text.Length > 0 && text[text.Length - 1] == '\r' ? text.ToString(0, text.Length - 1) : text.ToString();

    private static PillChatMeasurement? ParseAnchor(string text)
    {
        string[] parts = text.Split(',');
        if (parts.Length != 4) return null;
        int[] v = new int[4];
        for (int i = 0; i < 4; i++)
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture, out v[i])) return null;
        PillRect textbox = new PillRect(v[0], v[1], v[2], v[3]);
        if (!textbox.IsValid) return null;
        // A fixed test anchor: the whole rectangle is treated as visible, the draft as empty and the controls row as the bottom edge.
        PillRect area = new PillRect(int.MinValue / 2, int.MinValue / 2, int.MaxValue / 2, int.MaxValue / 2);
        return new PillChatMeasurement
        {
            TextboxBounds = textbox,
            DraftKnown = true,
            OwnerBounds = area,
            MonitorWorkArea = area,
            DpiScale = 1.0,
        };
    }
}
