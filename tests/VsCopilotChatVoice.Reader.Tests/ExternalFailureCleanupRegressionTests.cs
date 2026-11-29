#nullable enable
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.InputController;
using VsCopilotChatVoice.Speech;
using VsCopilotChatVoice.VoiceRunner;
using VsCopilotChatVoice.Transcription;

// All children belong to this probe. No desktop, preferences, microphone, speech engine or clipboard is used.
internal static class ExternalFailureCleanupRegressionTests
{
    private const string RootVariable = "VSCOPILOTCHATVOICE_P6F_CHILD_ROOT";
    private const string PrivateFixture = "PRIVATE-FIXTURE-CONTENT";
    private static int assertions;
    private static string Executable => Assembly.GetExecutingAssembly().Location;
    private static int Pid => Process.GetCurrentProcess().Id;
    private sealed class ProbeFailure : Exception
    {
        internal ProbeFailure(string reason) : base(reason) { }
    }
    private static void Check(bool value, string reason)
    { assertions++; if (!value) throw new ProbeFailure(reason); }
    private static void Wait(Func<bool> value, string reason) => Check(SpinWait.SpinUntil(value, 8000), reason);
    private static string Ownership() => @"Local\VsCopilotChatVoice.Recording.test." + Guid.NewGuid().ToString("N");
    private static Process Child(string arguments, string? root = null)
    {
        var start = new ProcessStartInfo(Executable, arguments)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        if (root != null) start.EnvironmentVariables[RootVariable] = root;
        start.EnvironmentVariables.Remove("DOTNET_ROOT");
        return Process.Start(start) ?? throw new InvalidOperationException("Owned fake child did not start.");
    }
    private static void Stop(Process process)
    {
        if (!process.HasExited) { process.Kill(); Check(process.WaitForExit(4000), "Owned fake child did not exit."); }
    }
    private static bool Exited(int pid)
    {
        try { using var process = Process.GetProcessById(pid); return process.HasExited; }
        catch (ArgumentException) { return true; }
    }
    private static int Marker(string root, string name)
    {
        string path = Path.Combine(root, name + ".pid");
        int pid = 0;
        Wait(() =>
        {
            try { return File.Exists(path) && int.TryParse(File.ReadAllText(path), out pid) && pid > 0; }
            catch (IOException) { return false; }
        }, "Owned fake PID marker was not published.");
        return pid;
    }
    private static void Publish(string root, string name) => File.WriteAllText(Path.Combine(root, name + ".pid"), Pid.ToString());

