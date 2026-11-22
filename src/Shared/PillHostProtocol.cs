#nullable enable
using System;

namespace VsCopilotChatVoice.Pill;

internal enum PillHostCommandKind
{
    Start, Ready, Transcribing, Committing, Complete, Cancel, Fail, Clipboard, Reject, Abandon, Refresh, Level, Style, Quit,
}

internal readonly struct PillHostCommand
{
    internal PillHostCommand(PillHostCommandKind kind, Guid requestId, PillHint hint, PillFailure failure, double level = 0,
        string? colorText = null, double opacity = PillAppearance.DefaultOpacity)
    {
        Kind = kind;
        RequestId = requestId;
        Hint = hint;
        Failure = failure;
        Level = level;
        ColorText = colorText;
        Opacity = opacity;
    }

    internal double Level { get; }
    // Style only: a validated "#RRGGBB"/"#AARRGGBB" colour, or null for the default colour, and an opacity of 0.2-1.
    internal string? ColorText { get; }
    internal double Opacity { get; }
    internal PillHostCommandKind Kind { get; }
    internal Guid RequestId { get; }
    internal PillHint Hint { get; }
    internal PillFailure Failure { get; }
}

// The line protocol the pill host reads from standard input (one command per line, ASCII, case-sensitive, single spaces):
//   start <guid> [None|ReleaseToStop|PressToStop]   ready <guid>   transcribing <guid>   committing <guid>   complete <guid>
//   cancel <guid>   fail <guid> <PillFailure>   clipboard <guid>   reject <PillFailure>   abandon   refresh   level <0..1>   quit
//   style <#RRGGBB|#AARRGGBB|default> <0.2..1|default>   (the pill look; values are validated here, never shown as text)
// Anything else is refused as a whole: no numeric enumeration values, no extra tokens, no long lines. Content never travels
// over it (only ids and enumeration names), so a malformed or hostile line cannot put text on the pill.
internal static class PillHostProtocol
{
    internal const int MaximumLineLength = 128;

    internal static bool TryParse(string? line, out PillHostCommand command)
    {
        command = default;
        if (line == null || line.Length == 0 || line.Length > MaximumLineLength) return false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (c < 0x20 || c > 0x7E) return false;
        }
        if (line[0] == ' ' || line[line.Length - 1] == ' ' || line.Contains("  ")) return false;

