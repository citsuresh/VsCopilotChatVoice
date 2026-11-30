#nullable enable
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.InputController;
using VsCopilotChatVoice.Pill;

internal static class InputPillRegressionTests
{
    private const string LogVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_LOG", ModeVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_MODE";
    private static int assertions;
    private static int Pid => Process.GetCurrentProcess().Id;
    private static string Executable => Assembly.GetExecutingAssembly().Location;
    private static void Check(bool condition, string reason)
    { assertions++; if (!condition) throw new InvalidOperationException(reason); }
    private static void Wait(Func<bool> condition, string reason) => Check(SpinWait.SpinUntil(condition, 7000), reason);
    private static void Reject<T>(Action action, string reason) where T : Exception
    { try { action(); } catch (T) { Check(true, reason); return; } throw new InvalidOperationException(reason); }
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
    private static void Has(string root, string verb) => Wait(() => Lines(root).Any(line => line.StartsWith(verb + " ") || line == verb), "Fake host did not receive " + verb + ".");

    private sealed class Fixture : IDisposable
    {
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        internal readonly ConcurrentQueue<Exception> Failures = new ConcurrentQueue<Exception>();
        internal readonly ConcurrentQueue<string> Notices = new ConcurrentQueue<string>();
        internal readonly ConcurrentQueue<InputMessage> Messages = new ConcurrentQueue<InputMessage>();
        internal readonly ConcurrentQueue<InputMessage> Levels = new ConcurrentQueue<InputMessage>();
        internal readonly CapturePill? Pill;
        internal readonly InputControllerClient Client;
        internal readonly Task Server, ClientTask;
        internal RecordingOperation? Recording;
        internal Fixture(string root, string mode = "ok", string? host = null, bool enabled = true, Exception? sourceError = null)
        {
            Pill = enabled ? new CapturePill(host ?? Executable, Pid, Notices.Enqueue, handle => handle == 1) : null;
            var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Server = Task.Run(() => CaptureControllerServer.RunAsync(Pid, () => Recording = new RecordingOperation(
                () => new InputBackendRegressionTests.Source { StartError = sourceError }, 30, root,
                @"Local\VsCopilotChatVoice.Recording.test." + Guid.NewGuid().ToString("N")),
                InputBackendRegressionTests.Engine(root, mode, mode == "sleep" ? 20 : 12), lifetime.Token, () => ready.TrySetResult(true), Failures.Enqueue, Pill));
            Check(ready.Task.Wait(4000), "Pill backend did not create its pipe.");
            Client = new InputControllerClient(Pid, message =>
            {
                if (message.Kind == InputMessageKind.Level) Levels.Enqueue(message);
                else Messages.Enqueue(message);
            }, connected => { }, Failures.Enqueue, captureBackend: true);
            ClientTask = Client.RunAsync();
            Wait(() => Client.Connected, "Capture client did not negotiate optional metadata.");
        }
        internal void Send(InputMessageKind kind, long generation = 1, long? handle = null) => Client.SendAsync(kind, generation, handle).GetAwaiter().GetResult();
        internal void Expect(InputMessageKind kind, long generation = 1)
        {
            Wait(() => !Messages.IsEmpty, "Missing capture status.");
            Check(Messages.TryDequeue(out InputMessage message) && message.Kind == kind && message.Generation == generation &&
                InputControllerProtocol.Format(message).Split('|').Length == 5 && !message.WindowHandle.HasValue,
                "Capture response changed status-only shape/order/generation; expected " + kind + ".");
        }
        public void Dispose()
        {
            Client.Dispose(); lifetime.Cancel();
            Wait(() => Server.IsCompleted && ClientTask.IsCompleted, "Capture/pill owner did not retire.");
            try { Server.GetAwaiter().GetResult(); }
            catch (Exception error) when (error is IOException || error is OperationCanceledException || error is ObjectDisposedException) { }
            Pill?.Dispose(); lifetime.Dispose();
            Check(Recording == null || !File.Exists(Recording.WavePath), "Optional pill left an owned recording.");
        }
    }

