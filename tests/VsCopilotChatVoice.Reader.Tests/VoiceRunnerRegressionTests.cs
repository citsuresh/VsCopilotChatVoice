#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.VoiceRunner;
using VsCopilotChatVoice.Transcription;

// Exercises the voice controller's pure logic: command-line parsing, the mapping from engine and transcription outcomes
// to pill failures, and the pill host lines the bridge writes (each one must be accepted by the host's own parser and
// must replay to the expected pill state). The runner cases use the test exe as the engine ("--fake-engine"), so there is
// no microphone, painting, real engine, model or settings.
internal static class VoiceRunnerRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static readonly byte[] GoodModel = { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 };

    private static string Engine { get { return Assembly.GetExecutingAssembly().Location; } }

    private static bool Parse(string[] args, out RunnerOptions options, out string error) => RunnerOptions.TryParse(args, out options, out error);

    private static bool Refused(params string[] args) => !Parse(args, out _, out string error) && error.Length != 0;

    private static void Options()
    {
        Check(Parse(new[] { "--check", "--engine", @"C:\tools\whisper-cli.exe", "--model", @"C:\models\ggml-base.bin", "--chat-hwnd", "2b0cae" }, out RunnerOptions check, out _), "A check command line is accepted");
        Check(check.Mode == RunnerMode.Check && check.ChatWindow == "0x2B0CAE" && check.Language == "auto" && check.TimeoutSeconds == 60 && !check.NoPill, "Defaults and the normalized window handle are kept");
        Check(Parse(new[] { "--transcribe", @"C:\audio\in.wav", "--engine", @"C:\tools\w.exe", "--model", @"C:\m\ggml-a.bin", "--no-pill", "--language", "en", "--timeout-seconds", "5", "--leading-args", "--fake-engine ok" }, out RunnerOptions file, out _), "A file transcription without the pill is accepted");
        Check(file.Mode == RunnerMode.Transcribe && file.WavePath == @"C:\audio\in.wav" && file.NoPill && file.Language == "en" && file.TimeoutSeconds == 5 && file.LeadingArguments == "--fake-engine ok", "Every value is kept");
        Check(Parse(new[] { "--check", "--engine", @"C:\a.exe", "--model", @"C:\m.bin", "--chat-hwnd", "0X10", "--solution", @"C:\s\x.slnx", "--host", @"C:\h\PillHost.exe" }, out RunnerOptions hosted, out _) && hosted.ChatWindow == "0x10" && hosted.Solution == @"C:\s\x.slnx" && hosted.HostPath == @"C:\h\PillHost.exe", "A solution and host path are accepted with a window");

        string[] valid = { "--engine", @"C:\a.exe", "--model", @"C:\m.bin", "--no-pill" };
        Check(Refused(valid), "No mode is refused");
        Check(Refused(valid.Concat(new[] { "--check", "--transcribe", @"C:\a.wav" }).ToArray()), "Two modes are refused");
        Check(Refused(valid.Concat(new[] { "--transcribe", @"C:\a.wav", "--check" }).ToArray()), "Two modes are refused in either order");
        Check(Refused("--check", "--model", @"C:\m.bin", "--no-pill"), "A missing engine is refused");
        Check(Refused("--check", "--engine", @"C:\a.exe", "--no-pill"), "A missing model is refused");
        Check(Refused("--check", "--engine", "a.exe", "--model", @"C:\m.bin", "--no-pill"), "A relative engine path is refused");
        Check(Refused("--check", "--engine", @"C:\a.exe", "--model", "\"C:\\m.bin\"", "--no-pill"), "A quoted model path is refused");
        Check(Refused("--check", "--engine", @"\\server\share\a.exe", "--model", @"C:\m.bin", "--no-pill"), "A UNC engine path is refused");
        Check(Refused("--check", "--engine", @"C:\x\..\a.exe", "--model", @"C:\m.bin", "--no-pill"), "A path that is not normalized is refused");
        Check(Refused(valid.Concat(new[] { "--check", "--surprise" }).ToArray()), "An unknown argument is refused");
        Check(Refused(valid.Concat(new[] { "--check", "--language" }).ToArray()), "A missing value is refused");
        Check(Refused("--check", "--engine", @"C:\a.exe", "--model", @"C:\m.bin"), "Neither a window nor --no-pill is refused");
        Check(Refused(valid.Concat(new[] { "--check", "--chat-hwnd", "10" }).ToArray()), "--no-pill with a window is refused");
        Check(Refused(valid.Concat(new[] { "--check", "--host", @"C:\h.exe" }).ToArray()), "--no-pill with a host path is refused");
        foreach (string bad in new[] { "0", "zz", "-5", "", "0x", "12345678901234567" })
            Check(Refused("--check", "--engine", @"C:\a.exe", "--model", @"C:\m.bin", "--chat-hwnd", bad), "The window handle '" + bad + "' is refused");
        foreach (string bad in new[] { "0", "601", "1e2", "+5", "-1", "abc", "" })
            Check(Refused(valid.Concat(new[] { "--check", "--timeout-seconds", bad }).ToArray()), "The timeout '" + bad + "' is refused");
        Check(Refused("--check", "--engine", @"C:\a.exe", "--model", @"C:\m.bin", "--chat-hwnd", "10", "--solution", @"C:\s\x.txt"), "A solution that is not .sln or .slnx is refused");
        Check(Refused("--check", "--engine", @"C:\a.exe", "--model", @"C:\m.bin", "--chat-hwnd", "10", "--host", @"C:\h\PillHost.dll"), "A host that is not an .exe is refused");
        Check(Parse(valid.Concat(new[] { "--record-seconds", "5" }).ToArray(), out RunnerOptions record, out _) && record.Mode == RunnerMode.Record && record.RecordSeconds == 5 && record.WavePath.Length == 0, "A recording of 5 seconds is accepted without a file path");
        Check(Parse(valid.Concat(new[] { "--record-seconds", "30" }).ToArray(), out RunnerOptions longest, out _) && longest.RecordSeconds == 30, "The longest recording is 30 seconds");
        foreach (string bad in new[] { "0", "31", "1e1", "+5", "-1", "abc", "", "5.5", "0x5" })
            Check(Refused(valid.Concat(new[] { "--record-seconds", bad }).ToArray()), "The recording length '" + bad + "' is refused");
        Check(Refused(valid.Concat(new[] { "--record-seconds", "5", "--check" }).ToArray()), "Recording with --check is refused");
        Check(Refused(valid.Concat(new[] { "--check", "--record-seconds", "5" }).ToArray()), "--check followed by recording is refused");
        Check(Refused(valid.Concat(new[] { "--record-seconds", "5", "--transcribe", @"C:\a.wav" }).ToArray()), "Recording with --transcribe is refused");
        Check(Refused(valid.Concat(new[] { "--transcribe", @"C:\a.wav", "--record-seconds", "5" }).ToArray()), "--transcribe followed by recording is refused");
        Check(Refused(valid.Concat(new[] { "--record-seconds", "5", "--record-seconds", "6" }).ToArray()), "Two recordings are refused");
        Check(RunnerOptions.Usage.Contains("--no-pill") && RunnerOptions.Usage.Contains("never searched for or downloaded"), "The usage text states the no-search rule");
        Check(RunnerOptions.Usage.Contains("VSCOPILOTCHATVOICE_CAPTURE_HW=1") && RunnerOptions.Usage.Contains("always deleted"), "The usage text states the hardware gate and deletion");
    }

    private static void Mapping()
    {
        Check(PillRunnerBridge.FailureFor(EngineValidationStatus.ModelNotConfigured) == PillFailure.ModelMissing, "No model is a missing-model notice");
        Check(PillRunnerBridge.FailureFor(EngineValidationStatus.ModelMissing) == PillFailure.ModelMissing, "A missing model file is a missing-model notice");
        Check(PillRunnerBridge.FailureFor(EngineValidationStatus.ModelInvalid) == PillFailure.ModelInvalid, "An invalid model is an invalid-model notice");
        foreach (EngineValidationStatus status in new[] { EngineValidationStatus.EngineNotConfigured, EngineValidationStatus.EngineInvalid, EngineValidationStatus.EngineMissing, EngineValidationStatus.LanguageInvalid, EngineValidationStatus.ArgumentsInvalid })
            Check(PillRunnerBridge.FailureFor(status) == PillFailure.WorkerFailure, status + " is a transcription failure notice");
        foreach (EngineValidationStatus status in Enum.GetValues(typeof(EngineValidationStatus)))
            if (status != EngineValidationStatus.Ok) Check(PillRunnerBridge.FailureFor(status) != PillFailure.None, status + " always maps to a visible failure");

        Check(PillRunnerBridge.FailureFor(TranscriptionStatus.TimedOut) == PillFailure.Timeout, "A timeout maps to Timeout");
        Check(PillRunnerBridge.FailureFor(TranscriptionStatus.EmptyTranscript) == PillFailure.NoRecognizedText, "An empty transcript maps to NoRecognizedText");
        Check(PillRunnerBridge.FailureFor(TranscriptionStatus.OutputTooLarge) == PillFailure.OutputTooLarge, "Too much output maps to OutputTooLarge");
        Check(PillRunnerBridge.FailureFor(TranscriptionStatus.Failed) == PillFailure.WorkerFailure && PillRunnerBridge.FailureFor(TranscriptionStatus.InvalidRequest) == PillFailure.WorkerFailure, "Other failures map to WorkerFailure");
        Check(PillRunnerBridge.FailureFor(TranscriptionStatus.Succeeded) == PillFailure.None && PillRunnerBridge.FailureFor(TranscriptionStatus.Cancelled) == PillFailure.None, "Success and cancellation are not failures");
    }

    // The host's own parser must accept every line, and replaying them must give the pill state the host would show.
    private static PillHostCommand ParseLine(string line)
    {
        Check(PillHostProtocol.TryParse(line, out PillHostCommand command), "The host accepts: " + line);
        return command;
    }

    private static void Replay(PillModel model, string line, long now)
    {
        PillHostCommand c = ParseLine(line);
        switch (c.Kind)
        {
            case PillHostCommandKind.Start: model.Start(c.RequestId, c.Hint, now); break;
            case PillHostCommandKind.Ready: model.Ready(c.RequestId); break;
            case PillHostCommandKind.Transcribing: model.Transcribing(c.RequestId); break;
            case PillHostCommandKind.Committing: model.Committing(c.RequestId); break;
            case PillHostCommandKind.Complete: model.Complete(c.RequestId); break;
            case PillHostCommandKind.Cancel: model.Cancel(c.RequestId, now); break;
            case PillHostCommandKind.Fail: model.Fail(c.RequestId, c.Failure, now); break;
            case PillHostCommandKind.Clipboard: model.ClipboardCopied(c.RequestId, now); break;
            case PillHostCommandKind.Reject: model.Reject(c.Failure, now); break;
            case PillHostCommandKind.Level: break;
            default: Check(false, "Unexpected command " + c.Kind); break;
        }
    }

    private static PillModel ReplayAll(List<string> lines)
    {
        PillModel model = new PillModel();
        foreach (string line in lines) Replay(model, line, 1000);
        return model;
    }

    private static void Lines()
    {
        List<string> lines = new List<string>();
        PillRunnerBridge bridge = new PillRunnerBridge(lines.Add);
        Check(!bridge.Ready() && !bridge.Transcribing() && !bridge.Committing() && !bridge.Cancel() && !bridge.Complete() && !bridge.Clipboard() && !bridge.Level(0.5) && !bridge.Fail(PillFailure.Timeout), "Nothing is sent without a request");
        Check(lines.Count == 0 && bridge.ActiveRequest == Guid.Empty, "No line was written and no request is active");

        Guid id = bridge.Begin(PillHint.ReleaseToStop);
        Check(id != Guid.Empty && bridge.ActiveRequest == id, "Begin returns the active request id");
        Check(lines[0] == "start " + id.ToString("D") + " ReleaseToStop", "The start line carries the id and hint");
        Check(bridge.Begin(PillHint.None) == Guid.Empty && lines.Count == 1, "A second request is refused while one is active, without a line");
        Check(bridge.Ready() && bridge.Level(0.25) && bridge.Level(2) && bridge.Level(-1) && bridge.Level(double.NaN) && bridge.Level(0.123456), "Ready and level samples are sent");
        Check(lines[2] == "level 0.25" && lines[3] == "level 1" && lines[4] == "level 0" && lines[5] == "level 0" && lines[6] == "level 0.123", "Levels are clamped and formatted without a culture");
        Check(bridge.Transcribing() && bridge.Committing(), "Transcribing and committing are sent");
        PillModel mid = ReplayAll(lines);
        Check(mid.Current.State == PillState.Committing && mid.Current.RequestId == id, "The lines replay to the Committing state");
        Check(bridge.Complete() && bridge.ActiveRequest == Guid.Empty, "Complete ends the request");
        Check(!bridge.Complete() && !bridge.Cancel(), "A finished request cannot be ended again");
        Check(ReplayAll(lines).Current.State == PillState.Hidden, "Complete hides the pill");
        Check(lines.All(l => l.Length <= 128 && l.All(c => c < 127 && c >= ' ')), "Every line is short printable ASCII");

        // Each way of ending a request.
        lines.Clear();
        bridge.Begin(PillHint.None);
        Check(lines[0].StartsWith("start ") && lines[0].Split(' ').Length == 2, "No hint adds no hint word");
        Check(bridge.Cancel() && ReplayAll(lines).Current.State == PillState.Cancelled, "Cancel shows the cancelled notice");
        lines.Clear();
        bridge.Begin(PillHint.PressToStop);
        Check(bridge.Fail(PillFailure.DeviceLost) && ReplayAll(lines).Current.Failure == PillFailure.DeviceLost, "Fail shows the named failure");
        lines.Clear();
        bridge.Begin(PillHint.None);
        bridge.Ready(); bridge.Transcribing(); bridge.Committing();
        Check(bridge.Clipboard() && ReplayAll(lines).Current.State == PillState.ClipboardFallback, "Clipboard shows the fallback notice");
        bool thrown = false;
        try { bridge.Begin(PillHint.None); bridge.Fail(PillFailure.None); } catch (ArgumentOutOfRangeException) { thrown = true; }
        Check(thrown, "Fail(None) is refused");
        bridge.Cancel();

        // Engine rejection is a notice without a request.
        lines.Clear();
        Check(!bridge.RejectInvalidEngine(new EngineValidation(EngineValidationStatus.Ok, string.Empty)) && lines.Count == 0, "A valid engine writes nothing");
        Check(bridge.RejectInvalidEngine(new EngineValidation(EngineValidationStatus.ModelMissing, "x")) && lines.Count == 1 && lines[0] == "reject ModelMissing", "A missing model is rejected with its name");
        Check(ReplayAll(lines).Current.Failure == PillFailure.ModelMissing && bridge.ActiveRequest == Guid.Empty, "The rejection replays to the model notice and starts no request");
        foreach (EngineValidationStatus status in Enum.GetValues(typeof(EngineValidationStatus)))
        {
            if (status == EngineValidationStatus.Ok) continue;
            lines.Clear();
            Check(bridge.RejectInvalidEngine(new EngineValidation(status, "d")) && ParseLine(lines[0]).Kind == PillHostCommandKind.Reject, status + " is rejected with a line the host accepts");
        }

        // A lost host pipe stops further writes without throwing.
        int writes = 0;
        PillRunnerBridge lost = new PillRunnerBridge(line => { writes++; throw new IOException("pipe closed"); });
        Check(lost.Begin(PillHint.None) != Guid.Empty && lost.HostLost && writes == 1, "A failed write marks the host lost");
        Check(lost.Ready() && lost.Fail(PillFailure.Timeout) && writes == 1, "Nothing more is written once the host is lost");
    }

    private static string NewDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "vscvoice-runner-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static EngineConfiguration Configuration(string directory, string mode)
    {
        string model = Path.Combine(directory, "ggml-test.bin");
        File.WriteAllBytes(model, GoodModel);
        return new EngineConfiguration(Engine, model, "en") { LeadingArguments = "--fake-engine " + mode };
    }

    private static TranscriptionResult Transcribe(string directory, string mode, List<string> lines, TimeSpan? timeout = null, int maxOutput = 4096, CancellationToken cancel = default(CancellationToken))
    {
        string wav = Path.Combine(directory, "input.wav");
        File.WriteAllBytes(wav, new byte[] { 1, 2, 3, 4 });
        TranscriptionRunner runner = new TranscriptionRunner(Configuration(directory, mode), timeout ?? TimeSpan.FromSeconds(20), maxOutput);
        PillRunnerBridge bridge = new PillRunnerBridge(lines.Add);
        bridge.Begin(PillHint.None);
        bridge.Ready();
        TranscriptionResult result = bridge.Transcribe(runner.Run, wav, cancel);
        Check(result.Text.Length == 0 || result.Status == TranscriptionStatus.Succeeded, "Text is only set on success (" + mode + ")");
        Check(!lines.Any(l => l.IndexOf("hello", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("words", StringComparison.OrdinalIgnoreCase) >= 0), "No transcript text reaches the pill lines (" + mode + ")");
        return result;
    }

    private static void Runner(string directory)
    {
        List<string> lines = new List<string>();
        TranscriptionResult ok = Transcribe(directory, "ok", lines);
        Check(ok.Status == TranscriptionStatus.Succeeded && ok.Text == "hello transcription", "The fake engine transcribes");
        Check(lines.Count == 4 && lines[2].StartsWith("transcribing ") && lines[3].StartsWith("committing "), "Success sends transcribing then committing and leaves the request open");
        Check(ReplayAll(lines).Current.State == PillState.Committing, "Success replays to Committing");

        lines.Clear();
        Check(Transcribe(directory, "empty", lines).Status == TranscriptionStatus.EmptyTranscript && lines.Last().EndsWith(" NoRecognizedText"), "An empty transcript ends with NoRecognizedText");
        Check(ReplayAll(lines).Current.State == PillState.Error, "An empty transcript replays to an error notice");
        lines.Clear();
        Check(Transcribe(directory, "fail", lines).Status == TranscriptionStatus.Failed && lines.Last().EndsWith(" WorkerFailure"), "An engine failure ends with WorkerFailure");
        lines.Clear();
        Check(Transcribe(directory, "huge", lines, maxOutput: 1024).Status == TranscriptionStatus.OutputTooLarge && lines.Last().EndsWith(" OutputTooLarge"), "Too much output ends with OutputTooLarge");
        lines.Clear();
        Check(Transcribe(directory, "sleep", lines, timeout: TimeSpan.FromMilliseconds(800)).Status == TranscriptionStatus.TimedOut && lines.Last().EndsWith(" Timeout"), "A slow engine ends with Timeout");
        lines.Clear();
        using (CancellationTokenSource cancelled = new CancellationTokenSource())
        {
            cancelled.Cancel();
            Check(Transcribe(directory, "ok", lines, cancel: cancelled.Token).Status == TranscriptionStatus.Cancelled && lines.Last().StartsWith("cancel "), "A cancelled request ends with a cancel line");
            Check(ReplayAll(lines).Current.State == PillState.Cancelled, "Cancellation replays to the cancelled notice");
        }

        // A runner that throws is a failure notice, never an exception for the caller.
        lines.Clear();
        PillRunnerBridge bridge = new PillRunnerBridge(lines.Add);
        bridge.Begin(PillHint.None);
        TranscriptionResult thrown = bridge.Transcribe((path, token) => throw new InvalidOperationException("boom"), Path.Combine(directory, "input.wav"), CancellationToken.None);
        Check(thrown.Status == TranscriptionStatus.Failed && lines.Last().EndsWith(" WorkerFailure") && bridge.ActiveRequest == Guid.Empty, "A throwing runner becomes a WorkerFailure notice");
        Check(new PillRunnerBridge(lines.Add).Transcribe((p, t) => ok, "x", CancellationToken.None).Status == TranscriptionStatus.InvalidRequest, "Transcribing without a request is refused");

        // Validation: a missing or invalid model is refused before any request starts, never silently replaced.
        lines.Clear();
        PillRunnerBridge checker = new PillRunnerBridge(lines.Add);
        EngineConfiguration good = Configuration(directory, "ok");
        Check(!checker.RejectInvalidEngine(EngineValidator.Validate(good)) && lines.Count == 0, "A usable engine and model show nothing");
        EngineConfiguration missing = new EngineConfiguration(Engine, Path.Combine(directory, "none.bin"), "en");
        Check(checker.RejectInvalidEngine(EngineValidator.Validate(missing)) && lines[0] == "reject ModelMissing", "A missing model shows the missing-model notice");
        string junk = Path.Combine(directory, "ggml-junk.bin");
        File.WriteAllBytes(junk, new byte[] { 9, 9, 9, 9, 9 });
        lines.Clear();
        Check(checker.RejectInvalidEngine(EngineValidator.Validate(new EngineConfiguration(Engine, junk, "en"))) && lines[0] == "reject ModelInvalid", "A file that is not a ggml model shows the invalid-model notice");
        lines.Clear();
        Check(checker.RejectInvalidEngine(EngineValidator.Validate(new EngineConfiguration(Path.Combine(directory, "no.exe"), good.ModelPath, "en"))) && lines[0] == "reject WorkerFailure", "A missing engine shows the failure notice");
    }

    private static void Hygiene(string directory)
    {
        string sweep = Path.Combine(directory, "sweep");
        Directory.CreateDirectory(sweep);
        DateTime now = DateTime.UtcNow;
        string Name(char c) => "vcv-record-" + new string(c, 32) + ".wav";
        string old = Path.Combine(sweep, Name('a')), recent = Path.Combine(sweep, Name('b')), edge = Path.Combine(sweep, Name('c'));
        string notHex = Path.Combine(sweep, "vcv-record-" + new string('g', 32) + ".wav"), shortName = Path.Combine(sweep, "vcv-record-abc.wav");
        string other = Path.Combine(sweep, "other-" + new string('a', 32) + ".wav"), wrongExtension = Path.Combine(sweep, "vcv-record-" + new string('a', 32) + ".txt");
        foreach (string path in new[] { old, recent, edge, notHex, shortName, other, wrongExtension }) File.WriteAllBytes(path, new byte[] { 1 });
        File.SetLastWriteTimeUtc(old, now - TimeSpan.FromHours(3));
        File.SetLastWriteTimeUtc(recent, now - TimeSpan.FromMinutes(5));
        File.SetLastWriteTimeUtc(edge, now - RecordingHygiene.StaleAfter);
        foreach (string path in new[] { notHex, shortName, other, wrongExtension }) File.SetLastWriteTimeUtc(path, now - TimeSpan.FromHours(3));

        Check(RecordingHygiene.SweepStale(sweep, now, RecordingHygiene.StaleAfter) == 1, "Exactly one stale recording is swept");
        Check(!File.Exists(old), "The old recording is deleted");
        Check(File.Exists(recent), "A recent recording (maybe another controller's) is kept");
        Check(File.Exists(edge), "A recording exactly at the limit is kept");
        Check(File.Exists(notHex) && File.Exists(shortName) && File.Exists(other) && File.Exists(wrongExtension), "Files that do not match the recording name exactly are never touched, however old");
        Check(RecordingHygiene.SweepStale(sweep, now, RecordingHygiene.StaleAfter) == 0, "A second sweep finds nothing");
        Check(RecordingHygiene.SweepStale(Path.Combine(directory, "missing"), now, RecordingHygiene.StaleAfter) == 0, "A missing directory sweeps nothing and does not throw");
        Check(RecordingHygiene.SweepStale(sweep, now + TimeSpan.FromHours(2), RecordingHygiene.StaleAfter) == 2 && !File.Exists(recent) && !File.Exists(edge), "Later, the remaining recordings are stale and swept");
        string locked = Path.Combine(sweep, Name('d'));
        File.WriteAllBytes(locked, new byte[] { 1 });
        File.SetLastWriteTimeUtc(locked, now - TimeSpan.FromHours(3));
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check(RecordingHygiene.SweepStale(sweep, now, RecordingHygiene.StaleAfter) == 0 && File.Exists(locked), "A recording that cannot be deleted is left alone without an error");
        Check(RecordingHygiene.IsRecordingName(Name('0')) && RecordingHygiene.IsRecordingName(Name('f')) && !RecordingHygiene.IsRecordingName(Name('A')), "Recording names are lower-case hex only");
        Check(RecordingHygiene.IsDeviceFailure(new TimeoutException()) && RecordingHygiene.IsDeviceFailure(new IOException()) &&
            RecordingHygiene.IsDeviceFailure(new InvalidOperationException()) && RecordingHygiene.IsDeviceFailure(new ObjectDisposedException("x")), "Cleanup timeouts and the other expected failures are device failures");
        Check(!RecordingHygiene.IsDeviceFailure(new ArgumentException()) && !RecordingHygiene.IsDeviceFailure(new NullReferenceException()) && !RecordingHygiene.IsDeviceFailure(new OperationCanceledException()), "Programming errors and cancellation are not swallowed as device failures");
    }

    internal static int Run()
    {
        string directory = NewDirectory();
        try
        {
            Options();
            Mapping();
            Lines();
            Runner(directory);
            Hygiene(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        Console.WriteLine("PASS: synthetic voice controller, " + assertions + " assertions; no microphone, painting, real engine or settings used");
        return 0;
    }
}
