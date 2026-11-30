using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Gestures;

// Exercises the external capture adapter with synthetic audio sources only; no microphone is opened.
internal static class InputCaptureRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static byte[] Pcm(int samples)
    {
        byte[] bytes = new byte[samples * 2];
        for (int i = 0; i < samples; i++) { bytes[i * 2] = 0x10; bytes[i * 2 + 1] = 0x01; }
        return bytes;
    }

    private sealed class Source : IAudioSource
    {
        public event EventHandler Ready;
        public event EventHandler<PcmDataEventArgs> DataAvailable;
        public event EventHandler<AudioStoppedEventArgs> Stopped;
        internal bool AutoReady = true;
        internal bool HangStop;
        internal readonly ManualResetEventSlim StopGate = new ManualResetEventSlim(false);
        internal Exception StartError;
        internal int Starts, Stops, Disposals;

        public void Start()
        {
            Interlocked.Increment(ref Starts);
            if (StartError != null) throw StartError;
            if (AutoReady) SignalReady();
        }

        public void Stop()
        {
            Interlocked.Increment(ref Stops);
            // Models a native stop call that blocks: the capture thread cannot retire until the gate opens.
            if (HangStop) StopGate.Wait();
            Stopped?.Invoke(this, new AudioStoppedEventArgs());
        }

        public void Dispose() { Interlocked.Increment(ref Disposals); }
        internal void SignalReady() { Ready?.Invoke(this, EventArgs.Empty); }
        internal void Emit(byte[] bytes) { DataAvailable?.Invoke(this, new PcmDataEventArgs(bytes, bytes.Length)); }
        internal void End(Exception error) { Stopped?.Invoke(this, new AudioStoppedEventArgs(error)); }
    }

    private sealed class Rig : IDisposable
    {
        private readonly string root;
        internal readonly InputGestureCoordinator Gestures;
        internal readonly RecordingOwnership Ownership;
        internal readonly ExternalCaptureDriver Driver;
        internal readonly string Name;
        internal readonly List<Source> Sources = new List<Source>();
        internal Action<Source> Configure = s => { };
        internal Exception FactoryError;

        internal Rig(string root, GestureMode mode = GestureMode.Hold, string name = null,
            TimeSpan? duration = null, int maxBytes = 640000)
        {
            this.root = root;
            Name = name ?? GestureRegressionTests.NewName();
            Gestures = new InputGestureCoordinator(mode);
            Ownership = new RecordingOwnership(Name);
            Driver = new ExternalCaptureDriver(Gestures, Ownership, Create, root,
                duration ?? TimeSpan.FromSeconds(30), maxBytes);
        }

        internal Source Last => Sources.LastOrDefault();

        private IAudioSource Create()
        {
            if (FactoryError != null) throw FactoryError;
            var source = new Source();
            Configure(source);
            Sources.Add(source);
            return source;
        }

        internal void Until(Func<bool> condition, string message)
        {
            Check(SpinWait.SpinUntil(() => { Driver.Pump(); return condition(); }, TimeSpan.FromSeconds(4)), message);
        }

        internal CaptureOutcome Settle()
        {
            CaptureOutcome outcome = null;
            Check(SpinWait.SpinUntil(() => (outcome = Driver.Pump()) != null, TimeSpan.FromSeconds(4)),
                "Capture did not retire within the test deadline.");
            return outcome;
        }

        internal int Files => Directory.GetFiles(root).Length;

        public void Dispose()
        {
            Driver.Dispose();
            Ownership.Dispose();
        }
    }

    private static OwnershipResult ForeignAcquire(string name)
    {
        return Task.Run(() =>
        {
            using (var other = new RecordingOwnership(name)) return other.TryAcquire();
        }).GetAwaiter().GetResult();
    }

    private static void CheckReleased(Rig rig, string message)
    {
        Check(!rig.Ownership.IsOwner && !rig.Driver.Active, message);
        Check(rig.Ownership.TryAcquire() == OwnershipResult.Acquired, message + " (reacquire)");
        rig.Ownership.Release();
    }

    private static void Start(Rig rig, InputGestureDecision press)
    {
        Check(press.Action == GestureAction.RequestCapture && rig.Driver.Apply(press) == null && rig.Driver.Active,
            "Press did not start one external capture.");
        rig.Until(() => rig.Last != null && rig.Last.Starts == 1, "Synthetic source was not started.");
    }

    private static CaptureOutcome RecordAndStop(Rig rig)
    {
        Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
        rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
        rig.Last.Emit(Pcm(160));
        InputGestureDecision finalize = rig.Gestures.KeyUp(GestureKey.RightCtrl);
        Check(finalize.Action == GestureAction.FinalizeCapture && rig.Driver.Apply(finalize) == null, "Release did not finalize.");
        return rig.Settle();
    }

    private static void Normal(string root)
    {
        using (var rig = new Rig(root))
        {
            Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            Check(ForeignAcquire(rig.Name) == OwnershipResult.Busy, "A second owner recorded concurrently.");
            rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
            rig.Last.Emit(Pcm(160));
            InputGestureDecision finalize = rig.Gestures.KeyUp(GestureKey.RightCtrl);
            Check(rig.Driver.Apply(finalize) == null, "Finalize was refused.");
            CaptureOutcome outcome = rig.Settle();
            Check(outcome.Kind == CaptureOutcomeKind.Completed && !outcome.ReviewOnly && outcome.Result.Bytes == 320,
                "Normal capture was not a completed auto-send candidate.");
            Check(new FileInfo(outcome.WavePath).Length == outcome.Result.Bytes + 44, "Completed WAV is incomplete.");
            Check(rig.Gestures.State == GestureState.Transcribing && rig.Last.Disposals == 1 && rig.Last.Stops == 1,
                "Capture did not retire before transcription.");
            CheckReleased(rig, "Ownership was held after capture retirement.");
            Check(rig.Gestures.ResultReady(outcome.Generation).Action == GestureAction.AcceptResult, "Result was not accepted.");
            File.Delete(outcome.WavePath);
            Check(rig.Files == 0, "Caller-owned WAV was not removable.");
        }

        using (var rig = new Rig(root))
        {
            Start(rig, rig.Gestures.MouseDown(true, true));
            rig.Until(() => rig.Gestures.State == GestureState.Listening, "Mouse readiness was not reported.");
            InputGestureDecision finalize = rig.Gestures.MouseUp(false);
            Check(finalize.ReviewOnly && rig.Driver.Apply(finalize) == null, "Outside release was not review-only.");
            CaptureOutcome outcome = rig.Settle();
            Check(outcome.Kind == CaptureOutcomeKind.Completed && outcome.ReviewOnly, "Review-only intent was lost.");
            File.Delete(outcome.WavePath);
        }

        using (var rig = new Rig(root))
        {
            rig.Configure = s => s.AutoReady = false;
            Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            Check(rig.Gestures.KeyUp(GestureKey.RightCtrl).Action == GestureAction.None, "Early release finalized before ready.");
            Check(rig.Driver.Pump() == null && rig.Gestures.State == GestureState.Starting, "Early release raced readiness.");
            rig.Last.SignalReady();
            rig.Last.Emit(Pcm(160));
            CaptureOutcome outcome = rig.Settle();
            Check(outcome.Kind == CaptureOutcomeKind.Completed && outcome.Result.Bytes == 320, "Deferred finalize lost audio.");
            File.Delete(outcome.WavePath);
        }
    }

    private static void Cancellation(string root)
    {
        foreach (int phase in new[] { 0, 1, 2 })
        {
            using (var rig = new Rig(root))
            {
                if (phase == 0) rig.Configure = s => s.AutoReady = false;
                Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
                if (phase > 0)
                {
                    rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
                    rig.Last.Emit(Pcm(160));
                }
                if (phase > 1) rig.Driver.Apply(rig.Gestures.KeyUp(GestureKey.RightCtrl));
                InputGestureDecision cancel = rig.Gestures.KeyDown(GestureKey.Escape, true, true);
                Check(cancel.Action == GestureAction.CancelCapture && rig.Driver.Apply(cancel) == null, "Escape did not cancel.");
                CaptureOutcome outcome = rig.Settle();
                Check(outcome.Kind == CaptureOutcomeKind.Cancelled && outcome.WavePath == null && outcome.ReviewOnly,
                    "Cancellation produced a deliverable result.");
                Check(rig.Gestures.State == GestureState.Idle && rig.Files == 0 && rig.Last.Disposals == 1,
                    "Cancellation leaked state, audio or the source.");
                CheckReleased(rig, "Cancellation kept ownership.");
            }
        }

        using (var rig = new Rig(root))
        {
            Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
            rig.Driver.Dispose();
            Check(rig.Last.Disposals == 1 && rig.Files == 0 && !rig.Ownership.IsOwner, "Driver disposal leaked capture.");
            Check(rig.Gestures.State == GestureState.Idle && rig.Gestures.Generation == 0, "Driver disposal left the gesture active.");
            bool refused = false;
            try { rig.Driver.Pump(); } catch (ObjectDisposedException) { refused = true; }
            Check(refused, "Disposed driver accepted work.");
        }

        using (var rig = new Rig(root))
        {
            rig.Configure = s => s.HangStop = true;
            Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
            bool timedOut = false;
            try { rig.Driver.Dispose(); } catch (TimeoutException) { timedOut = true; }
            Check(timedOut && rig.Ownership.IsOwner && rig.Driver.Active, "A stuck retirement released ownership or the driver.");
            Check(rig.Driver.Pump() == null, "A stuck driver was not still usable after the timeout.");
            rig.Last.StopGate.Set();
            rig.Driver.Dispose();
            Check(!rig.Ownership.IsOwner && !rig.Driver.Active && rig.Gestures.State == GestureState.Idle && rig.Files == 0,
                "Retrying disposal after the stuck source finished did not release everything.");
        }

        foreach (bool captureLost in new[] { false, true })
        {
            using (var rig = new Rig(root))
            {
                Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
                rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
                rig.Last.Emit(Pcm(160));
                InputGestureDecision lost = captureLost ? rig.Gestures.CaptureLost() : rig.Gestures.FocusLost();
                Check(lost.Action == GestureAction.CancelCapture && rig.Driver.Apply(lost) == null, "Loss did not cancel the capture.");
                CaptureOutcome outcome = rig.Settle();
                Check(outcome.Kind == CaptureOutcomeKind.Cancelled && outcome.WavePath == null && outcome.ReviewOnly,
                    "Loss produced a deliverable result.");
                Check(rig.Gestures.State == GestureState.Idle && rig.Files == 0, "Loss leaked state or audio.");
                CheckReleased(rig, "Loss kept ownership.");
            }
        }

        using (var rig = new Rig(root))
        {
            rig.Ownership.Dispose();
            CaptureOutcome outcome = rig.Driver.Apply(rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            Check(outcome != null && outcome.Kind == CaptureOutcomeKind.Failed && outcome.Reason == "OwnershipUnavailable" &&
                outcome.Error != null, "An ownership failure was not reported.");
            Check(rig.Sources.Count == 0 && rig.Files == 0 && rig.Gestures.State == GestureState.Idle && !rig.Driver.Active,
                "An ownership failure opened a source or left the gesture starting.");
        }

        using (var rig = new Rig(root))
        {
            bool refused = false;
            try { Task.Run(() => rig.Driver.Pump()).GetAwaiter().GetResult(); }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "Driver accepted a call from a non-owner thread.");
        }
    }

    private static void Contention(string root)
    {
        string name = GestureRegressionTests.NewName();
        var child = GestureRegressionTests.Child(name, "hold");
        try
        {
            Check(GestureRegressionTests.Line(child) == "Acquired", "Foreign recorder fixture did not own the mutex.");
            using (var rig = new Rig(root, name: name))
            {
                CaptureOutcome busy = rig.Driver.Apply(rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
                Check(busy != null && busy.Kind == CaptureOutcomeKind.Failed && busy.Reason == "RecordingBusy",
                    "Foreign owner did not block capture.");
                Check(rig.Sources.Count == 0 && rig.Files == 0 && rig.Gestures.State == GestureState.Idle && !rig.Driver.Active,
                    "Refused capture opened a source or left state.");
                child.StandardInput.WriteLine("release"); child.StandardInput.Flush();
                Check(child.WaitForExit(5000), "Foreign recorder did not release.");
                rig.Gestures.KeyUp(GestureKey.RightCtrl);
                CaptureOutcome outcome = RecordAndStop(rig);
                Check(outcome.Kind == CaptureOutcomeKind.Completed && !outcome.RecoveredAbandonedOwnership,
                    "Capture did not recover after the foreign owner released.");
                File.Delete(outcome.WavePath);
            }
        }
        finally { GestureRegressionTests.Finish(child); }

        name = GestureRegressionTests.NewName();
        // The observing handle must exist before the owner dies, or the kernel discards the abandoned state.
        using (var rig = new Rig(root, name: name))
        {
            child = GestureRegressionTests.Child(name, "hold");
            try
            {
                Check(GestureRegressionTests.Line(child) == "Acquired", "Crash fixture did not own the mutex.");
                child.StandardInput.WriteLine("abandon"); child.StandardInput.Flush();
                Check(child.WaitForExit(5000), "Crash fixture did not exit.");
                CaptureOutcome outcome = RecordAndStop(rig);
                Check(outcome.Kind == CaptureOutcomeKind.Completed && outcome.RecoveredAbandonedOwnership,
                    "Abandoned ownership was not reported on recovery.");
                File.Delete(outcome.WavePath);
            }
            finally { GestureRegressionTests.Finish(child); }
        }
    }

    private static void Faults(string root)
    {
        using (var rig = new Rig(root))
        {
            rig.FactoryError = new InvalidOperationException("No synthetic device.");
            CaptureOutcome outcome = rig.Driver.Apply(rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            Check(outcome != null && outcome.Kind == CaptureOutcomeKind.Failed && outcome.Reason == "CaptureStartFailed" &&
                outcome.Error != null, "Source creation failure was not reported.");
            Check(rig.Gestures.State == GestureState.Idle && rig.Files == 0, "Source creation failure left state.");
            CheckReleased(rig, "Source creation failure kept ownership.");
        }

        using (var rig = new Rig(root))
        {
            rig.Configure = s => s.StartError = new IOException("Synthetic start failure.");
            Check(rig.Driver.Apply(rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true)) == null, "Start failure was synchronous.");
            CaptureOutcome outcome = rig.Settle();
            Check(outcome.Kind == CaptureOutcomeKind.Failed && outcome.Reason == "CaptureFailed" && outcome.ReviewOnly &&
                outcome.WavePath == null, "Asynchronous start failure was not reported.");
            Check(rig.Gestures.State == GestureState.Idle && rig.Files == 0 && rig.Last.Disposals == 1, "Start failure leaked state.");
            CheckReleased(rig, "Start failure kept ownership.");
        }

        using (var rig = new Rig(root))
        {
            Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
            rig.Last.Emit(Pcm(160));
            rig.Last.End(new IOException("Synthetic device loss."));
            CaptureOutcome outcome = rig.Settle();
            Check(outcome.Kind == CaptureOutcomeKind.Failed && outcome.WavePath == null && outcome.Error != null,
                "Device loss produced a deliverable result.");
            Check(rig.Gestures.State == GestureState.Idle && rig.Files == 0, "Device loss leaked state or audio.");
            CheckReleased(rig, "Device loss kept ownership.");
            rig.Gestures.KeyUp(GestureKey.RightCtrl);
            Check(rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true).Action == GestureAction.RequestCapture,
                "A fresh press was blocked after device loss.");
        }
    }

    private static void Limits(string root)
    {
        foreach (bool mouse in new[] { false, true })
        {
            using (var rig = new Rig(root, maxBytes: 640))
            {
                Start(rig, mouse ? rig.Gestures.MouseDown(true, true) : rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
                rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
                rig.Last.Emit(Pcm(1000));
                CaptureOutcome outcome = rig.Settle();
                Check(outcome.Kind == CaptureOutcomeKind.Completed && outcome.Reason == "LimitReached" && outcome.ReviewOnly &&
                    outcome.Result.StopReason == CaptureStopReason.ByteLimit && outcome.Result.Bytes == 640,
                    "Byte ceiling did not finalize review-only.");
                Check(rig.Gestures.State == GestureState.Transcribing, "Limit did not advance the gesture to transcription.");
                CheckReleased(rig, "Limit kept ownership.");
                if (mouse) Check(rig.Gestures.MouseUp(true).Action == GestureAction.None, "Late mouse release acted after the limit.");
                else Check(rig.Gestures.KeyUp(GestureKey.RightCtrl).Action == GestureAction.None, "Late key release acted after the limit.");
                InputGestureDecision accepted = rig.Gestures.ResultReady(outcome.Generation);
                Check(accepted.Action == GestureAction.AcceptResult && accepted.ReviewOnly, "Limit result lost review-only intent.");
                File.Delete(outcome.WavePath);
            }
        }

        foreach (bool mouse in new[] { false, true })
        {
            // The ceiling is reached and the user releases before the driver retires the capture.
            using (var rig = new Rig(root, maxBytes: 640))
            {
                Start(rig, mouse ? rig.Gestures.MouseDown(true, true) : rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
                rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
                rig.Last.Emit(Pcm(1000));
                Check(SpinWait.SpinUntil(() => rig.Driver.CaptureFinished, TimeSpan.FromSeconds(4)), "Limited capture did not finish.");
                InputGestureDecision release = mouse ? rig.Gestures.MouseUp(true) : rig.Gestures.KeyUp(GestureKey.RightCtrl);
                Check(release.Action == GestureAction.FinalizeCapture && rig.Driver.Apply(release) == null, "Release did not finalize.");
                CaptureOutcome outcome = rig.Settle();
                Check(outcome.Kind == CaptureOutcomeKind.Completed && outcome.Reason == "LimitReached" && outcome.ReviewOnly,
                    "Limit with a coinciding release was not review-only.");
                InputGestureDecision accepted = rig.Gestures.ResultReady(outcome.Generation);
                Check(accepted.Action == GestureAction.AcceptResult && accepted.ReviewOnly,
                    "Coordinator lost review-only intent when the limit coincided with a release.");
                File.Delete(outcome.WavePath);
            }
        }

        using (var rig = new Rig(root, duration: TimeSpan.FromMilliseconds(150)))
        {
            Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            CaptureOutcome outcome = rig.Settle();
            Check(outcome.Kind == CaptureOutcomeKind.Completed && outcome.ReviewOnly &&
                outcome.Result.StopReason == CaptureStopReason.DurationLimit, "Duration ceiling did not finalize review-only.");
            File.Delete(outcome.WavePath);
        }

        using (var rig = new Rig(root, maxBytes: 640))
        {
            Start(rig, rig.Gestures.KeyDown(GestureKey.RightCtrl, true, true));
            rig.Until(() => rig.Gestures.State == GestureState.Listening, "Readiness was not reported.");
            rig.Last.Emit(Pcm(1000));
            // Poll without Pump: pumping would retire the finished session before the cancel races it.
            Check(SpinWait.SpinUntil(() => rig.Driver.CaptureFinished, TimeSpan.FromSeconds(4)), "Limited capture did not finish.");
            InputGestureDecision cancel = rig.Gestures.KeyDown(GestureKey.Escape, true, true);
            Check(rig.Driver.Apply(cancel) == null, "Cancel after the limit was refused.");
            CaptureOutcome outcome = rig.Settle();
            Check(outcome.Kind == CaptureOutcomeKind.Cancelled && outcome.WavePath == null && rig.Files == 0 &&
                rig.Gestures.State == GestureState.Idle, "Cancel after completion delivered or leaked audio.");
        }

        var model = new InputGestureCoordinator();
        long g = model.KeyDown(GestureKey.RightCtrl, true, true).Generation;
        Check(model.CaptureLimitReached(g).Action == GestureAction.None, "Limit before readiness was accepted.");
        model.CaptureReady(g);
        Check(model.CaptureLimitReached(g + 1).Action == GestureAction.None, "Stale limit was accepted.");
        InputGestureDecision limit = model.CaptureLimitReached(g);
        Check(limit.Action == GestureAction.FinalizeCapture && limit.ReviewOnly && model.State == GestureState.Stopping,
            "Limit was not a review-only finalize.");
        Check(model.CaptureLimitReached(g).Action == GestureAction.None, "Duplicate limit was accepted.");

        var released = new InputGestureCoordinator();
        long r = released.KeyDown(GestureKey.RightCtrl, true, true).Generation;
        released.CaptureReady(r);
        released.KeyUp(GestureKey.RightCtrl);
        InputGestureDecision late = released.CaptureLimitReached(r);
        Check(late.Action == GestureAction.None && late.ReviewOnly && released.State == GestureState.Stopping,
            "A limit after release did not become review-only without a second finalize.");
        released.CaptureStopped(r);
        Check(released.ResultReady(r).ReviewOnly, "Review-only intent was lost after a limit that followed release.");
    }

    private static string FindRoot()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "VsCopilotChatVoice.slnx")))
            directory = Path.GetDirectoryName(directory.TrimEnd('\\'));
        if (directory == null) throw new InvalidOperationException("Repository root was not found.");
        return directory;
    }

    private static void Isolation()
    {
        string[] forbiddenNames = { "VsCopilotChatVoice.Capture", "NAudio", "ExternalCaptureDriver", "GuardedCommitPolicy", "ICommitTarget", "BridgeCommitMapper", "ChatCommitSession" };
        foreach (string projectName in new[] { "VsCopilotChatVoice.VisualStudio", "VsCopilotChatVoice.Reader" })
        {
            string source = Path.Combine(FindRoot(), "src", projectName);
            string projectFile = File.ReadAllText(Path.Combine(source, projectName + ".csproj"));
            VsixProjectGuard.CheckPackagingOnly(projectFile, Check);
            string project = VsixProjectGuard.Text(projectFile);
            foreach (string forbidden in forbiddenNames)
                Check(project.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) < 0, "The " + projectName + " project references " + forbidden + ".");
            foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories)
                .Where(f => f.IndexOf("\\obj\\", StringComparison.OrdinalIgnoreCase) < 0 && f.IndexOf("\\bin\\", StringComparison.OrdinalIgnoreCase) < 0))
            {
                string text = File.ReadAllText(file);
                Check(forbiddenNames.All(name => text.IndexOf(name, StringComparison.Ordinal) < 0),
                    projectName + " source reaches capture or commit code: " + Path.GetFileName(file));
            }
        }
    }

    internal static int Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "VsVoiceInputCapture-" + Guid.NewGuid().ToString("N"));
        Exception failure = null;
        try
        {
            Directory.CreateDirectory(root);
            Normal(root); Cancellation(root); Contention(root); Faults(root); Limits(root); Isolation();
            Check(Directory.GetFiles(root).Length == 0, "Synthetic input capture leaked recording files.");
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
        Console.WriteLine("PASS: input capture adapter, " + assertions + " assertions (synthetic sources; no microphone opened)");
        return 0;
    }
}
