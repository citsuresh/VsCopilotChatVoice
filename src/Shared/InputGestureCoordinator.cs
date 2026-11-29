#nullable enable
using System;

namespace VsCopilotChatVoice.Gestures;

internal enum InputGestureSource { None, Mouse, Keyboard }

internal readonly struct InputGestureDecision
{
    internal InputGestureDecision(GestureDecision gesture, GestureState state, InputGestureSource source, bool reviewOnly)
    {
        Action = gesture.Action;
        Generation = gesture.Generation;
        Reason = gesture.Reason;
        State = state;
        Source = source;
        ReviewOnly = reviewOnly;
    }

    internal GestureAction Action { get; }
    internal long Generation { get; }
    internal string Reason { get; }
    internal GestureState State { get; }
    internal InputGestureSource Source { get; }
    internal bool ReviewOnly { get; }
}

// Serialize inputs and acknowledgements on the owning dispatcher; this model performs no backend work.
internal sealed class InputGestureCoordinator
{
    private readonly CtrlGestureDetector detector;
    private readonly GestureKey control;
    private readonly bool autoSend;
    private InputGestureSource source;
    private bool reviewOnly;
    private bool mouseHeld;
    private bool blockedMouse;
    private bool blockedKey;
    private GestureMode recordingMode;

    internal InputGestureCoordinator(GestureMode mode = GestureMode.Hold,
        GestureKey control = GestureKey.RightCtrl, bool autoSend = true, GestureMode? recordingMode = null)
    {
        detector = new CtrlGestureDetector(mode, control);
        this.control = control;
        this.autoSend = autoSend;
        SetRecordingMode(recordingMode ?? mode);
        reviewOnly = !autoSend;
    }

    internal GestureState State => detector.State;
    internal long Generation => detector.Generation;
    internal InputGestureSource Source => source;
    internal GestureMode RecordingMode => recordingMode;
    internal GestureMode EffectiveMode => detector.State != GestureState.Idle ? detector.ActiveMode : recordingMode;

    internal void SetRecordingMode(GestureMode value)
    {
        if (value != GestureMode.Hold && value != GestureMode.Toggle) throw new ArgumentOutOfRangeException(nameof(value));
        recordingMode = value;
    }

    private InputGestureDecision Snapshot(GestureDecision decision)
    {
        var result = new InputGestureDecision(decision, detector.State, source, reviewOnly);
        if (detector.State == GestureState.Idle)
        {
            if (source == InputGestureSource.Mouse) detector.KeyUp(control);
            source = InputGestureSource.None;
        }
        return result;
    }

    private InputGestureDecision NoAction(string reason) => Snapshot(
        new GestureDecision(GestureAction.None, detector.Generation, reason));

    private string? Unavailable(bool backendAvailable, bool readAloudStopped) =>
        !backendAvailable ? "BackendUnavailable" : !readAloudStopped ? "ReadAloudStopRequired" : null;

    internal InputGestureDecision MouseDown(bool backendAvailable, bool readAloudStopped)
    {
        if (mouseHeld) return NoAction("MouseRepeatIgnored");
        mouseHeld = true;
        if (blockedMouse) return NoAction("BlockedMousePressIgnored");
        if (source == InputGestureSource.Keyboard)
        {
            // Clicking the Mic while a Toggle recording started from the keyboard stops it, like tapping the recording key again. The click
            // takes over the gesture so its release finalizes the capture. In Hold mode (the key must stay held) a click is still ignored.
            if (detector.ActiveMode == GestureMode.Toggle && (detector.State == GestureState.Starting || detector.State == GestureState.Listening))
            {
                GestureDecision stop = detector.KeyDown(control, startMode: recordingMode);
                if (stop.Reason == "TentativeStopTap") { source = InputGestureSource.Mouse; return Snapshot(stop); }
            }
            return Snapshot(detector.MouseDown());
        }
        if (detector.State == GestureState.Stopping || detector.State == GestureState.Transcribing ||
            detector.State == GestureState.Cancelling) return NoAction("BusyMousePressIgnored");
        if (detector.State == GestureState.Idle)
        {
            string? refusal = Unavailable(backendAvailable, readAloudStopped);
            if (refusal != null) { blockedMouse = true; return NoAction(refusal); }
        }
        GestureDecision decision = detector.KeyDown(control, startMode: recordingMode);
        if (decision.Action == GestureAction.RequestCapture)
        {
            source = InputGestureSource.Mouse;
            reviewOnly = !autoSend;
        }
        return Snapshot(decision);
    }

