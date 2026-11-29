using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using VsCopilotChatVoice.Gestures;

// Exercises the pure per-chat recovery model (ChatCommitSession/RecoveryView/CommitNotice) with fake target and
// clipboard adapters only. No VS UI, real clipboard, native setter, external helper, send or microphone is used.
internal static class InputRecoveryRegressionTests
{
    private const string Secret = "ZETA-PRIVATE-PHRASE-7731";
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private sealed class FakeTarget : ICommitTarget
    {
        internal bool Reachable = true, Responding, HasText, InsertThrows, SendThrows;
        internal CommitOrigin StateOrigin;
        internal long Revision = 5;
        internal DraftInsertStatus InsertStatus = DraftInsertStatus.Inserted;
        internal SendStatus SendResult = SendStatus.Accepted;
        internal bool? Verify = true;
        internal Action OnAppend, OnInspect;
        internal int Inspects, Appends, Sends;
        internal readonly List<string> Inserted = new List<string>();

        public CommitTargetState Inspect(CommitOrigin origin)
        {
            Inspects++;
            OnInspect?.Invoke();
            return new CommitTargetState(Reachable, StateOrigin, true, Responding, Revision, HasText);
        }

        public DraftInsertResult AppendText(CommitOrigin origin, long expectedRevision, string text)
        {
            Appends++;
            OnAppend?.Invoke();
            if (InsertThrows) throw new InvalidOperationException("Synthetic insert failure.");
            if (InsertStatus != DraftInsertStatus.Inserted) return new DraftInsertResult(InsertStatus);
            Inserted.Add(text);
            Revision++;
            return new DraftInsertResult(DraftInsertStatus.Inserted, Revision);
        }

        public bool? VerifyAppended(CommitOrigin origin, string text) => Verify;

        SendStatus ICommitTarget.Send(CommitOrigin origin)
        {
            Sends++;
            if (SendThrows) throw new InvalidOperationException("Synthetic send failure.");
            return SendResult;
        }
    }

    private sealed class FakeClipboard : ICommitClipboard
    {
        internal bool Works = true, Throws;
        internal int Calls;
        internal Action OnCopy;
        internal readonly List<string> Copied = new List<string>();

        public bool TrySetText(string text)
        {
            Calls++;
            OnCopy?.Invoke();
            if (Throws) throw new InvalidOperationException("Synthetic clipboard contention.");
            if (!Works) return false;
            Copied.Add(text);
            return true;
        }
    }

    private sealed class Fix
    {
        internal readonly CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "client-1", Guid.NewGuid());
        internal readonly FakeTarget Target = new FakeTarget();
        internal readonly FakeClipboard Clipboard = new FakeClipboard();
        internal readonly ChatCommitSession Session;

        internal Fix()
        {
            Target.StateOrigin = Origin;
            Session = new ChatCommitSession(Origin, Target, Clipboard);
        }

