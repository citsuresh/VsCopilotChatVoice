#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InputController;

internal sealed class InsertionTargetModel
{
    internal InsertionTargetModel(Guid instance, IntPtr window, int owner, BridgeTarget target)
    {
        if (instance == Guid.Empty || window == IntPtr.Zero || owner <= 0) throw new ArgumentException("A complete insertion target is required.");
        InstanceId = instance; Window = window; OwnerPid = owner;
        Origin = BridgeCommitMapper.TryOrigin(target) ?? throw new ArgumentException("The target has no valid chat identity.");
        Revision = target.Revision;
        State = BridgeCommitMapper.ToState(target, Origin, DraftTextKnowledge.Empty);
    }
    internal Guid InstanceId { get; }
    internal IntPtr Window { get; }
    internal int OwnerPid { get; }
    internal CommitOrigin Origin { get; }
    internal long Revision { get; }
    internal CommitTargetState State { get; }
    internal bool SameOrigin(InsertionTargetModel other) => InstanceId == other.InstanceId && Window == other.Window &&
        OwnerPid == other.OwnerPid && Origin.Equals(other.Origin);

    // An observation epoch is tied to the lifetime of the passive binding, not the conversation itself. Recovery may
    // rebind to a new epoch only when the stable VS window and session/client identity are unchanged.
    internal bool SameRetryTarget(InsertionTargetModel other) => InstanceId == other.InstanceId && Window == other.Window &&
        OwnerPid == other.OwnerPid && Origin.SessionId == other.Origin.SessionId &&
        string.Equals(Origin.ClientId, other.Origin.ClientId, StringComparison.Ordinal);
}

internal interface IInsertionTargetResolver
{
    InsertionTargetModel? Resolve(IntPtr window, int owner, CancellationToken cancellation);
}

internal interface IInsertionAdapter : IDisposable
{
    UiaBeginResult Begin(Guid request, CommitOrigin origin, CancellationToken cancellation);
    ICommitTarget Target { get; }
    UiaInsertionReport Report { get; }
    UiaProviderRefusal ProviderRefusal { get; }
    UiaProviderRefusal Focus(ExternalDraftBinding binding, CancellationToken cancellation);
    void SetMutationAdmission(Func<bool> admitMutation);
}

internal interface IInsertionRecoverySurfaceFactory
{
    IntPtr RecoveryWindow { get; }
    IOriginRecoverySurface Create(ExternalDraftBinding binding);
}

// One request, frozen before recording. Everything affecting a desktop is injected.
internal sealed class InsertionCoordinator : IDisposable
{
    internal const string InsertGate = "VSCOPILOTCHATVOICE_INPUT_INSERT";
    internal const string CaptureGate = "VSCOPILOTCHATVOICE_INPUT_CAPTURE";
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly Guid request;
    private readonly IntPtr window;
    private readonly int owner;
    private readonly IInsertionTargetResolver resolver;
    private readonly Func<InsertionTargetModel, IInsertionAdapter> factory;
    private readonly IInsertionRecoverySurfaceFactory surfaces;
    private readonly ExplicitCopy clipboard;
    private readonly Action<string> report;
    // Draft insertion only: a responding chat still has an editable composer. Never relaxes Send (insertion never sends).
    private readonly bool allowBusyDraft;
    // The user's "send after inserting" choice for this recording. Off means insertion never sends (the target throws on Send).
    private bool autoSend;
    private InsertionTargetModel? frozen;
    private IInsertionAdapter? adapter;
    private ExternalDraftBinding? binding;
    private ChatCommitSession? session;
    private OriginRecoveryPresenter? presenter;
    private bool forcedFailure, cancelled, completed, disposed, prepared;
    private bool allowObservationRefresh;

    internal static bool IsEnabled(string? insertionGate, string? captureGate) => insertionGate == "1" && captureGate == "1";
    internal static InsertionCoordinator? Create(string? insertionGate, string? captureGate, Guid request, IntPtr window, int owner,
        IInsertionTargetResolver resolver, Func<InsertionTargetModel, IInsertionAdapter> factory,
        ICommitClipboard clipboard, IInsertionRecoverySurfaceFactory surfaces, Action<string> report, bool allowBusyDraft = false, bool autoSend = false) =>
        IsEnabled(insertionGate, captureGate) ? new InsertionCoordinator(request, window, owner, resolver, factory, clipboard, surfaces, report, allowBusyDraft, autoSend) : null;

