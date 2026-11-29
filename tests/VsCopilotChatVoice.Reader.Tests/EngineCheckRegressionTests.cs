using System;
using System.IO;
using System.Linq;
using System.Reflection;
using VsCopilotChatVoice.Transcription;

// "Test dictation" in Settings: the silent audio, the plain-sentence results, and real runs against the test program acting as a fake
// engine (no real engine, model, microphone or Visual Studio).
internal static class EngineCheckRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    internal static int Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "vcv-enginecheck-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            Audio();
            Messages();
            RealRuns(root);
            Console.WriteLine("PASS: engine check, " + assertions + " assertions; fake engine only, no microphone or real model.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
        finally { try { Directory.Delete(root, true); } catch (Exception) { } }
    }

    private static void Audio()
    {
        byte[] wav = TranscriptionEngineCheck.SilentWav(1);
        Check(wav.Length == 44 + 32000, "One second of 16 kHz 16-bit mono audio is 44 + 32000 bytes.");
        Check(System.Text.Encoding.ASCII.GetString(wav, 0, 4) == "RIFF" && System.Text.Encoding.ASCII.GetString(wav, 8, 4) == "WAVE" &&
            System.Text.Encoding.ASCII.GetString(wav, 36, 4) == "data", "The WAV header is wrong.");
        Check(BitConverter.ToInt32(wav, 4) == wav.Length - 8 && BitConverter.ToInt32(wav, 40) == 32000 && BitConverter.ToInt32(wav, 24) == 16000 &&
            BitConverter.ToInt16(wav, 22) == 1 && BitConverter.ToInt16(wav, 34) == 16, "The WAV sizes or format fields are wrong.");
        Check(wav.Skip(44).All(b => b == 0), "The audio is not silent.");
        Check(TranscriptionEngineCheck.SilentWav(3).Length == 44 + 96000, "Three seconds are the wrong size.");
        bool refused = false;
        try { TranscriptionEngineCheck.SilentWav(0); } catch (ArgumentOutOfRangeException) { refused = true; }
        Check(refused, "Zero seconds of audio were allowed.");
    }

    private static void Messages()
    {
        EngineCheckResult ok = TranscriptionEngineCheck.Describe(0, 1340);
        Check(ok.Passed && ok.Message == "Dictation test passed: the engine and model ran in 1.3 s.", "The pass message changed: " + ok.Message);
        EngineCheckResult dll = TranscriptionEngineCheck.Describe(TranscriptionEngineCheck.DllNotFoundExitCode, 80);
        Check(!dll.Passed && dll.Status == EngineCheckStatus.MissingLibrary && dll.Message.Contains(".dll") && dll.Message.Contains("own folder"), "A missing library was not explained.");
        EngineCheckResult failed = TranscriptionEngineCheck.Describe(3, 900);
        Check(failed.Status == EngineCheckStatus.Failed && failed.Message.Contains("code 3") && failed.Message.Contains("model"), "A failing exit code was not explained.");
        Check(!ok.Message.Contains("\\") && !failed.Message.Contains("\\") && !dll.Message.Contains("\\"), "A message contains a path.");

        EngineCheckResult none = TranscriptionEngineCheck.Run(null, null);
        Check(none.Status == EngineCheckStatus.NotReady && none.Message.StartsWith("Cannot test yet.") && none.Message.Contains("Settings"), "Nothing chosen was not reported as not ready.");
        Check(TranscriptionEngineCheck.Run("relative.exe", "ggml-x.bin").Status == EngineCheckStatus.NotReady, "An invalid choice was run.");
    }

    private static void RealRuns(string root)
    {
        string engine = Assembly.GetExecutingAssembly().Location;
        string model = Path.Combine(root, "ggml-test.bin");
        File.WriteAllBytes(model, new byte[] { 0x6c, 0x6d, 0x67, 0x67, 0, 0, 0, 0 });
        int before = Directory.GetDirectories(Path.GetTempPath(), "VsCopilotChatVoice-test-*").Length;

        EngineCheckResult pass = TranscriptionEngineCheck.Run(engine, model, 20, "--fake-engine whisper-short");
        Check(pass.Passed && pass.ExitCode == 0, "The fake engine did not pass on the silent audio: " + pass.Message);
        EngineCheckResult fail = TranscriptionEngineCheck.Run(engine, model, 20, "--fake-engine fail");
        Check(fail.Status == EngineCheckStatus.Failed && fail.ExitCode == 3 && fail.Message.Contains("code 3"), "A failing engine was not reported: " + fail.Message);
        EngineCheckResult noisy = TranscriptionEngineCheck.Run(engine, model, 20, "--fake-engine noisy");
        Check(noisy.Passed, "A very chatty engine stalled or failed the check: " + noisy.Message);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        EngineCheckResult slow = TranscriptionEngineCheck.Run(engine, model, 1, "--fake-engine sleep");
        Check(slow.Status == EngineCheckStatus.TimedOut && slow.Message.Contains("1 s") && clock.Elapsed < TimeSpan.FromSeconds(15), "A hanging engine was not stopped: " + slow.Message);
        Check(Directory.GetDirectories(Path.GetTempPath(), "VsCopilotChatVoice-test-*").Length == before, "The check left its temporary folder behind.");
    }
}
