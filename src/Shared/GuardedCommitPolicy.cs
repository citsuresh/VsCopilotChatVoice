#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace VsCopilotChatVoice.Gestures;

// Pure commit/recovery policy for a completed transcript. It performs no native, UI, clipboard or send work itself:
// every effect goes through the adapters below, and nothing here is wired into production. Serialize all calls
// on one dispatcher. Decisions never contain transcript text; the only retained text is the explicit recovery copy.
// Recovery is not scoped by origin: create exactly one policy instance per originating chat session.
// Re-entrant calls made from inside an adapter are tolerated: a second Commit is refused, Cancel cannot undo an
// in-flight commit, and Shutdown prevents any later retention, recovery or send.

internal sealed class CommitOrigin : IEquatable<CommitOrigin>
{
    internal CommitOrigin(Guid sessionId, string clientId, Guid epoch)
    {
        if (sessionId == Guid.Empty || epoch == Guid.Empty)
            throw new ArgumentException("An origin needs a session and an epoch.");
        if (string.IsNullOrWhiteSpace(clientId) || clientId.Length > 256 || HasControlCharacter(clientId))
            throw new ArgumentException("An origin needs a bounded client identity.", nameof(clientId));
        SessionId = sessionId;
        ClientId = clientId;
        Epoch = epoch;
    }

    internal Guid SessionId { get; }
    internal string ClientId { get; }
    internal Guid Epoch { get; }

    private static bool HasControlCharacter(string value)
    {
        foreach (char c in value) if (char.IsControl(c)) return true;
        return false;
    }

    public bool Equals(CommitOrigin? other) => other != null && SessionId == other.SessionId && Epoch == other.Epoch &&
        string.Equals(ClientId, other.ClientId, StringComparison.Ordinal);
    public override bool Equals(object? obj) => Equals(obj as CommitOrigin);
    public override int GetHashCode() => SessionId.GetHashCode() ^ Epoch.GetHashCode() ^ StringComparer.Ordinal.GetHashCode(ClientId);
}

internal enum TranscriptStatus { Completed, Partial, Failed, Cancelled }

internal sealed class CommitRequest
{
    internal CommitRequest(Guid requestId, CommitOrigin origin, long draftRevision, string? text,
        TranscriptStatus status, bool autoSend, bool reviewOnly, bool allowBusyInsert = false)
    {
        if (requestId == Guid.Empty) throw new ArgumentException("A request needs an identity.", nameof(requestId));
        if (draftRevision < 0) throw new ArgumentOutOfRangeException(nameof(draftRevision));
        RequestId = requestId;
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        DraftRevision = draftRevision;
        Text = text;
        Status = status;
        AutoSend = autoSend;
        ReviewOnly = reviewOnly;
        AllowBusyInsert = allowBusyInsert;
    }

    internal Guid RequestId { get; }
    internal CommitOrigin Origin { get; }
    // The draft revision snapshotted from the originating chat when the gesture started.
    internal long DraftRevision { get; }
    internal string? Text { get; }
    internal TranscriptStatus Status { get; }
    internal bool AutoSend { get; }
    internal bool ReviewOnly { get; }
    // A responding chat still has an editable composer, so the transcript may be appended to the draft. This never relaxes
    // the pre-send check below: a send still requires an idle chat.
    internal bool AllowBusyInsert { get; }
}

internal sealed class CommitTargetState
{
    internal CommitTargetState(bool reachable, CommitOrigin? origin, bool trusted, bool responding,
        long draftRevision, bool draftHasText)
    {
        Reachable = reachable;
        Origin = origin;
        Trusted = trusted;
        Responding = responding;
        DraftRevision = draftRevision;
        DraftHasText = draftHasText;
    }

    internal bool Reachable { get; }
    internal CommitOrigin? Origin { get; }
    internal bool Trusted { get; }
    internal bool Responding { get; }
    internal long DraftRevision { get; }
    internal bool DraftHasText { get; }
}

internal enum DraftInsertStatus { Inserted, RevisionMismatch, Busy, Unreachable, Failed }

