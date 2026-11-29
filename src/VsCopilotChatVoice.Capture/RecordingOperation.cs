#nullable enable
using System;
using System.IO;
using System.Threading;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.Capture;

internal enum RecordingProgressKind { Swept, Ready, Level, Stopped, Deleted }

internal readonly struct RecordingProgress
{
    internal RecordingProgress(RecordingProgressKind kind, double level = 0, CaptureResult? capture = null, int swept = 0)
    { Kind = kind; Level = level; Capture = capture; Swept = swept; }
    internal RecordingProgressKind Kind { get; }
    internal double Level { get; }
    internal CaptureResult? Capture { get; }
    internal int Swept { get; }
}

// One implementation for timed VoiceRunner recording and gesture-driven controller recording.
// The caller runs it on one owned worker so recording ownership is acquired/released on that thread.
internal sealed class RecordingOperation
{
    private readonly Func<IAudioSource> sourceFactory;
    private readonly int seconds;
    private readonly string directory;
    private readonly string? ownershipName;
    private int stop, executed;
    internal string WavePath { get; }
    internal string Directory => directory;
    // Optional, opt-in live transcript: receives a copy of the captured audio while recording. Set before Run.
    internal LiveAudioBuffer? Live { get; set; }

    internal int MaximumBytes => seconds * CaptureSession.BytesPerSecond;

    internal RecordingOperation(Func<IAudioSource> sourceFactory, int seconds, string directory, string? ownershipName = null)
    {
        this.sourceFactory = sourceFactory ?? throw new ArgumentNullException(nameof(sourceFactory));
        // Up to the capture session's own five-minute ceiling; the user's "maximum recording length" setting chooses the value.
        if (seconds < 1 || seconds > 300) throw new ArgumentOutOfRangeException(nameof(seconds));
        if (!Path.IsPathRooted(directory)) throw new ArgumentException("An absolute recording directory is required.", nameof(directory));
        this.seconds = seconds;
        this.directory = Path.GetFullPath(directory);
        this.ownershipName = ownershipName;
        WavePath = Path.Combine(this.directory, RecordingHygiene.FilePrefix + Guid.NewGuid().ToString("N") + RecordingHygiene.FileExtension);
    }

    internal void Stop() => Interlocked.Exchange(ref stop, 1);

    internal T Run<T>(Func<string, CancellationToken, T> transcribe, Action<RecordingProgress> progress, CancellationToken cancel)
    {
        if (transcribe == null) throw new ArgumentNullException(nameof(transcribe));
        if (progress == null) throw new ArgumentNullException(nameof(progress));
        if (Interlocked.Exchange(ref executed, 1) != 0) throw new InvalidOperationException("Recording operation already used.");
        cancel.ThrowIfCancellationRequested();
        using var ownership = new RecordingOwnership(ownershipName);
        if (ownership.TryAcquire() == OwnershipResult.Busy) throw new IOException("Recording ownership is unavailable.");
        int swept = RecordingHygiene.SweepStale(directory, DateTime.UtcNow, RecordingHygiene.StaleAfter);
        if (swept != 0) progress(new RecordingProgress(RecordingProgressKind.Swept, swept: swept));
        bool ownsWave = false;
        Exception? primary = null;
        try
        {
            CaptureResult captured;
            using (IAudioSource source = sourceFactory())
            {
                var session = new CaptureSession(source, WavePath, TimeSpan.FromSeconds(seconds), seconds * CaptureSession.BytesPerSecond) { Live = Live };
                int ready = 0;
                EventHandler readyHandler = (sender, args) => Interlocked.Exchange(ref ready, 1);
                source.Ready += readyHandler;
                bool announced = false;
                try
                {
                    session.Start();
                    while (!session.Completion.IsCompleted)
                    {
                        if (cancel.IsCancellationRequested) session.Cancel();
                        else if (Volatile.Read(ref ready) != 0 && !announced)
                        {
                            announced = true;
                            progress(new RecordingProgress(RecordingProgressKind.Ready));
                        }
                        if (announced && !cancel.IsCancellationRequested)
                        {
                            if (Volatile.Read(ref stop) != 0) session.Stop();
                            progress(new RecordingProgress(RecordingProgressKind.Level, session.Level));
                        }
                        Thread.Sleep(50);
                    }
                    cancel.ThrowIfCancellationRequested();
                    captured = session.Completion.GetAwaiter().GetResult();
                    if (!announced && Volatile.Read(ref ready) != 0) progress(new RecordingProgress(RecordingProgressKind.Ready));
                }
                finally
                {
                    Exception? unsubscribeError = null;
                    try { source.Ready -= readyHandler; }
                    catch (Exception error) { unsubscribeError = error; }
                    try
                    {
                        if (!session.Completion.IsCompleted)
                        {
                            session.Cancel();
                            try
                            {
                                try { session.Completion.GetAwaiter().GetResult(); }
                                catch (OperationCanceledException) { }
                            }
                            finally { ownsWave = session.OwnsWaveFile; session.Dispose(); }
                        }
                        else { ownsWave = session.OwnsWaveFile; session.Dispose(); }
                    }
                    catch (Exception error)
                    {
                        if (unsubscribeError == null) throw;
                        throw new AggregateException("Recording cleanup failed.", unsubscribeError, error);
                    }
                    if (unsubscribeError != null) throw new AggregateException("Recording cleanup failed.", unsubscribeError);
                }
            }
            ownership.Release();
            progress(new RecordingProgress(RecordingProgressKind.Stopped, capture: captured));
            cancel.ThrowIfCancellationRequested();
            return transcribe(WavePath, cancel);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
            error is InvalidOperationException || error is TimeoutException || error is OperationCanceledException || error is AggregateException)
        {
            primary = error;
            throw;
        }
        finally
        {
            if (ownsWave)
            {
                try { File.Delete(WavePath); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                {
                    throw new AggregateException("Owned recording cleanup failed.", primary == null ? new[] { error } : new[] { primary, error });
                }
                progress(new RecordingProgress(RecordingProgressKind.Deleted));
            }
        }
    }
}