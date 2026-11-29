#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;

namespace VsCopilotChatVoice.InputController;

// Opt-in live transcript ("Show live transcript while recording"). While recording, every few seconds the most recent audio is
// written to a short-lived WAV in the recording directory (same name pattern, so a crash leaves only files the stale sweep
// removes), transcribed by the same engine, deleted, and the text is shown on the pill. Only one interim pass runs at a time; a
// pass that is still running when the next one is due simply delays it. Stop cancels any pass in flight and waits briefly, so the
// final pass (which transcribes the whole recording and is the only text ever inserted) never competes with a preview.
// Nothing here can fail the recording: every error is traced (type names only) and after a few the preview gives up quietly.
internal sealed class LivePreview : IDisposable
{
    // How often the loop looks for new audio. A pass starts as soon as the previous one has finished and enough new audio has arrived,
    // so the preview follows the speech as fast as one engine run allows instead of waiting for a fixed beat.
    internal const int DefaultIntervalMilliseconds = 100;
    // whisper.cpp refuses less than one second of audio; a tenth more gives it something to recognize.
    internal static readonly int MinimumBytes = CaptureSession.BytesPerSecond * 11 / 10;
    // At most the last 10 seconds per pass, so a pass stays short (and quick) however long the recording is. The pill only has room for
    // the newest few lines anyway.
    internal static readonly int WindowBytes = CaptureSession.BytesPerSecond * 10;
    // A pass is skipped until at least this much new audio arrived since the previous one.
    internal static readonly int MinimumNewBytes = CaptureSession.BytesPerSecond * 4 / 10;
    private const int StopWaitMilliseconds = 3000;
    private const int MaximumFailures = 3;

    private readonly LiveAudioBuffer buffer;
    private readonly string directory;
    private readonly Func<string, CancellationToken, TranscriptionResult> run;
    private readonly Action<string> show;
    private readonly Action<string>? trace;
    private readonly int intervalMilliseconds;
    private readonly CancellationTokenSource stop;
    private Task? worker;
    private int begun, stopped;

    internal LivePreview(LiveAudioBuffer buffer, string directory, Func<string, CancellationToken, TranscriptionResult> run,
        Action<string> show, CancellationToken cancel, Action<string>? trace = null, int intervalMilliseconds = DefaultIntervalMilliseconds)
    {
        this.buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
        if (string.IsNullOrEmpty(directory) || !Path.IsPathRooted(directory)) throw new ArgumentException("An absolute directory is required.", nameof(directory));
        this.directory = directory;
        this.run = run ?? throw new ArgumentNullException(nameof(run));
        this.show = show ?? throw new ArgumentNullException(nameof(show));
        if (intervalMilliseconds < 10) throw new ArgumentOutOfRangeException(nameof(intervalMilliseconds));
        this.intervalMilliseconds = intervalMilliseconds;
        this.trace = trace;
        stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
    }

    internal int Passes { get; private set; }
    internal int Shown { get; private set; }

    // Starts the interim loop once (capture is ready). Later calls do nothing.
    internal void Begin()
    {
        if (Volatile.Read(ref stopped) != 0 || Interlocked.Exchange(ref begun, 1) != 0) return;
        worker = Task.Factory.StartNew(Loop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    // Cancels the pass in flight and waits a bounded time for it (and its temporary file) to finish. Safe to call repeatedly.
    internal void Stop()
    {
        if (Interlocked.Exchange(ref stopped, 1) != 0) return;
        try { stop.Cancel(); }
        catch (ObjectDisposedException) { }
        Task? running = worker;
        if (running == null) return;
        try
        {
            if (!running.Wait(StopWaitMilliseconds)) Trace("live-preview stop-timeout");
        }
        catch (AggregateException error) { Trace("live-preview worker-failed error=" + error.InnerException?.GetType().Name); }
    }

    public void Dispose()
    {
        Stop();
        if (worker == null || worker.IsCompleted) stop.Dispose();
    }

    private void Loop()
    {
        CancellationToken token = stop.Token;
        int failures = 0, lastBytes = 0;
        while (!token.IsCancellationRequested && failures < MaximumFailures)
        {
            if (token.WaitHandle.WaitOne(intervalMilliseconds)) break;
            int available = buffer.Bytes;
            if (available < MinimumBytes || available - lastBytes < MinimumNewBytes) continue;
            lastBytes = available;
            string path = Path.Combine(directory, RecordingHygiene.FilePrefix + Guid.NewGuid().ToString("N") + RecordingHygiene.FileExtension);
            var clock = Stopwatch.StartNew();
            try
            {
                LiveAudioBuffer.WriteWave(path, buffer.SnapshotTail(WindowBytes));
                TranscriptionResult result = run(path, token);
                Passes++;
                if (token.IsCancellationRequested) break;
                Trace("live-preview pass=" + Passes + " ms=" + clock.ElapsedMilliseconds + " status=" + result.Status);
                if (result.Status == TranscriptionStatus.Succeeded && !string.IsNullOrWhiteSpace(result.Text))
                {
                    show(result.Text);
                    Shown++;
                }
                else if (result.Status != TranscriptionStatus.EmptyTranscript && result.Status != TranscriptionStatus.Cancelled) failures++;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { break; }
            catch (Exception error) when (!(error is OutOfMemoryException || error is StackOverflowException))
            {
                failures++;
                Trace("live-preview failed error=" + error.GetType().Name);
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                { RecordingHygiene.ReportFailure("Live preview cleanup", error); }
            }
        }
        if (failures >= MaximumFailures) Trace("live-preview gave-up failures=" + failures);
    }

    private void Trace(string message)
    {
        try { trace?.Invoke(message); }
        catch (Exception) { }
    }
}