internal sealed class DraftInsertResult
{
    internal DraftInsertResult(DraftInsertStatus status, long newRevision = 0, bool mutationAttempted = false)
    {
        Status = status;
        NewRevision = newRevision;
        MutationAttempted = mutationAttempted;
    }

    internal DraftInsertStatus Status { get; }
    internal long NewRevision { get; }
    // True when the append operation reached the mutation boundary, even if its status was not successful.
    internal bool MutationAttempted { get; }
}

internal enum SendStatus { Accepted, Rejected, Uncertain }

// A guarded target must append only when the draft revision still equals expectedRevision. No native atomic
// implementation exists yet, so production code must supply none until one is proven.
// AppendText reports MutationAttempted when the operation reached the mutation boundary. A failed result with that
// flag set is uncertain and must not be retried. A failed result without it is a confirmed pre-write failure.
// An implementation that cannot be sure must throw or return null; the policy then treats the text as possibly in the
// draft and never retries it. An Inspect that throws is treated as an unreachable chat.
internal interface ICommitTarget
{
    CommitTargetState Inspect(CommitOrigin origin);
    DraftInsertResult AppendText(CommitOrigin origin, long expectedRevision, string text);
    // true = read back as inserted, false = mismatch, null = could not verify.
    bool? VerifyAppended(CommitOrigin origin, string text);
    SendStatus Send(CommitOrigin origin);
}

internal interface ICommitClipboard
{
    // Returns true only when the text is known to be on the clipboard.
    bool TrySetText(string text);
}

internal enum CommitOutcome
{
    Discarded,
    Inserted,
    InsertedAndSent,
    SendUncertain,
    Recovery,
    ClipboardCopied,
    ClipboardFailed,
    Refused
}

internal sealed class CommitDecision
{
    internal CommitDecision(Guid requestId, CommitOutcome outcome, string reason, int noticeSeconds,
        bool hasRecovery, bool duplicate = false, bool textMayBeInDraft = false)
    {
        RequestId = requestId;
        Outcome = outcome;
        Reason = reason;
        NoticeSeconds = noticeSeconds;
        HasRecovery = hasRecovery;
        IsDuplicate = duplicate;
        TextMayBeInDraft = textMayBeInDraft;
    }

    internal Guid RequestId { get; }
    internal CommitOutcome Outcome { get; }
    internal string Reason { get; }
    // Minimum time the status notice must stay visible; zero when no notice is required.
    internal int NoticeSeconds { get; }
    internal bool HasRecovery { get; }
    internal bool IsDuplicate { get; }
    // True when the text is also retained for recovery but an uncertain or unverified insert may already have put it in
    // the draft; copying the recovery text can then duplicate it. TextInDraft stays false because it is not confirmed.
    internal bool TextMayBeInDraft { get; }
    internal bool TextInDraft => Outcome == CommitOutcome.Inserted || Outcome == CommitOutcome.InsertedAndSent ||
        Outcome == CommitOutcome.SendUncertain;

    internal CommitDecision AsDuplicate(bool hasRecovery) =>
        new CommitDecision(RequestId, Outcome, Reason, NoticeSeconds, hasRecovery, true, TextMayBeInDraft);

    public override string ToString() => Outcome + ":" + Reason;
}

internal sealed class GuardedCommitPolicy
{
    internal const int ErrorNoticeSeconds = 10;
    internal const int CancelNoticeSeconds = 3;
    // Upper bound on distinct request ids one session remembers; beyond it new requests are refused rather than evicting
    // an id (eviction could let a decided request run again). Retained recovery text is never discarded by this cap.
    internal const int MaxDecidedRequests = 4096;
    private const int RememberedRequests = 64;

    private sealed class Entry
    {
        internal string Hash = "";
        internal CommitOrigin? Origin;
        internal CommitDecision Decision = null!;
        internal bool Tombstone;
    }

