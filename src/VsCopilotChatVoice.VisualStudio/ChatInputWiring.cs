using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Input;

namespace VsCopilotChatVoice.VisualStudio;

internal sealed class ChatInputWiring : IDisposable
{
    private readonly ChatToolbarIntegration toolbar;
    private readonly Action<string> report;
    private readonly Action<Exception> reportError;
    private readonly ChatGesturePoc observer;
    private readonly InputGestureCoordinator coordinator;
    private readonly DispatcherTimer timer;
    private InputControllerClient? client;
    private Task? connection;
    private Button? mic;
    private bool releasingMouse;
    private bool disposed;
    private string? lastError;

    internal static bool IsEnabled(string[]? args = null, string? optIn = null) =>
        ChatGesturePoc.IsEnabled(args, optIn ?? Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_INPUT_OFFLINE") ?? "");

    internal ChatInputWiring(ChatToolbarIntegration toolbar, GestureKey control, Action<string> report, Action<Exception> reportError)
    {
        this.toolbar = toolbar ?? throw new ArgumentNullException(nameof(toolbar));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        this.reportError = reportError ?? throw new ArgumentNullException(nameof(reportError));
        toolbar.Dispatcher.VerifyAccess();
        coordinator = new InputGestureCoordinator(GestureMode.Hold, control, autoSend: false);
        observer = new ChatGesturePoc(() => toolbar.ChatPicker, report, reportError, GestureMode.Hold, control);
        observer.ConnectInput(coordinator, () => client?.Connected == true, Apply);
        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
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
        if (connection != null && !connection.IsCompleted) return;
        if (connection?.IsFaulted == true) Failure(connection.Exception!.GetBaseException());
        if (client != null) Availability(false);
        client?.Dispose();
        InputControllerClient? next = null;
        next = new InputControllerClient(Process.GetCurrentProcess().Id,
            message => Post(() => Acknowledge(message)),
            available => Post(() => { if (client == next) Availability(available); }),
            error => Post(() => { if (client == next) Failure(error); }));
        client = next;
        connection = next.RunAsync();
    }

    private void UpdateMic()
    {
        if (mic == null) return;
        bool available = client?.Connected == true && observer.InputAttached;
        string status = available ? "Offline input lifecycle: " + coordinator.State + ". No microphone or delivery." :
            "Offline input unavailable: start the external offline controller and open one supported chat.";
        mic.IsEnabled = available;
        mic.SetResourceReference(Control.ForegroundProperty, available ? SystemColors.ControlTextBrushKey : SystemColors.GrayTextBrushKey);
        mic.ToolTip = status;
        AutomationProperties.SetName(mic, available ? "Offline hold-to-talk lifecycle (no microphone)" : "Offline input unavailable");
        AutomationProperties.SetHelpText(mic, status);
    }

    private void Availability(bool available)
    {
        if (disposed) return;
        if (available) { lastError = null; report("Offline input controller connected; no microphone, transcription, insertion or send."); }
        else if (coordinator.State != GestureState.Idle)
        {
            // A failed connect attempt while idle has nothing to fail; logging two ignored decisions per retry was only noise.
            Apply(coordinator.BackendFailed(coordinator.Generation, "OfflineControllerDisconnected"));
            Apply(coordinator.CaptureStopped(coordinator.Generation));
        }
        UpdateMic();
    }

    private void Failure(Exception error)
    {
        if (disposed || lastError == error.GetType().FullName) return;
        lastError = error.GetType().FullName;
        reportError(error);
        UpdateMic();
    }

    private void Apply(InputGestureDecision decision)
    {
        if (disposed) return;
        report("Offline input: decision=" + decision.Reason + "; action=" + decision.Action +
            "; state=" + decision.State + "; generation=" + decision.Generation + "; reviewOnly=" + decision.ReviewOnly + ".");
        UpdateMic();
        InputMessageKind? command = decision.Action == GestureAction.RequestCapture ? InputMessageKind.Start :
            decision.Action == GestureAction.FinalizeCapture ? InputMessageKind.Stop :
            decision.Action == GestureAction.CancelCapture ? InputMessageKind.Cancel : (InputMessageKind?)null;
        if (command.HasValue && client?.Connected == true) _ = SendAsync(client, command.Value, decision.Generation);
    }

    private async Task SendAsync(InputControllerClient destination, InputMessageKind kind, long generation)
    {
        try { await destination.SendAsync(kind, generation); }
        catch (OperationCanceledException) { CommandFailed(destination, new IOException("Offline input command cancelled.")); }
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
        switch (message.Kind)
        {
            case InputMessageKind.Ready: Apply(coordinator.CaptureReady(message.Generation)); break;
            case InputMessageKind.Stopped:
            case InputMessageKind.Cancelled: Apply(coordinator.CaptureStopped(message.Generation)); break;
            case InputMessageKind.Complete: Apply(coordinator.ResultReady(message.Generation)); break;
            case InputMessageKind.Ignored:
                report("Offline input controller rejected a duplicate or retired lifecycle command.");
                if (message.Generation == coordinator.Generation && coordinator.State != GestureState.Idle)
                {
                    Failure(new InvalidDataException("Offline input controller refused the active operation."));
                    Apply(coordinator.BackendFailed(message.Generation, "OfflineControllerRefused"));
                    Apply(coordinator.CaptureStopped(message.Generation));
                }
                break;
        }
    }

    private void MouseDown(object sender, MouseButtonEventArgs args)
    {
        if (mic == null || !mic.IsEnabled) return;
        if (!mic.CaptureMouse()) { Failure(new InvalidOperationException("Offline mic mouse capture failed.")); return; }
        observer.InputMouseDown();
    }

    private void MouseUp(object sender, MouseButtonEventArgs args)
    {
        if (mic == null || !mic.IsMouseCaptured) return;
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
        observer.InputCaptureLost();
        ReleaseMouse();
        mic.PreviewMouseLeftButtonDown -= MouseDown;
        mic.PreviewMouseLeftButtonUp -= MouseUp;
        mic.LostMouseCapture -= LostCapture;
        mic.IsEnabled = false;
        mic = null;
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
        timer.Stop();
        timer.Tick -= Tick;
        client?.Dispose();
    }
}