    private InsertionCoordinator(Guid request, IntPtr window, int owner, IInsertionTargetResolver resolver,
        Func<InsertionTargetModel, IInsertionAdapter> factory, ICommitClipboard clipboard,
        IInsertionRecoverySurfaceFactory surfaces, Action<string> report, bool allowBusyDraft, bool autoSend)
    {
        this.allowBusyDraft = allowBusyDraft;
        this.autoSend = autoSend;
        if (request == Guid.Empty || owner <= 0) throw new ArgumentException("A request and owner are required.");
        this.request = request; this.window = window; this.owner = owner;
        this.resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
        this.surfaces = surfaces ?? throw new ArgumentNullException(nameof(surfaces));
        this.clipboard = new ExplicitCopy(clipboard ?? throw new ArgumentNullException(nameof(clipboard)));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
    }

    // The recording stopped at the maximum length: the text may end mid-sentence, so it is inserted but never sent. Call before Complete.
    internal void SuppressSend()
    {
        Enter();
        if (!autoSend || completed) return;
        autoSend = false;
        report("insertion-send-suppressed:RecordingLimit");
    }

    internal string Refusal { get; private set; } = "None";
    internal CommitNotice? Notice { get; private set; }
    internal IntPtr Window => window;
    internal RecoveryView Recovery { get { thread.Enter(); return session?.View ?? RecoveryView.Empty; } }
    internal bool AutomaticRetryEligible
    {
        get
        {
            thread.Enter();
            if (session?.View.Available != true || session.View.TextMayBeInDraft) return false;
            // Some provider failures are surfaced through the commit policy as InsertFailed while Refusal remains None.
            // Both codes are safe only because the retained view explicitly says the draft was not mutated.
            string reason = Refusal != "None" ? Refusal : Notice?.Reason ?? "None";
            return reason == "InsertFailed" || reason == "TargetBusy" || reason == "WorkerFaulted" ||
                reason == "WorkerTimeout" || reason == "ReadFailed" || reason == "ElementNotFound" ||
                reason == "ElementStale" || reason == "ElementChanged" || reason == "ForegroundChanged" ||
                reason == "NotFocused" || reason == "FocusLost" || reason == "ChatStateUnknown";
        }
    }

    internal void Prepare(CancellationToken cancellation, InsertionTargetModel? expected = null, bool allowObservationRefresh = false)
    {
        Enter();
        if (prepared) throw new InvalidOperationException("Insertion was already prepared.");
        this.allowObservationRefresh = allowObservationRefresh;
        cancellation.ThrowIfCancellationRequested();
        prepared = true;
        frozen = window == IntPtr.Zero ? null : resolver.Resolve(window, owner, cancellation);
        if (frozen == null) { Refuse("OriginUnavailable"); return; }
        if (frozen.Window != window || frozen.OwnerPid != owner) { frozen = null; Refuse("OriginMismatch"); return; }
        if (expected != null && !(allowObservationRefresh ? expected.SameRetryTarget(frozen) : expected.SameOrigin(frozen)))
        { Refuse("OriginChanged"); return; }
        if (expected != null && !allowObservationRefresh && expected.Revision != frozen.Revision)
        { Refuse("DraftChanged"); return; }
        if (!frozen.State.Reachable || !frozen.State.Trusted || (frozen.State.Responding && !allowBusyDraft))
        { Refuse(frozen.State.Responding && !allowBusyDraft ? "ChatBusy" : "OriginUnavailable"); return; }
        try
        {
            adapter = factory(frozen) ?? throw new InvalidOperationException("No insertion adapter was returned.");
            UiaBeginResult begin = adapter.Begin(request, frozen.Origin, cancellation);
            binding = begin.Binding;
            if (!begin.Accepted) Refuse(begin.Reason.ToString());
            else if (binding == null || !binding.Origin.Equals(frozen.Origin) || binding.Window != window)
            { binding = null; Refuse("OriginMismatch"); }
        }
        catch (UiaProviderException error) { Refuse(error.Reason.ToString()); }
    }

    // A recording that started while another window was in front could not be bound: the chat has to be in front for its input to be identified.
    // When the chat window is brought forward before the text is inserted, binding is tried once more so the text goes into the draft instead of
    // recovery. Only a refusal about the window not being in front (or the input not having focus) is retried; any other refusal stands.
    internal bool CanRebind => prepared && !completed && !cancelled && !disposed && binding == null &&
        (Refusal == "ForegroundChanged" || Refusal == "FocusLost" || Refusal == "NotFocused");