    private readonly ICommitTarget target;
    private readonly ICommitClipboard clipboard;
    private readonly SingleThreadGuard guard = new SingleThreadGuard();
    private readonly Dictionary<Guid, Entry> entries = new Dictionary<Guid, Entry>();
    private readonly Queue<Guid> order = new Queue<Guid>();
    // Every decided id for the session (true = cancelled before commit), so eviction from the bounded window cannot
    // let a decided or cancelled request run again. Cleared on shutdown.
    private readonly Dictionary<Guid, bool> decided = new Dictionary<Guid, bool>();
    private Guid inFlight;
    private string? recoveryText;
    private Guid recoveryRequest;
    private bool shutdown;

    internal GuardedCommitPolicy(ICommitTarget target, ICommitClipboard clipboard)
    {
        this.target = target ?? throw new ArgumentNullException(nameof(target));
        this.clipboard = clipboard ?? throw new ArgumentNullException(nameof(clipboard));
    }

    internal bool HasRecovery
    {
        get
        {
            guard.Enter();
            return recoveryText != null;
        }
    }

    // The retained transcript, for display in the recovery window only so the user can see it before choosing Copy or Dismiss.
    // It is never logged and never placed in a notice, a title or an accessible name.
    internal string? RecoveryText
    {
        get
        {
            guard.Enter();
            return recoveryText;
        }
    }

    // The request that owns the retained text, or Guid.Empty when nothing is retained.
    internal Guid RecoveryRequestId
    {
        get
        {
            guard.Enter();
            return recoveryText != null ? recoveryRequest : Guid.Empty;
        }
    }

    // A cancellation that arrives before the result is committed makes the later result a no-op.
    // Returns false when the request was already decided, because a committed draft is never undone here.
    internal bool Cancel(Guid requestId) => Cancel(requestId, out _);

    internal bool Cancel(Guid requestId, out string reason)
    {
        guard.Enter();
        if (shutdown) { reason = "Shutdown"; return false; }
        if (requestId == inFlight || decided.ContainsKey(requestId)) { reason = "CancelIgnored"; return false; }
        if (decided.Count >= MaxDecidedRequests) { reason = "SessionLimit"; return false; }
        reason = "CancelledBeforeCommit";
        var decision = new CommitDecision(requestId, CommitOutcome.Discarded, "CancelledBeforeCommit", CancelNoticeSeconds, false);
        Remember(requestId, new Entry { Tombstone = true, Decision = decision });
        return true;
    }

    internal void Shutdown()
    {
        guard.Enter();
        shutdown = true;
        recoveryText = null;
        recoveryRequest = Guid.Empty;
        entries.Clear();
        order.Clear();
        decided.Clear();
    }

    // Explicit cancellation of retained text, for example when the user dismisses the recovery action.
    internal bool ClearRecovery()
    {
        guard.Enter();
        bool had = recoveryText != null;
        recoveryText = null;
        recoveryRequest = Guid.Empty;
        return had;
    }

    internal CommitDecision Commit(CommitRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        guard.Enter();
        Guid id = request.RequestId;
        if (shutdown) return Decide(id, CommitOutcome.Refused, "Shutdown", ErrorNoticeSeconds);
        if (inFlight != Guid.Empty) return Decide(id, CommitOutcome.Refused, "CommitInProgress", ErrorNoticeSeconds);

        string hash = Hash(request);
        if (entries.TryGetValue(id, out Entry? known))
        {
            if (known.Tombstone) return known.Decision.AsDuplicate(false);
            if (known.Hash != hash || !request.Origin.Equals(known.Origin))
                return Decide(id, CommitOutcome.Refused, "RequestIdConflict", ErrorNoticeSeconds);
            return known.Decision.AsDuplicate(recoveryText != null && recoveryRequest == id);
        }
        if (decided.TryGetValue(id, out bool wasCancelled))
        {
            return wasCancelled
                ? new CommitDecision(id, CommitOutcome.Discarded, "CancelledBeforeCommit", CancelNoticeSeconds, false, true)
                : Decide(id, CommitOutcome.Refused, "AlreadyDecided", ErrorNoticeSeconds);
        }

        if (decided.Count >= MaxDecidedRequests) return Decide(id, CommitOutcome.Refused, "SessionLimit", ErrorNoticeSeconds);
        if (request.Status != TranscriptStatus.Completed)
        {
            bool cancelled = request.Status == TranscriptStatus.Cancelled;
            return Record(request, hash, Decide(id, CommitOutcome.Discarded, request.Status.ToString(),
                cancelled ? CancelNoticeSeconds : ErrorNoticeSeconds));
        }
        if (string.IsNullOrWhiteSpace(request.Text))
            return Record(request, hash, Decide(id, CommitOutcome.Refused, "EmptyTranscript", ErrorNoticeSeconds));
        if (recoveryText != null) return Decide(id, CommitOutcome.Refused, "RecoveryPending", ErrorNoticeSeconds);

        inFlight = id;
        try { return Record(request, hash, Run(request, request.Text!)); }
        finally { inFlight = Guid.Empty; }
    }

