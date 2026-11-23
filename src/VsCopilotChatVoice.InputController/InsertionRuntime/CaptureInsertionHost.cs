#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InputController;

// Created only with both gates. This dispatcher owns recovery policy/clipboard/UI; provider work uses its own bounded STA.
internal sealed class CaptureInsertionHost : ICaptureInsertion, IDisposable
{
    private readonly int owner;
    private readonly Action<string> report;
    private readonly Thread thread;
    private readonly TaskCompletionSource<Control> ready = new TaskCompletionSource<Control>(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Dictionary<long, InsertionCoordinator> requests = new Dictionary<long, InsertionCoordinator>();
    private InsertionRecoverySurfaces? surfaces;
    private RecoveryClipboardBackend? recoveryClipboard;
    private bool disposed;

    private CaptureInsertionHost(int owner, Action<string> report)
    {
        this.owner = owner; this.report = report ?? throw new ArgumentNullException(nameof(report));
        thread = new Thread(Loop) { IsBackground = true, Name = "Capture insertion/recovery STA" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }
    internal static CaptureInsertionHost? Create(string? insertionGate, string? captureGate, int owner, Action<string> report) =>
        InsertionCoordinator.IsEnabled(insertionGate, captureGate) ? new CaptureInsertionHost(owner, report) : null;

    private void Loop()
    {
        try
        {
            using var control = new Control();
            IntPtr handle = control.Handle;
            surfaces = new InsertionRecoverySurfaces(handle, report);
            using var clipboard = new RecoveryClipboardBackend(new NativeRecoveryClipboard());
            recoveryClipboard = clipboard;
            ready.TrySetResult(control);
            Application.Run();
        }
        catch (Exception error) when (error is InvalidOperationException || error is IOException || error is System.ComponentModel.Win32Exception)
        {
            ready.TrySetException(error);
            report("insertion-host-failed:" + error.GetType().Name);
        }
        finally
        {
            foreach (InsertionCoordinator coordinator in requests.Values) coordinator.Dispose();
            surfaces?.Dispose();
        }
    }

    private async Task<T> InvokeAsync<T>(Func<T> operation, CancellationToken cancellation = default)
    {
        if (disposed) throw new ObjectDisposedException(nameof(CaptureInsertionHost));
        if (await Task.WhenAny(ready.Task, Task.Delay(TimeSpan.FromSeconds(5), cancellation)).ConfigureAwait(false) != ready.Task)
        {
            cancellation.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Insertion dispatcher startup was not acknowledged.");
        }
        Control control = await ready.Task.ConfigureAwait(false);
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        control.BeginInvoke(new Action(() =>
        {
            try { cancellation.ThrowIfCancellationRequested(); result.TrySetResult(operation()); }
            catch (Exception error) { result.TrySetException(error); }
        }));
        return await result.Task.ConfigureAwait(false);
    }

    public Task<bool> PrepareAsync(long generation, long? window, CancellationToken cancellation) => InvokeAsync(() =>
    {
        var retired = new List<long>();
        foreach (var pair in requests)
        {
            if (pair.Value.Recovery.Available)
            { pair.Value.RefreshRecovery(); report("insertion-start-refused:RecoveryPending"); return false; }
            pair.Value.Dispose(); retired.Add(pair.Key);
        }
        foreach (long key in retired) requests.Remove(key);
        IntPtr hwnd = window.HasValue ? new IntPtr(window.Value) : IntPtr.Zero;
        var resolver = new MetadataInsertionResolver(report);
        InsertionCoordinator coordinator = InsertionCoordinator.Create("1", "1", Guid.NewGuid(), hwnd, owner, resolver,
            target => new ProviderInsertionAdapter(target), new GuardedClipboardAdapter(recoveryClipboard!), surfaces!, report)!;
        requests.Add(generation, coordinator);
        coordinator.Prepare(cancellation);
        return true;
    }, cancellation);

    public Task<bool> CompleteAsync(long generation, string transcript, CancellationToken cancellation, Func<bool> admitMutation) => InvokeAsync(() =>
    {
        if (!requests.TryGetValue(generation, out InsertionCoordinator? request)) throw new InvalidOperationException("The insertion request was not prepared.");
        return request.Complete(transcript, cancellation, admitMutation);
    }, cancellation);

    public Task CancelAsync(long generation) => InvokeAsync(() =>
    {
        if (requests.TryGetValue(generation, out InsertionCoordinator? request))
        { request.Cancel(); request.Dispose(); requests.Remove(generation); surfaces!.Clear(); }
        return true;
    });

    public void Dispose()
    {
        if (disposed) return;
        try
        {
            Task<bool> stopped = InvokeAsync(() => { Application.ExitThread(); return true; });
            if (!stopped.Wait(TimeSpan.FromSeconds(5))) report("insertion-host-stop-unverified");
            else stopped.GetAwaiter().GetResult();
        }
        finally { disposed = true; }
        if (!thread.Join(TimeSpan.FromSeconds(5))) report("insertion-host-stop-unverified");
    }
}

internal sealed class MetadataInsertionResolver : IInsertionTargetResolver
{
    private readonly Action<string> report;
    internal MetadataInsertionResolver(Action<string> report) => this.report = report;
    public InsertionTargetModel? Resolve(IntPtr window, int owner, CancellationToken cancellation)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            BridgeResponse response = ChatMetadataClient.DiscoverAsync(BridgeProtocol.PipeName(owner), owner, null, timeout.Token).GetAwaiter().GetResult();
            if (response.Code != "Ok" || response.Targets.Length != 1)
            { report("insertion-origin-unavailable:MetadataAmbiguous"); return null; }
            return new InsertionTargetModel(response.InstanceId, window, owner, response.Targets[0]);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        { report("insertion-origin-unavailable:MetadataTimeout"); return null; }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ObjectDisposedException || error is ArgumentException)
        { report("insertion-origin-unavailable:" + error.GetType().Name); return null; }
    }
}

