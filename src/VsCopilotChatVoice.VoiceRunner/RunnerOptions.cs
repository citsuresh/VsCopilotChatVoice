#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace VsCopilotChatVoice.VoiceRunner
{
    internal enum RunnerMode { None, Check, Transcribe, Record }

    // The controller's command line. Nothing is guessed: the engine, model and audio paths must be given, absolute and
    // without quotes, and an unknown argument refuses the whole command line.
    internal sealed class RunnerOptions
    {
        internal const int DefaultTimeoutSeconds = 60;
        internal const int MaxTimeoutSeconds = 600;
        internal const int MaxRecordSeconds = 30;

        internal RunnerMode Mode { get; private set; }
        internal string EnginePath { get; private set; } = string.Empty;
        internal string ModelPath { get; private set; } = string.Empty;
        internal string Language { get; private set; } = "auto";
        internal string LeadingArguments { get; private set; } = string.Empty;
        internal int TimeoutSeconds { get; private set; } = DefaultTimeoutSeconds;
        internal string WavePath { get; private set; } = string.Empty;
        internal int RecordSeconds { get; private set; }
        internal string ChatWindow { get; private set; } = string.Empty;
        internal string Solution { get; private set; } = string.Empty;
        internal string HostPath { get; private set; } = string.Empty;
        internal bool NoPill { get; private set; }

        internal const string Usage =
            "VsCopilotChatVoice.VoiceRunner (--check | --transcribe <wav> | --record-seconds 1..30) --engine <whisper .exe> --model <ggml .bin>\r\n" +
            "    [--language auto|xx] [--leading-args \"<letters, digits, space . _ ->\"] [--timeout-seconds 1..600]\r\n" +
            "    (--chat-hwnd <hex hwnd of a devenv window> [--solution <.sln/.slnx>] [--host <PillHost .exe>] | --no-pill)\r\n" +
            "The engine and model are never searched for or downloaded. The pill shows only if VSCOPILOTCHATVOICE_PILL_UI is\r\n" +
            "set for the host, which this program does for the host it starts. --record-seconds uses the default microphone, so it\r\n" +
            "needs VSCOPILOTCHATVOICE_CAPTURE_HW=1; it records to a temporary file that is always deleted.";

        internal static bool TryParse(IReadOnlyList<string> args, out RunnerOptions options, out string error)
        {
            options = new RunnerOptions();
            error = string.Empty;
            bool engine = false, model = false;
            for (int index = 0; index < args.Count; index++)
            {
                string name = args[index];
                switch (name)
                {
                    case "--check":
                        if (options.Mode != RunnerMode.None) return Fail(out error, "Give only one of --check, --transcribe and --record-seconds.");
                        options.Mode = RunnerMode.Check;
                        break;
                    case "--no-pill":
                        options.NoPill = true;
                        break;
                    case "--transcribe":
                    case "--record-seconds":
                    case "--engine":
                    case "--model":
                    case "--language":
                    case "--leading-args":
                    case "--timeout-seconds":
                    case "--chat-hwnd":
                    case "--solution":
                    case "--host":
                        if (index + 1 >= args.Count) return Fail(out error, name + " needs a value.");
                        string value = args[++index];
                        if (!Apply(options, name, value, ref engine, ref model, out error)) return false;
                        break;
                    default:
                        return Fail(out error, "Unknown argument: " + Describe(name));
                }
            }

            if (options.Mode == RunnerMode.None) return Fail(out error, "Give --check, --transcribe <wav> or --record-seconds <n>.");
            if (!engine) return Fail(out error, "--engine is required.");
            if (!model) return Fail(out error, "--model is required.");
            if (options.NoPill)
            {
                if (options.ChatWindow.Length != 0 || options.Solution.Length != 0 || options.HostPath.Length != 0)
                    return Fail(out error, "--no-pill cannot be combined with --chat-hwnd, --solution or --host.");
            }
            else if (options.ChatWindow.Length == 0)
            {
                return Fail(out error, "Give --chat-hwnd <hex hwnd>, or --no-pill.");
            }

            return true;
        }

        private static bool Apply(RunnerOptions options, string name, string value, ref bool engine, ref bool model, out string error)
        {
            error = string.Empty;
            switch (name)
            {
                case "--transcribe":
                    if (options.Mode != RunnerMode.None) return Fail(out error, "Give only one of --check, --transcribe and --record-seconds.");
                    if (!IsPlainAbsolutePath(value)) return Fail(out error, "--transcribe needs an absolute local file path without quotes.");
                    options.Mode = RunnerMode.Transcribe;
                    options.WavePath = value;
                    return true;
                case "--record-seconds":
                    if (options.Mode != RunnerMode.None) return Fail(out error, "Give only one of --check, --transcribe and --record-seconds.");
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int record) || record < 1 || record > MaxRecordSeconds)
                        return Fail(out error, "--record-seconds must be a whole number from 1 to " + MaxRecordSeconds + ".");
                    options.Mode = RunnerMode.Record;
                    options.RecordSeconds = record;
                    return true;
                case "--engine":
                    if (!IsPlainAbsolutePath(value)) return Fail(out error, "--engine needs an absolute local file path without quotes.");
                    options.EnginePath = value;
                    engine = true;
                    return true;
                case "--model":
                    if (!IsPlainAbsolutePath(value)) return Fail(out error, "--model needs an absolute local file path without quotes.");
                    options.ModelPath = value;
                    model = true;
                    return true;
                case "--language":
                    options.Language = value;
                    return true;
                case "--leading-args":
                    options.LeadingArguments = value;
                    return true;
                case "--timeout-seconds":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) || seconds < 1 || seconds > MaxTimeoutSeconds)
                        return Fail(out error, "--timeout-seconds must be a whole number from 1 to " + MaxTimeoutSeconds + ".");
                    options.TimeoutSeconds = seconds;
                    return true;
                case "--chat-hwnd":
                    string digits = value.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? value.Substring(2) : value;
                    if (digits.Length == 0 || digits.Length > 16 || !long.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long handle) || handle <= 0)
                        return Fail(out error, "--chat-hwnd must be a positive hexadecimal window handle.");
                    options.ChatWindow = "0x" + handle.ToString("X", CultureInfo.InvariantCulture);
                    return true;
                case "--solution":
                    string extension = IsPlainAbsolutePath(value) ? Path.GetExtension(value) : string.Empty;
                    if (!string.Equals(extension, ".sln", StringComparison.OrdinalIgnoreCase) && !string.Equals(extension, ".slnx", StringComparison.OrdinalIgnoreCase))
                        return Fail(out error, "--solution needs an absolute path to a .sln or .slnx file.");
                    options.Solution = value;
                    return true;
                case "--host":
                    if (!IsPlainAbsolutePath(value) || !string.Equals(Path.GetExtension(value), ".exe", StringComparison.OrdinalIgnoreCase))
                        return Fail(out error, "--host needs an absolute path to an .exe file.");
                    options.HostPath = value;
                    return true;
            }

            return Fail(out error, "Unknown argument: " + Describe(name));
        }

        // Rooted, no quotes or control characters, not a UNC or device path.
        internal static bool IsPlainAbsolutePath(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 1024 || value.IndexOf('"') >= 0) return false;
            foreach (char c in value) if (c < ' ') return false;
            if (value.StartsWith("\\\\", StringComparison.Ordinal)) return false;
            try
            {
                return Path.IsPathRooted(value) && Path.GetPathRoot(value)!.Length >= 3 && string.Equals(Path.GetFullPath(value), value, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static string Describe(string name) => name.Length <= 40 ? name : name.Substring(0, 40) + "...";

        private static bool Fail(out string error, string message)
        {
            error = message;
            return false;
        }
    }
}
