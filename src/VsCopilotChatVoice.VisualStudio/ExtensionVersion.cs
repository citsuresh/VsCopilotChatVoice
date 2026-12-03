using System;
using System.Reflection;

namespace VsCopilotChatVoice.VisualStudio;

internal static class ExtensionVersion
{
    internal static string DisplayName
    {
        get
        {
            string version = typeof(ExtensionVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
                ?? throw new InvalidOperationException("Extension version metadata is unavailable.");
            if (string.IsNullOrWhiteSpace(version)) throw new InvalidOperationException("Extension version metadata is unavailable.");
            return "VS Copilot Chat Voice " + version;
        }
    }
}