    internal InputGestureDecision MouseUp(bool releasedOverMic)
    {
        if (!mouseHeld) return NoAction("UnpairedMouseReleaseIgnored");
        mouseHeld = false;
        if (blockedMouse) { blockedMouse = false; return NoAction("BlockedMouseReleaseIgnored"); }
        if (source != InputGestureSource.Mouse) return NoAction("UnownedMouseReleaseIgnored");
        if (!releasedOverMic) reviewOnly = true;
        return Snapshot(detector.KeyUp(control));
    }

    internal InputGestureDecision KeyDown(GestureKey key, bool backendAvailable, bool readAloudStopped,
        bool repeat = false, bool otherInputsHeld = false)
    {
        if (key == GestureKey.Escape) return Cancel("Escape");
        if (source == InputGestureSource.Mouse)
        {
            // A Toggle recording started with the Mic is stopped by a tap of the recording key, like clicking the Mic again: the press takes over
            // the gesture and its clean release finalizes the capture. While the mouse button is still held, or in Hold mode, the mouse keeps it.
            if (key == control && !repeat && !otherInputsHeld && !mouseHeld && detector.ActiveMode == GestureMode.Toggle &&
                (detector.State == GestureState.Starting || detector.State == GestureState.Listening))
            {
                GestureDecision stop = detector.KeyDown(control, repeat, otherInputsHeld, startMode: recordingMode, tapOnRelease: true);
                if (stop.Reason == "TentativeStopTap") { source = InputGestureSource.Keyboard; return Snapshot(stop); }
            }
            return NoAction("MouseOwnsGesture");
        }
        if (key == control && blockedKey) return NoAction("BlockedKeyPressIgnored");
        if (key == control && detector.State == GestureState.Idle && !repeat && !otherInputsHeld)
        {
            string? refusal = Unavailable(backendAvailable, readAloudStopped);
            if (refusal != null) { blockedKey = true; return NoAction(refusal); }
        }
        GestureDecision decision = detector.KeyDown(key, repeat, otherInputsHeld, startMode: recordingMode, tapOnRelease: true);
        if (decision.Action == GestureAction.RequestCapture)
        {
            source = InputGestureSource.Keyboard;
            reviewOnly = !autoSend;
        }
        return Snapshot(decision);
    }

    internal InputGestureDecision KeyUp(GestureKey key, bool otherInputsHeld = false)
    {
        if (key == GestureKey.Escape) return Cancel("EscapeRelease");
        if (key == control && blockedKey) { blockedKey = false; return NoAction("BlockedKeyReleaseIgnored"); }
        if (source == InputGestureSource.Mouse) return NoAction("MouseOwnsGesture");
        GestureDecision released = detector.KeyUp(key, otherInputsHeld);
        // In Toggle mode the keyboard recording starts here, on the clean release of the Ctrl key.
        if (released.Action == GestureAction.RequestCapture)
        {
            source = InputGestureSource.Keyboard;
            reviewOnly = !autoSend;
        }
        return Snapshot(released);
    }

    internal InputGestureDecision FocusLost()
    {
        mouseHeld = false;
        blockedMouse = false;
        blockedKey = false;
        reviewOnly = true;
        return Snapshot(detector.FocusLost());
    }

    internal InputGestureDecision Cancel(string reason)
    {
        reviewOnly = true;
        return Snapshot(detector.Cancel(reason));
    }

    internal InputGestureDecision OtherMouseDown() => Snapshot(detector.MouseDown());

    internal InputGestureDecision CaptureLost()
    {
        mouseHeld = false;
        blockedMouse = false;
        return Cancel("CaptureLost");
    }

    internal InputGestureDecision CaptureReady(long generation) => Snapshot(detector.CaptureReady(generation));
    internal InputGestureDecision CaptureLimitReached(long generation)
    {
        // A ceiling reached after the user already released still makes the result review-only.
        bool alreadyStopping = generation == detector.Generation && detector.State == GestureState.Stopping;
        GestureDecision decision = detector.CaptureLimitReached(generation);
        if (decision.Action == GestureAction.FinalizeCapture || alreadyStopping) reviewOnly = true;
        return Snapshot(decision);
    }

    internal InputGestureDecision CaptureStopped(long generation) => Snapshot(detector.CaptureStopped(generation));
    internal InputGestureDecision ResultReady(long generation) => Snapshot(detector.ResultReady(generation));

    internal InputGestureDecision BackendFailed(long generation, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) throw new ArgumentException("Failure requires a reason.", nameof(reason));
        if (generation != detector.Generation || detector.State == GestureState.Idle)
            return NoAction("LateFailureIgnored");
        return Cancel(reason);
    }
}