#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.Settings;

namespace VsCopilotChatVoice.PillHost;

// External pill host process: never loaded into devenv.exe and never bundled into the VSIX. It reads the line protocol of
// PillHostProtocol from standard input, draws the pill through PillWindow on its single STA dispatcher, and exits (hiding
// the pill first) when input ends, on `quit`, or on any failure. Exit codes: 0 normal, 2 the controller faulted, 3 an
// unhandled error, 4 a refused argument.
//
// Without an anchor the host has nothing to attach to, so the pill stays hidden. Three modes, all refused with exit code 4
// when malformed:
//   --measure-once <hwnd>       read-only: prints the measured prompt textbox geometry and the placement result as numbers
//                               and exits (no window is created, nothing is painted, no text is printed).
//   --chat-hwnd <hwnd>          follows the prompt textbox of that Visual Studio window (read-only UI Automation on a
//                               background thread; the pill hides when the textbox is missing, clipped, covered or stale).
//   --test-anchor <l,t,r,b>     a fixed textbox rectangle in device pixels.
// The last two may be followed by `--solution <path>`; they then also follow the saved pill colour/transparency (global, plus
// that solution) read-only once a second, and apply them as `style` commands.
// The last two paint on screen and are refused unless VSCOPILOTCHATVOICE_PILL_UI=1 is set, so the pill cannot be painted by
// accident. <hwnd> is hexadecimal (0x optional) and must be a devenv.exe window. Optional trailing --capture-lifecycle
// on --chat-hwnd skips draft/text-pattern reads, places above the textbox and shows a non-inserting completion notice.
internal static class Program
{
    private const double LevelFloor = 0;
    private const int MeasureIntervalMilliseconds = 250;
    // A pre-warmed host with nothing to show only needs the geometry to stay inside the measurement cache's maximum age.
    private const int IdleMeasureIntervalMilliseconds = 1000;
    private const int SettingsIntervalMilliseconds = 1000;
    private const int HighContrastIntervalMilliseconds = 500;
    private static bool measuring = true;
    private static int pillShown;
    // 1 while a recording, transcription or insertion is in progress. The chat measurements come from slow UI Automation reads (seconds
    // on a busy machine). A measurement is trusted for 10 s, and while an operation is active the last good one is trusted for 30 s,
    // so a slow or failed read does not make the pill appear late or disappear in the middle of a recording.
    private static int operationActive;
    private const long FreshMeasurementMilliseconds = 10_000;
    private const long RecentWhileActiveMilliseconds = 30_000;
    private static readonly AutoResetEvent MeasureWake = new AutoResetEvent(false);

