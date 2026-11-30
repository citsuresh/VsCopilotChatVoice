using System;
using System.Linq;

// The extension (VSIX) project may CARRY the capture controller's files in its package, but it must never REFERENCE them as code. The isolation
// tests look for forbidden names in the project file; this removes only the packaging lines first, after checking that those lines really are
// packaging: project references that do not reference the assembly and are not put in the package, and Content items placed under Controller\.
internal static class VsixProjectGuard
{
    internal static string Text(string project)
    {
        string[] lines = project.Replace("\r\n", "\n").Split('\n');
        var kept = lines.Where(line => !IsPayloadLine(line)).ToArray();
        return string.Join("\n", kept);
    }

    private static bool IsPayloadLine(string line)
    {
        string text = line.Trim();
        if (text.Contains("ControllerPayloadDirectory") || text.Contains("PillHostPayloadDirectory")) return true;
        if (text.StartsWith("<ProjectReference", StringComparison.Ordinal) &&
            (text.Contains("VsCopilotChatVoice.InputController.csproj") || text.Contains("VsCopilotChatVoice.PillHost.csproj")))
        {
            if (!text.Contains("ReferenceOutputAssembly=\"false\"") || !text.Contains("IncludeInVSIX=\"false\""))
                throw new InvalidOperationException("The VSIX project references the controller or pill host as code: " + text);
            return true;
        }
        return false;
    }

    // Everything the project says about the controller must be packaging only.
    internal static void CheckPackagingOnly(string project, Action<bool, string> check)
    {
        if (project.Contains("<ControllerPayloadDirectory")) CheckPayloadDirectories(project, check);
        foreach (string line in project.Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()))
        {
            if (line.StartsWith("<Content", StringComparison.Ordinal) && (line.Contains("ControllerPayloadDirectory") || line.Contains("PillHostPayloadDirectory")))
                check(line.Contains("Link=\"Controller\\") && line.Contains("IncludeInVSIX=\"true\""), "A controller payload item is not under Controller\\ in the package: " + line);
            if ((line.StartsWith("<Reference", StringComparison.Ordinal) || line.StartsWith("<PackageReference", StringComparison.Ordinal)) &&
                (line.Contains("InputController") || line.Contains("Capture") || line.Contains("NAudio") || line.Contains("PillHost") || line.Contains("VsCopilotChatVoice.Pill")))
                check(false, "The VSIX project has a code reference to the controller side: " + line);
        }
    }

    private static void CheckPayloadDirectories(string project, Action<bool, string> check)
    {
        check(project.Contains("<PillHostPayloadDirectory Condition=\"'$(OutDir)' != ''\">$(OutDir)</PillHostPayloadDirectory>"),
            "The pill host does not use a shared isolated OutDir.");
        check(project.Contains("<PillHostPayloadDirectory Condition=\"'$(PillHostPayloadDirectory)' == ''\">..\\VsCopilotChatVoice.PillHost\\bin\\$(Configuration)\\net48\\</PillHostPayloadDirectory>"),
            "The pill host default output resolves to the wrong project.");
        foreach (string file in new[] { "VsCopilotChatVoice.PillHost.exe", "VsCopilotChatVoice.PillHost.exe.config", "VsCopilotChatVoice.Pill.dll" })
            check(project.Contains("<Content Include=\"$(PillHostPayloadDirectory)" + file + "\""), "Pill payload uses the wrong output directory: " + file);
    }
}
