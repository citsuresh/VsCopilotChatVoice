#nullable enable
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.InputController;
using VsCopilotChatVoice.Pill;

// Slice 7 (offline only): the optional capture pill must never delay, fail or outlive a capture, and a very short recording must
// end as a clean Cancelled instead of an engine failure. Fake host, fake PCM and fake engine processes only; every test uses its
// own isolated directory under the temporary folder and no microphone, window or preference store is touched.
internal static class InputPillIsolationRegressionTests
{
    private const string LogVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_LOG", ModeVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_MODE",
        EnginePidVariable = "VSCOPILOTCHATVOICE_FAKE_ENGINE_PID_FILE";
    private static int assertions;
    private static string baseRoot = string.Empty;
    private static int Pid => Process.GetCurrentProcess().Id;
    private static string Executable => Assembly.GetExecutingAssembly().Location;
    private static void Check(bool condition, string reason)
    { assertions++; if (!condition) throw new InvalidOperationException(reason); }
    private static void Wait(Func<bool> condition, string reason) => Check(SpinWait.SpinUntil(condition, 7000), reason);
    private static string PillPid(string root) => Path.Combine(root, "pill.pid");
    private static string EnginePid(string root) => Path.Combine(root, "engine.pid");

    private static string NewRoot(string name)
    {
        string root = Path.Combine(baseRoot, name);
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "model.bin"), new byte[] { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 });
        Environment.SetEnvironmentVariable(LogVariable, Path.Combine(root, "pill.log"));
        Environment.SetEnvironmentVariable(EnginePidVariable, EnginePid(root));
        return root;
    }

    private static string[] Lines(string root)
    {
        string path = Path.Combine(root, "pill.log");
        if (!File.Exists(path)) return Array.Empty<string>();
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(file);
        string text = reader.ReadToEnd();
        int end = text.LastIndexOf('\n');
        return end < 0 ? Array.Empty<string>() : text.Substring(0, end).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static string[] Verbs(string root) => Lines(root).Select(line => line.Split(' ')[0]).Where(verb => verb != "level").ToArray();
    private static void Has(string root, string verb) => Wait(() => Verbs(root).Contains(verb), "Fake host did not receive " + verb + ".");
    private static int ReadPid(string root) => InputBackendRegressionTests.ReadPidMarker(PillPid(root));
    private static bool Exited(int pid) => InputBackendRegressionTests.Exited(pid);

    private static void Pace()
    {
        long end = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 1000;
        while (Stopwatch.GetTimestamp() < end) { }
    }

    private sealed class Source : IAudioSource
    {
        public event EventHandler? Ready;
        public event EventHandler<PcmDataEventArgs>? DataAvailable;
        public event EventHandler<AudioStoppedEventArgs>? Stopped;
        internal int Bytes = 3200, StartupDelay;
        public void Start()
        {
            if (StartupDelay != 0) Thread.Sleep(StartupDelay);
            Ready?.Invoke(this, EventArgs.Empty);
            byte[] pcm = new byte[Bytes];
            for (int i = 0; i < pcm.Length; i += 2) pcm[i] = 64;
            DataAvailable?.Invoke(this, new PcmDataEventArgs(pcm, pcm.Length));
        }
        public void Stop() => Stopped?.Invoke(this, new AudioStoppedEventArgs(null));
        public void Dispose() { }
    }

    private sealed class Harness : IDisposable
    {
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        internal readonly ConcurrentQueue<Exception> Failures = new ConcurrentQueue<Exception>();
        internal readonly ConcurrentQueue<string> Notices = new ConcurrentQueue<string>();
        internal readonly ConcurrentQueue<string> Traces = new ConcurrentQueue<string>();
        internal readonly ConcurrentQueue<InputMessage> Messages = new ConcurrentQueue<InputMessage>();
        internal readonly ConcurrentQueue<RecordingOperation> Recordings = new ConcurrentQueue<RecordingOperation>();
        internal readonly CapturePill? Pill;
        internal readonly InputControllerClient Client;
        internal readonly Task Server, ClientTask;

        internal Harness(string root, string engine = "ok", bool pill = true, int bytes = 1600, int startup = 0, bool minimum = false,
            Func<long?>? prewarm = null, string? host = null, Action<string>? notice = null, Func<long, bool>? valid = null)
        {
            Pill = pill ? new CapturePill(host ?? Executable, Pid, reason => { Notices.Enqueue(reason); notice?.Invoke(reason); },
                valid ?? (handle => handle == 1), prewarm, Traces.Enqueue) : null;
            var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Server = Task.Run(() => CaptureControllerServer.RunAsync(Pid, () =>
                {
                    var recording = new RecordingOperation(() => new Source { Bytes = bytes, StartupDelay = startup }, 30, root,
                        @"Local\VsCopilotChatVoice.Recording.test." + Guid.NewGuid().ToString("N"));
                    Recordings.Enqueue(recording);
                    return recording;
                },
                InputBackendRegressionTests.Engine(root, engine, 12), lifetime.Token, () => ready.TrySetResult(true), Failures.Enqueue, Pill,
                minimum ? CaptureControllerServer.MinimumTranscribableDuration : TimeSpan.Zero, Traces.Enqueue));
            Check(ready.Task.Wait(4000), "Isolation backend did not create its pipe.");
            Client = new InputControllerClient(Pid, message =>
            {
                if (message.Kind != InputMessageKind.Level) Messages.Enqueue(message);
            }, connected => { }, Failures.Enqueue, captureBackend: true);
            ClientTask = Client.RunAsync();
            Wait(() => Client.Connected, "Capture client did not negotiate.");
        }

        internal void Send(InputMessageKind kind, long generation = 1, long? handle = null) =>
            Client.SendAsync(kind, generation, handle).GetAwaiter().GetResult();

        internal void Expect(InputMessageKind kind, long generation = 1)
        {
            Wait(() => !Messages.IsEmpty, "Missing capture status; expected " + kind + ".");
            Check(Messages.TryDequeue(out InputMessage message) && message.Kind == kind && message.Generation == generation,
                "Unexpected capture status; expected " + kind + " for generation " + generation + ".");
        }

        public void Dispose()
        {
            Client.Dispose(); lifetime.Cancel();
            Wait(() => Server.IsCompleted && ClientTask.IsCompleted, "Capture/pill owner did not retire.");
            try { Server.GetAwaiter().GetResult(); }
            catch (Exception error) when (error is IOException || error is OperationCanceledException || error is ObjectDisposedException) { }
            Pill?.Dispose(); lifetime.Dispose();
            Check(Recordings.All(recording => !File.Exists(recording.WavePath)), "A capture left its owned recording.");
        }
    }

    // (d) The first Start is queued while the host is still launching: capture Ready is not delayed, and the lifecycle arrives in order.
    private static void ColdHost()
    {
        string root = NewRoot("cold");
        Environment.SetEnvironmentVariable(ModeVariable, "slow");
        try
        {
            using var harness = new Harness(root);
            var watch = Stopwatch.StartNew();
            harness.Send(InputMessageKind.Start, handle: 1); harness.Expect(InputMessageKind.Ready);
            Check(watch.ElapsedMilliseconds < 1200 && Lines(root).Length == 0, "A cold pill host delayed capture Ready, or was not cold.");
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Complete);
            Has(root, "complete");
            Check(Verbs(root).Take(4).SequenceEqual(new[] { "start", "ready", "transcribing", "complete" }),
                "The queued start and lifecycle were not delivered in order once the cold host was running.");
            Check(harness.Failures.IsEmpty && harness.Notices.IsEmpty, "A cold host failed capture or was reported lost.");
        }
        finally { Environment.SetEnvironmentVariable(ModeVariable, null); }

        // Direct calls never wait for the launch, and shutdown during a launch leaves no process behind.
        root = NewRoot("cold-dispose");
        Environment.SetEnvironmentVariable(ModeVariable, "slow");
        try
        {
            var notices = new ConcurrentQueue<string>();
            var pill = new CapturePill(Executable, Pid, notices.Enqueue, handle => handle == 1);
            var watch = Stopwatch.StartNew();
            pill.Begin(1); pill.Ready(); pill.Level(0.4); pill.Transcribing(); pill.Cancel();
            Check(watch.ElapsedMilliseconds < 500, "Pill calls waited for a cold host launch.");
            pill.Dispose();
            Check(watch.ElapsedMilliseconds < 6000, "Disposing during a cold launch was not bounded.");
            Wait(() => File.Exists(PillPid(root)), "The cold host never started.");
            Check(Exited(ReadPid(root)), "Disposing during a cold launch left a pill host alive.");
        }
        finally { Environment.SetEnvironmentVariable(ModeVariable, null); }
    }

    // (a) Connecting pre-warms an idle host; a start reuses it; a start for another window replaces it without leaving a surplus host.
    private static void Prewarm()
    {
        string root = NewRoot("prewarm");
        int warm;
        using (var harness = new Harness(root, prewarm: () => 1))
        {
            Wait(() => File.Exists(PillPid(root)), "Connecting did not pre-warm the pill host.");
            warm = ReadPid(root);
            Thread.Sleep(300);
            Check(!Exited(warm) && Verbs(root).Length == 0, "The pre-warmed host was not idle.");
            harness.Send(InputMessageKind.Start, handle: 1); harness.Expect(InputMessageKind.Ready);
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Complete);
            Has(root, "complete");
            Check(ReadPid(root) == warm && harness.Failures.IsEmpty && harness.Notices.IsEmpty, "A start did not reuse the pre-warmed host.");
        }
        Wait(() => Exited(warm), "Controller shutdown left the pre-warmed host alive.");

        root = NewRoot("prewarm-none");
        using (var harness = new Harness(root, prewarm: () => null))
        {
            Thread.Sleep(400);
            Check(!File.Exists(PillPid(root)), "Pre-warm launched a host without a usable window.");
        }

        string first = NewRoot("prewarm-a");
        int a, b;
        string second = Path.Combine(baseRoot, "prewarm-b");
        Directory.CreateDirectory(second);
        using (var harness = new Harness(first, prewarm: () => 1, valid: handle => handle == 1 || handle == 2))
        {
            Wait(() => File.Exists(PillPid(first)), "The first host did not start.");
            a = ReadPid(first);
            Environment.SetEnvironmentVariable(LogVariable, Path.Combine(second, "pill.log"));
            harness.Send(InputMessageKind.Start, handle: 2); harness.Expect(InputMessageKind.Ready);
            Has(second, "start");
            b = ReadPid(second);
            Check(a != b, "A start for another window reused the host of the first window.");
            Wait(() => Exited(a), "The replaced (surplus) host stayed alive.");
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Complete);
        }
        Wait(() => Exited(b), "Controller shutdown left the replacement host alive.");
    }

    // (f) A very short recording (stop before ready, or immediately after ready) ends as Cancelled with a brief notice.
    private static void QuickTaps()
    {
        foreach (bool pill in new[] { true, false })
            foreach (string phase in new[] { "after-ready", "before-ready" })
            {
                string root = NewRoot("tap-" + pill + "-" + phase);
                using var harness = new Harness(root, "whisper-short", pill, bytes: 3200, startup: phase == "before-ready" ? 500 : 0, minimum: true);
                harness.Send(InputMessageKind.Start, handle: 1);
                if (phase == "after-ready") { harness.Expect(InputMessageKind.Ready); harness.Send(InputMessageKind.Stop); }
                else { harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Ready); }
                harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Cancelled);
                Check(harness.Failures.IsEmpty, "A short recording failed instead of ending cleanly (" + pill + "/" + phase + ").");
                Check(!File.Exists(EnginePid(root)), "A short recording started the engine (" + pill + "/" + phase + ").");
                Check(harness.Traces.Contains("capture-terminal generation=1 terminal=Cancelled reason=TooShort pillFailure=None"),
                    "The exact short-recording terminal was not traced (" + pill + "/" + phase + "): " + string.Join("; ", harness.Traces));
                Wait(() => harness.Recordings.All(recording => !File.Exists(recording.WavePath)), "A short recording left its WAV.");
                if (pill)
                {
                    Wait(() => Lines(root).Any(line => line.StartsWith("fail ") && line.EndsWith(" TooShort")), "The pill showed no brief too-short notice.");
                    string[] verbs = Verbs(root);
                    Check(verbs.Contains("start") && !verbs.Contains("transcribing") && !verbs.Contains("complete"), "A short recording showed transcribing or success.");
                }
            }
    }

    // (f) The short-recording IOException: with the duration check disabled and an engine that refuses short input like whisper.cpp,
    // the controller reports Failed plus an IOException (pill on and off). The pill path is not involved. A longer recording still
    // transcribes with the check enabled.
    private static void Reproduction()
    {
        foreach (bool pill in new[] { true, false })
        {
            string root = NewRoot("repro-" + pill);
            using var harness = new Harness(root, "whisper-short", pill, bytes: 3200, minimum: false);
            harness.Send(InputMessageKind.Start, handle: 1); harness.Expect(InputMessageKind.Ready);
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Failed);
            Check(harness.Failures.TryPeek(out Exception? error) && error is IOException && error.Message.Contains("External transcription failed"),
                "The short recording did not reproduce the engine IOException (" + pill + ").");
            Check(File.Exists(EnginePid(root)) && harness.Traces.Any(trace => trace.StartsWith("capture-terminal generation=1 terminal=Failed reason=")),
                "The failure was not traced with its generation and reason.");
            Check(!harness.Notices.Any(), "The pill was involved in the short-recording failure.");
        }

        string longRoot = NewRoot("long");
        using (var harness = new Harness(longRoot, "whisper-short", true, bytes: 40000, minimum: true))
        {
            harness.Send(InputMessageKind.Start, handle: 1); harness.Expect(InputMessageKind.Ready);
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Complete);
            Check(File.Exists(EnginePid(longRoot)) && harness.Failures.IsEmpty, "A recording over the minimum was not transcribed.");
            Has(longRoot, "complete");
        }
    }

    // Esc keeps cancelling during Starting and Listening.
    private static void Escape()
    {
        foreach (string phase in new[] { "starting", "listening" })
        {
            string root = NewRoot("esc-" + phase);
            using var harness = new Harness(root, "ok", true, startup: phase == "starting" ? 800 : 0, minimum: true);
            harness.Send(InputMessageKind.Start, handle: 1);
            if (phase == "listening") harness.Expect(InputMessageKind.Ready);
            harness.Send(InputMessageKind.Cancel);
            harness.Expect(InputMessageKind.Cancelled);
            Has(root, "cancel");
            Check(harness.Failures.IsEmpty && !Verbs(root).Contains("fail"), "Esc during " + phase + " failed or showed an error.");
        }
    }

    // (b), (c) A lost pill never fails or cancels capture, its diagnostics cannot throw into capture, a lost host is killed and
    // the next start respawns lazily.
    private static void LostHosts()
    {
        string root = NewRoot("lost-crash");
        Environment.SetEnvironmentVariable(ModeVariable, "crash");
        try
        {
            using var harness = new Harness(root, notice: _ => throw new InvalidOperationException("diagnostic callback fault"));
            harness.Send(InputMessageKind.Start, handle: 1); harness.Expect(InputMessageKind.Ready);
            Wait(() => !harness.Notices.IsEmpty, "A crashed host was not reported lost.");
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Complete);
            Check(harness.Failures.IsEmpty, "A crashed pill failed the capture.");
            int crashed = ReadPid(root);
            Thread.Sleep(400);
            Check(ReadPid(root) == crashed, "A host that died at once was respawned in a loop.");
            Environment.SetEnvironmentVariable(ModeVariable, null);
            File.Delete(EnginePid(root)); // the fake engine publishes its pid with File.Move, which cannot overwrite
            harness.Send(InputMessageKind.Start, 2, 1); harness.Expect(InputMessageKind.Ready, 2);
            Wait(() => Verbs(root).Contains("start") && ReadPid(root) != crashed, "The next start did not respawn the pill host.");
            harness.Send(InputMessageKind.Stop, 2); harness.Expect(InputMessageKind.Stopped, 2); harness.Expect(InputMessageKind.Complete, 2);
            Check(harness.Failures.IsEmpty, "A respawned pill failed the capture.");
        }
        finally { Environment.SetEnvironmentVariable(ModeVariable, null); }

        root = NewRoot("lost-missing");
        using (var harness = new Harness(root, host: Path.Combine(root, "missing.exe")))
        {
            harness.Send(InputMessageKind.Start, handle: 1); harness.Expect(InputMessageKind.Ready);
            Wait(() => harness.Notices.Contains("MissingHost"), "A missing host had no content-free diagnostic.");
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Complete);
            Check(harness.Failures.IsEmpty, "A missing pill host failed the capture.");
        }

        root = NewRoot("lost-stall");
        Environment.SetEnvironmentVariable(ModeVariable, "stall");
        try
        {
            using var harness = new Harness(root);
            harness.Send(InputMessageKind.Start, handle: 1); harness.Expect(InputMessageKind.Ready);
            Has(root, "start");
            int stalled = ReadPid(root);
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 30000 && harness.Notices.IsEmpty; i++) { harness.Pill!.Level(0.5); Pace(); }
            Wait(() => !harness.Notices.IsEmpty, "A stalled host was not reported lost.");
            Check(harness.Notices.Any(reason => reason == "WriteTimeout" || reason == "Backpressure"), "A stalled host had the wrong diagnostic.");
            Wait(() => Exited(stalled), "A lost (stalled) pill host was left alive.");
            harness.Send(InputMessageKind.Stop); harness.Expect(InputMessageKind.Stopped); harness.Expect(InputMessageKind.Complete);
            Check(harness.Failures.IsEmpty, "A stalled pill failed the capture.");
        }
        finally { Environment.SetEnvironmentVariable(ModeVariable, null); }
    }

    // The new TooShort failure is strict-protocol, text-only and short-lived.
    private static void TooShortNotice()
    {
        var id = Guid.NewGuid();
        Check(PillHostProtocol.TryParse("fail " + id.ToString("D") + " TooShort", out PillHostCommand command) &&
            command.Kind == PillHostCommandKind.Fail && command.Failure == PillFailure.TooShort, "The strict protocol rejected the too-short failure.");
        Check(!PillHostProtocol.TryParse("fail " + id.ToString("D") + " tooshort", out _), "The protocol accepted a differently cased failure name.");
        PillText text = PillMessages.Failure(PillFailure.TooShort);
        Check(text.Primary.Contains("too short") && text.Secondary != null, "The too-short notice has no distinct text.");
        var model = new PillModel();
        model.Start(id, PillHint.None, 0);
        Check(model.Fail(id, PillFailure.TooShort, 100) && model.Current.State == PillState.Error, "A short recording could not show its notice.");
        Check(!model.Tick(3099) && model.Tick(3100) && model.Current.State == PillState.Hidden, "The too-short notice did not clear after three seconds.");
        model.Start(id = Guid.NewGuid(), PillHint.None, 5000);
        model.Fail(id, PillFailure.WorkerFailure, 5000);
        Check(!model.Tick(8000), "Ordinary errors lost their longer lifetime.");
    }

    internal static int Run()
    {
        baseRoot = Path.Combine(Path.GetTempPath(), "ipi-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(baseRoot);
        string[] names = { LogVariable, ModeVariable, EnginePidVariable };
        string?[] previous = names.Select(Environment.GetEnvironmentVariable).ToArray();
        try
        {
            Environment.SetEnvironmentVariable(ModeVariable, null);
            TooShortNotice(); ColdHost(); Prewarm(); QuickTaps(); Reproduction(); Escape(); LostHosts();
            Console.WriteLine("PASS: capture pill isolation and short-recording handling, " + assertions + " assertions; fake host/PCM/engine only, no painting or delivery");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally
        {
            for (int i = 0; i < names.Length; i++) Environment.SetEnvironmentVariable(names[i], previous[i]);
            try { Directory.Delete(baseRoot, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
