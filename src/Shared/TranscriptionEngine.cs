using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace VsCopilotChatVoice.Transcription
{
    internal enum EngineValidationStatus
    {
        Ok,
        EngineNotConfigured,
        EngineInvalid,
        EngineMissing,
        ModelNotConfigured,
        ModelInvalid,
        ModelMissing,
        LanguageInvalid,
        ArgumentsInvalid
    }

    internal sealed class EngineValidation
    {
        internal EngineValidation(EngineValidationStatus status, string detail)
        {
            Status = status;
            Detail = detail;
        }

        internal EngineValidationStatus Status { get; }
        internal string Detail { get; }
        internal bool IsOk { get { return Status == EngineValidationStatus.Ok; } }
    }

    // A user-provided whisper.cpp style engine and model. Nothing is searched for, downloaded or bundled:
    // both paths must be absolute and name existing files, otherwise the request is refused with a reason.
    internal sealed class EngineConfiguration
    {
        internal EngineConfiguration(string executablePath, string modelPath, string language)
        {
            ExecutablePath = executablePath;
            ModelPath = modelPath;
            Language = language;
        }

        internal string ExecutablePath { get; }
        internal string ModelPath { get; }
        internal string Language { get; }

        // Arguments placed before the engine's own, for a wrapper or subcommand; never taken from user settings.
        // Restricted to letters, digits, spaces and . _ - so it cannot add quoting or redirect the engine's inputs.
        internal string LeadingArguments { get; set; } = string.Empty;

        // "Faster transcription": when above zero, the final pass limits the engine's audio window to the recording's length plus this many
        // seconds, for recordings up to FastMaximumSeconds. Zero = off (the engine's normal 30 second window).
        internal int FastMarginSeconds { get; set; }
        internal const int FastMaximumSeconds = 20;
    }

    internal static class EngineValidator
    {
        // whisper.cpp ggml model files start with the little-endian magic 0x67676d6c ("lmgg" on disk).
        private static readonly byte[] GgmlMagic = { 0x6c, 0x6d, 0x67, 0x67 };
        private static readonly Regex LanguagePattern = new Regex("^(auto|[a-z]{2,3})\\z", RegexOptions.CultureInvariant);
        private static readonly Regex LeadingArgumentsPattern = new Regex("^[A-Za-z0-9 ._-]*\\z", RegexOptions.CultureInvariant);

        internal static EngineValidation Validate(EngineConfiguration configuration)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            string? problem = CheckPath(configuration.ExecutablePath);
            if (problem == "unset") return Fail(EngineValidationStatus.EngineNotConfigured, "No engine executable path is configured.");
            if (problem != null) return Fail(EngineValidationStatus.EngineInvalid, "The engine path " + problem + ".");
            if (!string.Equals(Path.GetExtension(configuration.ExecutablePath), ".exe", StringComparison.OrdinalIgnoreCase))
                return Fail(EngineValidationStatus.EngineInvalid, "The engine path is not an .exe file.");
            if (!File.Exists(configuration.ExecutablePath)) return Fail(EngineValidationStatus.EngineMissing, "The engine executable does not exist.");

            problem = CheckPath(configuration.ModelPath);
            if (problem == "unset") return Fail(EngineValidationStatus.ModelNotConfigured, "No model path is configured.");
            if (problem != null) return Fail(EngineValidationStatus.ModelInvalid, "The model path " + problem + ".");
            if (!File.Exists(configuration.ModelPath)) return Fail(EngineValidationStatus.ModelMissing, "The model file does not exist.");
            string? modelProblem = CheckModelFile(configuration.ModelPath);
            if (modelProblem != null) return Fail(EngineValidationStatus.ModelInvalid, modelProblem);

            if (configuration.Language == null || !LanguagePattern.IsMatch(configuration.Language))
                return Fail(EngineValidationStatus.LanguageInvalid, "The language must be 'auto' or a two or three letter lower-case code.");
            if (configuration.LeadingArguments == null || !LeadingArgumentsPattern.IsMatch(configuration.LeadingArguments))
                return Fail(EngineValidationStatus.ArgumentsInvalid, "The leading arguments contain characters that are not allowed.");
            return new EngineValidation(EngineValidationStatus.Ok, string.Empty);
        }

        // Lists ggml-*.bin files in exactly the directory given; it never walks up or guesses a location.
        internal static IReadOnlyList<string> EnumerateModels(string modelsDirectory)
        {
            if (CheckPath(modelsDirectory) != null || !Directory.Exists(modelsDirectory)) return new string[0];
            string[] files = Directory.GetFiles(modelsDirectory, "ggml-*.bin", SearchOption.TopDirectoryOnly);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            return files;
        }

        private static EngineValidation Fail(EngineValidationStatus status, string detail)
        {
            return new EngineValidation(status, detail);
        }

        // Returns null when the text is a usable absolute path; "unset" when empty; otherwise a reason.
        internal static string? CheckPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return "unset";
            if (path.IndexOf('"') >= 0 || path.IndexOf('\0') >= 0) return "contains a quote or null character";
            if (path.StartsWith("\\\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal)) return "is a network or device path";
            try
            {
                if (!Path.IsPathRooted(path)) return "is not absolute";
                if (!string.Equals(Path.GetFullPath(path), path, StringComparison.OrdinalIgnoreCase)) return "is not a normalized absolute path";
            }
            catch (Exception error) when (error is ArgumentException || error is NotSupportedException || error is PathTooLongException)
            {
                return "is not a valid path";
            }
            return null;
        }

        private static string? CheckModelFile(string path)
        {
            try
            {
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] head = new byte[4];
                    int read = 0;
                    while (read < head.Length)
                    {
                        int count = stream.Read(head, read, head.Length - read);
                        if (count <= 0) break;
                        read += count;
                    }
                    if (read == 0) return "The model file is empty.";
                    if (read < head.Length || head[0] != GgmlMagic[0] || head[1] != GgmlMagic[1] || head[2] != GgmlMagic[2] || head[3] != GgmlMagic[3])
                        return "The model file is not a ggml model.";
                }
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                return "The model file could not be read.";
            }
            return null;
        }
    }
}