    internal static int FakeHost()
    {
        string? path = Environment.GetEnvironmentVariable(LogVariable);
        if (path == null) return 2;
        string? mode = Environment.GetEnvironmentVariable(ModeVariable);
        File.WriteAllText(Path.Combine(Path.GetDirectoryName(path)!, "pill.pid"), Pid.ToString(CultureInfo.InvariantCulture));
        if (mode == "slow") Thread.Sleep(1500);
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite);
        using var log = new StreamWriter(file) { AutoFlush = true };
        string? line;
        while ((line = Console.ReadLine()) != null)
        {
            if (!PillHostProtocol.TryParse(line, out _)) return 3;
            log.WriteLine(line);
            if (mode == "crash") return 17;
            if (mode == "stall") Thread.Sleep(60000);
            if (line == "quit") return 0;
        }
        return 0;
    }

    private static void Protocol()
    {
        var start = new InputMessage(InputMessageKind.Start, Guid.NewGuid(), 1, Pid);
        string frame = InputControllerProtocol.Format(start);
        Check(InputControllerProtocol.Parse(frame).WindowHandle == null && frame.Split('|').Length == 5, "Default Start shape changed.");
        foreach (long handle in new[] { 1L, int.MaxValue, long.MaxValue })
        {
            string extended = InputControllerProtocol.Format(new InputMessage(start.Kind, start.Session, start.Generation, Pid, handle));
            Check(extended.Length <= 128 && extended.Split('|').Length == 6 && InputControllerProtocol.Parse(extended).WindowHandle == handle,
                "Positive metadata did not round-trip within the frame bound.");
        }
        foreach (string handle in new[] { "", "0", "-1", "+1", "01", "1 ", " 1", "0x1", "1.0", "9223372036854775808", "transcript", @"C:\model.bin", "1|2" })
            Reject<InvalidDataException>(() => InputControllerProtocol.Parse(frame + "|" + handle), "Invalid HWND metadata was accepted.");
        foreach (InputMessageKind kind in Enum.GetValues(typeof(InputMessageKind)))
            if (kind != InputMessageKind.Start && kind != InputMessageKind.Level)
                Reject<InvalidDataException>(() => InputControllerProtocol.Parse(frame.Replace("|Start|", "|" + kind + "|") + "|1"), "Metadata escaped Start-only validation.");
        foreach (long value in new[] { 0L, -1L })
            Reject<ArgumentException>(() => new InputMessage(start.Kind, start.Session, 1, Pid, value), "Invalid numeric metadata was constructed.");

        // Send-after-inserting travels as an exact optional "1" after the window handle, on a Start frame only.
        var asking = new InputMessage(InputMessageKind.Start, start.Session, 1, Pid, 4660, null, true);
        string askFrame = InputControllerProtocol.Format(asking);
        InputMessage askParsed = InputControllerProtocol.Parse(askFrame);
        Check(askFrame.Split('|').Length == 7 && askFrame.EndsWith("|4660|1", StringComparison.Ordinal) && askFrame.Length <= 128 &&
            askParsed.AutoSend && askParsed.WindowHandle == 4660 && askParsed.Kind == InputMessageKind.Start, "The send-after-inserting Start frame did not round-trip.");
        InputMessage notAsking = InputControllerProtocol.Parse(InputControllerProtocol.Format(new InputMessage(InputMessageKind.Start, start.Session, 1, Pid, 4660)));
        Check(!notAsking.AutoSend && InputControllerProtocol.Format(new InputMessage(InputMessageKind.Start, start.Session, 1, Pid, 4660)).Split('|').Length == 6,
            "A Start frame that did not ask to send changed shape or defaulted to sending.");
        Check(!InputControllerProtocol.Parse(frame).AutoSend && frame.Split('|').Length == 5, "The default Start frame changed or defaulted to sending.");
        Reject<ArgumentException>(() => new InputMessage(InputMessageKind.Start, start.Session, 1, Pid, null, null, true), "Send metadata was accepted without a window handle.");
        Reject<ArgumentException>(() => new InputMessage(InputMessageKind.Stop, start.Session, 1, Pid, null, null, true), "Send metadata was accepted on a Stop frame.");
        Reject<ArgumentException>(() => new InputMessage(InputMessageKind.Level, start.Session, 1, Pid, null, 500, true), "Send metadata was accepted on a Level frame.");
        foreach (string token in new[] { "", "0", "2", "true", "True", "01", "1 ", " 1", "1|1", "yes", "-1" })
            Reject<InvalidDataException>(() => InputControllerProtocol.Parse(frame + "|4660|" + token), "A malformed send token was accepted: '" + token + "'.");
        foreach (InputMessageKind kind in new[] { InputMessageKind.Stop, InputMessageKind.Cancel, InputMessageKind.Ready, InputMessageKind.Level, InputMessageKind.Complete })
            Reject<InvalidDataException>(() => InputControllerProtocol.Parse(frame.Replace("|Start|", "|" + kind + "|") + "|4660|1"), "Send metadata escaped Start-only validation: " + kind);
        Reject<InvalidDataException>(() => InputControllerProtocol.Parse(frame + "|4660|1|1"), "An eighth frame field was accepted.");
    }

    private static void Options(string root)
    {
        string[] args = { "--capture", "--owner-pid", Pid.ToString(), "--engine", Executable, "--model", Path.Combine(root, "model.bin") };
        Check(InputControllerOptions.TryParse(args, out var defaults) && defaults!.PillHost == null, "Default capture gained a pill.");
        string missing = Path.Combine(root, "missing.exe");
        Check(InputControllerOptions.TryParse(args.Concat(new[] { "--pill-host", missing }).ToArray(), out var selected) &&
            selected!.PillHost == missing && !selected.HardwareAllowed(null), "Optional host weakened capture gating or rejected a missing host.");
        foreach (string path in new[] { "relative.exe", @"\\server\pill.exe", Path.Combine(root, "host.bin"), "\"" + Executable + "\"" })
            Check(!InputControllerOptions.TryParse(args.Concat(new[] { "--pill-host", path }).ToArray(), out _), "Unsafe pill path accepted.");
        Check(!InputControllerOptions.TryParse(args.Concat(new[] { "--pill-host" }).ToArray(), out _) &&
            !InputControllerOptions.TryParse(args.Concat(new[] { "--pill-host", Executable, "--pill-host", Executable }).ToArray(), out _), "Malformed/duplicate pill options accepted.");
        Check(!InputControllerOptions.TryParse(new[] { "--offline", "--owner-pid", Pid.ToString(), "--pill-host", Executable }, out _), "Offline mode gained a pill option.");
    }

    private sealed class Surface : IPillSurface
    {
        public void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform) { }
        public void Hide() { }
    }
    private static void Presentation()
    {
        foreach (double scale in new[] { 1.0, 1.5, 2.0 })
        foreach (int height in new[] { 1, 39, 300 })
        {
            var reading = new PillChatReading { Textbox = new PillRect(100, 200, 900, 200 + height), OutsideTextbox = true,
                Draft = PillDraftKind.Unknown, Owner = new PillRect(0, 0, 1200, 900), WorkArea = new PillRect(0, 0, 1200, 900), DpiScale = scale };
            PillPlacementInput input = PillAnchorMapper.ToPlacementInput(PillChatMeasure.Build(reading))!;
            input.PillWidthDip = 300; input.PillHeightDip = 32;
            PillPlacementResult result = PillPlacement.Compute(input);
            Check(result.Visible && result.Bounds.Bottom <= input.Anchor.Top - (int)Math.Round(PillPlacement.GapDip * scale) && !input.DraftKnown,
                "Geometry-only placement covered the textbox or invented draft knowledge.");
            input.VisibleArea = input.Anchor;
            Check(!PillPlacement.Compute(input).Visible, "Geometry-only placement escaped visible-area containment.");
            input.OutsideTextbox = false;
            Check(PillPlacement.Compute(input).Reason == PillHideReason.DraftUnknown, "Default draft-unknown policy changed.");
        }
        var controller = new PillHostController(new Surface(), () => null, () => 0.5, PillAppearance.Resolve(null, 0.7, false), state => 300, 32);
        Guid id = Guid.NewGuid();
        void Dispatch(string line, long now = 0, bool capture = true)
        { Check(PillHostProtocol.TryParse(line, out var command), "Invalid bridge protocol."); PillHostProtocol.Dispatch(controller, command, now, captureLifecycle: capture); }
        Dispatch("start " + id); Dispatch("ready " + id); Dispatch("transcribing " + id); Dispatch("complete " + id, capture: false);
        Check(controller.Current.State == PillState.Transcribing, "Default Complete falsely succeeded without commit.");
        Dispatch("complete " + Guid.NewGuid());
        Check(controller.Current.State == PillState.Transcribing, "Stale success changed the active pill.");
        Dispatch("complete " + id);
        Check(controller.Current.State == PillState.TranscriptionComplete && controller.Level == 0 && !controller.Current.IsActive &&
            PillMessages.For(controller.Current).Primary == "Transcription complete" && PillMessages.For(controller.Current).Secondary == "Nothing was inserted.",
            "Capture success claimed insertion or retained Listening.");
        controller.Tick(PillModel.TranscriptionNoticeMilliseconds - 1);
        Check(controller.Current.IsVisible, "Success notice expired too early.");
        controller.Tick(PillModel.TranscriptionNoticeMilliseconds);
        Check(!controller.Current.IsVisible, "Success notice did not clear.");
        foreach (bool failed in new[] { false, true })
        {
            id = Guid.NewGuid(); Dispatch("start " + id); Dispatch("ready " + id);
            Dispatch((failed ? "fail " : "cancel ") + id + (failed ? " WorkerFailure" : ""));
            Check(controller.Level == 0 && !controller.Current.IsActive && controller.Current.IsNotice, "Terminal notice left Listening active.");
            controller.Tick(failed ? PillModel.ErrorNoticeMilliseconds : PillModel.CancelNoticeMilliseconds);
            Check(!controller.Current.IsVisible, "Failure/cancel notice did not clear.");
        }
        Dispatch("quit"); Check(!controller.Current.IsVisible, "Owner exit did not clear presentation.");
    }

    private static void Lifecycle(string root)
    {
        using (var fixture = new Fixture(root))
        {
            fixture.Send(InputMessageKind.Start, handle: 1); fixture.Expect(InputMessageKind.Ready);
            Has(root, "level");
            Check(Lines(root).Where(line => line.StartsWith("level ")).Any(line => double.Parse(line.Substring(6), CultureInfo.InvariantCulture) > 0), "Live fake PCM level was not forwarded.");
            Wait(() => !fixture.Levels.IsEmpty, "The pill's capture source did not also feed native microphone telemetry.");
            double pillLevel = double.Parse(Lines(root).First(line => line.StartsWith("level ")).Substring(6), CultureInfo.InvariantCulture);
            Check(fixture.Levels.TryPeek(out InputMessage level) && level.Generation == 1 &&
                Math.Abs(level.Level!.Value / 1000.0 - pillLevel) <= 0.001 && !level.WindowHandle.HasValue &&
                InputControllerProtocol.Format(level).Length <= InputControllerProtocol.MaximumFrameBytes,
                "Mic and pill did not receive the same measured capture level within scalar quantization.");
            fixture.Send(InputMessageKind.Stop); fixture.Expect(InputMessageKind.Stopped); fixture.Expect(InputMessageKind.Complete); Has(root, "complete");
            Check(!File.Exists(fixture.Recording!.WavePath) && fixture.Failures.IsEmpty, "Pill terminal preceded cleanup or failed capture.");
            string[] lines = Lines(root); Guid id = Guid.Parse(lines[0].Split(' ')[1]);
            Check(lines[0] == "start " + id && Array.IndexOf(lines, "ready " + id) < Array.IndexOf(lines, "transcribing " + id) &&
                Array.IndexOf(lines, "transcribing " + id) < Array.IndexOf(lines, "complete " + id) && !lines.Any(line => line.StartsWith("committing ")),
                "Pill order claimed insertion or reordered capture/transcription/result.");
            fixture.Send(InputMessageKind.Start, 2, 1); fixture.Expect(InputMessageKind.Ready, 2);
            fixture.Send(InputMessageKind.Cancel, 2); fixture.Expect(InputMessageKind.Cancelled, 2); Has(root, "cancel");
            Check(Lines(root).Count(line => line.StartsWith("start ")) == 2 && Lines(root).Count(line => line.StartsWith("cancel ")) == 1,
                "New generation/cancel did not end exactly one pill request.");
        }
        Has(root, "quit");
        Check(InputBackendRegressionTests.Exited(InputBackendRegressionTests.ReadPidMarker(Path.Combine(root, "pill.pid"))), "Owned pill survived disconnect.");
    }

    private static void Fallbacks(string root)
    {
        foreach (long? handle in new long?[] { null, 999, long.MaxValue })
        {
            File.Delete(Path.Combine(root, "pill.log"));
            using var fixture = new Fixture(root);
            fixture.Send(InputMessageKind.Start, handle: handle); fixture.Expect(InputMessageKind.Ready);
            fixture.Send(InputMessageKind.Stop); fixture.Expect(InputMessageKind.Stopped); fixture.Expect(InputMessageKind.Complete);
            Check(!File.Exists(Path.Combine(root, "pill.log")) && fixture.Failures.IsEmpty, "Missing/unusable handle launched a pill or failed capture.");
        }
        using (var native = new CapturePill(Executable, Pid, reason => throw new InvalidOperationException("Invalid handle attempted host startup.")))
        { native.Begin(null); native.Begin(0); native.Begin(-1); native.Begin(long.MaxValue); }
        foreach (string mode in new[] { "missing", "crash", "stall", "default" })
        {
            Environment.SetEnvironmentVariable(ModeVariable, mode);
            File.Delete(Path.Combine(root, "pill.log"));
            using var fixture = new Fixture(root, host: mode == "missing" ? Path.Combine(root, "missing.exe") : null, enabled: mode != "default");
            fixture.Send(InputMessageKind.Start, handle: 1); fixture.Expect(InputMessageKind.Ready);
            if (mode == "stall")
            {
                Has(root, "start"); var watch = Stopwatch.StartNew();
                for (int i = 0; i < 10000; i++) fixture.Pill!.Level(0.5);
                Check(watch.ElapsedMilliseconds < 2000, "Optional host backpressure blocked capture progress.");
            }
            if (mode != "default") Wait(() => !fixture.Notices.IsEmpty, "Optional host loss had no content-free diagnostic.");
            fixture.Send(InputMessageKind.Stop); fixture.Expect(InputMessageKind.Stopped); fixture.Expect(InputMessageKind.Complete);
            Check(fixture.Failures.IsEmpty, "Optional host loss failed capture/transcription.");
            if (mode == "default") Check(!File.Exists(Path.Combine(root, "pill.log")), "Ungated capture launched a pill.");
        }
        Environment.SetEnvironmentVariable(ModeVariable, null);
    }

    private static void FailuresAndRetirement(string root)
    {
        foreach (bool device in new[] { false, true })
        {
            File.Delete(Path.Combine(root, "pill.log"));
            File.Delete(Path.Combine(root, "engine.pid"));
            using var fixture = new Fixture(root, mode: "empty", sourceError: device ? new IOException("synthetic capture failure") : null);
            fixture.Send(InputMessageKind.Start, handle: 1);
            if (!device) { fixture.Expect(InputMessageKind.Ready); fixture.Send(InputMessageKind.Stop); fixture.Expect(InputMessageKind.Stopped); }
            fixture.Expect(InputMessageKind.Failed); Has(root, "fail");
            Check(Lines(root).Any(line => line.EndsWith(device ? " DeviceLost" : " NoRecognizedText")) && !Lines(root).Any(line => line.StartsWith("complete ")),
                "Failed capture/transcription showed success or lost the mapped failure.");
        }
        File.Delete(Path.Combine(root, "pill.log"));
        File.Delete(Path.Combine(root, "engine.pid"));
        using (var fixture = new Fixture(root, "sleep"))
        {
            fixture.Send(InputMessageKind.Start, handle: 1); fixture.Expect(InputMessageKind.Ready);
            fixture.Send(InputMessageKind.Stop); fixture.Expect(InputMessageKind.Stopped);
            int engine = InputBackendRegressionTests.ReadPidMarker(Path.Combine(root, "engine.pid"));
            fixture.Send(InputMessageKind.Cancel); fixture.Expect(InputMessageKind.Cancelled); Has(root, "cancel");
            Wait(() => InputBackendRegressionTests.Exited(engine), "Cancel left the fake engine alive.");
            Check(!File.Exists(fixture.Recording!.WavePath), "Cancel left its WAV.");
        }
        File.Delete(Path.Combine(root, "engine.pid"));
        File.Delete(Path.Combine(root, "pill.log"));
        InputBackendRegressionTests.OwnerExit(root, pill: true); Has(root, "quit");
        Check(InputBackendRegressionTests.Exited(InputBackendRegressionTests.ReadPidMarker(Path.Combine(root, "pill.pid"))), "Owner exit left its pill alive.");
        Check(Directory.GetFiles(root, "vcv-record-*.wav").Length == 0, "Owner exit left its WAV.");
    }

    private static void StyleProtocol()
    {
        Guid session = Guid.NewGuid();
        foreach (string color in new[] { "#000000", "#FF8040", "#ffffff" })
        foreach (int transparency in new[] { 0, 30, 80 })
        {
            var message = new InputMessage(InputMessageKind.PillStyle, session, 0, Pid, null, pillStyle: new InputPillStyle(color, transparency));
            string line = InputControllerProtocol.Format(message);
            InputMessage parsed = InputControllerProtocol.Parse(line);
            Check(line.Length <= InputControllerProtocol.MaximumFrameBytes && line.Split('|').Length == 7 && parsed.Session == session && parsed.Peer == Pid &&
                parsed.Generation == 0 && parsed.PillStyle!.Color == color.ToUpperInvariant() && parsed.PillStyle.Transparency == transparency &&
                !parsed.WindowHandle.HasValue && !parsed.Level.HasValue && !parsed.AutoSend && !parsed.LivePreview && !parsed.ComputerAudio && parsed.RecordSeconds == 0,
                "Pill appearance lost bounded shape, colour/transparency or session isolation.");
        }
        string prefix = "1|PillStyle|" + session.ToString("N") + "|0|" + Pid;
        foreach (string suffix in new[] { "", "|#FF8040", "|#FF8040|-1", "|#FF8040|81", "|#FF8040|030", "|#FF8040|+30", "|#FF8040|30.0", "|#FF8040| 30",
            "|#FF8040|30|1", "|#FF8040|", "|#GG8040|30", "|#FFF|30", "|#FFFF8040|30", "|red|30", "|C:\\private|30" })
            Reject<InvalidDataException>(() => InputControllerProtocol.Parse(prefix + suffix), "Malformed appearance metadata was accepted.");
        Reject<ArgumentException>(() => new InputMessage(InputMessageKind.PillStyle, session, 1, Pid, null, pillStyle: new InputPillStyle("#FF8040", 30)), "Appearance used a capture generation.");
        Reject<ArgumentException>(() => new InputMessage(InputMessageKind.Start, session, 1, Pid, null, pillStyle: new InputPillStyle("#FF8040", 30)), "Appearance escaped its dedicated command.");
        Reject<ArgumentException>(() => new InputMessage(InputMessageKind.PillStyle, Guid.Empty, 0, Pid, null, pillStyle: new InputPillStyle("#FF8040", 30)), "Appearance had no bound session.");
        Reject<ArgumentException>(() => new InputMessage(InputMessageKind.PillStyle, session, 0, Pid, null), "Appearance had no validated payload.");
    }

    private static void StyleLifecycle(string root)
    {
        using (var fixture = new Fixture(root))
        {
            Check(fixture.Client.SupportsPillStyle, "Pill appearance capability was not negotiated.");
            fixture.Client.SendPillStyleAsync(new InputPillStyle("#FF8040", 30)).GetAwaiter().GetResult();
            fixture.Send(InputMessageKind.Start, handle: 1); fixture.Expect(InputMessageKind.Ready);
            Has(root, "style");
            Check(Lines(root)[0] == "style #FF8040 0.70", "Style sent before host launch was not applied before Start.");
            RecordingOperation recording = fixture.Recording!;
            fixture.Client.SendPillStyleAsync(new InputPillStyle("#0080FF", 80)).GetAwaiter().GetResult();
            Wait(() => Lines(root).Contains("style #0080FF 0.20"), "An active pill did not receive a live style update.");
            Check(ReferenceEquals(recording, fixture.Recording) && fixture.Messages.IsEmpty && fixture.Failures.IsEmpty, "Appearance restarted capture or emitted a lifecycle acknowledgement.");
            fixture.Client.SendPillStyleAsync(new InputPillStyle("#0080FF", 80)).GetAwaiter().GetResult();
            fixture.Send(InputMessageKind.Cancel); fixture.Expect(InputMessageKind.Cancelled); Has(root, "cancel");
            Check(Lines(root).Count(line => line == "style #0080FF 0.20") == 1, "Unchanged style was redundantly queued.");
        }
        Has(root, "quit");

        string replacement = Path.Combine(root, "replacement");
        Directory.CreateDirectory(replacement);
        using (var pill = new CapturePill(Executable, Pid, reason => throw new InvalidOperationException(reason), handle => handle == 1 || handle == 2, () => 1))
        {
            pill.SetStyle(new InputPillStyle("#112233", 0));
            pill.Prewarm();
            Wait(() => Lines(root).Contains("style #112233 1"), "Prewarmed host did not receive retained style.");
            Environment.SetEnvironmentVariable(LogVariable, Path.Combine(replacement, "pill.log"));
            pill.Begin(2); pill.Ready();
            Has(replacement, "ready");
            Check(Lines(replacement)[0] == "style #112233 1" && Lines(replacement)[1].StartsWith("start "), "Replacement host lost style or applied it after starting.");
        }
        Has(replacement, "quit");
    }

    internal static int RunStyles(string extension)
    {
        string root = Path.Combine(Path.GetTempPath(), "ips-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(root);
        string[] names = { LogVariable, ModeVariable, "VSCOPILOTCHATVOICE_FAKE_STYLE_FILE" };
        string?[] previous = names.Select(Environment.GetEnvironmentVariable).ToArray();
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        try
        {
            Environment.SetEnvironmentVariable(LogVariable, Path.Combine(root, "pill.log"));
            Environment.SetEnvironmentVariable(ModeVariable, null);
            Environment.SetEnvironmentVariable(names[2], Path.Combine(root, "styles.log"));
            File.WriteAllBytes(Path.Combine(root, "model.bin"), new byte[] { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 });
            StyleProtocol(); StyleLifecycle(root);
            assertions += InputCaptureWiringRegressionTests.AppearanceExtension(extension);
            Console.WriteLine("PASS: live scoped pill appearance, " + assertions + " assertions; actual DLL, real controller IPC and fake pill host/audio only");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally
        {
            AppDomain.CurrentDomain.AssemblyResolve -= resolve;
            for (int i = 0; i < names.Length; i++) Environment.SetEnvironmentVariable(names[i], previous[i]);
            Directory.Delete(root, true);
        }
    }

    internal static int Run(string extension)
    {
        string root = Path.Combine(Path.GetTempPath(), "ip-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(root);
        string[] names = { LogVariable, ModeVariable, "VSCOPILOTCHATVOICE_FAKE_ENGINE_PID_FILE", "VSCOPILOTCHATVOICE_FAKE_WINDOW_FILE" };
        string?[] previous = names.Select(Environment.GetEnvironmentVariable).ToArray();
        int reused = InputBackendRegressionTests.Assertions;
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        try
        {
            Environment.SetEnvironmentVariable(LogVariable, Path.Combine(root, "pill.log"));
            Environment.SetEnvironmentVariable(ModeVariable, null);
            Environment.SetEnvironmentVariable(names[3], Path.Combine(root, "window.pid"));
            File.WriteAllBytes(Path.Combine(root, "model.bin"), new byte[] { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 });
            Protocol(); Options(root); Presentation();
            assertions += InputCaptureWiringRegressionTests.MetadataExtension(extension);
            Lifecycle(root); Fallbacks(root);
            Environment.SetEnvironmentVariable(names[2], Path.Combine(root, "engine.pid"));
            FailuresAndRetirement(root);
            Console.WriteLine("PASS: external capture pill wiring, " + (assertions + InputBackendRegressionTests.Assertions - reused) + " assertions; fake host/PCM/engine only, no painting or delivery");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally
        {
            AppDomain.CurrentDomain.AssemblyResolve -= resolve;
            for (int i = 0; i < names.Length; i++) Environment.SetEnvironmentVariable(names[i], previous[i]);
            Directory.Delete(root, true);
        }
    }
}