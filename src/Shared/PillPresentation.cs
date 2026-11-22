#nullable enable
using System;
using System.Globalization;

namespace VsCopilotChatVoice.Pill;

// Pure, UI-free pill logic for Phase 4b: what the pill says, where it may be drawn, and how its colors are resolved.
// Nothing here touches WPF, native windows, the microphone or settings storage, and nothing is wired into production.
// Serialize all calls on one dispatcher. Time is a caller-supplied monotonic millisecond count so tests are deterministic.
// Unlike VoiceType's compact overlay (primary-screen bottom-centre, silent color fallback), placement is relative to the
// originating chat and a pill that cannot be placed safely is hidden, and invalid appearance settings are reported.

internal enum PillState { Hidden, Starting, Listening, Transcribing, Committing, Cancelled, Error, ClipboardFallback, TranscriptionComplete }

internal enum PillFailure
{
    None, Silence, NoRecognizedText, Timeout, ModelInvalid, ModelMissing, DeviceLost, WorkerFailure,
    RecordingBusy, ReadAloudActive, ChatResponding, OutputTooLarge, ClipboardFailed, TooShort,
}

internal enum PillHint { None, ReleaseToStop, PressToStop }

internal sealed class PillPresentation
{
    internal PillPresentation(PillState state, PillFailure failure, Guid requestId, double level, PillHint hint, long expiresAtMilliseconds)
    {
        State = state;
        Failure = failure;
        RequestId = requestId;
        Level = level;
        Hint = hint;
        ExpiresAtMilliseconds = expiresAtMilliseconds;
    }

    internal PillState State { get; }
    internal PillFailure Failure { get; }
    internal Guid RequestId { get; }
    // Normalized 0..1 amplitude; only non-zero while Listening.
    internal double Level { get; }
    internal PillHint Hint { get; }
    // Monotonic expiry of a notice; long.MaxValue for states that persist until the operation ends.
    internal long ExpiresAtMilliseconds { get; }
    internal bool IsVisible => State != PillState.Hidden;
    internal bool IsActive => State == PillState.Starting || State == PillState.Listening || State == PillState.Transcribing || State == PillState.Committing;
    internal bool IsNotice => State == PillState.Cancelled || State == PillState.Error || State == PillState.ClipboardFallback || State == PillState.TranscriptionComplete;
    // Esc cancels an active operation of this instance, except while the commit is in flight (it cannot be undone, so a cancel
    // acknowledgement would be false).
    internal bool EscCancels => IsActive && State != PillState.Committing;
}

// Serialized pill state machine. Every call names its request; results for other or finished requests are ignored,
// and a second operation cannot start while one is active. Errors and clipboard fallbacks last at least ten seconds
// and a cancellation acknowledgement three. Only a user-initiated Start or Reject supersedes an unexpired notice; passive
// events (Abandon) never drop an error or clipboard notice early, and Shutdown drops everything.
internal sealed class PillModel
{
    internal const long ErrorNoticeMilliseconds = 10_000;
    internal const long ClipboardNoticeMilliseconds = 10_000;
    internal const long CancelNoticeMilliseconds = 3_000;
    internal const long TranscriptionNoticeMilliseconds = 3_000;

    private static readonly PillPresentation HiddenPresentation = new PillPresentation(PillState.Hidden, PillFailure.None, Guid.Empty, 0, PillHint.None, long.MaxValue);
    private bool shutdown;

    internal PillPresentation Current { get; private set; } = HiddenPresentation;

    private static long Expiry(long now, long duration) => now > long.MaxValue - duration ? long.MaxValue : now + duration;

    private static void RequireId(Guid requestId)
    {
        if (requestId == Guid.Empty) throw new ArgumentException("A request id is required.", nameof(requestId));
    }

    private bool Matches(Guid requestId, PillState state) => !shutdown && Current.RequestId == requestId && Current.State == state;

    private void Set(PillState state, PillFailure failure, Guid id, double level, PillHint hint, long expires) =>
        Current = new PillPresentation(state, failure, id, level, hint, expires);

    internal bool Start(Guid requestId, PillHint hint, long now)
    {
        RequireId(requestId);
        if (shutdown || Current.IsActive) return false;
        Set(PillState.Starting, PillFailure.None, requestId, 0, hint, long.MaxValue);
        return true;
    }

