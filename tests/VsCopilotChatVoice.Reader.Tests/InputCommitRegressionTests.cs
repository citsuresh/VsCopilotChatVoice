using System;
using System.Collections.Generic;
using System.IO;
using VsCopilotChatVoice.Gestures;

// Exercises the guarded commit/recovery policy with fake target and clipboard adapters only.
// No VS input, clipboard, native setter, external insertion helper, send or microphone is used.
internal static class InputCommitRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private sealed class FakeTarget : ICommitTarget
    {
        internal bool Reachable = true, Trusted = true, Responding, HasText;
        internal CommitOrigin StateOrigin;
        internal long Revision = 5;
        internal DraftInsertStatus InsertStatus = DraftInsertStatus.Inserted;
        internal bool InsertMutationAttempted;
        internal bool InsertThrows, InsertNull, VerifyThrows, SendThrows;
        internal bool? Verify = true;
        internal SendStatus Send = SendStatus.Accepted;
        internal int InspectThrowsFrom = int.MaxValue;
        internal Action AfterInsert = () => { };
        internal int Inspects, Appends, Verifies, Sends;
        internal readonly List<string> Inserted = new List<string>();
        internal readonly List<long> Expected = new List<long>();

        public CommitTargetState Inspect(CommitOrigin origin)
        {
            Inspects++;
            if (Inspects >= InspectThrowsFrom) throw new InvalidOperationException("Synthetic inspect failure.");
            return new CommitTargetState(Reachable, StateOrigin, Trusted, Responding, Revision, HasText);
        }

        public DraftInsertResult AppendText(CommitOrigin origin, long expectedRevision, string text)
        {
            Appends++;
            Expected.Add(expectedRevision);
            if (InsertThrows) throw new InvalidOperationException("Synthetic insert failure.");
            if (InsertNull) return null;
            if (InsertStatus != DraftInsertStatus.Inserted) return new DraftInsertResult(InsertStatus, mutationAttempted: InsertMutationAttempted);
            Inserted.Add(text);
            Revision++;
            HasText = true;
            long produced = Revision;
            AfterInsert();
            return new DraftInsertResult(DraftInsertStatus.Inserted, produced);
        }

        public bool? VerifyAppended(CommitOrigin origin, string text)
        {
            Verifies++;
            if (VerifyThrows) throw new InvalidOperationException("Synthetic verify failure.");
            return Verify;
        }

        SendStatus ICommitTarget.Send(CommitOrigin origin)
        {
            Sends++;
            if (SendThrows) throw new InvalidOperationException("Synthetic send failure.");
            return Send;
        }
    }

    private sealed class FakeClipboard : ICommitClipboard
    {
        internal bool Works = true, Throws;
        internal int Calls;
        internal readonly List<string> Copied = new List<string>();

        public bool TrySetText(string text)
        {
            Calls++;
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
        internal readonly GuardedCommitPolicy Policy;

        internal Fix()
        {
            Target.StateOrigin = Origin;
            Policy = new GuardedCommitPolicy(Target, Clipboard);
        }

        internal CommitRequest Req(string text = "hello world", long revision = 5, bool autoSend = true, bool reviewOnly = false,
            TranscriptStatus status = TranscriptStatus.Completed, Guid? id = null, CommitOrigin origin = null) =>
            new CommitRequest(id ?? Guid.NewGuid(), origin ?? Origin, revision, text, status, autoSend, reviewOnly);

        internal int Calls => Target.Inspects + Target.Appends + Target.Verifies + Target.Sends + Clipboard.Calls;
    }

    private static void Happy()
    {
        var f = new Fix();
        CommitDecision d = f.Policy.Commit(f.Req("  exact text, untrimmed.  "));
        Check(d.Outcome == CommitOutcome.InsertedAndSent && d.Reason == "Sent" && d.NoticeSeconds == 0 && d.TextInDraft,
            "Empty draft with auto-send did not insert and send once.");
        Check(f.Target.Appends == 1 && f.Target.Sends == 1 && f.Target.Verifies == 1, "Insert/verify/send were not each called once.");
        Check(f.Target.Inserted[0] == "  exact text, untrimmed.  ", "The transcript was altered on insertion.");
        Check(f.Target.Expected[0] == 5, "Insertion was not bound to the snapshotted draft revision.");
        Check(f.Clipboard.Calls == 0 && !d.HasRecovery && !f.Policy.HasRecovery, "A successful commit touched the clipboard or retained text.");

        f = new Fix();
        f.Target.HasText = true;
        d = f.Policy.Commit(f.Req());
        Check(d.Outcome == CommitOutcome.Inserted && d.Reason == "ExistingDraft" && f.Target.Sends == 0 && f.Target.Appends == 1,
            "An existing draft was auto-sent.");

        f = new Fix();
        d = f.Policy.Commit(f.Req(reviewOnly: true));
        Check(d.Outcome == CommitOutcome.Inserted && d.Reason == "ReviewOnly" && f.Target.Sends == 0, "Review-only intent was sent.");
        f = new Fix();
        d = f.Policy.Commit(f.Req(autoSend: false));
        Check(d.Outcome == CommitOutcome.Inserted && d.Reason == "AutoSendOff" && f.Target.Sends == 0, "Auto-send off was sent.");
    }

    private static void Ineligible()
    {
        foreach (TranscriptStatus status in new[] { TranscriptStatus.Partial, TranscriptStatus.Failed, TranscriptStatus.Cancelled })
        {
            var f = new Fix();
            CommitDecision d = f.Policy.Commit(f.Req(status: status));
            Check(d.Outcome == CommitOutcome.Discarded && d.Reason == status.ToString() && !d.TextInDraft && f.Calls == 0 && !f.Policy.HasRecovery,
                status + " transcript reached an adapter or was retained.");
            Check(d.NoticeSeconds == (status == TranscriptStatus.Cancelled ? 3 : 10), status + " notice duration is wrong.");
        }

        foreach (string text in new string[] { null, "", "   \r\n\t" })
        {
            var f = new Fix();
            CommitDecision d = f.Policy.Commit(f.Req(text));
            Check(d.Outcome == CommitOutcome.Refused && d.Reason == "EmptyTranscript" && f.Calls == 0 && !f.Policy.HasRecovery,
                "An empty transcript reached an adapter or was retained.");
        }

        Check(GuardedCommitPolicy.ErrorNoticeSeconds >= 10 && GuardedCommitPolicy.CancelNoticeSeconds == 3, "Notice constants changed.");
    }

    private static void Recoveries()
    {
        var f = new Fix();
        f.Target.Revision = 6;
        CommitDecision d = f.Policy.Commit(f.Req(revision: 5, text: "keep me"));
        Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "DraftChanged" && d.HasRecovery && d.NoticeSeconds >= 10,
            "A changed draft was not routed to recovery.");
        Check(f.Target.Appends == 0 && f.Target.Sends == 0 && f.Clipboard.Calls == 0, "A changed draft was overwritten, sent or auto-copied.");
        CommitDecision rec = f.Policy.RecoverToClipboard();
        Check(rec.Outcome == CommitOutcome.ClipboardCopied && rec.Reason == "RecoveryCopied" && rec.NoticeSeconds >= 10 &&
            f.Clipboard.Copied.Count == 1 && f.Clipboard.Copied[0] == "keep me" && !f.Policy.HasRecovery, "Explicit recovery did not copy the exact text.");
        Check(f.Policy.RecoverToClipboard().Reason == "NothingToRecover", "Recovery was offered twice.");

        f = new Fix();
        f.Target.Responding = true;
        d = f.Policy.Commit(f.Req());
        Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "TargetBusy" && f.Target.Appends == 0 && f.Target.Sends == 0,
            "A responding chat was inserted into or sent.");

        // The busy allowance covers the draft append only: a responding chat is inserted into without Send, and even a request that
        // asks for auto-send is refused at the pre-send check, so a busy chat can never be sent to.
        f = new Fix();
        f.Target.Responding = true;
        d = f.Policy.Commit(new CommitRequest(Guid.NewGuid(), f.Origin, 5, "hello world", TranscriptStatus.Completed, false, true, allowBusyInsert: true));
        Check(d.Outcome == CommitOutcome.Inserted && f.Target.Appends == 1 && f.Target.Sends == 0 && !d.HasRecovery,
            "A responding chat refused a draft-only insertion with the busy allowance.");
        f = new Fix();
        f.Target.Responding = true;
        d = f.Policy.Commit(new CommitRequest(Guid.NewGuid(), f.Origin, 5, "hello world", TranscriptStatus.Completed, true, false, allowBusyInsert: true));
        Check(d.Outcome == CommitOutcome.Inserted && d.Reason == "BusyNotSent" && d.NoticeSeconds == 0 && f.Target.Appends == 1 && f.Target.Sends == 0,
            "The busy allowance let a send reach a responding chat, or reported it as an error.");
        // A chat that starts working only after the insertion is the same normal case; an untrusted or recreated chat is still an error.
        foreach (var change in new (string Name, Action<FakeTarget> Mutate, string Reason, bool Quiet)[]
        {
            ("busy after insert", t => t.Responding = true, "BusyNotSent", true),
            ("untrusted after insert", t => t.Trusted = false, "StateChangedBeforeSend", false),
            ("edited after insert", t => t.Revision += 3, "StateChangedBeforeSend", false)
        })
        {
            f = new Fix();
            f.Target.AfterInsert = () => change.Mutate(f.Target);
            d = f.Policy.Commit(new CommitRequest(Guid.NewGuid(), f.Origin, 5, "hello world", TranscriptStatus.Completed, true, false, allowBusyInsert: true));
            Check(d.Outcome == CommitOutcome.Inserted && d.Reason == change.Reason && (d.NoticeSeconds == 0) == change.Quiet && f.Target.Sends == 0,
                "Busy allowance changed the pre-send state handling: " + change.Name);
        }

        var statuses = new[]
        {
            Tuple.Create(DraftInsertStatus.RevisionMismatch, "DraftChanged"),
            Tuple.Create(DraftInsertStatus.Busy, "TargetBusy"),
            Tuple.Create(DraftInsertStatus.Failed, "InsertFailed")
        };
        foreach (var status in statuses)
        {
            f = new Fix();
            f.Target.InsertStatus = status.Item1;
            d = f.Policy.Commit(f.Req());
            Check(d.Outcome == CommitOutcome.Recovery && d.Reason == status.Item2 && d.HasRecovery && f.Target.Sends == 0 &&
                f.Target.Verifies == 0 && f.Clipboard.Calls == 0, "Insert " + status.Item1 + " was not a recovery without send.");
        }

        f = new Fix();
        f.Target.InsertStatus = DraftInsertStatus.Failed;
        f.Target.InsertMutationAttempted = true;
        d = f.Policy.Commit(f.Req());
        Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "InsertUncertain" && d.TextMayBeInDraft &&
            f.Target.Appends == 1, "A failed append after mutation was treated as safe to retry.");

        f = new Fix();
        f.Target.InsertThrows = true;
        d = f.Policy.Commit(f.Req());
        Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "InsertUncertain" && f.Target.Sends == 0 && f.Target.Appends == 1 && d.HasRecovery,
            "A thrown insert was retried, sent or lost.");
        f = new Fix();
        f.Target.InsertNull = true;
        d = f.Policy.Commit(f.Req());
        Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "InsertUncertain" && f.Target.Sends == 0, "A null insert result was trusted.");

        foreach (int mode in new[] { 0, 1, 2 })
        {
            f = new Fix();
            if (mode == 0) f.Target.Verify = false;
            if (mode == 1) f.Target.Verify = null;
            if (mode == 2) f.Target.VerifyThrows = true;
            d = f.Policy.Commit(f.Req());
            Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "InsertUnverified" && f.Target.Sends == 0 && f.Target.Appends == 1 && d.HasRecovery,
                "Unverified insertion (" + mode + ") reached Send or lost the text.");
        }
    }

    private static void BeforeSend()
    {
        var mutations = new Dictionary<string, Action<FakeTarget>>
        {
            { "draft edited", t => t.Revision += 3 },
            { "chat responding", t => t.Responding = true },
            { "chat gone", t => t.Reachable = false },
            { "untrusted", t => t.Trusted = false },
            { "recreated", t => t.StateOrigin = new CommitOrigin(Guid.NewGuid(), "client-1", Guid.NewGuid()) }
        };
        foreach (var pair in mutations)
        {
            var f = new Fix();
            Action<FakeTarget> mutate = pair.Value;
            f.Target.AfterInsert = () => mutate(f.Target);
            CommitDecision d = f.Policy.Commit(f.Req());
            Check(d.Outcome == CommitOutcome.Inserted && d.Reason == "StateChangedBeforeSend" && d.NoticeSeconds >= 10 &&
                f.Target.Sends == 0 && !d.HasRecovery && f.Clipboard.Calls == 0, "State change (" + pair.Key + ") before send did not suppress Send.");
        }

        var g = new Fix();
        g.Target.InspectThrowsFrom = 2;
        CommitDecision thrown = g.Policy.Commit(g.Req());
        Check(thrown.Reason == "StateChangedBeforeSend" && g.Target.Sends == 0, "A failing pre-send inspection still sent.");

        foreach (var pair in new[]
        {
            Tuple.Create(SendStatus.Rejected, CommitOutcome.Inserted, "SendRejected"),
            Tuple.Create(SendStatus.Uncertain, CommitOutcome.SendUncertain, "SendUncertain")
        })
        {
            var f = new Fix();
            f.Target.Send = pair.Item1;
            CommitDecision d = f.Policy.Commit(f.Req());
            Check(d.Outcome == pair.Item2 && d.Reason == pair.Item3 && d.NoticeSeconds >= 10 && f.Target.Sends == 1 && d.TextInDraft == true && !d.HasRecovery,
                "Send " + pair.Item1 + " was mishandled.");
            f.Policy.Commit(f.Req(id: d.RequestId));
            Check(f.Target.Sends == 1 && f.Target.Appends == 1, "A replay of an uncertain or rejected send re-sent.");
        }

        var h = new Fix();
        h.Target.SendThrows = true;
        CommitDecision threw = h.Policy.Commit(h.Req());
        Check(threw.Outcome == CommitOutcome.SendUncertain && h.Target.Sends == 1 && !h.Policy.HasRecovery, "A thrown send was not uncertain and single.");
    }

    private static void Unreachables()
    {
        var variants = new Dictionary<string, Action<Fix>>
        {
            { "gone", f => f.Target.Reachable = false },
            { "untrusted", f => f.Target.Trusted = false },
            { "other epoch", f => f.Target.StateOrigin = new CommitOrigin(f.Origin.SessionId, f.Origin.ClientId, Guid.NewGuid()) },
            { "other session", f => f.Target.StateOrigin = new CommitOrigin(Guid.NewGuid(), f.Origin.ClientId, f.Origin.Epoch) },
            { "other client", f => f.Target.StateOrigin = new CommitOrigin(f.Origin.SessionId, "client-2", f.Origin.Epoch) },
            { "no origin", f => f.Target.StateOrigin = null },
            { "inspect throws", f => f.Target.InspectThrowsFrom = 1 }
        };
        foreach (var pair in variants)
        {
            var f = new Fix();
            pair.Value(f);
            CommitDecision d = f.Policy.Commit(f.Req(text: "to clipboard"));
            Check(d.Outcome == CommitOutcome.ClipboardCopied && d.Reason == "OriginUnreachable" && d.NoticeSeconds >= 10 && !d.HasRecovery,
                "Unreachable origin (" + pair.Key + ") was not a confirmed clipboard copy.");
            Check(f.Target.Appends == 0 && f.Target.Sends == 0 && f.Clipboard.Copied.Count == 1 && f.Clipboard.Copied[0] == "to clipboard",
                "Unreachable origin (" + pair.Key + ") was redirected or copied the wrong text.");
        }

        var late = new Fix();
        late.Target.InsertStatus = DraftInsertStatus.Unreachable;
        CommitDecision lateDecision = late.Policy.Commit(late.Req(text: "late"));
        Check(lateDecision.Outcome == CommitOutcome.ClipboardCopied && late.Clipboard.Copied.Count == 1 && late.Target.Sends == 0,
            "An origin lost during insertion did not fall back to the clipboard.");

        foreach (bool throws in new[] { false, true })
        {
            var f = new Fix();
            f.Target.Reachable = false;
            f.Clipboard.Works = false;
            f.Clipboard.Throws = throws;
            CommitDecision d = f.Policy.Commit(f.Req(text: "retained"));
            Check(d.Outcome == CommitOutcome.ClipboardFailed && d.Reason == "ClipboardFailed" && d.HasRecovery && d.NoticeSeconds >= 10 &&
                f.Policy.HasRecovery && f.Target.Appends == 0, "A clipboard failure was reported as success or lost the text.");
            CommitDecision again = f.Policy.RecoverToClipboard();
            Check(again.Outcome == CommitOutcome.ClipboardFailed && f.Policy.HasRecovery, "A failed recovery copy dropped the text.");
            f.Clipboard.Works = true;
            f.Clipboard.Throws = false;
            CommitDecision ok = f.Policy.RecoverToClipboard();
            Check(ok.Outcome == CommitOutcome.ClipboardCopied && f.Clipboard.Copied.Count == 1 && f.Clipboard.Copied[0] == "retained" &&
                !f.Policy.HasRecovery, "Recovery after clipboard contention did not copy the exact text once.");
        }
    }

    private static void Retention()
    {
        var f = new Fix();
        f.Target.Revision = 9;
        CommitDecision first = f.Policy.Commit(f.Req(text: "first", revision: 5));
        Check(first.Reason == "DraftChanged" && f.Policy.HasRecovery, "Fixture did not retain the first transcript.");
        int calls = f.Calls;
        CommitDecision second = f.Policy.Commit(f.Req(text: "second", revision: 9));
        Check(second.Outcome == CommitOutcome.Refused && second.Reason == "RecoveryPending" && f.Calls == calls,
            "A pending recovery was overwritten or bypassed.");
        Check(f.Policy.ClearRecovery() && !f.Policy.HasRecovery && !f.Policy.ClearRecovery(), "Explicit clearing did not drop the retained text once.");
        Check(f.Policy.RecoverToClipboard().Reason == "NothingToRecover" && f.Clipboard.Copied.Count == 0, "Cleared text was still recoverable.");
        CommitDecision third = f.Policy.Commit(f.Req(text: "third", revision: 9, autoSend: false));
        Check(third.Outcome == CommitOutcome.Inserted && f.Target.Inserted[0] == "third", "Commit did not resume after explicit clearing.");

        var g = new Fix();
        g.Target.Revision = 9;
        g.Policy.Commit(g.Req(text: "secret"));
        g.Policy.Shutdown();
        Check(!g.Policy.HasRecovery && g.Policy.RecoverToClipboard().Reason == "NothingToRecover" && g.Clipboard.Copied.Count == 0,
            "Shutdown kept recoverable text.");
        CommitDecision after = g.Policy.Commit(g.Req(revision: 9));
        Check(after.Outcome == CommitOutcome.Refused && after.Reason == "Shutdown" && g.Target.Appends == 0, "Commit ran after shutdown.");
    }

    private static void Deduplication()
    {
        var f = new Fix();
        CommitRequest request = f.Req(text: "once");
        CommitDecision d = f.Policy.Commit(request);
        CommitDecision again = f.Policy.Commit(request);
        Check(!d.IsDuplicate && again.IsDuplicate && again.Outcome == d.Outcome && again.Reason == d.Reason &&
            f.Target.Appends == 1 && f.Target.Sends == 1 && f.Target.Inspects == 2, "A duplicate result inserted or sent twice.");

        CommitDecision conflict = f.Policy.Commit(f.Req(text: "different", id: request.RequestId));
        Check(conflict.Outcome == CommitOutcome.Refused && conflict.Reason == "RequestIdConflict" && f.Target.Appends == 1,
            "A conflicting reuse of a request id was accepted.");
        conflict = f.Policy.Commit(f.Req(text: "once", id: request.RequestId, origin: new CommitOrigin(Guid.NewGuid(), "client-9", Guid.NewGuid())));
        Check(conflict.Reason == "RequestIdConflict" && f.Target.Appends == 1, "Reuse against another origin was accepted.");
        Check(f.Policy.Commit(f.Req(text: "once", id: request.RequestId, revision: 6)).Reason == "RequestIdConflict", "Reuse with another revision was accepted.");

        var g = new Fix();
        g.Target.Revision = 8;
        CommitRequest held = g.Req(text: "held", revision: 5);
        CommitDecision retained = g.Policy.Commit(held);
        g.Policy.RecoverToClipboard();
        int calls = g.Calls;
        CommitDecision replay = g.Policy.Commit(held);
        Check(replay.IsDuplicate && replay.Outcome == CommitOutcome.Recovery && !replay.HasRecovery && g.Calls == calls && g.Target.Appends == 0 &&
            retained.Reason == "DraftChanged", "A replayed recovered result was inserted or recovered again.");

        var h = new Fix();
        Guid cancelled = Guid.NewGuid();
        Check(h.Policy.Cancel(cancelled), "A pending request could not be cancelled.");
        CommitDecision late = h.Policy.Commit(h.Req(id: cancelled));
        Check(late.Outcome == CommitOutcome.Discarded && late.Reason == "CancelledBeforeCommit" && late.NoticeSeconds == 3 && h.Calls == 0,
            "A result arriving after cancellation was committed.");
        Check(h.Policy.Commit(h.Req(id: cancelled, text: "other")).Outcome == CommitOutcome.Discarded && h.Calls == 0,
            "A later result with a cancelled id was committed.");
        CommitRequest done = h.Req();
        h.Policy.Commit(done);
        Check(!h.Policy.Cancel(done.RequestId) && h.Target.Appends == 1, "A committed request was cancelled or re-run.");

        var j = new Fix();
        CommitRequest oldest = j.Req(text: "oldest", autoSend: false);
        j.Policy.Commit(oldest);
        for (int i = 0; i < 70; i++) j.Policy.Commit(j.Req(text: "n" + i, revision: j.Target.Revision, autoSend: false));
        CommitRequest last = j.Req(text: "last", revision: j.Target.Revision, autoSend: false);
        j.Policy.Commit(last);
        int appends = j.Target.Appends;
        Check(j.Policy.Commit(last).IsDuplicate && j.Target.Appends == appends, "Recent requests were not remembered across the bounded window.");
        CommitDecision evicted = j.Policy.Commit(oldest);
        Check(!evicted.IsDuplicate && evicted.Outcome == CommitOutcome.Refused && evicted.Reason == "AlreadyDecided" && !evicted.HasRecovery &&
            j.Target.Appends == appends && !j.Policy.HasRecovery, "An evicted decided request ran again or was retained for recovery.");
    }

    private static void Hardening()
    {
        // Cancel arriving from inside the adapter cannot undo an in-flight commit and is not reported as success.
        var f = new Fix();
        CommitRequest request = f.Req();
        bool? cancelled = null;
        CommitDecision nested = null;
        f.Target.AfterInsert = () =>
        {
            cancelled = f.Policy.Cancel(request.RequestId);
            nested = f.Policy.Commit(f.Req(id: request.RequestId));
        };
        CommitDecision d = f.Policy.Commit(request);
        Check(cancelled == false && d.Outcome == CommitOutcome.InsertedAndSent && f.Target.Appends == 1 && f.Target.Sends == 1,
            "A re-entrant cancel was reported as success for an in-flight commit.");
        Check(nested != null && nested.Outcome == CommitOutcome.Refused && nested.Reason == "CommitInProgress" && f.Target.Appends == 1,
            "A re-entrant commit ran while one was in flight.");
        Check(f.Policy.Commit(request).IsDuplicate && f.Target.Appends == 1 && f.Target.Sends == 1, "The in-flight request was not recorded once finished.");
        Check(!f.Policy.Cancel(request.RequestId), "A finished request could be cancelled.");

        // A different request is refused (not run) while one is in flight, and works afterwards.
        f = new Fix();
        CommitDecision other = null;
        f.Target.AfterInsert = () => other = f.Policy.Commit(f.Req(text: "second", revision: f.Target.Revision));
        f.Policy.Commit(f.Req(autoSend: false));
        Check(other != null && other.Reason == "CommitInProgress" && f.Target.Appends == 1, "A concurrent different request ran.");
        f.Target.AfterInsert = () => { };
        Check(f.Policy.Commit(f.Req(text: "third", revision: f.Target.Revision, autoSend: false)).Outcome == CommitOutcome.Inserted &&
            f.Target.Appends == 2, "The in-flight guard was not released.");

        // Shutdown during a commit: nothing is retained, recoverable, sent or remembered afterwards.
        f = new Fix();
        f.Target.Verify = false;
        f.Target.AfterInsert = () => f.Policy.Shutdown();
        d = f.Policy.Commit(f.Req(text: "secret"));
        Check(d.Outcome == CommitOutcome.Refused && d.Reason == "Shutdown" && !f.Policy.HasRecovery && f.Target.Sends == 0,
            "Shutdown during an unverified insert retained text.");
        Check(d.TextMayBeInDraft && !d.TextInDraft, "Shutdown during an unverified insert hid a possible insert.");

        f = new Fix();
        f.Target.Verify = null;
        f.Target.AfterInsert = () => f.Policy.Shutdown();
        d = f.Policy.Commit(f.Req(text: "secret"));
        Check(d.Outcome == CommitOutcome.Refused && d.Reason == "Shutdown" && d.TextMayBeInDraft && !f.Policy.HasRecovery && f.Target.Sends == 0,
            "Shutdown during an uncertain insert hid a possible insert.");

        f = new Fix();
        f.Policy.Shutdown();
        d = f.Policy.Commit(f.Req(text: "secret"));
        Check(d.Reason == "Shutdown" && !d.TextMayBeInDraft && f.Target.Appends == 0, "A shutdown refusal without an insert claimed a possible insert.");
        Check(f.Policy.RecoverToClipboard().Reason == "NothingToRecover" && f.Clipboard.Copied.Count == 0, "Text was recoverable after shutdown.");

        f = new Fix();
        f.Target.AfterInsert = () => f.Policy.Shutdown();
        d = f.Policy.Commit(f.Req());
        Check(d.Outcome == CommitOutcome.Inserted && d.Reason == "Shutdown" && f.Target.Sends == 0 && !f.Policy.HasRecovery, "Shutdown during a commit still sent.");

        f = new Fix();
        f.Target.Reachable = false;
        f.Target.InspectThrowsFrom = 1;
        f.Clipboard.Works = false;
        f.Policy.Shutdown();
        Check(f.Policy.Commit(f.Req()).Reason == "Shutdown" && f.Clipboard.Calls == 0 && !f.Policy.Cancel(Guid.NewGuid()), "Shutdown policy accepted work.");

        // Tombstones and decided ids survive eviction from the bounded window.
        f = new Fix();
        Guid early = Guid.NewGuid();
        Check(f.Policy.Cancel(early), "Fixture cancel failed.");
        for (int i = 0; i < 70; i++) Check(f.Policy.Cancel(Guid.NewGuid()), "Fixture cancel failed.");
        CommitDecision late = f.Policy.Commit(f.Req(id: early));
        Check(late.Outcome == CommitOutcome.Discarded && late.Reason == "CancelledBeforeCommit" && late.NoticeSeconds == 3 && f.Calls == 0,
            "An evicted cancellation tombstone let the late result commit.");
        f = new Fix();
        CommitRequest sent = f.Req();
        f.Policy.Commit(sent);
        for (int i = 0; i < 70; i++) f.Policy.Commit(f.Req(text: "x" + i, revision: f.Target.Revision, autoSend: false));
        Check(!f.Policy.Cancel(sent.RequestId), "An evicted committed request reported a successful cancel.");

        // Cancel never clears retained text, and a duplicate reports recovery only for its own request.
        f = new Fix();
        f.Target.Revision = 9;
        CommitRequest held = f.Req(text: "held", revision: 5);
        f.Policy.Commit(held);
        Check(!f.Policy.Cancel(held.RequestId) && f.Policy.HasRecovery, "Cancel dropped or accepted a retained request.");
        Check(f.Policy.Commit(held).HasRecovery, "The owning request's duplicate did not report its recovery.");
        f.Policy.ClearRecovery();
        f = new Fix();
        CommitRequest unrelated = f.Req(autoSend: false);
        f.Policy.Commit(unrelated);
        f.Target.Revision = 0;
        f.Policy.Commit(f.Req(text: "stuck", revision: 5));
        Check(f.Policy.HasRecovery && !f.Policy.Commit(unrelated).HasRecovery, "A duplicate reported another request's recovery.");

        // Recovery is policy-wide: another origin is refused rather than recovered or overwritten.
        f = new Fix();
        f.Target.Revision = 9;
        f.Policy.Commit(f.Req(text: "mine", revision: 5));
        CommitOrigin elsewhere = new CommitOrigin(Guid.NewGuid(), "client-2", Guid.NewGuid());
        CommitDecision foreign = f.Policy.Commit(f.Req(origin: elsewhere));
        Check(foreign.Reason == "RecoveryPending" && f.Target.Appends == 0 && f.Clipboard.Calls == 0, "A pending recovery was bypassed by another origin.");

        // Uncertain or unverified inserts flag that the text may already be in the draft.
        f = new Fix();
        f.Target.InsertThrows = true;
        d = f.Policy.Commit(f.Req());
        Check(d.TextMayBeInDraft && !d.TextInDraft && d.AsDuplicate(true).TextMayBeInDraft, "An uncertain insert did not flag possible draft text.");
        f = new Fix();
        f.Target.Verify = null;
        Check(f.Policy.Commit(f.Req()).TextMayBeInDraft, "An unverified insert did not flag possible draft text.");
        f = new Fix();
        f.Target.Responding = true;
        Check(!f.Policy.Commit(f.Req()).TextMayBeInDraft, "A refused insert flagged draft text.");
    }

    private static void Privacy()
    {
        bool controlRefused = false;
        try { new CommitOrigin(Guid.NewGuid(), "cli\u0001ent", Guid.NewGuid()); } catch (ArgumentException) { controlRefused = true; }
        Check(controlRefused, "An origin with a control character in the client id was accepted.");

        var f = new Fix();
        f.Target.Revision = 9;
        CommitDecision d = f.Policy.Commit(f.Req(text: "my private sentence", revision: 5));
        Check(d.ToString().IndexOf("private", StringComparison.OrdinalIgnoreCase) < 0 && d.Reason.IndexOf("private", StringComparison.OrdinalIgnoreCase) < 0,
            "A decision exposed transcript text.");
        foreach (var property in typeof(CommitDecision).GetProperties(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.Public))
        {
            Check(property.PropertyType != typeof(CommitRequest) && !(property.Name.IndexOf("Text", StringComparison.Ordinal) >= 0 && property.PropertyType == typeof(string)),
                "CommitDecision exposes a text-bearing member: " + property.Name);
        }

        bool refused = false;
        try { new CommitOrigin(Guid.Empty, "c", Guid.NewGuid()); } catch (ArgumentException) { refused = true; }
        Check(refused, "An origin without a session was accepted.");
        refused = false;
        try { new CommitOrigin(Guid.NewGuid(), " ", Guid.NewGuid()); } catch (ArgumentException) { refused = true; }
        Check(refused, "An origin without a client was accepted.");
        refused = false;
        try { new CommitRequest(Guid.Empty, f.Origin, 0, "x", TranscriptStatus.Completed, true, false); } catch (ArgumentException) { refused = true; }
        Check(refused, "A request without an identity was accepted.");
        refused = false;
        try { new CommitRequest(Guid.NewGuid(), f.Origin, -1, "x", TranscriptStatus.Completed, true, false); } catch (ArgumentOutOfRangeException) { refused = true; }
        Check(refused, "A negative draft revision was accepted.");
    }

    private static string FindRoot()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "VsCopilotChatVoice.slnx")))
            directory = Path.GetDirectoryName(directory.TrimEnd('\\'));
        if (directory == null) throw new InvalidOperationException("Repository root was not found.");
        return directory;
    }

    private static void Isolation()
    {
        string text = File.ReadAllText(Path.Combine(FindRoot(), "src", "Shared", "GuardedCommitPolicy.cs"));
        foreach (string forbidden in new[]
        {
            "System.Windows", "Clipboard.", "SendKeys", "UIAutomation", "NAudio", "VsCopilotChatVoice.Capture",
            "Insert-ChatDraft", "System.Diagnostics", "System.IO", "Console."
        })
            Check(text.IndexOf(forbidden, StringComparison.Ordinal) < 0, "The commit policy reaches an effect API: " + forbidden);
    }

    internal static int Run()
    {
        try
        {
            Happy(); Ineligible(); Recoveries(); BeforeSend(); Unreachables(); Retention(); Deduplication(); Hardening(); Privacy(); Isolation();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error);
            return 1;
        }
        Console.WriteLine("PASS: input commit policy, " + assertions + " assertions (fake adapters only; no clipboard, input, send or microphone)");
        return 0;
    }
}