internal sealed class ProviderInsertionAdapter : IInsertionAdapter
{
    private readonly UiaChatProvider provider;
    private readonly UiaDraftHelper helper;
    private readonly IUiaInputFocuser focuser;
    internal ProviderInsertionAdapter(InsertionTargetModel target)
    {
        var desktop = new UiaRealDesktop();
        provider = UiaChatProvider.Attach(desktop, new UiaRealTree(), target.Window, target.OwnerPid, target.Origin,
            new UiaProviderOptions(TimeSpan.FromMilliseconds(500)), paste: new UiaPasteServices(new UiaRealClipboard(), new UiaRealKeySender()));
        helper = new UiaDraftHelper(provider.Observer, provider.Writers, null,
            new UiaInsertionOptions(enabled: true, sendAuthorized: false, acceptBestEffortGuard: true));
        Target = new UiaCommitTarget(helper);
        focuser = new UiaGuardedInputFocuser(desktop, new UiaRealInputClicker());
    }
    public ICommitTarget Target { get; }
    public UiaInsertionReport Report => helper.LastReport;
    public UiaProviderRefusal ProviderRefusal => provider.LastRefusal;
    public UiaBeginResult Begin(Guid request, CommitOrigin origin, CancellationToken cancellation) => helper.Begin(request, origin, cancellation);
    public UiaProviderRefusal Focus(ExternalDraftBinding binding, CancellationToken cancellation) => provider.FocusIdentifiedInput(focuser, binding, cancellation);
    public void SetMutationAdmission(Func<bool> admitMutation) => provider.MutationAdmission = admitMutation;
    public void Dispose() { helper.End(helper.ActiveRequestId); provider.Dispose(); }
}

