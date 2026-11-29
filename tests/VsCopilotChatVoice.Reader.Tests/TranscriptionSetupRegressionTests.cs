using System;
using System.IO;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Transcription;

// The user-chosen Whisper engine and model: dictation is off until both are valid, and the controller reads the choice from the
// global settings file. Temp files only; no engine is run.
internal static class TranscriptionSetupRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    internal static int Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "vcv-transcription-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string engine = Path.Combine(root, "whisper-cli.exe"), model = Path.Combine(root, "ggml-base.en.bin"), notExe = Path.Combine(root, "whisper-cli.txt");
            File.WriteAllBytes(engine, new byte[] { 1, 2, 3 });
            File.WriteAllBytes(model, new byte[] { 0x6c, 0x6d, 0x67, 0x67, 0, 0, 0, 0 });
            File.WriteAllBytes(notExe, new byte[] { 1 });

            TranscriptionSetupState none = TranscriptionSetup.Evaluate(null, null);
            Check(!none.Ready && none.Status == TranscriptionSetupStatus.NotSelected && none.Message.Contains("Settings"), "Nothing chosen did not turn dictation off.");
            Check(TranscriptionSetup.Evaluate("  ", "").Status == TranscriptionSetupStatus.NotSelected, "Blank paths counted as chosen.");
            Check(TranscriptionSetup.Evaluate(null, model).Status == TranscriptionSetupStatus.EngineNotSelected, "A missing engine was not reported.");
            Check(TranscriptionSetup.Evaluate(engine, null).Status == TranscriptionSetupStatus.ModelNotSelected, "A missing model was not reported.");
            Check(TranscriptionSetup.Evaluate(engine, model).Ready, "A valid engine and model were not ready.");
            Check(TranscriptionSetup.Evaluate(notExe, model).Status == TranscriptionSetupStatus.EngineProblem, "A non-.exe engine was accepted.");
            Check(TranscriptionSetup.Evaluate(Path.Combine(root, "gone.exe"), model).Status == TranscriptionSetupStatus.EngineProblem, "A missing engine file was accepted.");
            Check(TranscriptionSetup.Evaluate(engine, Path.Combine(root, "ggml-gone.bin")).Status == TranscriptionSetupStatus.ModelProblem, "A missing model file was accepted.");
            string bad = Path.Combine(root, "ggml-bad.bin"); File.WriteAllBytes(bad, new byte[] { 9, 9, 9, 9, 9 });
            Check(TranscriptionSetup.Evaluate(engine, bad).Status == TranscriptionSetupStatus.ModelProblem, "A file that is not a ggml model was accepted.");
            Check(TranscriptionSetup.Evaluate("whisper-cli.exe", model).Status == TranscriptionSetupStatus.EngineProblem, "A relative engine path was accepted.");
            Check(TranscriptionSetup.Evaluate(engine, @"\server\share\ggml-base.en.bin").Status == TranscriptionSetupStatus.ModelProblem, "A network model path was accepted.");

            // Reading the choice from the global settings file.
            string settings = Path.Combine(root, "settings");
            Directory.CreateDirectory(settings);
            string e, m;
            TranscriptionSetup.ReadGlobalSelection(settings, out e, out m);
            Check(e.Length == 0 && m.Length == 0, "A missing settings file produced a selection.");
            File.WriteAllText(Path.Combine(settings, "global.xml"), "<voiceSettings transcriptionEngine=\"" + engine + "\" transcriptionModel=\"" + model + "\" />");
            TranscriptionSetup.ReadGlobalSelection(settings, out e, out m);
            Check(e == engine && m == model, "The saved selection was not read back.");
            File.WriteAllText(Path.Combine(settings, "global.xml"), "<voiceSettings speaker=\"true\" />");
            TranscriptionSetup.ReadGlobalSelection(settings, out e, out m);
            Check(e.Length == 0 && m.Length == 0, "A file without a selection produced one.");
            File.WriteAllText(Path.Combine(settings, "global.xml"), "<voiceSettings transcriptionEngine=");
            TranscriptionSetup.ReadGlobalSelection(settings, out e, out m);
            Check(e.Length == 0 && m.Length == 0, "A malformed settings file produced a selection.");

            // The faster-transcription choice is read with the engine and model; unset or invalid values mean off and 3 seconds.
            // The shorter audio window for short recordings is on unless the settings file switches it off (there is no Settings entry for it).
            File.WriteAllText(Path.Combine(settings, "global.xml"), "<voiceSettings />");
            TranscriptionSetup.ReadGlobalSelection(settings, out e, out m, out bool fast);
            Check(fast, "The shorter audio window was not on by default.");
            File.WriteAllText(Path.Combine(settings, "global.xml"), "<voiceSettings fastTranscription=\"false\" fastMargin=\"6\" />");
            TranscriptionSetup.ReadGlobalSelection(settings, out e, out m, out fast);
            Check(!fast, "fastTranscription=false did not switch the shorter audio window off (an old fastMargin value must be ignored).");
            File.WriteAllText(Path.Combine(settings, "global.xml"), "<voiceSettings fastTranscription=\"true\" />");
            TranscriptionSetup.ReadGlobalSelection(settings, out e, out m, out fast);
            Check(fast, "fastTranscription=true did not keep the shorter audio window on.");
            TranscriptionSetup.ReadGlobalSelection(Path.Combine(settings, "missing"), out e, out m, out fast);
            Check(fast && e.Length == 0 && m.Length == 0, "A missing settings file changed the default.");
            Check(TranscriptionSetup.FastWindowMarginSeconds == 3, "The fixed window margin changed.");

            Check(TranscriptionSetup.SettingsRoot(settings) == settings, "An explicit settings root was ignored.");
            Check(Path.IsPathRooted(TranscriptionSetup.SettingsRoot("relative")), "A relative settings root was used.");
            Console.WriteLine("PASS: " + assertions + " transcription setup assertions; temp files only, no engine run.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Transcription setup regression failed: " + error.Message);
            return 1;
        }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
}
