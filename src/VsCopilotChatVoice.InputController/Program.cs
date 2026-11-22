using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;

namespace VsCopilotChatVoice.InputController;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length != 3 || args[0] != "--offline" || args[1] != "--owner-pid" ||
            !int.TryParse(args[2], NumberStyles.None, CultureInfo.InvariantCulture, out int owner) || owner <= 0)
        {
            Console.Error.WriteLine("Usage: VsCopilotChatVoice.InputController --offline --owner-pid <Exp PID>. No audio or text delivery.");
            return 2;
        }
        using var cancel = new CancellationTokenSource();
        Console.CancelKeyPress += (sender, e) => { e.Cancel = true; cancel.Cancel(); };
        try
        {
            using Process process = Process.GetProcessById(owner);
            process.EnableRaisingEvents = true;
            process.Exited += (sender, e) => cancel.Cancel();
            if (process.HasExited) return 1;
            InputControllerServer.RunAsync(owner, cancel.Token,
                () => Console.WriteLine("Offline input controller ready; no microphone, transcription, insertion or send.")).GetAwaiter().GetResult();
            return 0;
        }
        catch (OperationCanceledException) { return 1; }
        catch (EndOfStreamException) { Console.WriteLine("Offline input controller disconnected."); return 0; }
        catch (IOException) { Console.Error.WriteLine("Offline input controller pipe failed."); return 3; }
        catch (UnauthorizedAccessException) { Console.Error.WriteLine("Offline input controller access refused."); return 3; }
        catch (Win32Exception) { Console.Error.WriteLine("Offline input controller peer/owner lookup failed."); return 3; }
        catch (ArgumentException) { Console.Error.WriteLine("Input controller owner is unavailable."); return 2; }
        catch (InvalidOperationException) { Console.Error.WriteLine("Input controller owner is unavailable."); return 3; }
    }
}