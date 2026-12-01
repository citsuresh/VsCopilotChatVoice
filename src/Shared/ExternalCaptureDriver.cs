#nullable enable
using System;
using System.IO;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;

namespace VsCopilotChatVoice.Gestures;

internal enum CaptureOutcomeKind { Completed, Cancelled, Failed }

internal sealed class CaptureOutcome
{
    internal CaptureOutcome(long generation, CaptureOutcomeKind kind, string reason, string? wavePath = null,
        CaptureResult? result = null, bool reviewOnly = false, bool recoveredAbandonedOwnership = false,
        Exception? error = null)
    {
        Generation = generation;
        Kind = kind;
        Reason = reason;
        WavePath = wavePath;
        Result = result;
        ReviewOnly = reviewOnly;
        RecoveredAbandonedOwnership = recoveredAbandonedOwnership;
        Error = error;
    }

    internal long Generation { get; }
    internal CaptureOutcomeKind Kind { get; }
    internal string Reason { get; }
    // Present only for a completed capture; the caller owns and must delete the file after transcription.
    internal string? WavePath { get; }
    internal CaptureResult? Result { get; }
    internal bool ReviewOnly { get; }
    internal bool RecoveredAbandonedOwnership { get; }
    internal Exception? Error { get; }
}

// Runs only in an external capture process (it needs the Capture library); never link it into the VSIX.
// Every call, including construction, must happen on one thread because RecordingOwnership is thread-affine.
internal sealed class ExternalCaptureDriver : IDisposable
{
    private readonly InputGestureCoordinator gestures;
    private readonly RecordingOwnership ownership;
    private readonly Func<IAudioSource> sourceFactory;
    private readonly string directory;
    private readonly TimeSpan maximumDuration;
    private readonly int maximumBytes;
    private readonly int threadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
    private CaptureSession? session;
    private string? wavePath;
    private string? pendingDeletion;
    private long generation;
    private bool readyReported;
    private bool recoveredAbandonment;
    private bool disposed;

    internal ExternalCaptureDriver(InputGestureCoordinator gestures, RecordingOwnership ownership,
        Func<IAudioSource> sourceFactory, string directory, TimeSpan maximumDuration, int maximumBytes)
    {
        this.gestures = gestures ?? throw new ArgumentNullException(nameof(gestures));
        this.ownership = ownership ?? throw new ArgumentNullException(nameof(ownership));
        this.sourceFactory = sourceFactory ?? throw new ArgumentNullException(nameof(sourceFactory));
        if (string.IsNullOrWhiteSpace(directory) || !Path.IsPathRooted(directory))
            throw new ArgumentException("An absolute caller-owned directory is required.", nameof(directory));
        this.directory = Path.GetFullPath(directory);
        this.maximumDuration = maximumDuration;
        this.maximumBytes = maximumBytes;
    }

    internal bool Active => session != null;
    internal bool CaptureFinished => session?.Completion.IsCompleted ?? false;
    internal bool CleanupPending => pendingDeletion != null;

    private void VerifyThread()
    {
        if (System.Threading.Thread.CurrentThread.ManagedThreadId != threadId)
            throw new InvalidOperationException("The capture driver must be used on its creating thread.");
        if (disposed) throw new ObjectDisposedException(nameof(ExternalCaptureDriver));
    }

    // Executes the backend half of a coordinator decision. A non-null outcome means the operation already ended.
    internal CaptureOutcome? Apply(InputGestureDecision decision)
    {
        VerifyThread();
        switch (decision.Action)
        {
            case GestureAction.RequestCapture:
                return Begin(decision.Generation);
            case GestureAction.FinalizeCapture:
                if (session != null && decision.Generation == generation) session.Stop();
                return null;
            case GestureAction.CancelCapture:
                if (session != null && decision.Generation == generation) { session.Cancel(); return null; }
                // Nothing is capturing (already retired or never started), so acknowledge immediately.
                gestures.CaptureStopped(decision.Generation);
                return new CaptureOutcome(decision.Generation, CaptureOutcomeKind.Cancelled, decision.Reason);
            default:
                return null;
        }
    }

