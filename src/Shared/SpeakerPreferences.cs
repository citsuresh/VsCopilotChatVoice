#nullable enable
using System;
using System.IO;

namespace VsCopilotChatVoice.Settings;

internal sealed class SpeakerPreferences : ISpeakerPreferences
{
    private readonly string root;
    private readonly ScopedSettingsStore store;

    private SpeakerPreferences(string preferenceRoot)
    {
        root = SettingsIdentity.CanonicalPath(preferenceRoot);
        store = new ScopedSettingsStore(root, Path.Combine(root, "unused-legacy.txt"), importLegacy: false);
    }

    internal static SpeakerPreferences? Create(string? optIn, string preferenceRoot) =>
        optIn == "1" ? new SpeakerPreferences(preferenceRoot) : null;

    private void Validate(string preferencePath, SettingOrigin scope, string? solutionPath)
    {
        if (SettingsIdentity.CanonicalPath(preferencePath) != root)
            throw new ArgumentException("The Speaker preference root changed.", nameof(preferencePath));
        if (scope == SettingOrigin.Global && solutionPath == null) return;
        if (scope == SettingOrigin.Solution && solutionPath != null)
        {
            SettingsIdentity.SolutionKey(solutionPath);
            return;
        }
        throw new ArgumentException("Only global and identified solution preferences may be persisted.", nameof(scope));
    }

    public VoiceOverrides Read(string preferencePath, SettingOrigin scope, string? solutionPath)
    {
        Validate(preferencePath, scope, solutionPath);
        return scope == SettingOrigin.Global ? store.PeekGlobal().Values : store.PeekSolution(solutionPath!).Values;
    }

    public VoiceOverrides Update(string preferencePath, SettingOrigin scope, string? solutionPath, VoiceSettingsPatch patch)
    {
        Validate(preferencePath, scope, solutionPath);
        if (patch == null) throw new ArgumentNullException(nameof(patch));
        if (!patch.IsSpeakerOnly) throw new ArgumentException("Only Speaker may be updated through this port.", nameof(patch));
        return scope == SettingOrigin.Global ? store.UpdateGlobal(patch).Values : store.UpdateSolution(solutionPath!, patch).Values;
    }
}