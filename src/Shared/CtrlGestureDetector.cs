using System;

namespace VsCopilotChatVoice.Gestures;

internal enum GestureKey { RightCtrl, LeftCtrl, Escape, Other }
internal enum GestureMode { Hold, Toggle }
internal enum GestureState { Idle, Starting, Listening, Stopping, Transcribing, Cancelling }
internal enum GestureAction { None, RequestCapture, FinalizeCapture, CancelCapture, AcceptResult }

internal readonly struct GestureDecision
{
    internal GestureDecision(GestureAction action, long generation, string reason)
    {
        Action = action;
        Generation = generation;
        Reason = reason;
    }

    internal GestureAction Action { get; }
    internal long Generation { get; }
    internal string Reason { get; }
}

// All inputs and backend acknowledgements must be serialized by the caller.
internal sealed class CtrlGestureDetector
{
    private enum Press { None, Start, Stop }
    private readonly GestureMode mode;
    private GestureMode activeMode;
    private readonly GestureKey control;
    private Press press;
    private bool controlDown;
    private bool finishWhenReady;
    // Click-to-record (Toggle) from the keyboard starts on the RELEASE of a Ctrl pressed alone, not on the press: at press time a Ctrl+V,
    // Ctrl+C or any other chord looks exactly like the start of a recording, and starting one stops the read-aloud and flashes the pill.
    // True from a clean Ctrl press until it is released, another key or the mouse is used, or focus is lost.
    private bool tapPending;
    private long sequence;

    internal CtrlGestureDetector(GestureMode mode = GestureMode.Hold, GestureKey control = GestureKey.RightCtrl)
    {
        if (mode != GestureMode.Hold && mode != GestureMode.Toggle) throw new ArgumentOutOfRangeException(nameof(mode));
        if (control != GestureKey.RightCtrl && control != GestureKey.LeftCtrl) throw new ArgumentOutOfRangeException(nameof(control));
        this.mode = mode;
        activeMode = mode;
        this.control = control;
    }

    internal GestureState State { get; private set; }
    internal long Generation { get; private set; }
    internal GestureMode ActiveMode => activeMode;

    private GestureDecision Decision(GestureAction action, string reason) => new GestureDecision(action, Generation, reason);

    // tapOnRelease: a Toggle recording from the keyboard waits for the clean release of the Ctrl key (see tapPending). The mouse (the Mic
    // button) and the Hold mode keep starting on the press.
    internal GestureDecision KeyDown(GestureKey key, bool repeat = false, bool otherInputsHeld = false,
        GestureMode? startMode = null, bool tapOnRelease = false)
    {
        if (startMode.HasValue && startMode != GestureMode.Hold && startMode != GestureMode.Toggle)
            throw new ArgumentOutOfRangeException(nameof(startMode));
        if (key == GestureKey.Escape) return Cancel("Escape");
        if (key != control) { tapPending = false; return InvalidatePress("OtherInput"); }
        if (repeat || controlDown) return Decision(GestureAction.None, "RepeatIgnored");
        controlDown = true;
        if (otherInputsHeld) return Decision(GestureAction.None, "HeldInputIgnored");
        if (State == GestureState.Idle)
        {
            // A gesture owns its mode until retirement; a settings change applies only to the next recording.
            activeMode = startMode ?? mode;
            if (tapOnRelease && activeMode == GestureMode.Toggle) { tapPending = true; return Decision(GestureAction.None, "TapPending"); }
            Generation = checked(++sequence);
            State = GestureState.Starting;
            press = Press.Start;
            finishWhenReady = false;
            return Decision(GestureAction.RequestCapture, "SolitaryDown");
        }
        if (activeMode == GestureMode.Toggle && (State == GestureState.Starting || State == GestureState.Listening) &&
            !finishWhenReady)
        {
            press = Press.Stop;
            return Decision(GestureAction.None, "TentativeStopTap");
        }
        return Decision(GestureAction.None, "BusyIgnored");
    }