    // Copies the retained text through the clipboard adapter. It stays retained unless the copy is confirmed.
    internal CommitDecision RecoverToClipboard()
    {
        guard.Enter();
        string? text = recoveryText;
        Guid id = recoveryRequest;
        if (shutdown || text == null) return Decide(Guid.Empty, CommitOutcome.Refused, "NothingToRecover", ErrorNoticeSeconds);
        if (TryCopy(text))
        {
            if (recoveryRequest == id)
            {
                recoveryText = null;
                recoveryRequest = Guid.Empty;
            }
            return Decide(id, CommitOutcome.ClipboardCopied, "RecoveryCopied", ErrorNoticeSeconds);
        }
        return Decide(id, CommitOutcome.ClipboardFailed, "ClipboardFailed", ErrorNoticeSeconds);
    }

    private CommitDecision Run(CommitRequest request, string text)
    {
        Guid id = request.RequestId;
        CommitTargetState? state = Inspect(request.Origin);
        if (shutdown) return Decide(id, CommitOutcome.Refused, "Shutdown", ErrorNoticeSeconds);
        if (!IsOriginReady(state, request.Origin)) return Unreachable(request, text);
        if (state!.Responding && !request.AllowBusyInsert) return Retain(request, text, "TargetBusy");
        if (state.DraftRevision != request.DraftRevision) return Retain(request, text, "DraftChanged");
        bool existingDraft = state.DraftHasText;

        DraftInsertResult? inserted;
        try { inserted = target.AppendText(request.Origin, request.DraftRevision, text); }
        catch (Exception) { return Retain(request, text, "InsertUncertain"); }
        if (inserted == null) return Retain(request, text, "InsertUncertain");
        if (inserted.Status != DraftInsertStatus.Inserted && inserted.MutationAttempted)
            return Retain(request, text, "InsertUncertain");
        switch (inserted.Status)
        {
            case DraftInsertStatus.Inserted: break;
            case DraftInsertStatus.RevisionMismatch: return Retain(request, text, "DraftChanged");
            case DraftInsertStatus.Busy: return Retain(request, text, "TargetBusy");
            case DraftInsertStatus.Unreachable: return Unreachable(request, text);
            default: return Retain(request, text, "InsertFailed");
        }

        bool? verified;
        try { verified = target.VerifyAppended(request.Origin, text); }
        catch (Exception) { verified = null; }
        if (verified != true) return Retain(request, text, "InsertUnverified");

        if (!request.AutoSend) return Decide(id, CommitOutcome.Inserted, "AutoSendOff", 0);
        if (request.ReviewOnly) return Decide(id, CommitOutcome.Inserted, "ReviewOnly", 0);
        if (existingDraft) return Decide(id, CommitOutcome.Inserted, "ExistingDraft", 0);

        // The draft and chat must still be exactly what the verified insertion produced before one send attempt.
        if (shutdown) return Decide(id, CommitOutcome.Inserted, "Shutdown", ErrorNoticeSeconds);
        CommitTargetState? before = Inspect(request.Origin);
        bool unchanged = !shutdown && IsOriginReady(before, request.Origin) && before!.DraftRevision == inserted.NewRevision;
        // A chat that is working is the normal case when the busy allowance applied: the text stays in the draft for the user to send.
        if (unchanged && before!.Responding && request.AllowBusyInsert) return Decide(id, CommitOutcome.Inserted, "BusyNotSent", 0);
        if (!unchanged || before!.Responding)
            return Decide(id, CommitOutcome.Inserted, "StateChangedBeforeSend", ErrorNoticeSeconds);

        SendStatus sent;
        try { sent = target.Send(request.Origin); }
        catch (Exception) { sent = SendStatus.Uncertain; }
        switch (sent)
        {
            case SendStatus.Accepted: return Decide(id, CommitOutcome.InsertedAndSent, "Sent", 0);
            case SendStatus.Rejected: return Decide(id, CommitOutcome.Inserted, "SendRejected", ErrorNoticeSeconds);
            default: return Decide(id, CommitOutcome.SendUncertain, "SendUncertain", ErrorNoticeSeconds);
        }
    }

