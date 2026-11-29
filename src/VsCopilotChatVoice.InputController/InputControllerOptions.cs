#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using VsCopilotChatVoice.VoiceRunner;
using VsCopilotChatVoice.Transcription;

namespace VsCopilotChatVoice.InputController;

internal sealed class InputControllerOptions
{
    internal int Owner { get; private set; }
    internal RunnerOptions? Recording { get; private set; }
    internal string? PillHost { get; private set; }
    // The engine and model are the user's Settings choice, read at every start (see TranscriptionSetup), instead of fixed command-line paths.
    internal bool SettingsDriven { get; private set; }
    private const string PlaceholderEngine = @"C:\settings-driven\whisper-cli.exe";
    private const string PlaceholderModel = @"C:\settings-driven\model.bin";
    internal const string HardwareGate = "VSCOPILOTCHATVOICE_CAPTURE_HW";
    internal const string Usage = "InputController --offline --owner-pid <pid>, or --capture --owner-pid <pid> (--use-settings | --engine <absolute exe> --model <absolute model>) [--language xx] [--leading-args value] [--timeout-seconds 1..600] [--pill-host <absolute exe>]. Capture requires explicit approval and VSCOPILOTCHATVOICE_CAPTURE_HW=1; maximum recording 30 seconds; optional geometry-only pill; no delivery.";

    internal static bool TryParse(string[] args, out InputControllerOptions? options)
    {
        options = null;
        if (args.Length < 3 || args[1] != "--owner-pid" ||
            !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out int owner) || owner <= 0) return false;
        if (args[0] == "--offline" && args.Length == 3) { options = new InputControllerOptions { Owner = owner }; return true; }
        if (args[0] != "--capture") return false;
        string? pillHost = null;
        bool settingsDriven = false;
        var configurationArgs = new List<string>();
        for (int i = 3; i < args.Length; i++)
        {
            if (args[i] == "--use-settings") { if (settingsDriven) return false; settingsDriven = true; continue; }
            if (args[i] != "--pill-host") { configurationArgs.Add(args[i]); continue; }
            if (pillHost != null || ++i >= args.Length || !RunnerOptions.IsPlainAbsolutePath(args[i]) ||
                !string.Equals(Path.GetExtension(args[i]), ".exe", StringComparison.OrdinalIgnoreCase)) return false;
            pillHost = args[i];
        }
        if (settingsDriven)
        {
            // Explicit paths and the Settings choice are mutually exclusive; the placeholders only satisfy the shared argument parser.
            if (configurationArgs.Contains("--engine") || configurationArgs.Contains("--model")) return false;
            configurationArgs.AddRange(new[] { "--engine", PlaceholderEngine, "--model", PlaceholderModel });
        }
        string[] configuration = new[] { "--record-seconds", "30", "--no-pill" }.Concat(configurationArgs).ToArray();
        if (!RunnerOptions.TryParse(configuration, out RunnerOptions recording, out _) || recording.Mode != RunnerMode.Record || !recording.NoPill) return false;
        options = new InputControllerOptions { Owner = owner, Recording = recording, PillHost = pillHost, SettingsDriven = settingsDriven };
        return true;
    }

    internal bool HardwareAllowed(string? value) => Recording == null || string.Equals(value, "1", StringComparison.Ordinal);
}