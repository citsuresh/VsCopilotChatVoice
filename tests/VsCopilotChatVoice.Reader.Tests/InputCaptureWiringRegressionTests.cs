#nullable enable
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Ipc;

internal static class InputCaptureWiringRegressionTests
{
    private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
    private static int assertions;
    private static int Pid => Process.GetCurrentProcess().Id;
    private static void Check(bool condition, string reason)
    { Interlocked.Increment(ref assertions); if (!condition) throw new InvalidOperationException(reason); }
    private static bool Guidance(Button mic, string key)
    {
        string help = AutomationProperties.GetHelpText(mic), tip = (string)mic.ToolTip;
        return help == tip && help.Contains(key + " key") && help.Contains("Copilot Chat input") && help.Contains("Enter or Space") && help.Contains("does not record");
    }
    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }
    private static void Wait(Func<bool> condition, string reason, int milliseconds = 5000, bool dispatcher = false)
    {
        var clock = Stopwatch.StartNew();
        while (!condition() && clock.ElapsedMilliseconds < milliseconds) { if (dispatcher) Pump(); Thread.Sleep(10); }
        Check(condition(), reason);
    }
    private static object Field(object target, string name) => target.GetType().GetField(name, Flags)!.GetValue(target)!;
    private static object? Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Flags)!.Invoke(target, args);
    private static object? Property(object target, string name) => target.GetType().GetProperty(name, Flags)!.GetValue(target);

    internal static int Host(int owner, string scenario)
    {
        using var pipe = new NamedPipeServerStream(InputControllerProtocol.PipeName(owner), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, PipePeerIdentity.UserOnlySecurity());
        Console.WriteLine("fake-capture-controller-ready");
        pipe.WaitForConnection();
        if (PipePeerIdentity.Client(pipe) != (uint)owner) throw new InvalidDataException("Fake controller owner mismatch.");
        void Send(InputMessageKind kind, Guid session, long generation) => InputControllerProtocol.WriteAsync(pipe,
            new InputMessage(kind, session, generation, Pid), CancellationToken.None).GetAwaiter().GetResult();
        try
        {
            bool levels = scenario.StartsWith("levels") && scenario != "levels-unadvertised";
            Send(scenario == "offline" ? InputMessageKind.Offline : scenario == "window-metadata" ? InputMessageKind.CaptureWindowMetadata :
                levels ? InputMessageKind.CaptureLevels : InputMessageKind.CaptureBackend, Guid.Empty, 0);
            InputMessage bind = InputControllerProtocol.ReadAsync(pipe, CancellationToken.None).GetAwaiter().GetResult();
            Check(bind.Kind == (levels ? InputMessageKind.BindLevels : InputMessageKind.Bind) && bind.Peer == owner, "Fake capture binding malformed.");
            Send(InputMessageKind.Bound, bind.Session, 0);
            void Level(long generation, int value, Guid? session = null, int? peer = null) => InputControllerProtocol.WriteAsync(pipe,
                new InputMessage(InputMessageKind.Level, session ?? bind.Session, generation, peer ?? Pid, null, value), CancellationToken.None).GetAwaiter().GetResult();
            long active = 0, last = 0;
            while (true)
            {
                InputMessage command = InputControllerProtocol.ReadAsync(pipe, CancellationToken.None).GetAwaiter().GetResult();
                Check(command.Session == bind.Session && command.Peer == owner, "Capture command lost its origin.");
                Check(InputControllerProtocol.Format(command).Split('|').Length ==
                    (scenario == "window-metadata" && command.Kind == InputMessageKind.Start ? 6 : 5), "Capture command contains data beyond negotiated status/metadata fields.");
                if (command.Kind == InputMessageKind.Start && active == 0 && command.Generation > last)
                {
                    if (scenario == "window-metadata")
                        File.WriteAllText(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_FAKE_WINDOW_FILE")!, command.WindowHandle!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    active = last = command.Generation;
                    if (scenario == "levels-deadline")
                    {
                        for (int i = 0; i < 80; i++) { Level(active, 650); Thread.Sleep(100); }
                        continue;
                    }
                    if (scenario == "levels-before-ready") Level(active, 1000);
                    if (scenario == "fail-start") { Send(InputMessageKind.Failed, bind.Session, active); active = 0; continue; }
                    if (scenario == "stall-start") continue;
                    Send(InputMessageKind.Ready, scenario == "wrong-session" ? Guid.NewGuid() : bind.Session, active);
                    if (levels || scenario == "levels-unadvertised")
                    {
                        Level(active + 100, 1000);
                        Level(active, 650, scenario == "levels-wrong-session" ? Guid.NewGuid() : (Guid?)null,
                            scenario == "levels-wrong-peer" ? owner : (int?)null);
                    }
                    if (scenario == "future") Send(InputMessageKind.Failed, bind.Session, active + 100);
                    if (scenario == "fail-listening") { Send(InputMessageKind.Failed, bind.Session, active); active = 0; }
                    else if (scenario == "cancel-listening") { Send(InputMessageKind.Cancelled, bind.Session, active); active = 0; }
                    else if (scenario == "bad-complete") { Send(InputMessageKind.Complete, bind.Session, active); active = 0; }
                    else if (scenario == "ceiling") { Send(InputMessageKind.Stopped, bind.Session, active); Send(InputMessageKind.Complete, bind.Session, active); active = 0; }
                }
                else if (command.Kind == InputMessageKind.Stop && command.Generation == active)
                {
                    if (scenario == "levels-disconnect") return 0;
                    if (scenario == "stall-stop") continue;
                    Send(InputMessageKind.Stopped, bind.Session, active);
                    if (levels) Level(active, 1000); // Deliberately late: must not repaint a retired capture.
                    if (scenario == "cancel-transcribing" || scenario == "cancel-complete" || scenario == "stall-cancel") continue;
                    if (scenario == "delayed") Thread.Sleep(6500);
                    Send(scenario == "fail-transcribing" || scenario == "levels-failed" ? InputMessageKind.Failed : InputMessageKind.Complete, bind.Session, active);
                    active = 0;
                }
                else if (command.Kind == InputMessageKind.Cancel && command.Generation == active)
                {
                    if (scenario == "stall-cancel") continue;
                    Send(scenario == "cancel-complete" ? InputMessageKind.Complete : InputMessageKind.Cancelled, bind.Session, active); active = 0;
                }
                else Send(InputMessageKind.Ignored, bind.Session, command.Generation);
            }
        }
        catch (EndOfStreamException) { return 0; }
        catch (IOException) { return 0; }
    }

    private static Process Start(string scenario)
    {
        var process = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
            "--input-capture-wiring-host " + Pid + " " + scenario)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true })
            ?? throw new InvalidOperationException("Fake capture controller did not start.");
        Task<string> line = process.StandardOutput.ReadLineAsync();
        if (!line.Wait(5000) || line.Result != "fake-capture-controller-ready") { Finish(process); throw new InvalidOperationException("Fake capture controller not ready."); }
        Check(true, "Fake controller ready.");
        return process;
    }
    private static void Finish(Process process)
    {
        bool retired = process.HasExited || process.WaitForExit(5000);
        if (!retired) { process.Kill(); process.WaitForExit(5000); }
        int exitCode = process.ExitCode;
        process.Dispose();
        Check(retired && exitCode == 0, "Fake controller did not exit cleanly after its owned pipe closed.");
    }

    private static void Client()
    {
        foreach (string scenario in new[] { "delayed", "fail-start", "fail-transcribing", "cancel-transcribing", "future", "offline", "wrong-session", "stall-start", "stall-stop", "stall-cancel" })
        {
            using Process child = Start(scenario);
            var messages = new ConcurrentQueue<InputMessage>(); var failures = new ConcurrentQueue<Exception>();
            using var client = new InputControllerClient(Pid, messages.Enqueue, value => { }, failures.Enqueue, captureBackend: true);
            try
            {
                Task running = client.RunAsync();
                if (scenario == "offline")
                {
                    Wait(() => running.IsCompleted, "Capture client did not refuse offline capability.");
                    Check(!client.Connected && failures.Any(error => error is InvalidDataException), "Capture client silently downgraded to offline.");
                    continue;
                }
                Wait(() => client.Connected, "Capture capability did not bind.");
                var clock = Stopwatch.StartNew();
                client.SendAsync(InputMessageKind.Start, 1).GetAwaiter().GetResult();
                if (scenario == "stall-start")
                {
                    Wait(() => running.IsCompleted, "Capture start deadline unbounded.", 9000);
                    Check(failures.Any(error => error is TimeoutException) && clock.ElapsedMilliseconds >= 4500 && clock.ElapsedMilliseconds < 8000,
                        "Capture start acknowledgement lost the five-second deadline.");
                    continue;
                }
                if (scenario == "wrong-session")
                {
                    Wait(() => running.IsCompleted, "Wrong-session response did not retire the connection.");
                    Check(failures.Any(error => error is InvalidDataException) && !client.Connected, "Wrong-session response accepted.");
                    continue;
                }
                if (scenario != "fail-start")
                {
                    Wait(() => messages.Any(message => message.Kind == InputMessageKind.Ready), "Capture Ready missing.");
                    client.SendAsync(InputMessageKind.Stop, 1).GetAwaiter().GetResult();
                }
                clock.Restart();
                if (scenario == "cancel-transcribing" || scenario == "stall-cancel")
                {
                    Wait(() => messages.Any(message => message.Kind == InputMessageKind.Stopped), "Capture stop not acknowledged.");
                    client.SendAsync(InputMessageKind.Cancel, 1).GetAwaiter().GetResult();
                }
                if (scenario == "stall-stop" || scenario == "stall-cancel")
                {
                    Wait(() => running.IsCompleted, "Capture command deadline unbounded.", 9000);
                    Check(failures.Any(error => error is TimeoutException) && clock.ElapsedMilliseconds >= 4500 && clock.ElapsedMilliseconds < 8000,
                        "Capture command acknowledgement lost the five-second deadline.");
                    continue;
                }
                InputMessageKind terminal = scenario.StartsWith("fail-") ? InputMessageKind.Failed : scenario == "cancel-transcribing" ? InputMessageKind.Cancelled : InputMessageKind.Complete;
                Wait(() => messages.Any(message => message.Kind == terminal && message.Generation == 1), "Capture terminal status missing.", 10000);
                Check(messages.All(message => message.Session == client.Session && message.Peer == child.Id) && failures.IsEmpty && client.Connected,
                    "Capture lifecycle lost peer/session or reported a spurious timeout.");
                Check(messages.Count(message => message.Kind == terminal && message.Generation == 1) == 1, "Capture terminal accepted more than once.");
                if (scenario == "delayed") Check(clock.ElapsedMilliseconds >= 6000, "Capture completion incorrectly retained the offline five-second budget.");
                if (scenario == "future") Check(messages.Any(message => message.Kind == InputMessageKind.Failed && message.Generation == 101), "Future generation fixture did not execute.");
            }
            finally { client.Dispose(); Finish(child); }
        }
    }

    private static void LevelsClient()
    {
        foreach (string scenario in new[] { "levels", "levels-before-ready", "levels-wrong-session", "levels-wrong-peer", "levels-unadvertised", "levels-deadline" })
        {
            using Process child = Start(scenario);
            var messages = new ConcurrentQueue<InputMessage>(); var failures = new ConcurrentQueue<Exception>();
            using var client = new InputControllerClient(Pid, messages.Enqueue, value => { }, failures.Enqueue, captureBackend: true);
            try
            {
                Task running = client.RunAsync();
                Wait(() => client.Connected, "Amplitude capability did not bind.");
                var clock = Stopwatch.StartNew();
                client.SendAsync(InputMessageKind.Start, 1).GetAwaiter().GetResult();
                if (scenario.Contains("wrong-") || scenario == "levels-unadvertised" || scenario == "levels-deadline")
                {
                    Wait(() => running.IsCompleted, "Invalid/unacknowledged amplitude stream did not retire.", 9000);
                    Check(failures.Any(error => scenario == "levels-deadline" ? error is TimeoutException : error is InvalidDataException),
                        "Amplitude bypassed capability, peer/session, or command deadline fences.");
                    if (scenario == "levels-deadline") Check(clock.ElapsedMilliseconds >= 4500 && clock.ElapsedMilliseconds < 8000,
                        "Amplitude activity extended the five-second Start acknowledgement deadline.");
                    Check(!messages.Any(message => message.Kind == InputMessageKind.Level), "Invalid amplitude reached presentation.");
                    continue;
                }
                Wait(() => messages.Any(message => message.Kind == InputMessageKind.Level), "Bound capture amplitude missing.");
                Check(messages.Where(message => message.Kind == InputMessageKind.Level).All(message => message.Generation == 1 && message.Level == 650),
                    "Future/pre-ready amplitude reached presentation.");
                client.SendAsync(InputMessageKind.Stop, 1).GetAwaiter().GetResult();
                Wait(() => messages.Any(message => message.Kind == InputMessageKind.Complete), "Amplitude capture did not complete.");
                Check(!messages.Any(message => message.Kind == InputMessageKind.Level && message.Level == 1000) && failures.IsEmpty,
                    "Stopped capture accepted late amplitude or failed spuriously.");
            }
            finally { client.Dispose(); Finish(child); }
        }
    }

    private sealed class HarnessSessionViewModel { }
    private sealed class HarnessToolPicker : Button { }
    private sealed class ChatSessionList : Border { }
    private sealed class WpfTextViewHost : TextBox { }

    internal static int MetadataExtension(string path)
    {
        int before = assertions;
        Extension(path, metadata: true);
        return assertions - before;
    }

    private static void Extension(string path, bool metadata = false)
    {
        Assembly assembly = Assembly.LoadFrom(Path.GetFullPath(path));
        Type wiringType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ChatInputWiring", true)!;
        MethodInfo gate = wiringType.GetMethod("IsCaptureEnabled", BindingFlags.NonPublic | BindingFlags.Static)!;
        foreach (string suffix in new[] { "Exp", "exp", "Main", "ExpOther" })
        foreach (string value in new[] { "1", "0", "", "true", "01", "1 " })
            Check((bool)gate.Invoke(null, new object[] { new[] { "devenv", "/RootSuffix", suffix }, value })! ==
                (suffix.Equals("Exp", StringComparison.OrdinalIgnoreCase) && value == "1"), "Capture gate escaped Debug/Exp/exact opt-in.");
        Check(!(bool)gate.Invoke(null, new object[] { new[] { "devenv" }, "1" })!, "Capture gate accepted the main instance.");
        Check(!assembly.GetReferencedAssemblies().Any(reference => new[] { "Capture", "NAudio", "VoiceRunner", "InputController", "Pill", "Launcher", "System.Speech" }
            .Any(name => reference.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)), "Capture frontend added forbidden assembly references.");
        Application application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Type toolbarType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ChatToolbarIntegration", true)!;
        Type keyType = assembly.GetType("VsCopilotChatVoice.Gestures.GestureKey", true)!;
        MethodInfo guidance = wiringType.GetMethod("HoldGuidance", BindingFlags.NonPublic | BindingFlags.Static)!;
        string left = (string)guidance.Invoke(null, new object[] { Enum.Parse(keyType, "LeftCtrl"), true })!, right = (string)guidance.Invoke(null, new object[] { Enum.Parse(keyType, "RightCtrl"), true })!;
        Check(left.Contains("Left Ctrl") && !left.Contains("Right Ctrl") && right.Contains("Right Ctrl") && !right.Contains("Left Ctrl"), "Guidance did not name the configured Ctrl key.");
        Check(left.Contains("Copilot Chat input") && left.Contains("Enter or Space") && left.Contains("does not record"), "Guidance did not state the focus requirement and that Enter/Space do not record.");
        foreach (string keyName in new[] { "LeftCtrl", "RightCtrl" })
        {
            string offline = (string)guidance.Invoke(null, new object[] { Enum.Parse(keyType, keyName), false })!;
            Check(offline.Contains("offline input lifecycle without using a microphone") && !offline.Contains("input to record"), "Offline guidance implied real microphone recording.");
        }
        foreach (string scenario in metadata ? new[] { "window-metadata" } : new[] { "success", "keyboard", "early", "fail-start", "fail-listening", "fail-transcribing", "cancel-listening", "cancel-transcribing", "cancel-complete", "future", "ceiling", "bad-complete", "wrong-session", "levels", "levels-cancel", "levels-failed", "levels-disconnect", "levels-teardown" })
        {
            using Process child = Start(scenario);
            var picker = new HarnessToolPicker(); var input = new WpfTextViewHost { Text = "" };
            var panel = new StackPanel { DataContext = new HarnessSessionViewModel() };
            var tools = new StackPanel { Orientation = Orientation.Horizontal }; tools.Children.Add(picker);
            panel.Children.Add(new ChatSessionList()); panel.Children.Add(input); panel.Children.Add(tools);
            var window = new Window { Content = panel, Left = -10000, Top = -10000, ShowInTaskbar = false, ShowActivated = false, Width = 400, Height = 150 };
            var reports = new ConcurrentQueue<string>(); var errors = new ConcurrentQueue<Exception>();
            object toolbar = Activator.CreateInstance(toolbarType, Flags, null,
                new object[] { new Action<FrameworkElement>(element => { }), new Action<string>(text => { }), new Action<Exception>(errors.Enqueue) }, null)!;
            object? wiring = null;
            try
            {
                window.Show(); Pump();
                Call(toolbar, "Refresh", new object[] { new[] { window } });
                ((DispatcherTimer)Field(toolbar, "timer")).Stop();
                wiring = Activator.CreateInstance(wiringType, Flags, null, new object[] { toolbar, Enum.Parse(keyType, "LeftCtrl"),
                    new Action<string>(reports.Enqueue), new Action<Exception>(errors.Enqueue), true }, null)!;
                ((DispatcherTimer)Field(wiring, "timer")).Stop();
                object model = Field(wiring, "coordinator"), observer = Field(wiring, "observer");
                Button mic = (Button)Property(toolbar, "MicrophoneButton")!;
                string State() => Property(model, "State")!.ToString()!;
                void FeedbackReset(string reason) => Check((double)Field(wiring, "microphoneLevel") == 0 &&
                    ((System.Windows.Shapes.Rectangle)Field(toolbar, "microphoneFill")).Height == 0 &&
                    ((Border)Field(toolbar, "microphoneRecording")).Visibility == Visibility.Collapsed, reason);
                FeedbackReset("Unavailable mic retained amplitude or recording highlight.");
                Check(!mic.IsEnabled && AutomationProperties.GetHelpText(mic).Contains("Capture input unavailable") && Guidance(mic, "Left Ctrl"),
                    "The unavailable mic lost its explanation or hold-key guidance.");
                Wait(() => reports.Any(report => report.StartsWith("Capture input controller connected;")), "Actual DLL capture client did not bind.", dispatcher: true);
                Check(mic.IsEnabled && AutomationProperties.GetName(mic).Contains("Capture backend") && !AutomationProperties.GetName(mic).Contains("Offline"),
                    "Loaded fake chat did not enable a distinctly labeled capture mic.");
                Check(AutomationProperties.GetHelpText(mic).Contains("Capture backend lifecycle") && Guidance(mic, "Left Ctrl") && !AutomationProperties.GetName(mic).Contains("Ctrl"),
                    "The available mic lost its status or hold-key guidance.");
                int decisions = reports.Count(report => report.StartsWith("Capture input: decision="));
                mic.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Pump();
                Check(State() == "Idle" && reports.Count(report => report.StartsWith("Capture input: decision=")) == decisions,
                    "Enter/Space (Click) on the mic started or changed a capture.");
                object key = Enum.Parse(keyType, "LeftCtrl");
                if (scenario == "keyboard") Call(wiring, "Apply", Call(model, "KeyDown", key, true, true, false, false)!);
                else Call(observer, "InputMouseDown");
                if (scenario == "early") Call(observer, "InputMouseUp", false);
                bool immediate = new[] { "early", "fail-start", "fail-listening", "cancel-listening", "ceiling", "bad-complete", "wrong-session" }.Contains(scenario);
                if (!immediate)
                {
                    Wait(() => State() == "Listening", "Capture DLL did not reach Listening.", dispatcher: true);
                    if (scenario.StartsWith("levels"))
                    {
                        Wait(() => (double)Field(wiring, "microphoneLevel") == 0.65, "Actual-DLL native mic did not receive capture amplitude.", dispatcher: true);
                        Check(((Border)Field(toolbar, "microphoneRecording")).Visibility == Visibility.Visible,
                            "Listening mic lacked a separate recording highlight.");
                        if (scenario == "levels-teardown")
                        {
                            ((IDisposable)wiring).Dispose();
                            FeedbackReset("Active wiring teardown retained amplitude or recording highlight.");
                            Pump();
                            FeedbackReset("A late callback revived microphone feedback after teardown.");
                            continue;
                        }
                        if (scenario == "levels-cancel")
                        {
                            Call(observer, "InputCaptureLost");
                            FeedbackReset("Cancel did not immediately reset microphone feedback.");
                        }
                    }
                    if (scenario == "future") Check(errors.IsEmpty && !AutomationProperties.GetName(mic).Contains("failed"), "Future failure retired the active generation.");
                    if (scenario == "keyboard") Call(wiring, "Apply", Call(model, "KeyUp", key, false)!);
                    else if (scenario != "levels-cancel") Call(observer, "InputMouseUp", true);
                    FeedbackReset("Stop/cancel did not immediately reset microphone feedback.");
                    if (scenario == "cancel-transcribing" || scenario == "cancel-complete")
                    {
                        Wait(() => State() == "Transcribing", "DLL did not acknowledge capture retirement.", dispatcher: true);
                        Call(observer, "InputCaptureLost");
                    }
                }
                Wait(() => State() == "Idle", "Capture terminal left a stale active gesture state.", dispatcher: true);
                FeedbackReset("Retired capture retained amplitude or recording highlight.");
                if (metadata)
                {
                    Check(InputBackendRegressionTests.ReadPidMarker(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_FAKE_WINDOW_FILE")!) ==
                        new System.Windows.Interop.WindowInteropHelper(window).Handle.ToInt64(), "Actual DLL sent a different originating window handle.");
                    Check(Task.Run(() =>
                    {
                        try { Property(observer, "InputWindowHandle"); return false; }
                        catch (TargetInvocationException error) { return error.InnerException is InvalidOperationException; }
                    }).GetAwaiter().GetResult(), "HWND metadata getter accepted a non-owning dispatcher thread.");
                }
                bool failed = scenario.StartsWith("fail-") || scenario == "bad-complete" || scenario == "wrong-session" || scenario == "levels-failed" || scenario == "levels-disconnect";
                if (failed)
                {
                    Check(!errors.IsEmpty && (AutomationProperties.GetName(mic).Contains("failed") || !mic.IsEnabled), "Failure had no visible notice or unavailable state.");
                    Check(Guidance(mic, "Left Ctrl"), "The failed mic lost its hold-key guidance.");
                    Check(!reports.Any(report => report.Contains("action=AcceptResult")), "Failed operation accepted a result.");
                }
                else Check(errors.IsEmpty, "Valid capture terminal reported a failure.");
                if (scenario == "success" || scenario == "keyboard" || scenario == "early" || scenario == "ceiling" || scenario == "future" || scenario == "levels")
                    Check(reports.Count(report => report.Contains("action=AcceptResult")) == 1, "Capture completion was not accepted exactly once.");
                if (scenario == "cancel-listening" || scenario == "cancel-transcribing" || scenario == "cancel-complete" || scenario == "levels-cancel")
                    Check(!reports.Any(report => report.Contains("action=AcceptResult")), "Cancelled generation accepted a result.");
                Check(input.Text.Length == 0 && reports.Where(report => report.StartsWith("Capture input: decision=")).All(report => report.EndsWith("reviewOnly=True.")),
                    "Capture wiring changed the fake draft or enabled delivery intent.");
                Check(!reports.Any(report => report.Contains("model.bin") || report.Contains("transcript=")), "Content/path leaked into capture lifecycle reports.");
                if (scenario == "fail-transcribing")
                {
                    Call(observer, "InputMouseDown");
                    Wait(() => State() == "Listening", "Failed capture could not be deliberately retried.", dispatcher: true);
                    Check(!AutomationProperties.GetName(mic).Contains("failed"), "A deliberate new gesture kept the previous failure notice.");
                    Call(observer, "InputCaptureLost");
                    Wait(() => State() == "Idle", "Retried operation did not cancel.", dispatcher: true);
                }
            }
            finally { if (wiring != null) ((IDisposable)wiring).Dispose(); ((IDisposable)toolbar).Dispose(); window.Close(); Finish(child); }
        }
    }

    internal static int Run(string extension)
    {
        try
        {
            Client(); LevelsClient(); Extension(extension);
            Console.WriteLine("PASS: capture-backend frontend wiring, " + assertions + " assertions; fake status-only controllers, no microphone or delivery");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
    }
}