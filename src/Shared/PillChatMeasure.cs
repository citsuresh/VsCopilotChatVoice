#nullable enable
using System;
using System.Collections.Generic;

namespace VsCopilotChatVoice.Pill;

internal enum PillDraftKind
{
    // The draft could not be read (no text pattern, scrolled out of view): the pill hides rather than risk covering it.
    Unknown,
    Empty,
    HasText,
}

// One raw, device-pixel reading of the originating chat window taken by the host's native reader. It holds geometry and
// flags only, never draft text. Textbox is the prompt textbox host only (null when it could not be found or measured).
internal sealed class PillChatReading
{
    internal PillRect? Textbox { get; set; }
    internal PillDraftKind Draft { get; set; }
    internal bool OutsideTextbox { get; set; }
    // Bounding rectangles of the visible draft text lines (read-only UI Automation text ranges).
    internal IReadOnlyList<PillRect> DraftLines { get; set; } = Array.Empty<PillRect>();
    internal PillRect Owner { get; set; }
    internal PillRect WorkArea { get; set; }
    internal double DpiScale { get; set; }
    internal bool OwnerMinimized { get; set; }
    internal bool CoveredByAnotherWindow { get; set; }
}

// Pure translation of raw readings into measurements, plus the sampling and equality helpers the host needs. Nothing here
// touches a window, so it is covered by --pill-measure-probe. The pill is anchored to the prompt textbox only: the controls
// row (attach, model picker, mic, send) lies below the textbox in the real chat, so ControlsTop stays null and the pill's
// lower edge is the textbox bottom.
internal static class PillChatMeasure
{
    private const double MaximumCoordinate = 1_000_000_000;
    private const int SampleInset = 4;

    // Null when the textbox was not measured, which hides the pill.
    internal static PillChatMeasurement? Build(PillChatReading? reading)
    {
        if (reading == null || !reading.Textbox.HasValue || !reading.Textbox.Value.IsValid) return null;

        bool draftKnown = false;
        int? draftBottom = null;
        switch (reading.Draft)
        {
            case PillDraftKind.Empty:
                draftKnown = true;
                break;
            case PillDraftKind.HasText:
                IReadOnlyList<PillRect>? lines = reading.DraftLines;
                if (lines != null)
                    foreach (PillRect line in lines)
                        if (line.IsValid && (!draftBottom.HasValue || line.Bottom > draftBottom.Value)) draftBottom = line.Bottom;
                // Text with no measurable line (for example scrolled out of view) stays unknown.
                draftKnown = draftBottom.HasValue;
                break;
        }

        return new PillChatMeasurement
        {
            TextboxBounds = reading.Textbox,
            ControlsTop = null,
            DraftKnown = draftKnown,
            DraftBottom = draftBottom,
            OutsideTextbox = reading.OutsideTextbox,
            OwnerBounds = reading.Owner,
            MonitorWorkArea = reading.WorkArea,
            DpiScale = reading.DpiScale,
            OwnerMinimized = reading.OwnerMinimized,
            CoveredByAnotherWindow = reading.CoveredByAnotherWindow,
        };
    }

    // Converts a UI Automation floating-point rectangle (left, top, width, height) to whole device pixels, rounding outwards.
    // Empty, infinite, NaN or absurd values are refused.
    internal static PillRect? FromBounds(double left, double top, double width, double height)
    {
        if (!Finite(left) || !Finite(top) || !Finite(width) || !Finite(height) || width <= 0 || height <= 0) return null;
        double right = left + width;
        double bottom = top + height;
        if (Math.Abs(left) > MaximumCoordinate || Math.Abs(top) > MaximumCoordinate || Math.Abs(right) > MaximumCoordinate || Math.Abs(bottom) > MaximumCoordinate) return null;
        PillRect rect = new PillRect((int)Math.Floor(left), (int)Math.Floor(top), (int)Math.Ceiling(right), (int)Math.Ceiling(bottom));
        return rect.IsValid ? rect : (PillRect?)null;
    }

    private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    // 96 DPI is 1.0; an unreadable (zero) DPI gives 0, which placement refuses (DpiInvalid) so the pill hides.
    internal static double ScaleFromDpi(uint dpi) => dpi == 0 ? 0 : dpi / 96.0;

