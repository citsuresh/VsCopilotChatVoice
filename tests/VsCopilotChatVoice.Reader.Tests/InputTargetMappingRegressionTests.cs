using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.Gestures;

// Exercises the pure BridgeTarget -> CommitOrigin/CommitTargetState mapping and its fail-closed rules against
// synthetic metadata only. No pipe, VS API, draft text, clipboard, native setter, helper, send or microphone is used.
internal static class InputTargetMappingRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static BridgeTarget Target(Guid? session = null, string client = "client-1", Guid? epoch = null, long revision = 5,
        string status = "Observed", bool? trusted = true, bool? responding = false, bool readOnly = false, bool transcript = false) =>
        new BridgeTarget
        {
            SessionId = session ?? Guid.NewGuid(), ClientId = client, Epoch = epoch ?? Guid.NewGuid(), Revision = revision,
            Status = status, Trusted = trusted, Responding = responding, ReadOnly = readOnly, Transcript = transcript
        };

    private static CommitOrigin OriginOf(BridgeTarget t) => new CommitOrigin(t.SessionId, t.ClientId, t.Epoch);

    private static void Origins()
    {
        BridgeTarget t = Target();
        CommitOrigin o = BridgeCommitMapper.TryOrigin(t);
        Check(o != null && o.SessionId == t.SessionId && o.Epoch == t.Epoch && o.ClientId == t.ClientId, "A valid target did not map to its origin.");
        Check(BridgeCommitMapper.TryOrigin(null) == null, "A null target mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(session: Guid.Empty)) == null, "An empty session mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(epoch: Guid.Empty)) == null, "An empty epoch mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(client: " ")) == null, "A blank client mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(client: "bad\nclient")) == null, "A control-character client mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(client: new string('c', 257))) == null, "An oversized client mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(revision: -1)) == null, "A negative revision mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(status: "Other")) == null, "An unknown status mapped to an origin.");
        Check(BridgeCommitMapper.TryOrigin(Target(status: "Invalidated")) != null, "An invalidated but well-formed target lost its identity.");
    }

    private static void States()
    {
        BridgeTarget t = Target(revision: 7);
        CommitOrigin o = OriginOf(t);
        CommitTargetState s = BridgeCommitMapper.ToState(t, o, DraftTextKnowledge.Empty);
        Check(s.Reachable && s.Trusted && !s.Responding && s.DraftRevision == 7 && !s.DraftHasText && o.Equals(s.Origin),
            "An observed, trusted, idle chat with an empty draft did not map straight through.");
        Check(BridgeCommitMapper.ToState(t, o, DraftTextKnowledge.HasText).DraftHasText, "A known non-empty draft was reported empty.");
        Check(BridgeCommitMapper.ToState(t, o).DraftHasText, "Unknown draft emptiness was reported as empty.");
        Check(BridgeCommitMapper.ToState(t, o, DraftTextKnowledge.Unknown).DraftRevision == 7, "The revision was not carried through unchanged.");

        BridgeTarget unknownTrust = Target(trusted: null);
        s = BridgeCommitMapper.ToState(unknownTrust, OriginOf(unknownTrust), DraftTextKnowledge.Empty);
        Check(s.Reachable && !s.Trusted, "Unknown trust was not treated as untrusted.");
        BridgeTarget untrusted = Target(trusted: false);
        Check(!BridgeCommitMapper.ToState(untrusted, OriginOf(untrusted)).Trusted, "An untrusted chat was reported trusted.");
        BridgeTarget unknownBusy = Target(responding: null);
        Check(BridgeCommitMapper.ToState(unknownBusy, OriginOf(unknownBusy)).Responding, "Unknown responding state was treated as idle.");
        BridgeTarget busy = Target(responding: true);
        Check(BridgeCommitMapper.ToState(busy, OriginOf(busy)).Responding, "A responding chat was reported idle.");

        foreach (BridgeTarget bad in new[]
        {
            Target(status: "Invalidated"), Target(readOnly: true), Target(transcript: true), Target(revision: -1), Target(status: "Other"),
            Target(client: "bad\tclient")
        })
        {
            s = BridgeCommitMapper.ToState(bad, new CommitOrigin(bad.SessionId, "client-1", bad.Epoch), DraftTextKnowledge.Empty);
            Check(!s.Reachable && s.Origin == null && !s.Trusted && s.Responding && s.DraftHasText,
                "An unusable target did not map to the unreachable state.");
        }
        s = BridgeCommitMapper.ToState(null, o, DraftTextKnowledge.Empty);
        Check(!s.Reachable && s.Origin == null && s.DraftHasText, "A missing target did not map to the unreachable state.");

        BridgeTarget other = Target(session: t.SessionId, client: t.ClientId);
        Check(!BridgeCommitMapper.ToState(other, o).Reachable, "A replaced epoch was treated as the same origin.");
        Check(!BridgeCommitMapper.ToState(Target(session: Guid.NewGuid(), client: t.ClientId, epoch: t.Epoch), o).Reachable, "A different session matched the origin.");
        Check(!BridgeCommitMapper.ToState(Target(session: t.SessionId, client: "CLIENT-1", epoch: t.Epoch), new CommitOrigin(t.SessionId, "client-1", t.Epoch)).Reachable,
            "A client identity compared case-insensitively.");
        Check(!BridgeCommitMapper.Unreachable().Reachable && BridgeCommitMapper.Unreachable().Responding, "The unreachable state is not fail-closed.");
        try { BridgeCommitMapper.ToState(t, null); Check(false, "A null origin was accepted."); } catch (ArgumentNullException) { Check(true, ""); }
    }

    private static void Finding()
    {
        BridgeTarget a = Target(), b = Target(), c = Target();
        CommitOrigin o = OriginOf(b);
        Check(ReferenceEquals(BridgeCommitMapper.Find(new BridgeTarget[] { a, b, c }, o), b), "The matching entry was not selected from the snapshot.");
        Check(BridgeCommitMapper.Find(new BridgeTarget[] { a, c }, o) == null, "A missing chat was found.");
        Check(BridgeCommitMapper.Find(null, o) == null, "A null snapshot found a chat.");
        Check(BridgeCommitMapper.Find(new BridgeTarget[] { null, b, null }, o) == b, "A null entry hid the matching chat.");
        BridgeTarget twin = Target(session: b.SessionId, client: b.ClientId, epoch: b.Epoch);
        Check(BridgeCommitMapper.Find(new BridgeTarget[] { b, twin }, o) == null, "An ambiguous snapshot selected a chat.");
        BridgeTarget replaced = Target(session: b.SessionId, client: b.ClientId);
        Check(BridgeCommitMapper.Find(new BridgeTarget[] { replaced }, o) == null, "A chat with a new epoch was selected for the old origin.");
        Check(!BridgeCommitMapper.Inspect(new BridgeTarget[] { a, c }, o).Reachable, "Inspecting a missing chat was reachable.");
        Check(BridgeCommitMapper.Inspect(new BridgeTarget[] { a, b }, o, DraftTextKnowledge.Empty).Reachable, "Inspecting a present chat was unreachable.");
    }

    private sealed class MappedTarget : ICommitTarget
    {
        internal readonly List<BridgeTarget> Snapshot = new List<BridgeTarget>();
        internal DraftTextKnowledge Text = DraftTextKnowledge.Unknown;
        internal int Appends, Sends;
        internal readonly List<string> Inserted = new List<string>();

        public CommitTargetState Inspect(CommitOrigin origin) => BridgeCommitMapper.Inspect(Snapshot, origin, Text);

        public DraftInsertResult AppendText(CommitOrigin origin, long expectedRevision, string text)
        {
            Appends++;
            BridgeTarget t = BridgeCommitMapper.Find(Snapshot, origin);
            if (t == null) return new DraftInsertResult(DraftInsertStatus.Unreachable);
            if (t.Revision != expectedRevision) return new DraftInsertResult(DraftInsertStatus.RevisionMismatch);
            t.Revision++;
            Text = DraftTextKnowledge.HasText;
            Inserted.Add(text);
            return new DraftInsertResult(DraftInsertStatus.Inserted, t.Revision);
        }

        public bool? VerifyAppended(CommitOrigin origin, string text) => true;

        SendStatus ICommitTarget.Send(CommitOrigin origin)
        {
            Sends++;
            return SendStatus.Accepted;
        }
    }

    private sealed class Clip : ICommitClipboard
    {
        internal readonly List<string> Copied = new List<string>();

        public bool TrySetText(string text)
        {
            Copied.Add(text);
            return true;
        }
    }

    private static CommitRequest Req(CommitOrigin origin, long revision, string text = "spoken text") =>
        new CommitRequest(Guid.NewGuid(), origin, revision, text, TranscriptStatus.Completed, true, false);

    private static void PolicyIntegration()
    {
        var chat = Target(revision: 3);
        CommitOrigin o = OriginOf(chat);

        // Unknown emptiness: inserted but never auto-sent.
        var mapped = new MappedTarget();
        mapped.Snapshot.Add(chat);
        var clip = new Clip();
        CommitDecision d = new GuardedCommitPolicy(mapped, clip).Commit(Req(o, 3));
        Check(d.Outcome == CommitOutcome.Inserted && d.Reason == "ExistingDraft" && mapped.Sends == 0 && mapped.Appends == 1,
            "Unknown draft emptiness allowed an auto-send.");

        // Known empty draft: inserted and sent.
        chat = Target(revision: 3);
        o = OriginOf(chat);
        mapped = new MappedTarget { Text = DraftTextKnowledge.Empty };
        mapped.Snapshot.Add(chat);
        d = new GuardedCommitPolicy(mapped, clip).Commit(Req(o, 3));
        Check(d.Outcome == CommitOutcome.InsertedAndSent && mapped.Sends == 1 && chat.Revision == 4, "A known empty draft was not inserted and sent.");

        // Unknown responding: refused as busy, text retained for recovery, nothing appended.
        chat = Target(revision: 3, responding: null);
        o = OriginOf(chat);
        mapped = new MappedTarget { Text = DraftTextKnowledge.Empty };
        mapped.Snapshot.Add(chat);
        var policy = new GuardedCommitPolicy(mapped, new Clip());
        d = policy.Commit(Req(o, 3));
        Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "TargetBusy" && mapped.Appends == 0 && policy.HasRecovery,
            "Unknown responding state did not refuse with TargetBusy.");

        // Untrusted chat: not an eligible origin, so the text goes only to the clipboard.
        chat = Target(revision: 3, trusted: null);
        o = OriginOf(chat);
        mapped = new MappedTarget { Text = DraftTextKnowledge.Empty };
        mapped.Snapshot.Add(chat);
        clip = new Clip();
        d = new GuardedCommitPolicy(mapped, clip).Commit(Req(o, 3, "keep me"));
        Check(d.Outcome == CommitOutcome.ClipboardCopied && d.Reason == "OriginUnreachable" && mapped.Appends == 0 && clip.Copied.Count == 1,
            "An untrusted origin was appended to.");

        // Draft changed after the gesture started.
        chat = Target(revision: 9);
        o = OriginOf(chat);
        mapped = new MappedTarget { Text = DraftTextKnowledge.Empty };
        mapped.Snapshot.Add(chat);
        policy = new GuardedCommitPolicy(mapped, new Clip());
        d = policy.Commit(Req(o, 8));
        Check(d.Outcome == CommitOutcome.Recovery && d.Reason == "DraftChanged" && mapped.Appends == 0 && chat.Revision == 9,
            "A changed draft revision was overwritten.");

        // Epoch replaced, invalidated, read-only and absent chats never receive text and never fall back to another chat.
        foreach (string kind in new[] { "replaced", "invalidated", "readonly", "transcript", "absent" })
        {
            var original = Target(revision: 3);
            o = OriginOf(original);
            var decoy = Target(client: original.ClientId, revision: 3);
            var snapshot = new MappedTarget { Text = DraftTextKnowledge.Empty };
            snapshot.Snapshot.Add(decoy);
            if (kind == "replaced") snapshot.Snapshot.Add(Target(session: original.SessionId, client: original.ClientId, revision: 3));
            if (kind == "invalidated") snapshot.Snapshot.Add(Target(session: original.SessionId, client: original.ClientId, epoch: original.Epoch, revision: 3, status: "Invalidated"));
            if (kind == "readonly") snapshot.Snapshot.Add(Target(session: original.SessionId, client: original.ClientId, epoch: original.Epoch, revision: 3, readOnly: true));
            if (kind == "transcript") snapshot.Snapshot.Add(Target(session: original.SessionId, client: original.ClientId, epoch: original.Epoch, revision: 3, transcript: true));
            clip = new Clip();
            d = new GuardedCommitPolicy(snapshot, clip).Commit(Req(o, 3, "never redirected"));
            Check(d.Outcome == CommitOutcome.ClipboardCopied && snapshot.Appends == 0 && snapshot.Sends == 0 && clip.Copied.Count == 1 &&
                snapshot.Snapshot.All(t => t.Revision == 3), kind + " chat received text or was redirected to another chat.");
        }
    }

    private static void Isolation()
    {
        string path = Path.Combine(FindRoot(), "src", "Shared", "BridgeCommitMapper.cs");
        string text = File.ReadAllText(path);
        foreach (string forbidden in new[] { "Clipboard", "Prompt", "SendAsync", "System.Windows", "Microsoft.VisualStudio", "Process", "File." })
            Check(text.IndexOf(forbidden, StringComparison.Ordinal) < 0, "The mapper source mentions " + forbidden + ".");
    }

    private static string FindRoot()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "VsCopilotChatVoice.slnx")))
            directory = Path.GetDirectoryName(directory.TrimEnd('\\'));
        return directory ?? throw new InvalidOperationException("Repository root not found.");
    }

    internal static int Run()
    {
        try
        {
            Origins();
            States();
            Finding();
            PolicyIntegration();
            Isolation();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex.Message);
            return 1;
        }
        Console.WriteLine("PASS: input target mapping, " + assertions + " assertions (synthetic metadata; no draft text, clipboard, send or microphone)");
        return 0;
    }
}
