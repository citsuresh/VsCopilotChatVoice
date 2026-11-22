using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Capture;

// Synthetic transcription probe: the test executable doubles as the engine ("--fake-engine <mode>"), so no real
// engine, model or microphone is involved and no model is downloaded.
internal static class TranscriptionRegressionTests
{
    private const string ChildPidEnvironment = "VSCOPILOTCHATVOICE_FAKE_ENGINE_CHILD_PID_FILE";
    private const string EnginePidEnvironment = "VSCOPILOTCHATVOICE_FAKE_ENGINE_PID_FILE";
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    private static string NewDirectory()
    {
        string path = Path.Combine(Path.GetTempPath(), "vscvoice-transcription-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static string WriteModel(string directory, string name, byte[] content)
    {
        string path = Path.Combine(directory, name);
        File.WriteAllBytes(path, content);
        return path;
    }

    private static readonly byte[] GoodModel = { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 };

    private static string WriteWav(string directory)
    {
        string path = Path.Combine(directory, "input.wav");
        File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4 });
        return path;
    }

    private static string Engine { get { return Assembly.GetExecutingAssembly().Location; } }

    private static EngineConfiguration Configuration(string directory, string mode, string language = "en")
    {
        string model = WriteModel(directory, "ggml-test.bin", GoodModel);
        return new EngineConfiguration(Engine, model, language) { LeadingArguments = "--fake-engine " + mode };
    }

