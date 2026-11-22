#nullable enable
using System;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InsertSmoke;

// Opt-in live insertion smoke. Inert unless VSCOPILOTCHATVOICE_INSERT_SMOKE=1 and both --hwnd and --owner-pid are given.
// Exit codes: 0 = inserted, read back and restored; 1 = refused or failed (inspect the JSON line); 2 = inert or usage.
// It never presses Send, never takes focus, and never prints draft text.
internal static class Program
{
    private static int Main(string[] args)
    {
        string? gate = Environment.GetEnvironmentVariable(UiaSmokeOptions.GateVariable);
        UiaSmokeParse parse = UiaSmokeParse.Parse(args, gate);
        if (parse.UsageError != null)
        {
            Console.WriteLine(UiaSmokeResult.UsageJson(parse.UsageError));
            return 2;
        }
        if (parse.Options == null)
        {
            Console.WriteLine(UiaSmokeResult.InertJson(parse.InertReason ?? "Inert"));
            return 2;
        }

        UiaSmokeResult result = UiaSmokeRunner.Run(parse.Options, new UiaRealDesktop(), new UiaRealTree());
        Console.WriteLine(result.ToJson());
        return result.ExitCode;
    }
}
