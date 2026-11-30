#nullable enable
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.InputController;
using VsCopilotChatVoice.Ipc;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.VoiceRunner;
using VsCopilotChatVoice.Transcription;

internal static class InputBackendRegressionTests
{
    private static int assertions;
    internal static int Assertions => assertions;
    private const string EnginePid = "VSCOPILOTCHATVOICE_FAKE_ENGINE_PID_FILE";
    private static string Executable => Assembly.GetExecutingAssembly().Location;
    private static int Pid => Process.GetCurrentProcess().Id;
    private static string Ownership() => @"Local\VsCopilotChatVoice.Recording.test." + Guid.NewGuid().ToString("N");
    private static void Check(bool condition, string reason)
    { Interlocked.Increment(ref assertions); if (!condition) throw new InvalidOperationException(reason); }
    private static void Wait(Func<bool> condition, string reason, int milliseconds = 6000)
    { Check(SpinWait.SpinUntil(condition, milliseconds), reason); }
    private static void Reject<T>(Action action, string reason) where T : Exception
    {
        try { action(); }
        catch (T) { Check(true, reason); return; }
        throw new InvalidOperationException(reason);
    }
    private static Task<T> Worker<T>(Func<T> action) => Task.Factory.StartNew(action,
        CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    private static T Finish<T>(Task<T> task)
    { Wait(() => task.IsCompleted, "Recording worker did not retire."); return task.GetAwaiter().GetResult(); }

    internal sealed class Source : IAudioSource
    {
        public event EventHandler? Ready;
        public event EventHandler<PcmDataEventArgs>? DataAvailable;
        public event EventHandler<AudioStoppedEventArgs>? Stopped;
        internal int Starts, Stops, Disposals;
        internal int StartupDelay;
        internal Exception? StartError, StopError, DisposeError;
        public void Start()
        {
            Interlocked.Increment(ref Starts);
            if (StartupDelay != 0) Thread.Sleep(StartupDelay);
            if (StartError != null) throw StartError;
            Ready?.Invoke(this, EventArgs.Empty);
            byte[] pcm = new byte[1600];
            for (int i = 0; i < pcm.Length; i += 2) pcm[i] = 64;
            DataAvailable?.Invoke(this, new PcmDataEventArgs(pcm, pcm.Length));
        }
        public void Stop()
        {
            Interlocked.Increment(ref Stops);
            Stopped?.Invoke(this, new AudioStoppedEventArgs(null));
            if (StopError != null) throw StopError;
        }
        public void Dispose()
        { Interlocked.Increment(ref Disposals); if (DisposeError != null) throw DisposeError; }
    }

    internal static TranscriptionRunner Engine(string root, string mode, double timeout = 12) => new TranscriptionRunner(
        new EngineConfiguration(Executable, Path.Combine(root, "model.bin"), "en") { LeadingArguments = "--fake-engine " + mode },
        TimeSpan.FromSeconds(timeout));

    private sealed class Host : IDisposable
    {
        internal readonly ConcurrentQueue<Exception> Failures = new ConcurrentQueue<Exception>();
        internal readonly ConcurrentQueue<RecordingOperation> Recordings = new ConcurrentQueue<RecordingOperation>();
        internal readonly ConcurrentQueue<Source> Sources = new ConcurrentQueue<Source>();
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        internal readonly Task Completion;
        internal bool FaultObserved;
        internal NamedPipeClientStream? Pipe;
        internal Guid Session = Guid.NewGuid();
        private readonly string root;
        private readonly int serverPid;
        private readonly bool feedback;
        internal Host(string root, string mode = "ok", int delay = 0, Exception? sourceError = null, bool connect = true, double timeout = 12, bool feedback = false)
        {
            this.root = root;
            this.feedback = feedback;
            serverPid = Pid;
            var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Completion = Task.Run(() => CaptureControllerServer.RunAsync(Pid, () =>
            {
                var source = new Source { StartupDelay = delay, StartError = sourceError };
                Sources.Enqueue(source);
                var operation = new RecordingOperation(() => source, 30, root, Ownership());
                Recordings.Enqueue(operation);
                return operation;
            }, Engine(root, mode, timeout), lifetime.Token, () => ready.TrySetResult(true), Failures.Enqueue));
            Check(ready.Task.Wait(4000), "Fake controller did not create its pipe.");
            if (connect) Connect();
        }
        internal void Connect()
        {
            Pipe = ConnectPipe(Pid, serverPid, Session, feedback: feedback);
        }
        internal void Send(InputMessageKind kind, long generation = 1, Guid? session = null) =>
            InputControllerProtocol.WriteAsync(Pipe!, new InputMessage(kind, session ?? Session, generation, Pid), CancellationToken.None).GetAwaiter().GetResult();
        internal InputMessage Read(int milliseconds = 12000)
        {
            using var deadline = new CancellationTokenSource(milliseconds);
            InputMessage message = InputControllerProtocol.ReadAsync(Pipe!, deadline.Token).GetAwaiter().GetResult();
            Check(message.Session == Session && message.Peer == serverPid, "Backend response changed origin or peer.");
            string frame = InputControllerProtocol.Format(message);
            Check(frame.Split('|').Length == (message.Kind == InputMessageKind.Level ? 6 : 5) && frame.Length <= 128 && !frame.Contains(root) && !frame.Contains("transcription"),
                "Backend frame contains data beyond bounded status fields.");
            return message;
        }
        internal void Expect(InputMessageKind kind, long generation = 1, int milliseconds = 12000)
        { InputMessage message = Read(milliseconds); Check(message.Kind == kind && message.Generation == generation, "Unexpected backend status or generation; expected " + kind + "."); }
        public void Dispose()
        {
            lifetime.Cancel();
            Pipe?.Dispose();
            Wait(() => Completion.IsCompleted, "Fake backend did not retire after disconnect.");
            try { if (!FaultObserved) Completion.GetAwaiter().GetResult(); }
            catch (Exception error) when (error is OperationCanceledException || error is IOException || error is ObjectDisposedException) { }
            Check(Recordings.All(recording => !File.Exists(recording.WavePath)), "Backend left an owned WAV after retirement.");
            lifetime.Dispose();
        }
    }

    internal static NamedPipeClientStream ConnectPipe(int owner, int server, Guid session, InputMessageKind capability = InputMessageKind.CaptureBackend, bool feedback = false)
    {
        var pipe = new NamedPipeClientStream(".", InputControllerProtocol.PipeName(owner), PipeDirection.InOut, PipeOptions.Asynchronous);
        try
        {
            pipe.Connect(4000);
            Check(PipePeerIdentity.Server(pipe) == (uint)server, "Fake controller kernel peer mismatch.");
            using var deadline = new CancellationTokenSource(4000);
            InputMessage hello = InputControllerProtocol.ReadAsync(pipe, deadline.Token).GetAwaiter().GetResult();
            Check((hello.Kind == capability || capability == InputMessageKind.CaptureBackend && hello.Kind == InputMessageKind.CaptureLevels ||
                capability == InputMessageKind.CaptureWindowMetadata && (hello.Kind == InputMessageKind.CaptureWindowLevels || hello.Kind == InputMessageKind.CaptureWindowLevelsStyle)) &&
                hello.Session == Guid.Empty && hello.Generation == 0 && hello.Peer == server,
                "Real-backend capability was mislabeled offline.");
            InputControllerProtocol.WriteAsync(pipe, new InputMessage(feedback ? InputMessageKind.BindLevels : InputMessageKind.Bind, session, 0, owner), deadline.Token).GetAwaiter().GetResult();
            InputMessage bound = InputControllerProtocol.ReadAsync(pipe, deadline.Token).GetAwaiter().GetResult();
            Check(bound.Kind == InputMessageKind.Bound && bound.Session == session && bound.Generation == 0 && bound.Peer == server,
                "Fake backend binding was not correlated.");
            return pipe;
        }
        catch { pipe.Dispose(); throw; }
    }

    private static void CaptureLevels(string root)
    {
        using var host = new Host(root, feedback: true);
        host.Send(InputMessageKind.Start);
        host.Expect(InputMessageKind.Ready);
        InputMessage level = host.Read();
        Check(level.Kind == InputMessageKind.Level && level.Generation == 1 && level.Level > 0 && level.Level <= 1000 && !level.WindowHandle.HasValue,
            "The real capture backend did not publish its synthetic source's measured amplitude.");
        Check(host.Sources.Count == 1 && host.Sources.Single().Starts == 1, "Amplitude created a second microphone source.");
        host.Send(InputMessageKind.Stop);
        InputMessage stopped;
        do { stopped = host.Read(); } while (stopped.Kind == InputMessageKind.Level);
        Check(stopped.Kind == InputMessageKind.Stopped, "Amplitude prevented capture retirement.");
        host.Expect(InputMessageKind.Complete);
        Check(host.Failures.IsEmpty && host.Sources.Single().Disposals >= 1, "Amplitude changed capture cleanup or engine completion.");
    }

    private static void Options(string controller, string root)
    {
        string[] capture = { "--capture", "--owner-pid", Pid.ToString(), "--engine", Executable, "--model", Path.Combine(root, "model.bin") };
        Check(InputControllerOptions.TryParse(new[] { "--offline", "--owner-pid", Pid.ToString() }, out var offline) && offline != null && offline.Recording == null && offline.HardwareAllowed(null), "Offline options changed.");
        Check(InputControllerOptions.TryParse(capture, out var configured) && configured?.Recording?.RecordSeconds == 30, "Explicit capture options refused.");
        foreach (string? value in new[] { null, "", "0", "true", "01", "1 ", " 1" })
            Check(configured != null && !configured.HardwareAllowed(value), "Capture hardware gate accepted a non-exact value.");
        Check(configured != null && configured.HardwareAllowed("1"), "Exact hardware gate value refused by pure policy.");
        foreach (string[] bad in new[] { Array.Empty<string>(), new[] { "--offline", "--owner-pid", "0" },
            new[] { "--offline", "--owner-pid", Pid.ToString(), "--capture" }, capture.Concat(new[] { "--offline" }).ToArray(),
            capture.Concat(new[] { "--record-seconds", "2" }).ToArray(), capture.Concat(new[] { "--timeout-seconds", "601" }).ToArray() })
            Check(!InputControllerOptions.TryParse(bad, out _), "Invalid controller options accepted.");
        foreach (string? gate in new[] { null, "0", "true" })
        {
            var start = new ProcessStartInfo(controller, string.Join(" ", capture.Select(value => "\"" + value + "\"")))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            if (gate == null) start.EnvironmentVariables.Remove(InputControllerOptions.HardwareGate);
            else start.EnvironmentVariables[InputControllerOptions.HardwareGate] = gate;
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Gated controller did not start.");
            Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
            Check(process.WaitForExit(4000), "Refused controller opened a backend or stalled.");
            Check(process.ExitCode == 2 && output.Result.Length == 0 && error.Result.Contains("requires explicit approval"), "Hardware refusal was silent or success-shaped.");
            Check(!File.Exists(Path.Combine(root, "engine.pid")), "Gate refusal ran the fake engine.");
        }
    }

    private static void SharedRecording(string root)
    {
        foreach (bool early in new[] { false, true })
        {
            var source = new Source { StartupDelay = early ? 200 : 0 };
            var operation = new RecordingOperation(() => source, 1, root, Ownership());
            var updates = new ConcurrentQueue<RecordingProgressKind>();
            if (early) operation.Stop();
            Task<int> task = Worker(() => operation.Run((wave, token) =>
            {
                Check(source.Stops == 1 && source.Disposals >= 1, "Transcription started before native capture retirement.");
                Check(File.ReadAllBytes(wave).Length == 1644, "Finalized synthetic PCM WAV has wrong size.");
                return 7;
            }, update => updates.Enqueue(update.Kind), CancellationToken.None));
            Check(Finish(task) == 7, "Shared recording changed consumer return value.");
            RecordingProgressKind[] sequence = updates.Where(kind => kind != RecordingProgressKind.Level).ToArray();
            Check(sequence.SequenceEqual(new[] { RecordingProgressKind.Ready, RecordingProgressKind.Stopped, RecordingProgressKind.Deleted }), "Shared recording status order changed.");
            Check(!File.Exists(operation.WavePath), "Successful recording WAV remained.");
            Reject<InvalidOperationException>(() => operation.Run((wave, token) => 0, update => { }, CancellationToken.None), "Recording operation was reused.");
        }
        foreach (string stage in new[] { "startup", "capture", "transcription" })
        {
            using var cancel = new CancellationTokenSource();
            var source = new Source { StartupDelay = stage == "startup" ? 250 : 0 };
            var operation = new RecordingOperation(() => source, 1, root, Ownership());
            bool transcribed = false;
            Task<int> task = Worker(() => operation.Run((wave, token) =>
            { transcribed = true; cancel.Cancel(); token.ThrowIfCancellationRequested(); return 0; }, update =>
            {
                if (stage == "capture" && update.Kind == RecordingProgressKind.Ready) cancel.Cancel();
                if (stage == "transcription" && update.Kind == RecordingProgressKind.Ready) operation.Stop();
            }, cancel.Token));
            if (stage == "startup") { Wait(() => source.Starts != 0, "Fake startup not entered."); cancel.Cancel(); }
            Reject<OperationCanceledException>(() => Finish(task), "Cancellation became successful recording.");
            Check(transcribed == (stage == "transcription") && source.Stops == 1 && source.Disposals >= 1, "Cancellation failed capture/engine sequencing.");
            Check(!File.Exists(operation.WavePath), "Cancelled WAV remained.");
        }
        string name = Ownership();
        using (var owner = new RecordingOwnership(name))
        {
            Check(owner.TryAcquire() != OwnershipResult.Busy, "Isolated ownership setup failed.");
            int constructed = 0;
            var busy = new RecordingOperation(() => { constructed++; return new Source(); }, 1, root, name);
            Reject<IOException>(() => Finish(Worker(() => busy.Run((wave, token) => 0, update => { }, CancellationToken.None))), "Contended capture was admitted.");
            Check(constructed == 0 && !File.Exists(busy.WavePath), "Contended operation constructed an audio source.");
        }
        var release = new RecordingOperation(() => new Source(), 1, root, name);
        release.Stop();
        Check(Finish(Worker(() => release.Run((wave, token) =>
        {
            using var owner = new RecordingOwnership(name);
            Check(owner.TryAcquire() != OwnershipResult.Busy, "Recording mutex remained held during transcription.");
            return 1;
        }, update => { }, CancellationToken.None))) == 1, "Ownership-release recording failed.");

        var collision = new RecordingOperation(() => new Source(), 1, root, Ownership());
        File.WriteAllText(collision.WavePath, "foreign fixture");
        Reject<IOException>(() => Finish(Worker(() => collision.Run((wave, token) => 0, update => { }, CancellationToken.None))), "Existing WAV was overwritten.");
        Check(File.ReadAllText(collision.WavePath) == "foreign fixture", "CreateNew failure deleted a foreign file.");
        File.Delete(collision.WavePath);
        foreach (string failure in new[] { "start", "stop", "dispose", "delete" })
        {
            var source = new Source { StartError = failure == "start" ? new IOException("Synthetic start failure.") : null,
                StopError = failure == "stop" ? new IOException("Synthetic stop failure.") : null,
                DisposeError = failure == "dispose" ? new IOException("Synthetic disposal failure.") : null };
            var operation = new RecordingOperation(() => source, 1, root, Ownership());
            operation.Stop();
            FileStream? locked = null;
            Task<int> task = Worker(() => operation.Run((wave, token) =>
            { if (failure == "delete") locked = File.Open(wave, FileMode.Open, FileAccess.Read, FileShare.Read); return 0; }, update => { }, CancellationToken.None));
            try
            {
                if (failure == "delete") Reject<AggregateException>(() => Finish(task), "Owned-WAV deletion failure reported success.");
                else Reject<IOException>(() => Finish(task), "Source failure reported success.");
                Check(failure == "delete" ? File.Exists(operation.WavePath) : !File.Exists(operation.WavePath), "Failure cleanup did not preserve actual file ownership.");
            }
            finally { locked?.Dispose(); File.Delete(operation.WavePath); }
        }
        string stale = Path.Combine(root, "vcv-record-" + new string('a', 32) + ".wav"), recent = Path.Combine(root, "vcv-record-" + new string('b', 32) + ".wav"), foreign = Path.Combine(root, "vcv-record-other.wav");
        foreach (string path in new[] { stale, recent, foreign }) File.WriteAllText(path, "synthetic fixture");
        File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-2)); File.SetLastWriteTimeUtc(foreign, DateTime.UtcNow.AddHours(-2));
        var sweep = new RecordingOperation(() => new Source(), 1, root, Ownership()); sweep.Stop();
        int swept = 0;
        Finish(Worker(() => sweep.Run((wave, token) => 0, update => { if (update.Kind == RecordingProgressKind.Swept) swept += update.Swept; }, CancellationToken.None)));
        Check(swept == 1 && !File.Exists(stale) && File.Exists(recent) && File.Exists(foreign), "Shared hygiene changed exact-name/one-hour protection.");
        File.Delete(recent); File.Delete(foreign);
    }

    private static void Backend(string root)
    {
        using (var host = new Host(root, connect: false))
        {
            var failures = new ConcurrentQueue<Exception>();
            using var offline = new InputControllerClient(Pid, message => { }, connected => Check(!connected, "Offline frontend connected to real backend."), failures.Enqueue);
            Task task = offline.RunAsync();
            Wait(() => task.IsCompleted, "Offline-only client did not refuse capture capability.");
            Reject<InvalidDataException>(() => task.GetAwaiter().GetResult(), "Offline-only client accepted capture capability.");
            Check(!offline.Connected && host.Recordings.IsEmpty, "Capture backend bypassed offline frontend fencing.");
        }
        foreach (bool early in new[] { false, true })
        {
            using var host = new Host(root, delay: early ? 200 : 0);
            host.Send(InputMessageKind.Start);
            if (early) host.Send(InputMessageKind.Stop);
            host.Expect(InputMessageKind.Ready);
            if (!early) host.Send(InputMessageKind.Stop);
            host.Expect(InputMessageKind.Stopped); host.Expect(InputMessageKind.Complete);
            Check(host.Failures.IsEmpty && host.Recordings.All(recording => !File.Exists(recording.WavePath)), "Completed backend retained WAV or failure.");
            host.Send(InputMessageKind.Start); host.Expect(InputMessageKind.Ignored);
            host.Send(InputMessageKind.Stop, 2); host.Expect(InputMessageKind.Ignored, 2);
            host.Send(InputMessageKind.Start, 2); host.Expect(InputMessageKind.Ready, 2);
            host.Send(InputMessageKind.Cancel, 2); host.Expect(InputMessageKind.Cancelled, 2);
        }
        using (var host = new Host(root, "delay-ok"))
        {
            host.Send(InputMessageKind.Start); host.Expect(InputMessageKind.Ready);
            var clock = Stopwatch.StartNew(); host.Send(InputMessageKind.Stop);
            host.Expect(InputMessageKind.Stopped, milliseconds: 4000);
            Check(clock.ElapsedMilliseconds < 4000, "Stop acknowledgement waited for transcription.");
            host.Expect(InputMessageKind.Complete);
            Check(clock.ElapsedMilliseconds >= 6000, "Delayed successful engine did not exceed offline five-second completion budget.");
        }
        foreach (string mode in new[] { "fail", "empty", "huge", "sleep" })
        {
            using var host = new Host(root, mode, timeout: mode == "sleep" ? 0.4 : 12);
            host.Send(InputMessageKind.Start); host.Expect(InputMessageKind.Ready); host.Send(InputMessageKind.Stop);
            host.Expect(InputMessageKind.Stopped); host.Expect(InputMessageKind.Failed);
            Check(host.Failures.Count == 1 && host.Recordings.All(recording => !File.Exists(recording.WavePath)), "Engine failure was silent or WAV cleanup incomplete.");
        }
        using (var host = new Host(root, sourceError: new IOException("Synthetic source fault.")))
        {
            host.Send(InputMessageKind.Start); host.Expect(InputMessageKind.Failed);
            Check(host.Failures.Count == 1, "Source error was not surfaced.");
        }
        foreach (bool startup in new[] { false, true })
        {
            using var host = new Host(root, delay: startup ? 250 : 0);
            host.Send(InputMessageKind.Start);
            if (startup) Wait(() => !host.Sources.IsEmpty && host.Sources.First().Starts != 0, "Startup cancel fixture did not start.");
            else host.Expect(InputMessageKind.Ready);
            host.Send(InputMessageKind.Cancel); host.Expect(InputMessageKind.Cancelled);
            Check(host.Failures.IsEmpty && !File.Exists(Path.Combine(root, "engine.pid")), "Capture cancellation ran an engine or surfaced false device failure.");
        }
    }

    internal static bool Exited(int pid)
    {
        try { using var process = Process.GetProcessById(pid); return process.HasExited; }
        catch (ArgumentException) { return true; }
    }
    private static int MarkedPid(string root)
    {
        int pid = ReadPidMarker(Path.Combine(root, "engine.pid"));
        Check(true, "Fake engine marker is readable.");
        return pid;
    }

    internal static int ReadPidMarker(string path, int timeoutMilliseconds = 6000)
    {
        var clock = Stopwatch.StartNew();
        Exception? lastError = null;
        while (true)
        {
            try
            {
                using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(file);
                if (int.TryParse(reader.ReadToEnd(), NumberStyles.None, CultureInfo.InvariantCulture, out int pid) && pid > 0) return pid;
                lastError = new InvalidDataException("Synthetic PID marker is incomplete or invalid.");
            }
            catch (IOException error) { lastError = error; }
            if (clock.ElapsedMilliseconds >= timeoutMilliseconds)
                throw new IOException("Synthetic PID marker was not readable within its deadline.", lastError);
            Thread.Sleep(10);
        }
    }

    private static void MarkerSharing(string root)
    {
        string path = Path.Combine(root, "shared.pid");
        using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        using (var writer = new StreamWriter(file))
        {
            writer.Write(Pid.ToString(CultureInfo.InvariantCulture)); writer.Flush();
            Reject<IOException>(() => File.ReadAllText(path), "Legacy read unexpectedly permits a concurrent writer.");
            Check(ReadPidMarker(path) == Pid, "Shared-read marker could not read through an active writer.");
        }
        Task<int> pending;
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            pending = Worker(() => ReadPidMarker(path));
            Wait(() => pending.Status == TaskStatus.Running, "Locked-marker reader did not start.");
            Thread.Sleep(30);
            Check(!pending.IsCompleted, "Marker sharing violation escaped its bounded retry.");
        }
        Check(Finish(pending) == Pid, "Marker retry did not recover after an exclusive handle retired.");
        using (var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite))
        using (var writer = new StreamWriter(file))
        {
            writer.Flush();
            pending = Worker(() => ReadPidMarker(path));
            Wait(() => pending.Status == TaskStatus.Running, "Partial-marker reader did not start.");
            Thread.Sleep(30);
            Check(!pending.IsCompleted, "Incomplete marker was accepted as a PID.");
            writer.Write(Pid.ToString(CultureInfo.InvariantCulture)); writer.Flush();
            Check(Finish(pending) == Pid, "Marker reader did not recover after content publication.");
        }
        File.WriteAllText(path, "not-a-pid");
        Reject<IOException>(() => ReadPidMarker(path, 30), "Invalid PID marker silently accepted or retried indefinitely.");
        File.Delete(path);
    }

    private static void RecordingPillOrdering(string root)
    {
        foreach (TranscriptionStatus status in new[] { TranscriptionStatus.Succeeded, TranscriptionStatus.Cancelled,
            TranscriptionStatus.Failed, TranscriptionStatus.TimedOut, TranscriptionStatus.EmptyTranscript, TranscriptionStatus.OutputTooLarge })
        foreach (bool cleanupFailure in new[] { false, true })
        {
            var operation = new RecordingOperation(() => new Source(), 1, root, Ownership()); operation.Stop();
            var lines = new ConcurrentQueue<string>();
            bool deleted = false;
            bool terminalBeforeCleanup = false;
            FileStream? locked = null;
            var bridge = new PillRunnerBridge(line =>
            {
                lines.Enqueue(line);
                if (line.StartsWith("complete ") || line.StartsWith("cancel ") || line.StartsWith("fail "))
                    terminalBeforeCleanup |= !(cleanupFailure ? File.Exists(operation.WavePath) : deleted && !File.Exists(operation.WavePath));
            });
            bridge.Begin(PillHint.None);
            var result = new TranscriptionResult(status, status == TranscriptionStatus.Succeeded ? "synthetic result" : string.Empty, "synthetic outcome", 0);
            Task<TranscriptionResult> task = Worker(() => bridge.Record(operation, (wave, token) =>
            {
                Check(bridge.ActiveRequest != Guid.Empty, "Recording request ended during transcription.");
                if (cleanupFailure) locked = new FileStream(wave, FileMode.Open, FileAccess.Read, FileShare.Read);
                return result;
            }, update =>
            {
                if (update.Kind == RecordingProgressKind.Ready) bridge.Ready();
                if (update.Kind == RecordingProgressKind.Deleted) deleted = true;
            }, CancellationToken.None));
            try
            {
                if (cleanupFailure) Reject<AggregateException>(() => Finish(task), "Recording cleanup failure was hidden by an earlier terminal result.");
                else Check(ReferenceEquals(Finish(task), result), "Recording bridge changed the transcription result.");
                Check(!terminalBeforeCleanup && !bridge.HostLost, "Recording pill terminal outcome preceded WAV cleanup or lost its host.");
                string[] terminals = lines.Where(line => line.StartsWith("complete ") || line.StartsWith("cancel ") || line.StartsWith("fail ")).ToArray();
                Check(terminals.Length == 1 && bridge.ActiveRequest == Guid.Empty, "Recording did not send exactly one terminal pill status.");
                if (cleanupFailure)
                    Check(terminals[0].StartsWith("fail ") && terminals[0].EndsWith(" WorkerFailure") && !lines.Any(line => line.StartsWith("committing ")),
                        "Cleanup failure retained success, cancellation or an engine-only failure notice.");
                else
                {
                    string verb = status == TranscriptionStatus.Succeeded ? "complete " : status == TranscriptionStatus.Cancelled ? "cancel " : "fail ";
                    Check(terminals[0].StartsWith(verb), "Successful cleanup changed terminal status mapping.");
                    if (verb == "fail ") Check(terminals[0].EndsWith(" " + PillRunnerBridge.FailureFor(status)), "Recording failure mapping changed.");
                }
            }
            finally { locked?.Dispose(); File.Delete(operation.WavePath); }
        }
        foreach (string cancellation in new[] { "startup", "engine", "cleanup" })
        {
            var operation = new RecordingOperation(() => new Source(), 1, root, Ownership()); operation.Stop();
            using var cancel = new CancellationTokenSource();
            var lines = new ConcurrentQueue<string>();
            var bridge = new PillRunnerBridge(lines.Enqueue); bridge.Begin(PillHint.None);
            if (cancellation == "startup") cancel.Cancel();
            Task<TranscriptionResult> task = Worker(() => bridge.Record(operation, (wave, token) =>
            {
                if (cancellation == "engine") { cancel.Cancel(); token.ThrowIfCancellationRequested(); }
                return new TranscriptionResult(TranscriptionStatus.Succeeded, "synthetic result", "", 0);
            }, update =>
            {
                if (update.Kind == RecordingProgressKind.Ready) bridge.Ready();
                if (cancellation == "cleanup" && update.Kind == RecordingProgressKind.Deleted) cancel.Cancel();
            }, cancel.Token));
            Reject<OperationCanceledException>(() => Finish(task), "Recording cancellation became successful transcription.");
            Check(!File.Exists(operation.WavePath) && bridge.ActiveRequest == Guid.Empty && lines.Count(line => line.StartsWith("cancel ")) == 1 &&
                !lines.Any(line => line.StartsWith("complete ") || line.StartsWith("fail ")), "Recording cancellation terminal status preceded cleanup or was misclassified.");
        }
    }
    private static void EngineRetirement(string root)
    {
        foreach (string action in new[] { "cancel", "disconnect", "origin" })
        {
            File.Delete(Path.Combine(root, "engine.pid"));
            using var host = new Host(root, "sleep");
            host.Send(InputMessageKind.Start); host.Expect(InputMessageKind.Ready); host.Send(InputMessageKind.Stop); host.Expect(InputMessageKind.Stopped);
            int pid = MarkedPid(root);
            host.Send(InputMessageKind.Stop); host.Expect(InputMessageKind.Ignored);
            host.Send(InputMessageKind.Start, 2); host.Expect(InputMessageKind.Ignored, 2);
            if (action == "cancel")
            {
                host.Send(InputMessageKind.Cancel); host.Send(InputMessageKind.Cancel);
                InputMessageKind[] replies = { host.Read().Kind, host.Read().Kind };
                Check(replies.Contains(InputMessageKind.Cancelled) && replies.Contains(InputMessageKind.Ignored) && !replies.Contains(InputMessageKind.Complete), "Duplicate cancellation changed terminal commitment.");
            }
            else if (action == "disconnect") host.Pipe!.Dispose();
            else host.Send(InputMessageKind.Cancel, session: Guid.NewGuid());
            Wait(() => Exited(pid), "Owned fake engine survived cancellation/origin loss.");
            Wait(() => host.Recordings.All(recording => !File.Exists(recording.WavePath)), "Owned WAV survived engine retirement.");
            if (action == "origin")
            {
                Wait(() => host.Completion.IsCompleted, "Wrong-session peer was not refused.");
                Reject<InvalidDataException>(() => host.Completion.GetAwaiter().GetResult(), "Wrong-session command was accepted.");
                host.FaultObserved = true;
            }
        }
        File.Delete(Path.Combine(root, "engine.pid"));
    }

    internal static int HostChild(int owner, string root, string mode, string ownership, bool pill = false)
    {
        using var cancel = new CancellationTokenSource();
        using var process = Process.GetProcessById(owner);
        process.EnableRaisingEvents = true; process.Exited += (sender, args) => cancel.Cancel();
        if (process.HasExited) cancel.Cancel();
        using var presentation = pill ? new CapturePill(Executable, owner, reason => Console.Error.WriteLine("fake-pill-unavailable:" + reason), handle => handle == 1) : null;
        try
        {
            CaptureControllerServer.RunAsync(owner, () => new RecordingOperation(() => new Source(), 30, root, ownership), Engine(root, mode), cancel.Token,
                () => Console.WriteLine("fake-backend-ready"), error => Console.Error.WriteLine("fake-backend-failure:" + error.GetType().Name), presentation).GetAwaiter().GetResult();
            return 0;
        }
        catch (OperationCanceledException) { return 1; }
        catch (EndOfStreamException) { return 0; }
        catch (IOException) { return 3; }
    }
    internal static int OwnerChild(string root, bool pill = false)
    {
        using var backend = Process.Start(new ProcessStartInfo(Executable, (pill ? "--input-pill-backend-host " : "--input-backend-host ") + Pid + " \"" + root + "\" sleep " + Ownership())
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true }) ?? throw new InvalidOperationException("Fake backend child did not start.");
        File.WriteAllText(Path.Combine(root, "backend.pid"), backend.Id.ToString());
        Task<string> ready = backend.StandardOutput.ReadLineAsync(); Check(ready.Wait(4000) && ready.Result == "fake-backend-ready", "Child backend not ready.");
        Guid session = Guid.NewGuid(); using var pipe = ConnectPipe(Pid, backend.Id, session,
            pill ? InputMessageKind.CaptureWindowMetadata : InputMessageKind.CaptureBackend);
        using var deadline = new CancellationTokenSource(6000);
        InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Start, session, 1, Pid, pill ? 1 : (long?)null), deadline.Token).GetAwaiter().GetResult();
        Check(InputControllerProtocol.ReadAsync(pipe, deadline.Token).GetAwaiter().GetResult().Kind == InputMessageKind.Ready, "Child backend capture not ready.");
        InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Stop, session, 1, Pid), deadline.Token).GetAwaiter().GetResult();
        Check(InputControllerProtocol.ReadAsync(pipe, deadline.Token).GetAwaiter().GetResult().Kind == InputMessageKind.Stopped, "Child backend capture not stopped.");
        MarkedPid(root); Console.WriteLine("fake-owner-ready");
        Console.ReadLine();
        Environment.Exit(0);
        return 0;
    }
    internal static void OwnerExit(string root, bool pill = false)
    {
        var start = new ProcessStartInfo(Executable, (pill ? "--input-pill-owner \"" : "--input-backend-owner \"") + root + "\"")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true };
        using var owner = Process.Start(start) ?? throw new InvalidOperationException("Fake owner did not start.");
        int backend = 0, engine = 0;
        try
        {
            Task<string> ready = owner.StandardOutput.ReadLineAsync();
            Check(ready.Wait(6000) && ready.Result == "fake-owner-ready", "Synthetic owner failed startup.");
            backend = ReadPidMarker(Path.Combine(root, "backend.pid")); engine = MarkedPid(root);
            Check(!Exited(backend) && !Exited(engine), "Owner-exit fixture was not active.");
            owner.StandardInput.WriteLine("exit");
            Check(owner.WaitForExit(4000) && owner.ExitCode == 0, "Synthetic owner did not exit normally.");
            Wait(() => Exited(backend) && Exited(engine), "Owner exit left a controller or owned engine running.");
            Check(Directory.GetFiles(root, "vcv-record-*.wav").Length == 0, "Owner exit left an owned WAV.");
        }
        finally
        {
            foreach (int pid in new[] { owner.Id, backend, engine }.Where(value => value > 0))
                if (!Exited(pid)) { using var process = Process.GetProcessById(pid); process.Kill(); process.WaitForExit(4000); }
        }
        File.Delete(Path.Combine(root, "engine.pid")); File.Delete(Path.Combine(root, "backend.pid"));
    }

    private sealed class PreparingInsertion : ICaptureInsertion
    {
        internal readonly TaskCompletionSource<bool> Entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<bool> Release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool> PrepareAsync(long generation, long? window, bool autoSend, CancellationToken cancellation)
        { Entered.SetResult(true); return Release.Task; }
        public Task<bool> CompleteAsync(long generation, string transcript, CancellationToken cancellation, Func<bool> admitMutation, Action<string>? phase = null) =>
            throw new InvalidOperationException("The preparation-only fixture must not insert.");
        public Task CancelAsync(long generation) => Task.CompletedTask;
        public Task SuppressSendAsync(long generation) => Task.CompletedTask;
        public Task<bool> RecoveryPendingAsync(long generation) => Task.FromResult(false);
    }

    private static void ShutdownDuringPreparation(string root)
    {
        using var lifetime = new CancellationTokenSource();
        var insertion = new PreparingInsertion();
        var activity = new ControllerActivity();
        int sources = 0, stops = 0;
        var failures = new ConcurrentQueue<Exception>();
        var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task server = CaptureControllerServer.RunAsync(Pid, () =>
        {
            Interlocked.Increment(ref sources);
            throw new InvalidOperationException("Refused preparation must not create capture.");
        }, Engine(root, "ok"), lifetime.Token, () => ready.SetResult(true), failures.Enqueue, insertion: insertion, activity: activity);
        try
        {
            Check(ready.Task.Wait(4000), "Preparation fixture pipe did not become ready.");
            Guid session = Guid.NewGuid();
            using var pipe = ConnectPipe(Pid, Pid, session, InputMessageKind.CaptureWindowMetadata);
            using var deadline = new CancellationTokenSource(6000);
            InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Start, session, 1, Pid), deadline.Token).GetAwaiter().GetResult();
            Check(insertion.Entered.Task.Wait(4000), "Start did not reach fake asynchronous preparation.");
            Check(!activity.TryStopAsync(() => true, () => stops++).GetAwaiter().GetResult() && stops == 0 && sources == 0,
                "Controller shutdown was admitted during real Start preparation before active assignment.");
            insertion.Release.SetResult(false);
            Check(InputControllerProtocol.ReadAsync(pipe, deadline.Token).GetAwaiter().GetResult().Kind == InputMessageKind.Failed,
                "Refused fake preparation did not return Failed.");
            Wait(() => activity.TryStopAsync(() => true, () => stops++).GetAwaiter().GetResult(), "Controller did not become stoppable after refused preparation.");
            Check(stops == 1 && sources == 0 && failures.IsEmpty, "Preparation shutdown created hardware, mutated a draft or stopped twice.");
        }
        finally
        {
            insertion.Release.TrySetResult(false);
            lifetime.Cancel();
            try { server.GetAwaiter().GetResult(); }
            catch (Exception error) when (error is OperationCanceledException || error is IOException) { }
        }
    }

    internal static int Run(string controller)
    {
        string root = Path.Combine(Path.GetTempPath(), "ib-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(root);
        string? oldPid = Environment.GetEnvironmentVariable(EnginePid);
        Environment.SetEnvironmentVariable(EnginePid, Path.Combine(root, "engine.pid"));
        File.WriteAllBytes(Path.Combine(root, "model.bin"), new byte[] { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 });
        try
        {
            Options(Path.GetFullPath(controller), root);
            MarkerSharing(root);
            SharedRecording(root);
            RecordingPillOrdering(root);
            // General lifecycle cases do not need the single-write fake-engine PID marker.
            Environment.SetEnvironmentVariable(EnginePid, null);
            Backend(root);
            CaptureLevels(root);
            ShutdownDuringPreparation(root);
            Environment.SetEnvironmentVariable(EnginePid, Path.Combine(root, "engine.pid"));
            EngineRetirement(root); OwnerExit(root);
            Console.WriteLine("PASS: external capture backend, " + assertions + " assertions; fake PCM and engines only, no microphone or delivery");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally { Environment.SetEnvironmentVariable(EnginePid, oldPid); Directory.Delete(root, true); }
    }
}