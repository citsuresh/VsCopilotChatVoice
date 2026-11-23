using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using VsCopilotChatVoice.Capture;

namespace VsCopilotChatVoice.InputController;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--clipboard-recovery-smoke")
        {
            if (Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_CLIPBOARD_SMOKE") != "1")
            { Console.Error.WriteLine("Clipboard smoke refused: SmokeGateRequired."); return 2; }
            try
            {
                using var backend = new RecoveryClipboardBackend(new NativeRecoveryClipboard());
                bool passed = backend.Smoke("1");
                Console.WriteLine(passed ? "PASS: real clipboard smoke; original supported formats restored." :
                    "FAIL: clipboard smoke refused: " + backend.LastReason + ".");
                return passed ? 0 : 3;
            }
            catch (ClipboardRefusalException ex) { Console.Error.WriteLine("Clipboard smoke refused: " + ex.Reason + "."); return 3; }
        }
        if (!InputControllerOptions.TryParse(args, out InputControllerOptions? options) || options == null ||
            !options.HardwareAllowed(Environment.GetEnvironmentVariable(InputControllerOptions.HardwareGate)))
        {
            Console.Error.WriteLine(InputControllerOptions.Usage);
            return 2;
        }
        string label = options.Recording == null ? "Offline input controller" : "Capture input controller";
        using var cancel = new CancellationTokenSource();
        Console.CancelKeyPress += (sender, e) => { e.Cancel = true; cancel.Cancel(); };
        try
        {
            using Process process = Process.GetProcessById(options.Owner);
            process.EnableRaisingEvents = true;
            process.Exited += (sender, e) => cancel.Cancel();
            if (process.HasExited) return 1;
            if (options.Recording == null)
                InputControllerServer.RunAsync(options.Owner, cancel.Token,
                    () => Console.WriteLine("Offline input controller ready; no microphone, transcription, insertion or send.")).GetAwaiter().GetResult();
            else
            {
                var recording = options.Recording;
                var configuration = new EngineConfiguration(recording.EnginePath, recording.ModelPath, recording.Language) { LeadingArguments = recording.LeadingArguments };
                EngineValidation validation = EngineValidator.Validate(configuration);
                if (!validation.IsOk) { Console.Error.WriteLine("Capture controller engine configuration refused: " + validation.Status); return 2; }
                var engine = new TranscriptionRunner(configuration, TimeSpan.FromSeconds(recording.TimeoutSeconds));
                Action<string> trace = message => Console.Error.WriteLine("Capture controller: " + message + ".");
                using var insertion = CaptureInsertionHost.Create(
                    Environment.GetEnvironmentVariable(InsertionCoordinator.InsertGate),
                    Environment.GetEnvironmentVariable(InsertionCoordinator.CaptureGate), options.Owner, trace);
                using var pill = options.PillHost == null ? null : new CapturePill(options.PillHost, options.Owner,
                    reason => Console.Error.WriteLine("Optional capture pill unavailable: " + reason + "."), trace: trace);
                CaptureControllerServer.RunAsync(options.Owner,
                    () => new RecordingOperation(() => new WaveInAudioSource(), recording.RecordSeconds, Path.GetTempPath()), engine, cancel.Token,
                    () => Console.WriteLine(insertion == null ? "Capture controller ready; explicit hardware gate enabled, no delivery." :
                        "Capture controller ready; gated best-effort insertion, never Send."),
                    error => Console.Error.WriteLine("Capture controller operation failed: " + error.GetType().Name), pill,
                    CaptureControllerServer.MinimumTranscribableDuration, trace, insertion).GetAwaiter().GetResult();
            }
            return 0;
        }
        catch (OperationCanceledException) { return 1; }
        catch (EndOfStreamException) { Console.WriteLine(label + " disconnected."); return 0; }
        catch (InvalidDataException) { Console.Error.WriteLine(label + " protocol/origin refused."); return 3; }
        catch (IOException) { Console.Error.WriteLine(label + " pipe failed."); return 3; }
        catch (UnauthorizedAccessException) { Console.Error.WriteLine(label + " access refused."); return 3; }
        catch (Win32Exception) { Console.Error.WriteLine(label + " peer/owner lookup failed."); return 3; }
        catch (ArgumentException) { Console.Error.WriteLine("Input controller owner is unavailable."); return 2; }
        catch (InvalidOperationException) { Console.Error.WriteLine("Input controller owner is unavailable."); return 3; }
    }
}