        string[] parts = line.Split(' ');
        switch (parts[0])
        {
            case "start":
                if (parts.Length < 2 || parts.Length > 3 || !TryGuid(parts[1], out Guid startId)) return false;
                PillHint hint = PillHint.None;
                if (parts.Length == 3 && !TryEnum(parts[2], out hint)) return false;
                command = new PillHostCommand(PillHostCommandKind.Start, startId, hint, PillFailure.None);
                return true;
            case "ready": return Simple(parts, PillHostCommandKind.Ready, out command);
            case "transcribing": return Simple(parts, PillHostCommandKind.Transcribing, out command);
            case "committing": return Simple(parts, PillHostCommandKind.Committing, out command);
            case "complete": return Simple(parts, PillHostCommandKind.Complete, out command);
            case "cancel": return Simple(parts, PillHostCommandKind.Cancel, out command);
            case "clipboard": return Simple(parts, PillHostCommandKind.Clipboard, out command);
            case "fail":
                if (parts.Length != 3 || !TryGuid(parts[1], out Guid failId) || !TryFailure(parts[2], out PillFailure failure)) return false;
                command = new PillHostCommand(PillHostCommandKind.Fail, failId, PillHint.None, failure);
                return true;
            case "reject":
                if (parts.Length != 2 || !TryFailure(parts[1], out PillFailure rejected)) return false;
                command = new PillHostCommand(PillHostCommandKind.Reject, Guid.Empty, PillHint.None, rejected);
                return true;
            case "level":
                if (parts.Length != 2 || !TryLevel(parts[1], out double level)) return false;
                command = new PillHostCommand(PillHostCommandKind.Level, Guid.Empty, PillHint.None, PillFailure.None, level);
                return true;
            case "style":
                if (parts.Length != 3 || !TryStyle(parts[1], parts[2], out string? colorText, out double opacity)) return false;
                command = new PillHostCommand(PillHostCommandKind.Style, Guid.Empty, PillHint.None, PillFailure.None, 0, colorText, opacity);
                return true;
            case "abandon": return NoArgument(parts, PillHostCommandKind.Abandon, out command);
            case "refresh": return NoArgument(parts, PillHostCommandKind.Refresh, out command);
            case "quit": return NoArgument(parts, PillHostCommandKind.Quit, out command);
            default: return false;
        }
    }

    // Applies one command to the controller. Returns false for Quit; true otherwise (also when the controller refused it,
    // for example a stale request id, which the model already ignores).
    // A level command only stores the latest value through setLevel; the controller's poller reads it on its 50 ms cadence.
    internal static bool Dispatch(PillHostController controller, PillHostCommand command, long now, Action<double>? setLevel = null,
        Func<bool>? highContrast = null, bool captureLifecycle = false)
    {
        if (controller == null) throw new ArgumentNullException(nameof(controller));
        switch (command.Kind)
        {
            case PillHostCommandKind.Start: controller.Start(command.RequestId, command.Hint, now); break;
            case PillHostCommandKind.Ready: controller.Ready(command.RequestId); break;
            case PillHostCommandKind.Transcribing: controller.Transcribing(command.RequestId); break;
            case PillHostCommandKind.Committing: controller.Committing(command.RequestId); break;
            case PillHostCommandKind.Complete:
                if (captureLifecycle) controller.TranscriptionComplete(command.RequestId, now);
                else controller.Complete(command.RequestId);
                break;
            case PillHostCommandKind.Cancel: controller.Cancel(command.RequestId, now); break;
            case PillHostCommandKind.Fail: controller.Fail(command.RequestId, command.Failure, now); break;
            case PillHostCommandKind.Clipboard: controller.ClipboardCopied(command.RequestId, now); break;
            case PillHostCommandKind.Reject: controller.Reject(command.Failure, now); break;
            case PillHostCommandKind.Abandon: controller.Abandon(); break;
            case PillHostCommandKind.Refresh: controller.Refresh(); break;
            case PillHostCommandKind.Level: setLevel?.Invoke(command.Level); break;
            case PillHostCommandKind.Style: controller.SetStyle(command.ColorText, command.Opacity, highContrast?.Invoke() ?? false); break;
            case PillHostCommandKind.Quit:
                controller.Shutdown();
                return false;
        }
        return true;
    }

    private static bool Simple(string[] parts, PillHostCommandKind kind, out PillHostCommand command)
    {
        command = default;
        if (parts.Length != 2 || !TryGuid(parts[1], out Guid id)) return false;
        command = new PillHostCommand(kind, id, PillHint.None, PillFailure.None);
        return true;
    }

    private static bool NoArgument(string[] parts, PillHostCommandKind kind, out PillHostCommand command)
    {
        command = default;
        if (parts.Length != 1) return false;
        command = new PillHostCommand(kind, Guid.Empty, PillHint.None, PillFailure.None);
        return true;
    }

    // "0", "1", or digits with one decimal point, in 0..1 inclusive, at most 8 characters: no signs, exponents or culture forms.
    private static bool TryLevel(string text, out double level)
    {
        level = 0;
        if (text.Length == 0 || text.Length > 8) return false;
        int points = 0;
        foreach (char c in text)
        {
            if (c == '.') points++;
            else if (c < '0' || c > '9') return false;
        }
        if (points > 1 || text[0] == '.' || text[text.Length - 1] == '.') return false;
        if (!double.TryParse(text, System.Globalization.NumberStyles.AllowDecimalPoint, System.Globalization.CultureInfo.InvariantCulture, out level)) return false;
        return level >= 0 && level <= 1;
    }

    // Builds the style command from the saved settings (colour null/blank = default; transparency is percent, so opacity = 1 - t/100).
    // The result always passes TryParse; out-of-range input is refused rather than clamped.
    internal static bool TryBuildStyleLine(string? colorText, int transparencyPercent, out string line)
    {
        line = "";
        if (colorText != null && colorText.Length == 0) colorText = null;
        if (colorText != null && !PillAppearance.TryParseColor(colorText, out _)) return false;
        int maximum = (int)Math.Round((1.0 - PillAppearance.MinimumOpacity) * 100.0);
        if (transparencyPercent < 0 || transparencyPercent > maximum) return false;
        int opacityPercent = 100 - transparencyPercent;
        string opacity = opacityPercent == 100 ? "1" : "0." + opacityPercent.ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        line = "style " + (colorText ?? "default") + " " + opacity;
        return true;
    }

    // Colour is "default" or a strict #RRGGBB/#AARRGGBB; opacity is "default" or a plain decimal in 0.2..1 (no signs or exponents).
    private static bool TryStyle(string color, string opacityText, out string? colorText, out double opacity)
    {
        colorText = null;
        opacity = PillAppearance.DefaultOpacity;
        if (color != "default")
        {
            if (!PillAppearance.TryParseColor(color, out _)) return false;
            colorText = color;
        }
        if (opacityText == "default") return true;
        return TryLevel(opacityText, out opacity) && opacity >= PillAppearance.MinimumOpacity;
    }

    private static bool TryGuid(string text, out Guid id) =>
        Guid.TryParseExact(text, "D", out id) && id != Guid.Empty;

    private static bool TryFailure(string text, out PillFailure failure) =>
        TryEnum(text, out failure) && failure != PillFailure.None;

    // Names only: a leading digit or sign would let Enum.TryParse accept numeric values.
    private static bool TryEnum<T>(string text, out T value) where T : struct
    {
        value = default;
        if (text.Length == 0 || !char.IsLetter(text[0])) return false;
        return Enum.TryParse(text, false, out value) && Enum.IsDefined(typeof(T), value);
    }
}