    internal void Rebind(CancellationToken cancellation)
    {
        Enter();
        if (!CanRebind) return;
        try { adapter?.Dispose(); } catch (Exception) { /* the old attempt held nothing that matters */ }
        adapter = null; frozen = null; forcedFailure = false; Refusal = "None"; prepared = false;
        report("insertion-rebind");
        Prepare(cancellation);
    }

    // Right after the chat window was brought forward, the input may not have taken keyboard focus yet, and the click that gives it focus is
    // held back while a mouse button or a modifier key (Shift, Ctrl, Alt, Windows) is down, for example the last key of what the person was
    // typing. Both pass within a moment, so the focus step is tried a few times before it is refused. Only these two refusals are retried.
    internal const int FocusRetries = 3;
    internal const int FocusRetryMilliseconds = 250;

    private UiaProviderRefusal FocusWithRetry(ExternalDraftBinding binding, CancellationToken cancellation)
    {
        UiaProviderRefusal result = adapter!.Focus(binding, cancellation);
        for (int attempt = 1; attempt <= FocusRetries && (result == UiaProviderRefusal.NotFocused || result == UiaProviderRefusal.ForegroundChanged); attempt++)
        {
            cancellation.ThrowIfCancellationRequested();
            Thread.Sleep(FocusRetryMilliseconds);
            result = adapter.Focus(binding, cancellation);
            report("insertion-focus-retried attempt=" + attempt + " result=" + result);
        }
        return result;
    }

    // Called (once, on the insertion thread) when the text is in the draft and the send is about to be pressed, so the pill can say so
    // instead of staying on "Transcribing" until the send has finished. Name only, never content.
    private Action<string>? phase;

    internal bool Complete(string transcript, CancellationToken cancellation, Func<bool>? admitMutation = null, Action<string>? phase = null,
        bool presentRecovery = true)
    {
        Enter();
        this.phase = phase;
        if (!prepared) throw new InvalidOperationException("Insertion must be prepared before completion.");
        if (completed) { report("insertion-refused:RepeatAttempt"); return false; }
        if (cancelled || cancellation.IsCancellationRequested) { Cancel(); return false; }
        adapter?.SetMutationAdmission(admitMutation ?? (() => !cancellation.IsCancellationRequested));
        if (string.IsNullOrWhiteSpace(transcript) || transcript.Length > ExternalDraftRequest.MaximumTextLength || transcript.IndexOf('\0') >= 0)
            Refuse("PayloadInvalid");
        if (!forcedFailure && frozen != null && binding != null && adapter != null)
        {
            InsertionTargetModel? current = resolver.Resolve(window, owner, cancellation);
            if (current == null || !(allowObservationRefresh ? frozen.SameRetryTarget(current) : frozen.SameOrigin(current)))
                Refuse("OriginChanged");
            else if (!allowObservationRefresh && current.Revision != frozen.Revision) Refuse("DraftChanged");
            else if (!current.State.Reachable || !current.State.Trusted || (current.State.Responding && !allowBusyDraft)) Refuse("ChatBusy");
            else
            {
                UiaProviderRefusal focused = FocusWithRetry(binding, cancellation);
                if (focused != UiaProviderRefusal.None) Refuse(focused.ToString());
            }
        }
        cancellation.ThrowIfCancellationRequested();
        completed = true;
        // An unresolved identity is used only to retain/copy a request, never to resolve or insert into a chat.
        CommitOrigin origin = frozen?.Origin ?? new CommitOrigin(request, "UnresolvedCaptureOrigin", request);
        binding ??= new ExternalDraftBinding(frozen?.InstanceId ?? request, origin,
            window == IntPtr.Zero ? surfaces.RecoveryWindow : window, "RecoveryOnly", 0, false, true, ExternalDraftBackend.NativeUnsupported);
        session = new ChatCommitSession(origin, new Target(this), clipboard);
        Notice = session.Commit(new CommitRequest(request, origin, binding.Revision, transcript, TranscriptStatus.Completed,
            autoSend: autoSend, reviewOnly: !autoSend, allowBusyInsert: allowBusyDraft));
        if (cancellation.IsCancellationRequested)
        { session.Shutdown(); report("insertion-cancelled-before-mutation"); return false; }
        if (adapter != null && adapter.Report.Reason != UiaRefusal.None) Refuse(adapter.Report.Reason.ToString());
        if (adapter != null && adapter.ProviderRefusal != UiaProviderRefusal.None) Refuse(adapter.ProviderRefusal.ToString());
        if (Notice.Outcome == CommitOutcome.Recovery && Notice.TextMayBeInDraft && adapter != null && frozen != null &&
            session.View.Transcript != null && adapter.Target.VerifyAppended(frozen.Origin, session.View.Transcript) == true)
        {
            Notice = session.RetryInserted(request);
            presenter = null;
            report("insertion-reconciled-existing-write");
            return true;
        }
        // The text is in the draft for Inserted, InsertedAndSent and SendUncertain. After a send attempt the transcript must never be
        // routed to recovery (it is already in the composer, or was sent), and a send is never retried.
        bool textInDraft = Notice.Outcome == CommitOutcome.Inserted || Notice.Outcome == CommitOutcome.InsertedAndSent ||
            Notice.Outcome == CommitOutcome.SendUncertain;
        if (!textInDraft)
        {
            if (presentRecovery && session.View.Available)
                RefreshRecovery();
            report("insertion-recovery:" + Refusal + ":" + Notice.Reason);
            return false;
        }
        report("insertion-complete:" + (Notice.Outcome == CommitOutcome.InsertedAndSent ? "InsertedAndSent" :
            Notice.Outcome == CommitOutcome.SendUncertain ? "InsertedSendUncertain" : "InsertedNoSend") +
            (Notice.Outcome == CommitOutcome.Inserted && autoSend ? ":" + Notice.Reason : ""));
        return true;
    }

