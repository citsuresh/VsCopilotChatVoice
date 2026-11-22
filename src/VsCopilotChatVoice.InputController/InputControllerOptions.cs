#nullable enable
using System;
using System.Globalization;
using System.Linq;
using VsCopilotChatVoice.VoiceRunner;

namespace VsCopilotChatVoice.InputController;

internal sealed class InputControllerOptions
{
    internal int Owner { get; private set; }
    internal RunnerOptions? Recording { get; private set; }
    internal const string HardwareGate = "VSCOPILOTCHATVOICE_CAPTURE_HW";
    internal const string Usage = "InputController --offline --owner-pid <pid>, or --capture --owner-pid <pid> --engine <absolute exe> --model <absolute model> [--language xx] [--leading-args value] [--timeout-seconds 1..600]. Capture requires explicit approval and VSCOPILOTCHATVOICE_CAPTURE_HW=1; maximum recording 30 seconds; no delivery.";

    internal static bool TryParse(string[] args, out InputControllerOptions? options)
    {
        options = null;
        if (args.Length < 3 || args[1] != "--owner-pid" ||
            !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out int owner) || owner <= 0) return false;
        if (args[0] == "--offline" && args.Length == 3) { options = new InputControllerOptions { Owner = owner }; return true; }
        if (args[0] != "--capture") return false;
        string[] configuration = new[] { "--record-seconds", "30", "--no-pill" }.Concat(args.Skip(3)).ToArray();
        if (!RunnerOptions.TryParse(configuration, out RunnerOptions recording, out _) || recording.Mode != RunnerMode.Record || !recording.NoPill) return false;
        options = new InputControllerOptions { Owner = owner, Recording = recording };
        return true;
    }

    internal bool HardwareAllowed(string? value) => Recording == null || string.Equals(value, "1", StringComparison.Ordinal);
}