    [STAThread]
    private static int Main(string[] args)
    {
        PillChatMeasurement? fixedAnchor = null;
        IntPtr chatWindow = IntPtr.Zero;
        string? solutionPath = null;
        bool captureLifecycle = args.Length > 0 && args[args.Length - 1] == "--capture-lifecycle";
        if (captureLifecycle)
        {
            Array.Resize(ref args, args.Length - 1);
            if (args.Length < 2 || args[0] != "--chat-hwnd") return 4;
        }
        if (args.Length != 0)
        {
            if (args.Length == 2 && args[0] == "--measure-once") return MeasureOnce(args[1]);
            // Optional trailing `--solution <path>` adds that solution's saved settings (the pill look follows them).
            if (args.Length == 4 && args[2] == "--solution")
            {
                solutionPath = args[3];
                try { SettingsIdentity.SolutionKey(solutionPath); }
                catch (ArgumentException) { return 4; }
            }
            else if (args.Length != 2) return 4;
            if (Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_PILL_UI") != "1") return 4;
            if (args[0] == "--test-anchor")
            {
                fixedAnchor = ParseAnchor(args[1]);
                if (fixedAnchor == null) return 4;
            }
            else if (args[0] == "--chat-hwnd")
            {
                if (!TryParseChatWindow(args[1], out chatWindow)) return 4;
            }
            else return 4;
        }

        int exitCode = 0;
        PillWindow? window = null;
        try
        {
            window = new PillWindow();
            double level = LevelFloor;
            Stopwatch clock = Stopwatch.StartNew();
            PillAppearanceResult appearance = PillAppearance.Resolve(null, PillAppearance.DefaultOpacity, SystemHighContrast());
            PillMeasurementCache measurements = new PillMeasurementCache();
            // Set once the chat reader exists (anchored to a window); without one there is nothing to be covered against.
            PillChatReader? coverReader = null;
            string lastCoverLogged = "";
            PillHostController controller = new PillHostController(window,
                () => PillAnchorMapper.ToPlacementInput(fixedAnchor ?? measurements.GetOrRecent(clock.ElapsedMilliseconds, FreshMeasurementMilliseconds,
                    Volatile.Read(ref operationActive) != 0 ? RecentWhileActiveMilliseconds : FreshMeasurementMilliseconds)),
                () => Volatile.Read(ref level),
                appearance, PillWindow.WidthDipFor, PillWindow.PillHeightDip,
                boundsCovered: rect =>
                {
                    bool covered = coverReader != null && coverReader.IsRectCovered(rect);
                    string detail = covered ? coverReader!.LastCover : "";
                    if (detail != lastCoverLogged)
                    {
                        lastCoverLogged = detail;
                        if (covered) { try { Console.Error.WriteLine("Pill host: covered by " + detail + "."); } catch (Exception) { } }
                    }
                    return covered;
                },
                previewWidthDip: PillWindow.MessageWidthDip, previewHeightDip: PillWindow.PreviewHeightDip,
                trace: message => { try { Console.Error.WriteLine("Pill host: " + message + "."); } catch (Exception) { } });

            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            bool controllerStyle = false;
            void Finish(int code)
            {
                if (exitCode == 0) exitCode = code;
                Volatile.Write(ref measuring, false);
                controller.Shutdown();
                dispatcher.BeginInvokeShutdown(DispatcherPriority.Send);
            }

            dispatcher.UnhandledException += (_, e) =>
            {
                e.Handled = true;
                Finish(3);
            };

            DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = TimeSpan.FromMilliseconds(PillLevelPoller.DefaultIntervalMilliseconds) };
            long nextHighContrastCheck = 0;
            timer.Tick += (_, _) =>
            {
                long now = clock.ElapsedMilliseconds;
                // High Contrast can be switched while the pill is up: re-resolve the look (system colours win) without a command.
                if (now >= nextHighContrastCheck)
                {
                    nextHighContrastCheck = now + HighContrastIntervalMilliseconds;
                    controller.SetHighContrast(SystemHighContrast());
                }
                controller.Tick(now);
                Volatile.Write(ref pillShown, controller.Current.IsVisible ? 1 : 0);
                Volatile.Write(ref operationActive, controller.Current.IsActive ? 1 : 0);
                if (controller.Faulted) Finish(2);
            };
            timer.Start();

            Thread reader = new Thread(() =>
            {
                int inputExit = ReadInput(Console.In, current =>
                {
                    dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!PillHostProtocol.TryParse(current, out PillHostCommand command)) return;
                        if (captureLifecycle && command.Kind == PillHostCommandKind.Style) controllerStyle = true;
                        bool running = PillHostProtocol.Dispatch(controller, command, clock.ElapsedMilliseconds, v => Volatile.Write(ref level, v), SystemHighContrast, captureLifecycle);
                        if (controller.Current.IsVisible)
                        {
                            Volatile.Write(ref pillShown, 1);
                            Volatile.Write(ref operationActive, controller.Current.IsActive ? 1 : 0);
                            MeasureWake.Set();
                        }
                        if (!running) Finish(0);
                        else if (controller.Faulted) Finish(2);
                    }));
                });
                // Input ended (the parent is gone or closed the pipe): hide and exit rather than linger on screen.
                dispatcher.BeginInvoke(new Action(() => Finish(inputExit)));
            })
            { IsBackground = true, Name = "PillHostInput" };
            reader.Start();

            // Anchored modes follow the saved pill colour/transparency (global, plus the solution when given). Read-only: the
            // store is only peeked, never locked or written. Unreadable or invalid settings keep the current look.
            if (args.Length != 0)
            {
                ScopedSettingsStore store = new ScopedSettingsStore(ScopedSettingsStore.DefaultRoot, ScopedSettingsStore.DefaultLegacyPath);
                PillStyleWatcher styles = new PillStyleWatcher(store.PeekGlobal, solutionPath == null ? null : () => store.PeekSolution(solutionPath));
                Thread settings = new Thread(() =>
                {
                    while (Volatile.Read(ref measuring))
                    {
                        if (styles.TryPoll(out string styleLine))
                            dispatcher.BeginInvoke(new Action(() =>
                            {
                                // The owning VS resolves all scopes, including temporary Window overrides. Its style wins over disk polling.
                                if (controllerStyle) return;
                                if (!PillHostProtocol.TryParse(styleLine, out PillHostCommand command)) return;
                                PillHostProtocol.Dispatch(controller, command, clock.ElapsedMilliseconds, null, SystemHighContrast);
                                if (controller.Faulted) Finish(2);
                            }));
                        Thread.Sleep(SettingsIntervalMilliseconds);
                    }
                })
                { IsBackground = true, Name = "PillHostSettings" };
                settings.Start();
            }

            if (chatWindow != IntPtr.Zero)
            {
                PillChatReader chat = new PillChatReader(chatWindow, Process.GetCurrentProcess().Id, captureLifecycle);
                coverReader = chat;
                PillChatPoller poller = new PillChatPoller(chat.Read, measurements);
                long lastSlowNote = -5000;
                Thread measurer = new Thread(() =>
                {
                    while (Volatile.Read(ref measuring))
                    {
                        long readStarted = clock.ElapsedMilliseconds;
                        bool changed = poller.Poll(readStarted);
                        long readMilliseconds = clock.ElapsedMilliseconds - readStarted;
                        // Slow reads of the chat are what made the pill appear late or vanish; say so (rate-limited, durations only).
                        if (readMilliseconds >= 1500 && readStarted - lastSlowNote >= 5000)
                        {
                            lastSlowNote = readStarted;
                            try { Console.Error.WriteLine("Pill host: slow chat read ms=" + readMilliseconds + "."); } catch (Exception) { }
                        }
                        if (chat.WindowGone)
                        {
                            dispatcher.BeginInvoke(new Action(() => Finish(0)));
                            return;
                        }
                        // Scroll, move, resize, minimize, DPI change or covering: redraw (or hide) at the new place.
                        if (changed)
                            dispatcher.BeginInvoke(new Action(() =>
                            {
                                controller.Refresh();
                                if (controller.Faulted) Finish(2);
                            }));
                        // Idle (nothing shown) polls slowly; a command that shows the pill wakes it for fresh geometry.
                        MeasureWake.WaitOne(Volatile.Read(ref pillShown) != 0 ? MeasureIntervalMilliseconds : IdleMeasureIntervalMilliseconds);
                    }
                })
                { IsBackground = true, Name = "PillHostMeasurer" };
                measurer.SetApartmentState(ApartmentState.MTA);
                measurer.Start();
            }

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

    [StructLayout(LayoutKind.Sequential)]
    private struct HighContrastInfo { public uint Size; public uint Flags; public IntPtr DefaultScheme; }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SystemParametersInfo(uint action, uint size, ref HighContrastInfo info, uint winIni);

    private static readonly IntPtr SchemeBuffer = Marshal.AllocHGlobal(1024);

    // Read straight from the system each time (not the cached WPF value) so a runtime switch is seen; falls back to WPF if the call fails.
    private static bool SystemHighContrast()
    {
        HighContrastInfo info = new HighContrastInfo { Size = (uint)Marshal.SizeOf(typeof(HighContrastInfo)), DefaultScheme = SchemeBuffer };
        return SystemParametersInfo(0x42, info.Size, ref info, 0) ? (info.Flags & 1) != 0 : SystemParameters.HighContrast;
    }

    // Reads one line, discarding anything beyond the protocol limit so a hostile writer cannot grow memory; an over-long
    // line is returned truncated plus a marker character and is therefore refused by the parser.
    internal static int ReadInput(TextReader reader, Action<string> dispatch)
    {
        try
        {
            string? line;
            while ((line = ReadBoundedLine(reader)) != null) dispatch(line);
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("The pill input failed: " + error.GetType().Name + ".");
            return 3;
        }
    }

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
            if (text.Length <= PillHostProtocol.MaximumInputLineLength) text.Append(c);
        }
        return any ? Trim(text) : null;
    }

    private static string Trim(System.Text.StringBuilder text) =>
        text.Length > 0 && text[text.Length - 1] == '\r' ? text.ToString(0, text.Length - 1) : text.ToString();

    private static bool TryParseChatWindow(string text, out IntPtr window) => PillChatReader.TryParseDevenvWindow(text, out window);

    // Read-only check of the real measurer: prints geometry, flags and the placement of the compact Listening pill as numbers
    // and words only (never draft or chat text), then exits. Exit codes: 0 measured, 4 refused argument, 6 not measurable.
    private static int MeasureOnce(string windowText)
    {
        if (!TryParseChatWindow(windowText, out IntPtr window)) return 4;
        PillChatReader reader = new PillChatReader(window, Process.GetCurrentProcess().Id);
        PillChatReading? reading = reader.Read();
        PillChatMeasurement? measurement = PillChatMeasure.Build(reading);
        if (reading == null || measurement == null || !measurement.TextboxBounds.HasValue)
        {
            Console.WriteLine("Unmeasured" + (reader.WindowGone ? " WindowGone" : ""));
            return 6;
        }
        PillRect t = measurement.TextboxBounds.Value;
        Console.WriteLine("Textbox=" + t.Left + "," + t.Top + "," + t.Right + "," + t.Bottom);
        Console.WriteLine("Draft=" + reading.Draft + " DraftKnown=" + measurement.DraftKnown + " DraftBottom=" + (measurement.DraftBottom.HasValue ? measurement.DraftBottom.Value.ToString() : "none") + " Lines=" + reading.DraftLines.Count);
        Console.WriteLine("Owner=" + measurement.OwnerBounds.Left + "," + measurement.OwnerBounds.Top + "," + measurement.OwnerBounds.Right + "," + measurement.OwnerBounds.Bottom);
        Console.WriteLine("WorkArea=" + measurement.MonitorWorkArea.Left + "," + measurement.MonitorWorkArea.Top + "," + measurement.MonitorWorkArea.Right + "," + measurement.MonitorWorkArea.Bottom);
        Console.WriteLine("DpiScale=" + measurement.DpiScale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + " Minimized=" + measurement.OwnerMinimized + " Covered=" + measurement.CoveredByAnotherWindow);
        PillPlacementInput? input = PillAnchorMapper.ToPlacementInput(measurement);
        if (input == null) return 6;
        input.PillWidthDip = PillWindow.WidthDipFor(PillState.Listening);
        input.PillHeightDip = PillWindow.PillHeightDip;
        PillPlacementResult placement = PillPlacement.Compute(input);
        Console.WriteLine("ListeningPill=" + (placement.Visible ? "Visible " + placement.Bounds.Left + "," + placement.Bounds.Top + "," + placement.Bounds.Right + "," + placement.Bounds.Bottom : "Hidden " + placement.Reason));
        return 0;
    }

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
