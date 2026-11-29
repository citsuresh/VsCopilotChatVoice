#nullable enable
using System;
using System.Collections.Generic;
using VsCopilotChatVoice.Pill;

// Exercises the pure pill host controller with a fake surface, placement source and level source. No WPF, native window,
// clock, microphone or settings is used.
internal static class PillHostRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private sealed class FakeSurface : IPillSurface
    {
        internal readonly List<PillAppearanceResult> Appearances = new List<PillAppearanceResult>();
        internal readonly List<(PillPresentation Presentation, PillPlacementResult Placement, bool Advance)> Applied = new List<(PillPresentation, PillPlacementResult, bool)>();
        internal int Hides;
        internal bool ThrowOnApply;
        internal bool ThrowOnHide;

        public void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform)
        {
            if (ThrowOnApply) throw new InvalidOperationException("apply failed");
            Appearances.Add(appearance);
            Applied.Add((presentation, placement, advanceWaveform));
        }

        public void Hide()
        {
            Hides++;
            if (ThrowOnHide) throw new InvalidOperationException("hide failed");
        }

        internal (PillPresentation Presentation, PillPlacementResult Placement, bool Advance) Last => Applied[Applied.Count - 1];
        internal PillAppearanceResult Last2 => Appearances[Appearances.Count - 1];
    }

    private sealed class Rig
    {
        internal readonly FakeSurface Surface = new FakeSurface();
        internal readonly PillHostController Controller;
        internal PillPlacementInput? Input = new PillPlacementInput
        {
            Anchor = new PillRect(100, 100, 800, 300),
            DraftKnown = true,
            VisibleArea = new PillRect(0, 0, 1920, 1080),
            DpiScale = 1.0,
        };
        internal double Level;
        internal bool ThrowLevel;
        internal bool ThrowPlacement;
        internal int LevelReads;
        internal bool Covered;
        internal bool ThrowCovered;
        internal readonly List<PillRect> CoverageAsked = new List<PillRect>();

        internal Rig(bool highContrast = false, bool withCoverage = false)
        {
            PillAppearanceResult appearance = PillAppearance.Resolve(null, 0.9, highContrast);
            Controller = new PillHostController(Surface, PlacementSource, LevelSource, appearance, state => state == PillState.Listening ? 180 : 300, 44,
                boundsCovered: withCoverage ? new Func<PillRect, bool>(CoverageSource) : null);
        }

        private bool CoverageSource(PillRect rect)
        {
            CoverageAsked.Add(rect);
            if (ThrowCovered) throw new InvalidOperationException("coverage failed");
            return Covered;
        }

        private PillPlacementInput? PlacementSource()
        {
            if (ThrowPlacement) throw new InvalidOperationException("placement failed");
            return Input;
        }

        private double LevelSource()
        {
            LevelReads++;
            if (ThrowLevel) throw new InvalidOperationException("level failed");
            return Level;
        }
    }

    private static void Construction()
    {
        PillAppearanceResult appearance = PillAppearance.Resolve(null, 0.9, false);
        FakeSurface surface = new FakeSurface();
        bool refused = false;
        try { new PillHostController(null!, () => null, () => 0, appearance, s => 1, 44); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "A surface is required");
        refused = false;
        try { new PillHostController(surface, null!, () => 0, appearance, s => 1, 44); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "A placement source is required");
        refused = false;
        try { new PillHostController(surface, () => null, null!, appearance, s => 1, 44); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "A level source is required");
        refused = false;
        try { new PillHostController(surface, () => null, () => 0, null!, s => 1, 44); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "An appearance is required");
        refused = false;
        try { new PillHostController(surface, () => null, () => 0, appearance, null!, 44); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "A width function is required");

        Rig rig = new Rig();
        Check(!rig.Controller.Faulted && rig.Controller.Current.State == PillState.Hidden && rig.Controller.Level == 0, "The controller starts hidden and healthy");
        Check(rig.Surface.Applied.Count == 0 && rig.Surface.Hides == 0, "Construction draws nothing");
    }

    private static void Lifecycle()
    {
        Rig rig = new Rig();
        Guid a = Guid.NewGuid();
        Check(rig.Controller.Start(a, PillHint.ReleaseToStop, 1000), "Start is accepted");
        Check(rig.Surface.Applied.Count == 1 && rig.Surface.Last.Presentation.State == PillState.Starting && !rig.Surface.Last.Advance, "Start draws Starting without advancing the waveform");
        Check(rig.Surface.Last.Placement.Visible, "Starting is placed on the textbox");
        PillRect starting = rig.Surface.Last.Placement.Bounds;
        Check(starting.Width == 300 && starting.Left == 100 + (700 - 300) / 2, "A message-width pill is centred on the textbox, not the whole panel");
        Check(starting.Height == 44 && starting.Bottom <= 300, "The pill sits inside the textbox");

        Check(!rig.Controller.Start(Guid.NewGuid(), PillHint.None, 1001) && rig.Surface.Applied.Count == 1, "A refused second start draws nothing");
        // Starting is not level-sampled, but it animates the dot wave: every tick redraws it and advances the animation.
        Check(rig.Controller.Tick(1100) && rig.Controller.Current.State == PillState.Starting && rig.Surface.Applied.Count == 2 && rig.Surface.Last.Advance, "Starting animates on every tick");
        Check(rig.LevelReads == 0, "The level source is not read before Ready");

        Check(rig.Controller.Ready(a), "Ready is accepted");
        Check(rig.Surface.Last.Presentation.State == PillState.Listening && !rig.Surface.Last.Advance, "Ready draws Listening without advancing the waveform");
        PillRect listening = rig.Surface.Last.Placement.Bounds;
        Check(listening.Width == 180 && listening.Left == 100 + (700 - 180) / 2, "The compact listening pill is centred on the same textbox");

        int drawn = rig.Surface.Applied.Count;
        rig.Level = 0.5;
        Check(rig.Controller.Tick(2000), "The first Tick after Ready samples immediately");
        Check(rig.Surface.Applied.Count == drawn + 1 && rig.Surface.Last.Advance && rig.Surface.Last.Presentation.Level == 0.5, "A sample draws once and advances the waveform");
        Check(rig.Controller.Level == 0.5, "The level is exposed as a plain value");
        Check(!rig.Controller.Tick(2049) && rig.Surface.Applied.Count == drawn + 1, "No sample before the interval");
        Check(rig.Controller.Tick(2050) && rig.Surface.Applied.Count == drawn + 2 && rig.Surface.Last.Advance, "A steady level still draws and advances once per sample");
        rig.Level = 0.8;
        Check(rig.Controller.Tick(2100) && rig.Surface.Last.Presentation.Level == 0.8 && rig.Controller.Level == 0.8, "A changed level is drawn");

        Check(rig.Controller.Refresh() && !rig.Surface.Last.Advance && rig.Surface.Last.Presentation.Level == 0.8, "Refresh redraws without advancing the waveform");
        int reads = rig.LevelReads;
        Check(rig.Controller.Transcribing(a), "Transcribing is accepted");
        Check(rig.Surface.Last.Presentation.State == PillState.Transcribing && rig.Surface.Last.Placement.Bounds.Width == 300, "Transcribing draws the message pill");
        Check(rig.Controller.Level == 0, "The level reads zero when not Listening");
        Check(!rig.Controller.Tick(3000) && rig.LevelReads == reads, "Sampling ends when Listening ends");
        Check(rig.Controller.Committing(a) && rig.Surface.Last.Presentation.State == PillState.Committing, "Committing is drawn");
        int hides = rig.Surface.Hides;
        Check(rig.Controller.Complete(a) && rig.Surface.Hides == hides + 1 && rig.Controller.Current.State == PillState.Hidden, "Complete hides the pill");
        Check(!rig.Controller.Faulted, "A normal lifecycle never faults");
    }

    private static void Notices()
    {
        Rig rig = new Rig();
        Guid a = Guid.NewGuid();
        rig.Controller.Start(a, PillHint.PressToStop, 0);
        rig.Controller.Ready(a);
        Check(rig.Controller.Cancel(a, 5000) && rig.Surface.Last.Presentation.State == PillState.Cancelled, "Cancel shows the acknowledgement");
        int drawn = rig.Surface.Applied.Count;
        Check(!rig.Controller.Tick(7999) && rig.Surface.Applied.Count == drawn, "The cancel notice stays until three seconds pass");
        int hides = rig.Surface.Hides;
        Check(rig.Controller.Tick(8000) && rig.Surface.Hides == hides + 1 && rig.Controller.Current.State == PillState.Hidden, "The cancel notice ends after three seconds");

        Guid b = Guid.NewGuid();
        rig.Controller.Start(b, PillHint.None, 9000);
        rig.Controller.Ready(b);
        Check(rig.Controller.Fail(b, PillFailure.ModelMissing, 10000) && rig.Surface.Last.Presentation.State == PillState.Error, "A failure shows an error notice");
        Check(!rig.Controller.Tick(19999) && rig.Controller.Current.State == PillState.Error, "An error notice stays ten seconds");
        Check(!rig.Controller.Abandon() && rig.Controller.Current.State == PillState.Error, "Abandon never drops an error notice");
        Check(rig.Controller.Tick(20000) && rig.Controller.Current.State == PillState.Hidden, "An error notice ends after ten seconds");

        Check(rig.Controller.Reject(PillFailure.RecordingBusy, 30000) && rig.Surface.Last.Presentation.Failure == PillFailure.RecordingBusy, "A refused start shows its reason");
        Guid c = Guid.NewGuid();
        Check(rig.Controller.Start(c, PillHint.None, 30001) && rig.Controller.Ready(c) && rig.Controller.Transcribing(c), "A new request supersedes a notice");
        Check(rig.Controller.ClipboardCopied(c, 31000) && rig.Surface.Last.Presentation.State == PillState.ClipboardFallback, "The clipboard fallback notice is drawn");
        Check(rig.Controller.Tick(41000) && rig.Controller.Current.State == PillState.Hidden, "The clipboard notice ends after ten seconds");

        Guid d = Guid.NewGuid();
        rig.Controller.Start(d, PillHint.None, 50000);
        int hidesBefore = rig.Surface.Hides;
        Check(rig.Controller.Abandon() && rig.Controller.Current.State == PillState.Hidden && rig.Surface.Hides == hidesBefore + 1, "Abandon drops an active operation without a notice");
        Check(!rig.Controller.Tick(60000), "An idle controller draws nothing on Tick");
    }

    private static void Placement()
    {
        Rig rig = new Rig();
        Guid a = Guid.NewGuid();
        rig.Controller.Start(a, PillHint.None, 0);
        rig.Controller.Ready(a);
        PillRect first = rig.Surface.Last.Placement.Bounds;

        rig.Input = new PillPlacementInput { Anchor = new PillRect(300, 200, 1000, 400), DraftKnown = true, VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 1.0 };
        int drawn = rig.Surface.Applied.Count;
        Check(rig.Controller.Refresh() && rig.Surface.Applied.Count == drawn + 1 && !rig.Surface.Last.Advance, "Refresh re-places after the textbox moved");
        PillRect moved = rig.Surface.Last.Placement.Bounds;
        Check(moved.Left == first.Left + 200 && moved.Top == first.Top + 100, "The pill follows the textbox");

        rig.Input = new PillPlacementInput { Anchor = new PillRect(300, 200, 400, 400), DraftKnown = true, VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 1.0 };
        // A narrow textbox no longer hides the pill: the waveform shrinks to it (down to 100 dip) and below that overhangs it inside the window.
        Check(rig.Controller.Refresh() && rig.Surface.Last.Placement.Visible && rig.Surface.Last.Placement.Bounds.Width == 100, "A narrow textbox shrinks the pill instead of hiding it");
        rig.Input = new PillPlacementInput { Anchor = new PillRect(300, 200, 350, 400), DraftKnown = true, VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 1.0 };
        Check(rig.Controller.Refresh() && rig.Surface.Last.Placement.Visible && rig.Surface.Last.Placement.Bounds.Width == 100 && rig.Surface.Last.Placement.Bounds.Left == 275, "A very narrow textbox is overhung, centred");
        rig.Input = new PillPlacementInput { Anchor = new PillRect(300, 200, 350, 400), DraftKnown = true, VisibleArea = new PillRect(0, 0, 80, 1080), DpiScale = 1.0 };
        Check(rig.Controller.Refresh() && !rig.Surface.Last.Placement.Visible, "A window too small for even the minimum pill still hides it");

        rig.Input = new PillPlacementInput { Anchor = new PillRect(300, 200, 1000, 400), VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 1.0 };
        Check(rig.Controller.Refresh() && rig.Surface.Last.Placement.Reason == PillHideReason.DraftUnknown, "An unmeasured draft reports DraftUnknown so the surface hides it");

        rig.Input = new PillPlacementInput { Anchor = new PillRect(300, 200, 1000, 400), DraftKnown = true, VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 2.0 };
        Check(rig.Controller.Refresh() && rig.Surface.Last.Placement.Visible && rig.Surface.Last.Placement.Bounds.Width == 360 && rig.Surface.Last.Placement.Bounds.Height == 88, "The pill size is scaled by the DPI scale");

        rig.Input = null;
        int hides = rig.Surface.Hides;
        Check(rig.Controller.Refresh() && rig.Surface.Hides == hides + 1, "An unmeasurable textbox hides the pill");
        Check(!rig.Controller.Faulted && rig.Controller.Current.State == PillState.Listening, "An unmeasurable textbox does not end the request");

        rig.Input = new PillPlacementInput { Anchor = new PillRect(100, 100, 800, 300), DraftKnown = true, VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 1.0 };
        Check(rig.Controller.Refresh() && rig.Surface.Last.Placement.Visible, "The pill returns when the textbox can be measured again");
    }

    // The textbox poll only samples inside the textbox, so the host also asks whether the pill's final rectangle is covered.
    private static void BoundsCoverage()
    {
        Rig plain = new Rig();
        plain.Controller.Start(Guid.NewGuid(), PillHint.None, 0);
        Check(plain.Surface.Last.Placement.Visible && plain.CoverageAsked.Count == 0, "Without a coverage check the pill is drawn as before");

        Rig rig = new Rig(withCoverage: true);
        Guid a = Guid.NewGuid();
        Check(rig.Controller.Start(a, PillHint.None, 0), "Start is accepted with a coverage check");
        Check(rig.CoverageAsked.Count == 1 && rig.CoverageAsked[0].Equals(rig.Surface.Last.Placement.Bounds), "The check receives exactly the rectangle that is drawn");
        Check(rig.Surface.Last.Placement.Visible && rig.Surface.Hides == 0, "An uncovered pill is drawn");

        rig.Controller.Ready(a);
        int drawn = rig.Surface.Applied.Count;
        int hides = rig.Surface.Hides;
        rig.Covered = true;
        Check(rig.Controller.Refresh() && rig.Surface.Applied.Count == drawn && rig.Surface.Hides == hides + 1, "A covered pill rectangle hides the pill instead of drawing it");
        Check(rig.Controller.Current.State == PillState.Listening && !rig.Controller.Faulted, "Covering does not end the request or fault the host");
        rig.Level = 0.4;
        Check(rig.Controller.Tick(1000) && rig.Surface.Applied.Count == drawn && rig.Surface.Hides == hides + 2, "A level sample while covered stays hidden and is still sampled");

        rig.Covered = false;
        Check(rig.Controller.Refresh() && rig.Surface.Applied.Count == drawn + 1 && rig.Surface.Last.Placement.Visible, "The pill returns when the rectangle is uncovered");

        int asked = rig.CoverageAsked.Count;
        // (A narrow textbox no longer hides the pill, so an unmeasured draft is used for a placement that already hides it.)
        rig.Input = new PillPlacementInput { Anchor = new PillRect(300, 200, 400, 400), VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 1.0 };
        rig.Controller.Refresh();
        Check(rig.CoverageAsked.Count == asked && !rig.Surface.Last.Placement.Visible, "A placement that already hides the pill is not hit-tested");

        rig.Input = new PillPlacementInput { Anchor = new PillRect(100, 100, 800, 300), DraftKnown = true, VisibleArea = new PillRect(0, 0, 1920, 1080), DpiScale = 1.0 };
        rig.ThrowCovered = true;
        Check(!rig.Controller.Refresh() && rig.Controller.Faulted && rig.Controller.Current.State == PillState.Hidden, "A failing coverage check hides the pill and faults the host");
    }

    private static void Failures()
    {
        Rig levelFault = new Rig();
        Guid a = Guid.NewGuid();
        levelFault.Controller.Start(a, PillHint.None, 0);
        levelFault.Controller.Ready(a);
        levelFault.ThrowLevel = true;
        int hides = levelFault.Surface.Hides;
        Check(!levelFault.Controller.Tick(100), "A failing level source draws nothing");
        Check(levelFault.Controller.Faulted && levelFault.Controller.Current.State == PillState.Hidden && levelFault.Surface.Hides == hides + 1, "A failing level source hides the pill and faults the host");
        Check(!levelFault.Controller.Tick(200) && !levelFault.Controller.Refresh() && !levelFault.Controller.Start(Guid.NewGuid(), PillHint.None, 300) && !levelFault.Controller.Ready(a), "A faulted controller ignores everything");
        Check(levelFault.Surface.Applied.Count == 2, "Nothing is drawn after a fault");

        Rig placementFault = new Rig();
        placementFault.Controller.Start(Guid.NewGuid(), PillHint.None, 0);
        placementFault.ThrowPlacement = true;
        Check(!placementFault.Controller.Refresh() && placementFault.Controller.Faulted && placementFault.Controller.Current.State == PillState.Hidden, "A failing placement source hides the pill and faults the host");

        Rig surfaceFault = new Rig();
        surfaceFault.Surface.ThrowOnApply = true;
        Check(!surfaceFault.Controller.Start(Guid.NewGuid(), PillHint.None, 0), "A failing surface draw is reported as not drawn");
        Check(surfaceFault.Controller.Faulted && surfaceFault.Controller.Current.State == PillState.Hidden && surfaceFault.Surface.Hides == 1, "A failing surface draw hides the pill and faults the host");

        Rig hideFault = new Rig();
        hideFault.Surface.ThrowOnApply = true;
        hideFault.Surface.ThrowOnHide = true;
        bool escaped = false;
        try { hideFault.Controller.Start(Guid.NewGuid(), PillHint.None, 0); } catch (Exception) { escaped = true; }
        Check(!escaped && hideFault.Controller.Faulted, "A failing hide during a fault never escapes");

        Rig tickFault = new Rig();
        Guid b = Guid.NewGuid();
        tickFault.Controller.Start(b, PillHint.None, 0);
        tickFault.Controller.Ready(b);
        tickFault.Surface.ThrowOnApply = true;
        Check(!tickFault.Controller.Tick(1000) && tickFault.Controller.Faulted, "A failing draw on a level sample faults the host");

        Rig shutdown = new Rig();
        Guid c = Guid.NewGuid();
        shutdown.Controller.Start(c, PillHint.None, 0);
        shutdown.Controller.Ready(c);
        int before = shutdown.Surface.Hides;
        shutdown.Controller.Shutdown();
        Check(shutdown.Controller.Faulted && shutdown.Controller.Current.State == PillState.Hidden && shutdown.Surface.Hides == before + 1, "Shutdown hides the pill and ends the controller");
        Check(!shutdown.Controller.Tick(5000) && !shutdown.Controller.Start(Guid.NewGuid(), PillHint.None, 6000), "A shut down controller ignores everything");
        shutdown.Controller.Shutdown();
        Check(shutdown.Controller.Faulted, "Shutdown can be repeated");

        Rig argument = new Rig();
        bool refused = false;
        try { argument.Controller.Start(Guid.Empty, PillHint.None, 0); } catch (ArgumentException) { refused = true; }
        Check(refused && !argument.Controller.Faulted && argument.Surface.Applied.Count == 0, "A programming error is reported to the caller and does not fault the host");
    }

    // A High Contrast switch while the pill is up must apply (or lift) system colours without a new style command, and keep the
    // last requested colour and opacity for when it is lifted.
    private static void HighContrastChange()
    {
        Rig rig = new Rig();
        Guid a = Guid.NewGuid();
        rig.Controller.Start(a, PillHint.None, 1000);
        Check(!rig.Surface.Last2.UseSystemColors, "Normal look before High Contrast");
        int drawn = rig.Surface.Applied.Count;
        Check(rig.Controller.SetHighContrast(false) && rig.Surface.Applied.Count == drawn, "An unchanged High Contrast state does not redraw");
        Check(rig.Controller.SetHighContrast(true) && rig.Surface.Applied.Count == drawn + 1, "Switching High Contrast on redraws");
        Check(rig.Surface.Last2.UseSystemColors && rig.Surface.Last2.Opacity == 1.0, "High Contrast uses opaque system colours");
        Check(rig.Controller.SetHighContrast(true) && rig.Surface.Applied.Count == drawn + 1, "Repeating the same state does not redraw");

        rig.Controller.SetStyle("#336699", 0.5, false);
        Check(!rig.Surface.Last2.UseSystemColors && rig.Surface.Last2.Opacity == 0.5, "A style command with High Contrast off shows the saved look");
        rig.Controller.SetHighContrast(true);
        Check(rig.Surface.Last2.UseSystemColors, "High Contrast wins over the saved look");
        rig.Controller.SetHighContrast(false);
        Check(!rig.Surface.Last2.UseSystemColors && rig.Surface.Last2.Opacity == 0.5 && (rig.Surface.Last2.Argb & 0x00FFFFFF) == 0x336699, "Lifting High Contrast restores the last saved colour and opacity");

        Rig initial = new Rig(highContrast: true);
        initial.Controller.Start(Guid.NewGuid(), PillHint.None, 1);
        Check(initial.Surface.Last2.UseSystemColors, "A host that starts in High Contrast draws system colours");
        int count = initial.Surface.Applied.Count;
        Check(initial.Controller.SetHighContrast(true) && initial.Surface.Applied.Count == count, "Starting state counts as already applied");
        initial.Controller.SetHighContrast(false);
        Check(!initial.Surface.Last2.UseSystemColors, "Lifting High Contrast on a host that started in it");

        Rig faulted = new Rig();
        faulted.Controller.Shutdown();
        Check(!faulted.Controller.SetHighContrast(true), "A shut down controller ignores a High Contrast change");
    }

    internal static int Run()
    {
        try
        {
            Construction();
            Lifecycle();
            Notices();
            Placement();
            BoundsCoverage();
            Failures();
            HighContrastChange();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
        Console.WriteLine("PASS: synthetic pill host controller, " + assertions + " assertions; no UI, clock, settings or microphone used");
        return 0;
    }
}
