#nullable enable
using System;

namespace VsCopilotChatVoice.Gestures;

// Pure per-chat recovery model over one GuardedCommitPolicy. It owns exactly one policy instance for one originating
// chat (the policy's recovery is not origin-scoped), refuses requests that belong to another origin, and turns every
// decision into a content-free notice plus a recovery view for the originating instance's UI. It performs no native,
// UI, clipboard or send work itself and is not wired into production. Serialize all calls on one dispatcher.
// Messages never contain transcript text; the only retained text is inside the policy's explicit recovery copy.
// Not thread-safe: the owned policy binds to the first calling thread and rejects any other thread.
// The Copy action must be hosted on the originating instance's own UI; a click-through pill must not be made interactive.

internal sealed class RecoveryView
{
    internal static readonly RecoveryView Empty = new RecoveryView(false, Guid.Empty, "", false);

    internal RecoveryView(bool available, Guid requestId, string message, bool textMayBeInDraft, string? transcript = null)
    {
        Available = available;
        RequestId = requestId;
        Message = message;
        TextMayBeInDraft = textMayBeInDraft;
        Transcript = available ? transcript : null;
    }

    // The retained text itself, shown only inside the recovery window's read-only box. Null when nothing is retained.
    internal string? Transcript { get; }

    // True while the policy retains text: the Copy action and the dismiss/cancel action are both offered.
    internal bool Available { get; }
    internal bool CanCopy => Available;
    internal bool CanDismiss => Available;
    internal Guid RequestId { get; }
    internal string Message { get; }
    // The retained text may already be in the draft, so copying it can duplicate it.
    internal bool TextMayBeInDraft { get; }
}

internal sealed class RecoveryRetryResult
{
    internal RecoveryRetryResult(string? failure, bool textMayBeInDraft = false)
    {
        Failure = failure;
        TextMayBeInDraft = textMayBeInDraft;
    }

    internal string? Failure { get; }
    internal bool TextMayBeInDraft { get; }
}

internal sealed class CommitNotice
{
    internal CommitNotice(Guid requestId, CommitOutcome outcome, string reason, string message, int noticeSeconds,
        bool textMayBeInDraft, bool duplicate, RecoveryView view)
    {
        RequestId = requestId;
        Outcome = outcome;
        Reason = reason;
        Message = message;
        NoticeSeconds = noticeSeconds;
        TextMayBeInDraft = textMayBeInDraft;
        IsDuplicate = duplicate;
        View = view;
    }

    internal Guid RequestId { get; }
    internal CommitOutcome Outcome { get; }
    internal string Reason { get; }
    internal string Message { get; }
    // Minimum time the notice must stay visible; zero when no notice is required.
    internal int NoticeSeconds { get; }
    internal bool TextMayBeInDraft { get; }
    internal bool IsDuplicate { get; }
    // The recovery state after this operation.
    internal RecoveryView View { get; }

    public override string ToString() => Outcome + ":" + Reason;
}

internal static class CommitMessages
{
    internal const string OriginMismatch = "OriginMismatch";
    internal const string RecoveryDismissed = "RecoveryDismissed";
    internal const string CancelIgnored = "CancelIgnored";
    internal const string UnreachableClipboardFailed = "OriginUnreachableClipboardFailed";
    internal const string ShutdownMayBeInDraft = "ShutdownMayBeInDraft";
    internal const string ShutdownInserted = "ShutdownInserted";
    internal const string AlreadyDecided = "AlreadyDecided";
    private const string Fallback = "The transcript was not committed.";

    internal static bool IsKnown(string reason) => Lookup(reason) != null;

    internal static string Describe(string reason) => Lookup(reason) ?? Fallback;

    // Why "Try inserting again" did not work, in plain words and without any transcript text.
    internal static string DescribeRetryFailure(string reason)
    {
        string why;
        switch (reason)
        {
            case "ForegroundChanged": why = "Visual Studio could not be brought to the front"; break;
            case "NotFocused":
            case "FocusLost": why = "the chat box could not be given focus"; break;
            case "DraftChanged":
            case "RevisionChanged": why = "the chat draft changed"; break;
            case "ChatBusy": case "TargetBusy": why = "the chat is busy"; break;
            case "ElementNotFound": case "OriginUnavailable": case "OriginChanged": case "OriginMismatch": why = "the chat could not be found"; break;
            default: why = "the chat could not be written to"; break;
        }
        return "Trying again did not work: " + why + ". Nothing was inserted and the transcript is kept.";
    }