    internal GestureDecision KeyUp(GestureKey key, bool otherInputsHeld = false)
    {
        if (key == GestureKey.Escape) return Cancel("EscapeRelease");
        // Visual Studio handles shortcuts such as Ctrl+V itself, so the key-down of the second key may never reach the chat while its key-up does:
        // any other key event while Ctrl is held cancels a pending tap.
        if (key != control) { tapPending = false; return InvalidatePress("OtherRelease"); }
        controlDown = false;
        if (otherInputsHeld) { tapPending = false; return InvalidatePress("HeldInputAtRelease"); }
        if (tapPending)
        {
            // A clean tap: Ctrl went down alone and came up with nothing else pressed in between. Start the recording now.
            tapPending = false;
            if (State != GestureState.Idle) return Decision(GestureAction.None, "ReleaseIgnored");
            Generation = checked(++sequence);
            State = GestureState.Starting;
            press = Press.None;
            finishWhenReady = false;
            return Decision(GestureAction.RequestCapture, "TapRelease");
        }
        Press released = press;
        press = Press.None;
        if (released == Press.None) return Decision(GestureAction.None, "ReleaseIgnored");
        if (activeMode == GestureMode.Toggle && released == Press.Start)
            return Decision(GestureAction.None, "ToggleConfirmed");
        if (State == GestureState.Starting)
        {
            finishWhenReady = true;
            return Decision(GestureAction.None, "ReleaseBeforeReady");
        }
        if (State == GestureState.Listening)
        {
            State = GestureState.Stopping;
            return Decision(GestureAction.FinalizeCapture, "SolitaryRelease");
        }
        return Decision(GestureAction.None, "ReleaseIgnored");
    }

    internal GestureDecision MouseDown() { tapPending = false; return InvalidatePress("MouseInput"); }

    private GestureDecision InvalidatePress(string reason)
    {
        Press invalidated = press;
        press = Press.None;
        if (invalidated == Press.Start) return Cancel(reason);
        return Decision(GestureAction.None, invalidated == Press.Stop ? "StopTapInvalidated" : reason);
    }

    internal GestureDecision FocusLost()
    {
        controlDown = false;
        tapPending = false;
        // Once the recording has stopped and the words are being transcribed, losing focus must not throw them away: the insertion
        // re-checks that the chat is foreground and unchanged and otherwise keeps the text for the recovery window.
        if (State == GestureState.Transcribing) return Decision(GestureAction.None, "FocusLostWhileTranscribing");
        // Click-to-record (Toggle) does not depend on seeing a key release, so losing focus must not discard what the user is saying:
        // only Esc or the mic cancels. Hold-to-talk still cancels, because the release of the held key can no longer be seen.
        if (activeMode == GestureMode.Toggle && (State == GestureState.Starting || State == GestureState.Listening || State == GestureState.Stopping))
            return Decision(GestureAction.None, "FocusLostIgnored");
        return Cancel("FocusLost");
    }

    internal GestureDecision Cancel(string reason)
    {
        if (string.IsNullOrEmpty(reason)) throw new ArgumentException("Cancellation requires a reason.", nameof(reason));
        press = Press.None;
        tapPending = false;
        finishWhenReady = false;
        if (State == GestureState.Idle || State == GestureState.Cancelling)
            return Decision(GestureAction.None, reason);
        State = GestureState.Cancelling;
        return Decision(GestureAction.CancelCapture, reason);
    }

    internal GestureDecision CaptureReady(long generation)
    {
        if (generation != Generation || State != GestureState.Starting)
            return Decision(GestureAction.None, "LateReadyIgnored");
        State = finishWhenReady ? GestureState.Stopping : GestureState.Listening;
        return Decision(finishWhenReady ? GestureAction.FinalizeCapture : GestureAction.None,
            finishWhenReady ? "FinalizeAfterReady" : "CaptureReady");
    }

    // The backend ended the capture itself (duration or byte ceiling) while the gesture was still listening.
    internal GestureDecision CaptureLimitReached(long generation)
    {
        if (generation != Generation || State != GestureState.Listening)
            return Decision(GestureAction.None, "LateLimitIgnored");
        State = GestureState.Stopping;
        return Decision(GestureAction.FinalizeCapture, "CaptureLimitReached");
    }

    internal GestureDecision CaptureStopped(long generation)
    {
        if (generation != Generation || (State != GestureState.Stopping && State != GestureState.Cancelling))
            return Decision(GestureAction.None, "LateStopIgnored");
        bool cancelled = State == GestureState.Cancelling;
        State = cancelled ? GestureState.Idle : GestureState.Transcribing;
        GestureDecision result = Decision(GestureAction.None, cancelled ? "Cancelled" : "CaptureStopped");
        if (cancelled) Generation = 0;
        return result;
    }

    internal GestureDecision ResultReady(long generation)
    {
        if (generation != Generation || State != GestureState.Transcribing)
            return Decision(GestureAction.None, "LateResultIgnored");
        State = GestureState.Idle;
        GestureDecision result = Decision(GestureAction.AcceptResult, "ResultAccepted");
        Generation = 0;
        return result;
    }
}