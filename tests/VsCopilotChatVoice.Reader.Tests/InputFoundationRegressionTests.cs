using System;
using VsCopilotChatVoice.Gestures;

internal static class InputFoundationRegressionTests
{
    private static int assertions;

    internal static int Run()
    {
        try
        {
            MouseGestures();
            KeyboardGestures();
            GatesAndCancellation();
            Console.WriteLine("PASS: input foundation, " + assertions + " assertions (synthetic; no microphone or input mutation)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex);
            return 1;
        }
    }

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static void MouseGestures()
    {
        foreach (bool readyFirst in new[] { false, true })
        foreach (bool inside in new[] { false, true })
        foreach (bool autoSend in new[] { false, true })
        {
            var model = new InputGestureCoordinator(autoSend: autoSend);
            InputGestureDecision start = model.MouseDown(true, true);
            long g = start.Generation;
            Check(start.Action == GestureAction.RequestCapture && g > 0 && start.Source == InputGestureSource.Mouse,
                "Mouse down did not request one capture.");
            Check(model.MouseDown(true, true).Action == GestureAction.None, "Duplicate mouse down started capture.");
            if (readyFirst) model.CaptureReady(g);
            InputGestureDecision release = model.MouseUp(inside);
            Check(release.ReviewOnly == (!autoSend || !inside), "Release location/auto-send intent was lost.");
            Check(release.Action == (readyFirst ? GestureAction.FinalizeCapture : GestureAction.None),
                "Release raced readiness.");
            if (!readyFirst) Check(model.CaptureReady(g).Action == GestureAction.FinalizeCapture, "Early release was not deferred.");
            Check(model.MouseUp(!inside).Action == GestureAction.None, "Duplicate release finalized twice.");
            Check(model.CaptureStopped(g).State == GestureState.Transcribing, "Capture stop skipped result wait.");
            InputGestureDecision result = model.ResultReady(g);
            Check(result.Action == GestureAction.AcceptResult && result.Generation == g && result.Source == InputGestureSource.Mouse &&
                result.ReviewOnly == (!autoSend || !inside) && result.State == GestureState.Idle, "Result lost its owning intent.");
            Check(model.ResultReady(g).Action == GestureAction.None, "Duplicate result accepted.");
        }
        foreach (bool readyFirst in new[] { false, true })
        {
            var model = new InputGestureCoordinator(GestureMode.Toggle);
            long g = model.MouseDown(true, true).Generation;
            Check(model.MouseUp(true).Action == GestureAction.None, "First toggle click finalized.");
            if (readyFirst) model.CaptureReady(g);
            Check(model.KeyDown(GestureKey.Other, true, true).Action == GestureAction.None, "Keyboard input stole mouse gesture.");
            model.MouseDown(true, true);
            InputGestureDecision stop = model.MouseUp(false);
            Check(stop.ReviewOnly && stop.Action == (readyFirst ? GestureAction.FinalizeCapture : GestureAction.None),
                "Toggle stop outside did not require review.");
            if (!readyFirst) Check(model.CaptureReady(g).Action == GestureAction.FinalizeCapture, "Toggle early stop lost.");
            model.CaptureStopped(g);
            Check(model.ResultReady(g).ReviewOnly, "Toggle result lost review-only intent.");
        }
    }

    private static void KeyboardGestures()
    {
        foreach (GestureKey control in new[] { GestureKey.RightCtrl, GestureKey.LeftCtrl })
        foreach (GestureMode mode in new[] { GestureMode.Hold, GestureMode.Toggle })
        {
            var model = new InputGestureCoordinator(mode, control);
            Check(model.KeyDown(GestureKey.Other, true, true).Action == GestureAction.None, "Other key started capture.");
            Check(model.KeyDown(control, true, true, repeat: true).Action == GestureAction.None, "Unpaired repeat started capture.");
            long g = model.KeyDown(control, true, true).Generation;
            Check(g > 0 && model.State == GestureState.Starting, "Configured Ctrl did not start immediately.");
            Check(model.KeyDown(control, true, true, repeat: true).Action == GestureAction.None, "Repeat started again.");
            model.CaptureReady(g);
            if (mode == GestureMode.Toggle)
            {
                model.KeyUp(control);
                model.KeyDown(control, true, true); model.KeyDown(GestureKey.Other, true, true); model.KeyUp(control);
                Check(model.State == GestureState.Listening, "Established toggle was cancelled by Ctrl shortcut.");
                model.KeyDown(control, true, true);
            }
            Check(model.KeyUp(control).Action == GestureAction.FinalizeCapture, "Keyboard finalization lost.");
            model.CaptureStopped(g);
            InputGestureDecision result = model.ResultReady(g);
            Check(result.Action == GestureAction.AcceptResult && result.Source == InputGestureSource.Keyboard && !result.ReviewOnly,
                "Keyboard result lost identity/intent.");
        }
        var held = new InputGestureCoordinator();
        Check(held.KeyDown(GestureKey.RightCtrl, true, true, otherInputsHeld: true).Action == GestureAction.None,
            "Held modifier started capture.");
        Check(held.KeyDown(GestureKey.RightCtrl, true, true).Action == GestureAction.None, "Held press activated mid-press.");
        held.KeyUp(GestureKey.RightCtrl);
        Check(held.KeyDown(GestureKey.RightCtrl, true, true).Action == GestureAction.RequestCapture, "Solitary next press did not recover.");
    }

    private static void GatesAndCancellation()
    {
        foreach (bool mouse in new[] { false, true })
        foreach (bool backend in new[] { false, true })
        {
            var model = new InputGestureCoordinator();
            InputGestureDecision refused = mouse ? model.MouseDown(backend, false) : model.KeyDown(GestureKey.RightCtrl, backend, false);
            Check(refused.Action == GestureAction.None && refused.State == GestureState.Idle && refused.Generation == 0 &&
                refused.Reason == (backend ? "ReadAloudStopRequired" : "BackendUnavailable"), "Gate silently admitted capture.");
            Check((mouse ? model.MouseDown(true, true) : model.KeyDown(GestureKey.RightCtrl, true, true)).Action == GestureAction.None,
                "Blocked press activated when availability changed.");
            if (mouse) model.MouseUp(true); else model.KeyUp(GestureKey.RightCtrl);
            Check((mouse ? model.MouseDown(true, true) : model.KeyDown(GestureKey.RightCtrl, true, true)).Action == GestureAction.RequestCapture,
                "Fresh press did not recover from refusal.");
        }
        foreach (int phase in new[] { 0, 1, 2 })
        foreach (string cause in new[] { "Escape", "FocusLost", "CaptureLost", "BackendFailure" })
        {
            var model = new InputGestureCoordinator();
            long g = model.MouseDown(true, true).Generation;
            if (phase > 0) model.CaptureReady(g);
            if (phase > 1) { model.MouseUp(true); model.CaptureStopped(g); }
            InputGestureDecision cancel = cause == "Escape" ? model.KeyDown(GestureKey.Escape, true, true) :
                cause == "FocusLost" ? model.FocusLost() : cause == "BackendFailure" ? model.BackendFailed(g, cause) : model.CaptureLost();
            Check(cancel.Action == GestureAction.CancelCapture && cancel.State == GestureState.Cancelling && cancel.ReviewOnly,
                "Cancellation/failure did not await backend retirement.");
            Check(model.CaptureReady(g).Action == GestureAction.None && model.ResultReady(g).Action == GestureAction.None,
                "Cancelled operation accepted a late ready/result.");
            Check(model.MouseUp(true).Action == GestureAction.None && model.MouseDown(true, true).Action == GestureAction.None,
                "Cancelling operation finalized or overlapped.");
            Check(model.CaptureStopped(g).State == GestureState.Idle, "Cancellation did not retire after acknowledgement.");
            model.MouseUp(true);
            long next = model.MouseDown(true, true).Generation;
            Check(next > g, "Operation generation was reused.");
            Check(model.BackendFailed(g, "LateFailure").Action == GestureAction.None && model.Generation == next,
                "Late failure cancelled a newer operation.");
            Check(model.CaptureStopped(g).Action == GestureAction.None && model.State == GestureState.Starting,
                "Late stop retired a newer operation.");
        }
        var lost = new InputGestureCoordinator();
        long lostGeneration = lost.MouseDown(true, true).Generation;
        lost.CaptureLost();
        lost.CaptureStopped(lostGeneration);
        Check(lost.MouseDown(true, true).Action == GestureAction.RequestCapture,
            "Capture loss without MouseUp blocked a fresh press.");
    }
}