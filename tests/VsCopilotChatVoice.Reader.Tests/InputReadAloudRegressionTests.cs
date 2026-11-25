#nullable enable
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;
using VsCopilotChatVoice.Speech;

internal static class InputReadAloudRegressionTests
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static int assertions;
    private static void Check(bool condition, string reason)
    { assertions++; if (!condition) throw new InvalidOperationException(reason); }
    private static object Field(object target, string name) => target.GetType().GetField(name, Flags)!.GetValue(target)!;
    private static object? Call(object target, string name, params object[] args) => target.GetType().GetMethods(Flags)
        .Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(target, args);
    private static object? Property(object target, string name) => target.GetType().GetProperty(name, Flags)!.GetValue(target);
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static void Wait(Func<bool> condition, string reason, int milliseconds = 5000)
    {
        var clock = Stopwatch.StartNew();
        while (!condition() && clock.ElapsedMilliseconds < milliseconds) { Pump(); Thread.Sleep(10); }
        Check(condition(), reason);
    }
    private sealed class HarnessSessionViewModel { }
    private sealed class HarnessToolPicker : Button { }
    private sealed class ChatSessionList : Border { }
    private sealed class WpfTextViewHost : TextBox { }
    private sealed class Pause : IDisposable
    {
        internal int Releases;
        public void Dispose() { Releases++; }
    }

    private static Process Start(string args, string ready)
    {
        var child = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, args)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })
            ?? throw new InvalidOperationException("Fake reader/controller could not start.");
        Task<string> line = child.StandardOutput.ReadLineAsync();
        Check(line.Wait(5000) && line.Result == ready, "Fake reader/controller was not ready.");
        return child;
    }
    private static void Finish(Process child)
    {
        bool clean = child.HasExited || child.WaitForExit(5000);
        if (!clean) { child.Kill(); child.WaitForExit(5000); }
        Check(clean && child.ExitCode == 0, "Owned fake process did not exit cleanly.");
        child.Dispose();
    }

    // A real child process and pipe, but no synthesizer, audio or UI.
    internal static int ReaderChild(string name)
    {
        using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        pipe.Connect(5000);
        Console.WriteLine("fake-reader-ready");
        var reader = new BoundedLineReader(pipe);
        while (true)
        {
            string? line = reader.ReadLineAsync(CancellationToken.None).GetAwaiter().GetResult();
            if (line == null) return 0;
            WorkerMessage message = WorkerProtocol.TryParse(line) ?? throw new InvalidDataException("Malformed fake reader command.");
            if (message.Type == WorkerProtocol.Shutdown) { Thread.Sleep(300); return 0; }
        }
    }

    private static void FailedStopFanout(Assembly extension)
    {
        Type registry = extension.GetType("VsCopilotChatVoice.VisualStudio.ReadAloudCaptureStop", true)!;
        Type host = extension.GetType("VsCopilotChatVoice.Speech.SpeechWorkerHost", true)!;
        MethodInfo register = registry.GetMethod("Register", BindingFlags.NonPublic | BindingFlags.Static)!;
        MethodInfo stop = registry.GetMethod("StopAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (bool missingAcknowledgement in new[] { false, true })
        {
            int laterStops = 0;
            var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Func<Task> failure = () => missingAcknowledgement ? null! : throw new IOException("Synthetic reader stop failure.");
            using var first = (IDisposable)register.Invoke(null, new object[] { failure })!;
            using var later = (IDisposable)register.Invoke(null, new object[] { new Func<Task>(() => { laterStops++; return pending.Task; }) })!;
            Task<IDisposable> acknowledgement = (Task<IDisposable>)stop.Invoke(null, new object[] { CancellationToken.None })!;
            Check(laterStops == 1 && !acknowledgement.IsCompleted, "A synchronous stop failure skipped or prematurely acknowledged another reader.");
            pending.SetResult(true);
            Wait(() => acknowledgement.IsCompleted, "Failed stop fan-out did not settle after remaining reader retirement.");
            bool failed = false;
            try { acknowledgement.GetAwaiter().GetResult().Dispose(); }
            catch (Exception error) when (missingAcknowledgement ? error is InvalidOperationException : error is IOException) { failed = true; }
            Check(failed, "Failed or missing stop acknowledgement became success.");
            Check((int)host.GetField("capturePauses", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)! == 0,
                "Failed reader stop retained the capture pause lease.");
        }
    }

    private static void CancelledStopFanout(Assembly extension)
    {
        Type registry = extension.GetType("VsCopilotChatVoice.VisualStudio.ReadAloudCaptureStop", true)!;
        Type host = extension.GetType("VsCopilotChatVoice.Speech.SpeechWorkerHost", true)!;
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var failures = new ConcurrentQueue<Exception>();
        using var cancellation = new CancellationTokenSource();
        using var registration = (IDisposable)registry.GetMethod("Register", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, new object[] { new Func<Task>(() => pending.Task) })!;
        Task<IDisposable> stopping = (Task<IDisposable>)registry.GetMethod("StopCoreAsync", BindingFlags.NonPublic | BindingFlags.Static)!
            .Invoke(null, new object[] { cancellation.Token, new Action<Exception>(failures.Enqueue) })!;
        cancellation.Cancel();
        Wait(() => stopping.IsCompleted, "Cancelled stop did not settle before the delayed reader.");
        bool cancelled = false;
        try { stopping.GetAwaiter().GetResult().Dispose(); }
        catch (OperationCanceledException) { cancelled = true; }
        Check(cancelled && failures.IsEmpty && (int)host.GetField("capturePauses", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)! == 0,
            "Cancelled stop acknowledged silence or retained its pause before settlement.");
        var lateFailure = new AggregateException(new IOException("Synthetic private C:\\isolated\\recording.wav"));
        pending.SetException(lateFailure);
        Wait(() => failures.Count == 1, "Late aggregate retirement failure was not observed.");
        Check(ReferenceEquals(failures.Single(), lateFailure), "Late retirement diagnostics replaced the original aggregate failure.");
    }

    private static void OwnedReader(Assembly extension)
    {
        Type hostType = extension.GetType("VsCopilotChatVoice.Speech.SpeechWorkerHost", true)!;
        Type stopType = extension.GetType("VsCopilotChatVoice.VisualStudio.ReadAloudCaptureStop", true)!;
        MethodInfo stop = stopType.GetMethod("StopAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        string name = WorkerProtocol.NewPipeName();
        object host = Activator.CreateInstance(hostType, Flags, null, new object?[] { name, null }, null)!;
        Process? child = null;
        IDisposable? pause = null;
        try
        {
            Task connect = (Task)Call(host, "ConnectAsync", TimeSpan.FromSeconds(5), CancellationToken.None)!;
            child = Start("--input-read-aloud-child " + name, "fake-reader-ready");
            Call(host, "Attach", Process.GetProcessById(child.Id));
            Wait(() => connect.IsCompleted, "Actual DLL fake reader did not connect.");
            connect.GetAwaiter().GetResult();
            ((Task<long>)Call(host, "SpeakAsync", "synthetic words only", CancellationToken.None)!).GetAwaiter().GetResult();
            var clock = Stopwatch.StartNew();
            Task<IDisposable> acknowledgement = (Task<IDisposable>)stop.Invoke(null, new object[] { CancellationToken.None })!;
            Check(!acknowledgement.IsCompleted, "A cancel/write was mistaken for confirmed worker exit.");
            Wait(() => acknowledgement.IsCompleted, "Owned speech-worker exit not acknowledged.");
            pause = acknowledgement.GetAwaiter().GetResult();
            Check(child.HasExited && clock.ElapsedMilliseconds >= 250, "Stop acknowledged before the fake reader actually exited.");
            bool refused = false;
            try
            {
                ((Task)hostType.GetMethod("LaunchAsync", BindingFlags.Public | BindingFlags.Static, null,
                    new[] { typeof(string), typeof(bool), typeof(TimeSpan), typeof(CancellationToken) }, null)!
                    .Invoke(null, new object[] { Assembly.GetExecutingAssembly().Location, true, TimeSpan.FromSeconds(1), CancellationToken.None })!).GetAwaiter().GetResult();
            }
            catch (InvalidOperationException) { refused = true; }
            Check(refused, "Read-aloud restarted during capture's speech pause.");
        }
        finally { pause?.Dispose(); ((IDisposable)host).Dispose(); if (child != null) Finish(child); }
        Task<IDisposable> idle = (Task<IDisposable>)stop.Invoke(null, new object[] { CancellationToken.None })!;
        Wait(() => idle.IsCompleted, "Idle stop invented a pending speech worker.");
        idle.GetAwaiter().GetResult().Dispose();
        Check((int)hostType.GetField("capturePauses", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)! == 0,
            "Idle/owned-worker stop leaked a capture speech pause.");
    }

    private static void NativeReader(Assembly extension)
    {
        ReaderPlaybackRegressionTests.InitializeSeam(extension);
        Type controllerType = extension.GetType("VsCopilotChatVoice.VisualStudio.ReaderPlaybackController", true)!;
        Type stopType = extension.GetType("VsCopilotChatVoice.VisualStudio.ReadAloudCaptureStop", true)!;
        MethodInfo stop = stopType.GetMethod("StopAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (bool pendingLaunch in new[] { false, true })
        {
            var backend = new ReaderPlaybackRegressionTests.FakeBackend
            { HoldLaunch = pendingLaunch, Configure = session => session.HoldCancel = !pendingLaunch };
            using var document = new MemoryStream(Encoding.UTF8.GetBytes("[{\"id\":\"a\",\"kind\":\"paragraph\",\"text\":\"Synthetic one.\"},{\"id\":\"b\",\"kind\":\"paragraph\",\"text\":\"Synthetic two.\"}]"));
            object sections = extension.GetType("ReadAlongTrial.DocumentBuilder", true)!.GetMethod("LoadReply")!
                .Invoke(null, new object[] { new FlowDocument(), document })!;
            object owner = Activator.CreateInstance(controllerType, Flags, null,
                new object?[] { Dispatcher.CurrentDispatcher, backend.Proxy, Guid.NewGuid(), sections, null, false }, null)!;
            IDisposable? pause = null;
            try
            {
                Task playing = (Task)Call(owner, "PlayAsync")!;
                Wait(() => backend.Launches.Count == 1, "Native fake reader did not request its session.");
                if (!pendingLaunch) { Wait(() => playing.IsCompleted, "Native fake reader did not start."); playing.GetAwaiter().GetResult(); }
                Task<IDisposable> stopping = (Task<IDisposable>)stop.Invoke(null, new object[] { CancellationToken.None })!;
                Check(Property(owner, "Phase")!.ToString() == "Stopped" && !stopping.IsCompleted,
                    "Capture registry skipped native Stop or mistook its phase change for acknowledgement.");
                var session = backend.Latest;
                if (pendingLaunch)
                {
                    Check(backend.Launches[0].Token.IsCancellationRequested, "Native pending speech launch was not cancelled.");
                    backend.Launches[0].Complete();
                }
                else
                {
                    Check(session.Cancels == 1, "Capture did not reuse the native reader's CancelAsync retirement path.");
                    session.ProgressAt(2); session.Finish(); Pump();
                    Check(backend.Launches.Count == 1 && session.Speeches.Count == 1 && Property(owner, "Phase")!.ToString() == "Stopped",
                        "Late reader completion auto-started a paragraph during capture stop.");
                    session.CancelReady.SetResult(true);
                }
                Wait(() => stopping.IsCompleted, "Native reader retirement was not acknowledged.");
                pause = stopping.GetAwaiter().GetResult();
                Check(session.Disposals == 1 && (!pendingLaunch || session.Speeches.Count == 0),
                    "Stopped native reader leaked its session or spoke after a cancelled launch.");
                Check(session.Cancels == 1, "Native retirement did not retire its exact session once, including a cancelled launch.");
                pause.Dispose(); pause = null;
                Task<IDisposable> idle = (Task<IDisposable>)stop.Invoke(null, new object[] { CancellationToken.None })!;
                Wait(() => idle.IsCompleted, "Stopped native reader did not acknowledge idle stop.");
                idle.GetAwaiter().GetResult().Dispose();
                Check(backend.Launches.Count == 1 && session.Cancels == 1, "Idle native stop started/re-cancelled speech.");
            }
            finally { pause?.Dispose(); ((IDisposable)owner).Dispose(); }
        }
    }

    private static void Wiring(Assembly extension)
    {
        Type wiringType = extension.GetType("VsCopilotChatVoice.VisualStudio.ChatInputWiring", true)!;
        Type toolbarType = extension.GetType("VsCopilotChatVoice.VisualStudio.ChatToolbarIntegration", true)!;
        Type keyType = extension.GetType("VsCopilotChatVoice.Gestures.GestureKey", true)!;
        foreach (string scenario in new[] { "ack", "never", "late", "idle", "dispose" })
        {
            Process child = Start("--input-capture-wiring-host " + Process.GetCurrentProcess().Id + " success", "fake-capture-controller-ready");
            var input = new WpfTextViewHost { Text = "" };
            var tools = new StackPanel { Orientation = Orientation.Horizontal };
            tools.Children.Add(new HarnessToolPicker());
            var panel = new StackPanel { DataContext = new HarnessSessionViewModel() };
            panel.Children.Add(new ChatSessionList()); panel.Children.Add(input); panel.Children.Add(tools);
            var window = new Window { Content = panel, Left = -10000, Top = -10000, Width = 400, Height = 150, ShowInTaskbar = false, ShowActivated = false };
            var reports = new ConcurrentQueue<string>(); var errors = new ConcurrentQueue<Exception>();
            var acknowledged = new TaskCompletionSource<IDisposable>(TaskCreationOptions.RunContinuationsAsynchronously);
            var pause = new Pause(); int requests = 0;
            Func<CancellationToken, Task<IDisposable>> fakeReader = token => { requests++; return acknowledged.Task; };
            object toolbar = Activator.CreateInstance(toolbarType, Flags, null,
                new object[] { new Action<FrameworkElement>(element => { }), new Action<string>(text => { }), new Action<Exception>(errors.Enqueue) }, null)!;
            object? wiring = null;
            try
            {
                window.Show(); Pump();
                Call(toolbar, "Refresh", new object[] { new[] { window } });
                ((DispatcherTimer)Field(toolbar, "timer")).Stop();
                wiring = Activator.CreateInstance(wiringType, Flags, null, new object[] { toolbar, Enum.Parse(keyType, "LeftCtrl"),
                    new Action<string>(reports.Enqueue), new Action<Exception>(errors.Enqueue), true, fakeReader }, null)!;
                ((DispatcherTimer)Field(wiring, "timer")).Stop();
                object model = Field(wiring, "coordinator"), observer = Field(wiring, "observer");
                string State() => Property(model, "State")!.ToString()!;
                Button mic = (Button)Property(toolbar, "MicrophoneButton")!;
                int PendingCommands() => ((ICollection)Field(Field(wiring, "client"), "awaiting")).Count;
                Wait(() => reports.Any(report => report.StartsWith("Capture input controller connected;")), "Capture fixture did not bind.");
                if (scenario == "idle")
                {
                    Call(observer, "InputCaptureLost");
                    Check(State() == "Idle" && requests == 0 && PendingCommands() == 0 && errors.IsEmpty,
                        "Stopping an idle gesture requested speech/capture work.");
                    continue;
                }
                Call(observer, "InputMouseDown");
                Pump();
                Check(requests == 1 && State() == "Starting" && PendingCommands() == 0 &&
                    AutomationProperties.GetHelpText(mic).Contains("awaiting owned speech-worker exit"), "Capture started before speech stop acknowledgement.");
                if (scenario == "ack")
                {
                    acknowledged.SetResult(pause);
                    Wait(() => State() == "Listening", "Acknowledged reader stop did not release capture Start.");
                    Check(pause.Releases == 0 && reports.ToArray().ArrayIndex("read-aloud stop acknowledged") < reports.ToArray().ArrayIndex("decision=CaptureReady"),
                        "Recording did not retain/order the acknowledged reader pause.");
                    Call(observer, "InputMouseUp", true);
                    Wait(() => State() == "Idle", "Capture terminal did not retire after acknowledged stop.");
                    Check(pause.Releases == 1 && errors.IsEmpty, "Capture retirement leaked the reader pause or failed.");
                }
                else if (scenario == "never")
                {
                    var clock = Stopwatch.StartNew();
                    Wait(() => State() == "Idle", "Unacknowledged reader stop left Starting stale.", 7500);
                    Check(clock.ElapsedMilliseconds >= 4500 && clock.ElapsedMilliseconds < 7000 && requests == 1 && !errors.IsEmpty &&
                        AutomationProperties.GetName(mic).Contains("failed") && PendingCommands() == 0,
                        "Reader stop timeout did not visibly fail to Idle without capture Start.");
                    acknowledged.SetResult(pause);
                    Wait(() => pause.Releases == 1, "Late timeout acknowledgement leaked its pause.");
                    Check(State() == "Idle" && !reports.Any(report => report.Contains("decision=CaptureReady")), "Late timeout acknowledgement started recording.");
                }
                else
                {
                    if (scenario == "dispose") ((IDisposable)wiring).Dispose();
                    else Call(observer, "InputCaptureLost");
                    acknowledged.SetResult(pause);
                    Wait(() => pause.Releases == 1, "Late cancelled/disposed acknowledgement leaked its pause.");
                    Check(State() == "Idle" && !reports.Any(report => report.Contains("decision=CaptureReady")) && PendingCommands() == 0,
                        "Late cancelled/disposed reader acknowledgement revived capture.");
                }
                Check(input.Text.Length == 0 && !reports.Any(report => report.Contains("transcript=") || report.Contains("synthetic words")),
                    "Read-aloud stop leaked text or changed the synthetic draft.");
            }
            finally { if (wiring != null) ((IDisposable)wiring).Dispose(); ((IDisposable)toolbar).Dispose(); window.Close(); Finish(child); }
        }
    }

    private static int ArrayIndex(this string[] values, string text) => Array.FindIndex(values, value => value.Contains(text));

    internal static int Run(string path)
    {
        try
        {
            Application application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Assembly extension = Assembly.LoadFrom(Path.GetFullPath(path));
            FailedStopFanout(extension); CancelledStopFanout(extension); OwnedReader(extension); NativeReader(extension); Wiring(extension);
            GC.KeepAlive(application);
            Console.WriteLine("PASS: acknowledged read-aloud stop, " + assertions + " assertions; fake reader/controllers, no speech or microphone");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
    }
}