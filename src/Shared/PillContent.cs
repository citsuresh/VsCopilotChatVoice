#nullable enable
using System;

namespace VsCopilotChatVoice.Pill;

// Pure, UI-free pill content for Phase 4b: the words, the waveform bars and the text contrast. No transcript text, file path,
// engine output or exception text ever reaches these messages; callers pass only enumerations, so nothing sensitive can leak
// into a notice or into the chat draft.

internal readonly struct PillText
{
    internal PillText(string primary, string? secondary)
    {
        Primary = primary;
        Secondary = secondary;
    }

    internal string Primary { get; }
    internal string? Secondary { get; }
}

internal static class PillMessages
{
    internal static PillText For(PillPresentation presentation)
    {
        if (presentation == null) throw new ArgumentNullException(nameof(presentation));
        switch (presentation.State)
        {
            case PillState.Starting: return new PillText("Starting recording...", null);
            case PillState.Listening: return new PillText("Listening", Hint(presentation.Hint));
            case PillState.Transcribing:
                if (presentation.WaitingForWindow) return new PillText("Waiting for Visual Studio", "Click back into Visual Studio to insert");
                return presentation.LimitReached ? new PillText("Recording limit reached", "Transcribing what was recorded...") : new PillText("Transcribing...", null);
            case PillState.TranscriptionComplete: return new PillText("Transcription complete", "Nothing was inserted.");
            case PillState.Committing: return presentation.Sending ? new PillText("Sending...", "Your text is in the chat box") : new PillText("Inserting...", null);
            case PillState.Cancelled: return new PillText("Cancelled", null);
            case PillState.ClipboardFallback:
                return new PillText("Transcript copied to the clipboard", "It could not be inserted into the chat.");
            case PillState.Error: return Failure(presentation.Failure);
            default: return new PillText(string.Empty, null);
        }
    }

    private static string? Hint(PillHint hint)
    {
        switch (hint)
        {
            case PillHint.ReleaseToStop: return "Release to stop. Esc cancels.";
            case PillHint.PressToStop: return "Press again to stop. Esc cancels.";
            default: return "Esc cancels.";
        }
    }

    internal static PillText Failure(PillFailure failure)
    {
        switch (failure)
        {
            case PillFailure.Silence: return new PillText("No speech was heard", "Check the microphone and try again.");
            case PillFailure.NoRecognizedText: return new PillText("No text was recognized", "Nothing was inserted.");
            case PillFailure.Timeout: return new PillText("Transcription timed out", "Nothing was inserted.");
            case PillFailure.ModelInvalid: return new PillText("The speech model is not valid", "Choose a model in the voice settings.");
            case PillFailure.ModelMissing: return new PillText("The speech model was not found", "Choose a model in the voice settings.");
            case PillFailure.DeviceLost: return new PillText("The microphone was lost", "Nothing was inserted.");
            case PillFailure.WorkerFailure: return new PillText("Transcription failed", "Nothing was inserted.");
            case PillFailure.RecordingBusy: return new PillText("Another Visual Studio is recording", "Try again when it finishes.");
            case PillFailure.ReadAloudActive: return new PillText("Stop reading aloud first", "Then start recording again.");
            case PillFailure.ChatResponding: return new PillText("Copilot is responding", "Try again when it finishes.");
            case PillFailure.OutputTooLarge: return new PillText("The transcript was too long", "Nothing was inserted.");
            case PillFailure.TooShort: return new PillText("Recording too short", "Hold a little longer and try again.");
            case PillFailure.RecoveryPending: return new PillText("A transcript is waiting", "Copy or dismiss it in the recovery window.");
            case PillFailure.NotConfigured: return new PillText("Dictation is not set up", "Choose an engine and model in Settings.");
            case PillFailure.StartFailed: return new PillText("Recording could not start", "The chat was not ready in time. Try again.");
            case PillFailure.ClipboardFailed:
                return new PillText("The transcript could not be copied", "It is kept for recovery in Visual Studio.");
            default: return new PillText("Something went wrong", "Nothing was inserted.");
        }
    }
}

// Fixed-size history of recent levels that drives the pill's waveform bars, oldest bar first. Pushing is bounded and
// finite: NaN, infinity and out-of-range values are clamped so a faulty level can never produce an invalid bar height.
internal sealed class PillWaveform
{
    internal const int BarCount = 28;
    private readonly double[] levels = new double[BarCount];
    private int next;

    internal void Push(double level)
    {
        levels[next] = double.IsNaN(level) || double.IsInfinity(level) ? 0 : Math.Min(1, Math.Max(0, level));
        next = (next + 1) % BarCount;
    }

    internal void Reset()
    {
        Array.Clear(levels, 0, levels.Length);
        next = 0;
    }

    // The "starting recording" animation: a few equal dots that rise and fall one after another like a wave travelling along the row
    // (the phase advances each frame). It is not audio; it only says the microphone is being opened. Offsets are vertical, in dips.
    internal static double[] StartingDotOffsets(double phase, int count, double amplitudeDip)
    {
        if (double.IsNaN(phase) || double.IsInfinity(phase) || count < 1 || count > 16 || double.IsNaN(amplitudeDip) || amplitudeDip < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        double[] offsets = new double[count];
        for (int i = 0; i < count; i++) offsets[i] = -amplitudeDip * Math.Sin(phase - i * 0.9);
        return offsets;
    }

    internal double[] Heights(double minimumDip, double maximumDip)
    {
        if (double.IsNaN(minimumDip) || double.IsNaN(maximumDip) || minimumDip < 0 || maximumDip < minimumDip)
            throw new ArgumentOutOfRangeException(nameof(maximumDip));
        double[] heights = new double[BarCount];
        for (int i = 0; i < BarCount; i++)
            heights[i] = minimumDip + levels[(next + i) % BarCount] * (maximumDip - minimumDip);
        return heights;
    }
}

internal static class PillContrast
{
    // The backdrop of a translucent pill is unknown, so the opaque color is judged by WCAG relative luminance. 0.179 is the
    // crossover where white and black text have equal contrast: light text below it, dark text above.
    internal static bool PrefersLightText(uint argb)
    {
        double r = Channel((argb >> 16) & 0xFF), g = Channel((argb >> 8) & 0xFF), b = Channel(argb & 0xFF);
        double luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        return luminance <= 0.179;
    }

    private static double Channel(uint value)
    {
        double c = value / 255.0;
        return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
