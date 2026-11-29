#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace VsCopilotChatVoice.Transcription
{
    internal enum EngineCheckStatus { Passed, NotReady, DidNotStart, MissingLibrary, Failed, TimedOut }

    internal sealed class EngineCheckResult
    {
        internal EngineCheckResult(EngineCheckStatus status, string message, long milliseconds, int exitCode)
        {
            Status = status; Message = message; Milliseconds = milliseconds; ExitCode = exitCode;
        }

        internal EngineCheckStatus Status { get; }
        internal string Message { get; }
        internal long Milliseconds { get; }
        internal int ExitCode { get; }
        internal bool Passed => Status == EngineCheckStatus.Passed;
    }

    // "Test dictation" in Settings: runs the user's chosen engine and model once on one second of silence and says in a plain sentence whether
    // it works, so a wrong pair (a model the engine cannot read, an engine missing its libraries) shows up when it is chosen and not at the
    // first recording. Silence is used so no recording, microphone or text is involved; the output is never read or kept. The engine is the
    // same program the controller runs, started the same way (no shell, no window), stopped if it takes too long.
    internal static class TranscriptionEngineCheck
    {
        internal const int TimeoutSeconds = 30;
        internal const int SampleRate = 16000;
        // The Windows code for "a required DLL was not found" (0xC0000135).
        internal const int DllNotFoundExitCode = unchecked((int)0xC0000135);

        // 16 kHz, 16-bit, mono PCM: the format the engine reads for dictation.
        internal static byte[] SilentWav(int seconds)
        {
            if (seconds < 1 || seconds > 10) throw new ArgumentOutOfRangeException(nameof(seconds));
            int dataBytes = SampleRate * 2 * seconds;
            using (var stream = new MemoryStream(44 + dataBytes))
            using (var writer = new BinaryWriter(stream, Encoding.ASCII))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + dataBytes); writer.Write(Encoding.ASCII.GetBytes("WAVE"));
                writer.Write(Encoding.ASCII.GetBytes("fmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                writer.Write(SampleRate); writer.Write(SampleRate * 2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(dataBytes);
                writer.Write(new byte[dataBytes]);
                writer.Flush();
                return stream.ToArray();
            }
        }

        internal static EngineCheckResult Describe(int exitCode, long milliseconds)
        {
            string seconds = (milliseconds / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            if (exitCode == 0)
                return new EngineCheckResult(EngineCheckStatus.Passed, "Dictation test passed: the engine and model ran in " + seconds + " s.", milliseconds, exitCode);
            if (exitCode == DllNotFoundExitCode)
                return new EngineCheckResult(EngineCheckStatus.MissingLibrary,
                    "Dictation test failed: the engine could not load a library it needs. Keep whisper-cli.exe in its own folder together with the .dll files from the same download.",
                    milliseconds, exitCode);
            return new EngineCheckResult(EngineCheckStatus.Failed,
                "Dictation test failed: the engine stopped with code " + exitCode + ". Check that the model file is complete and suits this engine version (a ggml-*.bin file from whisper.cpp).",
                milliseconds, exitCode);
        }

        // Runs the check. Never throws for an engine problem; the result says what happened. Call from a background thread.
        // leadingArguments: the engine extra arguments (the default is what dictation uses); tests pass a fake engine mode instead.
        internal static EngineCheckResult Run(string? engine, string? model, int timeoutSeconds = TimeoutSeconds, string leadingArguments = TranscriptionSetup.DefaultLeadingArguments)
        {
            TranscriptionSetupState setup = TranscriptionSetup.Evaluate(engine, model);
            if (!setup.Ready) return new EngineCheckResult(EngineCheckStatus.NotReady, setup.Message.Replace("Dictation is off. ", "Cannot test yet. "), 0, -1);
            string folder = Path.Combine(Path.GetTempPath(), "VsCopilotChatVoice-test-" + Guid.NewGuid().ToString("N"));
            string wav = Path.Combine(folder, "silence.wav");
            Process? process = null;
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(wav, SilentWav(1));
                string arguments = leadingArguments + " -m \"" + model + "\" -f \"" + wav + "\" -l " + TranscriptionSetup.DefaultLanguage + " -nt -np";
                var start = new ProcessStartInfo(engine!, arguments)
                {
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(engine!) ?? folder
                };
                var clock = Stopwatch.StartNew();
                process = Process.Start(start);
                if (process == null) return new EngineCheckResult(EngineCheckStatus.DidNotStart, "Dictation test failed: Windows did not start the engine.", 0, -1);
                // The output is read and thrown away so a full pipe can never stall the engine.
                Task drainOut = Task.Run(() => { try { process.StandardOutput.ReadToEnd(); } catch (Exception) { /* the process was stopped */ } });
                Task drainErr = Task.Run(() => { try { process.StandardError.ReadToEnd(); } catch (Exception) { /* the process was stopped */ } });
                if (!process.WaitForExit(timeoutSeconds * 1000))
                {
                    try { process.Kill(); } catch (Exception) { /* it ended on its own */ }
                    return new EngineCheckResult(EngineCheckStatus.TimedOut,
                        "Dictation test failed: the engine did not finish within " + timeoutSeconds + " s and was stopped. A very large model or a blocked engine can do this.",
                        clock.ElapsedMilliseconds, -1);
                }
                process.WaitForExit();
                Task.WaitAll(new[] { drainOut, drainErr }, 2000);
                return Describe(process.ExitCode, clock.ElapsedMilliseconds);
            }
            catch (Win32Exception)
            {
                return new EngineCheckResult(EngineCheckStatus.DidNotStart,
                    "Dictation test failed: Windows could not start the engine. Choose whisper-cli.exe again, and check that it is not blocked or removed by security software.", 0, -1);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is InvalidOperationException)
            {
                return new EngineCheckResult(EngineCheckStatus.DidNotStart, "Dictation test failed: the test could not be set up (" + error.GetType().Name + ").", 0, -1);
            }
            finally
            {
                if (process != null) process.Dispose();
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); } catch (Exception) { /* a temp file left behind is harmless */ }
            }
        }
    }
}
