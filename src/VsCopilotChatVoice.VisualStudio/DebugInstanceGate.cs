#nullable enable
using System;
using System.Linq;

namespace VsCopilotChatVoice.VisualStudio;

// Which Visual Studio instance a Debug build may run its opt-in features in. Release builds never run them (each gate returns false before this
// is asked). A Debug build runs them in the experimental instance (/RootSuffix Exp), and in the main instance only when
// VSCOPILOTCHATVOICE_MAIN_VS=1 is set for that process (the main-instance launcher script sets it). Each feature still needs its own opt-in
// variable, exactly as before.
internal static class DebugInstanceGate
{
    internal const string MainInstanceVariable = "VSCOPILOTCHATVOICE_MAIN_VS";

    internal static bool IsExperimental(string[] args) =>
        Enumerable.Range(0, Math.Max(0, args.Length - 1)).Any(i =>
            string.Equals(args[i], "/RootSuffix", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(args[i + 1], "Exp", StringComparison.OrdinalIgnoreCase));

    internal static bool IsAllowed(string[]? args = null, string? mainOptIn = null) =>
        IsExperimental(args ?? Environment.GetCommandLineArgs()) ||
        (mainOptIn ?? FeatureGates.Value(MainInstanceVariable)) == "1";
}
