#nullable enable
using System;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InsertSmoke;

// Opt-in live insertion smoke. Inert unless VSCOPILOTCHATVOICE_INSERT_SMOKE=1 and both --hwnd and --owner-pid are given.
// Exit codes: 0 = inserted, read back and restored; 1 = refused or failed (inspect the JSON line); 2 = inert or usage.
// A TextPattern-only input is written by clipboard paste: the plain-text clipboard is saved and restored, only the inserted marker is
// cleared, and the output never contains draft or clipboard text. It never presses Send and never takes focus (focus the chat first).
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

        UiaSmokeResult result = UiaSmokeRunner.Run(parse.Options, new UiaRealDesktop(), new UiaRealTree(),
            paste: new UiaPasteServices(new UiaRealClipboard(message => Console.Error.WriteLine(message)), new UiaRealKeySender()));
        Console.WriteLine(result.ToJson());
        return result.ExitCode;
    }
}
