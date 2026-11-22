#nullable enable
using System;
using System.IO;
using VsCopilotChatVoice.Settings;

namespace VsCopilotChatVoice.Pill;

// Turns the saved pill colour/transparency into `style` protocol lines for the external pill host. It only reads: the
// readers are supplied by the caller (the host passes ScopedSettingsStore.PeekGlobal/PeekSolution, which never write).
// The window-scope override lives only inside one Visual Studio window, so this watcher sees global and solution scope only.
// A reader failure or an invalid value keeps the look the pill already has; it never throws and never clears the look.
internal sealed class PillStyleWatcher
{
    private readonly Func<VoiceScopeSnapshot> readGlobal;
    private readonly Func<VoiceScopeSnapshot>? readSolution;
    private long globalRevision = -1;
    private long solutionRevision = -1;
    private string? lastLine;

    internal PillStyleWatcher(Func<VoiceScopeSnapshot> readGlobal, Func<VoiceScopeSnapshot>? readSolution)
    {
        this.readGlobal = readGlobal ?? throw new ArgumentNullException(nameof(readGlobal));
        this.readSolution = readSolution;
    }

    // True with the line to send when the effective look changed since the last true result (the first successful read
    // always yields a line, so the host starts with the saved look). False when nothing changed or the settings are unreadable.
    internal bool TryPoll(out string line)
    {
        line = "";
        VoiceScopeSnapshot global;
        VoiceScopeSnapshot? solution = null;
        try
        {
            global = readGlobal();
            if (readSolution != null) solution = readSolution();
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException ||
                                   ex is TimeoutException || ex is ArgumentException)
        {
            return false;
        }

        long solutionNow = solution?.Revision ?? 0;
        if (global.Revision == globalRevision && solutionNow == solutionRevision) return false;
        globalRevision = global.Revision;
        solutionRevision = solutionNow;

        EffectiveVoiceSettings effective = new EffectiveVoiceSettings(global.Values, solution?.Values ?? new VoiceOverrides(), new VoiceOverrides());
        if (!PillHostProtocol.TryBuildStyleLine(effective.PillColor.Value, effective.PillTransparency.Value, out string built)) return false;
        if (built == lastLine) return false;
        lastLine = built;
        line = built;
        return true;
    }
}
