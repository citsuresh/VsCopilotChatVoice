using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace VsCopilotChatVoice.Capture
{
    public enum CaptureState { Idle, Starting, Recording, Stopping, Completed, Cancelled, Failed }
    public enum CaptureStopReason { Requested, DurationLimit, ByteLimit }

    public sealed class CaptureResult
    {
        internal CaptureResult(int bytes, double rms, double peak, CaptureStopReason reason)
        {
            Bytes = bytes; Rms = rms; Peak = peak; StopReason = reason;
        }
        public int Bytes { get; }
        public TimeSpan Duration => TimeSpan.FromTicks((long)Bytes * TimeSpan.TicksPerSecond / CaptureSession.BytesPerSecond);
        public double Rms { get; }
        public double Peak { get; }
        public CaptureStopReason StopReason { get; }
    }

    public sealed class CaptureSession : IDisposable
    {
        public const int SampleRate = 16000;
        public const int BytesPerSecond = SampleRate * 2;
        private const long LevelStaleMilliseconds = 500;
        private readonly object gate = new object();
        private readonly LevelMeter meter = new LevelMeter();
        private long lastDataMilliseconds = long.MinValue;
        private readonly IAudioSource source;
        private readonly string path;
        private readonly TimeSpan maximumDuration;
        private readonly int byteLimit;
        private readonly CaptureStopReason byteLimitReason;
        private readonly ManualResetEventSlim stopRequested = new ManualResetEventSlim();
        private readonly ManualResetEventSlim sourceStopped = new ManualResetEventSlim();
        private readonly TaskCompletionSource<CaptureResult> completion =
            new TaskCompletionSource<CaptureResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        private Task? driver;
        private PcmWaveWriter? writer;
        private CaptureState state;
        private CaptureStopReason stopReason;
        private Exception? failure;
        private bool cancelled;
        private bool expectedStop;
        private bool retired;
        private bool disposed;
        private bool cleanupCompleted;
        private bool ownsWaveFile;

        internal bool OwnsWaveFile { get { lock (gate) return ownsWaveFile; } }
        internal bool NativeCleanupPending { get { lock (gate) return driver != null && !driver.IsCompleted; } }

        public CaptureSession(IAudioSource source, string wavePath, TimeSpan maximumDuration, int maximumBytes)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(wavePath) || !Path.IsPathRooted(wavePath))
                throw new ArgumentException("An absolute caller-owned WAV path is required.", nameof(wavePath));
            if (maximumDuration <= TimeSpan.Zero || maximumDuration > TimeSpan.FromMinutes(5))
                throw new ArgumentOutOfRangeException(nameof(maximumDuration));
            int durationBytes = checked((int)(maximumDuration.Ticks * SampleRate / TimeSpan.TicksPerSecond) * 2);
            if (durationBytes < 2) throw new ArgumentOutOfRangeException(nameof(maximumDuration));
            if (maximumBytes < 2 || maximumBytes % 2 != 0 || maximumBytes > BytesPerSecond * 300)
                throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            this.source = source;
            path = Path.GetFullPath(wavePath);
            this.maximumDuration = maximumDuration;
            byteLimit = Math.Min(durationBytes, maximumBytes);
            byteLimitReason = maximumBytes < durationBytes ? CaptureStopReason.ByteLimit : CaptureStopReason.DurationLimit;
            source.Ready += OnReady;
            source.DataAvailable += OnData;
            source.Stopped += OnStopped;
        }

        // Optional, opt-in live transcript: a copy of every accepted sample, set before Start. Never written to disk by the session.
        internal LiveAudioBuffer? Live { get; set; }

        internal Func<long> ClockMilliseconds { get; set; } = () => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency;

        public CaptureState State { get { lock (gate) return state; } }

        // Smoothed 0..1 microphone level for UI feedback. Zero unless actually recording and
        // receiving data, so a stalled device does not leave a frozen level on screen.
        public double Level
        {
            get
            {
                lock (gate)
                {
                    if (state != CaptureState.Recording || lastDataMilliseconds == long.MinValue) return 0;
                    return ClockMilliseconds() - lastDataMilliseconds > LevelStaleMilliseconds ? 0 : meter.Value;
                }
            }
        }
        public Task<CaptureResult> Completion => completion.Task;

        public void Start()
        {
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException(nameof(CaptureSession));
                if (state != CaptureState.Idle) throw new InvalidOperationException("A capture session can start only once.");
                state = CaptureState.Starting;
                driver = Task.Factory.StartNew(RunDriver, CancellationToken.None,
                    TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
        }

        public void Stop()
        {
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException(nameof(CaptureSession));
                if (state == CaptureState.Idle) throw new InvalidOperationException("Capture has not started.");
                RequestStop(CaptureStopReason.Requested);
            }
        }

        private void RequestStop(CaptureStopReason reason)
        {
            if (state != CaptureState.Starting && state != CaptureState.Recording) return;
            stopReason = reason;
            state = CaptureState.Stopping;
            stopRequested.Set();
        }

        public void Cancel()
        {
            lock (gate)
            {
                if (state == CaptureState.Completed || state == CaptureState.Failed || state == CaptureState.Cancelled) return;
                cancelled = true;
                state = CaptureState.Cancelled;
                stopRequested.Set();
                if (driver == null)
                    driver = Task.Factory.StartNew(RunDriver, CancellationToken.None,
                        TaskCreationOptions.LongRunning, TaskScheduler.Default);
            }
        }

        private void OnReady(object? sender, EventArgs args)
        {
            lock (gate)
                if (!retired && state == CaptureState.Starting) state = CaptureState.Recording;
        }

        private void OnData(object? sender, PcmDataEventArgs args)
        {
            lock (gate)
            {
                if (retired || state != CaptureState.Recording || writer == null) return;
                if (args.Buffer == null || args.Count < 0 || args.Count > args.Buffer.Length ||
                    args.Count > 65536 || args.Count % 2 != 0)
                {
                    RecordFailure(new InvalidDataException("Capture returned invalid or oversized PCM16 data."));
                    return;
                }
                try
                {
                    int count = Math.Min(args.Count, byteLimit - writer.Bytes);
                    writer.Append(args.Buffer, count);
                    Live?.Append(args.Buffer, count);
                    meter.Update(args.Buffer, count);
                    lastDataMilliseconds = ClockMilliseconds();
                    if (writer.Bytes == byteLimit) RequestStop(byteLimitReason);
                }
                catch (Exception error) { RecordFailure(error); }
            }
        }

        private void OnStopped(object? sender, AudioStoppedEventArgs args)
        {
            lock (gate)
            {
                if (retired) return;
                if (args.Error != null) RecordFailure(args.Error);
                else if (!expectedStop && (state == CaptureState.Starting || state == CaptureState.Recording))
                    RecordFailure(new IOException("The microphone stopped before a stop request."));
                sourceStopped.Set();
            }
        }

        private void RecordFailure(Exception error)
        {
            failure = failure == null ? error : new AggregateException(failure, error);
            state = CaptureState.Failed;
            stopRequested.Set();
        }

        private void RunDriver()
        {
            FileStream? stream = null;
            bool ownsFile = false;
            bool attemptedStart = false;
            var clock = Stopwatch.StartNew();
            try
            {
                lock (gate)
                {
                    if (!cancelled)
                    {
                        stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                        ownsWaveFile = true;
                        ownsFile = true;
                        writer = new PcmWaveWriter(stream);
                        attemptedStart = !stopRequested.IsSet;
                    }
                }
                if (attemptedStart)
                {
                    source.Start();
                    TimeSpan remaining = maximumDuration - clock.Elapsed;
                    if (remaining <= TimeSpan.Zero || !stopRequested.Wait(remaining))
                        lock (gate) RequestStop(CaptureStopReason.DurationLimit);
                }
            }
            catch (Exception error) { lock (gate) RecordFailure(error); }
            finally
            {
                if (attemptedStart)
                {
                    try
                    {
                        lock (gate) expectedStop = true;
                        source.Stop();
                        if (!sourceStopped.Wait(TimeSpan.FromSeconds(2)))
                            throw new TimeoutException("The microphone did not acknowledge capture stop within two seconds.");
                    }
                    catch (Exception error) { lock (gate) RecordFailure(error); }
                }
                lock (gate) retired = true;
                try { source.Ready -= OnReady; }
                catch (Exception error) { lock (gate) RecordFailure(error); }
                try { source.DataAvailable -= OnData; }
                catch (Exception error) { lock (gate) RecordFailure(error); }
                try { source.Stopped -= OnStopped; }
                catch (Exception error) { lock (gate) RecordFailure(error); }
                try { source.Dispose(); }
                catch (Exception error) { lock (gate) RecordFailure(error); }

                lock (gate)
                {
                    CaptureResult? result = null;
                    try
                    {
                        if (!cancelled && failure == null && writer != null)
                        {
                            writer.Complete();
                            result = new CaptureResult(writer.Bytes, writer.Rms, writer.Peak, stopReason);
                        }
                    }
                    catch (Exception error) { RecordFailure(error); }
                    finally { writer = null; }
                    try { stream?.Dispose(); }
                    catch (Exception error) { RecordFailure(error); }
                    if (ownsFile && (cancelled || failure != null))
                    {
                        try { File.Delete(path); }
                        catch (Exception error) { RecordFailure(error); }
                    }
                    if (failure != null) { state = CaptureState.Failed; completion.TrySetException(failure); }
                    else if (cancelled) { state = CaptureState.Cancelled; completion.TrySetCanceled(); }
                    else if (result != null) { state = CaptureState.Completed; completion.TrySetResult(result); }
                    else { state = CaptureState.Failed; completion.TrySetException(new InvalidOperationException("Capture produced no result.")); }
                }
            }
        }

        public void Dispose()
        {
            Task running;
            lock (gate)
            {
                if (cleanupCompleted) return;
                disposed = true;
                Cancel();
                running = driver ?? throw new InvalidOperationException("Capture cleanup was not scheduled.");
            }
            // Must outlast a stalled microphone startup (WaveInAudioSource.DefaultStartupTimeout) plus the stop acknowledgement.
            if (!running.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("Capture cleanup is still running; native audio calls cannot be forcibly interrupted.");
            lock (gate)
            {
                if (cleanupCompleted) return;
                stopRequested.Dispose();
                sourceStopped.Dispose();
                cleanupCompleted = true;
            }
            if (completion.Task.IsFaulted) completion.Task.GetAwaiter().GetResult();
        }
    }
}