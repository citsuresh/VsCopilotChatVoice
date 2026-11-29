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
            SelectedRecordingModes();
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

    private static void SelectedRecordingModes()
    {
        foreach (GestureKey key in new[] { GestureKey.LeftCtrl, GestureKey.RightCtrl })
        foreach (bool readyFirst in new[] { false, true })
        {
            var model = new InputGestureCoordinator(GestureMode.Hold, key, autoSend: false, recordingMode: GestureMode.Toggle);
            long g = model.MouseDown(true, true).Generation;
            Check(model.Source == InputGestureSource.Mouse && model.EffectiveMode == GestureMode.Toggle, "Mouse did not select the saved Toggle mode.");
            if (readyFirst) model.CaptureReady(g);
            Check(model.MouseUp(true).Action == GestureAction.None && model.State == (readyFirst ? GestureState.Listening : GestureState.Starting),
                "First Toggle release ended capture.");
            model.SetRecordingMode(GestureMode.Hold);
            Check(model.RecordingMode == GestureMode.Hold && model.EffectiveMode == GestureMode.Toggle && model.Generation == g,
                "Setting change switched the active mouse mode or generation.");
            // (A tap of the recording key now stops a latched Mic recording too; that is covered in KeyboardGestures.)
            model.MouseDown(true, true);
            Check(model.MouseUp(true).Action == (readyFirst ? GestureAction.FinalizeCapture : GestureAction.None), "Second Toggle click did not stop once.");
            if (!readyFirst) Check(model.CaptureReady(g).Action == GestureAction.FinalizeCapture, "Second click before Ready lost deferred finalization.");
            model.SetRecordingMode(GestureMode.Toggle);
            Check(model.State == GestureState.Stopping && model.EffectiveMode == GestureMode.Toggle, "Setting change altered capture retirement.");
            model.CaptureStopped(g);
            model.SetRecordingMode(GestureMode.Hold);
            Check(model.State == GestureState.Transcribing && model.EffectiveMode == GestureMode.Toggle, "Setting change altered transcription ownership.");
            Check(model.ResultReady(g).Action == GestureAction.AcceptResult && model.EffectiveMode == GestureMode.Hold,
                "Completion lost its result or the next selected mode.");

            long hold = model.MouseDown(true, true).Generation;
            Check(hold > g && model.EffectiveMode == GestureMode.Hold, "Next mouse operation reused a generation or stale mode.");
            model.SetRecordingMode(GestureMode.Toggle);
            model.CaptureReady(hold);
            Check(model.CaptureReady(g).Action == GestureAction.None && model.State == GestureState.Listening, "Old Ready changed the newer operation.");
            Check(model.MouseUp(false).Action == GestureAction.FinalizeCapture && model.EffectiveMode == GestureMode.Hold,
                "Changing mode during Hold made release latch instead of stop.");
            model.CaptureStopped(hold); model.ResultReady(hold);

            // Toggle from the keyboard starts on the clean RELEASE of the Ctrl key, so a Ctrl+V chord never starts a recording.
            Check(model.KeyDown(key, true, true).Action == GestureAction.None && model.State == GestureState.Idle, "Toggle recording key started on press instead of waiting for the release.");
            InputGestureDecision tap = model.KeyUp(key);
            long keyboard = tap.Generation;
            Check(tap.Action == GestureAction.RequestCapture && keyboard > hold && model.Source == InputGestureSource.Keyboard && model.EffectiveMode == GestureMode.Toggle,
                "Recording key did not use the same selected Toggle mode as Mic.");
            if (readyFirst) model.CaptureReady(keyboard);
            model.SetRecordingMode(GestureMode.Hold);
            Check(model.EffectiveMode == GestureMode.Toggle && model.RecordingMode == GestureMode.Hold, "Settings switched a latched keyboard recording to Hold.");
            Check(model.KeyDown(key, true, true).Action == GestureAction.None && model.KeyDown(key, true, true, repeat: true).Action == GestureAction.None,
                "Second keyboard tap or autorepeat requested another recording.");
            Check(model.KeyUp(key).Action == (readyFirst ? GestureAction.FinalizeCapture : GestureAction.None), "Second keyboard Toggle tap did not stop once.");
            if (!readyFirst) Check(model.CaptureReady(keyboard).Action == GestureAction.FinalizeCapture, "Keyboard early Toggle stop lost deferred finalization.");
            model.CaptureStopped(keyboard);
            Check(model.EffectiveMode == GestureMode.Toggle && model.ResultReady(keyboard).ReviewOnly && model.EffectiveMode == GestureMode.Hold,
                "Keyboard retirement lost its mode snapshot, next choice or manual Send intent.");

            long keyboardHold = model.KeyDown(key, true, true).Generation;
            Check(keyboardHold > keyboard && model.EffectiveMode == GestureMode.Hold, "Next keyboard recording ignored the selected Hold mode.");
            model.SetRecordingMode(GestureMode.Toggle);
            if (readyFirst) model.CaptureReady(keyboardHold);
            Check(model.KeyUp(key).Action == (readyFirst ? GestureAction.FinalizeCapture : GestureAction.None) && model.EffectiveMode == GestureMode.Hold,
                "Settings changed an active keyboard Hold release into Toggle.");
            if (!readyFirst) Check(model.CaptureReady(keyboardHold).Action == GestureAction.FinalizeCapture, "Keyboard early Hold release lost deferred finalization.");
            model.CaptureStopped(keyboardHold); model.ResultReady(keyboardHold);
            Check(model.EffectiveMode == GestureMode.Toggle && model.Source == InputGestureSource.None, "Keyboard completion retained a stale mode or owner.");
        }
        foreach (int phase in new[] { 0, 1, 2 })
        foreach (string cause in new[] { "Escape", "FocusLost", "ChatSwitch", "CaptureLost" })
        {
            var model = new InputGestureCoordinator(autoSend: false, recordingMode: GestureMode.Toggle);
            long g = model.MouseDown(true, true).Generation;
            model.MouseUp(true);
            if (phase > 0) model.CaptureReady(g);
            if (phase > 1) { model.MouseDown(true, true); model.MouseUp(true); model.CaptureStopped(g); }
            InputGestureDecision cancel = cause == "Escape" ? model.KeyUp(GestureKey.Escape) :
                cause == "CaptureLost" ? model.CaptureLost() : cause == "ChatSwitch" ? model.Cancel(cause) : model.FocusLost();
            if (cause == "FocusLost" && phase < 2)
            {
                // Click-to-record: losing focus while starting or listening no longer discards what the user is saying. Only Esc or the mic cancels.
                Check(cancel.Action == GestureAction.None && cancel.ReviewOnly && cancel.Reason == "FocusLostIgnored", "Toggle focus loss while recording cancelled the capture.");
                if (phase == 0) Check(model.CaptureReady(g).Action == GestureAction.None, "Ready after an ignored focus loss was refused.");
                Check(model.Cancel("Escape").Action == GestureAction.CancelCapture, "Esc no longer cancels after an ignored focus loss.");
                continue;
            }
            if (phase == 2 && cause == "FocusLost")
            {
                // The recording already stopped and is being transcribed: losing focus must not discard the words. The result is still
                // accepted (review-only), and the insertion step decides whether it can be inserted or goes to the recovery window.
                Check(cancel.Action == GestureAction.None && cancel.ReviewOnly && cancel.Reason == "FocusLostWhileTranscribing", "Focus loss while transcribing cancelled the capture.");
                Check(model.ResultReady(g).Action == GestureAction.AcceptResult, "The transcript of a recording that lost focus while transcribing was not accepted.");
                continue;
            }
            Check(cancel.Action == GestureAction.CancelCapture && cancel.ReviewOnly, "Toggle cancellation lost ownership or manual-review intent.");
            Check(model.CaptureReady(g).Action == GestureAction.None && model.ResultReady(g).Action == GestureAction.None && model.MouseUp(true).Action == GestureAction.None,
                "Cancelled Toggle accepted late Ready, result or release.");
            model.CaptureStopped(g);
            Check(model.State == GestureState.Idle && model.Source == InputGestureSource.None, "Cancelled Toggle remained latched.");
        }
        var invalid = new InputGestureCoordinator();
        try { invalid.SetRecordingMode((GestureMode)99); throw new InvalidOperationException("Invalid recording mode accepted."); }
        catch (ArgumentOutOfRangeException) { Check(invalid.RecordingMode == GestureMode.Hold && invalid.Generation == 0, "Rejected mode changed existing constructor defaults."); }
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
            long g;
            if (mode == GestureMode.Toggle)
            {
                // Toggle from the keyboard starts on the clean release of Ctrl; a chord (Ctrl+V and the like) never starts a recording.
                var chord = new InputGestureCoordinator(mode, control);
                chord.KeyDown(control, true, true); chord.KeyDown(GestureKey.Other, true, true);
                Check(chord.KeyUp(control).Action == GestureAction.None && chord.State == GestureState.Idle, "A Ctrl chord started a recording.");
                // Visual Studio can consume the second key's press (Ctrl+V is a shell command): only its release reaches the chat. That still cancels the tap.
                var releaseOnly = new InputGestureCoordinator(mode, control);
                releaseOnly.KeyDown(control, true, true); releaseOnly.KeyUp(GestureKey.Other);
                Check(releaseOnly.KeyUp(control).Action == GestureAction.None && releaseOnly.State == GestureState.Idle, "A Ctrl chord seen only by its key release still started a recording.");
                var focusLoss = new InputGestureCoordinator(mode, control);
                focusLoss.KeyDown(control, true, true); focusLoss.FocusLost();
                Check(focusLoss.KeyUp(control).Action == GestureAction.None && focusLoss.State == GestureState.Idle, "Focus loss during a Ctrl press still started a recording.");
                Check(model.KeyDown(control, true, true).Action == GestureAction.None && model.State == GestureState.Idle, "Toggle Ctrl started on press instead of waiting for the release.");
                Check(model.KeyDown(control, true, true, repeat: true).Action == GestureAction.None, "Repeat started or changed the pending tap.");
                InputGestureDecision tap = model.KeyUp(control);
                g = tap.Generation;
                Check(tap.Action == GestureAction.RequestCapture && g > 0 && model.State == GestureState.Starting, "Toggle Ctrl release did not start the recording.");
            }
            else
            {
                g = model.KeyDown(control, true, true).Generation;
                Check(g > 0 && model.State == GestureState.Starting, "Configured Ctrl did not start immediately.");
                Check(model.KeyDown(control, true, true, repeat: true).Action == GestureAction.None, "Repeat started again.");
            }
            model.CaptureReady(g);
            if (mode == GestureMode.Toggle)
            {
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
        // A Toggle recording started from the keyboard is stopped by clicking the Mic; in Hold mode a click does not stop it.
        foreach (bool readyFirst in new[] { false, true })
        {
            var cross = new InputGestureCoordinator(GestureMode.Toggle, GestureKey.LeftCtrl);
            cross.KeyDown(GestureKey.LeftCtrl, true, true);
            long cg = cross.KeyUp(GestureKey.LeftCtrl).Generation;
            Check(cg > 0 && cross.State == GestureState.Starting, "The Toggle tap did not start before the Mic click test.");
            if (readyFirst) cross.CaptureReady(cg);
            Check(cross.MouseDown(true, true).Reason == "TentativeStopTap", "A Mic click did not register as a stop of the keyboard recording.");
            InputGestureDecision clickStop = cross.MouseUp(true);
            Check(clickStop.Action == (readyFirst ? GestureAction.FinalizeCapture : GestureAction.None), "The Mic click release did not finalize the keyboard recording.");
            if (!readyFirst) Check(cross.CaptureReady(cg).Action == GestureAction.FinalizeCapture, "A Mic click before Ready was not deferred.");
        }
        // And the other way round: a Toggle recording started with the Mic is stopped by tapping the recording key.
        foreach (bool readyFirst in new[] { false, true })
        {
            var micFirst = new InputGestureCoordinator(GestureMode.Toggle, GestureKey.LeftCtrl);
            long mg = micFirst.MouseDown(true, true).Generation;
            micFirst.MouseUp(true);
            if (readyFirst) micFirst.CaptureReady(mg);
            Check(micFirst.KeyDown(GestureKey.LeftCtrl, true, true).Reason == "TentativeStopTap", "A recording-key press did not register as a stop of the Mic recording.");
            Check(micFirst.KeyUp(GestureKey.LeftCtrl).Action == (readyFirst ? GestureAction.FinalizeCapture : GestureAction.None), "The recording-key release did not finalize the Mic recording.");
            if (!readyFirst) Check(micFirst.CaptureReady(mg).Action == GestureAction.FinalizeCapture, "A recording-key stop before Ready was not deferred.");
        }
        var micHeld = new InputGestureCoordinator(GestureMode.Toggle, GestureKey.LeftCtrl);
        micHeld.MouseDown(true, true);
        Check(micHeld.KeyDown(GestureKey.LeftCtrl, true, true).Reason == "MouseOwnsGesture", "The recording key took over while the Mic button was still held.");
        var micHold = new InputGestureCoordinator(GestureMode.Hold, GestureKey.LeftCtrl);
        micHold.MouseDown(true, true); micHold.CaptureReady(micHold.Generation);
        Check(micHold.KeyDown(GestureKey.LeftCtrl, true, true).Reason == "MouseOwnsGesture", "The recording key stopped a held Hold-mode Mic recording.");
        var holdCross = new InputGestureCoordinator(GestureMode.Hold, GestureKey.LeftCtrl);
        holdCross.KeyDown(GestureKey.LeftCtrl, true, true);
        holdCross.CaptureReady(holdCross.Generation);
        Check(holdCross.MouseDown(true, true).Action != GestureAction.FinalizeCapture, "A Mic click stopped a held Hold-mode recording.");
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
            if (phase == 2 && cause == "FocusLost")
            {
                // Focus loss after the recording stopped keeps the transcript (see the Toggle case above).
                Check(cancel.Action == GestureAction.None && cancel.State == GestureState.Transcribing && cancel.ReviewOnly && model.ResultReady(g).Action == GestureAction.AcceptResult,
                    "Focus loss while transcribing discarded the transcript.");
                continue;
            }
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