    internal bool TranscriptionComplete(Guid requestId, long now)
    {
        if (!Matches(requestId, PillState.Transcribing)) return false;
        Set(PillState.TranscriptionComplete, PillFailure.None, requestId, 0, PillHint.None, Expiry(now, TranscriptionNoticeMilliseconds));
        return true;
    }

    // Starting mic ends only when capture is actually ready.
    internal bool Ready(Guid requestId)
    {
        if (!Matches(requestId, PillState.Starting)) return false;
        Set(PillState.Listening, PillFailure.None, requestId, 0, Current.Hint, long.MaxValue);
        return true;
    }

    internal bool Level(Guid requestId, double level)
    {
        if (!Matches(requestId, PillState.Listening)) return false;
        double clamped = double.IsNaN(level) || double.IsInfinity(level) ? 0 : Math.Min(1, Math.Max(0, level));
        if (clamped == Current.Level) return false;
        Set(PillState.Listening, PillFailure.None, requestId, clamped, Current.Hint, long.MaxValue);
        return true;
    }

    internal bool Transcribing(Guid requestId)
    {
        if (!Matches(requestId, PillState.Listening)) return false;
        Set(PillState.Transcribing, PillFailure.None, requestId, 0, PillHint.None, long.MaxValue);
        return true;
    }

    internal bool Committing(Guid requestId)
    {
        if (!Matches(requestId, PillState.Transcribing)) return false;
        Set(PillState.Committing, PillFailure.None, requestId, 0, PillHint.None, long.MaxValue);
        return true;
    }

    internal bool Complete(Guid requestId)
    {
        if (!Matches(requestId, PillState.Committing)) return false;
        Current = HiddenPresentation;
        return true;
    }

    internal bool Cancel(Guid requestId, long now)
    {
        if (shutdown || !Current.IsActive || Current.State == PillState.Committing || Current.RequestId != requestId) return false;
        Set(PillState.Cancelled, PillFailure.None, requestId, 0, PillHint.None, Expiry(now, CancelNoticeMilliseconds));
        return true;
    }

    internal bool Fail(Guid requestId, PillFailure failure, long now)
    {
        if (failure == PillFailure.None) throw new ArgumentException("A failure kind is required.", nameof(failure));
        if (shutdown || !Current.IsActive || Current.RequestId != requestId) return false;
        // A too-short recording is a gentle brief notice, not an error that lingers.
        Set(PillState.Error, failure, requestId, 0, PillHint.None, Expiry(now, failure == PillFailure.TooShort ? CancelNoticeMilliseconds : ErrorNoticeMilliseconds));
        return true;
    }

    // The completed transcript was copied because the originating chat was unreachable or its draft changed.
    internal bool ClipboardCopied(Guid requestId, long now)
    {
        if (shutdown || Current.RequestId != requestId || (Current.State != PillState.Transcribing && Current.State != PillState.Committing)) return false;
        Set(PillState.ClipboardFallback, PillFailure.None, requestId, 0, PillHint.None, Expiry(now, ClipboardNoticeMilliseconds));
        return true;
    }

    // A start that was refused before it began (another instance recording, read-aloud active, chat responding, setup invalid)
    // is explained without a request. It never replaces the display of an operation that is still active.
    internal bool Reject(PillFailure failure, long now)
    {
        if (failure == PillFailure.None) throw new ArgumentException("A failure kind is required.", nameof(failure));
        if (shutdown || Current.IsActive) return false;
        Set(PillState.Error, failure, Guid.Empty, 0, PillHint.None, Expiry(now, ErrorNoticeMilliseconds));
        return true;
    }

    internal bool Tick(long now)
    {
        if (shutdown || !Current.IsNotice || now < Current.ExpiresAtMilliseconds) return false;
        Current = HiddenPresentation;
        return true;
    }

    // Focus loss, the owning window going away or an abandoned request: drop the operation or cancel acknowledgement without a
    // notice. An error or clipboard notice stays until it expires (placement hides it while the owner is unavailable), because
    // it may be the only confirmation that the transcript is on the clipboard.
    internal bool Abandon()
    {
        if (!Current.IsVisible || Current.State == PillState.Error || Current.State == PillState.ClipboardFallback) return false;
        Current = HiddenPresentation;
        return true;
    }

    internal void Shutdown()
    {
        shutdown = true;
        Current = HiddenPresentation;
    }
}