    // Points inside the textbox (centre, four inset corners and the lower centre where the pill sits) at which the host asks
    // which window is on top. Coordinates are device pixels.
    internal static IReadOnlyList<KeyValuePair<int, int>> CoverageSamples(PillRect textbox)
    {
        if (!textbox.IsValid) return Array.Empty<KeyValuePair<int, int>>();
        int inset = (int)Math.Min(SampleInset, Math.Min(textbox.Width, textbox.Height) / 4);
        int left = textbox.Left + inset;
        int top = textbox.Top + inset;
        int right = textbox.Right - inset - 1;
        int bottom = textbox.Bottom - inset - 1;
        int centreX = (int)(textbox.Left + textbox.Width / 2);
        int centreY = (int)(textbox.Top + textbox.Height / 2);
        return new[]
        {
            new KeyValuePair<int, int>(centreX, centreY),
            new KeyValuePair<int, int>(left, top),
            new KeyValuePair<int, int>(right, top),
            new KeyValuePair<int, int>(left, bottom),
            new KeyValuePair<int, int>(right, bottom),
            new KeyValuePair<int, int>(centreX, bottom),
        };
    }

    // True when nothing placement-relevant differs, so the host redraws only when something actually moved.
    internal static bool SameAs(PillChatMeasurement? a, PillChatMeasurement? b)
    {
        if (a == null || b == null) return a == null && b == null;
        return SameRect(a.TextboxBounds, b.TextboxBounds) && a.ControlsTop == b.ControlsTop && a.DraftKnown == b.DraftKnown &&
            a.DraftBottom == b.DraftBottom && a.OutsideTextbox == b.OutsideTextbox && SameRect(a.OwnerBounds, b.OwnerBounds) && SameRect(a.MonitorWorkArea, b.MonitorWorkArea) &&
            a.DpiScale.Equals(b.DpiScale) && a.OwnerMinimized == b.OwnerMinimized && a.CoveredByAnotherWindow == b.CoveredByAnotherWindow;
    }

    private static bool SameRect(PillRect? a, PillRect? b)
    {
        if (!a.HasValue || !b.HasValue) return a.HasValue == b.HasValue;
        return SameRect(a.Value, b.Value);
    }

    private static bool SameRect(PillRect a, PillRect b) => a.Left == b.Left && a.Top == b.Top && a.Right == b.Right && a.Bottom == b.Bottom;
}

// Latest measurement shared between the measuring thread and the host dispatcher. A measurement older than the maximum age
// (a stalled reader, a frozen chat) counts as none, so the pill hides instead of drawing at an out-of-date position.
internal sealed class PillMeasurementCache
{
    internal const long DefaultMaximumAgeMilliseconds = 1500;

    private readonly object gate = new object();
    private PillChatMeasurement? current;
    private long stamp;
    // The last measurement that actually succeeded, kept even after a later read fails or takes too long.
    private PillChatMeasurement? lastGood;
    private long lastGoodStamp;

    internal void Set(PillChatMeasurement? measurement, long now)
    {
        lock (gate)
        {
            current = measurement;
            stamp = now;
            if (measurement != null) { lastGood = measurement; lastGoodStamp = now; }
        }
    }

    // Reading the chat through UI Automation takes seconds on a busy machine, so a strict 1.5 s age hides the pill between reads (it
    // appeared late and vanished while recording). This returns the current measurement while it is fresh enough, and otherwise the
    // last good one for a further grace period, so a slow or failed read does not remove the pill. A measurement that is older than
    // the grace period counts as none. The layout of the chat rarely changes within seconds, and any new successful read replaces it.
    internal PillChatMeasurement? GetOrRecent(long now, long freshMilliseconds, long graceMilliseconds)
    {
        lock (gate)
        {
            if (current != null)
            {
                long age = now - stamp;
                if (age >= 0 && age <= freshMilliseconds) return current;
            }
            if (lastGood == null) return null;
            long goodAge = now - lastGoodStamp;
            return goodAge < 0 || goodAge > graceMilliseconds ? null : lastGood;
        }
    }

    internal PillChatMeasurement? Get(long now, long maximumAgeMilliseconds = DefaultMaximumAgeMilliseconds)
    {
        lock (gate)
        {
            if (current == null) return null;
            long age = now - stamp;
            return age < 0 || age > maximumAgeMilliseconds ? null : current;
        }
    }
}

// One poll step of the measuring thread, clock-free like PillLevelPoller: reads, builds, stores in the cache and reports
// whether the placement-relevant measurement changed (including appearing or disappearing) so the host can redraw. A reader
// that throws counts as "not measurable" and hides the pill; it never ends the loop.
internal sealed class PillChatPoller
{
    private readonly Func<PillChatReading?> read;
    private readonly PillMeasurementCache cache;
    private PillChatMeasurement? last;

    internal PillChatPoller(Func<PillChatReading?> read, PillMeasurementCache cache)
    {
        this.read = read ?? throw new ArgumentNullException(nameof(read));
        this.cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    internal bool Poll(long now)
    {
        PillChatMeasurement? measurement;
        try { measurement = PillChatMeasure.Build(read()); }
        catch (Exception) { measurement = null; }
        cache.Set(measurement, now);
        bool changed = !PillChatMeasure.SameAs(last, measurement);
        last = measurement;
        return changed;
    }
}
