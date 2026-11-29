using System;
using System.Diagnostics;
using System.IO;
using System.Speech.Synthesis;
using System.Speech.AudioFormat;
using System.Threading;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Transcription;

// Gated live transcription acceptance with a user-provided whisper.cpp engine and model (VSCOPILOTCHATVOICE_LIVE_ENGINE=1,
// VSCOPILOTCHATVOICE_ENGINE and VSCOPILOTCHATVOICE_MODEL naming existing files; nothing is searched for or downloaded).
// The audio is synthesized locally with System.Speech into a temporary 16 kHz mono WAV, so no microphone is used and the
// WAV is deleted afterwards. Transcript text is never printed.
internal static class TranscriptionLiveRegressionTests
{
    private const string Phrase = "Hello, this is a voice transcription test.";
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    private static int EngineProcesses(string executable)
    {
        string name = Path.GetFileNameWithoutExtension(executable);
        Process[] found = Process.GetProcessesByName(name);
        int count = found.Length;
        foreach (Process process in found) process.Dispose();
        return count;
    }

    internal static int Run()
    {
        string engine = Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_ENGINE") ?? string.Empty;
        string model = Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_MODEL") ?? string.Empty;
        if (!string.Equals(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_LIVE_ENGINE"), "1", StringComparison.Ordinal))
        {
            Console.Error.WriteLine("FAIL: the live transcription probe requires VSCOPILOTCHATVOICE_LIVE_ENGINE=1 and explicit user approval.");
            return 1;
        }
        string directory = Path.Combine(Path.GetTempPath(), "vscvoice-live-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            string wav = Path.Combine(directory, "phrase.wav");
            using (SpeechSynthesizer synthesizer = new SpeechSynthesizer())
            {
                synthesizer.SetOutputToWaveFile(wav, new SpeechAudioFormatInfo(16000, AudioBitsPerSample.Sixteen, AudioChannel.Mono));
                synthesizer.Speak(Phrase);
            }
            Check(File.Exists(wav) && new FileInfo(wav).Length > 16000, "The synthesized WAV exists");

            EngineConfiguration configuration = new EngineConfiguration(engine, model, "en");
            EngineValidation validation = EngineValidator.Validate(configuration);
            Check(validation.IsOk, "The engine and model validate: " + validation.Status);
            int before = EngineProcesses(engine);

            TranscriptionResult success = new TranscriptionRunner(configuration, TimeSpan.FromMinutes(2)).Run(wav, CancellationToken.None);
            Check(success.Status == TranscriptionStatus.Succeeded, "Success: " + success.Status + " " + success.Detail);
            Check(success.Text.IndexOf("hello", StringComparison.OrdinalIgnoreCase) >= 0 || success.Text.IndexOf("transcription", StringComparison.OrdinalIgnoreCase) >= 0,
                "The transcript recognizes the synthesized phrase");

            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.CancelAfter(60);
                TranscriptionResult cancelled = new TranscriptionRunner(configuration, TimeSpan.FromMinutes(2)).Run(wav, source.Token);
                Check(cancelled.Status == TranscriptionStatus.Cancelled && cancelled.Text.Length == 0, "Cancel mid-transcription: " + cancelled.Status);
            }
            TranscriptionResult timedOut = new TranscriptionRunner(configuration, TimeSpan.FromMilliseconds(60)).Run(wav, CancellationToken.None);
            Check(timedOut.Status == TranscriptionStatus.TimedOut && timedOut.Text.Length == 0, "Timeout: " + timedOut.Status);

            TranscriptionResult missing = new TranscriptionRunner(new EngineConfiguration(engine, Path.Combine(directory, "ggml-missing.bin"), "en"), TimeSpan.FromSeconds(10)).Run(wav, CancellationToken.None);
            Check(missing.Status == TranscriptionStatus.InvalidRequest && missing.Detail.Contains("ModelMissing"), "Missing model is refused, not run: " + missing.Status);

            string notModel = Path.Combine(directory, "ggml-notamodel.bin");
            File.WriteAllText(notModel, "not a ggml model");
            TranscriptionResult invalid = new TranscriptionRunner(new EngineConfiguration(engine, notModel, "en"), TimeSpan.FromSeconds(10)).Run(wav, CancellationToken.None);
            Check(invalid.Status == TranscriptionStatus.InvalidRequest && invalid.Detail.Contains("ModelInvalid"), "Invalid model is refused: " + invalid.Status);

            Thread.Sleep(500);
            Check(EngineProcesses(engine) == before, "No engine process is left behind after cancel and timeout");
            Console.WriteLine("PASS: live transcription, " + assertions + " assertions; real engine and model, synthesized audio, no microphone; transcript length " + success.Text.Length + ", text not printed");
            return 0;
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
    }
}
