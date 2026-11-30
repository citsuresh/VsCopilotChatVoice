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
using System.Windows.Threading;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Ipc;

internal static class InputWiringRegressionTests
{
    private static int assertions;
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    internal static int Run(string extensionPath, string controllerPath)
    {
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        try
        {
            Protocol();
            Coordinator();
            Processes(controllerPath);
            Deadline();
            Extension(extensionPath, controllerPath);
            Console.WriteLine("PASS: offline input wiring, " + assertions + " assertions; status-only external IPC, no microphone or delivery");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally { AppDomain.CurrentDomain.AssemblyResolve -= resolve; }
    }

    private static void Check(bool value, string reason)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(reason);
    }

    private static void Protocol()
    {
        Guid session = Guid.NewGuid();
        foreach (InputMessageKind kind in Enum.GetValues(typeof(InputMessageKind)))
        {
            bool capability = kind == InputMessageKind.Offline || kind == InputMessageKind.CaptureBackend || kind == InputMessageKind.CaptureWindowMetadata ||
                kind == InputMessageKind.CaptureLevels || kind == InputMessageKind.CaptureWindowLevels || kind == InputMessageKind.CaptureWindowLevelsStyle;
            bool handshake = capability || kind == InputMessageKind.Bind || kind == InputMessageKind.BindLevels || kind == InputMessageKind.Bound || kind == InputMessageKind.PillStyle;
            var original = new InputMessage(kind, capability ? Guid.Empty : session, handshake ? 0 : 9, 123, null,
                kind == InputMessageKind.Level ? 650 : (int?)null, pillStyle: kind == InputMessageKind.PillStyle ? new InputPillStyle("#FF8040", 30) : null);
            string line = InputControllerProtocol.Format(original);
            InputMessage copy = InputControllerProtocol.Parse(line);
            Check(copy.Kind == kind && copy.Session == original.Session && copy.Generation == original.Generation && copy.Peer == 123 && copy.Level == original.Level,
                "Protocol round trip lost correlation.");
            Check(line.Length < InputControllerProtocol.MaximumFrameBytes, "Valid protocol exceeds its bound.");
        }
        string amplitude = InputControllerProtocol.Format(new InputMessage(InputMessageKind.Level, session, 1, 123, null, 0));
        Check(InputControllerProtocol.Parse(amplitude).Level == 0 && InputControllerProtocol.Parse(amplitude.Substring(0, amplitude.Length - 1) + "1000").Level == 1000,
            "Amplitude scalar boundaries did not round-trip.");
        foreach (string value in new[] { "", "-1", "1001", "0.5", "NaN", "+1", "01", " 1", "1 ", "transcript", "1|2" })
        {
            bool rejected = false;
            try { InputControllerProtocol.Parse(amplitude.Substring(0, amplitude.Length - 1) + value); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Unbounded/noncanonical amplitude payload accepted.");
        }
        string start = InputControllerProtocol.Format(new InputMessage(InputMessageKind.Start, session, 1, 123));
        foreach (string line in new[] { "", start + "|extra", start.Replace("1|Start", "2|Start"), start.Replace("Start", "start"),
            start.Replace("Start", "3"), start.Replace("|1|123", "|-1|123"), start.Replace("|1|123", "|0|123"),
            start.Replace("|1|123", "|1|0"), start.Replace(session.ToString("N"), Guid.Empty.ToString("N")),
            new string('x', 129), start + "\r", start + "\n", start.Replace("Start", "Transcript") })
        {
            bool rejected = false;
            try { InputControllerProtocol.Parse(line); } catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Malformed/status-external frame accepted.");
        }
    }

    private static void Coordinator()
    {
        foreach (GestureKey key in new[] { GestureKey.LeftCtrl, GestureKey.RightCtrl })
        foreach (bool earlyRelease in new[] { false, true })
        {
            var model = new InputGestureCoordinator(GestureMode.Hold, key, autoSend: false);
            GestureKey other = key == GestureKey.LeftCtrl ? GestureKey.RightCtrl : GestureKey.LeftCtrl;
            Check(model.KeyDown(other, true, true).Action == GestureAction.None, "Wrong saved side started capture.");
            model.KeyUp(other);
            InputGestureDecision start = model.KeyDown(key, true, true);
            Check(start.Action == GestureAction.RequestCapture && start.ReviewOnly, "Offline hold did not start review-only.");
            Check(model.KeyDown(key, true, true, repeat: true).Action == GestureAction.None, "Repeat dispatched another command.");
            if (earlyRelease) Check(model.KeyUp(key).Action == GestureAction.None, "Early release stopped before ready.");
            Check(model.CaptureReady(start.Generation).Action == (earlyRelease ? GestureAction.FinalizeCapture : GestureAction.None), "Ready lost deferred release.");
            if (!earlyRelease) Check(model.KeyUp(key).Action == GestureAction.FinalizeCapture, "Release did not finalize.");
            model.CaptureStopped(start.Generation);
            Check(model.ResultReady(start.Generation).Action == GestureAction.AcceptResult, "Offline completion not accepted.");
            Check(model.ResultReady(start.Generation).Action == GestureAction.None, "Duplicate completion accepted.");
        }
        foreach (bool ready in new[] { false, true })
        foreach (string cancellation in new[] { "Escape", "Focus", "Capture", "Disconnect", "OtherMouse" })
        {
            var model = new InputGestureCoordinator(control: GestureKey.LeftCtrl, autoSend: false);
            long generation = model.KeyDown(GestureKey.LeftCtrl, true, true).Generation;
            if (ready) model.CaptureReady(generation);
            InputGestureDecision cancelled = cancellation == "Escape" ? model.KeyDown(GestureKey.Escape, true, true) :
                cancellation == "Focus" ? model.FocusLost() : cancellation == "Capture" ? model.CaptureLost() :
                cancellation == "OtherMouse" ? model.OtherMouseDown() : model.BackendFailed(generation, "Disconnected");
            Check(cancelled.Action == GestureAction.CancelCapture, "Cancellation did not dispatch cancel.");
            Check(model.CaptureReady(generation).Action == GestureAction.None && model.KeyUp(GestureKey.LeftCtrl).Action == GestureAction.None,
                "Cancelled operation finalized on late ready/release.");
            model.CaptureStopped(generation);
            Check(model.ResultReady(generation).Action == GestureAction.None && model.State == GestureState.Idle, "Cancelled completion accepted.");
        }
        var mouse = new InputGestureCoordinator(autoSend: false);
        Check(mouse.MouseDown(false, true).Action == GestureAction.None, "Missing backend started mic.");
        mouse.MouseUp(true);
        long g = mouse.MouseDown(true, true).Generation;
        mouse.CaptureReady(g);
        Check(mouse.MouseUp(false).Action == GestureAction.FinalizeCapture && mouse.ResultReady(g - 1).Action == GestureAction.None,
            "Release outside/stale result fencing failed.");
        mouse.CaptureStopped(g);
        Check(mouse.ResultReady(g).ReviewOnly, "Offline mouse result allowed delivery.");
    }

    private static Process Start(string path)
    {
        Process child = Process.Start(new ProcessStartInfo(path, "--offline --owner-pid " + Process.GetCurrentProcess().Id)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true });
        Task<string> ready = child.StandardOutput.ReadLineAsync();
        if (!ready.Wait(5000) || ready.Result != "Offline input controller ready; no microphone, transcription, insertion or send.")
        {
            Finish(child);
            throw new InvalidOperationException("External offline controller did not become ready.");
        }
        Check(true, "External endpoint ready.");
        return child;
    }