    internal Func<RecoveryRetryResult>? RetryInsertion { get; set; }
    internal Func<CancellationToken, Task<RecoveryRetryResult>>? RetryInsertionAsync { get; set; }

    internal bool ApplyAutomaticRetrySuccess()
    {
        Enter();
        if (session == null) return false;
        Notice = session.RetryInserted(request);
        presenter = null;
        return Notice.Outcome == CommitOutcome.Inserted;
    }

    internal void ApplyAutomaticRetryFailure(RecoveryRetryResult result)
    {
        Enter();
        if (session != null) Notice = session.RetryFailed(request, result.Failure ?? "RetryFailed", result.TextMayBeInDraft);
    }

    internal void DiscardSafeRecovery()
    {
        Enter();
        if (session?.View.Available == true && !session.View.TextMayBeInDraft)
        {
            Notice = session.Dismiss();
            presenter = null;
        }
    }

    // Keep the stable chat identity across retries. The passive observation may have been recreated, so its epoch and
    // content-free revision can change; the new provider still reruns the live UIA and mutation-boundary guards.
    internal RecoveryRetryResult TryAgain(Func<bool> bringForward, CancellationToken cancellation)
    {
        Enter();
        RecoveryView recovery = Recovery;
        InsertionTargetModel? target = frozen;
        return TryAgainCore(recovery, target, bringForward, cancellation, () => !cancellation.IsCancellationRequested);
    }

    internal Task<RecoveryRetryResult> TryAgainAsync(Func<bool> bringForward, CancellationToken cancellation, Func<bool> admitMutation)
    {
        Enter();
        RecoveryView recovery = Recovery;
        InsertionTargetModel? target = frozen;
        return Task.Run(() => TryAgainCore(recovery, target, bringForward, cancellation, admitMutation), CancellationToken.None);
    }