    private CaptureOutcome? Begin(long operation)
    {
        if (session != null) throw new InvalidOperationException("A capture is already active.");
        Exception? deletionError = TryDelete(pendingDeletion);
        if (deletionError != null) return FailBeforeStart(operation, "CaptureCleanupFailed", deletionError);
        OwnershipResult acquired;
        try { acquired = ownership.TryAcquire(); }
        catch (Exception error) { return FailBeforeStart(operation, "OwnershipUnavailable", error); }
        if (acquired == OwnershipResult.Busy) return FailBeforeStart(operation, "RecordingBusy", null);
        IAudioSource? source = null;
        CaptureSession? created = null;
        string? path = null;
        try
        {
            source = sourceFactory();
            path = Path.Combine(directory, "capture-" + Guid.NewGuid().ToString("N") + ".wav");
            created = new CaptureSession(source, path, maximumDuration, maximumBytes);
            source = null;
            created.Start();
            session = created;
            wavePath = path;
            generation = operation;
            readyReported = false;
            recoveredAbandonment = acquired == OwnershipResult.AcquiredAfterAbandonment;
            return null;
        }
        catch (Exception error)
        {
            bool cleanupPending = false;
            Exception? cleanupError = null;
            try { created?.Dispose(); }
            catch (Exception disposeError) { cleanupPending = created?.NativeCleanupPending ?? false; cleanupError = disposeError; }
            try { source?.Dispose(); }
            catch (Exception disposeError) { cleanupError = Combine(cleanupError, disposeError); }
            // Native cleanup that has not finished keeps its ownership until the owner disposes it.
            if (!cleanupPending) ownership.Release();
            else { session = created; wavePath = path; generation = operation; }
            return FailBeforeStart(operation, cleanupError == null ? "CaptureStartFailed" : "CaptureStartCleanupFailed",
                Combine(error, cleanupError));
        }
    }

    private CaptureOutcome FailBeforeStart(long operation, string reason, Exception? error)
    {
        gestures.BackendFailed(operation, reason);
        gestures.CaptureStopped(operation);
        return new CaptureOutcome(operation, CaptureOutcomeKind.Failed, reason, error: error);
    }

    // Reports first-buffer readiness and retires a finished capture; call regularly on the owning thread.
    internal CaptureOutcome? Pump()
    {
        VerifyThread();
        CaptureSession? current = session;
        if (current == null) return null;
        if (!readyReported && current.State == CaptureState.Recording) ReportReady();
        return current.Completion.IsCompleted ? Retire(current) : null;
    }

    private void ReportReady()
    {
        readyReported = true;
        Apply(gestures.CaptureReady(generation));
    }