    private static string? Lookup(string reason)
    {
        switch (reason)
        {
            case "Sent": return "The transcript was inserted and sent.";
            case "AutoSendOff":
            case "ReviewOnly": return "The transcript was inserted into the draft. Review it and send when ready.";
            case "ExistingDraft": return "The transcript was added to your existing draft and was not sent.";
            case "SendRejected": return "The transcript was inserted, but the chat did not accept sending it.";
            case "SendUncertain": return "The transcript was inserted. Sending could not be confirmed and was not retried.";
            case "StateChangedBeforeSend": return "The transcript was inserted. The chat changed before sending, so it was not sent.";
            case "BusyNotSent": return "The transcript was inserted. Copilot is working, so it was not sent. Send it when ready.";
            case "Shutdown": return "The chat session is closing. Nothing more was done.";
            case "DraftChanged": return "The chat draft changed, so nothing was inserted. Copy the transcript to keep it.";
            case "TargetBusy": return "The chat is busy, so nothing was inserted. Copy the transcript to keep it.";
            case "InsertFailed": return "Inserting the transcript failed. Copy it to keep it.";
            case "InsertUncertain":
            case "InsertUnverified": return "Inserting could not be confirmed and the text may already be in the draft. Copying it may duplicate it.";
            case "OriginUnreachable": return "The original chat is unavailable. The transcript was copied to the clipboard.";
            case UnreachableClipboardFailed: return "The original chat is unavailable and copying failed. The transcript is kept; use Copy to retry.";
            case "RecoveryCopied": return "The transcript was copied to the clipboard.";
            case "ClipboardFailed": return "Copying to the clipboard failed. The transcript is kept; try Copy again.";
            case "RecoveryPending": return "A previous transcript is still waiting. Copy or dismiss it first.";
            case "NothingToRecover": return "There is no transcript to recover.";
            case "SessionLimit": return "This chat's voice session has handled too many requests. Reopen the chat to continue.";
            case "CommitInProgress": return "A transcript is already being inserted.";
            case "RequestIdConflict":
            case AlreadyDecided: return "This request was already handled.";
            case ShutdownMayBeInDraft: return "The chat session is closing. The text may already be in the draft; check it before inserting it again.";
            case ShutdownInserted: return "The transcript was inserted. The chat session is closing, so it was not sent.";
            case "EmptyTranscript": return "No speech was recognized.";
            case "Partial": return "The transcript was incomplete and was discarded.";
            case "Failed": return "Transcription failed and nothing was inserted.";
            case "Cancelled":
            case "CancelledBeforeCommit": return "Recording cancelled.";
            case OriginMismatch: return "This transcript belongs to another chat and was refused.";
            case RecoveryDismissed: return "The kept transcript was discarded.";
            case "RecoveryRetried": return "The transcript was inserted into the draft. Review it and send when ready.";
            case "RetryFailed": return "Trying again did not work, and nothing was inserted. The transcript is kept.";
            case CancelIgnored: return "Nothing to cancel; the request was already handled.";
            default: return null;
        }
    }
}

internal sealed class ChatCommitSession
{
    private readonly GuardedCommitPolicy policy;
    private string recoveryReason = "";
    private bool recoveryMayBeInDraft;

    internal ChatCommitSession(CommitOrigin origin, ICommitTarget target, ICommitClipboard clipboard)
    {
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        policy = new GuardedCommitPolicy(target, clipboard);
    }

    internal CommitOrigin Origin { get; }

    internal RecoveryView View => BuildView();

    // Commits a completed transcript to this session's chat. A request for any other origin is refused untouched and
    // is not recorded, so it can still be committed by the session that owns it.
    internal CommitNotice Commit(CommitRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (!Origin.Equals(request.Origin))
            return Notice(request.RequestId, CommitOutcome.Refused, CommitMessages.OriginMismatch,
                GuardedCommitPolicy.ErrorNoticeSeconds, false, false);
        CommitDecision decision = policy.Commit(request);
        string messageKey = MessageKey(decision);
        if (!decision.IsDuplicate && policy.RecoveryRequestId == decision.RequestId &&
            (decision.Outcome == CommitOutcome.Recovery || decision.Outcome == CommitOutcome.ClipboardFailed))
        {
            recoveryReason = messageKey;
            recoveryMayBeInDraft = decision.TextMayBeInDraft;
        }
        return Notice(decision.RequestId, decision.Outcome, decision.Reason, decision.NoticeSeconds,
            decision.TextMayBeInDraft, decision.IsDuplicate, messageKey);
    }

    // The user pressed Copy: copies the retained text through the clipboard adapter. It stays retained unless the copy is confirmed.
    internal CommitNotice Copy()
    {
        CommitDecision decision = policy.RecoverToClipboard();
        if (!policy.HasRecovery) ResetRecovery();
        // A failed copy keeps the retention, so the notice carries the same may-be-in-draft state as the view.
        return Notice(decision.RequestId, decision.Outcome, decision.Reason, decision.NoticeSeconds, recoveryMayBeInDraft, false);
    }

