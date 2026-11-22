#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using VsCopilotChatVoice.VoiceRunner;

namespace VsCopilotChatVoice.InputController;

internal sealed class InputControllerOptions
{
    internal int Owner { get; private set; }
    internal RunnerOptions? Recording { get; private set; }
    internal string? PillHost { get; private set; }
    internal const string HardwareGate = "VSCOPILOTCHATVOICE_CAPTURE_HW";
    internal const string Usage = "InputController --offline --owner-pid <pid>, or --capture --owner-pid <pid> --engine <absolute exe> --model <absolute model> [--language xx] [--leading-args value] [--timeout-seconds 1..600] [--pill-host <absolute exe>]. Capture requires explicit approval and VSCOPILOTCHATVOICE_CAPTURE_HW=1; maximum recording 30 seconds; optional geometry-only pill; no delivery.";

    internal static bool TryParse(string[] args, out InputControllerOptions? options)
    {
        options = null;
        if (args.Length < 3 || args[1] != "--owner-pid" ||
            !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out int owner) || owner <= 0) return false;
        if (args[0] == "--offline" && args.Length == 3) { options = new InputControllerOptions { Owner = owner }; return true; }
        if (args[0] != "--capture") return false;
        string? pillHost = null;
        var configurationArgs = new List<string>();
        for (int i = 3; i < args.Length; i++)
        {
            if (args[i] != "--pill-host") { configurationArgs.Add(args[i]); continue; }
            if (pillHost != null || ++i >= args.Length || !RunnerOptions.IsPlainAbsolutePath(args[i]) ||
                !string.Equals(Path.GetExtension(args[i]), ".exe", StringComparison.OrdinalIgnoreCase)) return false;
            pillHost = args[i];
        }
        string[] configuration = new[] { "--record-seconds", "30", "--no-pill" }.Concat(configurationArgs).ToArray();
        if (!RunnerOptions.TryParse(configuration, out RunnerOptions recording, out _) || recording.Mode != RunnerMode.Record || !recording.NoPill) return false;
        options = new InputControllerOptions { Owner = owner, Recording = recording, PillHost = pillHost };
        return true;
    }

    internal bool HardwareAllowed(string? value) => Recording == null || string.Equals(value, "1", StringComparison.Ordinal);
}