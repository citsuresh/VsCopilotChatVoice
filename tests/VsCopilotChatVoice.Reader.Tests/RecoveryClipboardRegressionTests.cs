#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.InputController;

internal static class RecoveryClipboardRegressionTests
{
    private const string Text = "SYNTHETIC-RECOVERY-COPY\r\nsecond line";
    private static int assertions;
    private static void Check(bool value, string reason)
    { assertions++; if (!value) throw new InvalidOperationException(reason); }
    private static void Throws<T>(Action action) where T : Exception
    {
        bool thrown = false;
        try { action(); } catch (T) { thrown = true; }
        Check(thrown, "Required refusal was not raised: " + typeof(T).Name);
    }
    private static ClipboardSnapshot Original() => new ClipboardSnapshot(new Dictionary<uint, byte[]>
    {
        { 13, Encoding.Unicode.GetBytes("SYNTHETIC-ORIGINAL\0") },
        { 15, new byte[] { 1, 3, 5, 7 } },
        { 49152, new byte[] { 2, 4, 6, 8 } }
    });
    private sealed class Port : IRecoveryClipboardPort
    {
        internal ClipboardSnapshot Data = Original();
        internal uint Sequence = 5;
        internal IntPtr Owner = new IntPtr(17);
        internal int Busy, Opens, Closes, Reads, Publishes, FailPublishAt;
        internal bool Unsupported, CloseFails, RestoreMismatch;
        internal Action? OnOpen, OnRead;
        internal readonly List<ClipboardSnapshot> Writes = new List<ClipboardSnapshot>();
        public IntPtr OwnerWindow => new IntPtr(99);
        public ClipboardStamp Stamp => new ClipboardStamp(Sequence, Owner);
        public bool Open() { Opens++; OnOpen?.Invoke(); return Opens > Busy; }
        public bool Close() { Closes++; return !CloseFails; }
        public ClipboardSnapshot Read()
        {
            Reads++; OnRead?.Invoke();
            if (Unsupported) throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
            return Data;
        }
        public void Publish(ClipboardSnapshot snapshot)
        {
            Publishes++; Owner = OwnerWindow; Sequence++;
            Data = snapshot; Writes.Add(snapshot);
            if (Publishes == FailPublishAt) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
            if (RestoreMismatch && Publishes >= 2) Data = new ClipboardSnapshot(new Dictionary<uint, byte[]>());
        }
        public void Dispose() { }
    }
    private static void Transactions()
    {
        var port = new Port();
        using var backend = new RecoveryClipboardBackend(port, () => { });
        var adapter = new GuardedClipboardAdapter(backend);
        ClipboardSnapshot original = port.Data;
        Check(adapter.TrySetText(Text), "Persistent Copy failed.");
        Check(port.Publishes == 1 && port.Closes == 1 && backend.LastReason == RecoveryClipboardReason.None, "Copy was repeated or unclosed.");
        Check(port.Data.Matches(original.WithText(Text)), "Copy did not preserve original non-text formats.");
        Check(port.Data.Copy()[15].SequenceEqual(original.Copy()[15]) && port.Data.Copy()[49152].SequenceEqual(original.Copy()[49152]),
            "File-list/custom format bytes changed.");
        Check(!port.Data.Matches(original), "Persistent Copy was immediately restored.");
        int initialOpens = port.Opens;
        foreach (string malformed in new[] { "A\uD800B", "A\uDC00B" })
            Check(!adapter.TrySetText(malformed) && backend.LastReason == RecoveryClipboardReason.InvalidText && port.Opens == initialOpens,
                "Malformed UTF16 reached the clipboard or was silently replaced.");
        Check(adapter.TrySetText("A\uD83D\uDE00B") && port.Data.Matches(original.WithText("A\uD83D\uDE00B")),
            "Valid surrogate-pair text was altered or refused.");
        port.Busy = port.Opens + 3;
        int beforeRetry = port.Opens;
        Check(adapter.TrySetText(Text) && port.Opens == beforeRetry + 4, "Bounded contention retry did not complete.");
        Throws<ArgumentException>(() => adapter.TrySetText("bad\0text"));
        int reads = port.Reads;
        port.OnRead = () => Throws<InvalidOperationException>(() => adapter.TrySetText(Text));
        Check(adapter.TrySetText(Text) && port.Reads == reads + 2, "Reentrant refusal damaged the outer write.");
        port.OnRead = null;
        Check(backend.ToString()!.IndexOf(Text, StringComparison.Ordinal) < 0, "Diagnostic leaked transcript.");

        foreach (bool ownerChange in new[] { false, true })
        {
            var changed = new Port();
            using var b = new RecoveryClipboardBackend(changed, () => { });
            long revision = b.InspectRevision()!.Value;
            if (ownerChange) changed.Owner = new IntPtr(18); else changed.Sequence++;
            Check(b.WriteText(revision, Text).Status == ClipboardWriteStatus.RevisionMismatch && changed.Publishes == 0 && changed.Opens == 0,
                "Changed clipboard reached mutation.");
            Check(b.LastReason == (ownerChange ? RecoveryClipboardReason.OwnerChanged : RecoveryClipboardReason.SequenceChanged), "Wrong refusal reason.");
        }
        foreach (bool onRead in new[] { false, true })
        {
            var changed = new Port();
            Action mutate = () => changed.Sequence++;
            if (onRead) changed.OnRead = mutate; else changed.OnOpen = mutate;
            using var b = new RecoveryClipboardBackend(changed, () => { });
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && changed.Publishes == 0 && changed.Closes == 1,
                "Mid-operation sequence change wrote to the clipboard.");
        }
        var busy = new Port { Busy = 30 };
        int waits = 0;
        using (var b = new RecoveryClipboardBackend(busy, () => waits++))
        {
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && b.LastReason == RecoveryClipboardReason.Busy,
                "Busy clipboard did not refuse visibly.");
            Check(busy.Opens == 20 && waits == 19 && busy.Publishes == 0 && busy.Closes == 0, "Retries were not bounded before mutation.");
        }
        var unsupported = new Port { Unsupported = true };
        using (var b = new RecoveryClipboardBackend(unsupported, () => { }))
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && b.LastReason == RecoveryClipboardReason.UnsupportedFormat && unsupported.Publishes == 0,
                "Unsupported original formats were overwritten.");
        var fail = new Port { FailPublishAt = 1 };
        ClipboardSnapshot before = fail.Data;
        using (var b = new RecoveryClipboardBackend(fail, () => { }))
        {
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && fail.Data.Matches(before) && fail.Publishes == 2,
                "Partial write did not restore the owned original.");
            Check(b.LastReason == RecoveryClipboardReason.WriteFailed, "Write refusal was hidden.");
        }
        var mismatch = new Port();
        before = mismatch.Data;
        mismatch.OnRead = () => { if (mismatch.Reads == 2) mismatch.Data = new ClipboardSnapshot(new Dictionary<uint, byte[]>()); };
        using (var b = new RecoveryClipboardBackend(mismatch, () => { }))
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && mismatch.Data.Matches(before) && b.LastReason == RecoveryClipboardReason.ReadBackMismatch,
                "Unverified write was accepted or not rolled back.");
        var competitor = new Port();
        competitor.OnRead = () => { if (competitor.Reads == 2) { competitor.Sequence++; competitor.Owner = new IntPtr(1234); } };
        using (var b = new RecoveryClipboardBackend(competitor, () => { }))
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && competitor.Publishes == 1 && b.LastReason == RecoveryClipboardReason.Uncertain,
                "Competitor-owned clipboard was overwritten during rollback.");
        var close = new Port { CloseFails = true };
        using (var b = new RecoveryClipboardBackend(close, () => { }))
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && b.LastReason == RecoveryClipboardReason.CloseFailed, "Failed close claimed Copy success.");
        var tooLarge = new Dictionary<uint, byte[]>();
        for (uint i = 1; i <= 65; i++) tooLarge[i] = new byte[] { 1 };
        Throws<ClipboardRefusalException>(() => new ClipboardSnapshot(tooLarge));
        Throws<ClipboardRefusalException>(() => new ClipboardSnapshot(new Dictionary<uint, byte[]> { { 13, new byte[ClipboardSnapshot.MaximumBytes + 1] } }));
    }
    private static void SmokeAndThreads()
    {
        var port = new Port();
        ClipboardSnapshot original = port.Data;
        using var backend = new RecoveryClipboardBackend(port, () => { });
        Check(!backend.Smoke(null) && port.Opens == 0 && backend.LastReason == RecoveryClipboardReason.SmokeGateRequired,
            "Ungated smoke touched clipboard.");
        Check(!backend.Smoke("true") && port.Opens == 0, "Non-exact gate was accepted.");
        Check(backend.Smoke("1") && port.Publishes == 2 && port.Data.Matches(original) && port.Closes == 1,
            "Smoke failed to restore original supported formats in the same transaction.");
        var bad = new Port { RestoreMismatch = true };
        using (var b = new RecoveryClipboardBackend(bad, () => { }))
            Check(!b.Smoke("1") && b.LastReason == RecoveryClipboardReason.RestoreFailed, "Smoke restoration failure claimed success.");
        foreach (ApartmentState apartment in new[] { ApartmentState.STA, ApartmentState.MTA })
        {
            Exception? error = null;
            var worker = new Thread(() => { try { backend.InspectRevision(); } catch (Exception ex) { error = ex; } });
            worker.SetApartmentState(apartment); worker.Start();
            Check(worker.Join(TimeSpan.FromSeconds(3)) && error is InvalidOperationException, "Foreign clipboard thread was accepted.");
        }
    }
    private sealed class Target : ICommitTarget
    {
        internal readonly CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "synthetic-recovery", Guid.NewGuid());
        public CommitTargetState Inspect(CommitOrigin origin) => new CommitTargetState(false, null, false, true, 5, false);
        public DraftInsertResult AppendText(CommitOrigin origin, long revision, string text) => throw new InvalidOperationException("No insertion.");
        public bool? VerifyAppended(CommitOrigin origin, string text) => throw new InvalidOperationException("No draft reading.");
        public SendStatus Send(CommitOrigin origin) => throw new InvalidOperationException("No send.");
    }
    private sealed class Surface : IOriginRecoverySurface
    {
        internal RecoveryPresentation? Current;
        public Guid InstanceId { get; set; } = Guid.NewGuid();
        public IntPtr Window { get; set; } = new IntPtr(321);
        public bool IsAlive { get; set; } = true;
        public void Present(RecoveryPresentation value) => Current = value;
    }
    private static void Actions()
    {
        var target = new Target(); var surface = new Surface(); var port = new Port { Busy = 100 };
        using var backend = new RecoveryClipboardBackend(port, () => { });
        var binding = new ExternalDraftBinding(surface.InstanceId, target.Origin, surface.Window, "prompt", 5, true, false, ExternalDraftBackend.NativeUnsupported);
        ExternalDraftBinding? current = binding;
        foreach (var gate in new[] { ("0", "1", true), ("1", "0", true), ("1", "1", false) })
            Check(RecoveryActionController.Create(gate.Item1, gate.Item2, gate.Item3, binding, target, backend, surface, () => current) == null && port.Opens == 0,
                "Disabled/main-instance composition had side effects.");
        RecoveryActionController controller = RecoveryActionController.Create("1", "1", true, binding, target, backend, surface, () => current)!;
        var request = new CommitRequest(Guid.NewGuid(), target.Origin, 5, Text, TranscriptStatus.Completed, false, true);
        Check(controller.Complete(request).Outcome == CommitOutcome.ClipboardFailed && controller.View.Available, "Unreachable failed Copy was not retained.");
        Check(surface.Current?.Copy != null && surface.Current.Dismiss != null, "Origin surface did not offer reachable actions.");
        surface.Current!.Copy!();
        Check(surface.Current.Notice!.Message.Contains("Busy") && controller.View.Available, "Failure reason was not presented or text was lost.");
        Action staleCopy = surface.Current.Copy!;
        current = new ExternalDraftBinding(surface.InstanceId, target.Origin, surface.Window, "different-prompt", 5, true, false, ExternalDraftBackend.NativeUnsupported);
        int opens = port.Opens;
        Throws<InvalidOperationException>(staleCopy);
        Check(port.Opens == opens && controller.View.Available, "Changed prompt copied or discarded recovery.");
        current = binding; port.Busy = 0;
        staleCopy();
        Check(surface.Current.Notice!.Outcome == CommitOutcome.ClipboardCopied && !controller.View.Available && port.Data.Matches(Original().WithText(Text)),
            "Origin-bound explicit Copy did not succeed persistently.");
        port.Busy = port.Opens + 30;
        request = new CommitRequest(Guid.NewGuid(), target.Origin, 5, Text, TranscriptStatus.Completed, false, true);
        controller.Complete(request); controller.Refresh();
        Action dismiss = surface.Current.Dismiss!;
        controller.Detach();
        Throws<ObjectDisposedException>(dismiss);
        Check(controller.View.Available && surface.Current.Copy == null, "Detach discarded text or retained live callbacks.");
    }
    private static void Isolation()
    {
        foreach (string binary in new[] { "VsCopilotChatVoice.VisualStudio.dll", "VsCopilotChatVoice.Reader.exe" })
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, binary));
            foreach (string name in new[] { "RecoveryClipboardBackend", "NativeRecoveryClipboard", "RecoveryActionController" })
                Check(assembly.GetType("VsCopilotChatVoice.InputController." + name, false) == null, "Recovery code leaked into VSIX/Reader.");
        }
    }
    internal static int Run()
    {
        try
        {
            Transactions(); SmokeAndThreads(); Actions(); Isolation();
            Console.WriteLine("PASS: production recovery clipboard adapter, " + assertions + " assertions; fake clipboard/surface only, no preferences or real UI.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
    }
}