internal readonly struct PillRect
{
    internal PillRect(int left, int top, int right, int bottom)
    {
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
    }

    internal int Left { get; }
    internal int Top { get; }
    internal int Right { get; }
    internal int Bottom { get; }
    internal long Width => (long)Right - Left;
    internal long Height => (long)Bottom - Top;
    internal bool IsValid => Right > Left && Bottom > Top;
    internal bool Contains(PillRect inner) => inner.Left >= Left && inner.Top >= Top && inner.Right <= Right && inner.Bottom <= Bottom;
}

internal enum PillHideReason
{
    None, AnchorInvalid, AnchorUnavailable, DpiInvalid, PillSizeInvalid, NoRoom, OutsideVisibleArea, WouldCoverDraft, Occluded, DraftUnknown,
}

// Device-pixel inputs describing the originating chat textbox. VisibleArea is the part of the owning window and the
// monitor work area in which drawing is allowed (the caller intersects them), so multi-monitor and negative coordinates work.
internal sealed class PillPlacementInput
{
    internal PillRect Anchor { get; set; }
    internal int? ControlsTop { get; set; }
    // False (the default) means the draft was not measured; the pill is then hidden rather than risk covering draft text.
    // True with a null DraftBottom means the textbox is known to hold no draft text.
    internal bool DraftKnown { get; set; }
    internal int? DraftBottom { get; set; }
    // Geometry-only capture presentation never draws inside the prompt textbox.
    internal bool OutsideTextbox { get; set; }
    internal PillRect VisibleArea { get; set; }
    internal bool AnchorVisible { get; set; } = true;
    internal bool OwnerMinimized { get; set; }
    internal bool CoveredByAnotherWindow { get; set; }
    internal double DpiScale { get; set; } = 1.0;
    internal double PillWidthDip { get; set; }
    internal double PillHeightDip { get; set; }
}

internal readonly struct PillPlacementResult
{
    internal PillPlacementResult(PillRect bounds, PillHideReason reason)
    {
        Bounds = bounds;
        Reason = reason;
    }

    internal PillRect Bounds { get; }
    internal PillHideReason Reason { get; }
    internal bool Visible => Reason == PillHideReason.None;
}

internal static class PillPlacement
{
    internal const double MinimumDpiScale = 0.5;
    internal const double MaximumDpiScale = 8.0;
    internal const double MaximumPillDip = 2000;
    internal const double GapDip = 4;

    private static PillPlacementResult Hide(PillHideReason reason) => new PillPlacementResult(default, reason);

    private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);

    // Lower-centre of the chat textbox, above its controls row and below any existing draft text, as far inside the textbox
    // as possible (user decision 2026-11-22: going outside is acceptable when the textbox is too small). When it does not fit
    // inside, an empty draft centres the pill vertically on the textbox (it overhangs both edges; with a controls row it keeps
    // its gap above that row and overhangs the top only), and a draft in the way puts the pill just above the textbox. It is
    // never clipped, moved onto another window or pushed over the draft: anything outside the visible area is hidden.
    internal static PillPlacementResult Compute(PillPlacementInput input)
    {
        if (input == null) throw new ArgumentNullException(nameof(input));
        if (!Finite(input.DpiScale) || input.DpiScale < MinimumDpiScale || input.DpiScale > MaximumDpiScale) return Hide(PillHideReason.DpiInvalid);
        if (!Finite(input.PillWidthDip) || !Finite(input.PillHeightDip) || input.PillWidthDip <= 0 || input.PillHeightDip <= 0 ||
            input.PillWidthDip > MaximumPillDip || input.PillHeightDip > MaximumPillDip) return Hide(PillHideReason.PillSizeInvalid);
        PillRect anchor = input.Anchor;
        if (!anchor.IsValid) return Hide(PillHideReason.AnchorInvalid);
        if (input.OwnerMinimized || !input.AnchorVisible) return Hide(PillHideReason.AnchorUnavailable);
        if (!input.VisibleArea.IsValid) return Hide(PillHideReason.OutsideVisibleArea);
        if (!input.OutsideTextbox && !input.DraftKnown) return Hide(PillHideReason.DraftUnknown);

        long bottomEdge = anchor.Bottom;
        if (input.ControlsTop.HasValue)
        {
            int controls = input.ControlsTop.Value;
            if (controls <= anchor.Top || controls > anchor.Bottom) return Hide(PillHideReason.AnchorInvalid);
            bottomEdge = controls;
        }

        long width = (long)Math.Ceiling(input.PillWidthDip * input.DpiScale);
        long height = (long)Math.Ceiling(input.PillHeightDip * input.DpiScale);
        long gap = (long)Math.Round(GapDip * input.DpiScale);
        long top = bottomEdge - gap - height;
        if (width > anchor.Width) return Hide(PillHideReason.NoRoom);
        long left = anchor.Left + (anchor.Width - width) / 2;
        if (input.OutsideTextbox) top = (long)anchor.Top - gap - height;
        else if (top < anchor.Top || (input.DraftBottom.HasValue && top < input.DraftBottom.Value))
        {
            if (input.DraftBottom.HasValue) top = (long)anchor.Top - gap - height;
            else
            {
                long centred = anchor.Top + (anchor.Height - height) / 2;
                top = input.ControlsTop.HasValue ? Math.Min(centred, top) : centred;
            }
        }

        PillRect bounds = new PillRect(checked((int)left), checked((int)top), checked((int)(left + width)), checked((int)(top + height)));
        if (!input.VisibleArea.Contains(bounds)) return Hide(PillHideReason.OutsideVisibleArea);
        if (input.CoveredByAnotherWindow) return Hide(PillHideReason.Occluded);
        return new PillPlacementResult(bounds, PillHideReason.None);
    }
}