internal sealed class InsertionRecoverySurfaces : IInsertionRecoverySurfaceFactory, IDisposable
{
    private readonly List<RecoveryForm> forms = new List<RecoveryForm>();
    private readonly Action<string> report;
    internal InsertionRecoverySurfaces(IntPtr recoveryWindow, Action<string> report) { RecoveryWindow = recoveryWindow; this.report = report; }
    public IntPtr RecoveryWindow { get; }
    public IOriginRecoverySurface Create(ExternalDraftBinding binding)
    {
        for (int i = forms.Count - 1; i >= 0; i--)
            if (!forms[i].Visible) { forms[i].Dispose(); forms.RemoveAt(i); }
        var form = new RecoveryForm(binding, report); forms.Add(form); return form;
    }
    internal void Clear() { foreach (RecoveryForm form in forms) form.Dispose(); forms.Clear(); }
    public void Dispose() => Clear();

    private sealed class RecoveryForm : Form, IOriginRecoverySurface
    {
        private readonly ExternalDraftBinding binding;
        private readonly Label status = new Label { AutoSize = true, MaximumSize = new System.Drawing.Size(420, 0) };
        private readonly Button copy = new Button { Text = "Copy transcript", AutoSize = true };
        private readonly Button dismiss = new Button { Text = "Dismiss transcript", AutoSize = true };
        private RecoveryPresentation? presentation;
        internal RecoveryForm(ExternalDraftBinding binding, Action<string> report)
        {
            this.binding = binding;
            Text = "Copilot Voice - insertion recovery"; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true;
            var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16) };
            layout.Controls.Add(status); layout.Controls.Add(copy); layout.Controls.Add(dismiss); Controls.Add(layout);
            ApplyAccessibility(layout);
            copy.Click += (sender, args) => presentation?.Copy?.Invoke();
            dismiss.Click += (sender, args) => presentation?.Dismiss?.Invoke();
            FormClosing += (sender, args) =>
            {
                if (args.CloseReason == CloseReason.UserClosing) { args.Cancel = true; presentation?.Dismiss?.Invoke(); Hide(); }
            };
            report("insertion-recovery-surface-created");
        }
        // Static metadata only: the status label keeps its own text as its accessible name, and the transcript never enters any property.
        // Escape is wired through CancelButton, which runs the same Dismiss callback as the Dismiss button.
        private void ApplyAccessibility(Control layout)
        {
            Name = "VsCopilotChatVoiceRecoveryForm";
            AccessibleName = "Copilot Voice insertion recovery";
            AccessibleDescription = "Recovery actions for a transcript that was not inserted into the chat draft. Copy transcript copies it to the clipboard; Dismiss transcript discards it.";
            AccessibleRole = AccessibleRole.Dialog;
            layout.Name = "VsCopilotChatVoiceRecoveryLayout";
            status.Name = "VsCopilotChatVoiceRecoveryStatus";
            status.AccessibleRole = AccessibleRole.StaticText;
            status.TabStop = false;
            status.TabIndex = 0;
            copy.Name = "VsCopilotChatVoiceRecoveryCopy";
            copy.AccessibleName = copy.Text;
            copy.AccessibleDescription = "Copies the transcript to the clipboard so it can be pasted into the chat.";
            copy.TabStop = true;
            copy.TabIndex = 1;
            dismiss.Name = "VsCopilotChatVoiceRecoveryDismiss";
            dismiss.AccessibleName = dismiss.Text;
            dismiss.AccessibleDescription = "Discards the transcript without copying it.";
            dismiss.TabStop = true;
            dismiss.TabIndex = 2;
            CancelButton = dismiss;
        }
        protected override bool ShowWithoutActivation => true;
        public Guid InstanceId => binding.InstanceId;
        public IntPtr Window => binding.Window;
        public bool IsAlive => !IsDisposed;
        public void Present(RecoveryPresentation value)
        {
            presentation = value;
            status.Text = value.Notice?.Message ?? value.View.Message;
            copy.Enabled = value.Copy != null; dismiss.Enabled = value.Dismiss != null;
            if (value.View.Available) Show(); else Hide();
        }
    }
}