    private CommitTargetState? Inspect(CommitOrigin origin)
    {
        try { return target.Inspect(origin); }
        catch (Exception) { return null; }
    }

    private static bool IsOriginReady(CommitTargetState? state, CommitOrigin origin) =>
        state != null && state.Reachable && state.Trusted && state.Origin != null && state.Origin.Equals(origin);

    // Never redirects to another chat: the completed text goes only to the clipboard or to explicit recovery.
    private CommitDecision Unreachable(CommitRequest request, string text)
    {
        if (shutdown) return Decide(request.RequestId, CommitOutcome.Refused, "Shutdown", ErrorNoticeSeconds);
        if (TryCopy(text)) return Decide(request.RequestId, CommitOutcome.ClipboardCopied, "OriginUnreachable", ErrorNoticeSeconds);
        if (shutdown) return Decide(request.RequestId, CommitOutcome.Refused, "Shutdown", ErrorNoticeSeconds);
        recoveryText = text;
        recoveryRequest = request.RequestId;
        return Decide(request.RequestId, CommitOutcome.ClipboardFailed, "ClipboardFailed", ErrorNoticeSeconds);
    }

    private CommitDecision Retain(CommitRequest request, string text, string reason)
    {
        bool mayBeInDraft = reason == "InsertUncertain" || reason == "InsertUnverified";
        // Shutdown keeps no recovery text, but the caller must still learn the text may already be in the draft.
        if (shutdown) return new CommitDecision(request.RequestId, CommitOutcome.Refused, "Shutdown", ErrorNoticeSeconds, false, false, mayBeInDraft);
        recoveryText = text;
        recoveryRequest = request.RequestId;
        return new CommitDecision(request.RequestId, CommitOutcome.Recovery, reason, ErrorNoticeSeconds, true, false, mayBeInDraft);
    }

    private bool TryCopy(string text)
    {
        try { return clipboard.TrySetText(text); }
        catch (Exception) { return false; }
    }

    private CommitDecision Decide(Guid id, CommitOutcome outcome, string reason, int notice) =>
        new CommitDecision(id, outcome, reason, notice, HasRecovery);

    private CommitDecision Record(CommitRequest request, string hash, CommitDecision decision)
    {
        Remember(request.RequestId, new Entry { Hash = hash, Origin = request.Origin, Decision = decision });
        return decision;
    }

    private void Remember(Guid id, Entry entry)
    {
        if (shutdown) return;
        if (!entries.ContainsKey(id)) order.Enqueue(id);
        entries[id] = entry;
        decided[id] = entry.Tombstone;
        while (order.Count > RememberedRequests) entries.Remove(order.Dequeue());
    }

    // Requests are compared by a digest so no transcript is kept beyond the explicit recovery copy.
    private static string Hash(CommitRequest request)
    {
        using (var sha = SHA256.Create())
        {
            byte[] bytes = Encoding.UTF8.GetBytes(request.Status + "|" + request.DraftRevision + "|" +
                request.AutoSend + "|" + request.ReviewOnly + "|" + (request.Text ?? ""));
            return Convert.ToBase64String(sha.ComputeHash(bytes));
        }
    }
}
