#nullable enable
using System;
using System.IO;
using System.Xml;

namespace VsCopilotChatVoice.Transcription
{
    internal enum TranscriptionSetupStatus { Ready, NotSelected, EngineNotSelected, ModelNotSelected, EngineProblem, ModelProblem }

    // The result of checking the user's chosen Whisper engine and model. Dictation is available only when Status is Ready; Message is a
    // plain sentence for the Settings page, the Mic tooltip and the pill. Nothing here searches for, downloads or bundles a model.
    internal sealed class TranscriptionSetupState
    {
        internal TranscriptionSetupState(TranscriptionSetupStatus status, string message)
        {
            Status = status;
            Message = message;
        }

        internal TranscriptionSetupStatus Status { get; }
        internal string Message { get; }
        internal bool Ready => Status == TranscriptionSetupStatus.Ready;
    }

    internal static class TranscriptionSetup
    {
        // The engine's extra arguments and the language are not user settings (a leading-arguments value is restricted to a safe alphabet
        // and the default is what the project has used for its measurements); only the two files are chosen by the user.
        internal const string DefaultLeadingArguments = "-bs 8 -bo 8 -mc 0";
        internal const string DefaultLanguage = "en";
        internal const string EngineAttribute = "transcriptionEngine";
        internal const string ModelAttribute = "transcriptionModel";
        // "Faster transcription" limits the final pass's audio window to the recording's length plus this many seconds.
        internal const int FastWindowMarginSeconds = 3;
        internal const string SettingsRootVariable = "VSCOPILOTCHATVOICE_SETTINGS_ROOT";

        internal static TranscriptionSetupState Evaluate(string? engine, string? model)
        {
            bool noEngine = string.IsNullOrWhiteSpace(engine), noModel = string.IsNullOrWhiteSpace(model);
            if (noEngine && noModel)
                return new TranscriptionSetupState(TranscriptionSetupStatus.NotSelected,
                    "Dictation is off. Choose the Whisper engine (whisper-cli.exe) and a model (ggml-*.bin) in Settings.");
            if (noEngine) return new TranscriptionSetupState(TranscriptionSetupStatus.EngineNotSelected, "Dictation is off. Choose the Whisper engine (whisper-cli.exe) in Settings.");
            if (noModel) return new TranscriptionSetupState(TranscriptionSetupStatus.ModelNotSelected, "Dictation is off. Choose a Whisper model (ggml-*.bin) in Settings.");
            EngineValidation validation = EngineValidator.Validate(new EngineConfiguration(engine!, model!, DefaultLanguage) { LeadingArguments = DefaultLeadingArguments });
            switch (validation.Status)
            {
                case EngineValidationStatus.Ok: return new TranscriptionSetupState(TranscriptionSetupStatus.Ready, "Dictation is ready.");
                case EngineValidationStatus.EngineInvalid:
                case EngineValidationStatus.EngineMissing:
                    return new TranscriptionSetupState(TranscriptionSetupStatus.EngineProblem, "Dictation is off. " + validation.Detail + " Choose the Whisper engine again in Settings.");
                case EngineValidationStatus.ModelInvalid:
                case EngineValidationStatus.ModelMissing:
                    return new TranscriptionSetupState(TranscriptionSetupStatus.ModelProblem, "Dictation is off. " + validation.Detail + " Choose the model again in Settings.");
                default:
                    return new TranscriptionSetupState(TranscriptionSetupStatus.EngineProblem, "Dictation is off. " + validation.Detail);
            }
        }

        // Reads one true/false attribute from the global settings file (the controller reads these at the moment it needs them). Missing, unreadable
        // or malformed means the default.
        internal static bool ReadGlobalFlag(string settingsRoot, string attribute, bool defaultValue)
        {
            try
            {
                string path = Path.Combine(settingsRoot, "global.xml");
                if (!File.Exists(path)) return defaultValue;
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (XmlReader reader = XmlReader.Create(stream, settings))
                {
                    if (!reader.ReadToFollowing("voiceSettings")) return defaultValue;
                    string? text = reader.GetAttribute(attribute);
                    return text == null ? defaultValue : XmlConvert.ToBoolean(text);
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is XmlException || error is FormatException || error is OverflowException)
            {
                return defaultValue;
            }
        }

        // Where the settings are stored: the explicit root from the environment when one is set (isolated test runs), otherwise the
        // normal per-user folder, the same one the extension's settings store uses.
        internal static string SettingsRoot(string? environmentRoot = null)
        {
            string? configured = environmentRoot ?? Environment.GetEnvironmentVariable(SettingsRootVariable);
            if (!string.IsNullOrWhiteSpace(configured) && Path.IsPathRooted(configured)) return configured!;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VsCopilotChatVoice", "Settings");
        }

        // The controller reads the two chosen paths straight from the global settings file at every start, so a change in Settings takes
        // effect on the next recording without restarting anything. A missing, unreadable or malformed file simply means "not selected".
        internal static void ReadGlobalSelection(string settingsRoot, out string engine, out string model) =>
            ReadGlobalSelection(settingsRoot, out engine, out model, out _);

        // The same, plus whether the shorter audio window ("faster transcription") is used for short recordings. It is ON unless the settings file
        // says fastTranscription="false" (a quiet off switch; there is no Settings entry for it).
        internal static void ReadGlobalSelection(string settingsRoot, out string engine, out string model, out bool fast)
        {
            engine = string.Empty;
            model = string.Empty;
            fast = true;
            try
            {
                string path = Path.Combine(settingsRoot, "global.xml");
                if (!File.Exists(path)) return;
                var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (XmlReader reader = XmlReader.Create(stream, settings))
                {
                    if (!reader.ReadToFollowing("voiceSettings")) return;
                    engine = reader.GetAttribute(EngineAttribute) ?? string.Empty;
                    model = reader.GetAttribute(ModelAttribute) ?? string.Empty;
                    string? fastText = reader.GetAttribute("fastTranscription");
                    if (fastText != null) fast = XmlConvert.ToBoolean(fastText);
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is XmlException || error is FormatException || error is OverflowException)
            {
                engine = string.Empty;
                model = string.Empty;
                fast = true;
            }
        }
    }
}