    private static void Validation(string directory)
    {
        string model = WriteModel(directory, "ggml-ok.bin", GoodModel);
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, model, "en")).IsOk, "A valid engine, model and language are accepted");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, model, "auto")).IsOk, "The auto language is accepted");
        Check(EngineValidator.Validate(new EngineConfiguration(null, model, "en")).Status == EngineValidationStatus.EngineNotConfigured, "No engine path is refused");
        Check(EngineValidator.Validate(new EngineConfiguration("  ", model, "en")).Status == EngineValidationStatus.EngineNotConfigured, "A blank engine path is refused");
        Check(EngineValidator.Validate(new EngineConfiguration("whisper-cli.exe", model, "en")).Status == EngineValidationStatus.EngineInvalid, "A relative engine path is refused, not searched for");
        Check(EngineValidator.Validate(new EngineConfiguration(Path.Combine(directory, "missing.exe"), model, "en")).Status == EngineValidationStatus.EngineMissing, "A missing engine is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(model, model, "en")).Status == EngineValidationStatus.EngineInvalid, "A non-exe engine path is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine + "\"", model, "en")).Status == EngineValidationStatus.EngineInvalid, "A quoted engine path is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Path.Combine(directory, ".." , Path.GetFileName(directory), Path.GetFileName(Engine)), model, "en")).Status == EngineValidationStatus.EngineInvalid, "A non-normalized engine path is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, null, "en")).Status == EngineValidationStatus.ModelNotConfigured, "No model path is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, "ggml-base.bin", "en")).Status == EngineValidationStatus.ModelInvalid, "A relative model path is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, Path.Combine(directory, "ggml-none.bin"), "en")).Status == EngineValidationStatus.ModelMissing, "A missing model is refused with no fallback");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, WriteModel(directory, "ggml-empty.bin", new byte[0]), "en")).Status == EngineValidationStatus.ModelInvalid, "An empty model is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, WriteModel(directory, "ggml-short.bin", new byte[] { 0x6c, 0x6d }), "en")).Status == EngineValidationStatus.ModelInvalid, "A truncated model is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, WriteModel(directory, "ggml-text.bin", Encoding.ASCII.GetBytes("not a model")), "en")).Status == EngineValidationStatus.ModelInvalid, "A model without the ggml header is refused");
        Check(EngineValidator.Validate(new EngineConfiguration(Engine, directory, "en")).Status == EngineValidationStatus.ModelMissing, "A directory is not a model file");
        foreach (string language in new[] { null, "", "EN", "english", "e", "en-US", "en\" -x", "en\n" })
            Check(EngineValidator.Validate(new EngineConfiguration(Engine, model, language)).Status == EngineValidationStatus.LanguageInvalid, "Invalid language refused: " + language);

        string models = Path.Combine(directory, "models");
        Directory.CreateDirectory(models);
        WriteModel(models, "ggml-small.bin", GoodModel);
        WriteModel(models, "ggml-base.bin", GoodModel);
        WriteModel(models, "other.bin", GoodModel);
        Directory.CreateDirectory(Path.Combine(models, "nested"));
        WriteModel(Path.Combine(models, "nested"), "ggml-nested.bin", GoodModel);
        string[] listed = EngineValidator.EnumerateModels(models).Select(Path.GetFileName).ToArray();
        Check(listed.SequenceEqual(new[] { "ggml-base.bin", "ggml-small.bin" }), "Only ggml-*.bin in the given folder are listed, in name order");
        Check(EngineValidator.EnumerateModels(Path.Combine(directory, "nothing")).Count == 0, "A missing folder lists nothing");
        Check(EngineValidator.EnumerateModels("models").Count == 0, "A relative folder lists nothing and is not searched");
        Check(EngineValidator.EnumerateModels(null).Count == 0, "No folder lists nothing");
    }

    private static TranscriptionResult Run(EngineConfiguration configuration, string wav, TimeSpan? timeout = null, int maxOutput = 4096, CancellationToken cancel = default(CancellationToken))
    {
        return new TranscriptionRunner(configuration, timeout ?? TimeSpan.FromSeconds(20), maxOutput).Run(wav, cancel);
    }

    private static void Outcomes(string directory)
    {
        string wav = WriteWav(directory);

        TranscriptionResult ok = Run(Configuration(directory, "ok"), wav);
        Check(ok.Status == TranscriptionStatus.Succeeded && ok.Text == "hello transcription" && ok.ExitCode == 0 && ok.Detail.Length == 0, "A successful engine returns trimmed UTF-8 text");

        TranscriptionResult unicode = Run(Configuration(directory, "unicode"), wav);
        Check(unicode.Status == TranscriptionStatus.Succeeded && unicode.Text == "caf\u00e9 \u65e5\u672c", "UTF-8 output is decoded");

        TranscriptionResult arguments = Run(Configuration(directory, "arguments", "auto"), wav);
        Check(arguments.Status == TranscriptionStatus.Succeeded && arguments.Text == "args-ok", "The engine receives model, audio, language and flags exactly");

        TranscriptionResult empty = Run(Configuration(directory, "empty"), wav);
        Check(empty.Status == TranscriptionStatus.EmptyTranscript && empty.Text.Length == 0, "Exit 0 with only whitespace is not a successful transcript");

        TranscriptionResult failed = Run(Configuration(directory, "fail"), wav);
        Check(failed.Status == TranscriptionStatus.Failed && failed.ExitCode == 3 && failed.Text.Length == 0 && failed.Detail == "The engine exited with code 3.", "A non-zero exit is a failure with a fixed detail and no text");
                Check(!failed.Detail.Contains("spoken"), "Engine stderr is never copied into the detail");

        TranscriptionResult failedWithText = Run(Configuration(directory, "failtext"), wav);
        Check(failedWithText.Status == TranscriptionStatus.Failed && failedWithText.Text.Length == 0 && !failedWithText.Detail.Contains("partial words"), "Partial stdout from a failed run is never returned");

        TranscriptionResult noisy = Run(Configuration(directory, "noisy"), wav);
        Check(noisy.Status == TranscriptionStatus.Succeeded && noisy.Text == "after noise", "Heavy stderr cannot deadlock stdout draining");
        Check(noisy.Detail.Length == 0, "A successful run carries no detail");

        TranscriptionResult huge = Run(Configuration(directory, "huge"), wav, maxOutput: 1000);
        Check(huge.Status == TranscriptionStatus.OutputTooLarge && huge.Text.Length == 0, "Output above the cap is refused, not truncated");

        TranscriptionResult atLimit = Run(Configuration(directory, "exact"), wav, maxOutput: 100);
        Check(atLimit.Status == TranscriptionStatus.Succeeded && atLimit.Text.Length == 100, "Output exactly at the cap is accepted");
    }

    private static void Refusals(string directory)
    {
        string wav = WriteWav(directory);
        EngineConfiguration good = Configuration(directory, "ok");
        TranscriptionResult missingAudio = Run(good, Path.Combine(directory, "none.wav"));
        Check(missingAudio.Status == TranscriptionStatus.InvalidRequest, "A missing WAV is refused");
        Check(Run(good, "input.wav").Status == TranscriptionStatus.InvalidRequest, "A relative WAV path is refused");
        Check(Run(good, null).Status == TranscriptionStatus.InvalidRequest, "A null WAV path is refused");
        Check(Run(good, wav + "\"").Status == TranscriptionStatus.InvalidRequest, "A quoted WAV path is refused");
        string currentDrive = Path.GetPathRoot(directory).TrimEnd('\\');
        foreach (string odd in new[] { currentDrive + "input.wav", "\\input.wav", "\\\\localhost\\share\\input.wav", Path.Combine(directory, "..", Path.GetFileName(directory), "input.wav") })
            Check(Run(good, odd).Status == TranscriptionStatus.InvalidRequest, "A drive-relative, rooted, network or non-normalized WAV path is refused: " + odd);
        Check(Run(new EngineConfiguration("\\\\localhost\\share\\engine.exe", good.ModelPath, "en"), wav).Status == TranscriptionStatus.InvalidRequest, "A network engine path is refused");
        foreach (string leading in new[] { "\"x\"", "a\nb", "x\n", "-of out\\", "a;b", "a&b", null })
            Check(EngineValidator.Validate(new EngineConfiguration(Engine, good.ModelPath, "en") { LeadingArguments = leading }).Status == EngineValidationStatus.ArgumentsInvalid, "Unsafe leading arguments are refused: " + leading);
        Check(Run(new EngineConfiguration(Engine, Path.Combine(directory, "ggml-none.bin"), "en"), wav).Status == TranscriptionStatus.InvalidRequest, "A missing model is refused before any process starts");

        CancellationTokenSource cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        string marker = Path.Combine(directory, "started.txt");
        Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_FAKE_ENGINE_MARKER", marker);
        try
        {
            TranscriptionResult early = Run(Configuration(directory, "marker"), wav, cancel: cancelled.Token);
            Check(early.Status == TranscriptionStatus.Cancelled && !File.Exists(marker), "A request cancelled before start never starts the engine");
            TranscriptionResult normal = Run(Configuration(directory, "marker"), wav);
            Check(normal.Status == TranscriptionStatus.Succeeded && File.Exists(marker), "The marker engine does start when not cancelled");
        }
        finally { Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_FAKE_ENGINE_MARKER", null); }

        Check(Run(new EngineConfiguration(Engine, Configuration(directory, "ok").ModelPath, "en") { LeadingArguments = "--fake-engine bogus" }, wav).Status == TranscriptionStatus.Failed, "An engine that cannot run the request fails instead of succeeding");
        Reject(() => new TranscriptionRunner(null, TimeSpan.FromSeconds(1)), "A null configuration is rejected");
        Reject(() => new TranscriptionRunner(good, TimeSpan.Zero), "A zero timeout is rejected");
        Reject(() => new TranscriptionRunner(good, TimeSpan.FromSeconds(1), 0), "A zero output cap is rejected");
    }

    private static void Reject(Action action, string description)
    {
        try { action(); }
        catch (ArgumentException) { Check(true, description); return; }
        throw new InvalidOperationException(description);
    }

    private static void WaitExit(int pid, string description)
    {
        Check(SpinWait.SpinUntil(() => !IsRunning(pid), TimeSpan.FromSeconds(5)), description);
    }

    private static bool IsRunning(int pid)
    {
        try { using (Process process = Process.GetProcessById(pid)) return !process.HasExited; }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    private static int ReadChildPid(string file)
    {
        string text = string.Empty;
        Check(SpinWait.SpinUntil(() => TryRead(file, out text) && text.Length > 0, TimeSpan.FromSeconds(5)), "The engine reported its child process");
        return int.Parse(text);
    }

    private static bool TryRead(string file, out string text)
    {
        text = string.Empty;
        try { if (!File.Exists(file)) return false; text = File.ReadAllText(file).Trim(); return true; }
        catch (IOException) { return false; }
    }

    // A just-killed process or a scanner can hold a file briefly, so retry before giving up.
    private static void DeleteFile(string file)
    {
        Check(SpinWait.SpinUntil(() => { try { File.Delete(file); return true; } catch (IOException) { return false; } }, TimeSpan.FromSeconds(5)), "A pid file can be removed");
    }

    private static void StopAndContainment(string directory)
    {
        string wav = WriteWav(directory);
        string pidFile = Path.Combine(directory, "child.pid");
        string enginePidFile = Path.Combine(directory, "engine.pid");
        Environment.SetEnvironmentVariable(EnginePidEnvironment, enginePidFile);
        try { StopAndContainmentCore(directory, wav, pidFile, enginePidFile); }
        finally { Environment.SetEnvironmentVariable(EnginePidEnvironment, null); }
    }

    private static void StopAndContainmentCore(string directory, string wav, string pidFile, string enginePidFile)
    {
        Stopwatch clock = Stopwatch.StartNew();
        TranscriptionResult timedOut = Run(Configuration(directory, "sleep"), wav, TimeSpan.FromMilliseconds(4000));
        Check(timedOut.Status == TranscriptionStatus.TimedOut && timedOut.Text.Length == 0, "A slow engine times out with no text");
        Check(clock.Elapsed < TimeSpan.FromSeconds(10), "The timeout is enforced promptly");
        WaitExit(ReadChildPid(enginePidFile), "A timed-out engine process is ended");
        DeleteFile(enginePidFile);

        CancellationTokenSource source = new CancellationTokenSource();
        System.Threading.Tasks.Task<TranscriptionResult> running = System.Threading.Tasks.Task.Run(() => Run(Configuration(directory, "sleep"), wav, TimeSpan.FromSeconds(30), cancel: source.Token));
        int enginePid = ReadChildPid(enginePidFile);
        Check(IsRunning(enginePid), "The engine process is running before cancellation");
        clock.Restart();
        source.Cancel();
        Check(running.Wait(TimeSpan.FromSeconds(8)), "Cancellation returns promptly");
        Check(running.Result.Status == TranscriptionStatus.Cancelled && running.Result.Text.Length == 0, "Cancelling a running request yields no text");
        WaitExit(enginePid, "A cancelled engine process is ended");
        DeleteFile(enginePidFile);

        Environment.SetEnvironmentVariable(ChildPidEnvironment, pidFile);
        try
        {
            source = new CancellationTokenSource();
            running = System.Threading.Tasks.Task.Run(() => Run(Configuration(directory, "spawn"), wav, TimeSpan.FromSeconds(30), cancel: source.Token));
            int childPid = ReadChildPid(pidFile);
            enginePid = ReadChildPid(enginePidFile);
            Check(IsRunning(childPid) && IsRunning(enginePid), "The engine and its child process are running before cancellation");
            source.Cancel();
            Check(running.Wait(TimeSpan.FromSeconds(8)) && running.Result.Status == TranscriptionStatus.Cancelled, "Cancelling an engine with a child process completes");
            WaitExit(childPid, "Cancellation also ends the engine's child process");
            WaitExit(enginePid, "Cancellation ends the engine process");

            DeleteFile(pidFile);
            DeleteFile(enginePidFile);
            TranscriptionResult timedOutTree = Run(Configuration(directory, "spawn"), wav, TimeSpan.FromSeconds(4));
            Check(timedOutTree.Status == TranscriptionStatus.TimedOut, "A spawning engine times out");
            WaitExit(ReadChildPid(pidFile), "A timeout also ends the engine's child process");
            WaitExit(ReadChildPid(enginePidFile), "A timeout ends the engine process");

            DeleteFile(pidFile);
            DeleteFile(enginePidFile);
            TranscriptionResult leftover = Run(Configuration(directory, "leftover"), wav);
            Check(leftover.Status == TranscriptionStatus.Succeeded && leftover.Text == "left child", "An engine that finishes while its child still runs succeeds");
            WaitExit(ReadChildPid(pidFile), "A child left behind by a finished engine is ended with the request");
        }
        finally { Environment.SetEnvironmentVariable(ChildPidEnvironment, null); }
    }

    private static void Concurrency(string directory)
    {
        string wav = WriteWav(directory);
        TranscriptionResult[] results = new TranscriptionResult[4];
        EngineConfiguration shared = Configuration(directory, "ok");
        Thread[] threads = Enumerable.Range(0, results.Length).Select(index => new Thread(() => results[index] = Run(shared, wav))).ToArray();
        foreach (Thread thread in threads) thread.Start();
        foreach (Thread thread in threads) Check(thread.Join(TimeSpan.FromSeconds(20)), "Concurrent requests finish");
        Check(results.All(result => result != null && result.Status == TranscriptionStatus.Succeeded && result.Text == "hello transcription"), "Concurrent requests do not interfere with each other");
    }

    internal static int Run()
    {
        string directory = NewDirectory();
        string failure = null;
        try
        {
            Validation(directory);
            Outcomes(directory);
            Refusals(directory);
            StopAndContainment(directory);
            Concurrency(directory);
        }
        catch (Exception error) { failure = error.Message; }
        finally { try { Directory.Delete(directory, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
        if (failure != null) { Console.Error.WriteLine("FAIL: " + failure); return 1; }
        Console.WriteLine("PASS: synthetic transcription, " + assertions + " assertions; no engine, model or microphone used");
        return 0;
    }

    // The fake engine. Arguments: --fake-engine <mode> -m <model> -f <wav> -l <language> -nt -np
    internal static int FakeEngine(string[] args)
    {
        string mode = args.Length > 1 ? args[1] : string.Empty;
        string pidFile = Environment.GetEnvironmentVariable(ChildPidEnvironment);
        Console.OutputEncoding = new UTF8Encoding(false);
        string enginePidFile = Environment.GetEnvironmentVariable(EnginePidEnvironment);
        if (!string.IsNullOrEmpty(enginePidFile) && mode != "sleep-child")
        {
            File.WriteAllText(enginePidFile + ".tmp", Process.GetCurrentProcess().Id.ToString());
            File.Move(enginePidFile + ".tmp", enginePidFile);
        }
        switch (mode)
        {
            case "delay-ok": Thread.Sleep(6500); Console.Out.WriteLine("synthetic delayed result"); return 0;
            case "ok": Console.Out.WriteLine("  hello transcription  "); return 0;
            case "unicode": Console.Out.WriteLine("caf\u00e9 \u65e5\u672c"); return 0;
            case "arguments":
                string joined = string.Join("|", args.Skip(2).Select(a => Path.IsPathRooted(a) ? "path" : a));
                Console.Out.WriteLine(joined == "-m|path|-f|path|-l|auto|-nt|-np" ? "args-ok" : "args-bad " + joined);
                return 0;
            case "empty": Console.Out.WriteLine("   "); return 0;
            case "whisper-short":
                // Like whisper.cpp, refuses input shorter than one second (16 kHz, 16-bit mono, 44-byte header).
                int fileIndex = Array.IndexOf(args, "-f");
                if (fileIndex < 0 || fileIndex + 1 >= args.Length || new FileInfo(args[fileIndex + 1]).Length < 44 + 32000)
                { Console.Error.WriteLine("input is too short"); return 1; }
                Console.Out.WriteLine("long enough");
                return 0;
            case "fail": Console.Error.WriteLine("engine-error spoken words"); return 3;
            case "failtext": Console.Out.WriteLine("partial words"); Console.Error.WriteLine("failed"); return 4;
            case "noisy":
                string line = new string('e', 1023);
                for (int index = 0; index < 600; index++) Console.Error.WriteLine(line);
                Console.Out.WriteLine("after noise");
                return 0;
            case "huge": Console.Out.WriteLine(new string('x', 200000)); return 0;
            case "exact": Console.Out.Write(new string('y', 100)); return 0;
            case "marker":
                string marker = Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_FAKE_ENGINE_MARKER");
                if (!string.IsNullOrEmpty(marker)) File.WriteAllText(marker, "started");
                Console.Out.WriteLine("marker");
                return 0;
            case "sleep":
            case "sleep-child": Thread.Sleep(60000); return 0;
            case "spawn":
            case "leftover":
                Process child = Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, "--fake-engine sleep-child") { UseShellExecute = false, CreateNoWindow = true });
                File.WriteAllText(pidFile + ".tmp", child.Id.ToString());
                File.Move(pidFile + ".tmp", pidFile);
                if (mode == "leftover") { Console.Out.WriteLine("left child"); return 0; }
                Thread.Sleep(60000);
                return 0;
            default: return 9;
        }
    }
}
