using System;
using System.IO;
using System.Reflection;
using VsCopilotChatVoice.Gestures;

internal static class InputHelperRegressionTests
{
    private static int assertions;
    private const string Text = "SYNTHETIC-HELPER-TRANSCRIPT-631";
    private static readonly Guid Instance = Guid.NewGuid();
    private static readonly CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "client-1", Guid.NewGuid());

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static ExternalDraftBinding Binding(Guid? instance = null, CommitOrigin origin = null, long window = 123,
        string prompt = "prompt-1", long revision = 5, bool? trusted = true, bool? responding = false,
        ExternalDraftBackend backend = ExternalDraftBackend.RevisionGuardedAppend) =>
        new ExternalDraftBinding(instance ?? Instance, origin ?? Origin, new IntPtr(window), prompt, revision, trusted, responding, backend);

    private sealed class Helper : IExternalDraftHelper
    {
        internal ExternalDraftBinding State = Binding();
        internal Func<ExternalDraftRequest, ExternalDraftReply> Reply;
        internal int Inspects, Appends;

        public ExternalDraftBinding Inspect(CommitOrigin origin) { Inspects++; return State; }
        public ExternalDraftReply Append(ExternalDraftRequest request)
        {
            Appends++;
            return Reply == null ? Success(request) : Reply(request);
        }
    }

    private static ExternalDraftReply Success(ExternalDraftRequest request) =>
        new ExternalDraftReply(request.RequestId, request.Binding, DraftInsertStatus.Inserted, 6, true, true, true);

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return true; }
        return false;
    }

    private static void Validation()
    {
        Check(Throws<ArgumentException>(() => Binding(instance: Guid.Empty)), "Empty instance accepted.");
        Check(Throws<ArgumentException>(() => Binding(window: 0)), "Empty HWND accepted.");
        foreach (string prompt in new[] { "", " ", "prompt\n", new string('a', 257) })
            Check(Throws<ArgumentException>(() => Binding(prompt: prompt)), "Invalid prompt identity accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => Binding(revision: -1)), "Negative revision accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => Binding(backend: (ExternalDraftBackend)99)), "Unknown backend accepted.");
        Check(Throws<ArgumentNullException>(() => new ExternalDraftBinding(Instance, null, new IntPtr(1), "prompt", 0, true, false,
            ExternalDraftBackend.RevisionGuardedAppend)), "Null origin accepted.");
        foreach (string text in new[] { null, "", " ", "bad\0text", new string('a', 20001) })
            Check(Throws<ArgumentException>(() => new ExternalDraftRequest(Guid.NewGuid(), Binding(), text)), "Invalid transcript accepted.");
        Check(new ExternalDraftRequest(Guid.NewGuid(), Binding(prompt: new string('a', 256)), new string('a', 20000)).Text.Length == 20000,
            "Exact request bounds refused.");
        Check(Throws<ArgumentException>(() => new ExternalDraftRequest(Guid.Empty, Binding(), Text)), "Empty request identity accepted.");
        Check(Throws<ArgumentNullException>(() => new ExternalDraftRequest(Guid.NewGuid(), null, Text)), "Null binding accepted.");
        Check(Throws<ArgumentNullException>(() => ExternalDraftContract.Append(null, new Helper())), "Null request accepted.");
        Check(Throws<ArgumentNullException>(() => ExternalDraftContract.Append(new ExternalDraftRequest(Guid.NewGuid(), Binding(), Text), null)),
            "Null helper accepted.");
    }

    private static void BindingGuards()
    {
        var request = new ExternalDraftRequest(Guid.NewGuid(), Binding(), Text);
        var helper = new Helper();
        DraftInsertResult result = ExternalDraftContract.Append(request, helper);
        Check(result.Status == DraftInsertStatus.Inserted && result.NewRevision == 6 && helper.Inspects == 1 && helper.Appends == 1,
            "Correlated guarded append failed.");
        foreach (ExternalDraftBackend backend in new[] { ExternalDraftBackend.NativeUnsupported, ExternalDraftBackend.LegacyUiaUnsupported })
        {
            helper = new Helper();
            result = ExternalDraftContract.Append(new ExternalDraftRequest(Guid.NewGuid(), Binding(backend: backend), Text), helper);
            Check(result.Status == DraftInsertStatus.Failed && helper.Inspects == 0 && helper.Appends == 0,
                "Unsupported native/legacy backend was invoked.");
        }
        ExternalDraftBinding[] unavailable =
        {
            null, Binding(instance: Guid.NewGuid()), Binding(origin: new CommitOrigin(Guid.NewGuid(), "client-1", Origin.Epoch)),
            Binding(origin: new CommitOrigin(Origin.SessionId, "client-2", Origin.Epoch)),
            Binding(origin: new CommitOrigin(Origin.SessionId, Origin.ClientId, Guid.NewGuid())), Binding(window: 124),
            Binding(prompt: "prompt-2"), Binding(trusted: false), Binding(trusted: null)
        };
        foreach (ExternalDraftBinding state in unavailable)
        {
            helper = new Helper { State = state };
            Check(ExternalDraftContract.Append(request, helper).Status == DraftInsertStatus.Unreachable && helper.Appends == 0,
                "Wrong instance/chat/epoch/HWND/prompt/trust reached append.");
        }
        foreach (long revision in new long[] { 4, 6 })
        {
            helper = new Helper { State = Binding(revision: revision) };
            Check(ExternalDraftContract.Append(request, helper).Status == DraftInsertStatus.RevisionMismatch && helper.Appends == 0,
                "Changed draft reached append.");
        }
        foreach (bool? busy in new bool?[] { true, null })
        {
            helper = new Helper { State = Binding(responding: busy) };
            Check(ExternalDraftContract.Append(request, helper).Status == DraftInsertStatus.Busy && helper.Appends == 0,
                "Busy/unknown readiness reached append.");
        }
        helper = new Helper { State = Binding(backend: ExternalDraftBackend.LegacyUiaUnsupported) };
        Check(ExternalDraftContract.Append(request, helper).Status == DraftInsertStatus.Failed && helper.Appends == 0,
            "Changed capability reached append.");

        // Busy allowance (draft append only): a responding or unknown-state chat is appended to, and nothing else is relaxed.
        foreach (bool? busy in new bool?[] { true, null })
        {
            var busyRequest = new ExternalDraftRequest(Guid.NewGuid(), Binding(responding: busy), Text);
            helper = new Helper { State = Binding(responding: busy) };
            Check(ExternalDraftContract.Append(busyRequest, helper).Status == DraftInsertStatus.Busy && helper.Appends == 0,
                "Default contract appended to a busy chat.");
            helper = new Helper { State = Binding(responding: busy) };
            result = ExternalDraftContract.Append(busyRequest, helper, allowBusy: true);
            Check(result.Status == DraftInsertStatus.Inserted && helper.Appends == 1, "The busy allowance refused a correlated append.");
        }
        foreach (ExternalDraftBinding state in unavailable)
        {
            helper = new Helper { State = state };
            Check(ExternalDraftContract.Append(request, helper, allowBusy: true).Status == DraftInsertStatus.Unreachable && helper.Appends == 0,
                "The busy allowance relaxed identity or trust.");
        }
        foreach (long revision in new long[] { 4, 6 })
        {
            helper = new Helper { State = Binding(revision: revision, responding: true) };
            Check(ExternalDraftContract.Append(request, helper, allowBusy: true).Status == DraftInsertStatus.RevisionMismatch && helper.Appends == 0,
                "The busy allowance relaxed the revision guard.");
        }
    }

    private static void Acknowledgements()
    {
        var request = new ExternalDraftRequest(Guid.NewGuid(), Binding(), Text);
        Func<ExternalDraftRequest, ExternalDraftReply>[] invalid =
        {
            r => null,
            r => new ExternalDraftReply(Guid.NewGuid(), r.Binding, DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, Binding(instance: Guid.NewGuid()), DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, Binding(window: 124), DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, Binding(prompt: "other"), DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, Binding(revision: 6), DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, Binding(backend: ExternalDraftBackend.LegacyUiaUnsupported), DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, Binding(trusted: null), DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, Binding(responding: true), DraftInsertStatus.Inserted, 6, true, true, true),
            r => new ExternalDraftReply(r.RequestId, r.Binding, DraftInsertStatus.Inserted, 6, false, true, true),
            r => new ExternalDraftReply(r.RequestId, r.Binding, DraftInsertStatus.Inserted, 6, true, false, true),
            r => new ExternalDraftReply(r.RequestId, r.Binding, DraftInsertStatus.Inserted, 6, true, true, false),
            r => new ExternalDraftReply(r.RequestId, r.Binding, DraftInsertStatus.Inserted, 6, true, true, null),
            r => new ExternalDraftReply(r.RequestId, r.Binding, DraftInsertStatus.Inserted, 5, true, true, true),
            r => new ExternalDraftReply(r.RequestId, r.Binding, (DraftInsertStatus)99, 6, true, true, true)
        };
        foreach (var reply in invalid)
        {
            var helper = new Helper { Reply = reply };
            Check(Throws<InvalidDataException>(() => ExternalDraftContract.Append(request, helper)) && helper.Appends == 1,
                "Uncertain/unverified/replacing acknowledgement was accepted or retried.");
        }
        var interrupted = new Helper { Reply = r => throw new IOException("Synthetic interrupted helper.") };
        Check(Throws<IOException>(() => ExternalDraftContract.Append(request, interrupted)) && interrupted.Appends == 1,
            "Interrupted helper was swallowed or retried.");
        foreach (DraftInsertStatus status in new[] { DraftInsertStatus.RevisionMismatch, DraftInsertStatus.Busy,
            DraftInsertStatus.Unreachable, DraftInsertStatus.Failed })
        {
            var helper = new Helper { Reply = r => new ExternalDraftReply(r.RequestId, r.Binding, status, 0, false, false, null) };
            Check(ExternalDraftContract.Append(request, helper).Status == status && helper.Appends == 1, "Certain non-mutation result changed.");
            helper.Reply = r => new ExternalDraftReply(r.RequestId, r.Binding, status, 0, true, false, null);
            Check(Throws<InvalidDataException>(() => ExternalDraftContract.Append(request, helper)) && helper.Appends == 2,
                "Attempted mutation was reported as definitely absent.");
        }
        Check(request.ToString().IndexOf(Text, StringComparison.Ordinal) < 0 && Success(request).ToString().IndexOf(Text, StringComparison.Ordinal) < 0,
            "Contract diagnostics leaked transcript content.");
    }

    private sealed class Target : ICommitTarget
    {
        internal readonly Helper Helper = new Helper();
        internal readonly Guid RequestId = Guid.NewGuid();
        public CommitTargetState Inspect(CommitOrigin origin) => new CommitTargetState(true, Origin, true, false, 5, true);
        public DraftInsertResult AppendText(CommitOrigin origin, long revision, string text) =>
            ExternalDraftContract.Append(new ExternalDraftRequest(RequestId, Binding(revision: revision), text), Helper);
        public bool? VerifyAppended(CommitOrigin origin, string text) => true;
        public SendStatus Send(CommitOrigin origin) => throw new InvalidOperationException("Send must remain unused.");
    }

    private sealed class Clipboard : ICommitClipboard
    {
        internal string Copied;
        public bool TrySetText(string text) { Copied = text; return true; }
    }

    private static void PolicyIntegration()
    {
        var target = new Target();
        var clipboard = new Clipboard();
        var session = new ChatCommitSession(Origin, target, clipboard);
        var request = new CommitRequest(target.RequestId, Origin, 5, Text, TranscriptStatus.Completed, false, false);
        target.Helper.Reply = r => new ExternalDraftReply(Guid.NewGuid(), r.Binding, DraftInsertStatus.Inserted, 6, true, true, true);
        CommitNotice notice = session.Commit(request);
        Check(notice.Outcome == CommitOutcome.Recovery && notice.Reason == "InsertUncertain" && notice.TextMayBeInDraft &&
            notice.View.Available && target.Helper.Appends == 1, "Uncorrelated mutation was not retained with duplicate-risk warning.");
        Check(session.Commit(request).IsDuplicate && target.Helper.Appends == 1, "Policy replay retried the external helper.");
        Check(session.Copy().Outcome == CommitOutcome.ClipboardCopied && clipboard.Copied == Text && !session.View.Available,
            "Exact helper recovery text was lost.");
    }

    private static void Isolation()
    {
        foreach (string binary in new[] { "VsCopilotChatVoice.VisualStudio.dll", "VsCopilotChatVoice.Reader.exe" })
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, binary));
            Check(assembly.GetType("VsCopilotChatVoice.Gestures.ExternalDraftContract", false) == null &&
                assembly.GetType("VsCopilotChatVoice.Gestures.IExternalDraftHelper", false) == null,
                "External-helper contract entered a production assembly.");
        }
    }

    internal static int Run()
    {
        try { Validation(); BindingGuards(); Acknowledgements(); PolicyIntegration(); Isolation(); }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex.Message); return 1; }
        Console.WriteLine("PASS: external helper contract, " + assertions + " assertions (fake adapters; no native UI, clipboard, send or microphone)");
        return 0;
    }
}