#nullable enable
using System;
using System.Collections.Generic;
using VsCopilotChatVoice.Pill;

// Exercises the pure part of the prompt-textbox measurer: raw readings to measurements, rectangle conversion, coverage
// sample points, change detection, the freshness cache and the poll step. No window, UI Automation or microphone is used.
// The real UI Automation reader is checked separately with the read-only `PillHost --measure-once <hwnd>` command.
internal static class PillMeasureRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static PillChatReading Reading() => new PillChatReading
    {
        Textbox = new PillRect(1046, 779, 1844, 818),
        Draft = PillDraftKind.Empty,
        Owner = new PillRect(952, 0, 1925, 1015),
        WorkArea = new PillRect(0, 0, 1920, 1040),
        DpiScale = 1.5,
    };

    private static void Build()
    {
        Check(PillChatMeasure.Build(null) == null, "No reading builds no measurement");
        PillChatReading missing = Reading();
        missing.Textbox = null;
        Check(PillChatMeasure.Build(missing) == null, "A reading without a textbox builds no measurement");
        PillChatReading invalid = Reading();
        invalid.Textbox = new PillRect(10, 10, 10, 20);
        Check(PillChatMeasure.Build(invalid) == null, "An empty textbox builds no measurement");

        PillChatMeasurement empty = PillChatMeasure.Build(Reading())!;
        Check(empty.TextboxBounds!.Value.Left == 1046 && empty.TextboxBounds.Value.Bottom == 818, "The textbox bounds are carried over");
        Check(empty.ControlsTop == null, "The controls row lies below the textbox, so ControlsTop stays null");
        Check(empty.DraftKnown && empty.DraftBottom == null, "An empty draft is known with no draft bottom");
        Check(empty.OwnerBounds.Right == 1925 && empty.MonitorWorkArea.Bottom == 1040 && empty.DpiScale == 1.5, "Owner, work area and DPI are carried over");
        Check(!empty.OwnerMinimized && !empty.CoveredByAnotherWindow, "Flags default to false");

        PillChatReading text = Reading();
        text.Draft = PillDraftKind.HasText;
        text.DraftLines = new[] { new PillRect(1050, 785, 1300, 800), new PillRect(1050, 802, 1200, 815), default };
        PillChatMeasurement withText = PillChatMeasure.Build(text)!;
        Check(withText.DraftKnown && withText.DraftBottom == 815, "The draft bottom is the lowest valid text line");

        PillChatReading hidden = Reading();
        hidden.Draft = PillDraftKind.HasText;
        Check(!PillChatMeasure.Build(hidden)!.DraftKnown, "Text with no measurable line leaves the draft unknown");
        hidden.DraftLines = new[] { default(PillRect) };
        Check(!PillChatMeasure.Build(hidden)!.DraftKnown, "Only invalid lines leave the draft unknown");
        hidden.DraftLines = null!;
        Check(!PillChatMeasure.Build(hidden)!.DraftKnown, "A missing line list leaves the draft unknown");

        PillChatReading unknown = Reading();
        unknown.Draft = PillDraftKind.Unknown;
        PillChatMeasurement unreadable = PillChatMeasure.Build(unknown)!;
        Check(!unreadable.DraftKnown && unreadable.DraftBottom == null, "An unreadable draft is unknown");
        PillPlacementInput input = PillAnchorMapper.ToPlacementInput(unreadable)!;
        input.PillWidthDip = 180;
        input.PillHeightDip = 32;
        Check(PillPlacement.Compute(input).Reason == PillHideReason.DraftUnknown, "An unknown draft hides the pill");
    }

    private static void RealisticPlacement()
    {
        // Measured on the real Exp chat at 150%: the prompt textbox host is 39 px tall (26 DIP), shorter than a 32 DIP pill
        // plus its 4 DIP gap (54 px). By the user's decision the pill then overhangs: centred on the empty textbox, or just
        // above it when a draft is in the way.
        PillChatMeasurement single = PillChatMeasure.Build(Reading())!;
        PillPlacementInput input = PillAnchorMapper.ToPlacementInput(single)!;
        input.PillWidthDip = 180;
        input.PillHeightDip = 32;
        PillPlacementResult overhang = PillPlacement.Compute(input);
        Check(overhang.Visible && overhang.Bounds.Top == 779 + (39 - 48) / 2 && overhang.Bounds.Bottom == overhang.Bounds.Top + 48, "A single-line textbox centres the overhanging pill");
        Check(overhang.Bounds.Top >= 779 - 5 && overhang.Bounds.Bottom <= 818 + 5, "The overhang is only a few pixels on each side");

        PillChatReading typed = Reading();
        typed.Draft = PillDraftKind.HasText;
        typed.DraftLines = new[] { new PillRect(1050, 786, 1300, 803) };
        input = PillAnchorMapper.ToPlacementInput(PillChatMeasure.Build(typed))!;
        input.PillWidthDip = 180;
        input.PillHeightDip = 32;
        PillPlacementResult above = PillPlacement.Compute(input);
        Check(above.Visible && above.Bounds.Bottom == 779 - 6 && above.Bounds.Top == 779 - 6 - 48, "With a draft in a single-line textbox the pill sits just above it");

        PillChatReading tall = Reading();
        tall.Textbox = new PillRect(1046, 755, 1844, 818);
        input = PillAnchorMapper.ToPlacementInput(PillChatMeasure.Build(tall))!;
        input.PillWidthDip = 180;
        input.PillHeightDip = 32;
        PillPlacementResult placed = PillPlacement.Compute(input);
        Check(placed.Visible && placed.Bounds.Bottom == 818 - 6 && placed.Bounds.Top == 818 - 6 - 48, "A 63 px textbox fits the pill with a 6 px gap");
    }

    private static void Conversion()
    {
        PillRect rect = PillChatMeasure.FromBounds(10.4, 20.6, 100.2, 30.1)!.Value;
        Check(rect.Left == 10 && rect.Top == 20 && rect.Right == 111 && rect.Bottom == 51, "Fractional bounds round outwards");
        PillRect negative = PillChatMeasure.FromBounds(-1920, 0, 1920, 1080)!.Value;
        Check(negative.Left == -1920 && negative.Right == 0, "Negative monitor coordinates convert");
        Check(PillChatMeasure.FromBounds(0, 0, 0, 10) == null && PillChatMeasure.FromBounds(0, 0, 10, -1) == null, "Empty bounds are refused");
        Check(PillChatMeasure.FromBounds(double.NaN, 0, 10, 10) == null, "NaN bounds are refused");
        Check(PillChatMeasure.FromBounds(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity) == null, "The empty UI Automation rectangle is refused");
        Check(PillChatMeasure.FromBounds(2e9, 0, 10, 10) == null, "Absurd coordinates are refused");
        Check(PillChatMeasure.ScaleFromDpi(96) == 1.0 && PillChatMeasure.ScaleFromDpi(144) == 1.5 && PillChatMeasure.ScaleFromDpi(0) == 0, "DPI converts to scale and zero stays invalid");
    }

    private static void Samples()
    {
        Check(PillChatMeasure.CoverageSamples(default).Count == 0, "An invalid textbox has no sample points");
        PillRect textbox = new PillRect(1000, 800, 1200, 860);
        IReadOnlyList<KeyValuePair<int, int>> points = PillChatMeasure.CoverageSamples(textbox);
        Check(points.Count == 6, "Six sample points are used");
        foreach (KeyValuePair<int, int> p in points)
            Check(p.Key >= textbox.Left && p.Key < textbox.Right && p.Value >= textbox.Top && p.Value < textbox.Bottom, "Every sample point lies inside the textbox");
        Check(points[0].Key == 1100 && points[0].Value == 830, "The first sample is the centre");
        Check(points[5].Key == 1100 && points[5].Value == 855, "The last sample is the lower centre where the pill sits");

        IReadOnlyList<KeyValuePair<int, int>> tiny = PillChatMeasure.CoverageSamples(new PillRect(0, 0, 2, 2));
        foreach (KeyValuePair<int, int> p in tiny)
            Check(p.Key >= 0 && p.Key < 2 && p.Value >= 0 && p.Value < 2, "A tiny textbox keeps samples inside");
    }

    private static void Equality()
    {
        PillChatMeasurement a = PillChatMeasure.Build(Reading())!;
        PillChatMeasurement b = PillChatMeasure.Build(Reading())!;
        Check(PillChatMeasure.SameAs(a, b) && PillChatMeasure.SameAs(null, null), "Equal measurements are the same");
        Check(!PillChatMeasure.SameAs(a, null) && !PillChatMeasure.SameAs(null, a), "A measurement differs from none");

        PillChatReading moved = Reading();
        moved.Textbox = new PillRect(1046, 780, 1844, 818);
        Check(!PillChatMeasure.SameAs(a, PillChatMeasure.Build(moved)), "A moved textbox differs");
        PillChatReading covered = Reading();
        covered.CoveredByAnotherWindow = true;
        Check(!PillChatMeasure.SameAs(a, PillChatMeasure.Build(covered)), "Covering differs");
        PillChatReading minimized = Reading();
        minimized.OwnerMinimized = true;
        Check(!PillChatMeasure.SameAs(a, PillChatMeasure.Build(minimized)), "Minimizing differs");
        PillChatReading dpi = Reading();
        dpi.DpiScale = 2.0;
        Check(!PillChatMeasure.SameAs(a, PillChatMeasure.Build(dpi)), "A DPI change differs");
        PillChatReading monitor = Reading();
        monitor.WorkArea = new PillRect(1920, 0, 3840, 1040);
        Check(!PillChatMeasure.SameAs(a, PillChatMeasure.Build(monitor)), "A monitor change differs");
        PillChatReading draft = Reading();
        draft.Draft = PillDraftKind.HasText;
        draft.DraftLines = new[] { new PillRect(1050, 785, 1300, 800) };
        Check(!PillChatMeasure.SameAs(a, PillChatMeasure.Build(draft)), "A new draft differs");
    }

    private static void Cache()
    {
        PillMeasurementCache cache = new PillMeasurementCache();
        Check(cache.Get(0) == null, "An empty cache has no measurement");
        PillChatMeasurement m = PillChatMeasure.Build(Reading())!;
        cache.Set(m, 1000);
        Check(ReferenceEquals(cache.Get(1000), m) && ReferenceEquals(cache.Get(2500), m), "A fresh measurement is returned up to the maximum age");
        Check(cache.Get(2501) == null, "A stale measurement counts as none");
        Check(cache.Get(999) == null, "A clock that went backwards counts as none");
        Check(ReferenceEquals(cache.Get(3000, 2000), m) && cache.Get(3001, 2000) == null, "The maximum age can be overridden");
        cache.Set(null, 1100);
        Check(cache.Get(1100) == null, "Setting none clears the measurement");

        // GetOrRecent: fresh measurement first, then the last good one for a grace period (slow or failed reads must not hide the pill).
        PillMeasurementCache grace = new PillMeasurementCache();
        Check(grace.GetOrRecent(0, 10000, 30000) == null, "An empty cache has no recent measurement");
        grace.Set(m, 1000);
        Check(ReferenceEquals(grace.GetOrRecent(1000, 10000, 30000), m) && ReferenceEquals(grace.GetOrRecent(11000, 10000, 30000), m), "A fresh measurement is returned");
        Check(ReferenceEquals(grace.GetOrRecent(20000, 10000, 30000), m) && ReferenceEquals(grace.GetOrRecent(31000, 10000, 30000), m), "The last good measurement is kept for the grace period");
        Check(grace.GetOrRecent(31001, 10000, 30000) == null, "The last good measurement expires after the grace period");
        Check(grace.GetOrRecent(999, 10000, 30000) == null, "A clock that went backwards counts as none");
        grace.Set(null, 5000);
        Check(grace.Get(5000) == null && ReferenceEquals(grace.GetOrRecent(5000, 10000, 30000), m), "A failed read does not remove the last good measurement during grace");
        Check(grace.GetOrRecent(40000, 10000, 10000) == null, "Idle grace is short");
        PillChatMeasurement m2 = PillChatMeasure.Build(Reading())!;
        grace.Set(m2, 6000);
        Check(ReferenceEquals(grace.GetOrRecent(6000, 10000, 30000), m2), "A new successful read replaces the old one");
    }

    private static void Poller()
    {
        PillMeasurementCache cache = new PillMeasurementCache();
        PillChatReading? next = Reading();
        bool throws = false;
        PillChatPoller poller = new PillChatPoller(() =>
        {
            if (throws) throw new InvalidOperationException("stale element");
            return next;
        }, cache);

        Check(poller.Poll(0) && cache.Get(0) != null, "The first measurement is a change");
        Check(!poller.Poll(250) && cache.Get(250) != null, "An unchanged measurement is not a change and stays fresh");
        next = Reading();
        next.Textbox = new PillRect(1046, 700, 1844, 818);
        Check(poller.Poll(500), "A moved textbox is a change");
        throws = true;
        Check(poller.Poll(750) && cache.Get(750) == null, "A throwing reader hides the pill as a change");
        Check(!poller.Poll(1000) && cache.Get(1000) == null, "Staying unmeasurable is not another change");
        throws = false;
        next = null;
        Check(!poller.Poll(1250) && cache.Get(1250) == null, "A reader returning nothing stays unmeasurable");
        next = Reading();
        Check(poller.Poll(1500) && cache.Get(1500) != null, "Measuring again after a gap is a change");
        bool refused = false;
        try { _ = new PillChatPoller(null!, cache); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "A poller needs a reader");
    }

    internal static int Run()
    {
        try
        {
            Build();
            RealisticPlacement();
            Conversion();
            Samples();
            Equality();
            Cache();
            Poller();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
        Console.WriteLine("PASS: pill textbox measurer logic, " + assertions + " assertions; no window, UI automation or microphone used");
        return 0;
    }
}
