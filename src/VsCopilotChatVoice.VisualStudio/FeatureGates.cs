#nullable enable
using System;

namespace VsCopilotChatVoice.VisualStudio;

// How the Debug build's opt-in features are switched on. The environment variables still work and always win (a value of "0" keeps a feature off),
// which keeps the tests and the launch scripts as they were. In addition, the extension can switch its features on by itself when it loads, so
// a person who is simply given the extension has nothing to set up: VoicePackage sets SelfEnabled at startup from the settings file (on unless
// voiceFeatures="false" there, or VSCOPILOTCHATVOICE_VOICE_FEATURES=0). It is false until the package sets it, so every test that does not set it
// sees exactly the old, closed behavior.
internal static class FeatureGates
{
    internal const string DisableVariable = "VSCOPILOTCHATVOICE_VOICE_FEATURES";

    internal static bool SelfEnabled { get; set; }

    // The value a gate reads: the environment variable when it is set, otherwise "1" when the extension has switched itself on.
    internal static string? Value(string variable)
    {
        string? environment = Environment.GetEnvironmentVariable(variable);
        return environment ?? (SelfEnabled ? "1" : null);
    }

    // The package's decision at startup. The off switches: the environment variable set to "0", or the settings file saying voiceFeatures="false".
    internal static bool ShouldSelfEnable(string? disableVariable, bool settingsFlag) => disableVariable != "0" && settingsFlag;
}