        internal CommitRequest Req(string text = Secret, long revision = 5, bool autoSend = true, Guid? id = null, CommitOrigin origin = null) =>
            new CommitRequest(id ?? Guid.NewGuid(), origin ?? Origin, revision, text, TranscriptStatus.Completed, autoSend, false);
    }

    private static void NoText(CommitNotice n, string what)
    {
        Check(n.Message.IndexOf(Secret, StringComparison.Ordinal) < 0 && n.View.Message.IndexOf(Secret, StringComparison.Ordinal) < 0 &&
            n.Reason.IndexOf(Secret, StringComparison.Ordinal) < 0 && n.ToString().IndexOf(Secret, StringComparison.Ordinal) < 0,
            what + " leaked transcript text into a notice or view.");
        Check(n.Message.Length > 0, what + " had no message.");
    }

    private static void Success()
    {
        var f = new Fix();
        CommitNotice n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.InsertedAndSent && n.Reason == "Sent" && n.NoticeSeconds == 0 && !n.View.Available && !f.Session.View.Available,
            "A successful commit offered recovery.");
        NoText(n, "A successful commit");
        Check(f.Clipboard.Calls == 0, "A successful commit touched the clipboard.");
        n = f.Session.Copy();
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "NothingToRecover" && f.Clipboard.Calls == 0, "Copy with nothing retained copied.");
        n = f.Session.Dismiss();
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "NothingToRecover" && n.NoticeSeconds == 10, "Dismiss with nothing retained was not refused.");
        Check(f.Session.View == RecoveryView.Empty && !f.Session.View.CanCopy && !f.Session.View.CanDismiss, "The empty view offers actions.");

        // An existing draft is appended to and never sent, with no recovery offered.
        f = new Fix();
        f.Target.HasText = true;
        n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Inserted && n.Reason == "ExistingDraft" && f.Target.Sends == 0 && !n.View.Available && f.Target.Inserted.Count == 1,
            "An existing draft was sent or offered recovery.");
        NoText(n, "An existing-draft commit");
    }

    private static void Retention()
    {
        foreach (string reason in new[] { "DraftChanged", "TargetBusy", "InsertFailed", "InsertUncertain", "InsertUnverified" })
        {
            var f = new Fix();
            if (reason == "DraftChanged") f.Target.Revision = 9;
            if (reason == "TargetBusy") f.Target.Responding = true;
            if (reason == "InsertFailed") f.Target.InsertStatus = DraftInsertStatus.Failed;
            if (reason == "InsertUncertain") f.Target.InsertThrows = true;
            if (reason == "InsertUnverified") f.Target.Verify = null;
            CommitRequest request = f.Req();
            CommitNotice n = f.Session.Commit(request);
            bool mayBe = reason == "InsertUncertain" || reason == "InsertUnverified";
            Check(n.Outcome == CommitOutcome.Recovery && n.Reason == reason && n.NoticeSeconds >= 10, reason + " was not retained with a 10 s notice.");
            Check(n.View.Available && n.View.CanCopy && n.View.CanDismiss && n.View.RequestId == request.RequestId, reason + " did not offer Copy and dismiss.");
            Check(n.TextMayBeInDraft == mayBe && n.View.TextMayBeInDraft == mayBe, reason + " reported the wrong may-be-in-draft flag.");
            Check(mayBe == (n.View.Message.IndexOf("duplicate", StringComparison.OrdinalIgnoreCase) >= 0), reason + " view message does not warn exactly when text may be in the draft.");
            NoText(n, reason);
            Check(f.Session.View.Message == n.View.Message && f.Session.View.RequestId == request.RequestId, reason + " view is not stable.");
            Check(f.Clipboard.Calls == 0 && f.Target.Sends == 0, reason + " touched the clipboard or sent.");
        }
    }

    private static void CopyAndDismiss()
    {
        var f = new Fix();
        f.Target.Responding = true;
        CommitRequest first = f.Req();
        CommitNotice n = f.Session.Commit(first);
        string retainedMessage = n.View.Message;

        // Failed or contended copies keep the retention and the original explanation.
        f.Clipboard.Works = false;
        n = f.Session.Copy();
        Check(n.Outcome == CommitOutcome.ClipboardFailed && n.Reason == "ClipboardFailed" && n.NoticeSeconds >= 10 && n.View.Available &&
            n.View.Message == retainedMessage && n.View.RequestId == first.RequestId, "A failed copy dropped the retention or its explanation.");
        NoText(n, "A failed copy");
        f.Clipboard.Throws = true;
        n = f.Session.Copy();
        Check(n.Outcome == CommitOutcome.ClipboardFailed && n.View.Available, "A throwing clipboard dropped the retention.");
        f.Clipboard.Throws = false;
        f.Clipboard.Works = true;

        // A new capture is refused (never silently retained) while recovery is pending, and the view is unchanged.
        CommitNotice refused = f.Session.Commit(f.Req("second pending transcript"));
        Check(refused.Outcome == CommitOutcome.Refused && refused.Reason == "RecoveryPending" && refused.View.RequestId == first.RequestId &&
            refused.View.Message == retainedMessage && f.Target.Appends == 0, "A new commit was accepted or disturbed the retention while recovery was pending.");

        // Replaying the same request neither re-runs the target nor changes the view.
        CommitNotice replay = f.Session.Commit(first);
        Check(replay.IsDuplicate && replay.Outcome == CommitOutcome.Recovery && replay.View.RequestId == first.RequestId && f.Target.Appends == 0,
            "A replayed request re-ran the target or lost its retention.");

        n = f.Session.Copy();
        Check(n.Outcome == CommitOutcome.ClipboardCopied && n.Reason == "RecoveryCopied" && n.NoticeSeconds >= 10 && !n.View.Available && !f.Session.View.Available,
            "A confirmed copy did not release the retention.");
        Check(f.Clipboard.Copied.Count == 1 && f.Clipboard.Copied[0] == Secret, "The clipboard did not receive exactly the first transcript once.");
        NoText(n, "A confirmed copy");
        n = f.Session.Copy();
        Check(n.Reason == "NothingToRecover" && f.Clipboard.Copied.Count == 1, "A second Copy copied again.");

        // After recovery is released, a new commit works.
        f.Target.Responding = false;
        n = f.Session.Commit(f.Req("later"));
        Check(n.Outcome == CommitOutcome.InsertedAndSent && f.Target.Inserted.Count == 1, "A commit after recovery was refused.");

        // Dismiss releases the retention without copying.
        f = new Fix();
        f.Target.Responding = true;
        f.Session.Commit(f.Req());
        n = f.Session.Dismiss();
        Check(n.Outcome == CommitOutcome.Discarded && n.Reason == "RecoveryDismissed" && n.NoticeSeconds == 3 && !n.View.Available && f.Clipboard.Calls == 0,
            "Dismiss did not release the retention without copying.");
        NoText(n, "Dismiss");
        Check(f.Session.Copy().Reason == "NothingToRecover" && f.Clipboard.Calls == 0, "Copy after dismiss copied.");
        f.Target.Responding = false;
        Check(f.Session.Commit(f.Req("after dismiss")).Outcome == CommitOutcome.InsertedAndSent, "A commit after dismiss was refused.");
    }

    private static void Cancellation()
    {
        var f = new Fix();
        f.Target.Responding = true;
        CommitRequest owner = f.Req();
        f.Session.Commit(owner);

        CommitNotice n = f.Session.Cancel(Guid.NewGuid());
        Check(n.Outcome == CommitOutcome.Discarded && n.Reason == "CancelledBeforeCommit" && n.NoticeSeconds == 3 && n.View.Available && n.View.RequestId == owner.RequestId,
            "Cancelling another request disturbed the retention.");
        Guid pre = Guid.NewGuid();
        f.Session.Cancel(pre);
        f.Target.Responding = false;
        CommitNotice late = f.Session.Commit(f.Req(id: pre));
        Check(late.Outcome == CommitOutcome.Discarded && late.IsDuplicate && f.Target.Appends == 0, "A request cancelled before commit reached the target.");

        n = f.Session.Cancel(owner.RequestId);
        Check(n.Outcome == CommitOutcome.Discarded && n.Reason == "RecoveryDismissed" && !n.View.Available && !f.Session.View.Available && f.Clipboard.Calls == 0,
            "Cancelling the owning request did not dismiss its retained text.");

        CommitRequest done = f.Req("done");
        f.Session.Commit(done);
        n = f.Session.Cancel(done.RequestId);
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "CancelIgnored" && n.NoticeSeconds == 3 && f.Target.Inserted.Count == 1,
            "Cancelling a decided request was not ignored.");
        NoText(n, "A cancel");
    }

    private static void Unreachable()
    {
        var f = new Fix();
        f.Target.Reachable = false;
        CommitNotice n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.ClipboardCopied && n.Reason == "OriginUnreachable" && n.NoticeSeconds >= 10 && !n.View.Available &&
            f.Clipboard.Copied.Count == 1 && f.Target.Appends == 0, "An unreachable origin did not copy once without appending.");
        NoText(n, "An unreachable copy");

        f = new Fix();
        f.Target.Reachable = false;
        f.Clipboard.Works = false;
        CommitRequest request = f.Req();
        n = f.Session.Commit(request);
        Check(n.Outcome == CommitOutcome.ClipboardFailed && n.Reason == "ClipboardFailed" && n.View.Available && n.View.RequestId == request.RequestId &&
            n.Message.IndexOf("unavailable", StringComparison.OrdinalIgnoreCase) >= 0 && !n.TextMayBeInDraft, "Unreachable with a failed copy was not retained and explained.");
        NoText(n, "An unreachable failed copy");
        CommitNotice replay = f.Session.Commit(request);
        Check(replay.IsDuplicate && replay.Message == n.Message && replay.View.Available, "A replay lost the unreachable explanation.");
        f.Clipboard.Works = true;
        n = f.Session.Copy();
        Check(n.Outcome == CommitOutcome.ClipboardCopied && n.Reason == "RecoveryCopied" && !n.View.Available && f.Clipboard.Copied[0] == Secret && f.Target.Appends == 0,
            "A later copy did not deliver the retained transcript to the clipboard only.");
    }

    private static void Ownership()
    {
        var f = new Fix();
        var other = new CommitOrigin(Guid.NewGuid(), "client-2", Guid.NewGuid());
        Guid id = Guid.NewGuid();
        CommitNotice n = f.Session.Commit(f.Req(id: id, origin: other));
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "OriginMismatch" && n.NoticeSeconds >= 10 && f.Target.Inspects == 0 && f.Target.Appends == 0 &&
            f.Clipboard.Calls == 0 && !n.View.Available, "A request for another origin reached an adapter.");
        NoText(n, "An origin mismatch");
        Check(f.Session.Commit(f.Req(id: id)).Outcome == CommitOutcome.InsertedAndSent, "A refused foreign request poisoned its request id.");

        // Recovery in one chat never blocks another chat's session.
        var a = new Fix();
        var b = new Fix();
        a.Target.Responding = true;
        Check(a.Session.Commit(a.Req()).View.Available, "Session A did not retain.");
        CommitNotice other2 = b.Session.Commit(b.Req());
        Check(other2.Outcome == CommitOutcome.InsertedAndSent && !b.Session.View.Available && a.Session.View.Available, "Recovery leaked across sessions.");
        Check(a.Session.Origin.Equals(a.Origin) && !a.Session.Origin.Equals(b.Origin), "Sessions did not keep their own origins.");

        Check(ThrowsArgumentNull(() => new ChatCommitSession(null, a.Target, a.Clipboard)), "A null origin was accepted.");
        Check(ThrowsArgumentNull(() => a.Session.Commit(null)), "A null request was accepted.");
    }

    private static void Shutdown()
    {
        var f = new Fix();
        f.Target.Responding = true;
        f.Session.Commit(f.Req());
        f.Session.Shutdown();
        Check(!f.Session.View.Available && f.Session.View == RecoveryView.Empty, "Shutdown left a recovery view.");
        Check(f.Session.Copy().Reason == "NothingToRecover" && f.Session.Dismiss().Reason == "NothingToRecover" && f.Clipboard.Calls == 0, "Shutdown left a recoverable transcript.");
        f.Target.Responding = false;
        int appends = f.Target.Appends;
        CommitNotice n = f.Session.Commit(f.Req("after shutdown"));
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "Shutdown" && f.Target.Appends == appends && !n.View.Available, "A commit ran after shutdown.");
        n = f.Session.Cancel(Guid.NewGuid());
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "Shutdown" && n.NoticeSeconds >= 10 && f.Target.Appends == appends && !n.View.Available,
            "A cancel acted after shutdown or gave the wrong notice.");
    }

    private static bool ThrowsArgumentNull(Action action)
    {
        try { action(); }
        catch (ArgumentNullException) { return true; }
        return false;
    }

    private static void ReplayAfterRelease()
    {
        // A replay after Copy or Dismiss must not claim the transcript is still kept.
        string handled = CommitMessages.Describe(CommitMessages.AlreadyDecided);
        var f = new Fix();
        f.Target.Responding = true;
        CommitRequest busy = f.Req();
        f.Session.Commit(busy);
        f.Session.Copy();
        CommitNotice n = f.Session.Commit(busy);
        Check(n.IsDuplicate && n.Message == handled && !n.View.Available && f.Clipboard.Copied.Count == 1 && f.Target.Appends == 0,
            "A replay after Copy kept the old recovery message or acted again.");
        NoText(n, "A replay after Copy");

        f = new Fix();
        f.Target.Reachable = false;
        f.Clipboard.Works = false;
        CommitRequest unreachable = f.Req();
        f.Session.Commit(unreachable);
        f.Session.Dismiss();
        n = f.Session.Commit(unreachable);
        Check(n.IsDuplicate && n.Message == handled && n.Message.IndexOf("kept", StringComparison.Ordinal) < 0 && !n.View.Available && f.Clipboard.Copied.Count == 0,
            "A replay after Dismiss claimed the discarded transcript is kept.");

        // The may-be-in-draft flag follows the retention through a failed copy and clears after a confirmed one.
        f = new Fix();
        f.Target.InsertThrows = true;
        f.Session.Commit(f.Req());
        f.Clipboard.Works = false;
        n = f.Session.Copy();
        Check(n.Outcome == CommitOutcome.ClipboardFailed && n.TextMayBeInDraft && n.View.TextMayBeInDraft, "A failed copy lost the may-be-in-draft state.");
        f.Clipboard.Works = true;
        n = f.Session.Copy();
        Check(n.Outcome == CommitOutcome.ClipboardCopied && !n.TextMayBeInDraft && !n.View.Available, "A confirmed copy kept the may-be-in-draft state.");
    }

    private static void SendOutcomes()
    {
        var f = new Fix();
        f.Target.SendResult = SendStatus.Rejected;
        CommitNotice n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Inserted && n.Reason == "SendRejected" && n.Message.IndexOf("did not accept", StringComparison.Ordinal) >= 0 &&
            f.Target.Sends == 1 && !n.View.Available && f.Clipboard.Calls == 0, "A rejected send was not reported as inserted without retention.");
        NoText(n, "A rejected send");

        f = new Fix();
        f.Target.SendResult = SendStatus.Uncertain;
        n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.SendUncertain && n.Reason == "SendUncertain" && f.Target.Sends == 1 && !n.View.Available && f.Clipboard.Calls == 0,
            "An uncertain send was not reported without retention.");

        f = new Fix();
        f.Target.SendThrows = true;
        CommitRequest thrown = f.Req();
        n = f.Session.Commit(thrown);
        Check(n.Outcome == CommitOutcome.SendUncertain && f.Target.Sends == 1 && f.Session.Commit(thrown).IsDuplicate && f.Target.Sends == 1,
            "A throwing send was retried or not reported as uncertain.");

        f = new Fix();
        f.Target.OnAppend = () => f.Target.Responding = true;
        n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Inserted && n.Reason == "StateChangedBeforeSend" && f.Target.Sends == 0 && !n.View.Available,
            "A chat that changed before sending was still sent to or retained.");
    }

    private static void Statuses()
    {
        foreach (TranscriptStatus status in new[] { TranscriptStatus.Partial, TranscriptStatus.Failed, TranscriptStatus.Cancelled })
        {
            var f = new Fix();
            CommitNotice n = f.Session.Commit(new CommitRequest(Guid.NewGuid(), f.Origin, 5, Secret, status, true, false));
            Check(n.Outcome == CommitOutcome.Discarded && n.Reason == status.ToString() && n.Message.Length > 0 && !n.View.Available &&
                f.Target.Inspects == 0 && f.Target.Appends == 0 && f.Clipboard.Calls == 0, status + " reached an adapter or was retained.");
            NoText(n, status.ToString());
        }
        var e = new Fix();
        CommitNotice empty = e.Session.Commit(e.Req("   "));
        Check(empty.Outcome == CommitOutcome.Refused && empty.Reason == "EmptyTranscript" && e.Target.Appends == 0 && !empty.View.Available, "An empty transcript reached the target.");

        // An insert that reports the chat as gone is recovered like an unreachable chat, never retried or redirected.
        var u = new Fix();
        u.Target.InsertStatus = DraftInsertStatus.Unreachable;
        CommitNotice n2 = u.Session.Commit(u.Req());
        Check(n2.Outcome == CommitOutcome.ClipboardCopied && n2.Reason == "OriginUnreachable" && u.Clipboard.Copied.Count == 1 && u.Clipboard.Copied[0] == Secret &&
            u.Target.Appends == 1 && u.Target.Sends == 0 && !n2.View.Available, "An unreachable insert was not copied once without sending.");
        u = new Fix();
        u.Target.InsertStatus = DraftInsertStatus.Unreachable;
        u.Clipboard.Works = false;
        n2 = u.Session.Commit(u.Req());
        Check(n2.Outcome == CommitOutcome.ClipboardFailed && n2.View.Available && n2.Message.IndexOf("unavailable", StringComparison.Ordinal) >= 0 && u.Target.Sends == 0,
            "An unreachable insert with a failed copy was not retained and explained.");

        // Cancel(Guid.Empty) is never an acknowledged cancellation and never blocks later commits.
        var c = new Fix();
        CommitNotice cancel = c.Session.Cancel(Guid.Empty);
        Check(cancel.Outcome == CommitOutcome.Refused && cancel.Reason == "CancelIgnored" && c.Session.Commit(c.Req()).Outcome == CommitOutcome.InsertedAndSent,
            "Cancel with an empty id was acknowledged or blocked a commit.");
    }

    private static void ShutdownMessages()
    {
        // Shutdown while an insert is uncertain: the text may be in the draft, and nothing is retained.
        var f = new Fix();
        f.Target.InsertThrows = true;
        f.Target.OnAppend = () => f.Session.Shutdown();
        CommitNotice n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "Shutdown" && n.TextMayBeInDraft && n.Message.IndexOf("may already be in the draft", StringComparison.Ordinal) >= 0 &&
            !n.View.Available && f.Clipboard.Calls == 0, "A shutdown during an uncertain insert did not warn about the draft.");
        NoText(n, "A shutdown during an uncertain insert");

        // Shutdown after a verified insert: inserted, not sent.
        f = new Fix();
        f.Target.OnAppend = () => f.Session.Shutdown();
        n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Inserted && n.Reason == "Shutdown" && !n.TextMayBeInDraft && n.Message.IndexOf("was inserted", StringComparison.Ordinal) >= 0 &&
            f.Target.Sends == 0, "A shutdown after a verified insert did not report the insertion.");

        // Plain shutdown refusal says nothing was done.
        f = new Fix();
        f.Session.Shutdown();
        n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Refused && n.Message.IndexOf("Nothing more was done", StringComparison.Ordinal) >= 0 && !n.TextMayBeInDraft, "A plain shutdown refusal gave the wrong message.");
    }

    private static void AdapterShutdown()
    {
        foreach (bool reachable in new[] { true, false })
        {
            var f = new Fix();
            f.Target.Reachable = reachable;
            f.Target.OnInspect = () => f.Session.Shutdown();
            CommitNotice n = f.Session.Commit(f.Req());
            Check(n.Outcome == CommitOutcome.Refused && n.Reason == "Shutdown" && n.NoticeSeconds >= 10 &&
                !n.View.Available && !n.TextMayBeInDraft && f.Target.Inspects == 1 && f.Target.Appends == 0 &&
                f.Target.Sends == 0 && f.Clipboard.Calls == 0,
                "Shutdown during initial inspection reached an adapter or restored recovery.");
            Check(!f.Session.View.Available && f.Session.Copy().Reason == "NothingToRecover" && f.Clipboard.Calls == 0,
                "Inspection shutdown left recoverable text.");
            NoText(n, "Inspection shutdown");
        }

        foreach (bool throws in new[] { false, true })
        {
            var f = new Fix();
            f.Target.Reachable = false;
            f.Clipboard.Works = false;
            f.Clipboard.Throws = throws;
            f.Clipboard.OnCopy = () => f.Session.Shutdown();
            CommitNotice n = f.Session.Commit(f.Req());
            Check(n.Outcome == CommitOutcome.Refused && n.Reason == "Shutdown" && n.NoticeSeconds >= 10 &&
                !n.View.Available && !n.TextMayBeInDraft && f.Target.Appends == 0 && f.Target.Sends == 0 &&
                f.Clipboard.Calls == 1 && f.Clipboard.Copied.Count == 0,
                "Shutdown during unsuccessful unreachable copying restored recovery.");
            Check(!f.Session.View.Available && f.Session.Copy().Reason == "NothingToRecover" &&
                f.Session.Dismiss().Reason == "NothingToRecover" && f.Clipboard.Calls == 1,
                "Unreachable-copy shutdown left text or retried copying.");
            NoText(n, "Unreachable-copy shutdown");
        }
    }

    private static void ReentrantRecoveryCopy()
    {
        foreach (bool uncertain in new[] { false, true })
        {
            var f = new Fix();
            f.Target.Responding = true;
            CommitRequest a = f.Req();
            Check(f.Session.Commit(a).Outcome == CommitOutcome.Recovery, "Recovery A was not retained.");
            const string textB = "SYNTHETIC-RECOVERY-B-921";
            CommitRequest b = f.Req(textB);
            RecoveryView viewB = null;
            f.Clipboard.OnCopy = () =>
            {
                f.Clipboard.OnCopy = null;
                Check(f.Session.Dismiss().Reason == "RecoveryDismissed", "The callback did not dismiss A.");
                f.Target.Responding = !uncertain;
                f.Target.InsertThrows = uncertain;
                CommitNotice retained = f.Session.Commit(b);
                Check(retained.Outcome == CommitOutcome.Recovery && retained.View.RequestId == b.RequestId,
                    "The callback did not retain B.");
                viewB = retained.View;
            };

            CommitNotice copied = f.Session.Copy();
            Check(copied.Outcome == CommitOutcome.ClipboardCopied && copied.RequestId == a.RequestId &&
                f.Clipboard.Copied.Count == 1 && f.Clipboard.Copied[0] == Secret,
                "Copy A did not complete with A's exact text.");
            RecoveryView after = f.Session.View;
            Check(viewB != null && after.Available && after.CanCopy && after.CanDismiss && after.RequestId == b.RequestId &&
                after.Message == viewB.Message && after.TextMayBeInDraft == uncertain && copied.View.RequestId == b.RequestId &&
                copied.View.Message == viewB.Message && copied.View.TextMayBeInDraft == uncertain,
                "Completing Copy A lost or changed B's recovery view.");
            Check(after.Message.IndexOf(textB, StringComparison.Ordinal) < 0 && copied.Message.IndexOf(textB, StringComparison.Ordinal) < 0,
                "B's text leaked into a recovery notice.");
            NoText(copied, "Re-entrant recovery Copy");
            Check(f.Session.Copy().RequestId == b.RequestId && f.Clipboard.Copied.Count == 2 &&
                f.Clipboard.Copied[1] == textB && !f.Session.View.Available && f.Clipboard.Calls == 2,
                "B's exact retained text was lost or could not be copied after A completed.");
        }
    }

    private static void Eviction()
    {
        // A request that has left the 64-entry replay window is refused, never re-run against the target.
        var f = new Fix();
        CommitRequest first = f.Req();
        Check(f.Session.Commit(first).Outcome == CommitOutcome.InsertedAndSent, "The first request was not committed.");
        for (int i = 0; i < 70; i++)
            Check(f.Session.Commit(f.Req("later " + i, f.Target.Revision)).Outcome == CommitOutcome.InsertedAndSent, "Request " + i + " was not committed.");
        int appends = f.Target.Appends, sends = f.Target.Sends;
        CommitNotice n = f.Session.Commit(first);
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "AlreadyDecided" && !n.IsDuplicate && f.Target.Appends == appends && f.Target.Sends == sends,
            "An evicted request was re-run or accepted.");
    }

    private static Exception OnOtherThread(Action action)
    {
        Exception caught = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { caught = ex; }
        });
        thread.IsBackground = true;
        thread.Start();
        if (!thread.Join(5000)) throw new TimeoutException("Worker thread did not finish.");
        return caught;
    }

    private static bool IsThreadViolation(Exception exception) => exception is InvalidOperationException &&
        exception.Message.IndexOf("bound to one thread", StringComparison.Ordinal) >= 0;

    private static bool ThrowsInvalidOperation(Action action)
    {
        try { action(); }
        catch (InvalidOperationException) { return true; }
        return false;
    }

    private static void ThreadGuard()
    {
        var f = new Fix();
        f.Target.Responding = true;
        CommitRequest owner = f.Req();
        f.Session.Commit(owner);
        int inspects = f.Target.Inspects;

        Check(IsThreadViolation(OnOtherThread(() => f.Session.Commit(f.Req("other thread")))), "A commit from a second thread was accepted.");
        Check(IsThreadViolation(OnOtherThread(() => { var v = f.Session.View; })), "Reading the view from a second thread was accepted.");
        Check(IsThreadViolation(OnOtherThread(() => f.Session.Copy())), "Copy from a second thread was accepted.");
        Check(IsThreadViolation(OnOtherThread(() => f.Session.Dismiss())), "Dismiss from a second thread was accepted.");
        Check(IsThreadViolation(OnOtherThread(() => f.Session.Cancel(owner.RequestId))), "Cancel from a second thread was accepted.");
        Check(IsThreadViolation(OnOtherThread(() => f.Session.Shutdown())), "Shutdown from a second thread was accepted.");

        // The rejected foreign calls changed nothing: the retention and the session are intact on the bound thread.
        Check(f.Target.Inspects == inspects && f.Clipboard.Calls == 0 && f.Session.View.Available && f.Session.View.RequestId == owner.RequestId,
            "A rejected cross-thread call changed the session state.");
        Check(f.Session.Copy().Outcome == CommitOutcome.ClipboardCopied, "The bound thread could not copy after rejected foreign calls.");
        f.Target.Responding = false;
        Check(f.Session.Commit(f.Req("still open")).Outcome == CommitOutcome.InsertedAndSent, "A rejected Shutdown from another thread closed the session.");

        // The first caller binds the session, whichever thread it is.
        var g = new Fix();
        CommitNotice workerNotice = null;
        Check(OnOtherThread(() => workerNotice = g.Session.Commit(g.Req())) == null &&
            workerNotice != null && workerNotice.Outcome == CommitOutcome.InsertedAndSent && g.Target.Appends == 1 && g.Target.Sends == 1,
            "The first use from a worker thread did not commit successfully.");
        Check(ThrowsInvalidOperation(() => { var v = g.Session.View; }), "A session first used on a worker thread accepted the original thread.");
    }

    private static void SessionLimit()
    {
        var f = new Fix();
        Guid cancelledId = Guid.NewGuid();
        Check(f.Session.Cancel(cancelledId).Reason == "CancelledBeforeCommit", "The initial cancellation was not recorded.");
        CommitRequest first = null, last = null;
        int discarded = 0;
        for (int i = 1; i < GuardedCommitPolicy.MaxDecidedRequests; i++)
        {
            last = new CommitRequest(Guid.NewGuid(), f.Origin, 5, Secret, TranscriptStatus.Cancelled, true, false);
            if (first == null) first = last;
            if (f.Session.Commit(last).Outcome == CommitOutcome.Discarded) discarded++;
        }
        Check(discarded == GuardedCommitPolicy.MaxDecidedRequests - 1, "The session refused a request before the exact limit.");
        CommitNotice replay = f.Session.Commit(last);
        Check(replay.IsDuplicate && replay.Reason == "Cancelled", "An in-window request was not replayed at the limit.");
        replay = f.Session.Commit(first);
        Check(!replay.IsDuplicate && replay.Outcome == CommitOutcome.Refused && replay.Reason == "AlreadyDecided",
            "An evicted request was not refused at the limit.");
        replay = f.Session.Commit(f.Req(id: cancelledId));
        Check(replay.IsDuplicate && replay.Reason == "CancelledBeforeCommit" && replay.Outcome == CommitOutcome.Discarded,
            "An evicted cancellation was not replayed at the limit.");
        Check(f.Session.Cancel(cancelledId).Reason == "CancelIgnored", "An already-cancelled id was reported as a new limit refusal.");
        Check(f.Target.Inspects == 0 && f.Target.Appends == 0, "Filling the session reached the target.");
        CommitNotice n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Refused && n.Reason == "SessionLimit" && n.NoticeSeconds >= 10 && f.Target.Inspects == 0 && f.Target.Appends == 0 &&
            f.Clipboard.Calls == 0 && !n.View.Available, "A new request past the session limit reached an adapter.");
        NoText(n, "The session limit");
        n = f.Session.Cancel(Guid.NewGuid());
        Check(n.Reason == "SessionLimit" && n.Outcome == CommitOutcome.Refused && n.NoticeSeconds >= 10 &&
            n.Message == CommitMessages.Describe("SessionLimit"), "A cancel past the session limit gave the wrong notice.");
        NoText(n, "Cancellation at the limit");
        f.Session.Shutdown();
        n = f.Session.Cancel(Guid.NewGuid());
        Check(n.Reason == "Shutdown" && n.NoticeSeconds >= 10 && n.Message == CommitMessages.Describe("Shutdown"),
            "Cancellation after shutdown gave the wrong notice.");

        // Retained text is never discarded by the cap, and Copy and Dismiss keep working at the limit.
        var g = new Fix();
        g.Target.Responding = true;
        g.Session.Commit(g.Req());
        for (int i = 1; i < GuardedCommitPolicy.MaxDecidedRequests; i++)
            g.Session.Commit(new CommitRequest(Guid.NewGuid(), g.Origin, 5, Secret, TranscriptStatus.Cancelled, true, false));
        Check(g.Session.View.Available && g.Session.Commit(g.Req("at the limit")).Reason == "SessionLimit" && g.Session.View.Available,
            "The limit discarded or disturbed retained text.");
        Check(g.Session.Copy().Outcome == CommitOutcome.ClipboardCopied && g.Clipboard.Copied.Count == 1 && g.Clipboard.Copied[0] == Secret,
            "Copy did not work at the session limit.");

        var h = new Fix();
        h.Target.Responding = true;
        CommitRequest retained = h.Req();
        h.Session.Commit(retained);
        for (int i = 1; i < GuardedCommitPolicy.MaxDecidedRequests; i++) h.Session.Cancel(Guid.NewGuid());
        Check(h.Session.Commit(h.Req()).Reason == "SessionLimit" && h.Session.View.Available, "Cancel tombstones did not fill the cap.");
        Check(h.Session.Cancel(retained.RequestId).Reason == "RecoveryDismissed" && !h.Session.View.Available && h.Clipboard.Calls == 0,
            "The owning cancellation did not dismiss retained text at the limit.");
    }

    private static void Messages()
    {
        string[] reasons =
        {
            "Sent", "AutoSendOff", "ReviewOnly", "ExistingDraft", "SendRejected", "SendUncertain", "StateChangedBeforeSend", "BusyNotSent", "Shutdown", "DraftChanged",
            "TargetBusy", "InsertFailed", "InsertUncertain", "InsertUnverified", "OriginUnreachable", "RecoveryCopied", "ClipboardFailed", "RecoveryPending",
            "NothingToRecover", "CommitInProgress", "RequestIdConflict", "AlreadyDecided", "EmptyTranscript", "Partial", "Failed", "Cancelled",
            "CancelledBeforeCommit", "OriginMismatch", "RecoveryDismissed", "CancelIgnored", "OriginUnreachableClipboardFailed",
            "ShutdownMayBeInDraft", "ShutdownInserted", "SessionLimit"
        };
        foreach (string reason in reasons)
            Check(CommitMessages.IsKnown(reason) && CommitMessages.Describe(reason).Length > 0 && CommitMessages.Describe(reason).IndexOf(reason, StringComparison.Ordinal) < 0,
                reason + " has no user message.");
        Check(!CommitMessages.IsKnown("Nonsense") && CommitMessages.Describe("Nonsense").Length > 0, "An unknown reason has no fallback message.");

        // Every reason literal the policy can emit must be described, so a new policy reason cannot silently fall back.
        string source = File.ReadAllText(Path.Combine(FindRoot(), "src", "Shared", "GuardedCommitPolicy.cs"));
        var literals = new HashSet<string>();
        foreach (Match m in Regex.Matches(source, "CommitOutcome\\.\\w+,\\s*\"(\\w+)\"")) literals.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(source, "Retain\\(request, text, \"(\\w+)\"")) literals.Add(m.Groups[1].Value);
        Check(literals.Count >= 20, "The policy reason scan found too few reasons: " + literals.Count);
        foreach (string literal in literals) Check(CommitMessages.IsKnown(literal), "The policy reason " + literal + " has no user message.");
    }

    private static void Isolation()
    {
        string text = File.ReadAllText(Path.Combine(FindRoot(), "src", "Shared", "ChatCommitSession.cs"));
        foreach (string forbidden in new[] { "System.Windows", "Microsoft.VisualStudio", "Clipboard.", "Process", "File.", "Console" })
            Check(text.IndexOf(forbidden, StringComparison.Ordinal) < 0, "The recovery model source mentions " + forbidden + ".");
    }

    private static string FindRoot()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "VsCopilotChatVoice.slnx")))
            directory = Path.GetDirectoryName(directory.TrimEnd('\\'));
        return directory ?? throw new InvalidOperationException("Repository root not found.");
    }

    // The retained text is exposed to the recovery window ONLY through RecoveryView.Transcript, so the user can read it before choosing
    // Copy or Dismiss. Notices, reasons, messages and ToString never carry it, and it disappears with the retention.
    private static void KeptTranscriptView()
    {
        var f = new Fix();
        f.Target.Responding = true;
        CommitNotice n = f.Session.Commit(f.Req());
        Check(n.Outcome == CommitOutcome.Recovery && n.View.Available && n.View.Transcript == Secret && f.Session.View.Transcript == Secret,
            "A retained transcript was not offered to the recovery view for display.");
        NoText(n, "A view that carries the transcript for display");
        Check(n.View.Message.IndexOf(Secret, StringComparison.Ordinal) < 0 && n.ToString().IndexOf(Secret, StringComparison.Ordinal) < 0,
            "The displayed transcript leaked into the message or the notice text.");
        CommitNotice copied = f.Session.Copy();
        Check(copied.Outcome == CommitOutcome.ClipboardCopied && f.Session.View.Transcript == null && copied.View.Transcript == null,
            "The transcript stayed in the view after it was copied.");
        f = new Fix();
        f.Target.Responding = true;
        f.Session.Commit(f.Req());
        CommitNotice dismissed = f.Session.Dismiss();
        Check(dismissed.Outcome == CommitOutcome.Discarded && f.Session.View.Transcript == null && dismissed.View.Transcript == null,
            "The transcript stayed in the view after it was dismissed.");
        Check(RecoveryView.Empty.Transcript == null && new RecoveryView(false, Guid.Empty, "", false, Secret).Transcript == null &&
            new RecoveryView(true, Guid.NewGuid(), "m", false, Secret).Transcript == Secret, "RecoveryView.Transcript is not tied to availability.");
        var ok = new Fix();
        Check(ok.Session.Commit(ok.Req()).View.Transcript == null, "A successful insertion exposed a transcript to the recovery view.");
    }

    internal static int Run()
    {
        try
        {
            Success();
            KeptTranscriptView();
            Retention();
            CopyAndDismiss();
            Cancellation();
            Unreachable();
            Ownership();
            Shutdown();
            ReplayAfterRelease();
            SendOutcomes();
            Statuses();
            ShutdownMessages();
            AdapterShutdown();
            ReentrantRecoveryCopy();
            Eviction();
            ThreadGuard();
            SessionLimit();
            Messages();
            Isolation();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex.Message);
            return 1;
        }
        Console.WriteLine("PASS: input recovery model, " + assertions + " assertions (fake adapters only; no UI, clipboard, send or microphone)");
        return 0;
    }
}