    private sealed class BrokenReader : TextReader
    {
        private bool read;
        public override int Read(char[] buffer, int index, int count)
        {
            if (read) throw new IOException(PrivateFixture + @" C:\private\audio.wav");
            read = true;
            string partial = "partial recognized words";
            partial.CopyTo(0, buffer, index, partial.Length);
            return partial.Length;
        }
        public override int Read() => throw new IOException(PrivateFixture + @" C:\private\audio.wav");
    }
    private static void FailedDrains()
    {
        var broken = TranscriptionRunner.Drain(new BrokenReader(), 4096, false);
        var complete = TranscriptionRunner.Drain(new StringReader("complete words"), 4096, false);
        var empty = TranscriptionRunner.Drain(new StringReader(""), 1, true);
        Check(broken.ReadFailed && broken.Text == "partial recognized words", "Read failure fixture did not retain its partial buffer.");
        foreach (var result in new[] { TranscriptionRunner.Complete(0, broken, empty), TranscriptionRunner.Complete(0, complete, broken) })
            Check(result.Status == TranscriptionStatus.Failed && result.Text.Length == 0 && !result.Detail.Contains(PrivateFixture) &&
                !result.Detail.Contains("partial recognized words") && !result.Detail.Contains(@"C:\"), "Partial output became success or leaked diagnostics.");
        Check(TranscriptionRunner.Complete(0, complete, empty).Text == "complete words", "Complete functional transcript output changed.");
        Check(!RunnerOptions.TryParse(new[] { PrivateFixture + @" C:\private\model.bin" }, out _, out string usage) &&
            usage == "Unknown argument.", "Rejected arguments leaked their value.");
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        var lines = new ConcurrentQueue<string>();
        var bridge = new PillRunnerBridge(lines.Enqueue); bridge.Begin(VsCopilotChatVoice.Pill.PillHint.None);
        var cancelled = bridge.Transcribe((_, token) => { token.ThrowIfCancellationRequested(); throw new InvalidOperationException(); }, "unused", cancel.Token);
        Check(cancelled.Status == TranscriptionStatus.Cancelled && lines.Any(line => line.StartsWith("cancel ")) &&
            !lines.Any(line => line.StartsWith("fail ")), "Requested engine cancellation became a failure.");
    }
    private static void PillInput(string pillHost)
    {
        Type program = Assembly.LoadFrom(pillHost).GetType("VsCopilotChatVoice.PillHost.Program", true)!;
        MethodInfo read = program.GetMethod("ReadInput", BindingFlags.Static | BindingFlags.NonPublic)!;
        TextWriter previous = Console.Error;
        using var error = new StringWriter();
        try
        {
            Console.SetError(error);
            Check((int)read.Invoke(null, new object[] { new BrokenReader(), new Action<string>(_ => { }) })! == 3,
                "Pill input failure returned normal EOF success.");
            Check(error.ToString().Contains("IOException") && !error.ToString().Contains(PrivateFixture) && !error.ToString().Contains(@"C:\"),
                "Pill input diagnostic leaked exception contents.");
            Check((int)read.Invoke(null, new object[] { new StringReader("quit\n"), new Action<string>(_ => { }) })! == 0,
                "Normal pill EOF changed to failure.");
        }
        finally { Console.SetError(previous); }
    }
    private static void RunnerDiagnostics(string runner, string root)
    {
        foreach (bool exists in new[] { false, true })
        {
            string badHost = Path.Combine(root, exists ? "invalid.exe" : "absent.exe");
            if (exists) File.WriteAllText(badHost, PrivateFixture);
            var start = new ProcessStartInfo(runner, "--check --engine \"" + Executable + "\" --model \"" + Path.Combine(root, "model.bin") +
                "\" --chat-hwnd 1 --host \"" + badHost + "\"")
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Owned runner did not start.");
            Task<string> output = process.StandardOutput.ReadToEndAsync(), error = process.StandardError.ReadToEndAsync();
            try
            {
                Check(process.WaitForExit(6000) && process.ExitCode == 5, "Missing or invalid optional host did not return host failure.");
                string diagnostic = error.GetAwaiter().GetResult() + output.GetAwaiter().GetResult();
                Check(!diagnostic.Contains(root) && !diagnostic.Contains(badHost) && !diagnostic.Contains(PrivateFixture), "Runner host failure leaked paths/content.");
            }
            finally { Stop(process); }
        }
    }
    private static void SpeechWorker(string root)
    {
        foreach (string failure in new[] { "killed", "subscriber", "error" })
        {
            string name = WorkerProtocol.NewPipeName();
            using var host = new SpeechWorkerHost(name, null);
            using var child = Child("--p6f-fake-child speech " + name);
            host.Attach(Process.GetProcessById(child.Id));
            var faults = new ConcurrentQueue<string>();
            var laterFaults = new ConcurrentQueue<string>();
            host.Faulted += reason => { faults.Enqueue(reason); if (failure != "error") throw new InvalidOperationException(PrivateFixture); };
            host.Faulted += laterFaults.Enqueue;
            if (failure == "subscriber") host.Progress += (_, _) => throw new InvalidOperationException(PrivateFixture);
            try
            {
                host.ConnectAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
                Task<string?> ready = child.StandardOutput.ReadLineAsync();
                Check(ready.Wait(4000) && ready.Result == "fake-speech-ready", "Fake speech worker did not bind.");
                if (failure == "killed") Stop(child);
                else host.SpeakAsync(failure).GetAwaiter().GetResult();
                Wait(() => !faults.IsEmpty, "Speech worker loss/handler fault was silent.");
                using var pause = SpeechWorkerHost.PauseForCapture();
                Check(pause.StopOwnedAsync().Wait(6000), "A failed speech event subscriber prevented owned-worker retirement.");
                Check(child.HasExited && !host.IsActive, "Failed speech worker remained active/alive.");
                Check(laterFaults.Count == faults.Count, "An earlier throwing fault subscriber skipped the later consumer.");
                Check(faults.All(reason => !reason.Contains(PrivateFixture) && !reason.Contains(@"C:\")), "Worker error payload reached diagnostic subscribers.");
                if (failure == "error") Check(faults.Contains("The speech worker reported an error."), "Worker error was not safely classified.");
            }
            finally { host.Dispose(); Stop(child); }
        }
    }
    private sealed class UnplugSource : IAudioSource
    {
        public event EventHandler? Ready;
        public event EventHandler<PcmDataEventArgs>? DataAvailable;
        public event EventHandler<AudioStoppedEventArgs>? Stopped;
        internal readonly ManualResetEventSlim Listening = new ManualResetEventSlim();
        internal int Disposals;
        internal Exception? DisposalError;
        internal Action? BeforeStop;
        internal Exception? StartError, StopError;
        internal bool SuppressStopAcknowledgement;
        public void Start()
        { if (StartError != null) throw StartError; Ready?.Invoke(this, EventArgs.Empty); DataAvailable?.Invoke(this, new PcmDataEventArgs(new byte[1600], 1600)); Listening.Set(); }
        internal void Unplug() => Stopped?.Invoke(this, new AudioStoppedEventArgs(new IOException(PrivateFixture)));
        public void Stop() { BeforeStop?.Invoke(); if (StopError != null) throw StopError; if (!SuppressStopAcknowledgement) Stopped?.Invoke(this, new AudioStoppedEventArgs()); }
        public void Dispose() { Interlocked.Increment(ref Disposals); if (DisposalError != null) throw DisposalError; }
    }
    private static void TimedOutSessionCleanup(string root)
    {
        using var stopEntered = new ManualResetEventSlim(); using var stopGate = new ManualResetEventSlim();
        var source = new UnplugSource { BeforeStop = () => { stopEntered.Set(); stopGate.Wait(); } };
        string path = Path.Combine(root, "capture-" + Guid.NewGuid().ToString("N") + ".wav");
        using var session = new CaptureSession(source, path, TimeSpan.FromSeconds(30), 640000);
        session.Start(); Check(source.Listening.Wait(4000), "Timed-out disposal fixture never reached Listening.");
        try
        {
            session.Cancel(); Check(stopEntered.Wait(4000), "Fake native stop did not block.");
            bool timedOut = false;
            try { session.Dispose(); } catch (TimeoutException) { timedOut = true; }
            Check(timedOut && !session.Completion.IsCompleted, "Blocked cleanup did not retain its pending session.");
        }
        finally { stopGate.Set(); }
        Wait(() => session.Completion.IsCompleted, "Released fake native cleanup did not finish.");
        session.Dispose();
        foreach (string name in new[] { "stopRequested", "sourceStopped" })
        {
            var signal = (ManualResetEventSlim)typeof(CaptureSession).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(session)!;
            bool retired = false;
            try { signal.Wait(0); } catch (ObjectDisposedException) { retired = true; }
            Check(retired, "Retry after timeout silently skipped capture synchronization cleanup.");
        }
        Check(source.Disposals == 1 && !File.Exists(path), "Retried native cleanup leaked a source or owned WAV.");
        source.Listening.Dispose();

        stopEntered.Reset(); stopGate.Reset();
        var retainedSource = new UnplugSource { BeforeStop = () => { stopEntered.Set(); stopGate.Wait(); } };
        var gestures = new InputGestureCoordinator(GestureMode.Hold); string ownershipName = Ownership();
        using var ownership = new RecordingOwnership(ownershipName);
        using var driver = new ExternalCaptureDriver(gestures, ownership, () => retainedSource, root, TimeSpan.FromSeconds(30), 640000);
        driver.Apply(gestures.KeyDown(GestureKey.RightCtrl, true, true));
        Wait(() => { driver.Pump(); return gestures.State == GestureState.Listening; }, "Retained-native fixture did not become ready.");
        try
        {
            bool timedOut = false; try { driver.Dispose(); } catch (TimeoutException) { timedOut = true; }
            Check(timedOut && stopEntered.IsSet && driver.Active && !driver.CaptureFinished && ownership.IsOwner,
                "Actual pending native stop did not retain its session and recording ownership.");
            OwnershipResult acquired = Task.Run(() => { using var foreign = new RecordingOwnership(ownershipName); return foreign.TryAcquire(); }).GetAwaiter().GetResult();
            Check(acquired == OwnershipResult.Busy, "Actual pending native stop allowed another recording owner.");
        }
        finally { stopGate.Set(); }
        Wait(() => driver.CaptureFinished, "Released native driver did not settle."); driver.Dispose();
        Check(!driver.Active && !ownership.IsOwner && retainedSource.Disposals == 1 && Directory.GetFiles(root, "capture-*.wav").Length == 0,
            "Native retirement retry failed to release its session, ownership or WAV.");
        retainedSource.Listening.Dispose();
    }

    private static void CompletedTimeoutOwnership(string root)
    {
        foreach (string kind in new[] { "startup", "stop", "acknowledgement" })
        {
            var failed = new UnplugSource
            {
                StartError = kind == "startup" ? new TimeoutException(PrivateFixture) : null,
                StopError = kind == "stop" ? new TimeoutException(PrivateFixture) : null,
                SuppressStopAcknowledgement = kind == "acknowledgement"
            };
            var healthy = new UnplugSource(); int starts = 0;
            var gestures = new InputGestureCoordinator(GestureMode.Hold);
            string name = Ownership(); using var ownership = new RecordingOwnership(name);
            using var driver = new ExternalCaptureDriver(gestures, ownership, () => starts++ == 0 ? failed : healthy,
                root, TimeSpan.FromSeconds(30), 640000);
            Check(driver.Apply(gestures.KeyDown(GestureKey.RightCtrl, true, true)) == null, "Timeout fixture did not start capture.");
            if (kind != "startup")
            {
                Wait(() => { driver.Pump(); return gestures.State == GestureState.Listening; }, "Timeout fixture did not become ready.");
                driver.Apply(gestures.KeyUp(GestureKey.RightCtrl));
            }
            CaptureOutcome? outcome = null;
            Wait(() => (outcome = driver.Pump()) != null, "Original timeout did not settle capture.");
            Check(outcome?.Kind == CaptureOutcomeKind.Failed && outcome.Error?.GetBaseException() is TimeoutException,
                "Original startup/stop timeout was not reported as capture failure.");
            Check(!driver.Active && !ownership.IsOwner && !driver.CleanupPending && Directory.GetFiles(root, "capture-*.wav").Length == 0,
                "Completed timeout was mistaken for unfinished native cleanup.");
            OwnershipResult acquired = Task.Run(() => { using var foreign = new RecordingOwnership(name); return foreign.TryAcquire(); }).GetAwaiter().GetResult();
            Check(acquired == OwnershipResult.Acquired, "Completed timeout retained the recording mutex.");
            gestures.KeyUp(GestureKey.RightCtrl);
            Check(driver.Apply(gestures.KeyDown(GestureKey.RightCtrl, true, true)) == null && driver.Active,
                "Completed timeout prevented the next capture.");
            Wait(() => { driver.Pump(); return gestures.State == GestureState.Listening; }, "Next capture never became ready.");
            driver.Apply(gestures.KeyUp(GestureKey.RightCtrl)); outcome = null;
            Wait(() => (outcome = driver.Pump()) != null, "Next capture never settled.");
            Check(outcome?.Kind == CaptureOutcomeKind.Completed && !ownership.IsOwner && failed.Disposals == 1 && healthy.Disposals == 1,
                "Next capture after original timeout did not retire normally.");
            File.Delete(outcome!.WavePath!); failed.Listening.Dispose(); healthy.Listening.Dispose();
        }
    }

    private sealed class ThrowingRemovalSource : IAudioSource
    {
        private EventHandler? ready;
        private EventHandler<PcmDataEventArgs>? data;
        private EventHandler<AudioStoppedEventArgs>? stopped;
        private int retired;
        internal readonly int Mask;
        internal readonly ManualResetEventSlim Listening = new ManualResetEventSlim();
        internal int ReadyRemovals, DataRemovals, StopRemovals, Stops, DisposeCalls, Retirements;
        internal ThrowingRemovalSource(int mask) { Mask = mask; }
        public event EventHandler? Ready
        { add { ready += value; } remove { ReadyRemovals++; if ((Mask & 1) != 0 || ((Mask & 8) != 0 && ReadyRemovals == 2)) throw new IOException(PrivateFixture); ready -= value; } }
        public event EventHandler<PcmDataEventArgs>? DataAvailable
        { add { data += value; } remove { DataRemovals++; if ((Mask & 2) != 0) throw new IOException(PrivateFixture); data -= value; } }
        public event EventHandler<AudioStoppedEventArgs>? Stopped
        { add { stopped += value; } remove { StopRemovals++; if ((Mask & 4) != 0) throw new IOException(PrivateFixture); stopped -= value; } }
        public void Start()
        { ready?.Invoke(this, EventArgs.Empty); data?.Invoke(this, new PcmDataEventArgs(new byte[1600], 1600)); Listening.Set(); }
        public void Stop() { Stops++; stopped?.Invoke(this, new AudioStoppedEventArgs()); }
        public void Dispose()
        {
            DisposeCalls++;
            if (Interlocked.Exchange(ref retired, 1) != 0) return;
            Retirements++; ready = null; data = null; stopped = null;
        }
    }
    private static void ThrowingEventRemovals(string root)
    {
        foreach (int mask in new[] { 1, 2, 4, 7, 8 })
        {
            var source = new ThrowingRemovalSource(mask);
            string path = Path.Combine(root, "capture-" + Guid.NewGuid().ToString("N") + ".wav");
            if (mask != 8)
            using (var session = new CaptureSession(source, path, TimeSpan.FromSeconds(30), 640000))
            {
                session.Start(); Check(source.Listening.Wait(4000), "Event-removal fixture did not become ready."); session.Stop();
                Wait(() => session.Completion.IsCompleted, "Throwing event removal prevented capture completion.");
                Check(session.Completion.IsFaulted && session.Completion.Exception!.Flatten().InnerExceptions.Count == (mask == 7 ? 3 : 1),
                    "Event-removal failures were lost or capture looked successful.");
                bool failed = false; try { session.Dispose(); } catch (Exception error) when (error is IOException || error is AggregateException) { failed = true; }
                Check(failed && !session.NativeCleanupPending && source.ReadyRemovals == 1 && source.DataRemovals == 1 && source.StopRemovals == 1 &&
                    source.Stops == 1 && source.DisposeCalls == 1 && source.Retirements == 1 && !File.Exists(path),
                    "Throwing event removal skipped another removal, source/stream/WAV retirement or failure propagation.");
            }
            source.Listening.Dispose();

            var operationSource = new ThrowingRemovalSource(mask); string name = Ownership();
            var operation = new RecordingOperation(() => operationSource, 30, root, name); bool transcribed = false;
            Task<int> task = Task.Factory.StartNew(() => operation.Run((_, _) => { transcribed = true; return 1; }, _ => { }, CancellationToken.None),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Check(operationSource.Listening.Wait(4000), "Operation event-removal fixture did not become ready."); operation.Stop();
            Wait(() => task.IsCompleted, "Throwing event removal left RecordingOperation waiting indefinitely.");
            Check(task.IsFaulted && task.Exception!.Flatten().InnerExceptions.Count == (mask == 7 ? 4 : mask == 1 ? 2 : 1) &&
                !transcribed && operationSource.ReadyRemovals == 2 && operationSource.DataRemovals == 1 && operationSource.StopRemovals == 1 &&
                operationSource.Stops == 1 && operationSource.DisposeCalls == 2 && operationSource.Retirements == 1 && !File.Exists(operation.WavePath),
                "Operation event cleanup skipped retirement, lost failure or left a WAV.");
            using var ownership = new RecordingOwnership(name);
            Check(ownership.TryAcquire() == OwnershipResult.Acquired, "Throwing unsubscribe retained recording ownership.");
            _ = task.Exception; operationSource.Listening.Dispose();
        }
    }

    private static void DriverCleanup(string root)
    {
        foreach (bool disposing in new[] { true, false })
        {
            var source = new UnplugSource();
            var gestures = new InputGestureCoordinator(GestureMode.Hold);
            using var ownership = new RecordingOwnership(Ownership());
            using var driver = new ExternalCaptureDriver(gestures, ownership, () => source, root, TimeSpan.FromSeconds(30), 640000);
            Check(driver.Apply(gestures.KeyDown(GestureKey.RightCtrl, true, true)) == null, "Cleanup fixture did not start capture.");
            Wait(() => { driver.Pump(); return gestures.State == GestureState.Listening; }, "Cleanup fixture did not become ready.");
            driver.Apply(gestures.KeyUp(GestureKey.RightCtrl));
            Wait(() => driver.CaptureFinished, "Cleanup fixture did not finish capture.");
            string path = Directory.GetFiles(root, "capture-*.wav").Single();
            using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (disposing)
                {
                    bool failed = false;
                    try { driver.Dispose(); } catch (AggregateException) { failed = true; }
                    Check(failed, "Driver disposal silently left its locked owned WAV.");
                }
                else
                {
                    driver.Apply(gestures.Cancel("FixtureCancelled"));
                    CaptureOutcome? outcome = driver.Pump();
                    Check(outcome?.Kind == CaptureOutcomeKind.Failed && outcome.Reason == "CaptureCleanupFailed" && outcome.Error != null,
                        "Cancellation hid failed owned WAV cleanup.");
                }
                Check(driver.CleanupPending && !driver.Active && !ownership.IsOwner && File.Exists(path), "Failed deletion lost its owned path or retained stopped audio ownership.");
                bool retryFailed = false;
                try { driver.Dispose(); } catch (AggregateException) { retryFailed = true; }
                Check(retryFailed && driver.CleanupPending, "Still-locked deletion retry claimed successful cleanup.");
            }
            driver.Dispose();
            Check(!driver.CleanupPending && !File.Exists(path), "Unlocked retry did not delete the retained owned WAV.");
            source.Listening.Dispose();
        }

        foreach (bool invalidStart in new[] { true, false })
        {
            var source = new UnplugSource { DisposalError = new IOException(PrivateFixture) };
            var gestures = new InputGestureCoordinator(GestureMode.Hold);
            using var ownership = new RecordingOwnership(Ownership());
            using var driver = new ExternalCaptureDriver(gestures, ownership, () => source, root,
                invalidStart ? TimeSpan.Zero : TimeSpan.FromSeconds(30), 640000);
            CaptureOutcome? outcome = driver.Apply(gestures.KeyDown(GestureKey.RightCtrl, true, true));
            if (invalidStart)
            {
                var errors = (outcome?.Error as AggregateException)?.Flatten().InnerExceptions;
                Check(outcome?.Kind == CaptureOutcomeKind.Failed && outcome.Reason == "CaptureStartCleanupFailed" && errors?.Count == 2 &&
                    errors.Any(error => error is ArgumentOutOfRangeException) && errors.Any(error => error is IOException),
                    "Startup cleanup discarded the secondary source-disposal failure.");
            }
            else
            {
                Wait(() => { driver.Pump(); return gestures.State == GestureState.Listening; }, "Disposal fixture never became ready.");
                driver.Apply(gestures.KeyUp(GestureKey.RightCtrl));
                Wait(() => driver.CaptureFinished, "Failed disposal fixture did not finish.");
                bool failed = false;
                try { driver.Dispose(); } catch (AggregateException error) { failed = error.Flatten().InnerExceptions.Any(item => item is IOException); }
                Check(failed, "Driver disposal hid its source-disposal failure.");
            }
            Check(!ownership.IsOwner && !driver.Active && Directory.GetFiles(root, "capture-*.wav").Length == 0,
                "Failed source cleanup left WAV/active capture ownership.");
            source.Listening.Dispose();
        }
    }

    private sealed class BrokenWriter : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;
        public override void WriteLine(string? value) => throw new IOException(PrivateFixture);
    }
    private sealed class BrokenTraceListener : TraceListener
    {
        public override void Write(string? message) => throw new IOException(PrivateFixture);
        public override void WriteLine(string? message) => throw new IOException(PrivateFixture);
    }
    private static void CleanupDiagnostics(string root)
    {
        string stale = Path.Combine(root, RecordingHygiene.FilePrefix + Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllBytes(stale, new byte[4]); File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddHours(-2));
        TextWriter previous = Console.Error;
        using var diagnostic = new StringWriter();
        try
        {
            Console.SetError(diagnostic);
            using (var locked = new FileStream(stale, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(RecordingHygiene.SweepStale(root, DateTime.UtcNow, RecordingHygiene.StaleAfter) == 0 && File.Exists(stale),
                    "Stale locked WAV cleanup claimed deletion.");
            Check(diagnostic.ToString().Contains("Stale recording deletion failed: IOException.") && !diagnostic.ToString().Contains(root),
                "Stale WAV cleanup failure was silent or exposed its path.");
            Check(RecordingHygiene.SweepStale(root, DateTime.UtcNow, RecordingHygiene.StaleAfter) == 1 && !File.Exists(stale),
                "Stale WAV did not become removable after its isolated lock ended.");
            diagnostic.GetStringBuilder().Clear();
            Check(RecordingHygiene.SweepStale(Path.Combine(root, "missing"), DateTime.UtcNow, RecordingHygiene.StaleAfter) == 0 &&
                diagnostic.ToString().Contains("Stale recording enumeration failed: DirectoryNotFoundException.") && !diagnostic.ToString().Contains(root),
                "Failed stale enumeration was unobserved or leaked its path.");
            using var notice = new CapturePill(Path.Combine(root, "missing-pill.exe"), Pid, _ => throw new IOException(PrivateFixture), _ => true);
            notice.Begin(1); notice.Ready(); notice.Cancel();
            using var trace = new CapturePill(Path.Combine(root, "missing-pill.exe"), Pid, _ => { }, _ => throw new InvalidOperationException(PrivateFixture),
                () => 1, _ => throw new IOException(PrivateFixture));
            trace.Prewarm();
            Check(notice.DiagnosticCallbackFailures == 1 && trace.DiagnosticCallbackFailures == 1 &&
                diagnostic.ToString().Contains("Optional pill notice callback failed: IOException.") &&
                diagnostic.ToString().Contains("Optional pill trace callback failed: IOException.") &&
                !diagnostic.ToString().Contains(PrivateFixture) && !diagnostic.ToString().Contains(root),
                "Optional-pill callback failure was hidden, leaked data, or escaped isolation.");
            using var broken = new BrokenWriter(); using var brokenTrace = new BrokenTraceListener();
            int failures = RecordingHygiene.DiagnosticFailures;
            Console.SetError(broken); Trace.Listeners.Add(brokenTrace);
            try { notice.Begin(1); Check(notice.DiagnosticCallbackFailures == 2 && RecordingHygiene.DiagnosticFailures >= failures + 2,
                "Broken stderr/trace diagnostics escaped optional isolation or lost failure evidence."); }
            finally { Trace.Listeners.Remove(brokenTrace); }
        }
        finally { Console.SetError(previous); if (File.Exists(stale)) File.Delete(stale); }
    }
    private static void MicrophoneUnplug(string root)
    {
        using var source = new UnplugSource();
        string name = Ownership();
        var operation = new RecordingOperation(() => source, 30, root, name);
        bool transcribed = false;
        Task<int> task = Task.Factory.StartNew(() => operation.Run((_, _) => { transcribed = true; return 1; }, _ => { }, CancellationToken.None),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Check(source.Listening.Wait(4000), "Fake microphone did not reach Listening."); source.Unplug();
        Wait(() => task.IsCompleted, "Unplugged microphone did not retire.");
        bool refused = false;
        try { task.GetAwaiter().GetResult(); } catch (IOException) { refused = true; }
        Check(refused && !transcribed && source.Disposals > 0 && !File.Exists(operation.WavePath), "Unplug did not fail cleanly before transcription.");
        using var ownership = new RecordingOwnership(name);
        Check(ownership.TryAcquire() != OwnershipResult.Busy, "Unplug retained recording ownership.");
        source.Listening.Dispose();
    }
    private static void EngineCrash(string root)
    {
        string? previous = Environment.GetEnvironmentVariable(RootVariable);
        Environment.SetEnvironmentVariable(RootVariable, root);
        try
        {
            var runner = new TranscriptionRunner(new EngineConfiguration(Executable, Path.Combine(root, "model.bin"), "en")
                { LeadingArguments = "--p6f-fake-child engine-crash" }, TimeSpan.FromSeconds(10));
            string wav = Path.Combine(root, "fixture.wav"); File.WriteAllBytes(wav, new byte[4]);
            TranscriptionResult result = runner.Run(wav, CancellationToken.None);
            int child = Marker(root, "engine-child");
            Wait(() => Exited(child), "Crashing engine left its owned child running.");
            Check(result.Status == TranscriptionStatus.Failed && result.Text.Length == 0 && !result.Detail.Contains(PrivateFixture) &&
                !result.Detail.Contains(root), "Crashing engine retained partial text or echoed stderr.");
        }
        finally { Environment.SetEnvironmentVariable(RootVariable, previous); }
    }
    internal static bool IsFakePill(string[] args) => args.Length == 3 && args[0] == "--chat-hwnd" &&
        args[2] == "--capture-lifecycle" && Environment.GetEnvironmentVariable(RootVariable) != null;
    internal static int FakePill()
    {
        string root = Environment.GetEnvironmentVariable(RootVariable)!; Publish(root, "pill");
        string? line; while ((line = Console.ReadLine()) != null) if (line == "quit") return 0;
        return 0;
    }
    private static void KilledPill(string root)
    {
        string? previous = Environment.GetEnvironmentVariable(RootVariable); Environment.SetEnvironmentVariable(RootVariable, root);
        const string logVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_LOG", modeVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_MODE";
        string? previousLog = Environment.GetEnvironmentVariable(logVariable), previousMode = Environment.GetEnvironmentVariable(modeVariable);
        Environment.SetEnvironmentVariable(logVariable, Path.Combine(root, "pill.log"));
        Environment.SetEnvironmentVariable(modeVariable, null);
        var notices = new ConcurrentQueue<string>();
        try
        {
            using var pill = new CapturePill(Executable, Pid, notices.Enqueue, _ => true, trace: _ => throw new IOException(PrivateFixture));
            pill.Begin(1); pill.Ready();
            int pid = Marker(root, "pill");
            using var owned = Process.GetProcessById(pid); Stop(owned);
            Wait(() => !notices.IsEmpty, "Killed optional pill was not reported lost.");
            Check(notices.Contains("HostExited") || notices.Contains("PipeFailed"), "Killed pill received no fixed loss reason.");
            pill.Dispose(); Check(owned.HasExited, "Killed pill remained alive after disposal.");
            Check(pill.DiagnosticCallbackFailures > 0, "Host diagnostic callback failure bypassed optional isolation reporting.");
        }
        finally
        {
            Environment.SetEnvironmentVariable(RootVariable, previous);
            Environment.SetEnvironmentVariable(logVariable, previousLog);
            Environment.SetEnvironmentVariable(modeVariable, previousMode);
        }
    }
    private static NamedPipeClientStream Connect(int owner, int backend, Guid session)
    {
        var pipe = new NamedPipeClientStream(".", InputControllerProtocol.PipeName(owner), PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(4000);
        using var timeout = new CancellationTokenSource(4000);
        InputMessage hello = InputControllerProtocol.ReadAsync(pipe, timeout.Token).GetAwaiter().GetResult();
        if (hello.Peer != backend || (hello.Kind != InputMessageKind.CaptureBackend && hello.Kind != InputMessageKind.CaptureLevels))
            throw new IOException("Fake backend capability mismatch.");
        InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Bind, session, 0, owner), timeout.Token).GetAwaiter().GetResult();
        if (InputControllerProtocol.ReadAsync(pipe, timeout.Token).GetAwaiter().GetResult().Kind != InputMessageKind.Bound) throw new IOException("Fake backend bind failed.");
        return pipe;
    }
    private static void OwnerExit(string root)
    {
        using var owner = Child("--p6f-fake-child owner \"" + root + "\"");
        int backend = 0;
        try
        {
            Task<string?> ready = owner.StandardOutput.ReadLineAsync();
            Check(ready.Wait(6000) && ready.Result == "fake-owner-listening", "Owner-exit fixture never reached Listening.");
            backend = Marker(root, "backend");
            Check(!Exited(backend) && Directory.GetFiles(root, "vcv-record-*.wav").Length == 1, "Owner-exit fixture was not actively recording.");
            owner.StandardInput.WriteLine("exit");
            Check(owner.WaitForExit(4000) && owner.ExitCode == 0, "Owned fake owner did not exit.");
            Wait(() => Exited(backend), "Owner exit left its recording backend alive.");
            Check(Directory.GetFiles(root, "vcv-record-*.wav").Length == 0, "Owner exit during Listening left its owned WAV.");
        }
        finally
        {
            Stop(owner);
            if (backend != 0 && !Exited(backend)) { using var process = Process.GetProcessById(backend); Stop(process); }
        }
    }
    internal static int FakeChild(string[] args)
    {
        if (args[1] == "speech")
        {
            using var pipe = new NamedPipeClientStream(".", args[2], PipeDirection.InOut, PipeOptions.Asynchronous);
            pipe.Connect(5000); Console.WriteLine("fake-speech-ready");
            var reader = new BoundedLineReader(pipe);
            string? line;
            while ((line = reader.ReadLineAsync(CancellationToken.None).GetAwaiter().GetResult()) != null)
            {
                WorkerMessage? command = WorkerProtocol.TryParse(line);
                if (command?.Type == WorkerProtocol.Shutdown) return 0;
                if (command?.Type != WorkerProtocol.Speak) continue;
                byte[] response = WorkerProtocol.Serialize(command.Text == "error" ? new WorkerMessage
                    { Type = WorkerProtocol.Error, Generation = command.Generation, Message = PrivateFixture + @" C:\private\audio.wav" } :
                    new WorkerMessage { Type = WorkerProtocol.Progress, Generation = command.Generation, Offset = 0 });
                pipe.Write(response, 0, response.Length); pipe.Flush();
            }
            return 0;
        }
        if (args[1] == "wait") { Thread.Sleep(30000); return 0; }
        if (args[1] == "engine-crash")
        {
            Thread.Sleep(500); // Let the runner attach its job before the engine creates a child.
            string root = Environment.GetEnvironmentVariable(RootVariable)!;
            using var child = Child("--p6f-fake-child wait");
            File.WriteAllText(Path.Combine(root, "engine-child.pid"), child.Id.ToString());
            Console.WriteLine("partial recognized words"); Console.Error.WriteLine(PrivateFixture + " " + root);
            return 7;
        }
        if (args[1] == "backend")
        {
            string root = args[2]; int owner = int.Parse(args[3]); Publish(root, "backend");
            using var cancel = new CancellationTokenSource(); using var process = Process.GetProcessById(owner);
            process.EnableRaisingEvents = true; process.Exited += (_, _) => cancel.Cancel();
            if (process.HasExited) cancel.Cancel();
            try
            {
                var runner = new TranscriptionRunner(new EngineConfiguration(Executable, Path.Combine(root, "model.bin"), "en"), TimeSpan.FromSeconds(5));
                CaptureControllerServer.RunAsync(owner, () => new RecordingOperation(() => new UnplugSource(), 30, root, Ownership()),
                    runner, cancel.Token, () => Console.WriteLine("fake-backend-ready"), _ => { }).GetAwaiter().GetResult();
                return 0;
            }
            catch (Exception error) when (error is OperationCanceledException || error is IOException || error is ObjectDisposedException) { return 1; }
        }
        if (args[1] == "owner")
        {
            string root = args[2]; using var backend = Child("--p6f-fake-child backend \"" + root + "\" " + Pid);
            Task<string?> ready = backend.StandardOutput.ReadLineAsync();
            if (!ready.Wait(4000) || ready.Result != "fake-backend-ready") return 2;
            Guid session = Guid.NewGuid(); using var pipe = Connect(Pid, backend.Id, session);
            using var timeout = new CancellationTokenSource(4000);
            InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Start, session, 1, Pid), timeout.Token).GetAwaiter().GetResult();
            if (InputControllerProtocol.ReadAsync(pipe, timeout.Token).GetAwaiter().GetResult().Kind != InputMessageKind.Ready) return 2;
            Console.WriteLine("fake-owner-listening"); Console.ReadLine(); Environment.Exit(0); return 0;
        }
        return 2;
    }
    internal static int Run(string[] args)
    {
        if (args.Length == 3) return Run(args[1], args[2]);
        if (args.Length == 1) return Run(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.VoiceRunner.exe"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.PillHost.exe"));
        Console.Error.WriteLine("The external failure probe requires no values or both owned executable paths.");
        return 2;
    }

    internal static int Run(string runner, string pillHost)
    {
        assertions = 0;
        string root = Path.Combine(Environment.CurrentDirectory, ".p6f-ext", "probes", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "model.bin"), new byte[] { 0x6c, 0x6d, 0x67, 0x67, 1 });
        string stage = "drains";
        try
        {
            FailedDrains(); stage = "cleanup-diagnostics"; CleanupDiagnostics(root); stage = "driver-cleanup"; DriverCleanup(root);
            stage = "timed-out-session-cleanup"; TimedOutSessionCleanup(root);
            stage = "completed-timeout-ownership"; CompletedTimeoutOwnership(root);
            stage = "throwing-event-removals"; ThrowingEventRemovals(root);
            stage = "pill-input"; PillInput(pillHost); stage = "runner"; RunnerDiagnostics(runner, root);
            stage = "speech"; SpeechWorker(root); stage = "unplug"; MicrophoneUnplug(root); stage = "engine-crash"; EngineCrash(root);
            stage = "pill-killed"; KilledPill(root); stage = "owner-exit"; OwnerExit(root);
            Console.WriteLine("PASS: external failure/cleanup, " + assertions + " assertions; owned fake processes only.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: external failure/cleanup " + stage + ": " + (error is ProbeFailure ? error.Message : error.GetType().Name)); return 1; }
        finally { Directory.Delete(root, true); }
    }
}