    // The user dismissed the recovery action: the retained text is released without being copied.
    internal CommitNotice Dismiss()
    {
        if (policy.ClearRecovery())
        {
            ResetRecovery();
            return Notice(Guid.Empty, CommitOutcome.Discarded, CommitMessages.RecoveryDismissed, GuardedCommitPolicy.CancelNoticeSeconds, false, false);
        }
        return Notice(Guid.Empty, CommitOutcome.Refused, "NothingToRecover", GuardedCommitPolicy.ErrorNoticeSeconds, false, false);
    }

    // "Try inserting again" worked: the text is in the draft now, so the retained copy is released (it is not discarded unread: it was inserted).
    internal CommitNotice RetryInserted(Guid requestId)
    {
        if (!policy.HasRecovery || policy.RecoveryRequestId != requestId)
            return Notice(requestId, CommitOutcome.Refused, CommitMessages.AlreadyDecided, GuardedCommitPolicy.ErrorNoticeSeconds, false, false);
        if (policy.ClearRecovery())
        {
            ResetRecovery();
            return Notice(requestId, CommitOutcome.Inserted, "RecoveryRetried", GuardedCommitPolicy.CancelNoticeSeconds, false, false);
        }
        return Notice(Guid.Empty, CommitOutcome.Refused, "NothingToRecover", GuardedCommitPolicy.ErrorNoticeSeconds, false, false);
    }

    // "Try inserting again" did not work: the text stays retained and the notice says why (the reason is a code, never text).
    internal CommitNotice RetryFailed(Guid requestId, string reason, bool textMayBeInDraft)
    {
        if (!policy.HasRecovery || policy.RecoveryRequestId != requestId)
            return Notice(requestId, CommitOutcome.Refused, CommitMessages.AlreadyDecided, GuardedCommitPolicy.ErrorNoticeSeconds, false, false);
        recoveryMayBeInDraft |= textMayBeInDraft;
        recoveryReason = recoveryMayBeInDraft ? "InsertUnverified" : "RetryFailed";
        RecoveryView view = BuildView();
        string message = recoveryMayBeInDraft ? CommitMessages.Describe("InsertUnverified") : CommitMessages.DescribeRetryFailure(reason);
        return new CommitNotice(view.RequestId, CommitOutcome.Refused, "RetryFailed", message,
            GuardedCommitPolicy.ErrorNoticeSeconds, recoveryMayBeInDraft, false, view);
    }

    // Cancelling the request that owns the retained text is an explicit dismissal; any other id is a plain cancel
    // that cannot undo a decided or in-flight commit and leaves other retained text untouched.
    internal CommitNotice Cancel(Guid requestId)
    {
        if (policy.HasRecovery && policy.RecoveryRequestId == requestId) return Dismiss();
        if (policy.Cancel(requestId, out string reason))
            return Notice(requestId, CommitOutcome.Discarded, "CancelledBeforeCommit", GuardedCommitPolicy.CancelNoticeSeconds, false, false);
        return Notice(requestId, CommitOutcome.Refused, reason,
            reason == CommitMessages.CancelIgnored ? GuardedCommitPolicy.CancelNoticeSeconds : GuardedCommitPolicy.ErrorNoticeSeconds, false, false);
    }

    internal void Shutdown()
    {
        policy.Shutdown();
        ResetRecovery();
    }

    private static string MessageKey(CommitDecision decision)
    {
        bool retention = decision.Outcome == CommitOutcome.Recovery || decision.Outcome == CommitOutcome.ClipboardFailed;
        // A replay whose retained text is already gone must not tell the user to copy it.
        if (decision.IsDuplicate && retention && !decision.HasRecovery) return CommitMessages.AlreadyDecided;
        // A clipboard failure from Commit means the origin was unreachable and the copy failed.
        if (decision.Outcome == CommitOutcome.ClipboardFailed) return CommitMessages.UnreachableClipboardFailed;
        if (decision.Reason == "Shutdown")
        {
            if (decision.TextMayBeInDraft) return CommitMessages.ShutdownMayBeInDraft;
            if (decision.Outcome == CommitOutcome.Inserted) return CommitMessages.ShutdownInserted;
        }
        return decision.Reason;
    }

    private void ResetRecovery()
    {
        recoveryReason = "";
        recoveryMayBeInDraft = false;
    }

    private RecoveryView BuildView() => policy.HasRecovery
        ? new RecoveryView(true, policy.RecoveryRequestId, CommitMessages.Describe(recoveryReason), recoveryMayBeInDraft, policy.RecoveryText)
        : RecoveryView.Empty;

    private CommitNotice Notice(Guid requestId, CommitOutcome outcome, string reason, int seconds, bool mayBeInDraft, bool duplicate,
        string? messageKey = null) =>
        new CommitNotice(requestId, outcome, reason, CommitMessages.Describe(messageKey ?? reason), seconds, mayBeInDraft, duplicate, BuildView());
}
