#nullable enable
using System;

namespace VsCopilotChatVoice.Pill;

// Device-pixel measurements of the originating chat, taken by the host's measurer (which reads the real window). Null
// TextboxBounds means the prompt textbox could not be found or measured. TextboxBounds is the prompt textbox only, never
// the whole chat tool window.
internal sealed class PillChatMeasurement
{
    internal PillRect? TextboxBounds { get; set; }
    internal int? ControlsTop { get; set; }
    // False when the draft was not measured; the pill is then hidden rather than risk covering draft text.
    internal bool DraftKnown { get; set; }
    // Bottom edge of the last draft line; null with DraftKnown true means the textbox holds no draft text.
    internal int? DraftBottom { get; set; }
    internal bool OutsideTextbox { get; set; }
    internal PillRect OwnerBounds { get; set; }
    internal PillRect MonitorWorkArea { get; set; }
    internal double DpiScale { get; set; } = 1.0;
    internal bool OwnerMinimized { get; set; }
    internal bool CoveredByAnotherWindow { get; set; }
}

// Pure translation of measurements into the placement input: the allowed drawing area is the owner window intersected
// with the work area of the monitor it is on, and a textbox that is not fully inside that area (scrolled or clipped
// out of view) counts as not visible, so the pill hides instead of floating over a clipped control.
internal static class PillAnchorMapper
{
    internal static PillPlacementInput? ToPlacementInput(PillChatMeasurement? measurement)
    {
        if (measurement == null || !measurement.TextboxBounds.HasValue) return null;

        PillRect textbox = measurement.TextboxBounds.Value;
        PillRect visible = Intersect(measurement.OwnerBounds, measurement.MonitorWorkArea);
        return new PillPlacementInput
        {
            Anchor = textbox,
            ControlsTop = measurement.ControlsTop,
            DraftKnown = measurement.DraftKnown,
            DraftBottom = measurement.DraftBottom,
            OutsideTextbox = measurement.OutsideTextbox,
            VisibleArea = visible,
            AnchorVisible = visible.IsValid && visible.Contains(textbox),
            OwnerMinimized = measurement.OwnerMinimized,
            CoveredByAnotherWindow = measurement.CoveredByAnotherWindow,
            DpiScale = measurement.DpiScale,
        };
    }

    // An empty or inverted result is returned as default (invalid), never as a rectangle with negative size.
    internal static PillRect Intersect(PillRect a, PillRect b)
    {
        if (!a.IsValid || !b.IsValid) return default;
        int left = Math.Max(a.Left, b.Left);
        int top = Math.Max(a.Top, b.Top);
        int right = Math.Min(a.Right, b.Right);
        int bottom = Math.Min(a.Bottom, b.Bottom);
        return right > left && bottom > top ? new PillRect(left, top, right, bottom) : default;
    }
}
