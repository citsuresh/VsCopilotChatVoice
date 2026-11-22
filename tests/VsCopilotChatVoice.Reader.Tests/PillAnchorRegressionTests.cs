#nullable enable
using System;
using VsCopilotChatVoice.Pill;

// Exercises the pure measurement-to-placement mapping and its end-to-end result through PillPlacement: the pill is centred
// on the prompt textbox (never the whole chat panel) and hidden whenever the textbox is clipped, covered or unmeasured.
internal static class PillAnchorRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static PillChatMeasurement Chat() => new PillChatMeasurement
    {
        TextboxBounds = new PillRect(1000, 800, 1600, 960),
        ControlsTop = 925,
        DraftKnown = true,
        OwnerBounds = new PillRect(950, 0, 1930, 1017),
        MonitorWorkArea = new PillRect(0, 0, 1920, 1040),
        DpiScale = 1.0,
    };

    private static PillPlacementResult Place(PillChatMeasurement measurement, double widthDip, double heightDip = 44)
    {
        PillPlacementInput? input = PillAnchorMapper.ToPlacementInput(measurement);
        Check(input != null, "A measured textbox maps to an input");
        input!.PillWidthDip = widthDip;
        input.PillHeightDip = heightDip;
        return PillPlacement.Compute(input);
    }

    private static void Mapping()
    {
        Check(PillAnchorMapper.ToPlacementInput(null) == null, "No measurement maps to null");
        PillChatMeasurement none = Chat();
        none.TextboxBounds = null;
        Check(PillAnchorMapper.ToPlacementInput(none) == null, "An unmeasured textbox maps to null so the pill hides");

        PillPlacementInput input = PillAnchorMapper.ToPlacementInput(Chat())!;
        Check(input.Anchor.Left == 1000 && input.Anchor.Right == 1600 && input.Anchor.Top == 800 && input.Anchor.Bottom == 960, "The anchor is the textbox bounds only");
        Check(input.ControlsTop == 925 && input.DraftKnown && input.DraftBottom == null && input.DpiScale == 1.0, "Controls row, draft and DPI are carried over");
        Check(input.VisibleArea.Left == 950 && input.VisibleArea.Right == 1920 && input.VisibleArea.Bottom == 1017 && input.AnchorVisible, "Visible area is the owner intersected with the work area");

        Check(PillAnchorMapper.Intersect(new PillRect(0, 0, 10, 10), new PillRect(10, 0, 20, 10)).IsValid == false, "Touching rectangles do not intersect");
        Check(PillAnchorMapper.Intersect(default, new PillRect(0, 0, 10, 10)).IsValid == false, "An invalid rectangle does not intersect");
        PillRect negative = PillAnchorMapper.Intersect(new PillRect(-1920, 0, 0, 1080), new PillRect(-1000, 100, 500, 900));
        Check(negative.Left == -1000 && negative.Right == 0 && negative.Top == 100 && negative.Bottom == 900, "Negative monitor coordinates intersect correctly");
    }

    private static void Centring()
    {
        PillPlacementResult compact = Place(Chat(), 180);
        Check(compact.Visible, "The compact pill fits in the textbox");
        long centre = compact.Bounds.Left + compact.Bounds.Width / 2;
        Check(centre == 1300, "The compact pill is centred on the textbox (x 1300), not on the owner window");
        Check(compact.Bounds.Bottom <= 925 - 4 && compact.Bounds.Top >= 800, "The pill sits inside the textbox above the controls row");

        PillPlacementResult message = Place(Chat(), 300);
        Check(message.Visible && message.Bounds.Left + message.Bounds.Width / 2 == 1300, "The message pill is centred on the textbox too");

        PillChatMeasurement scaled = Chat();
        scaled.DpiScale = 1.5;
        PillPlacementResult atScale = Place(scaled, 180);
        Check(atScale.Visible && atScale.Bounds.Width == 270 && atScale.Bounds.Left + atScale.Bounds.Width / 2 == 1300, "DPI scale sizes the pill and keeps it centred");
    }

    private static void Hiding()
    {
        PillChatMeasurement clipped = Chat();
        clipped.TextboxBounds = new PillRect(1000, 800, 1600, 1100);
        Check(PillAnchorMapper.ToPlacementInput(clipped)!.AnchorVisible == false && !Place(clipped, 180).Visible, "A textbox clipped by the owner or monitor hides the pill");

        PillChatMeasurement outside = Chat();
        outside.TextboxBounds = new PillRect(2000, 800, 2500, 960);
        Check(!Place(outside, 180).Visible, "A textbox outside the visible area hides the pill");

        PillChatMeasurement disjoint = Chat();
        disjoint.OwnerBounds = new PillRect(5000, 0, 6000, 1000);
        PillPlacementInput disjointInput = PillAnchorMapper.ToPlacementInput(disjoint)!;
        Check(!disjointInput.VisibleArea.IsValid && !disjointInput.AnchorVisible && !Place(disjoint, 180).Visible, "An owner off the monitor hides the pill");

        PillChatMeasurement minimized = Chat();
        minimized.OwnerMinimized = true;
        Check(!Place(minimized, 180).Visible, "A minimized owner hides the pill");

        PillChatMeasurement covered = Chat();
        covered.CoveredByAnotherWindow = true;
        Check(Place(covered, 180).Reason == PillHideReason.Occluded, "A covered owner hides the pill");

        PillChatMeasurement unknown = Chat();
        unknown.DraftKnown = false;
        Check(Place(unknown, 180).Reason == PillHideReason.DraftUnknown, "An unmeasured draft hides the pill");

        PillChatMeasurement draft = Chat();
        draft.DraftBottom = 900;
        Check(Place(draft, 180).Visible && Place(draft, 180).Bounds.Bottom == 800 - 4, "A draft in the way puts the pill just above the textbox");

        PillChatMeasurement badDpi = Chat();
        badDpi.DpiScale = 0;
        Check(Place(badDpi, 180).Reason == PillHideReason.DpiInvalid, "An invalid DPI hides the pill");

        PillChatMeasurement narrow = Chat();
        narrow.TextboxBounds = new PillRect(1000, 800, 1100, 960);
        Check(Place(narrow, 180).Reason == PillHideReason.NoRoom, "A textbox narrower than the pill hides it");
    }

    internal static int Run()
    {
        try
        {
            Mapping();
            Centring();
            Hiding();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
        Console.WriteLine("PASS: synthetic pill anchor mapping, " + assertions + " assertions; no window, UI automation or microphone used");
        return 0;
    }
}
