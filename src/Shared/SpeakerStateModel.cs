#nullable enable
using System;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.Settings;

internal interface ISpeakerPreferences
{
    VoiceOverrides Read(string preferencePath, SettingOrigin scope, string? solutionPath);
    VoiceOverrides Update(string preferencePath, SettingOrigin scope, string? solutionPath, VoiceSettingsPatch patch);
}

// No default path or storage implementation: persistence is an injected port, window overrides are session-only.
internal sealed class SpeakerStateModel
{
    private readonly ISpeakerPreferences preferences;
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly string? solution;
    private VoiceOverrides global = new VoiceOverrides(), solutionValues = new VoiceOverrides(), window = new VoiceOverrides();
    private bool busy;

    internal SpeakerStateModel(string preferencePath, string? solutionPath, ISpeakerPreferences preferences)
    {
        PreferencePath = SettingsIdentity.CanonicalPath(preferencePath);
        if (solutionPath != null)
        {
            SettingsIdentity.SolutionKey(solutionPath);
            solution = SettingsIdentity.CanonicalPath(solutionPath);
        }
        this.preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        Refresh();
    }

    internal string PreferencePath { get; }
    internal EffectiveSetting<bool> State
    {
        get { thread.Enter(); return new EffectiveVoiceSettings(global, solutionValues, window).SpeakerEnabled; }
    }

    internal void Refresh()
    {
        Enter();
        try
        {
            VoiceOverrides nextGlobal = preferences.Read(PreferencePath, SettingOrigin.Global, null) ??
                throw new InvalidOperationException("The global Speaker preference was not returned.");
            VoiceOverrides nextSolution = solution == null ? new VoiceOverrides() :
                preferences.Read(PreferencePath, SettingOrigin.Solution, solution) ??
                throw new InvalidOperationException("The solution Speaker preference was not returned.");
            global = nextGlobal; solutionValues = nextSolution;
        }
        finally { busy = false; }
    }

    internal EffectiveSetting<bool> Set(SettingOrigin scope, bool? enabled)
    {
        Enter();
        try
        {
            var patch = new VoiceSettingsPatch(new VoiceOverrides(speakerEnabled: enabled), new[] { VoiceSetting.SpeakerEnabled });
            switch (scope)
            {
                case SettingOrigin.Window:
                    window = patch.Apply(window);
                    break;
                case SettingOrigin.Global:
                    global = Save(scope, null, patch, enabled);
                    break;
                case SettingOrigin.Solution:
                    if (solution == null) throw new InvalidOperationException("No solution scope is available.");
                    solutionValues = Save(scope, solution, patch, enabled);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(scope));
            }
            return State;
        }
        finally { busy = false; }
    }

    private VoiceOverrides Save(SettingOrigin scope, string? solutionPath, VoiceSettingsPatch patch, bool? expected)
    {
        VoiceOverrides saved = preferences.Update(PreferencePath, scope, solutionPath, patch) ??
            throw new InvalidOperationException("The saved Speaker preference was not returned.");
        if (saved.SpeakerEnabled != expected) throw new InvalidOperationException("Saving Speaker was not acknowledged exactly.");
        return saved;
    }

    private void Enter()
    {
        thread.Enter();
        if (busy) throw new InvalidOperationException("A Speaker preference operation is already in progress.");
        busy = true;
    }
}