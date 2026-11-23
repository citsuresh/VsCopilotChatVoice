#nullable enable
using System;
using System.Threading;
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
    private InsertionTargetModel? frozen;
    private IInsertionAdapter? adapter;
    private ExternalDraftBinding? binding;
    private ChatCommitSession? session;
    private OriginRecoveryPresenter? presenter;
    private bool forcedFailure, cancelled, completed, disposed, prepared;

    internal static bool IsEnabled(string? insertionGate, string? captureGate) => insertionGate == "1" && captureGate == "1";
    internal static InsertionCoordinator? Create(string? insertionGate, string? captureGate, Guid request, IntPtr window, int owner,
        IInsertionTargetResolver resolver, Func<InsertionTargetModel, IInsertionAdapter> factory,
        ICommitClipboard clipboard, IInsertionRecoverySurfaceFactory surfaces, Action<string> report) =>
        IsEnabled(insertionGate, captureGate) ? new InsertionCoordinator(request, window, owner, resolver, factory, clipboard, surfaces, report) : null;

    private InsertionCoordinator(Guid request, IntPtr window, int owner, IInsertionTargetResolver resolver,
        Func<InsertionTargetModel, IInsertionAdapter> factory, ICommitClipboard clipboard,
        IInsertionRecoverySurfaceFactory surfaces, Action<string> report)
    {
        if (request == Guid.Empty || owner <= 0) throw new ArgumentException("A request and owner are required.");
        this.request = request; this.window = window; this.owner = owner;
        this.resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
        this.factory = factory ?? throw new ArgumentNullException(nameof(factory));
        this.surfaces = surfaces ?? throw new ArgumentNullException(nameof(surfaces));
        this.clipboard = new ExplicitCopy(clipboard ?? throw new ArgumentNullException(nameof(clipboard)));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
    }

    internal string Refusal { get; private set; } = "None";
    internal CommitNotice? Notice { get; private set; }
    internal RecoveryView Recovery { get { thread.Enter(); return session?.View ?? RecoveryView.Empty; } }

    internal void Prepare(CancellationToken cancellation)
    {
        Enter();
        if (prepared) throw new InvalidOperationException("Insertion was already prepared.");
        cancellation.ThrowIfCancellationRequested();
        prepared = true;
        frozen = window == IntPtr.Zero ? null : resolver.Resolve(window, owner, cancellation);
        if (frozen == null) { Refuse("OriginUnavailable"); return; }
        if (frozen.Window != window || frozen.OwnerPid != owner) { frozen = null; Refuse("OriginMismatch"); return; }
        if (!frozen.State.Reachable || !frozen.State.Trusted || frozen.State.Responding)
        { Refuse(frozen.State.Responding ? "ChatBusy" : "OriginUnavailable"); return; }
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

    internal bool Complete(string transcript, CancellationToken cancellation, Func<bool>? admitMutation = null)
    {
        Enter();
        if (!prepared) throw new InvalidOperationException("Insertion must be prepared before completion.");
        if (completed) { report("insertion-refused:RepeatAttempt"); return false; }
        if (cancelled || cancellation.IsCancellationRequested) { Cancel(); return false; }
        adapter?.SetMutationAdmission(admitMutation ?? (() => !cancellation.IsCancellationRequested));
        if (string.IsNullOrWhiteSpace(transcript) || transcript.Length > ExternalDraftRequest.MaximumTextLength || transcript.IndexOf('\0') >= 0)
            Refuse("PayloadInvalid");
        if (!forcedFailure && frozen != null && binding != null && adapter != null)
        {
            InsertionTargetModel? current = resolver.Resolve(window, owner, cancellation);
            if (current == null || !frozen.SameOrigin(current)) Refuse("OriginChanged");
            else if (current.Revision != frozen.Revision) Refuse("DraftChanged");
            else if (!current.State.Reachable || !current.State.Trusted || current.State.Responding) Refuse("ChatBusy");
            else
            {
                UiaProviderRefusal focused = adapter.Focus(binding, cancellation);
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
            autoSend: false, reviewOnly: true));
        if (cancellation.IsCancellationRequested)
        { session.Shutdown(); report("insertion-cancelled-before-mutation"); return false; }
        if (adapter != null && adapter.Report.Reason != UiaRefusal.None) Refuse(adapter.Report.Reason.ToString());
        if (adapter != null && adapter.ProviderRefusal != UiaProviderRefusal.None) Refuse(adapter.ProviderRefusal.ToString());
        if (Notice.Outcome != CommitOutcome.Inserted)
        {
            if (session.View.Available)
                RefreshRecovery();
            report("insertion-recovery:" + Refusal + ":" + Notice.Reason);
            return false;
        }
        report("insertion-complete:InsertedNoSend");
        return true;
    }

    internal void RefreshRecovery()
    {
        Enter();
        if (session?.View.Available != true || binding == null) return;
        try
        {
            presenter ??= new OriginRecoveryPresenter(binding, session, new Surface(surfaces.Create(binding), clipboard));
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
    private void Refuse(string reason) { forcedFailure = true; Refusal = reason; }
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
        public SendStatus Send(CommitOrigin origin) => throw new InvalidOperationException("Insertion never authorizes Send.");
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
            surface.Present(new RecoveryPresentation(value.View, value.Notice, copy, value.Dismiss));
        }
    }
}