using System;
using System.IO;
using System.Reflection;
using System.Threading;
using VsCopilotChatVoice.Gestures;

internal static class InputClipboardRegressionTests
{
    private static int assertions;
    private const string Text = "SYNTHETIC-CLIPBOARD-972\r\nsecond line\tend";

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return true; }
        return false;
    }

    private sealed class Backend : IGuardedClipboardBackend
    {
        internal long? Revision = 3;
        internal ClipboardWriteReceipt Receipt = new ClipboardWriteReceipt(ClipboardWriteStatus.Written, 4, true);
        internal Action OnInspect, OnWrite;
        internal int Inspects, Writes;
        internal long Expected;
        internal string Text;

        public long? InspectRevision() { Inspects++; OnInspect?.Invoke(); return Revision; }
        public ClipboardWriteReceipt WriteText(long expectedRevision, string text)
        {
            Writes++; Expected = expectedRevision; Text = text; OnWrite?.Invoke(); return Receipt;
        }
    }

    private static void Contract()
    {
        Check(Throws<ArgumentNullException>(() => new GuardedClipboardAdapter(null)), "Null backend accepted.");
        var backend = new Backend();
        var adapter = new GuardedClipboardAdapter(backend);
        foreach (string invalid in new[] { null, "", " ", "bad\0text", new string('a', 20001) })
            Check(Throws<ArgumentException>(() => adapter.TrySetText(invalid)) && backend.Inspects == 0 && backend.Writes == 0,
                "Invalid recovery text reached backend.");
        Check(adapter.TrySetText(Text) && backend.Expected == 3 && backend.Text == Text && backend.Inspects == 1 && backend.Writes == 1,
            "Exact copy/revision was not forwarded once.");
        string maximum = new string('a', 20000);
        Check(adapter.TrySetText(maximum) && backend.Text == maximum, "Exact maximum text was truncated/refused.");
        backend.Revision = null;
        int writes = backend.Writes;
        Check(!adapter.TrySetText(Text) && backend.Writes == writes, "Unavailable clipboard reached write.");
        backend.Revision = -1;
        Check(Throws<InvalidDataException>(() => adapter.TrySetText(Text)) && backend.Writes == writes, "Invalid revision reached write.");
        backend.Revision = 3;
        ClipboardWriteReceipt[] unconfirmed =
        {
            null,
            new ClipboardWriteReceipt(ClipboardWriteStatus.Written, 3, true),
            new ClipboardWriteReceipt(ClipboardWriteStatus.Written, 2, true),
            new ClipboardWriteReceipt(ClipboardWriteStatus.Written, 4, false),
            new ClipboardWriteReceipt(ClipboardWriteStatus.Written, 4, null),
            new ClipboardWriteReceipt(ClipboardWriteStatus.Busy),
            new ClipboardWriteReceipt(ClipboardWriteStatus.RevisionMismatch),
            new ClipboardWriteReceipt(ClipboardWriteStatus.Failed),
            new ClipboardWriteReceipt(ClipboardWriteStatus.Uncertain)
        };
        foreach (var receipt in unconfirmed)
        {
            backend.Receipt = receipt;
            writes = backend.Writes;
            Check(!adapter.TrySetText(Text) && backend.Writes == writes + 1, "Unconfirmed copy accepted or automatically retried.");
        }
        backend.Receipt = new ClipboardWriteReceipt((ClipboardWriteStatus)99);
        Check(Throws<InvalidDataException>(() => adapter.TrySetText(Text)), "Unknown receipt accepted.");
        backend.OnWrite = () => throw new IOException("Synthetic clipboard interruption.");
        writes = backend.Writes;
        Check(Throws<IOException>(() => adapter.TrySetText(Text)) && backend.Writes == writes + 1, "Write interruption swallowed/retried.");
        backend.OnWrite = null;
        backend.OnInspect = () => throw new IOException("Synthetic inspect interruption.");
        writes = backend.Writes;
        Check(Throws<IOException>(() => adapter.TrySetText(Text)) && backend.Writes == writes, "Inspect interruption reached write.");
        backend.OnInspect = null;
        backend.Receipt = new ClipboardWriteReceipt(ClipboardWriteStatus.Written, 4, true);
        Check(adapter.TrySetText(Text), "Exception left adapter permanently busy.");
        backend.OnInspect = () => Check(Throws<InvalidOperationException>(() => adapter.TrySetText(Text)), "Reentrant inspect copy accepted.");
        writes = backend.Writes;
        Check(adapter.TrySetText(Text) && backend.Writes == writes + 1, "Reentrant refusal corrupted outer copy.");
        backend.OnInspect = null;
        backend.OnWrite = () => Check(Throws<InvalidOperationException>(() => adapter.TrySetText(Text)), "Reentrant write copy accepted.");
        Check(adapter.TrySetText(Text), "Reentrant write refusal corrupted outer copy.");
        Check(backend.Receipt.ToString().IndexOf(Text, StringComparison.Ordinal) < 0 && adapter.ToString().IndexOf(Text, StringComparison.Ordinal) < 0,
            "Adapter diagnostics exposed recovery text.");
    }

    private static Exception Worker(ApartmentState apartment, Action action)
    {
        Exception error = null;
        var worker = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } }) { IsBackground = true };
        worker.SetApartmentState(apartment);
        worker.Start();
        Check(worker.Join(TimeSpan.FromSeconds(5)), "Clipboard worker did not finish.");
        return error;
    }

    private static void Threading()
    {
        var backend = new Backend();
        GuardedClipboardAdapter adapter = null;
        Check(Worker(ApartmentState.MTA, () => adapter = new GuardedClipboardAdapter(backend)) == null, "Pure construction required STA.");
        Check(Worker(ApartmentState.MTA, () => adapter.TrySetText(Text)) is InvalidOperationException && backend.Inspects == 0,
            "MTA call reached backend or bound adapter.");
        Check(adapter.TrySetText(Text), "Dispatcher handoff failed after rejected MTA call.");
        int inspects = backend.Inspects;
        Check(Worker(ApartmentState.STA, () => adapter.TrySetText(Text)) is InvalidOperationException && backend.Inspects == inspects,
            "Foreign STA reached backend.");
        Check(adapter.TrySetText(Text), "Foreign-thread refusal corrupted owner.");
    }

    private sealed class Target : ICommitTarget
    {
        internal CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "clipboard-chat", Guid.NewGuid());
        public CommitTargetState Inspect(CommitOrigin origin) => new CommitTargetState(true, Origin, true, true, 5, false);
        public DraftInsertResult AppendText(CommitOrigin origin, long revision, string text) => throw new InvalidOperationException("No insertion authorized.");
        public bool? VerifyAppended(CommitOrigin origin, string text) => throw new InvalidOperationException("No draft read authorized.");
        public SendStatus Send(CommitOrigin origin) => throw new InvalidOperationException("No send authorized.");
    }

    private static void Recovery()
    {
        var target = new Target();
        var backend = new Backend { Receipt = new ClipboardWriteReceipt(ClipboardWriteStatus.Uncertain) };
        var session = new ChatCommitSession(target.Origin, target, new GuardedClipboardAdapter(backend));
        var request = new CommitRequest(Guid.NewGuid(), target.Origin, 5, Text, TranscriptStatus.Completed, false, false);
        Check(session.Commit(request).Outcome == CommitOutcome.Recovery && session.View.Available, "Busy recovery not retained.");
        Check(session.Copy().Outcome == CommitOutcome.ClipboardFailed && session.View.RequestId == request.RequestId,
            "Unconfirmed clipboard lost retention.");
        backend.OnWrite = () => throw new IOException("Synthetic failure.");
        Check(session.Copy().Outcome == CommitOutcome.ClipboardFailed && session.View.Available, "Throwing clipboard lost retention.");
        backend.OnWrite = null;
        backend.Receipt = new ClipboardWriteReceipt(ClipboardWriteStatus.Written, 4, true);
        Check(session.Copy().Outcome == CommitOutcome.ClipboardCopied && backend.Text == Text && !session.View.Available,
            "Confirmed explicit retry did not copy exact retained text/release.");
        int writes = backend.Writes;
        Check(session.Copy().Reason == "NothingToRecover" && backend.Writes == writes, "Empty recovery copied again.");
    }

    private static void Isolation()
    {
        foreach (string binary in new[] { "VsCopilotChatVoice.VisualStudio.dll", "VsCopilotChatVoice.Reader.exe" })
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, binary));
            Check(assembly.GetType("VsCopilotChatVoice.Gestures.GuardedClipboardAdapter", false) == null &&
                assembly.GetType("VsCopilotChatVoice.Gestures.IGuardedClipboardBackend", false) == null,
                "Offline clipboard adapter entered production.");
        }
    }

    internal static int Run()
    {
        try { Contract(); Threading(); Recovery(); Isolation(); }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex.Message); return 1; }
        Console.WriteLine("PASS: guarded clipboard contract, " + assertions + " assertions (fake backend; no real clipboard, UI, send or microphone)");
        return 0;
    }
}