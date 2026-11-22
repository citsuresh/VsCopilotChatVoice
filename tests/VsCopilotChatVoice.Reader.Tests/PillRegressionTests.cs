using System;
using VsCopilotChatVoice.Pill;

// Exercises the pure pill state machine, placement and appearance logic. No WPF, native window, microphone or settings is used.
internal static class PillRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static void States()
    {
        PillModel pill = new PillModel();
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        Check(!pill.Current.IsVisible && pill.Current.State == PillState.Hidden, "The pill starts hidden");
        Check(!pill.Ready(a) && !pill.Transcribing(a) && !pill.Complete(a) && !pill.Cancel(a, 0), "Nothing applies before a start");
        bool refused = false;
        try { pill.Start(Guid.Empty, PillHint.None, 0); } catch (ArgumentException) { refused = true; }
        Check(refused, "An empty request id is refused");

        Check(pill.Start(a, PillHint.ReleaseToStop, 100) && pill.Current.State == PillState.Starting, "Start shows Starting");
        Check(pill.Current.IsActive && pill.Current.EscCancels && pill.Current.Level == 0, "Starting is active and cancellable");
        Check(!pill.Start(b, PillHint.None, 101), "A second start is refused while one is active");
        Check(!pill.Level(a, 0.5) && !pill.Transcribing(a), "Level and Transcribing need Listening");
        Check(!pill.Ready(b) && pill.Current.State == PillState.Starting, "Ready for another request is ignored");
        Check(pill.Ready(a) && pill.Current.State == PillState.Listening && pill.Current.Hint == PillHint.ReleaseToStop, "Ready shows Listening with the hint");

        Check(pill.Level(a, 0.4) && pill.Current.Level == 0.4, "Level updates");
        Check(!pill.Level(a, 0.4), "An unchanged level reports no change");
        Check(pill.Level(a, 7) && pill.Current.Level == 1, "A level above one is clamped");
        Check(pill.Level(a, -3) && pill.Current.Level == 0, "A negative level is clamped");
        Check(pill.Level(a, 0.3) && pill.Level(a, double.NaN) && pill.Current.Level == 0, "NaN becomes zero");
        Check(pill.Level(a, 0.3) && pill.Level(a, double.PositiveInfinity) && pill.Current.Level == 0, "Infinity becomes zero");
        Check(!pill.Level(b, 0.9), "A level for another request is ignored");

        Check(pill.Transcribing(a) && pill.Current.State == PillState.Transcribing && pill.Current.Level == 0 && pill.Current.Hint == PillHint.None, "Transcribing clears level and hint");
        Check(!pill.Level(a, 0.5), "A late level after Transcribing is ignored");
        Check(!pill.Complete(a), "Complete needs Committing");
        Check(pill.Committing(a) && pill.Current.State == PillState.Committing && pill.Current.IsActive, "Committing is active");
        Check(!pill.Complete(b) && pill.Complete(a) && !pill.Current.IsVisible, "Complete hides the pill for its own request only");
        Check(!pill.Complete(a), "A repeated complete is ignored");
        Check(pill.Start(b, PillHint.PressToStop, 5) && pill.Current.RequestId == b, "A new start works after completion");
    }

    private static void Notices()
    {
        PillModel pill = new PillModel();
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        pill.Start(a, PillHint.None, 0);
        Check(pill.Fail(a, PillFailure.DeviceLost, 1000) && pill.Current.State == PillState.Error && pill.Current.Failure == PillFailure.DeviceLost, "Fail shows the error kind");
        Check(pill.Current.IsNotice && !pill.Current.IsActive && !pill.Current.EscCancels, "An error is a notice, not active");
        Check(!pill.Tick(10_999) && pill.Current.IsVisible, "An error lasts at least ten seconds");
        Check(pill.Tick(11_000) && !pill.Current.IsVisible, "An error expires at ten seconds");
        Check(!pill.Tick(99_000), "Tick on a hidden pill does nothing");

        pill.Start(a, PillHint.None, 0);
        pill.Ready(a);
        Check(pill.Cancel(a, 2000) && pill.Current.State == PillState.Cancelled && pill.Current.Failure == PillFailure.None, "Cancel shows the acknowledgement");
        Check(!pill.Tick(4_999) && pill.Tick(5_000), "A cancellation acknowledgement lasts three seconds");

        pill.Start(a, PillHint.None, 0);
        pill.Ready(a);
        pill.Transcribing(a);
        Check(pill.ClipboardCopied(a, 3000) && pill.Current.State == PillState.ClipboardFallback, "The clipboard fallback is shown after Transcribing");
        Check(!pill.Tick(12_999) && pill.Tick(13_000), "The clipboard notice lasts ten seconds");

        pill.Start(a, PillHint.None, 0);
        pill.Ready(a);
        pill.Transcribing(a);
        pill.Committing(a);
        Check(pill.ClipboardCopied(a, 0) && pill.Current.State == PillState.ClipboardFallback, "The clipboard fallback is shown after Committing");
        Check(!pill.ClipboardCopied(b, 0) && !pill.Fail(a, PillFailure.WorkerFailure, 0), "A notice cannot be failed or re-copied again");

        // A notice never blocks a new start, and a stale tick for the old notice cannot hide the new operation.
        Check(pill.Start(b, PillHint.None, 50), "A new start supersedes an unexpired notice");
        Check(!pill.Tick(1_000_000) && pill.Current.State == PillState.Starting, "Tick never hides an active operation");

        pill.Ready(b);
        Check(!pill.Fail(a, PillFailure.Silence, 0) && !pill.Cancel(a, 0) && pill.Current.State == PillState.Listening, "Failures and cancels for another request are ignored");
        Check(!pill.ClipboardCopied(b, 0), "The clipboard fallback is refused while Listening");
        Check(pill.Fail(b, PillFailure.Timeout, long.MaxValue - 5) && pill.Current.ExpiresAtMilliseconds == long.MaxValue, "An expiry near the maximum saturates");
        Check(!pill.Tick(long.MaxValue - 1) && pill.Current.State == PillState.Error, "A saturated notice does not expire early");
        Check(!pill.Abandon() && pill.Current.State == PillState.Error, "Abandon never drops an unexpired error notice");
        Check(pill.Tick(long.MaxValue) && !pill.Current.IsVisible, "A saturated notice expires at the maximum");

        // The commit cannot be undone, so it is not cancellable; a later cancel or result for it is ignored.
        pill.Start(a, PillHint.None, 0);
        pill.Ready(a);
        pill.Transcribing(a);
        pill.Committing(a);
        Check(!pill.Current.EscCancels && !pill.Cancel(a, 0) && pill.Current.State == PillState.Committing, "Cancel is refused while committing");
        Check(pill.Complete(a) && !pill.Cancel(a, 0) && !pill.Complete(a), "A cancel or repeat after completion is ignored");

        // A clipboard notice survives passive events and stale ids; only a user-initiated start or rejection supersedes it.
        pill.Start(a, PillHint.None, 0);
        pill.Ready(a);
        pill.Transcribing(a);
        pill.ClipboardCopied(a, 0);
        Check(!pill.Abandon() && pill.Current.State == PillState.ClipboardFallback, "Abandon never drops an unexpired clipboard notice");
        Check(!pill.Fail(b, PillFailure.Timeout, 0) && !pill.Cancel(b, 0) && !pill.Tick(9_999) && pill.Current.State == PillState.ClipboardFallback, "Stale ids and early ticks leave a notice alone");
        Check(pill.Reject(PillFailure.RecordingBusy, 100) && pill.Current.State == PillState.Error, "A user-initiated rejection supersedes a notice");
        pill.Abandon();
        pill.Tick(1_000_000);
        Check(!pill.Current.IsVisible, "The notice is gone after expiry");

        // Rejections before a start.
        PillModel fresh = new PillModel();
        Check(fresh.Reject(PillFailure.RecordingBusy, 100) && fresh.Current.State == PillState.Error && fresh.Current.RequestId == Guid.Empty, "A rejected start shows an error without a request");
        Check(fresh.Start(a, PillHint.None, 200), "A start replaces a rejection notice");
        Check(!fresh.Reject(PillFailure.ReadAloudActive, 300) && fresh.Current.State == PillState.Starting, "A rejection never replaces an active operation");
        bool refused = false;
        try { fresh.Reject(PillFailure.None, 0); } catch (ArgumentException) { refused = true; }
        Check(refused, "Reject needs a failure kind");
        refused = false;
        try { fresh.Fail(a, PillFailure.None, 0); } catch (ArgumentException) { refused = true; }
        Check(refused, "Fail needs a failure kind");

        // Abandon and shutdown.
        Check(fresh.Abandon() && !fresh.Current.IsVisible && !fresh.Abandon(), "Abandon hides without a notice, once");
        PillModel done = new PillModel();
        done.Start(a, PillHint.None, 0);
        done.Shutdown();
        Check(!done.Current.IsVisible && !done.Start(b, PillHint.None, 0) && !done.Reject(PillFailure.Timeout, 0) && !done.Ready(a), "Shutdown hides and blocks every later change");
    }

    private static PillPlacementInput Input() => new PillPlacementInput
    {
        Anchor = new PillRect(100, 500, 700, 620),
        ControlsTop = 590,
        DraftKnown = true,
        DraftBottom = 540,
        VisibleArea = new PillRect(0, 0, 1920, 1080),
        PillWidthDip = 160,
        PillHeightDip = 36,
    };

    private static void Placement()
    {
        PillPlacementResult ok = PillPlacement.Compute(Input());
        Check(ok.Visible && ok.Reason == PillHideReason.None, "A normal placement is visible");
        // Width 160, height 36, gap 4: top = 590 - 4 - 36 = 550, left = 100 + (600 - 160) / 2 = 320.
        Check(ok.Bounds.Left == 320 && ok.Bounds.Top == 550 && ok.Bounds.Right == 480 && ok.Bounds.Bottom == 586, "The pill is lower-centre above the controls");
        Check(ok.Bounds.Bottom <= 590 && ok.Bounds.Top >= 540, "The pill stays above the controls and below the draft");

        PillPlacementInput noControls = Input();
        noControls.ControlsTop = null;
        noControls.DraftBottom = null;
        Check(PillPlacement.Compute(noControls).Bounds.Bottom == 616, "Without a controls row the pill sits above the anchor bottom");

        PillPlacementInput dpi = Input();
        dpi.DpiScale = 2.0;
        PillPlacementResult scaled = PillPlacement.Compute(dpi);
        Check(scaled.Visible && scaled.Bounds.Bottom == 500 - 8 && scaled.Bounds.Height == 72, "At 200 percent the larger pill would cover the draft, so it sits just above the textbox");
        dpi.DraftBottom = 500;
        scaled = PillPlacement.Compute(dpi);
        Check(scaled.Visible && scaled.Bounds.Width == 320 && scaled.Bounds.Height == 72 && scaled.Bounds.Bottom == 590 - 8, "Size and gap scale with DPI");

        PillPlacementInput odd = Input();
        odd.Anchor = new PillRect(-1900, 200, -1300, 320);
        odd.ControlsTop = 290;
        odd.DraftBottom = 240;
        odd.VisibleArea = new PillRect(-1920, 0, 0, 1080);
        Check(PillPlacement.Compute(odd).Visible && PillPlacement.Compute(odd).Bounds.Left < 0, "A monitor left of the primary works with negative coordinates");

        foreach (double scale in new[] { 0.0, 0.1, 9.0, double.NaN, double.PositiveInfinity, -1 })
        {
            PillPlacementInput bad = Input();
            bad.DpiScale = scale;
            Check(PillPlacement.Compute(bad).Reason == PillHideReason.DpiInvalid, "An invalid DPI scale hides the pill: " + scale);
        }
        foreach (double size in new[] { 0.0, -5, double.NaN, 2500 })
        {
            PillPlacementInput bad = Input();
            bad.PillWidthDip = size;
            Check(PillPlacement.Compute(bad).Reason == PillHideReason.PillSizeInvalid, "An invalid pill width hides the pill: " + size);
            bad = Input();
            bad.PillHeightDip = size;
            Check(PillPlacement.Compute(bad).Reason == PillHideReason.PillSizeInvalid, "An invalid pill height hides the pill: " + size);
        }

        PillPlacementInput empty = Input();
        empty.Anchor = new PillRect(10, 10, 10, 50);
        Check(PillPlacement.Compute(empty).Reason == PillHideReason.AnchorInvalid, "An empty anchor hides the pill");
        empty = Input();
        empty.ControlsTop = 400;
        Check(PillPlacement.Compute(empty).Reason == PillHideReason.AnchorInvalid, "A controls row above the anchor hides the pill");
        empty = Input();
        empty.ControlsTop = 700;
        Check(PillPlacement.Compute(empty).Reason == PillHideReason.AnchorInvalid, "A controls row below the anchor hides the pill");

        PillPlacementInput minimized = Input();
        minimized.OwnerMinimized = true;
        Check(PillPlacement.Compute(minimized).Reason == PillHideReason.AnchorUnavailable, "A minimized owner hides the pill");
        minimized = Input();
        minimized.AnchorVisible = false;
        Check(PillPlacement.Compute(minimized).Reason == PillHideReason.AnchorUnavailable, "A scrolled-away anchor hides the pill");
        PillPlacementInput covered = Input();
        covered.CoveredByAnotherWindow = true;
        Check(PillPlacement.Compute(covered).Reason == PillHideReason.Occluded, "A covered anchor hides the pill rather than drawing over another window");

        PillPlacementInput narrow = Input();
        narrow.Anchor = new PillRect(100, 500, 200, 620);
        Check(PillPlacement.Compute(narrow).Reason == PillHideReason.NoRoom, "An anchor narrower than the pill hides it");
        PillPlacementInput shallow = Input();
        shallow.Anchor = new PillRect(100, 565, 700, 620);
        shallow.ControlsTop = 600;
        shallow.DraftBottom = null;
        PillPlacementResult overhang = PillPlacement.Compute(shallow);
        Check(overhang.Visible && overhang.Bounds.Top == 560 && overhang.Bounds.Bottom == 596, "An anchor too short for the pill keeps the gap above the controls row and overhangs the top");
        shallow.ControlsTop = null;
        shallow.Anchor = new PillRect(100, 565, 700, 600);
        overhang = PillPlacement.Compute(shallow);
        Check(overhang.Visible && overhang.Bounds.Top == 565 + (35 - 36) / 2 && overhang.Bounds.Height == 36, "Without a controls row a too-short anchor centres the pill vertically");
        Check(overhang.Bounds.Left == 320, "Overhanging pills stay centred horizontally");
        shallow.DraftBottom = 575;
        overhang = PillPlacement.Compute(shallow);
        Check(overhang.Visible && overhang.Bounds.Bottom == 565 - 4, "With a draft in a too-short anchor the pill sits just above the anchor");
        shallow.VisibleArea = new PillRect(0, 540, 1920, 1080);
        Check(PillPlacement.Compute(shallow).Reason == PillHideReason.OutsideVisibleArea, "An overhang outside the visible area is hidden, not clipped");

        PillPlacementInput clipped = Input();
        clipped.VisibleArea = new PillRect(0, 0, 400, 1080);
        Check(PillPlacement.Compute(clipped).Reason == PillHideReason.OutsideVisibleArea, "A pill partly outside the visible area is hidden, not clipped");
        clipped = Input();
        clipped.VisibleArea = new PillRect(0, 0, 0, 0);
        Check(PillPlacement.Compute(clipped).Reason == PillHideReason.OutsideVisibleArea, "An empty visible area hides the pill");

        PillPlacementInput huge = Input();
        huge.Anchor = new PillRect(int.MinValue + 10, 500, int.MaxValue - 10, 620);
        huge.VisibleArea = new PillRect(int.MinValue, 0, int.MaxValue, 1080);
        Check(PillPlacement.Compute(huge).Visible, "Extreme coordinates do not overflow");
        PillRect hugeBounds = PillPlacement.Compute(huge).Bounds;
        Check(hugeBounds.Left == -81 && hugeBounds.Right == 79 && hugeBounds.Top == 550 && hugeBounds.Bottom == 586, "Extreme coordinates still centre exactly");

        // The draft boundary is exact: touching is visible, one pixel of overlap hides, and an unmeasured draft fails closed.
        PillPlacementInput draft = Input();
        draft.DraftBottom = 550;
        Check(PillPlacement.Compute(draft).Visible, "A draft ending exactly at the pill top is not covered");
        draft.DraftBottom = 551;
        Check(PillPlacement.Compute(draft).Visible && PillPlacement.Compute(draft).Bounds.Bottom == 500 - 4, "One pixel of overlap with the draft moves the pill just above the textbox");
        draft = Input();
        draft.DraftKnown = false;
        Check(PillPlacement.Compute(draft).Reason == PillHideReason.DraftUnknown, "An unmeasured draft hides the pill");
        draft.DraftBottom = null;
        Check(PillPlacement.Compute(draft).Reason == PillHideReason.DraftUnknown, "An unmeasured draft hides the pill even without a bottom");
        Check(PillPlacement.Compute(new PillPlacementInput()).Visible == false, "A default input is never visible");
        bool refused = false;
        try { PillPlacement.Compute(null); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "A missing input is refused");
    }

    private static void Appearance()
    {
        uint argb;
        Check(PillAppearance.TryParseColor("#283593", out argb) && argb == 0xFF283593, "#RRGGBB parses as opaque");
        Check(PillAppearance.TryParseColor("#80112233", out argb) && argb == 0x80112233, "#AARRGGBB keeps its alpha");
        Check(PillAppearance.TryParseColor("#abcdef", out argb) && argb == 0xFFABCDEF, "Lower-case hex parses");
        foreach (string text in new[] { null, "", "#", "283593", "#12345", "#1234567", "#123456789", "#GGGGGG", "red", " #283593", "#283593 ", "#+12345", "#-12345", "0x283593", "#28 593" })
            Check(!PillAppearance.TryParseColor(text, out argb) && argb == 0, "An invalid color is rejected: " + (text ?? "null"));

        PillAppearanceResult good = PillAppearance.Resolve("#283593", 0.5, false);
        Check(good.SettingsValid && good.Problem == null && !good.UseSystemColors && good.Opacity == 0.5, "Valid settings resolve without a problem");
        Check((good.Argb >> 24) == 128 && (good.Argb & 0xFFFFFF) == 0x283593, "Opacity sets the alpha");
        PillAppearanceResult withAlpha = PillAppearance.Resolve("#80112233", 0.5, false);
        Check((withAlpha.Argb >> 24) == 64, "A color alpha is scaled by the opacity");

        PillAppearanceResult badColor = PillAppearance.Resolve("blue", 0.9, false);
        Check(!badColor.SettingsValid && badColor.Problem != null && badColor.Problem.Contains("color"), "An invalid color is reported, not hidden");
        Check((badColor.Argb & 0xFFFFFF) == 0x283593, "The documented default color is then used explicitly");
        foreach (double opacity in new[] { 0.0, 0.19, 1.01, double.NaN, double.PositiveInfinity, -1 })
        {
            PillAppearanceResult bad = PillAppearance.Resolve("#283593", opacity, false);
            Check(!bad.SettingsValid && bad.Problem.Contains("opacity") && bad.Opacity == PillAppearance.DefaultOpacity, "An invalid opacity is reported: " + opacity);
        }
        PillAppearanceResult both = PillAppearance.Resolve(null, double.NaN, false);
        Check(both.Problem.Contains("color") && both.Problem.Contains("opacity"), "Both problems are reported together");
        Check(PillAppearance.Resolve("#283593", 0.2, false).SettingsValid && PillAppearance.Resolve("#283593", 1.0, false).SettingsValid, "The opacity bounds are inclusive");

        PillAppearanceResult contrast = PillAppearance.Resolve("#FF0000", 0.5, true);
        Check(contrast.UseSystemColors && contrast.SettingsValid, "High Contrast uses system colors and keeps validation");
        Check(contrast.Opacity == 1.0 && (contrast.Argb >> 24) == 0xFF, "High Contrast is opaque");
        Check(PillAppearance.Resolve("nope", 0.5, true).Problem != null, "High Contrast still reports invalid settings");

        // A translucent color alpha cannot push the pill below the opacity floor unreported.
        PillAppearanceResult invisible = PillAppearance.Resolve("#00112233", 1.0, false);
        Check(!invisible.SettingsValid && invisible.Problem.Contains("transparent") && invisible.Argb == 0xFF283593, "A fully transparent color is reported and defaulted");
        PillAppearanceResult faint = PillAppearance.Resolve("#10112233", 0.2, false);
        Check(!faint.SettingsValid && faint.Problem.Contains("transparent"), "A faint color at the minimum opacity is reported");
        Check(PillAppearance.Resolve("#33112233", 1.0, false).SettingsValid, "A color alpha exactly at the floor is accepted");
        Check(!PillAppearance.Resolve("#32112233", 1.0, false).SettingsValid, "A color alpha just below the floor is reported");
    }

    private static void LevelPolling()
    {
        PillModel pill = new PillModel();
        Guid a = Guid.NewGuid(), b = Guid.NewGuid();
        double level = 0.3;
        int reads = 0;
        PillLevelPoller poller = new PillLevelPoller(pill, () => { reads++; return level; });
        bool changed;
        Check(!poller.IsActive && !poller.Poll(0, out changed) && !changed && reads == 0, "An idle poller never samples");
        bool refused = false;
        try { poller.Begin(Guid.Empty); } catch (ArgumentException) { refused = true; }
        Check(refused, "An empty request id is refused");
        bool nullRefused = false;
        try { new PillLevelPoller(pill, null!); } catch (ArgumentNullException) { nullRefused = true; }
        Check(nullRefused, "A missing level source is refused");
        bool intervalRefused = false;
        try { new PillLevelPoller(pill, () => 0, 0); } catch (ArgumentOutOfRangeException) { intervalRefused = true; }
        Check(intervalRefused, "A zero interval is refused");

        pill.Start(a, PillHint.None, 0);
        poller.Begin(a);
        Check(!poller.Poll(0, out changed) && !changed && reads == 0 && !poller.IsActive, "A request that is only Starting ends the poller without sampling");

        pill.Cancel(a, 0);
        pill.Tick(PillModel.CancelNoticeMilliseconds);
        pill.Start(b, PillHint.None, 10_000);
        pill.Ready(b);
        poller.Begin(b);
        Check(poller.IsActive && poller.RequestId == b && !poller.Faulted, "Begin arms the poller for the request");
        Check(poller.Poll(10_000, out changed) && changed && reads == 1 && pill.Current.Level == 0.3, "The first poll samples at once and changes the level");
        Check(!poller.Poll(10_049, out changed) && !changed && reads == 1, "A poll inside the interval does not sample");
        Check(poller.Poll(10_050, out changed) && !changed && reads == 2, "A steady level is still a sample, reported as unchanged");
        level = 0.8;
        Check(poller.Poll(10_100, out changed) && changed && pill.Current.Level == 0.8, "A new level is a sample and a change");
        level = double.NaN;
        Check(poller.Poll(10_150, out changed) && changed && pill.Current.Level == 0, "NaN is clamped to silence");
        level = 9;
        Check(poller.Poll(10_200, out changed) && changed && pill.Current.Level == 1, "A level above one is clamped");
        Check(poller.Poll(5_000, out changed) && reads == 6, "A clock that moved backwards samples instead of stalling");

        pill.Transcribing(b);
        Check(!poller.Poll(20_000, out changed) && !changed && !poller.IsActive && reads == 6, "Leaving Listening ends the poller without another read");

        PillModel other = new PillModel();
        PillLevelPoller stale = new PillLevelPoller(other, () => 0.5);
        other.Start(a, PillHint.None, 0);
        other.Ready(a);
        stale.Begin(b);
        Check(!stale.Poll(0, out changed) && !stale.IsActive && other.Current.Level == 0, "A poller for another request never feeds the current one");

        PillModel faultModel = new PillModel();
        int faultReads = 0;
        PillLevelPoller faulty = new PillLevelPoller(faultModel, () => { faultReads++; throw new InvalidOperationException("secret C:\\path"); });
        faultModel.Start(a, PillHint.None, 0);
        faultModel.Ready(a);
        faulty.Begin(a);
        Check(!faulty.Poll(0, out changed) && faulty.Faulted && !faulty.IsActive && faultReads == 1, "A failing source ends the poller and sets Faulted");
        Check(!faulty.Poll(100, out changed) && faultReads == 1 && faultModel.Current.State == PillState.Listening, "A faulted poller does not retry or change the pill");
        faulty.Begin(a);
        Check(!faulty.Faulted && faulty.IsActive, "Begin clears a previous fault");

        PillLevelPoller ended = new PillLevelPoller(faultModel, () => 0.5, 10);
        ended.Begin(a);
        ended.End();
        Check(!ended.IsActive && !ended.Poll(0, out changed), "End stops sampling");
    }

    internal static int Run()
    {
        try
        {
            States();
            Notices();
            Placement();
            Appearance();
            LevelPolling();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
        Console.WriteLine("PASS: synthetic pill model, " + assertions + " assertions; no UI, settings or microphone used");
        return 0;
    }
}