    private CaptureOutcome Retire(CaptureSession finished)
    {
        long operation = generation;
        string? path = finished.OwnsWaveFile ? wavePath : null;
        bool recovered = recoveredAbandonment;
        Task<CaptureResult> completion = finished.Completion;
        CaptureResult? result = null;
        Exception? error = null;
        bool cancelled = completion.IsCanceled;
        if (completion.IsFaulted) error = completion.Exception?.GetBaseException();
        else if (!cancelled) result = completion.Result;
        session = null;
        wavePath = null;
        generation = 0;
        readyReported = false;
        recoveredAbandonment = false;
        bool cleanupPending = false;
        try { finished.Dispose(); }
        catch (Exception disposeError)
        {
            cleanupPending = finished.NativeCleanupPending;
            error = Combine(error, disposeError);
        }
        if (!cleanupPending) ownership.Release();
        else { session = finished; wavePath = path; generation = operation; }

        if (error != null)
        {
            Exception? deletionError = TryDelete(path);
            return Fail(operation, deletionError == null ? "CaptureFailed" : "CaptureCleanupFailed", Combine(error, deletionError), recovered);
        }
        if (cancelled || gestures.State == GestureState.Cancelling)
        {
            Exception? deletionError = TryDelete(path);
            if (deletionError != null) return Fail(operation, "CaptureCleanupFailed", deletionError, recovered);
            if (gestures.State != GestureState.Cancelling) gestures.BackendFailed(operation, "CaptureCancelled");
            gestures.CaptureStopped(operation);
            return new CaptureOutcome(operation, CaptureOutcomeKind.Cancelled, "Cancelled",
                reviewOnly: true, recoveredAbandonedOwnership: recovered);
        }

        if (gestures.State == GestureState.Starting) Apply(gestures.CaptureReady(operation));
        bool limit = result!.StopReason != CaptureStopReason.Requested;
        // The capture ended itself (duration or byte ceiling) while listening, or after the user already released.
        if (gestures.State == GestureState.Listening || (limit && gestures.State == GestureState.Stopping))
            gestures.CaptureLimitReached(operation);
        InputGestureDecision stopped = gestures.CaptureStopped(operation);
        if (stopped.State != GestureState.Transcribing)
        {
            Exception? deletionError = TryDelete(path);
            return Fail(operation, deletionError == null ? "UnexpectedGestureState" : "CaptureCleanupFailed", deletionError, recovered);
        }
        return new CaptureOutcome(operation, CaptureOutcomeKind.Completed,
            limit ? "LimitReached" : "Completed", path, result, stopped.ReviewOnly || limit, recovered);
    }

    private CaptureOutcome Fail(long operation, string reason, Exception? error, bool recovered)
    {
        gestures.BackendFailed(operation, reason);
        gestures.CaptureStopped(operation);
        return new CaptureOutcome(operation, CaptureOutcomeKind.Failed, reason, reviewOnly: true,
            recoveredAbandonedOwnership: recovered, error: error);
    }

    private static Exception? Combine(Exception? first, Exception? second) =>
        first == null ? second : second == null || ReferenceEquals(first, second) ? first :
        new AggregateException("Capture and cleanup operations failed.", first, second);

    private Exception? TryDelete(string? path)
    {
        if (path == null) return null;
        try { File.Delete(path); if (pendingDeletion == path) pendingDeletion = null; return null; }
        catch (IOException error) { pendingDeletion = path; return new IOException("Owned capture WAV deletion failed.", error); }
        catch (UnauthorizedAccessException error) { pendingDeletion = path; return new IOException("Owned capture WAV deletion failed.", error); }
    }

    public void Dispose()
    {
        if (disposed) return;
        VerifyThread();
        CaptureSession? current = session;
        if (current == null)
        {
            Exception? deletionError = TryDelete(pendingDeletion);
            if (deletionError != null) throw new AggregateException("Capture cleanup failed.", deletionError);
            disposed = true;
            return;
        }
        current.Cancel();
        // Native audio calls cannot be interrupted: stay usable and keep ownership if retirement does not finish.
        if (!SafeWait(current.Completion))
            throw new TimeoutException("Capture retirement did not finish; recording ownership was kept.");
        long operation = generation;
        session = null;
        string? path = current.OwnsWaveFile ? wavePath : null;
        wavePath = null;
        generation = 0;
        bool cleanupPending = false;
        Exception? error = null;
        try { current.Dispose(); }
        catch (Exception disposeError) { cleanupPending = current.NativeCleanupPending; error = disposeError; }
        if (!cleanupPending) ownership.Release();
        else { session = current; wavePath = path; generation = operation; }
        error = Combine(error, TryDelete(path));
        gestures.BackendFailed(operation, "DriverDisposed");
        gestures.CaptureStopped(operation);
        disposed = !cleanupPending && pendingDeletion == null;
        if (error != null) throw new AggregateException("Capture cleanup failed.", error);
    }

    private static bool SafeWait(Task task)
    {
        try { return task.Wait(TimeSpan.FromSeconds(10)); }
        catch (AggregateException) { return true; }
    }
}
