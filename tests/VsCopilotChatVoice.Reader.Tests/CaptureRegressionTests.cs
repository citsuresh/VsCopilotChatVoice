using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using VsCopilotChatVoice.Capture;

internal static class CaptureRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    private static void Wait(Func<bool> condition, string description)
    {
        Check(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(4)), description);
    }

    private static void Reject<T>(Action action, string description) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, description); return; }
        throw new InvalidOperationException(description);
    }

    private sealed class Source : IAudioSource
    {
        public event EventHandler Ready;
        public event EventHandler<PcmDataEventArgs> DataAvailable;
        public event EventHandler<AudioStoppedEventArgs> Stopped;
        internal readonly ManualResetEventSlim Entered = new ManualResetEventSlim();
        internal readonly ManualResetEventSlim ContinueStart = new ManualResetEventSlim(true);
        internal bool AutoReady = true, AcknowledgeStop = true;
        internal byte[] StartupData;
        internal Exception StartError, StopError, DisposeError, StoppedError;
        internal int Starts, Stops, Disposals, StartThread, StopThread, DisposeThread;
        private EventHandler lateReady;
        private EventHandler<PcmDataEventArgs> lateData;
        private EventHandler<AudioStoppedEventArgs> lateStopped;

        public void Start()
        {
            StartThread = Thread.CurrentThread.ManagedThreadId;
            Interlocked.Increment(ref Starts);
            lateReady = Ready; lateData = DataAvailable; lateStopped = Stopped;
            Entered.Set();
            if (!ContinueStart.Wait(TimeSpan.FromSeconds(3))) throw new TimeoutException("Synthetic startup was not released.");
            if (StartError != null) throw StartError;
            if (AutoReady) SignalReady();
            if (StartupData != null) Emit(StartupData);
        }
        internal void SignalReady() { Ready?.Invoke(this, EventArgs.Empty); }
        internal void Emit(byte[] bytes, int? count = null) { DataAvailable?.Invoke(this, new PcmDataEventArgs(bytes, count ?? bytes.Length)); }
        internal void End(Exception error = null) { Stopped?.Invoke(this, new AudioStoppedEventArgs(error)); }
        internal void Late()
        {
            lateReady?.Invoke(this, EventArgs.Empty);
            lateData?.Invoke(this, new PcmDataEventArgs(Pcm(1, 2), 4));
            lateStopped?.Invoke(this, new AudioStoppedEventArgs(new IOException("Obsolete source failure")));
        }
        public void Stop()
        {
            StopThread = Thread.CurrentThread.ManagedThreadId;
            Interlocked.Increment(ref Stops);
            if (StopError != null) throw StopError;
            if (AcknowledgeStop) End(StoppedError);
        }
        public void Dispose()
        {
            DisposeThread = Thread.CurrentThread.ManagedThreadId;
            Interlocked.Increment(ref Disposals);
            if (DisposeError != null) throw DisposeError;
        }
        internal void ReleaseTestHandles() { Entered.Dispose(); ContinueStart.Dispose(); }
    }

    private static byte[] Pcm(params short[] values)
    {
        byte[] bytes = new byte[values.Length * 2];
        for (int i = 0; i < values.Length; i++)
        {
            bytes[i * 2] = unchecked((byte)values[i]);
            bytes[i * 2 + 1] = unchecked((byte)(values[i] >> 8));
        }
        return bytes;
    }

    private static CaptureResult Finish(CaptureSession session)
    {
        Wait(() => session.Completion.IsCompleted, "Capture completion exceeded the test deadline.");
        return session.Completion.GetAwaiter().GetResult();
    }

    private static void Wave(string path, byte[] expected)
    {
        using (var stream = File.OpenRead(path))
        using (var reader = new BinaryReader(stream))
        {
            Check(stream.Length == expected.Length + 44, "WAV has an incorrect total size.");
            Check(Encoding.ASCII.GetString(reader.ReadBytes(4)) == "RIFF", "WAV RIFF signature is incorrect.");
            Check(reader.ReadInt32() == expected.Length + 36, "WAV RIFF length was not finalized.");
            Check(Encoding.ASCII.GetString(reader.ReadBytes(8)) == "WAVEfmt ", "WAV format signature is incorrect.");
            Check(reader.ReadInt32() == 16 && reader.ReadInt16() == 1 && reader.ReadInt16() == 1, "WAV is not mono PCM.");
            Check(reader.ReadInt32() == 16000 && reader.ReadInt32() == 32000, "WAV sample/byte rate is incorrect.");
            Check(reader.ReadInt16() == 2 && reader.ReadInt16() == 16, "WAV sample alignment/depth is incorrect.");
            Check(Encoding.ASCII.GetString(reader.ReadBytes(4)) == "data" && reader.ReadInt32() == expected.Length, "WAV data size was not finalized.");
            Check(reader.ReadBytes(expected.Length).SequenceEqual(expected), "WAV PCM payload changed.");
        }
        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
    }

    private static void Lifecycle(string root)
    {
        string path = Path.Combine(root, "lifecycle.wav");
        var source = new Source();
        using (var session = new CaptureSession(source, path, TimeSpan.FromSeconds(3), 96000))
        {
            Check(session.State == CaptureState.Idle && !session.Completion.IsCompleted, "Initial capture state is incorrect.");
            Reject<InvalidOperationException>(session.Stop, "Stop before Start was accepted.");
            session.Start();
            Wait(() => session.State == CaptureState.Recording, "Capture never became ready.");
            Reject<InvalidOperationException>(session.Start, "Duplicate capture Start was accepted.");
            Reject<IOException>(() => { using (File.OpenRead(path)) { } }, "Active WAV is not exclusively owned.");
            byte[] first = Pcm(0, 16384, -16384), second = Pcm(short.MinValue, short.MaxValue);
            source.Emit(first); source.Emit(second);
            session.Stop(); session.Stop();
            CaptureResult result = Finish(session);
            double last = 32767 / 32768.0;
            Check(result.Bytes == 10 && Math.Abs(result.Duration.TotalSeconds - 10 / 32000.0) < 0.000001, "Capture byte/duration statistics are incorrect.");
            Check(Math.Abs(result.Rms - Math.Sqrt((1.5 + last * last) / 5)) < 0.0000001 && result.Peak == 1, "Aggregate RMS/peak normalization is incorrect.");
            Check(result.StopReason == CaptureStopReason.Requested && session.State == CaptureState.Completed, "Normal stop did not complete.");
            source.Late(); session.Cancel(); session.Stop();
            Check(session.State == CaptureState.Completed && ReferenceEquals(result, Finish(session)), "Late callbacks changed a completed result.");
            Wave(path, first.Concat(second).ToArray());
        }
        Check(source.Starts == 1 && source.Stops == 1 && source.Disposals == 1, "Source lifetime calls were duplicated.");
        Check(source.StartThread == source.StopThread && source.StopThread == source.DisposeThread && source.StartThread != Thread.CurrentThread.ManagedThreadId,
            "Capture source ownership was not serialized on its external driver.");
        source.ReleaseTestHandles(); File.Delete(path);
    }

    // Models NAudio 2.1.0 WaveInEvent: StartRecording only queues the loop, StopRecording before loop
    // entry is overwritten when the loop unconditionally sets Capturing, and only a running loop acknowledges stop.
    private sealed class DeferredLoopRecorder : IWaveIn
    {
        private readonly object gate = new object();
        private readonly ManualResetEventSlim release = new ManualResetEventSlim();
        private string state = "Stopped";
        private bool stopAcknowledged;
        internal bool NeverEnterLoop, ThrowOnStart, FailStartup;
        internal int Disposals;
        public WaveFormat WaveFormat { get; set; } = new WaveFormat(16000, 16, 1);
        public event EventHandler<WaveInEventArgs> DataAvailable;
        public event EventHandler<StoppedEventArgs> RecordingStopped;
        internal void ReleaseLoop() { release.Set(); }
        public void StartRecording()
        {
            lock (gate) state = "Starting";
            if (ThrowOnStart) throw new IOException("Synthetic waveIn open failure.");
            if (FailStartup)
            {
                Task.Run(() => RecordingStopped?.Invoke(this, new StoppedEventArgs(new IOException("Synthetic startup device failure."))));
                return;
            }
            Task.Run(() =>
            {
                if (NeverEnterLoop || !release.Wait(TimeSpan.FromSeconds(5))) return;
                lock (gate) state = "Capturing";
                byte[] bytes = Pcm(7, 8);
                DataAvailable?.Invoke(this, new WaveInEventArgs(bytes, bytes.Length));
                bool stop = SpinWait.SpinUntil(() => { lock (gate) return state == "Stopping"; }, TimeSpan.FromSeconds(4));
                if (stop) { lock (gate) stopAcknowledged = true; RecordingStopped?.Invoke(this, new StoppedEventArgs()); }
            });
        }
        public void StopRecording() { lock (gate) { if (state != "Capturing") state = "Stopped"; else state = "Stopping"; } }
        internal bool Acknowledged { get { lock (gate) return stopAcknowledged; } }
        public void Dispose() { Interlocked.Increment(ref Disposals); release.Dispose(); }
    }

    private static void DeferredLoop(string root)
    {
        foreach (bool cancel in new[] { false, true })
        {
            string path = Path.Combine(root, cancel ? "deferred-cancel.wav" : "deferred-stop.wav");
            var recorder = new DeferredLoopRecorder();
            var source = new WaveInAudioSource(() => recorder, TimeSpan.FromSeconds(2));
            var watch = Stopwatch.StartNew();
            using (var session = new CaptureSession(source, path, TimeSpan.FromSeconds(3), 96000))
            {
                session.Start();
                Thread.Sleep(100);
                Check(session.State == CaptureState.Starting, "Deferred recorder was reported ready before its loop entered.");
                if (cancel) session.Cancel(); else session.Stop();
                Thread.Sleep(100);
                recorder.ReleaseLoop();
                if (cancel) Reject<OperationCanceledException>(() => Finish(session), "Deferred cancellation yielded a result.");
                else Check(Finish(session).Bytes <= 4, "Deferred stop recorded unexpected audio.");
            }
            Check(watch.Elapsed < TimeSpan.FromSeconds(1.5), "Early stop waited for the stop-acknowledgement timeout.");
            Check(recorder.Acknowledged && recorder.Disposals == 1, "Deferred loop was not stopped and disposed exactly once.");
            Check(cancel ? !File.Exists(path) : File.Exists(path), "Deferred capture file ownership was incorrect.");
            if (File.Exists(path)) File.Delete(path);
        }

        var silent = new DeferredLoopRecorder { NeverEnterLoop = true };
        string silentPath = Path.Combine(root, "deferred-never.wav");
        var silentSource = new WaveInAudioSource(() => silent, TimeSpan.FromMilliseconds(300));
        var silentSession = new CaptureSession(silentSource, silentPath, TimeSpan.FromSeconds(3), 96000);
        silentSession.Start();
        Reject<TimeoutException>(() => Finish(silentSession), "A recorder that never entered its loop did not fail startup with its own cause.");
        Reject<TimeoutException>(silentSession.Dispose, "Startup timeout was hidden by disposal.");
        Check(!File.Exists(silentPath) && silent.Disposals == 1, "Failed startup left a WAV or an undisposed recorder.");

        // The production startup limit must tolerate a slow redirected microphone (first buffer after about 2.5 s over Remote Desktop).
        Check(WaveInAudioSource.DefaultStartupTimeout >= TimeSpan.FromSeconds(5), "The default microphone startup limit is too short for a redirected microphone.");
        // With a two-second startup limit the stop must not add a second timeout wait.
        var slow = new DeferredLoopRecorder { NeverEnterLoop = true };
        string slowPath = Path.Combine(root, "deferred-default.wav");
        var slowSession = new CaptureSession(new WaveInAudioSource(() => slow, TimeSpan.FromSeconds(2)), slowPath, TimeSpan.FromSeconds(5), 96000);
        var slowWatch = Stopwatch.StartNew();
        slowSession.Start();
        Reject<TimeoutException>(() => Finish(slowSession), "Default startup timeout was not the reported cause.");
        Check(slowWatch.Elapsed < TimeSpan.FromSeconds(3.5), "Failed startup also waited for a stop-acknowledgement timeout.");
        Reject<TimeoutException>(slowSession.Dispose, "Default startup timeout was hidden by disposal.");
        Check(!File.Exists(slowPath) && slow.Disposals == 1, "Default failed startup left a WAV or an undisposed recorder.");

        foreach (bool open in new[] { true, false })
        {
            var broken = new DeferredLoopRecorder { ThrowOnStart = open, FailStartup = !open };
            string brokenPath = Path.Combine(root, open ? "deferred-open.wav" : "deferred-device.wav");
            var brokenSession = new CaptureSession(new WaveInAudioSource(() => broken, TimeSpan.FromSeconds(2)), brokenPath, TimeSpan.FromSeconds(5), 96000);
            var brokenWatch = Stopwatch.StartNew();
            brokenSession.Start();
            Action finish = () => Finish(brokenSession);
            // A device failure during startup is reported together with the startup failure it caused.
            if (open) Reject<IOException>(finish, "Startup failure cause was lost.");
            else Reject<AggregateException>(finish, "Startup device failure cause was lost.");
            Check(brokenWatch.Elapsed < TimeSpan.FromSeconds(1.5), "Startup failure waited for a timeout.");
            if (open) Reject<IOException>(brokenSession.Dispose, "Startup failure was hidden by disposal.");
            else Reject<AggregateException>(brokenSession.Dispose, "Startup device failure was hidden by disposal.");
            Check(!File.Exists(brokenPath) && broken.Disposals == 1, "Startup failure left a WAV or an undisposed recorder.");
        }
    }

    private static void StartupRace(string root, bool cancel)
    {
        string path = Path.Combine(root, cancel ? "cancel-start.wav" : "stop-start.wav");
        var source = new Source { AutoReady = false };
        source.ContinueStart.Reset();
        using (var session = new CaptureSession(source, path, TimeSpan.FromSeconds(3), 96000))
        {
            session.Start();
            Check(source.Entered.Wait(TimeSpan.FromSeconds(2)), "Synthetic startup was not entered.");
            Check(session.State == CaptureState.Starting, "Capture was ready before source acknowledgement.");
            source.Emit(Pcm(99));
            if (cancel) session.Cancel(); else session.Stop();
            source.SignalReady(); source.Emit(Pcm(99));
            Check(session.State == (cancel ? CaptureState.Cancelled : CaptureState.Stopping), "Late readiness revived a stopped/cancelled start.");
            source.ContinueStart.Set();
            if (cancel)
            {
                Reject<OperationCanceledException>(() => Finish(session), "Startup cancellation yielded a result.");
                Check(!File.Exists(path), "Cancelled startup retained its WAV.");
            }
            else
            {
                Check(Finish(session).Bytes == 0, "Data before readiness or after stop entered the WAV.");
                Wave(path, new byte[0]); File.Delete(path);
            }
            source.Late();
            Check(session.State == (cancel ? CaptureState.Cancelled : CaptureState.Completed), "Late startup callbacks altered terminal state.");
        }
        Check(source.Stops == 1 && source.Disposals == 1, "Startup race did not stop/dispose its source exactly once.");
        source.ReleaseTestHandles();
    }

    private static void Cancellation(string root)
    {
        foreach (bool start in new[] { false, true })
        {
            string path = Path.Combine(root, start ? "cancel-record.wav" : "cancel-idle.wav");
            var source = new Source();
            var session = new CaptureSession(source, path, TimeSpan.FromSeconds(3), 96000);
            if (start)
            {
                session.Start(); Wait(() => session.State == CaptureState.Recording, "Cancellation fixture never became ready.");
                source.Emit(Pcm(100, 200));
            }
            session.Cancel(); session.Cancel();
            Reject<OperationCanceledException>(() => Finish(session), "Cancellation returned a capture result.");
            Check(!File.Exists(path) && session.State == CaptureState.Cancelled, "Cancellation did not remove the owned file.");
            source.Late(); session.Dispose(); session.Dispose();
            Check(source.Disposals == 1 && source.Stops == (start ? 1 : 0), "Cancellation leaked or double-disposed a source.");
            Reject<ObjectDisposedException>(session.Start, "Disposed capture restarted.");
            source.ReleaseTestHandles();
        }
        var disposedSource = new Source();
        string disposedPath = Path.Combine(root, "dispose-record.wav");
        var active = new CaptureSession(disposedSource, disposedPath, TimeSpan.FromSeconds(3), 96000);
        active.Start(); Wait(() => active.State == CaptureState.Recording, "Dispose fixture never became ready.");
        active.Dispose();
        Check(active.Completion.IsCanceled && !File.Exists(disposedPath) && disposedSource.Stops == 1, "Dispose did not cancel active capture and delete its WAV.");
        disposedSource.ReleaseTestHandles();

        string stoppingPath = Path.Combine(root, "cancel-stopping.wav");
        var stoppingSource = new Source { AcknowledgeStop = false };
        using (var stopping = new CaptureSession(stoppingSource, stoppingPath, TimeSpan.FromSeconds(3), 96000))
        {
            stopping.Start(); Wait(() => stopping.State == CaptureState.Recording, "Stopping fixture never became ready.");
            stoppingSource.Emit(Pcm(100)); stopping.Stop();
            Wait(() => stoppingSource.Stops == 1, "Source stop was not requested.");
            stopping.Cancel(); stoppingSource.End();
            Reject<OperationCanceledException>(() => Finish(stopping), "Cancellation during finalization yielded a result.");
            Check(stopping.State == CaptureState.Cancelled && !File.Exists(stoppingPath), "Cancellation during stop retained recording data.");
        }
        Check(stoppingSource.Disposals == 1, "Cancellation during stop leaked its source.");
        stoppingSource.ReleaseTestHandles();
    }

    private static void Limits(string root)
    {
        string exactPath = Path.Combine(root, "exact-duration.wav");
        var exact = new Source { StartupData = new byte[6400] };
        using (var session = new CaptureSession(exact, exactPath, TimeSpan.FromMilliseconds(100), 96000))
        {
            session.Start();
            CaptureResult result = Finish(session);
            Check(result.Bytes == 3200 && result.Duration == TimeSpan.FromMilliseconds(100) && result.StopReason == CaptureStopReason.DurationLimit,
                "Exact 100 ms sample ceiling lost samples: " + result.Bytes);
            Wave(exactPath, new byte[3200]);
        }
        exact.ReleaseTestHandles(); File.Delete(exactPath);
        foreach (bool duration in new[] { false, true })
        {
            string path = Path.Combine(root, duration ? "duration-bytes.wav" : "byte-limit.wav");
            var source = new Source();
            using (var session = new CaptureSession(source, path, TimeSpan.FromSeconds(3), duration ? 192000 : 6))
            {
                session.Start(); Wait(() => session.State == CaptureState.Recording, "Bounded capture never became ready.");
                byte[] data = duration ? new byte[64000] : Pcm(1, 2, 3, 4);
                source.Emit(data);
                if (duration) source.Emit(data);
                CaptureResult result = Finish(session);
                int expected = duration ? 96000 : 6;
                Check(result.Bytes == expected && result.StopReason == (duration ? CaptureStopReason.DurationLimit : CaptureStopReason.ByteLimit),
                    "Capture ceiling/reason was not enforced exactly: bytes=" + result.Bytes + ", reason=" + result.StopReason + ", expected=" + expected);
                Wave(path, duration ? new byte[expected] : data.Take(expected).ToArray());
            }
            Check(source.Stops == 1 && source.Disposals == 1, "Ceiling did not retire its source.");
            source.ReleaseTestHandles(); File.Delete(path);
        }
        string timedPath = Path.Combine(root, "timed.wav");
        var timed = new Source();
        var timer = Stopwatch.StartNew();
        using (var session = new CaptureSession(timed, timedPath, TimeSpan.FromMilliseconds(100), 96000))
        {
            session.Start();
            CaptureResult result = Finish(session);
            Check(result.StopReason == CaptureStopReason.DurationLimit && result.Bytes == 0 && result.Rms == 0 && result.Peak == 0 && timer.Elapsed < TimeSpan.FromSeconds(2), "Silent source bypassed the duration watchdog.");
        }
        Check(timed.Disposals == 1, "Duration watchdog leaked a source.");
        timed.ReleaseTestHandles(); File.Delete(timedPath);
    }

    private static void Failure(string root, string name, Action<Source> configure, Action<Source> trigger = null)
    {
        string path = Path.Combine(root, name + ".wav");
        var source = new Source(); configure(source);
        var session = new CaptureSession(source, path, TimeSpan.FromSeconds(3), 96000);
        session.Start();
        if (trigger != null)
        {
            Wait(() => session.State == CaptureState.Recording, "Failure fixture never became ready.");
            trigger(source);
        }
        Wait(() => session.Completion.IsCompleted, "Failed capture did not complete cleanup.");
        Check(session.Completion.IsFaulted && session.State == CaptureState.Failed && !File.Exists(path), "Failure was hidden or retained recording data.");
        Reject<Exception>(() => session.Completion.GetAwaiter().GetResult(), "Capture failure was not observable.");
        Reject<Exception>(session.Dispose, "Dispose hid capture cleanup failure.");
        Check(source.Disposals == 1, "Failed capture leaked its source.");
        source.ReleaseTestHandles();
    }

    private static void Failures(string root)
    {
        Failure(root, "start-fail", s => s.StartError = new IOException("Device unavailable"));
        Failure(root, "spontaneous", s => { }, s => s.End());
        Failure(root, "device-fail", s => { }, s => s.End(new IOException("Device lost")));
        Failure(root, "stopped-error", s => s.StoppedError = new IOException("Stop acknowledgement failed"), s => s.End());
        Failure(root, "stop-fail", s => s.StopError = new IOException("Stop failed"), s => s.End());
        Failure(root, "dispose-fail", s => s.DisposeError = new IOException("Dispose failed"), s => s.End());
        foreach (int count in new[] { -2, 1, 4, 65538 })
            Failure(root, "invalid-" + count, s => { }, s => s.Emit(new byte[count == 65538 ? count : 2], count));

        var combined = new Source { StartError = new IOException("start-cause"), StopError = new IOException("stop-cause"), DisposeError = new IOException("dispose-cause") };
        var session = new CaptureSession(combined, Path.Combine(root, "combined.wav"), TimeSpan.FromSeconds(3), 96000);
        session.Start(); Wait(() => session.Completion.IsCompleted, "Combined failure never completed.");
        string diagnostic = session.Completion.Exception.ToString();
        Check(diagnostic.Contains("start-cause") && diagnostic.Contains("stop-cause") && diagnostic.Contains("dispose-cause"), "Cleanup masked an earlier capture failure.");
        Reject<Exception>(session.Dispose, "Combined cleanup error was hidden."); combined.ReleaseTestHandles();

        var unresponsive = new Source { AcknowledgeStop = false };
        string path = Path.Combine(root, "stop-timeout.wav");
        var timeout = new CaptureSession(unresponsive, path, TimeSpan.FromSeconds(3), 96000);
        timeout.Start(); Wait(() => timeout.State == CaptureState.Recording, "Timeout fixture never became ready.");
        var watch = Stopwatch.StartNew(); timeout.Stop();
        Reject<TimeoutException>(() => Finish(timeout), "Missing stop acknowledgement was not a timeout.");
        Check(watch.Elapsed >= TimeSpan.FromMilliseconds(1800) && watch.Elapsed < TimeSpan.FromSeconds(4) && !File.Exists(path), "Stop timeout cleanup was not bounded/destructive only to its recording.");
        Reject<TimeoutException>(timeout.Dispose, "Timeout failure was hidden by disposal.");
        Check(unresponsive.Disposals == 1, "Unresponsive source was not disposed."); unresponsive.ReleaseTestHandles();
    }

    private static void Validation(string root)
    {
        var source = new Source();
        string path = Path.Combine(root, "validation.wav");
        Reject<ArgumentNullException>(() => new CaptureSession(null, path, TimeSpan.FromSeconds(1), 2), "Null source accepted.");
        Reject<ArgumentException>(() => new CaptureSession(source, "relative.wav", TimeSpan.FromSeconds(1), 2), "Relative recording path accepted.");
        foreach (TimeSpan duration in new[] { TimeSpan.Zero, TimeSpan.FromMinutes(6), TimeSpan.FromTicks(1) })
            Reject<ArgumentOutOfRangeException>(() => new CaptureSession(source, path, duration, 2), "Invalid duration accepted.");
        foreach (int bytes in new[] { 0, 1, 3, 9600002 })
            Reject<ArgumentOutOfRangeException>(() => new CaptureSession(source, path, TimeSpan.FromSeconds(1), bytes), "Invalid byte ceiling accepted.");
        source.ReleaseTestHandles();
        File.WriteAllText(path, "existing-owner");
        var existingSource = new Source();
        var session = new CaptureSession(existingSource, path, TimeSpan.FromSeconds(1), 32000);
        session.Start(); Reject<IOException>(() => Finish(session), "Existing caller file was overwritten.");
        Check(File.ReadAllText(path) == "existing-owner" && existingSource.Starts == 0, "Failed file acquisition changed somebody else's data or opened the source.");
        Reject<IOException>(session.Dispose, "Existing-file failure was hidden.");
        existingSource.ReleaseTestHandles(); File.Delete(path);
    }

    private static byte[] Constant(short value, int samples)
    {
        short[] values = new short[samples];
        for (int i = 0; i < samples; i++) values[i] = value;
        return Pcm(values);
    }

    private static void Levels(string root)
    {
        Check(LevelMeter.Measure(null, 0) == 0 && LevelMeter.Measure(new byte[4], 0) == 0 && LevelMeter.Measure(new byte[4], 1) == 0, "Empty or short PCM must measure zero.");
        Check(LevelMeter.Measure(new byte[4], 6) == 0, "A count beyond the buffer must measure zero, not throw.");
        Check(LevelMeter.Measure(Constant(0, 160), 320) == 0, "Digital silence must measure zero.");
        Check(LevelMeter.Measure(Constant(short.MaxValue, 160), 320) > 0.999 && LevelMeter.Measure(Constant(short.MinValue, 160), 320) == 1, "Full scale must measure one.");
        Check(Math.Abs(LevelMeter.Measure(Constant(1638, 160), 320) - (20 * Math.Log10(1638 / 32768.0) + 60) / 60) < 0.0001, "Level is not mapped through dBFS.");
        Check(LevelMeter.Measure(Constant(16, 160), 320) == 0 && LevelMeter.Measure(Constant(33, 160), 320) > 0, "The -60 dBFS floor is incorrect.");
        Check(LevelMeter.Measure(Constant(8000, 161), 320) == LevelMeter.Measure(Constant(8000, 160), 320), "Bytes beyond count influenced the level.");

        var meter = new LevelMeter();
        byte[] loud = Constant(16384, 160), quiet = Constant(0, 160);
        double previous = 0;
        for (int i = 0; i < 10; i++)
        {
            double next = meter.Update(loud, 320);
            Check(next > previous && next <= 1, "Level did not rise monotonically toward the target.");
            previous = next;
        }
        double peak = meter.Value;
        Check(peak > 0.5, "Attack is too slow to follow speech.");
        meter.Update(quiet, 320);
        Check(meter.Value < peak && meter.Value > 0, "Release should fall gradually, not drop instantly.");
        for (int i = 0; i < 400; i++) meter.Update(quiet, 320);
        Check(meter.Value == 0, "Level did not settle to exactly zero.");
        meter.Update(loud, 320); meter.Reset();
        Check(meter.Value == 0, "Reset did not clear the level.");

        string path = Path.Combine(root, "level.wav");
        var source = new Source();
        long now = 1000;
        using (var session = new CaptureSession(source, path, TimeSpan.FromSeconds(3), 96000) { ClockMilliseconds = () => Interlocked.Read(ref now) })
        {
            Check(session.Level == 0, "Level before start must be zero.");
            session.Start();
            Wait(() => session.State == CaptureState.Recording, "Level capture never became ready.");
            Check(session.Level == 0, "Level before any data must be zero.");
            source.Emit(Constant(16384, 160));
            double live = session.Level;
            Check(live > 0 && live <= 1, "Level did not follow recording data.");
            Interlocked.Exchange(ref now, 1500);
            Check(session.Level == live, "Level at the staleness limit must still be reported.");
            Interlocked.Exchange(ref now, 1501);
            Check(session.Level == 0, "A stalled microphone must not leave a frozen level.");
            source.Emit(Constant(16384, 160));
            Check(session.Level > live, "Fresh data did not restore the level.");
            byte[] odd = Constant(16384, 160);
            source.Emit(odd, 3);
            Check(session.State == CaptureState.Failed && session.Level == 0, "Invalid PCM must fail capture and report no level.");
            Reject<InvalidDataException>(() => Finish(session), "Invalid PCM failure was hidden.");
            Reject<InvalidDataException>(session.Dispose, "Invalid PCM failure was hidden on dispose.");
        }
        source.ReleaseTestHandles();
        if (File.Exists(path)) File.Delete(path);
    }

    internal static int Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "VsVoiceCapture-Test-" + Guid.NewGuid().ToString("N"));
        Exception failure = null;
        try
        {
            Directory.CreateDirectory(root);
            Validation(root); Lifecycle(root); StartupRace(root, false); StartupRace(root, true);
            DeferredLoop(root); Levels(root);
            Cancellation(root); Limits(root); Failures(root);
            Check(Directory.GetFiles(root).Length == 0, "Synthetic capture leaked recording files.");
        }
        catch (Exception error) { failure = error; }
        finally
        {
            try
            {
                if (Directory.Exists(root))
                {
                    foreach (string file in Directory.GetFiles(root)) File.Delete(file);
                    Directory.Delete(root);
                }
            }
            catch (Exception error) { failure = failure == null ? error : new AggregateException(failure, error); }
        }
        if (failure != null) { Console.Error.WriteLine("FAIL: " + failure); return 1; }
        Console.WriteLine("PASS: synthetic capture, " + assertions + " assertions; no microphone opened");
        return 0;
    }

    internal static int Hardware()
    {
        if (!string.Equals(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_CAPTURE_HW"), "1", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("FAIL: hardware capture requires VSCOPILOTCHATVOICE_CAPTURE_HW=1 and explicit user approval.");
            return 1;
        }
        string root = Path.Combine(Path.GetTempPath(), "VsVoiceCapture-Hardware-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(root, "probe.wav");
        try
        {
            CaptureResult result;
            Directory.CreateDirectory(root);
            try
            {
                using (var session = new CaptureSession(new WaveInAudioSource(), path, TimeSpan.FromSeconds(3), 96000))
                {
                    session.Start();
                    result = Finish(session);
                    Check(result.Bytes > 0 && result.Bytes <= 96000 && result.Duration <= TimeSpan.FromSeconds(3), "Hardware capture returned no audio or exceeded three seconds.");
                    Check(new FileInfo(path).Length == result.Bytes + 44, "Hardware WAV size is invalid.");
                    Check(result.Peak >= 0 && result.Peak <= 1 && result.Rms >= 0 && result.Rms <= result.Peak, "Hardware levels are invalid.");
                }
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
                Directory.Delete(root);
            }
            Console.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "durationSeconds={0:F6} bytes={1} rms={2:F6} peak={3:F6}", result.Duration.TotalSeconds, result.Bytes, result.Rms, result.Peak));
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
    }
}