    private RecoveryRetryResult TryAgainCore(RecoveryView recovery, InsertionTargetModel? target, Func<bool> bringForward,
        CancellationToken cancellation, Func<bool> admitMutation)
    {
        if (!recovery.Available) return new RecoveryRetryResult("NothingToRecover");
        if (recovery.TextMayBeInDraft)
        {
            if (adapter != null && target != null && recovery.Transcript != null &&
                adapter.Target.VerifyAppended(target.Origin, recovery.Transcript) == true)
            {
                report("insertion-retry-reconciled-existing-write");
                return new RecoveryRetryResult(null);
            }
            return new RecoveryRetryResult("InsertUnverified", true);
        }
        if (target == null) return new RecoveryRetryResult("OriginUnavailable");
        InsertionCoordinator? fresh = null;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            if (!bringForward()) return new RecoveryRetryResult("ForegroundChanged");
            using (fresh = new InsertionCoordinator(Guid.NewGuid(), window, owner, resolver, factory, clipboard, surfaces, report, allowBusyDraft, autoSend: false))
            {
                fresh.Prepare(cancellation, target, allowObservationRefresh: true);
                if (fresh.Refusal != "None") return new RecoveryRetryResult(fresh.Refusal);
                bool inserted = fresh.Complete(recovery.Transcript!, cancellation, admitMutation, presentRecovery: false);
                return new RecoveryRetryResult(inserted ? null : fresh.Refusal != "None" ? fresh.Refusal : fresh.Notice?.Reason ?? "InsertFailed",
                    fresh.Recovery.TextMayBeInDraft);
            }
        }
        catch (Exception error) when (error is InvalidOperationException || error is System.IO.IOException ||
            error is System.ComponentModel.Win32Exception || error is OperationCanceledException)
        {
            report("insertion-retry-failed:" + error.GetType().Name);
            return new RecoveryRetryResult("InsertFailed", fresh?.completed == true);
        }
    }

    internal void RefreshRecovery()
    {
        Enter();
        if (session?.View.Available != true || binding == null) return;
        try
        {
            presenter ??= new OriginRecoveryPresenter(binding, session, new Surface(surfaces.Create(binding), clipboard),
                RetryInsertion == null || frozen == null ? (Func<RecoveryRetryResult>?)null : () => RetryInsertion(),
                RetryInsertionAsync == null || frozen == null ? (Func<CancellationToken, Task<RecoveryRetryResult>>?)null : cancellation => RetryInsertionAsync(cancellation));
            presenter.Refresh();
        }
        catch (Exception error) when (error is InvalidOperationException || error is System.ComponentModel.Win32Exception || error is System.IO.IOException)
        { presenter = null; report("insertion-recovery-surface-unavailable:" + error.GetType().Name); }
    }

    internal void Cancel()
    {
        Enter();
        if (completed) return;
        cancelled = true;
        adapter?.Dispose(); adapter = null;
        report("insertion-cancelled");
    }
    // The call-site line is traced (content-free) so a refusal such as "ChatBusy" can be traced to its exact stage.
    private void Refuse(string reason, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
    { forcedFailure = true; Refusal = reason; report("insertion-refused:" + reason + "@InsertionCoordinator:" + line); }
    private void Enter() { thread.Enter(); if (disposed) throw new ObjectDisposedException(nameof(InsertionCoordinator)); }
    public void Dispose()
    {
        thread.Enter();
        if (disposed) return;
        disposed = true;
        session?.Shutdown(); adapter?.Dispose();
    }

    private sealed class Target : ICommitTarget
    {
        private readonly InsertionCoordinator owner;
        internal Target(InsertionCoordinator owner) => this.owner = owner;
        public CommitTargetState Inspect(CommitOrigin origin) => owner.forcedFailure || owner.adapter == null ?
            new CommitTargetState(true, origin, true, false, owner.binding!.Revision, false) : owner.adapter.Target.Inspect(origin);
        public DraftInsertResult AppendText(CommitOrigin origin, long revision, string text) => owner.forcedFailure || owner.adapter == null ?
            new DraftInsertResult(DraftInsertStatus.Failed) : owner.adapter.Target.AppendText(origin, revision, text);
        public bool? VerifyAppended(CommitOrigin origin, string text) => owner.adapter?.Target.VerifyAppended(origin, text);
        // Send is reachable only when the user turned "Send after inserting" on for this recording and nothing has failed; the
        // adapter's helper then applies its own once-only, empty-baseline, idle-chat and exact-text guards.
        public SendStatus Send(CommitOrigin origin)
        {
            if (!(owner.autoSend && !owner.forcedFailure && owner.adapter != null)) throw new InvalidOperationException("Insertion never authorizes Send.");
            try { owner.phase?.Invoke("Sending"); }
            catch (Exception) { }
            return owner.adapter.Target.Send(origin);
        }
    }
    private sealed class ExplicitCopy : ICommitClipboard
    {
        private readonly ICommitClipboard clipboard;
        internal bool Manual;
        internal ExplicitCopy(ICommitClipboard clipboard) => this.clipboard = clipboard;
        public bool TrySetText(string text) => Manual && clipboard.TrySetText(text);
    }
    private sealed class Surface : IOriginRecoverySurface
    {
        private readonly IOriginRecoverySurface surface;
        private readonly ExplicitCopy clipboard;
        internal Surface(IOriginRecoverySurface surface, ExplicitCopy clipboard) { this.surface = surface; this.clipboard = clipboard; }
        public Guid InstanceId => surface.InstanceId;
        public IntPtr Window => surface.Window;
        public bool IsAlive => surface.IsAlive;
        public void Present(RecoveryPresentation value)
        {
            Action? copy = value.Copy == null ? null : () =>
            {
                clipboard.Manual = true;
                try { value.Copy(); }
                finally { clipboard.Manual = false; }
            };
            surface.Present(new RecoveryPresentation(value.View, value.Notice, copy, value.Dismiss, value.Retry, value.RetryAsync));
        }
    }
}