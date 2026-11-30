#nullable enable
using System;

namespace VsCopilotChatVoice.Gestures;

internal sealed class RecoveryPresentation
{
    internal RecoveryPresentation(RecoveryView view, CommitNotice? notice, Action? copy, Action? dismiss, Action? retry = null)
    {
        View = view;
        Notice = notice;
        Copy = copy;
        Dismiss = dismiss;
        Retry = retry;
    }

    internal RecoveryView View { get; }
    internal CommitNotice? Notice { get; }
    internal Action? Copy { get; }
    internal Action? Dismiss { get; }
    // Insert the kept transcript again. Offered only when the text is known not to be in the draft already (a retry could otherwise duplicate it).
    internal Action? Retry { get; }
    internal string RetryLabel => "Try inserting again";
    internal string CopyLabel => "Copy transcript";
    internal string DismissLabel => "Dismiss transcript";
    internal bool NativeInsertSupported => false;
    internal string NativeInsertMessage => "Native atomic draft insertion is unsupported.";
}

// Offline surface contract only, not a production UI. The future verified originating-instance host must expose
// these callbacks as accessible keyboard-reachable actions, never on the click-through pill, and preserve each
// notice for at least NoticeSeconds while refreshing recovery independently. Identity is stable for its lifetime.
internal interface IOriginRecoverySurface
{
    Guid InstanceId { get; }
    IntPtr Window { get; }
    bool IsAlive { get; }
    void Present(RecoveryPresentation presentation);
}

internal sealed class OriginRecoveryPresenter
{
    private readonly ExternalDraftBinding binding;
    private readonly ChatCommitSession session;
    private readonly IOriginRecoverySurface surface;
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly Func<RecoveryRetryResult>? retry;
    private bool active, detached;

    internal OriginRecoveryPresenter(ExternalDraftBinding binding, ChatCommitSession session, IOriginRecoverySurface surface, Func<RecoveryRetryResult>? retry = null)
    {
        this.retry = retry;
        this.binding = binding ?? throw new ArgumentNullException(nameof(binding));
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        this.surface = surface ?? throw new ArgumentNullException(nameof(surface));
        if (!session.Origin.Equals(binding.Origin)) throw new ArgumentException("Recovery belongs to another chat.", nameof(binding));
        CheckSurface();
    }

    internal void Refresh()
    {
        Enter();
        try { CheckSurface(); Publish(null); }
        finally { active = false; }
    }

    // Detaching presentation never discards the session's retained transcript. Its owner controls shutdown.
    internal void Detach()
    {
        Enter();
        try
        {
            CheckSurface();
            detached = true;
            surface.Present(new RecoveryPresentation(session.View, null, null, null));
        }
        finally { active = false; }
    }

    private void Enter()
    {
        thread.Enter();
        if (detached) throw new ObjectDisposedException(nameof(OriginRecoveryPresenter));
        if (active) throw new InvalidOperationException("Recovery presentation is already in progress.");
        active = true;
    }

    private void CheckSurface()
    {
        if (!surface.IsAlive || surface.InstanceId != binding.InstanceId || surface.Window != binding.Window)
            throw new InvalidOperationException("The originating instance recovery surface is unavailable or changed.");
    }

    private void Publish(CommitNotice? notice)
    {
        CheckSurface();
        RecoveryView view = session.View;
        Guid displayed = view.RequestId;
        surface.Present(new RecoveryPresentation(view, notice,
            view.CanCopy ? () => Execute(displayed, true) : (Action?)null,
            view.CanDismiss ? () => Execute(displayed, false) : (Action?)null,
            retry != null && view.Available && !view.TextMayBeInDraft ? () => ExecuteRetry(displayed) : (Action?)null));
    }

    private void ExecuteRetry(Guid displayed)
    {
        Enter();
        try
        {
            CheckSurface();
            RecoveryView current = session.View;
            CommitNotice notice;
            if (retry == null || !current.Available || current.RequestId != displayed || current.TextMayBeInDraft)
                notice = new CommitNotice(displayed, CommitOutcome.Refused, CommitMessages.AlreadyDecided,
                    CommitMessages.Describe(CommitMessages.AlreadyDecided), GuardedCommitPolicy.ErrorNoticeSeconds, false, false, current);
            else
            {
                RecoveryRetryResult result = retry();
                notice = result.Failure == null ? session.RetryInserted(displayed) :
                    session.RetryFailed(displayed, result.Failure, result.TextMayBeInDraft);
            }
            Publish(notice);
        }
        finally { active = false; }
    }

    private void Execute(Guid displayed, bool copy)
    {
        Enter();
        try
        {
            CheckSurface();
            RecoveryView current = session.View;
            CommitNotice notice;
            if (!current.Available || current.RequestId != displayed)
                notice = new CommitNotice(displayed, CommitOutcome.Refused, CommitMessages.AlreadyDecided,
                    CommitMessages.Describe(CommitMessages.AlreadyDecided), GuardedCommitPolicy.ErrorNoticeSeconds, false, false, current);
            else notice = copy ? session.Copy() : session.Dismiss();
            Publish(notice);
        }
        finally { active = false; }
    }
}