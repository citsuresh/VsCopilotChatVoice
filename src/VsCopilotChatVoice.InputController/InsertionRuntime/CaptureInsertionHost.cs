#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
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
            using var clipboard = new RecoveryClipboardBackend(new NativeRecoveryClipboard(),
                report: reason => report("insertion-recovery-copy:" + reason));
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

    private async Task<T> InvokeAsyncOperation<T>(Func<Task<T>> operation, CancellationToken cancellation = default)
    {
        if (disposed) throw new ObjectDisposedException(nameof(CaptureInsertionHost));
        if (await Task.WhenAny(ready.Task, Task.Delay(TimeSpan.FromSeconds(5), cancellation)).ConfigureAwait(false) != ready.Task)
        {
            cancellation.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Insertion dispatcher startup was not acknowledged.");
        }
        Control control = await ready.Task.ConfigureAwait(false);
        var result = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        control.BeginInvoke(new Action(async () =>
        {
            try { result.TrySetResult(await operation().ConfigureAwait(true)); }
            catch (Exception error) { result.TrySetException(error); }
        }));
        return await result.Task.ConfigureAwait(false);
    }

    public Task<bool> PrepareAsync(long generation, long? window, bool autoSend, CancellationToken cancellation) => InvokeAsync(() =>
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
        Guid requestId = Guid.NewGuid();
        // Content-free correlation: maps the capture generation to this insertion request so both logs can be joined.
        report("insertion-request gen=" + generation + " request=" + requestId.ToString("N") + " autoSend=" + autoSend);
        InsertionCoordinator coordinator = InsertionCoordinator.Create("1", "1", requestId, hwnd, owner, resolver,
            target => new ProviderInsertionAdapter(target, report, autoSend), new GuardedClipboardAdapter(recoveryClipboard!), surfaces!, report,
            allowBusyDraft: true, autoSend: autoSend)!;
        requests.Add(generation, coordinator);
        coordinator.RetryInsertionAsync = retryCancellation => RetryInsertionAsync(coordinator, hwnd, retryCancellation);
        coordinator.Prepare(cancellation);
        return true;
    }, cancellation);

    private long retryAttempt;
    private const int RetryDeadlineMilliseconds = 15000;

    private async Task<RecoveryRetryResult> RetryInsertionAsync(InsertionCoordinator original, IntPtr hwnd, CancellationToken callerCancellation)
    {
        long attempt = Interlocked.Increment(ref retryAttempt);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(callerCancellation);
        deadline.CancelAfter(RetryDeadlineMilliseconds);
        bool valid = true;
        Task<RecoveryRetryResult> work = original.TryAgainAsync(
            () =>
            {
                BringResult brought = ForegroundAccess.BringForwardAsync(() => true, () => CaptureControllerServer.IsForegroundWindow(hwnd.ToInt64()), () => ForegroundAccess.IsMinimized(hwnd.ToInt64()),
                    () => int.MaxValue, () => ForegroundAccess.TryBringForward(hwnd.ToInt64()), ms => { System.Threading.Thread.Sleep(ms); return Task.CompletedTask; },
                    report, CancellationToken.None).GetAwaiter().GetResult();
                return brought == BringResult.Brought || brought == BringResult.NotNeeded;
            },
            deadline.Token, () => valid && attempt == Volatile.Read(ref retryAttempt) && !deadline.IsCancellationRequested);
        Task finished = await Task.WhenAny(work, Task.Delay(RetryDeadlineMilliseconds, callerCancellation));
        if (finished != work)
        {
            valid = false;
            Interlocked.Increment(ref retryAttempt);
            deadline.Cancel();
            string reason = callerCancellation.IsCancellationRequested ? "RetryCancelled" : "RetryTimeout";
            report("insertion-retry-result:" + reason);
            return new RecoveryRetryResult(reason);
        }
        valid = false;
        RecoveryRetryResult result = await work;
        report("insertion-retry-result:" + (result.Failure ?? "Inserted"));
        return result;
    }

    private const int AutomaticRetryAttempts = 2;
    private const int AutomaticRetryDelayMilliseconds = 350;

    public Task<bool> CompleteAsync(long generation, string transcript, CancellationToken cancellation, Func<bool> admitMutation, Action<string>? phase = null) => InvokeAsyncOperation(async () =>
    {
        if (!requests.TryGetValue(generation, out InsertionCoordinator? request)) throw new InvalidOperationException("The insertion request was not prepared.");
        // Content-free: the transcript length only, so a failed insertion can be matched to its capture without logging text.
        report("insertion-payload gen=" + generation + " chars=" + transcript.Length);
        // Bound at the start unless another window was in front then; try again now that the chat window has been brought forward.
        request.Rebind(cancellation);
        bool inserted = request.Complete(transcript, cancellation, admitMutation, phase, presentRecovery: false);
        if (inserted) return true;
        bool automaticRetryEligible = request.AutomaticRetryEligible;
        report("insertion-auto-retry-decision:eligible=" + automaticRetryEligible + ":refusal=" + request.Refusal + ":reason=" + (request.Notice?.Reason ?? "None") + ":textMayBeInDraft=" + request.Recovery.TextMayBeInDraft);
        if (!automaticRetryEligible)
        {
            if (request.Recovery.TextMayBeInDraft) request.RefreshRecovery();
            else request.DiscardSafeRecovery();
            return false;
        }

        for (int attempt = 1; attempt <= AutomaticRetryAttempts; attempt++)
        {
            cancellation.ThrowIfCancellationRequested();
            await Task.Delay(AutomaticRetryDelayMilliseconds, cancellation).ConfigureAwait(true);
            report("insertion-auto-retry attempt=" + attempt);
            RecoveryRetryResult retry = await RetryInsertionAsync(request, request.Window, cancellation).ConfigureAwait(true);
            if (retry.Failure == null)
            {
                if (request.ApplyAutomaticRetrySuccess()) return true;
                break;
            }
            request.ApplyAutomaticRetryFailure(retry);
        }
        if (request.Recovery.TextMayBeInDraft)
        {
            report("insertion-auto-retry-disposition:RecoveryPending");
            request.RefreshRecovery();
        }
        else
        {
            report("insertion-auto-retry-disposition:DiscardedSafeFailure");
            request.DiscardSafeRecovery();
        }
        return false;
    }, cancellation);

    // True while any failed insertion's text is retained for the person's Copy or Dismiss decision (the controller is not stopped then).
    public Task<bool> HasPendingWorkAsync() => InvokeAsync(() =>
    {
        foreach (var pair in requests) if (pair.Value.Recovery.Available) return true;
        return false;
    });

    public Task<bool> RecoveryPendingAsync(long generation) => InvokeAsync(() =>
        requests.TryGetValue(generation, out InsertionCoordinator? request) && request.Recovery.Available);

    public Task SuppressSendAsync(long generation) => InvokeAsync(() =>
    {
        if (requests.TryGetValue(generation, out InsertionCoordinator? request)) request.SuppressSend();
        return true;
    });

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
            // Distinct content-free reasons: Test4 logged "Ambiguous" when the bridge actually reported zero targets.
            if (response.Code != "Ok") { report("insertion-origin-unavailable:MetadataRefused:" + response.Code); return null; }
            if (response.Targets.Length == 0) { report("insertion-origin-unavailable:MetadataNoTarget"); return null; }
            if (response.Targets.Length != 1) { report("insertion-origin-unavailable:MetadataAmbiguous"); return null; }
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
    private readonly Action<string> report;
    internal ProviderInsertionAdapter(InsertionTargetModel target, Action<string> report, bool autoSend = false)
    {
        this.report = report;
        var desktop = new UiaRealDesktop();
        provider = UiaChatProvider.Attach(desktop, new UiaRealTree(), target.Window, target.OwnerPid, target.Origin,
            // Each UIA read/write of the live VS chat takes seconds here (a whole-window inspect measured 7 to 57 s), so the
            // earlier 500 ms deadline made every insertion fail with WorkerTimeout before it could act.
            new UiaProviderOptions(TimeSpan.FromSeconds(20), allowBusyDraft: true, allowNonEmptyDraft: true,
                inspectChatButtons: autoSend), paste: CreatePasteServices(report));
        // Send exists only when the user's "Send after inserting" choice was on for this recording; otherwise no sender is built
        // and nothing is authorized. Even then the helper sends at most once, only into a verified-empty composer, only when idle.
        helper = new UiaDraftHelper(provider.Observer, provider.Writers, autoSend ? new UiaProviderSendInvoker(provider) : null,
            // A typed draft is appended to (caret at the end, exact-result verification) and never sent; only an empty draft can be sent.
            new UiaInsertionOptions(enabled: true, allowNonEmptyDraft: true, sendAuthorized: autoSend, acceptBestEffortGuard: true, allowBusyDraft: true));
        Target = new UiaCommitTarget(helper);
        focuser = new UiaGuardedInputFocuser(desktop, new UiaRealInputClicker());
    }
    public ICommitTarget Target { get; }
    // The real keyboard sender is also the typing fallback for a clipboard that cannot be saved (it never touches the clipboard).
    private static UiaPasteServices CreatePasteServices(Action<string> report)
    {
        var keys = new UiaRealKeySender();
        return new UiaPasteServices(new UiaRealClipboard(report), keys, typer: keys);
    }
    public UiaInsertionReport Report => helper.LastReport;
    // A caret refusal also logs the content-free caret/selection state (booleans only) so it can be attributed from the log.
    private UiaProviderRefusal lastLogged;
    private bool loggedTyping, loggedSendState;
    public UiaProviderRefusal ProviderRefusal
    {
        get
        {
            UiaProviderRefusal refusal = provider.LastRefusal;
            if (refusal == UiaProviderRefusal.CaretNotAtEnd && lastLogged != refusal) report("insertion-caret-state:" + provider.LastCaretDetail);
            // Content-free: whether the clipboard could not be saved so the text was typed instead of pasted, and how that ended.
            if (refusal == UiaProviderRefusal.RevisionChanged && provider.LastSendDetail.Length != 0 && !loggedSendState)
            { loggedSendState = true; report("insertion-send-state:" + provider.LastSendDetail); }
            UiaPasteReport paste = provider.LastPaste;
            if (paste.TypedFallback && !loggedTyping) { loggedTyping = true; report("insertion-typed-fallback:" + paste.Stage + ":verified=" + paste.DraftVerified + " chars=" + paste.TypedCharacters + " typeMs=" + paste.TypeMilliseconds + " verifyMs=" + paste.VerifyMilliseconds + " verifyReads=" + paste.VerifyReads + " lastFullRead=" + provider.LastReadTiming); }
            lastLogged = refusal;
            return refusal;
        }
    }
    // Focus is not required when recording starts; Complete re-focuses the identified composer through the guarded focuser.
    public UiaBeginResult Begin(Guid request, CommitOrigin origin, CancellationToken cancellation) => helper.Begin(request, origin, cancellation, requireFocus: false);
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
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);

        private readonly ExternalDraftBinding binding;
        private readonly Label status = new Label { AutoSize = true, MaximumSize = new System.Drawing.Size(420, 0) };
        // The retained transcript, shown (read-only, selectable, scrollable) before the Copy/Dismiss choice. It is the ONLY place the
        // text appears: never in the title, the status line, an accessible name or description, or any log.
        private readonly Label transcriptLabel = new Label { AutoSize = true, Text = "Transcript" };
        private readonly TextBox transcript = new TextBox
        {
            Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Width = 420, Height = 110,
            BorderStyle = BorderStyle.FixedSingle, TabStop = true
        };
        private const int MaximumShownCharacters = 20000;
        private readonly Button copy = new Button { Text = "Copy transcript", AutoSize = true };
        private readonly Button dismiss = new Button { Text = "Dismiss transcript", AutoSize = true };
        private readonly Button retry = new Button { Text = "Try inserting again", AutoSize = true };
        private RecoveryPresentation? presentation;
        private CancellationTokenSource? retryCancellation;
        private bool retryRunning;
        internal RecoveryForm(ExternalDraftBinding binding, Action<string> report)
        {
            this.binding = binding;
            Text = "Copilot Voice - insertion recovery"; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true;
            // Shown without activation by a background process, an ordinary window opened behind the foreground Visual Studio
            // and was reachable only from the taskbar. Topmost keeps the unsaved transcript's actions visible without taking focus.
            TopMost = true;
            var layout = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, Padding = new Padding(16) };
            layout.Controls.Add(status); layout.Controls.Add(transcriptLabel); layout.Controls.Add(transcript);
            layout.Controls.Add(retry); layout.Controls.Add(copy); layout.Controls.Add(dismiss); Controls.Add(layout);
            ApplyAccessibility(layout);
            retry.Click += async (sender, args) =>
            {
                Func<CancellationToken, Task>? runAsync = presentation?.RetryAsync;
                if (runAsync != null)
                {
                    retry.Enabled = false; copy.Enabled = false; dismiss.Enabled = false;
                    status.Text = "Trying to insert again...";
                    Update();
                    retryCancellation?.Cancel();
                    retryCancellation = new CancellationTokenSource();
                    retryRunning = true;
                    try { await runAsync(retryCancellation.Token); }
                    finally
                    {
                        retryRunning = false;
                        retryCancellation.Dispose(); retryCancellation = null;
                        bool inserted = presentation != null && presentation.RetryAsync == null && presentation.Retry == null &&
                            presentation.Copy == null && presentation.Dismiss == null;
                        if (inserted) Close();
                        else
                        {
                            retry.Enabled = presentation?.RetryAsync != null || presentation?.Retry != null;
                            copy.Enabled = presentation?.Copy != null;
                            dismiss.Enabled = presentation?.Dismiss != null;
                        }
                    }
                    return;
                }
                Action? run = presentation?.Retry;
                if (run == null) return;
                retry.Enabled = false; copy.Enabled = false; dismiss.Enabled = false;
                status.Text = "Trying to insert again...";
                Update();
                try { run(); }
                finally
                {
                    retry.Enabled = presentation?.Retry != null;
                    copy.Enabled = presentation?.Copy != null;
                    dismiss.Enabled = presentation?.Dismiss != null;
                }
            };
            copy.Click += (sender, args) => presentation?.Copy?.Invoke();
            dismiss.Click += (sender, args) => presentation?.Dismiss?.Invoke();
            FormClosing += (sender, args) =>
            {
                if (args.CloseReason == CloseReason.UserClosing)
                {
                    args.Cancel = true;
                    retryCancellation?.Cancel();
                    if (!retryRunning) presentation?.Dismiss?.Invoke();
                    Hide();
                }
            };
            report("insertion-recovery-surface-created");
        }
        // Static metadata only: the status label keeps its own text as its accessible name, and the transcript never enters any property.
        // Escape is wired through CancelButton, which runs the same Dismiss callback as the Dismiss button.
        private void ApplyAccessibility(Control layout)
        {
            Name = "VsCopilotChatVoiceRecoveryForm";
            AccessibleName = "Copilot Voice insertion recovery";
            AccessibleDescription = "Recovery actions for a transcript that was not inserted into the chat draft. Try inserting again tries to insert it once more; Copy transcript copies it to the clipboard; Dismiss transcript discards it.";
            AccessibleRole = AccessibleRole.Dialog;
            layout.Name = "VsCopilotChatVoiceRecoveryLayout";
            status.Name = "VsCopilotChatVoiceRecoveryStatus";
            status.AccessibleRole = AccessibleRole.StaticText;
            status.TabStop = false;
            status.TabIndex = 0;
            transcriptLabel.Name = "VsCopilotChatVoiceRecoveryTranscriptLabel";
            transcriptLabel.AccessibleRole = AccessibleRole.StaticText;
            transcriptLabel.TabStop = false;
            transcriptLabel.TabIndex = 1;
            // Static metadata only: the box announces what it is; its content is the transcript the user chose to keep.
            transcript.Name = "VsCopilotChatVoiceRecoveryTranscript";
            transcript.AccessibleName = "Kept transcript";
            transcript.AccessibleDescription = "The text that was not inserted into the chat. Read it, then copy or dismiss it.";
            transcript.AccessibleRole = AccessibleRole.Text;
            transcript.TabStop = true;
            transcript.TabIndex = 2;
            retry.Name = "VsCopilotChatVoiceRecoveryRetry";
            retry.AccessibleName = retry.Text;
            retry.AccessibleDescription = "Brings Visual Studio to the front and tries to insert the transcript into the chat draft again. It is unavailable when the text may already be in the draft.";
            retry.TabStop = true;
            retry.TabIndex = 3;
            copy.Name = "VsCopilotChatVoiceRecoveryCopy";
            copy.AccessibleName = copy.Text;
            copy.AccessibleDescription = "Copies the transcript to the clipboard so it can be pasted into the chat.";
            copy.TabStop = true;
            copy.TabIndex = 4;
            dismiss.Name = "VsCopilotChatVoiceRecoveryDismiss";
            dismiss.AccessibleName = dismiss.Text;
            dismiss.AccessibleDescription = "Discards the transcript without copying it.";
            dismiss.TabStop = true;
            dismiss.TabIndex = 5;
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
            copy.Enabled = value.Copy != null; dismiss.Enabled = value.Dismiss != null; retry.Enabled = value.Retry != null;
            // Show the kept text before the Copy/Dismiss offer; clear it as soon as nothing is retained so it does not linger in memory.
            SetTranscript(value.View.Available ? value.View.Transcript : null);
            if (value.View.Available)
            {
                PositionNearTargetWindow();
                Show();
            }
            else Hide();
        }

        private void PositionNearTargetWindow()
        {
            StartPosition = FormStartPosition.Manual;
            if (binding.Window == IntPtr.Zero || !GetWindowRect(binding.Window, out NativeRect target))
            {
                StartPosition = FormStartPosition.CenterScreen;
                return;
            }

            Rectangle targetBounds = Rectangle.FromLTRB(target.Left, target.Top, target.Right, target.Bottom);
            Screen screen = Screen.FromRectangle(targetBounds);
            Rectangle workArea = screen.WorkingArea;
            int x = targetBounds.Right - Width - 24;
            int y = targetBounds.Bottom - Height - 72;
            x = Math.Max(workArea.Left + 8, Math.Min(x, workArea.Right - Width - 8));
            y = Math.Max(workArea.Top + 8, Math.Min(y, workArea.Bottom - Height - 8));
            Location = new Point(x, y);
        }

        // Separate so it can be exercised without ever showing the window.
        internal void SetTranscript(string? kept)
        {
            transcript.Text = kept == null ? "" : kept.Length <= MaximumShownCharacters ? kept :
                kept.Substring(0, MaximumShownCharacters) + "\r\n[Shown shortened; Copy transcript copies all of it.]";
            transcriptLabel.Visible = transcript.Visible = !string.IsNullOrEmpty(kept);
        }
    }
}