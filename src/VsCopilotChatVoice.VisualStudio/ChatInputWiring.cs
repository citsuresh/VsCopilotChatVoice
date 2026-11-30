using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Settings;

namespace VsCopilotChatVoice.VisualStudio;

internal sealed class ChatInputWiring : IDisposable
{
    private readonly ChatToolbarIntegration toolbar;
    private readonly Action<string> report;
    private readonly Action<Exception> reportError;
    private readonly ChatGesturePoc observer;
    private readonly InputGestureCoordinator coordinator;
    private readonly DispatcherTimer timer;
    private readonly bool captureBackend;
    private readonly GestureKey control;
    private InputControllerClient? client;
    private Task? connection;
    private Button? mic;
    private bool releasingMouse;
    private bool disposed;
    private string? lastError;
    private string? operationFailure;
    private readonly Func<CancellationToken, Task<IDisposable>> stopReadAloud;
    private CancellationTokenSource? pendingReadAloud;
    private IDisposable? readAloudPause;
    private long pendingReadAloudGeneration;
    private readonly object levelLock = new object();
    private InputMessage latestLevel;
    private bool levelPosted;
    private double microphoneLevel;
    private InputPillStyle? lastPillStyle;

    internal static bool IsEnabled(string[]? args = null, string? optIn = null) =>
        ChatGesturePoc.IsEnabled(args, optIn ?? Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_INPUT_OFFLINE") ?? "");

    internal static bool IsCaptureEnabled(string[]? args = null, string? optIn = null) =>
        ChatGesturePoc.IsEnabled(args, optIn ?? FeatureGates.Value("VSCOPILOTCHATVOICE_INPUT_CAPTURE") ?? "");

#pragma warning disable VSTHRD010 // The delegated constructor verifies the owning dispatcher.
    internal ChatInputWiring(ChatToolbarIntegration toolbar, GestureKey control, Action<string> report, Action<Exception> reportError)
        : this(toolbar, control, report, reportError, false) { }
#pragma warning restore VSTHRD010

#pragma warning disable VSTHRD010 // The delegated constructor verifies the owning dispatcher.
    internal ChatInputWiring(ChatToolbarIntegration toolbar, GestureKey control, Action<string> report, Action<Exception> reportError,
        bool captureBackend)
        : this(toolbar, control, report, reportError, captureBackend, ReadAloudCaptureStop.StopAsync) { }
#pragma warning restore VSTHRD010

    internal ChatInputWiring(ChatToolbarIntegration toolbar, GestureKey control, Action<string> report, Action<Exception> reportError,
        bool captureBackend, Func<CancellationToken, Task<IDisposable>> stopReadAloud)
    {
        this.toolbar = toolbar ?? throw new ArgumentNullException(nameof(toolbar));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        this.reportError = reportError ?? throw new ArgumentNullException(nameof(reportError));
        this.captureBackend = captureBackend;
        this.control = control;
        this.stopReadAloud = stopReadAloud ?? throw new ArgumentNullException(nameof(stopReadAloud));
        toolbar.Dispatcher.VerifyAccess();
        coordinator = new InputGestureCoordinator(GestureMode.Hold, control, autoSend: false,
            recordingMode: VoiceRuntimeSettings.MicMode == MicRecordingMode.Toggle ? GestureMode.Toggle : GestureMode.Hold);
        observer = new ChatGesturePoc(() => toolbar.ChatPicker, report, reportError, GestureMode.Hold, control);
        // Dictation also needs a usable Whisper engine and model chosen in Settings; without them the Mic and the recording key do not start.
        observer.ConnectInput(coordinator, () => client?.Connected == true && (!captureBackend || VoiceRuntimeSettings.Transcription.Ready), Apply);
        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        VoiceRuntimeSettings.Changed += SettingsChanged;
        timer.Tick += Tick;
        timer.Start();
        Tick(null, EventArgs.Empty);
    }

    private void Tick(object? sender, EventArgs args)
    {
        timer.Dispatcher.VerifyAccess();
        if (disposed) return;
        observer.Refresh(toolbar.ChatPicker);
        if (mic != toolbar.MicrophoneButton)
        {
            DetachMic();
            mic = toolbar.MicrophoneButton;
            if (mic != null)
            {
                mic.PreviewMouseLeftButtonDown += MouseDown;
                mic.PreviewMouseLeftButtonUp += MouseUp;
                mic.LostMouseCapture += LostCapture;
            }
        }
        UpdateMic();
        // Without the voice toolbar there is no Mic to enable, and the controller is not running (the extension starts it only while the toolbar is
        // shown), so do not try to connect: it would only time out and log a failure every few seconds while no chat is open.
        if (mic == null) return;
        if (connection != null && !connection.IsCompleted) return;
        if (connection?.IsFaulted == true) Failure(connection.Exception!.GetBaseException());
        if (client != null) Availability(false);
        client?.Dispose();
        InputControllerClient? next = null;
        next = new InputControllerClient(Process.GetCurrentProcess().Id,
            message => { if (message.Kind == InputMessageKind.Level) PostLevel(message); else Post(() => Acknowledge(message)); },
            available => Post(() => { if (client == next) Availability(available); }),
            error => Post(() => { if (client == next) Failure(error); }), captureBackend);
        client = next;
        connection = next.RunAsync();
    }

    private void UpdateMic()
    {
        if (mic == null) return;
        bool connected = client?.Connected == true && observer.InputAttached;
        // Capture dictation needs the engine and model chosen in Settings; the offline lifecycle controller needs neither.
        bool setUp = !captureBackend || VoiceRuntimeSettings.Transcription.Ready;
        bool available = connected && setUp;
        bool recording = captureBackend && available && lastError == null && coordinator.State == GestureState.Listening;
        bool active = available && lastError == null &&
            (coordinator.State == GestureState.Starting || coordinator.State == GestureState.Listening);
        if (!recording) microphoneLevel = 0;
        toolbar.UpdateMicrophoneFeedback(active, microphoneLevel);
        string status = available ? "Offline input lifecycle: " + coordinator.State + ". No microphone or delivery." :
            "Offline input unavailable: start the external offline controller and open one supported chat.";
        string name = available ? "Offline input lifecycle (no microphone)" : "Offline input unavailable";
        if (captureBackend)
        {
            status = operationFailure ?? (pendingReadAloud != null ? "Stopping read-aloud before capture; awaiting owned speech-worker exit." : available ? "Capture backend lifecycle: " + coordinator.State + ". Status only; no delivery." :
                "Capture input unavailable: start the separately approved external capture controller and open one supported chat.");
            name = operationFailure != null ? "Capture input failed; retry when ready" : available ?
                "Capture backend input (status only; no delivery)" : "Capture input unavailable";
        }
        if (captureBackend && connected && !setUp)
        {
            // Not set up: say so and why, instead of the lifecycle text. The Mic stays disabled until Settings has a valid engine and model.
            status = VoiceRuntimeSettings.Transcription.Message;
            name = "Dictation is off";
        }
        mic.IsEnabled = available;
        // Same VS theme text colour the toolbar applies to the enabled Speaker/Settings buttons. The Windows system
        // ControlText colour is black on the dark VS theme and made the enabled Mic nearly invisible.
        mic.SetResourceReference(Control.ForegroundProperty, available ? Microsoft.VisualStudio.PlatformUI.EnvironmentColors.ToolWindowTextBrushKey : SystemColors.GrayTextBrushKey);
        status += " " + MicGuidance(coordinator.EffectiveMode,
            active && coordinator.Source == InputGestureSource.Mouse) + " " + RecordingKeyGuidance(control, captureBackend, coordinator.EffectiveMode);
        if (coordinator.EffectiveMode != coordinator.RecordingMode)
            status += " Next recording: " + MicModeLabel(coordinator.RecordingMode) + ". The current gesture keeps its mode.";
        if (active && coordinator.Source == InputGestureSource.Keyboard)
            status += " Keyboard owns this recording; " + (coordinator.EffectiveMode == GestureMode.Toggle ?
                "tap the recording key again to stop." : "release the recording key to stop.");
        name += "; Mic mode: " + MicModeLabel(coordinator.EffectiveMode) + (active ? "; recording active" : "");
        mic.ToolTip = status;
        AutomationProperties.SetName(mic, name);
        AutomationProperties.SetHelpText(mic, status);
    }

    private void SettingsChanged(object? sender, EventArgs args)
    {
        if (timer.Dispatcher.CheckAccess()) RefreshRecordingMode();
        else Post(RefreshRecordingMode);
    }

    private void RefreshRecordingMode()
    {
        if (disposed) return;
        coordinator.SetRecordingMode(VoiceRuntimeSettings.MicMode == MicRecordingMode.Toggle ? GestureMode.Toggle : GestureMode.Hold);
        RefreshPillStyle();
        UpdateMic();
    }

    private void RefreshPillStyle()
    {
        if (disposed || !captureBackend || client?.Connected != true || !client.SupportsPillStyle) return;
        InputPillStyle style = VoiceRuntimeSettings.PillStyle;
        if (lastPillStyle?.Color == style.Color && lastPillStyle.Transparency == style.Transparency) return;
        lastPillStyle = style;
        _ = SendPillStyleAsync(client, style);
    }

    private async Task SendPillStyleAsync(InputControllerClient destination, InputPillStyle style)
    {
        try { await destination.SendPillStyleAsync(style); }
        catch (Exception error) when (error is IOException || error is InvalidOperationException || error is OperationCanceledException)
        {
            if (!disposed && client == destination)
            {
                lastPillStyle = null;
                Failure(error);
            }
        }
    }

    private static string MicModeLabel(GestureMode mode) => mode == GestureMode.Toggle ? "Click-to-toggle (default)" : "Hold-to-talk";

    internal static string MicGuidance(GestureMode mode, bool active) => "Mic mode: " + MicModeLabel(mode) + ". " +
        (mode == GestureMode.Toggle ? active ? "Click Mic again to stop." : "When available, click Mic once to start; click again to stop." :
            active ? "Release the mouse to stop." : "When available, hold Mic to talk; release the mouse to stop.") +
        " Esc cancels. Send remains manual; recording never invokes Send.";

    // Guidance only: the mic button has no keyboard activation, so the text names the real gesture and says Enter/Space do not record.
    internal static string RecordingKeyGuidance(GestureKey control, bool captureBackend, GestureMode mode) =>
        "When available, " + (mode == GestureMode.Toggle ? "tap the " : "hold the ") +
        (control == GestureKey.LeftCtrl ? "Left Ctrl" : "Right Ctrl") +
        " key while keyboard focus is in the attached Copilot Chat input " +
        (captureBackend ? mode == GestureMode.Toggle ? "to start recording; tap it again to stop." : "to record; release it to stop." :
            "to exercise the offline input lifecycle without using a microphone; " +
            (mode == GestureMode.Toggle ? "tap it again to stop." : "release it to stop.")) +
        " Pressing Enter or Space on this button does not record.";

    private void Availability(bool available)
    {
        lastPillStyle = null;
        if (available) RefreshPillStyle();
        if (disposed) return;
        if (available)
        {
            lastError = null;
            report(captureBackend ? "Capture input controller connected; status-only lifecycle, no delivery." :
                "Offline input controller connected; no microphone, transcription, insertion or send.");
        }
        else if (coordinator.State != GestureState.Idle)
        {
            // A failed connect attempt while idle has nothing to fail; logging two ignored decisions per retry was only noise.
            if (captureBackend) operationFailure = "Capture backend disconnected. Operation cancelled; no delivery.";
            Apply(coordinator.BackendFailed(coordinator.Generation, captureBackend ? "CaptureControllerDisconnected" : "OfflineControllerDisconnected"));
            Apply(coordinator.CaptureStopped(coordinator.Generation));
        }
        UpdateMic();
    }

    private void Failure(Exception error)
    {
        if (disposed || lastError == error.GetType().FullName) return;
        microphoneLevel = 0;
        toolbar.UpdateMicrophoneFeedback(false, 0);
        lastError = error.GetType().FullName;
        reportError(error);
        UpdateMic();
    }

    private void Apply(InputGestureDecision decision)
        => Publish(decision, true);

    private void Publish(InputGestureDecision decision, bool dispatch)
    {
        if (disposed) return;
        if (decision.Action == GestureAction.RequestCapture || coordinator.State != GestureState.Listening) microphoneLevel = 0;
        if (captureBackend && decision.Action == GestureAction.RequestCapture) { operationFailure = null; lastError = null; }
        report((captureBackend ? "Capture input: decision=" : "Offline input: decision=") + decision.Reason + "; action=" + decision.Action +
            "; state=" + decision.State + "; generation=" + decision.Generation + "; reviewOnly=" + decision.ReviewOnly + ".");
        UpdateMic();
        if (captureBackend && dispatch && decision.Action == GestureAction.RequestCapture)
        {
            if (client?.Connected == true)
            {
                long? windowHandle = observer.InputWindowHandle;
                _ = StartAfterReadAloudAsync(client, decision.Generation, windowHandle);
            }
            return;
        }
        if (captureBackend && decision.Action == GestureAction.CancelCapture && pendingReadAloud != null)
        {
            long generation = pendingReadAloudGeneration;
            CancelReadAloudWait();
            Apply(coordinator.CaptureStopped(generation));
            return;
        }
        if (captureBackend && coordinator.State == GestureState.Idle) ReleaseReadAloudPause();
        InputMessageKind? command = decision.Action == GestureAction.RequestCapture ? InputMessageKind.Start :
            decision.Action == GestureAction.FinalizeCapture ? InputMessageKind.Stop :
            decision.Action == GestureAction.CancelCapture ? InputMessageKind.Cancel : (InputMessageKind?)null;
        if (dispatch && command.HasValue && client?.Connected == true) _ = SendAsync(client, command.Value, decision.Generation);
    }

    private async Task StartAfterReadAloudAsync(InputControllerClient destination, long generation, long? windowHandle)
    {
        var wait = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        pendingReadAloud = wait;
        pendingReadAloudGeneration = generation;
        UpdateMic();
        Task<IDisposable>? acknowledgement = null;
        try
        {
            report("Capture input: read-aloud stop requested; generation=" + generation + ".");
            acknowledgement = stopReadAloud(wait.Token);
            Task cancelled = Task.Delay(Timeout.Infinite, wait.Token);
            if (await Task.WhenAny(acknowledgement, cancelled).ConfigureAwait(false) != acknowledgement)
            {
                _ = RetireLateReadAloudAsync(acknowledgement);
                bool timedOut = false;
#pragma warning disable VSTHRD001 // Use this instance's owning dispatcher, including in synthetic offline hosts.
                await timer.Dispatcher.InvokeAsync(() => timedOut = pendingReadAloud == wait).Task.ConfigureAwait(false);
#pragma warning restore VSTHRD001
                if (timedOut) throw new TimeoutException("Read-aloud stop was not acknowledged within five seconds.");
                return;
            }
            IDisposable pause = await acknowledgement.ConfigureAwait(false);
            Task? start = null;
#pragma warning disable VSTHRD001 // Only the owner may revalidate the gesture or dispatch capture Start.
            await timer.Dispatcher.InvokeAsync(() =>
            {
                if (disposed || pendingReadAloud != wait || client != destination || !destination.Connected ||
                    coordinator.Generation != generation || coordinator.State != GestureState.Starting)
                { pause.Dispose(); return; }
                if (wait.IsCancellationRequested)
                { pause.Dispose(); throw new TimeoutException("Read-aloud stop was acknowledged after its deadline."); }
                readAloudPause = pause;
                pendingReadAloud = null;
                report("Capture input: read-aloud stop acknowledged; generation=" + generation + ".");
                UpdateMic();
                if (!disposed && client == destination && destination.Connected && coordinator.Generation == generation &&
                    coordinator.State == GestureState.Starting)
                    // The effective send-after-inserting choice is read once, when recording starts, and applies to this recording only.
                    start = SendAsync(destination, InputMessageKind.Start, generation, windowHandle,
                        VoiceRuntimeSettings.AutoSend && windowHandle.HasValue, VoiceRuntimeSettings.LivePreview && windowHandle.HasValue,
                        windowHandle.HasValue ? VoiceRuntimeSettings.RecordLimit : 0,
                        VoiceRuntimeSettings.RecordingSource == RecordingSource.ComputerAudio && windowHandle.HasValue);
                else ReleaseReadAloudPause();
            }).Task.ConfigureAwait(false);
#pragma warning restore VSTHRD001
#pragma warning disable VSTHRD003 // The command was started on the owning dispatcher above; no synchronous wait.
            if (start != null) await start.ConfigureAwait(false);
#pragma warning restore VSTHRD003
        }
        catch (Exception error) when (error is IOException || error is InvalidOperationException ||
            error is OperationCanceledException || error is TimeoutException || error is System.ComponentModel.Win32Exception)
        {
            if (!timer.Dispatcher.HasShutdownStarted)
            {
#pragma warning disable VSTHRD001 // Failure presentation and generation retirement belong to this dispatcher.
                await timer.Dispatcher.InvokeAsync(() =>
                {
                    if (disposed || pendingReadAloud != wait || coordinator.Generation != generation) return;
                    pendingReadAloud = null;
                    RetireFailure(generation, "ReadAloudStopFailed", new IOException("Read-aloud stop could not be confirmed; recording did not start.", error));
                    operationFailure = "Read-aloud stop failed or timed out. Recording did not start; retry when ready.";
                    UpdateMic();
                }).Task.ConfigureAwait(false);
#pragma warning restore VSTHRD001
            }
        }
        finally
        {
            if (!timer.Dispatcher.HasShutdownStarted)
            {
#pragma warning disable VSTHRD001 // Clear the exact wait, never a newer gesture's pending stop.
                await timer.Dispatcher.InvokeAsync(() => { if (pendingReadAloud == wait) pendingReadAloud = null; }).Task.ConfigureAwait(false);
#pragma warning restore VSTHRD001
            }
            wait.Dispose();
        }
    }

    private async Task RetireLateReadAloudAsync(Task<IDisposable> acknowledgement)
    {
#pragma warning disable VSTHRD003 // Observe the bounded operation's obsolete result without blocking the dispatcher.
        try { (await acknowledgement).Dispose(); }
#pragma warning restore VSTHRD003
        catch (Exception error) when (error is IOException || error is InvalidOperationException ||
            error is OperationCanceledException || error is TimeoutException || error is System.ComponentModel.Win32Exception)
        { if (!(error is OperationCanceledException)) Post(() => Failure(error)); }
    }

    private void CancelReadAloudWait()
    {
        CancellationTokenSource? wait = pendingReadAloud;
        pendingReadAloud = null;
        wait?.Cancel();
        ReleaseReadAloudPause();
    }

    private void ReleaseReadAloudPause()
    {
        readAloudPause?.Dispose();
        readAloudPause = null;
    }

    private async Task SendAsync(InputControllerClient destination, InputMessageKind kind, long generation, long? windowHandle = null, bool autoSend = false, bool livePreview = false, int recordSeconds = 0, bool computerAudio = false)
    {
        try { await destination.SendAsync(kind, generation, windowHandle, autoSend, livePreview, recordSeconds, computerAudio); }
        catch (OperationCanceledException) { CommandFailed(destination, new IOException(captureBackend ? "Capture input command cancelled." : "Offline input command cancelled.")); }
        catch (IOException error) { CommandFailed(destination, error); }
        catch (InvalidOperationException error) { CommandFailed(destination, error); }
    }

    private void CommandFailed(InputControllerClient destination, Exception error)
    {
        if (disposed || client != destination) return;
        Failure(error);
        destination.Dispose();
    }

    private void Acknowledge(InputMessage message)
    {
        if (disposed || client == null || message.Session != client.Session) return;
        if (message.Kind == InputMessageKind.Level)
        {
            if (captureBackend && lastError == null && message.Generation == coordinator.Generation && coordinator.State == GestureState.Listening &&
                client.Connected && observer.InputAttached)
            {
                microphoneLevel = message.Level!.Value / 1000.0;
                toolbar.UpdateMicrophoneFeedback(true, microphoneLevel);
            }
            return;
        }
        if (captureBackend && pendingReadAloud != null && message.Generation == coordinator.Generation)
        {
            RetireFailure(message.Generation, "CaptureStatusBeforeReadAloudStop", new InvalidDataException("Capture status arrived before read-aloud stop acknowledgement."));
            return;
        }
        switch (message.Kind)
        {
            case InputMessageKind.Ready: Apply(coordinator.CaptureReady(message.Generation)); break;
            case InputMessageKind.Stopped:
                if (captureBackend && message.Generation == coordinator.Generation) ReleaseReadAloudPause();
                if (captureBackend && message.Generation == coordinator.Generation && coordinator.State == GestureState.Listening)
                    Publish(coordinator.CaptureLimitReached(message.Generation), false);
                Apply(coordinator.CaptureStopped(message.Generation));
                break;
            case InputMessageKind.Failed:
                if (captureBackend) RetireFailure(message.Generation, "CaptureControllerFailed", new IOException("Capture backend operation failed."));
                break;
            case InputMessageKind.Cancelled:
                if (captureBackend && message.Generation == coordinator.Generation && coordinator.State != GestureState.Idle)
                    Publish(coordinator.Cancel("CaptureControllerCancelled"), false);
                Apply(coordinator.CaptureStopped(message.Generation));
                break;
            case InputMessageKind.Complete:
                if (captureBackend && message.Generation == coordinator.Generation && coordinator.State == GestureState.Cancelling)
                    Apply(coordinator.CaptureStopped(message.Generation));
                else if (captureBackend && message.Generation == coordinator.Generation && coordinator.State != GestureState.Idle && coordinator.State != GestureState.Transcribing)
                    RetireFailure(message.Generation, "CaptureControllerInvalidCompletion", new InvalidDataException("Capture controller completed before capture retirement."));
                else Apply(coordinator.ResultReady(message.Generation));
                break;
            case InputMessageKind.Ignored:
                report(captureBackend ? "Capture input controller rejected a duplicate or retired lifecycle command." :
                    "Offline input controller rejected a duplicate or retired lifecycle command.");
                if (message.Generation == coordinator.Generation && coordinator.State != GestureState.Idle)
                {
                    if (captureBackend) operationFailure = "Capture controller refused the operation. Retry when ready. No delivery.";
                    Failure(new InvalidDataException(captureBackend ? "Capture input controller refused the active operation." : "Offline input controller refused the active operation."));
                    Apply(coordinator.BackendFailed(message.Generation, captureBackend ? "CaptureControllerRefused" : "OfflineControllerRefused"));
                    Apply(coordinator.CaptureStopped(message.Generation));
                }
                break;
        }
    }

    private void RetireFailure(long generation, string reason, Exception error)
    {
        if (generation != coordinator.Generation || coordinator.State == GestureState.Idle) return;
        operationFailure = "External capture or transcription failed. Operation retired; retry when ready. No delivery.";
        Failure(error);
        Publish(coordinator.BackendFailed(generation, reason), false);
        Apply(coordinator.CaptureStopped(generation));
    }

    private void MouseDown(object sender, MouseButtonEventArgs args)
    {
        if (mic == null || !mic.IsEnabled) return;
        // This gesture owns the mouse event; ButtonBase must not move keyboard focus out of the composer.
        args.Handled = true;
        if (!mic.CaptureMouse()) { Failure(new InvalidOperationException(captureBackend ? "Capture mic mouse capture failed." : "Offline mic mouse capture failed.")); return; }
        observer.InputMouseDown();
    }

    private void MouseUp(object sender, MouseButtonEventArgs args)
    {
        if (mic == null || !mic.IsMouseCaptured) return;
        args.Handled = true;
        Point point = args.GetPosition(mic);
        observer.InputMouseUp(new Rect(0, 0, mic.ActualWidth, mic.ActualHeight).Contains(point));
        ReleaseMouse();
    }

    private void LostCapture(object sender, MouseEventArgs args)
    {
        if (!releasingMouse && !disposed) observer.InputCaptureLost();
    }

    private void ReleaseMouse()
    {
        releasingMouse = true;
        try { mic?.ReleaseMouseCapture(); }
        finally { releasingMouse = false; }
    }

    private void DetachMic()
    {
        if (mic == null) return;
        microphoneLevel = 0;
        toolbar.UpdateMicrophoneFeedback(false, 0);
        observer.InputCaptureLost();
        ReleaseMouse();
        mic.PreviewMouseLeftButtonDown -= MouseDown;
        mic.PreviewMouseLeftButtonUp -= MouseUp;
        mic.LostMouseCapture -= LostCapture;
        mic.IsEnabled = false;
        mic = null;
    }

    private void PostLevel(InputMessage message)
    {
        lock (levelLock)
        {
            if (disposed) return;
            latestLevel = message;
            if (levelPosted) return;
            levelPosted = true;
        }
        Post(() =>
        {
            InputMessage current;
            lock (levelLock) { current = latestLevel; levelPosted = false; }
            Acknowledge(current);
        });
    }

    private void Post(Action action)
    {
#pragma warning disable VSTHRD001
        _ = timer.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (!disposed) action(); }));
#pragma warning restore VSTHRD001
    }

    public void Dispose()
    {
        timer.Dispatcher.VerifyAccess();
        if (disposed) return;
        DetachMic();
        observer.Dispose();
        disposed = true;
        VoiceRuntimeSettings.Changed -= SettingsChanged;
        CancelReadAloudWait();
        timer.Stop();
        timer.Tick -= Tick;
        client?.Dispose();
    }
}