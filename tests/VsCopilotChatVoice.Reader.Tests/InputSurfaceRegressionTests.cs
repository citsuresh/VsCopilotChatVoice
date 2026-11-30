using System;
using System.IO;
using System.Reflection;
using System.Threading;
using VsCopilotChatVoice.Gestures;

internal static class InputSurfaceRegressionTests
{
    private static int assertions;
    private const string A = "SYNTHETIC-SURFACE-A-459", B = "SYNTHETIC-SURFACE-B-748";
    private static readonly Guid Instance = Guid.NewGuid();
    private static readonly CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "surface-chat", Guid.NewGuid());

    private static void Check(bool value, string message) { assertions++; if (!value) throw new InvalidOperationException(message); }
    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); } catch (T) { return true; } return false;
    }

    private static ExternalDraftBinding Binding(CommitOrigin origin = null) => new ExternalDraftBinding(Instance, origin ?? Origin,
        new IntPtr(123), "prompt-1", 5, true, false, ExternalDraftBackend.NativeUnsupported);

    private sealed class Surface : IOriginRecoverySurface
    {
        internal Guid Instance = InputSurfaceRegressionTests.Instance;
        internal IntPtr Handle = new IntPtr(123);
        internal bool Alive = true;
        internal RecoveryPresentation Current;
        internal int Presents;
        internal Action OnPresent;
        public Guid InstanceId => Instance;
        public IntPtr Window => Handle;
        public bool IsAlive => Alive;
        public void Present(RecoveryPresentation presentation) { Presents++; Current = presentation; OnPresent?.Invoke(); }
    }

    private sealed class Backend : IGuardedClipboardBackend
    {
        internal bool Written;
        internal int Writes;
        internal long Revision = 3;
        internal string Copied;
        internal Action OnWrite;
        public long? InspectRevision() => Revision;
        public ClipboardWriteReceipt WriteText(long expectedRevision, string text)
        {
            Writes++;
            if (!Written) return new ClipboardWriteReceipt(ClipboardWriteStatus.Busy);
            Copied = text; OnWrite?.Invoke();
            return new ClipboardWriteReceipt(ClipboardWriteStatus.Written, ++Revision, true);
        }
    }

    private sealed class Target : ICommitTarget
    {
        internal bool Reachable = true;
        public CommitTargetState Inspect(CommitOrigin origin) => new CommitTargetState(Reachable, Origin, true, true, 5, false);
        public DraftInsertResult AppendText(CommitOrigin origin, long revision, string text) => throw new InvalidOperationException("No insert authorized.");
        public bool? VerifyAppended(CommitOrigin origin, string text) => throw new InvalidOperationException("No draft read authorized.");
        public SendStatus Send(CommitOrigin origin) => throw new InvalidOperationException("No send authorized.");
    }

    private static CommitRequest Request(string text) => new CommitRequest(Guid.NewGuid(), Origin, 5, text, TranscriptStatus.Completed, false, false);

    private static void Actions()
    {
        var backend = new Backend();
        var target = new Target { Reachable = false };
        var session = new ChatCommitSession(Origin, target, new GuardedClipboardAdapter(backend));
        var surface = new Surface();
        var presenter = new OriginRecoveryPresenter(Binding(), session, surface);
        presenter.Refresh();
        Check(!surface.Current.View.Available && surface.Current.Copy == null && surface.Current.Dismiss == null, "Empty recovery offered actions.");
        var request = Request(A);
        Check(session.Commit(request).Outcome == CommitOutcome.ClipboardFailed, "Unreachable fake origin did not retain failed automatic Copy.");
        presenter.Refresh();
        Check(surface.Current.View.RequestId == request.RequestId && surface.Current.Copy != null && surface.Current.Dismiss != null &&
            surface.Current.CopyLabel == "Copy transcript" && surface.Current.DismissLabel == "Dismiss transcript", "Origin surface lacked named Copy/dismiss actions.");
        surface.Current.Copy();
        Check(surface.Current.Notice.Outcome == CommitOutcome.ClipboardFailed && surface.Current.Notice.NoticeSeconds >= 10 && session.View.Available,
            "Failed surface Copy lost retention/explicit notice.");
        backend.Written = true;
        surface.Current.Copy();
        Check(backend.Copied == A && !session.View.Available && surface.Current.Copy == null && surface.Current.Dismiss == null &&
            surface.Current.Notice.Outcome == CommitOutcome.ClipboardCopied, "Reachable originating-instance action failed exact recovery.");
        Check(!surface.Current.NativeInsertSupported && surface.Current.NativeInsertMessage.Contains("unsupported"), "Surface claimed native insertion support.");
        Check(!surface.Current.Notice.Message.Contains(A) && !surface.Current.View.Message.Contains(A) && !surface.Current.ToString().Contains(A),
            "Surface presentation exposed transcript text.");
        target.Reachable = true;
        session.Commit(Request(B));
        presenter.Refresh();
        int writes = backend.Writes;
        surface.Current.Dismiss();
        Check(!session.View.Available && backend.Writes == writes && surface.Current.Notice.Outcome == CommitOutcome.Discarded,
            "Dismiss copied or retained text.");
    }

    private static void Fences()
    {
        var backend = new Backend();
        var session = new ChatCommitSession(Origin, new Target(), new GuardedClipboardAdapter(backend));
        var surface = new Surface();
        Check(Throws<ArgumentNullException>(() => new OriginRecoveryPresenter(null, session, surface)), "Null binding accepted.");
        Check(Throws<ArgumentNullException>(() => new OriginRecoveryPresenter(Binding(), null, surface)), "Null session accepted.");
        Check(Throws<ArgumentNullException>(() => new OriginRecoveryPresenter(Binding(), session, null)), "Null surface accepted.");
        Check(Throws<ArgumentException>(() => new OriginRecoveryPresenter(Binding(new CommitOrigin(Guid.NewGuid(), Origin.ClientId, Origin.Epoch)), session, surface)),
            "Wrong originating chat accepted.");
        surface.Instance = Guid.NewGuid();
        Check(Throws<InvalidOperationException>(() => new OriginRecoveryPresenter(Binding(), session, surface)), "Wrong originating instance accepted.");
        surface.Instance = Instance;
        surface.Handle = new IntPtr(124);
        Check(Throws<InvalidOperationException>(() => new OriginRecoveryPresenter(Binding(), session, surface)), "Wrong originating HWND accepted.");
        surface.Handle = new IntPtr(123);
        var presenter = new OriginRecoveryPresenter(Binding(), session, surface);
        var a = Request(A); var b = Request(B);
        session.Commit(a); presenter.Refresh();
        Action staleCopy = surface.Current.Copy, staleDismiss = surface.Current.Dismiss;
        session.Dismiss(); session.Commit(b);
        staleCopy();
        Check(backend.Writes == 0 && session.View.RequestId == b.RequestId && surface.Current.Notice.Reason == CommitMessages.AlreadyDecided &&
            surface.Current.Notice.NoticeSeconds >= 10, "Stale A Copy acted on B or hid its refusal.");
        staleDismiss();
        Check(session.View.RequestId == b.RequestId && surface.Current.View.RequestId == b.RequestId, "Stale A dismissal deleted B.");
        Action current = surface.Current.Copy;
        surface.Alive = false;
        Check(Throws<InvalidOperationException>(() => current()) && backend.Writes == 0 && session.View.Available, "Unavailable UI copied or deleted recovery.");
        surface.Alive = true;
        surface.Instance = Guid.NewGuid();
        Check(Throws<InvalidOperationException>(() => current()) && backend.Writes == 0, "Changed instance acted on recovery.");
        surface.Instance = Instance;
        surface.Handle = new IntPtr(124);
        Check(Throws<InvalidOperationException>(() => current()) && backend.Writes == 0, "Changed HWND acted on recovery.");
        surface.Handle = new IntPtr(123);
        surface.OnPresent = () => throw new IOException("Synthetic surface failure.");
        Check(Throws<IOException>(() => presenter.Refresh()) && session.View.RequestId == b.RequestId && backend.Writes == 0,
            "Surface failure was swallowed or discarded recovery.");
        surface.OnPresent = null;
        presenter.Refresh();
        Check(surface.Current.View.RequestId == b.RequestId, "Presentation error left the presenter permanently busy.");
        surface.OnPresent = () => Check(Throws<InvalidOperationException>(() => current()), "Reentrant presentation acted on recovery.");
        presenter.Refresh(); surface.OnPresent = null;
        int presents = surface.Presents;
        Exception workerError = null;
        var worker = new Thread(() => { try { presenter.Refresh(); } catch (Exception ex) { workerError = ex; } }) { IsBackground = true };
        worker.Start();
        Check(worker.Join(TimeSpan.FromSeconds(5)), "Surface worker did not finish.");
        Check(workerError is InvalidOperationException && surface.Presents == presents, "Foreign thread presented recovery.");
        presenter.Detach();
        Check(session.View.RequestId == b.RequestId && surface.Current.Copy == null && surface.Current.Dismiss == null, "Detach discarded retention or left actions enabled.");
        Check(Throws<ObjectDisposedException>(() => current()) && Throws<ObjectDisposedException>(() => presenter.Refresh()) && backend.Writes == 0,
            "Detached callback acted on recovery.");
        backend.Written = true;
        Check(session.Copy().Outcome == CommitOutcome.ClipboardCopied && backend.Copied == B, "Detach/stale actions changed B's exact text.");
    }

    private static void CallbackRecovery()
    {
        var backend = new Backend { Written = true };
        var session = new ChatCommitSession(Origin, new Target(), new GuardedClipboardAdapter(backend));
        var surface = new Surface();
        var presenter = new OriginRecoveryPresenter(Binding(), session, surface);
        var a = Request(A); var b = Request(B);
        session.Commit(a); presenter.Refresh();
        backend.OnWrite = () => { session.Dismiss(); session.Commit(b); };
        surface.Current.Copy();
        Check(backend.Copied == A && session.View.RequestId == b.RequestId && surface.Current.View.RequestId == b.RequestId && surface.Current.Copy != null,
            "Copy A callback hid B recovery actions.");
        backend.OnWrite = null;
        surface.Current.Copy();
        Check(backend.Copied == B && !session.View.Available, "Callback-retained B's exact text was lost.");
        var nextA = Request(A); var nextB = Request(B);
        session.Commit(nextA); presenter.Refresh();
        int presents = surface.Presents;
        backend.OnWrite = () => { session.Dismiss(); session.Commit(nextB); surface.Instance = Guid.NewGuid(); };
        Check(Throws<InvalidOperationException>(surface.Current.Copy) && backend.Copied == A && session.View.RequestId == nextB.RequestId &&
            surface.Presents == presents, "Copy callback published B to a changed originating instance.");
        surface.Instance = Instance;
        backend.OnWrite = null;
        presenter.Refresh(); surface.Current.Copy();
        Check(backend.Copied == B && !session.View.Available, "Surface callback fencing lost B's exact recovery text.");
    }

    private static void RetryActions()
    {
        var backend = new Backend();
        var session = new ChatCommitSession(Origin, new Target(), new GuardedClipboardAdapter(backend));
        var surface = new Surface();
        int retries = 0;
        RecoveryRetryResult result = new RecoveryRetryResult("NotFocused");
        var presenter = new OriginRecoveryPresenter(Binding(), session, surface, () => { retries++; return result; });
        var a = Request(A);
        session.Commit(a); presenter.Refresh();
        Action stale = surface.Current.Retry;
        Check(stale != null && surface.Current.RetryLabel == "Try inserting again", "Retry was not offered with a visible label.");
        stale();
        Check(retries == 1 && session.View.Transcript == A && surface.Current.Retry != null && surface.Current.Notice.Reason == "RetryFailed" &&
            surface.Current.Notice.NoticeSeconds >= 10 && surface.Current.Notice.Message.Contains("focus"), "A failed retry did not retain and explain the failure.");
        result = new RecoveryRetryResult("InsertUnverified", true);
        surface.Current.Retry();
        Check(retries == 2 && session.View.TextMayBeInDraft && surface.Current.Retry == null && surface.Current.Copy != null && surface.Current.Dismiss != null &&
            surface.Current.Notice.Message.Contains("may already be"), "An uncertain retry did not disable retry and preserve Copy/Dismiss.");
        stale();
        Check(retries == 2, "A stale uncertain-retry callback inserted again.");
        presenter.Refresh();
        Check(surface.Current.Retry == null && surface.Current.View.Message.Contains("duplicate"), "Refreshing lost the uncertain-retry warning.");
        session.Dismiss(); session.Commit(Request(B)); presenter.Refresh();
        stale();
        Check(retries == 2 && session.View.Transcript == B, "An old retry acted on another transcript.");
        result = new RecoveryRetryResult(null);
        surface.Current.Retry();
        Check(retries == 3 && !session.View.Available && surface.Current.Retry == null && surface.Current.Notice.Outcome == CommitOutcome.Inserted &&
            backend.Writes == 0, "A successful retry retained text or touched the clipboard.");

        session.Commit(Request(A)); presenter.Refresh();
        Action detached = surface.Current.Retry;
        presenter.Detach();
        Check(surface.Current.Retry == null && session.View.Available && Throws<ObjectDisposedException>(detached), "Detach left retry active or discarded text.");
    }

    private static void Isolation()
    {
        foreach (string binary in new[] { "VsCopilotChatVoice.VisualStudio.dll", "VsCopilotChatVoice.Reader.exe" })
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, binary));
            Check(assembly.GetType("VsCopilotChatVoice.Gestures.OriginRecoveryPresenter", false) == null &&
                assembly.GetType("VsCopilotChatVoice.Gestures.IOriginRecoverySurface", false) == null &&
                assembly.GetType("VsCopilotChatVoice.Gestures.RecoveryPresentation", false) == null,
                "Offline surface presenter entered production.");
        }
    }

    internal static int Run()
    {
        try { Actions(); Fences(); CallbackRecovery(); RetryActions(); Isolation(); }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex.Message); return 1; }
        Console.WriteLine("PASS: originating recovery surface, " + assertions + " assertions (pure fake UI/backend; no real clipboard, native insertion, send or microphone)");
        return 0;
    }
}