// Resolved pill colors. Invalid settings are reported in Problem and the documented default look is used explicitly
// (SettingsValid false), so a caller must surface the problem rather than silently accept the default. In High Contrast the
// pill uses system colors and ignores the configured color.
internal sealed class PillAppearanceResult
{
    internal PillAppearanceResult(uint argb, double opacity, bool useSystemColors, string? problem)
    {
        Argb = argb;
        Opacity = opacity;
        UseSystemColors = useSystemColors;
        Problem = problem;
    }

    internal uint Argb { get; }
    internal double Opacity { get; }
    internal bool UseSystemColors { get; }
    internal string? Problem { get; }
    internal bool SettingsValid => Problem == null;
}

internal static class PillAppearance
{
    internal const uint DefaultArgb = 0xFF283593;
    internal const double DefaultOpacity = 0.7;
    internal const double MinimumOpacity = 0.2;

    // Accepts only "#RRGGBB" or "#AARRGGBB" hexadecimal text; no names, whitespace or other formats.
    internal static bool TryParseColor(string? text, out uint argb)
    {
        argb = 0;
        if (text == null || text.Length == 0 || text[0] != '#') return false;
        string digits = text.Substring(1);
        if (digits.Length != 6 && digits.Length != 8) return false;
        if (!uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint value)) return false;
        argb = digits.Length == 6 ? 0xFF000000 | value : value;
        return true;
    }

    internal static PillAppearanceResult Resolve(string? colorText, double opacity, bool highContrast)
    {
        string? problem = null;
        uint color = DefaultArgb;
        if (TryParseColor(colorText, out uint parsed)) color = parsed;
        else problem = "The pill color must be #RRGGBB or #AARRGGBB.";

        double resolvedOpacity = DefaultOpacity;
        if (!double.IsNaN(opacity) && !double.IsInfinity(opacity) && opacity >= MinimumOpacity && opacity <= 1.0) resolvedOpacity = opacity;
        else problem = problem == null ? "The pill opacity must be between 0.2 and 1." : problem + " The pill opacity must be between 0.2 and 1.";

        // An explicit alpha in the color is scaled by the opacity setting; the result may not fall below the opacity floor,
        // otherwise a valid-looking setting would produce an invisible pill.
        if (((color >> 24) & 0xFF) / 255.0 * resolvedOpacity < MinimumOpacity)
        {
            problem = problem == null ? "The pill color is too transparent." : problem + " The pill color is too transparent.";
            color = DefaultArgb;
        }

        // High Contrast draws with opaque system colors; the configured color and opacity are not applied.
        if (highContrast) return new PillAppearanceResult(0xFF000000 | (color & 0x00FFFFFF), 1.0, true, problem);

        double alpha = ((color >> 24) & 0xFF) / 255.0 * resolvedOpacity;
        uint combined = ((uint)Math.Round(alpha * 255.0) << 24) | (color & 0x00FFFFFF);
        return new PillAppearanceResult(combined, resolvedOpacity, false, problem);
    }
}
