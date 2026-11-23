using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using VsCopilotChatVoice.Pill;

// Exercises the pill content and window adapter. The default probe never shows a window, uses the microphone or reads settings:
// it creates the native window handle only to inspect its styles. The visible probe draws the pill briefly and needs explicit
// approval (VSCOPILOTCHATVOICE_PILL_UI=1).
internal static class PillWindowRegressionTests
{
    private static int assertions;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hwnd, out NativeRect rect);

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Rejects<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { assertions++; return; }
        throw new InvalidOperationException(message);
    }

    private static PillPresentation Presentation(Action<PillModel, Guid> shape)
    {
        PillModel model = new PillModel();
        Guid id = Guid.NewGuid();
        shape(model, id);
        return model.Current;
    }

    private static void Messages()
    {
        Check(PillMessages.For(new PillModel().Current).Primary.Length == 0, "Hidden has no text");
        Rejects<ArgumentNullException>(() => PillMessages.For(null), "A null presentation is refused");

        var all = new List<PillPresentation>
        {
            Presentation((m, id) => m.Start(id, PillHint.None, 0)),
            Presentation((m, id) => { m.Start(id, PillHint.ReleaseToStop, 0); m.Ready(id); }),
            Presentation((m, id) => { m.Start(id, PillHint.PressToStop, 0); m.Ready(id); }),
            Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Ready(id); }),
            Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Ready(id); m.Transcribing(id); }),
            Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Ready(id); m.Transcribing(id); m.Committing(id); }),
            Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Cancel(id, 0); }),
            Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Ready(id); m.Transcribing(id); m.ClipboardCopied(id, 0); }),
        };
        foreach (PillFailure failure in Enum.GetValues(typeof(PillFailure)))
            if (failure != PillFailure.None) all.Add(Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Fail(id, failure, 0); }));
        foreach (PillPresentation p in all)
        {
            PillText text = PillMessages.For(p);
            Check(text.Primary.Length > 0 && text.Primary.Length <= 36, "Primary text is present and fits the pill for " + p.State + " " + p.Failure);
            Check(text.Secondary == null || (text.Secondary.Length > 0 && text.Secondary.Length <= 44), "Secondary text fits the pill for " + p.State + " " + p.Failure);
            Check(!text.Primary.Any(char.IsControl) && (text.Secondary == null || !text.Secondary.Any(char.IsControl)), "Messages contain no control characters");
        }

        var failurePrimaries = Enum.GetValues(typeof(PillFailure)).Cast<PillFailure>().Where(f => f != PillFailure.None)
            .Select(f => PillMessages.Failure(f).Primary).ToList();
        Check(failurePrimaries.Distinct().Count() == failurePrimaries.Count, "Every failure kind has its own message");
        Check(PillMessages.Failure(PillFailure.None).Primary.Length > 0 && PillMessages.Failure((PillFailure)999).Primary.Length > 0, "Unknown failures still explain themselves");
        Check(PillMessages.Failure(PillFailure.ClipboardFailed).Primary.Contains("could not be copied") &&
              PillMessages.Failure(PillFailure.ClipboardFailed).Secondary.Contains("recovery"), "A failed copy says the transcript is kept");
        Check(PillMessages.For(all[7]).Primary.Contains("clipboard"), "The clipboard notice names the clipboard");
        Check(PillMessages.For(all[1]).Secondary != PillMessages.For(all[2]).Secondary && PillMessages.For(all[3]).Secondary.Contains("Esc"), "Hints differ and Listening always mentions Esc");
        Check(PillMessages.For(all[1]).Secondary.Contains("Release") && PillMessages.For(all[2]).Secondary.Contains("again"), "Hints describe the gesture");
    }

    private static void Waveform()
    {
        PillWaveform wave = new PillWaveform();
        Check(wave.Heights(3, 27).All(h => h == 3) && wave.Heights(3, 27).Length == PillWaveform.BarCount, "A fresh waveform is flat");
        wave.Push(1);
        double[] one = wave.Heights(3, 27);
        Check(one[PillWaveform.BarCount - 1] == 27 && one.Take(PillWaveform.BarCount - 1).All(h => h == 3), "The newest bar is on the right");
        wave.Push(0.5);
        double[] two = wave.Heights(3, 27);
        Check(two[PillWaveform.BarCount - 1] == 15 && two[PillWaveform.BarCount - 2] == 27, "Older bars move left");
        for (int i = 0; i < PillWaveform.BarCount; i++) wave.Push(0.25);
        Check(wave.Heights(0, 4).All(h => h == 1), "The history is bounded and old levels fall off");
        wave.Push(double.NaN); wave.Push(double.PositiveInfinity); wave.Push(-2); wave.Push(9);
        double[] clamped = wave.Heights(0, 10);
        Check(clamped[PillWaveform.BarCount - 1] == 10 && clamped[PillWaveform.BarCount - 2] == 0 &&
              clamped[PillWaveform.BarCount - 3] == 0 && clamped[PillWaveform.BarCount - 4] == 0, "Invalid levels are clamped");
        wave.Reset();
        Check(wave.Heights(2, 5).All(h => h == 2), "Reset flattens the waveform");
        Rejects<ArgumentOutOfRangeException>(() => wave.Heights(-1, 5), "A negative minimum is refused");
        Rejects<ArgumentOutOfRangeException>(() => wave.Heights(5, 4), "A maximum below the minimum is refused");
        Rejects<ArgumentOutOfRangeException>(() => wave.Heights(double.NaN, 4), "NaN bounds are refused");
    }

    private static void Contrast()
    {
        Check(PillContrast.PrefersLightText(0xFF000000) && PillContrast.PrefersLightText(PillAppearance.DefaultArgb), "Dark colors get light text");
        Check(!PillContrast.PrefersLightText(0xFFFFFFFF) && !PillContrast.PrefersLightText(0xFFFFFF00), "Light colors get dark text");
        Check(PillContrast.PrefersLightText(0x00000000) && !PillContrast.PrefersLightText(0x00FFFFFF), "Alpha does not change the choice");
    }

    private static void Styles()
    {
        int styled = PillWindowStyles.ComputeExStyle(0);
        Check(PillWindowStyles.HasRequiredStyles(styled) && !PillWindowStyles.HasRequiredStyles(0), "Required styles are added");
        Check((styled & PillWindowStyles.WsExNoActivate) != 0 && (styled & PillWindowStyles.WsExTransparent) != 0 &&
              (styled & PillWindowStyles.WsExToolWindow) != 0, "The window is no-activate, click-through and a tool window");
        Check(PillWindowStyles.ComputeExStyle(styled) == styled, "Applying the styles twice changes nothing");
        int appWindow = PillWindowStyles.ComputeExStyle(PillWindowStyles.WsExAppWindow | 0x100);
        Check((appWindow & PillWindowStyles.WsExAppWindow) == 0 && (appWindow & 0x100) != 0, "App-window is removed and unrelated bits are kept");
        Check(!PillWindowStyles.HasRequiredStyles(styled | PillWindowStyles.WsExAppWindow), "An app window does not satisfy the requirements");
        Check(!PillWindowStyles.HasRequiredStyles(styled & ~PillWindowStyles.WsExNoActivate), "Missing no-activate is detected");
    }

    private static PillPlacementResult Place(int left, int top)
    {
        var input = new PillPlacementInput
        {
            Anchor = new PillRect(left, top, left + 700, top + 200), ControlsTop = top + 170, DraftKnown = true,
            VisibleArea = new PillRect(left - 100, top - 100, left + 900, top + 400), DpiScale = 1.0,
            PillWidthDip = PillWindow.WidthDipFor(PillState.Listening), PillHeightDip = PillWindow.PillHeightDip,
        };
        return PillPlacement.Compute(input);
    }

    private static void Window()
    {
        IntPtr foreground = PillWindowStyles.Foreground();
        var window = new PillWindow();
        try
        {
            Check(!window.IsVisible && window.Width == PillWindow.CompactWidthDip && window.Height == PillWindow.PillHeightDip, "A new pill is hidden and sized compact");
            Check(PillWindow.WidthDipFor(PillState.Listening) == 180 && PillWindow.PillHeightDip == 32 && PillWindow.WidthDipFor(PillState.Transcribing) == 300 &&
                  PillWindow.WidthDipFor(PillState.Error) == PillWindow.MessageWidthDip, "Listening is the compact 180x44 pill; message states are wider");
            Check(!window.ShowActivated && !window.ShowInTaskbar && window.Topmost && !window.Focusable && !window.IsHitTestVisible, "The pill is never activated, in the taskbar or focusable");
            IntPtr handle = window.Handle;
            Check(handle != IntPtr.Zero && PillWindowStyles.HasRequiredStyles(PillWindowStyles.GetExStyle(handle)), "The native pill window has the click-through, no-activate styles");
            Check(!PillWindowStyles.IsVisible(handle) && PillWindowStyles.Foreground() == foreground, "Creating the handle does not show the window or change focus");

            PillPresentation hidden = new PillModel().Current;
            PillPlacementResult placed = Place(100, 100);
            Check(placed.Visible, "The fixture placement is valid");
            window.Apply(hidden, placed, PillAppearance.Resolve("#283593", 0.9, false));
            Check(!PillWindowStyles.IsVisible(handle), "A hidden presentation stays hidden");

            PillPresentation starting = Presentation((m, id) => m.Start(id, PillHint.None, 0));
            // Placement that cannot be satisfied hides the pill rather than drawing it somewhere wrong.
            PillPlacementResult unplaced = PillPlacement.Compute(new PillPlacementInput());
            Check(!unplaced.Visible, "The empty placement input is hidden");
            window.Apply(starting, unplaced, PillAppearance.Resolve("#283593", 0.9, false));
            Check(!PillWindowStyles.IsVisible(handle) && !window.IsVisible, "A visible presentation without a safe placement stays hidden");
            window.Apply(starting, default, PillAppearance.Resolve("#283593", 0.9, false));
            Check(!PillWindowStyles.IsVisible(handle) && !window.IsVisible, "A default placement has no valid bounds and hides instead of throwing");
        }
        finally { window.Close(); }
    }

    private static void Content()
    {
        var window = new PillWindow();
        try
        {
            PillAppearanceResult look = PillAppearance.Resolve("#283593", 0.9, false);
            Guid id = Guid.NewGuid();
            var model = new PillModel();
            model.Start(id, PillHint.ReleaseToStop, 0); model.Ready(id);
            model.Level(id, 1.0);
            window.ApplyAppearance(look); window.ApplyContent(model.Current);
            Check(window.PrimaryText == "Listening" && window.SecondaryText.Contains("Release") && window.BarsVisible && !window.TextVisible, "Listening shows only the bars; its text stays in the accessible name");
            double[] bars = window.BarHeights();
            Check(bars.Length == PillWaveform.BarCount && bars[bars.Length - 1] == 30 && bars[0] == 3, "The newest level is the right-hand bar");
            model.Level(id, 0.0);
            window.ApplyContent(model.Current);
            bars = window.BarHeights();
            Check(bars[bars.Length - 1] == 3 && bars[bars.Length - 2] == 30, "Bars scroll left as levels arrive");
            window.ApplyContent(model.Current, false);
            window.ApplyContent(model.Current, false);
            Check(window.BarHeights().SequenceEqual(bars), "Layout-only updates do not advance the waveform");
            Check(PillWaveform.BarCount * 5 + 28 <= PillWindow.CompactWidthDip, "The bars fit inside the compact pill");
            model.Transcribing(id);
            window.ApplyContent(model.Current);
            Check(window.PrimaryText == "Transcribing..." && window.SecondaryText == null && !window.BarsVisible && window.TextVisible, "Transcribing shows its message and hides the bars");
            Check(window.TextMaxWidth > 0 && window.TextMaxWidth <= PillWindow.WidthDipFor(PillState.Transcribing) - 28, "Text is limited so ellipsis trimming works inside the pill");

            Guid next = Guid.NewGuid();
            model.Fail(id, PillFailure.ModelMissing, 0); model.Start(next, PillHint.None, 20_000); model.Ready(next);
            window.ApplyContent(model.Current);
            Check(window.BarHeights().All(h => h == 3), "A new request starts with a flat waveform");

            window.HidePill();
            Check(!window.IsVisible, "HidePill is idempotent before the window was ever shown");

            PillAppearanceResult contrast = PillAppearance.Resolve("#FFFF00", 1.0, true);
            window.ApplyAppearance(contrast);
            Check(contrast.UseSystemColors, "High Contrast uses system colors");
            Rejects<ArgumentNullException>(() => window.Apply(null, default, look), "A null presentation is refused");
            Rejects<ArgumentNullException>(() => window.Apply(model.Current, default, null), "A null appearance is refused");
        }
        finally { window.Close(); }
    }

    // Source-level check only: the pill is click-through and non-focusable, so Narrator or live-region behavior is not claimed here.
    private static void AccessibleName()
    {
        var window = new PillWindow();
        try
        {
            var shapes = new List<PillPresentation>
            {
                Presentation((m, id) => { m.Start(id, PillHint.ReleaseToStop, 0); m.Ready(id); }),
                Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Ready(id); m.Transcribing(id); }),
                Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Ready(id); m.Transcribing(id); m.Committing(id); }),
                Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Cancel(id, 0); }),
                Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Ready(id); m.Transcribing(id); m.ClipboardCopied(id, 0); }),
            };
            foreach (PillFailure failure in Enum.GetValues(typeof(PillFailure)))
                if (failure != PillFailure.None) shapes.Add(Presentation((m, id) => { m.Start(id, PillHint.None, 0); m.Fail(id, failure, 0); }));
            var names = new HashSet<string>();
            foreach (PillPresentation presentation in shapes)
            {
                window.ApplyContent(presentation);
                PillText text = PillMessages.For(presentation);
                string name = System.Windows.Automation.AutomationProperties.GetName(window);
                Check(name == (text.Secondary == null ? text.Primary : text.Primary + ". " + text.Secondary), "The accessible name is the primary and secondary message for " + presentation.State + " " + presentation.Failure);
                Check(name.Length > 0 && !name.Any(char.IsControl) && name.IndexOf('\\') < 0 && name.IndexOf(':') < 0, "The accessible name is non-empty text with no control characters or path");
                names.Add(name);
            }
            Check(names.Count >= 7, "Distinct states and failures have distinct accessible names");
            window.ApplyContent(shapes[0]);
            Check(!window.TextVisible && window.BarsVisible && System.Windows.Automation.AutomationProperties.GetName(window).StartsWith("Listening"), "Listening keeps its state in the accessible name while only the bars are drawn");
            Check(!window.Focusable && !window.IsHitTestVisible, "The pill stays non-focusable and click-through");
        }
        finally { window.Close(); }
    }

    private static int RunOnSta(Action body, string label)
    {
        Exception failure = null;
        var thread = new Thread(() =>
        {
            try { body(); }
            catch (Exception error) { failure = error; }
            finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60))) { Console.Error.WriteLine("FAIL: " + label + " did not finish in time"); return 1; }
        if (failure != null) { Console.Error.WriteLine("FAIL: " + label + ": " + failure); return 1; }
        return 0;
    }

    internal static int Run()
    {
        int result = RunOnSta(() => { Messages(); Waveform(); Contrast(); Styles(); Window(); Content(); AccessibleName(); }, "pill window");
        if (result != 0) return result;
        Console.WriteLine("PASS: synthetic pill window, " + assertions + " assertions; no window was shown, no microphone or settings used");
        return 0;
    }

    // Draws the pill for a moment on the primary monitor and checks that focus did not move. Needs explicit approval because
    // it paints on the user's screen.
    internal static int Visible()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_PILL_UI"), "1", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("FAIL: the visible pill probe requires VSCOPILOTCHATVOICE_PILL_UI=1 and explicit user approval.");
            return 1;
        }
        int result = RunOnSta(() =>
        {
            IntPtr foreground = PillWindowStyles.Foreground();
            var window = new PillWindow();
            try
            {
                int left = (int)(SystemParameters.WorkArea.Left + 200), top = (int)(SystemParameters.WorkArea.Top + 200);
                var model = new PillModel();
                Guid id = Guid.NewGuid();
                model.Start(id, PillHint.ReleaseToStop, 0); model.Ready(id); model.Level(id, 0.6);
                PillPlacementResult place = Place(left, top);
                Check(place.Visible, "The visible-probe placement is valid");
                window.Apply(model.Current, place, PillAppearance.Resolve("#283593", 0.9, false));
                window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
                Thread.Sleep(1500);
                Check(PillWindowStyles.IsVisible(window.Handle), "The pill became visible");
                Check(PillWindowStyles.Foreground() == foreground, "Showing the pill did not move the foreground window");
                Check(PillWindowStyles.HasRequiredStyles(PillWindowStyles.GetExStyle(window.Handle)), "The click-through, no-activate styles survive showing");
                Check(GetWindowRect(window.Handle, out NativeRect rect) && rect.Left == place.Bounds.Left && rect.Top == place.Bounds.Top
                    && rect.Right == place.Bounds.Right && rect.Bottom == place.Bounds.Bottom, "The shown window occupies the placement bounds exactly");
                window.HidePill();
                Check(!PillWindowStyles.IsVisible(window.Handle), "The pill hid again");
            }
            finally { window.Close(); }
        }, "visible pill");
        if (result != 0) return result;
        Console.WriteLine("PASS: visible pill, " + assertions + " assertions; focus unchanged");
        return 0;
    }
}