    private static void Finish(Process child)
    {
        if (!child.HasExited && !child.WaitForExit(5000)) { child.Kill(); child.WaitForExit(5000); }
        child.Dispose();
    }

    private static void Wait(Func<bool> condition, string reason, bool dispatcher = false)
    {
        var clock = Stopwatch.StartNew();
        while (!condition() && clock.ElapsedMilliseconds < 5000)
        {
            if (dispatcher)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
            }
            Thread.Sleep(10);
        }
        Check(condition(), reason);
    }

    private static void Processes(string path)
    {
        Process child = Start(path);
        var messages = new ConcurrentQueue<InputMessage>();
        var failures = new ConcurrentQueue<Exception>();
        using var client = new InputControllerClient(Process.GetCurrentProcess().Id, messages.Enqueue, value => { }, failures.Enqueue);
        try
        {
            Task running = client.RunAsync();
            Wait(() => client.Connected, "Real process handshake failed.");
            for (long g = 1; g <= 12; g++)
            {
                client.SendAsync(InputMessageKind.Start, g).GetAwaiter().GetResult();
                Wait(() => !messages.IsEmpty, "No readiness acknowledgement.");
                Check(messages.TryDequeue(out InputMessage ready) && ready.Kind == InputMessageKind.Ready && ready.Generation == g && ready.Session == client.Session && ready.Peer == child.Id,
                    "Readiness lost peer/session/generation.");
                client.SendAsync(g % 2 == 0 ? InputMessageKind.Stop : InputMessageKind.Cancel, g).GetAwaiter().GetResult();
                Wait(() => messages.Count >= (g % 2 == 0 ? 2 : 1), "No retirement acknowledgement.");
                Check(messages.TryDequeue(out InputMessage retired) && retired.Kind == (g % 2 == 0 ? InputMessageKind.Stopped : InputMessageKind.Cancelled), "Wrong retirement.");
                if (g % 2 == 0) Check(messages.TryDequeue(out InputMessage done) && done.Kind == InputMessageKind.Complete && done.Generation == g, "Completion missing.");
                client.SendAsync(InputMessageKind.Start, g).GetAwaiter().GetResult();
                Wait(() => !messages.IsEmpty, "Duplicate command not acknowledged.");
                Check(messages.TryDequeue(out InputMessage duplicate) && duplicate.Kind == InputMessageKind.Ignored, "Retired generation restarted.");
            }
            Check(failures.IsEmpty, "Status-only round trips reported a failure.");
            client.Dispose();
            Check(running.Wait(5000) && !client.Connected, "Client shutdown retained connection.");
            Check(child.WaitForExit(5000) && child.ExitCode == 0, "Controller did not exit after disconnect.");
        }
        finally { client.Dispose(); Finish(child); }
        using var absent = new InputControllerClient(Process.GetCurrentProcess().Id, messages.Enqueue, value => { }, failures.Enqueue);
        var timeout = Stopwatch.StartNew();
        Check(absent.RunAsync().Wait(5000) && !absent.Connected && failures.TryDequeue(out Exception failure) && failure is TimeoutException,
            "Missing endpoint did not fail explicitly.");
        Check(timeout.ElapsedMilliseconds < 4000, "Connection deadline exceeded.");
    }

    private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Flags).Invoke(target, args);
    private static object Field(object target, string name) => target.GetType().GetField(name, Flags).GetValue(target);

    internal static int Stall(int owner)
    {
        using var pipe = new NamedPipeServerStream(InputControllerProtocol.PipeName(owner), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, PipePeerIdentity.UserOnlySecurity());
        Console.WriteLine("Offline stalled fixture ready");
        pipe.WaitForConnection();
        int peer = Process.GetCurrentProcess().Id;
        InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Offline, Guid.Empty, 0, peer), CancellationToken.None).GetAwaiter().GetResult();
        InputMessage bind = InputControllerProtocol.ReadAsync(pipe, CancellationToken.None).GetAwaiter().GetResult();
        InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Bound, bind.Session, 0, peer), CancellationToken.None).GetAwaiter().GetResult();
        InputMessage start = InputControllerProtocol.ReadAsync(pipe, CancellationToken.None).GetAwaiter().GetResult();
        InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Ready, bind.Session, start.Generation, peer), CancellationToken.None).GetAwaiter().GetResult();
        InputMessage stop = InputControllerProtocol.ReadAsync(pipe, CancellationToken.None).GetAwaiter().GetResult();
        InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Stopped, bind.Session, stop.Generation, peer), CancellationToken.None).GetAwaiter().GetResult();
        Console.ReadLine();
        return 0;
    }

    private static void Deadline()
    {
        Process child = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
            "--input-wiring-stall " + Process.GetCurrentProcess().Id)
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true });
        var failures = new ConcurrentQueue<Exception>();
        var messages = new ConcurrentQueue<InputMessage>();
        using var client = new InputControllerClient(Process.GetCurrentProcess().Id, messages.Enqueue, value => { }, failures.Enqueue);
        try
        {
            Check(GestureRegressionTests.Line(child) == "Offline stalled fixture ready", "Stalled child did not start.");
            Task running = client.RunAsync();
            Wait(() => client.Connected, "Stalled child handshake failed.");
            client.SendAsync(InputMessageKind.Start, 1).GetAwaiter().GetResult();
            Wait(() => !messages.IsEmpty, "Stalled child did not acknowledge start.");
            Check(messages.TryDequeue(out InputMessage ready) && ready.Kind == InputMessageKind.Ready, "Wrong stalled start.");
            var clock = Stopwatch.StartNew();
            client.SendAsync(InputMessageKind.Stop, 1).GetAwaiter().GetResult();
            Check(running.Wait(10000) && !client.Connected && failures.TryDequeue(out Exception error) && error is TimeoutException,
                "Missing completion did not retire the connection explicitly.");
            Check(clock.ElapsedMilliseconds >= 4500 && clock.ElapsedMilliseconds < 8000, "Completion timeout is not bounded to five seconds.");
            // Start alone waits longer (the controller prepares the chat first); it must still be bounded and no longer than the
            // controller's own UI Automation limit plus a margin, so a hung controller cannot leave the Mic waiting forever.
            Check(InputControllerClient.StartAnswerSeconds >= 20 && InputControllerClient.StartAnswerSeconds <= 30,
                "The Start answer deadline is not between the controller's UI Automation limit and a bounded maximum.");
            Check(messages.TryDequeue(out InputMessage stopped) && stopped.Kind == InputMessageKind.Stopped && messages.IsEmpty, "Stalled completion was fabricated.");
        }
        finally { client.Dispose(); if (!child.HasExited) { child.StandardInput.WriteLine("exit"); child.StandardInput.Flush(); } Finish(child); }
    }

    private static void Extension(string path, string controllerPath)
    {
        Assembly extension = Assembly.LoadFrom(path);
        Check(!extension.GetReferencedAssemblies().Any(a => new[] { "Capture", "NAudio", "VoiceRunner", "InputController", "Pill", "Launcher", "System.Speech" }.Any(name => a.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)),
            "External dependencies leaked into VSIX assembly.");
        Type type = extension.GetType("VsCopilotChatVoice.VisualStudio.ChatInputWiring", true);
        MethodInfo gate = type.GetMethod("IsEnabled", BindingFlags.Static | BindingFlags.NonPublic);
        foreach (string suffix in new[] { "Exp", "Main", "ExpOther" })
        foreach (string value in new[] { "1", "0", "", "true" })
            Check((bool)gate.Invoke(null, new object[] { new[] { "devenv.exe", "/RootSuffix", suffix }, value }) == (suffix == "Exp" && value == "1"), "Gate escaped Debug/Exp/exact opt-in.");
        Check(!(bool)gate.Invoke(null, new object[] { new[] { "devenv.exe" }, "1" }), "Gate accepted main instance.");
        string oldPoc = Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_GESTURE_POC");
        string oldGate = Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_INPUT_OFFLINE");
        try
        {
            Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_GESTURE_POC", "1");
            Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_INPUT_OFFLINE", null);
            Check(!(bool)gate.Invoke(null, new object[] { new[] { "devenv.exe", "/RootSuffix", "Exp" }, null }), "Old observer gate enabled offline wiring.");
        }
        finally { Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_GESTURE_POC", oldPoc); Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_INPUT_OFFLINE", oldGate); }
        Type toolbarType = extension.GetType("VsCopilotChatVoice.VisualStudio.ChatToolbarIntegration", true);
        object toolbar = Activator.CreateInstance(toolbarType, Flags, null,
            new object[] { new Action<FrameworkElement>(element => { }), new Action<string>(text => { }), new Action<Exception>(error => { }) }, null);
        Call(toolbar, "CreateToolbar");
        // The probe has no WPF application, so the toolbar's own window-scanning timer must not run.
        ((DispatcherTimer)Field(toolbar, "timer")).Stop();
        Type keyType = extension.GetType("VsCopilotChatVoice.Gestures.GestureKey", true);
        // With no controller running, retries must be silent: one error report, no lifecycle decisions logged while idle.
        var absentReports = new ConcurrentQueue<string>();
        var absentErrors = new ConcurrentQueue<Exception>();
        object absentWiring = Activator.CreateInstance(type, Flags, null, new object[] { toolbar, Enum.Parse(keyType, "LeftCtrl"), new Action<string>(absentReports.Enqueue), new Action<Exception>(absentErrors.Enqueue) }, null);
        try
        {
            var retries = Stopwatch.StartNew();
            while (retries.ElapsedMilliseconds < 6500)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(10);
            }
            Check(absentErrors.Count == 1 && absentErrors.TryPeek(out Exception first) && first is TimeoutException, "A missing controller was not reported exactly once as a timeout.");
            Check(!absentReports.Any(r => r.StartsWith("Offline input: decision=") || r.StartsWith("Offline input controller connected")), "Idle connect retries logged lifecycle decisions.");
        }
        finally { ((IDisposable)absentWiring).Dispose(); }
        Process child = Start(controllerPath);
        var reports = new ConcurrentQueue<string>();
        var errors = new ConcurrentQueue<Exception>();
        object wiring = Activator.CreateInstance(type, Flags, null, new object[] { toolbar, Enum.Parse(keyType, "LeftCtrl"), new Action<string>(reports.Enqueue), new Action<Exception>(errors.Enqueue) }, null);
        try
        {
            Wait(() => reports.Any(r => r.StartsWith("Offline input controller connected;")), "Actual extension IPC did not connect.", true);
            var mic = (System.Windows.Controls.Button)toolbarType.GetProperty("MicrophoneButton", Flags).GetValue(toolbar);
            Check(!mic.IsEnabled, "Mic enabled without supported loaded chat root.");
            object observer = Field(wiring, "observer");
            object model = Field(wiring, "coordinator");
            Call(model, "SetRecordingMode", Enum.Parse(extension.GetType("VsCopilotChatVoice.Gestures.GestureMode", true), "Hold"));
            Check(Field(model, "control").ToString() == "LeftCtrl", "Saved key not passed to production coordinator.");
            Call(observer, "InputMouseDown");
            Wait(() => model.GetType().GetProperty("State", Flags).GetValue(model).ToString() == "Listening", "Extension start did not receive external Ready.", true);
            Call(observer, "InputMouseUp", false);
            Wait(() => reports.Any(r => r.Contains("action=AcceptResult")), "Extension stop/completion not wired.", true);
            Check(reports.Where(r => r.StartsWith("Offline input: ")).All(r => r.EndsWith("reviewOnly=True.")), "Offline adapter allowed auto-send.");
            Call(observer, "InputMouseDown");
            Wait(() => model.GetType().GetProperty("State", Flags).GetValue(model).ToString() == "Listening", "Second operation not started.", true);
            Call(observer, "InputCaptureLost");
            Wait(() => model.GetType().GetProperty("State", Flags).GetValue(model).ToString() == "Idle", "External cancellation not acknowledged.", true);
            Check(reports.Count(r => r.Contains("action=AcceptResult")) == 1 && errors.IsEmpty, "Cancelled operation completed or adapter reported failure.");
        }
        finally { ((IDisposable)wiring).Dispose(); ((IDisposable)toolbar).Dispose(); Finish(child); }
    }
}