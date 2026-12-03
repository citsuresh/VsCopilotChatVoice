using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Lifetime;
using VsCopilotChatVoice.Transcription;

namespace VsCopilotChatVoice.InputController;

internal static class Program
{
    [STAThread]
    // Two short tones when the recording stops by itself at the maximum length. Played off the recording thread so it never delays
    // transcription; if the tones cannot be played the system beep is used, and failures are ignored.
    private static void LimitBeep()
    {
        ThreadPool.QueueUserWorkItem(_ =>
        {
            try { Console.Beep(880, 140); Console.Beep(660, 220); }
            catch (Exception)
            {
                try { System.Media.SystemSounds.Beep.Play(); } catch (Exception) { }
            }
        });
    }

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
                string? tracePath = null;
                try
                {
                    string traceDirectory = Path.Combine(Path.GetTempPath(), "VsCopilotChatVoice");
                    Directory.CreateDirectory(traceDirectory);
                    tracePath = Path.Combine(traceDirectory, "input-controller-" + options.Owner.ToString(CultureInfo.InvariantCulture) + ".log");
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                { }
                object traceLock = new object();
                Action<string> trace = message =>
                {
                    string line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " Capture controller: " + message + ".";
                    Console.Error.WriteLine(line);
                    if (tracePath == null) return;
                    lock (traceLock)
                    {
                        try { File.AppendAllText(tracePath, line + Environment.NewLine); }
                        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
                    }
                };
                TranscriptionRunner? engine = null;
                Func<TranscriptionRunner?>? engineProvider = null;
                // "Bring Visual Studio to the front when inserting" is on unless the global settings file says bringForward="false"; it is read at the
                // moment it is needed.
                string flagRoot = TranscriptionSetup.SettingsRoot();
                // Typing in another window is watched only between the end of a recording and its insertion (see ForegroundAccess.KeyboardQuiet).
                var keyboard = new ForegroundAccess.KeyboardQuiet();
                var bringSession = new ForegroundAccess.Session(() => TranscriptionSetup.ReadGlobalFlag(flagRoot, "bringForward", true), trace, cancel.Token, () => keyboard.QuietMilliseconds);
                Func<long, bool, System.Threading.Tasks.Task<bool>> bringForward = bringSession.TryAsync;
                if (!options.SettingsDriven)
                {
                    var configuration = new EngineConfiguration(recording.EnginePath, recording.ModelPath, recording.Language) { LeadingArguments = recording.LeadingArguments };
                    EngineValidation validation = EngineValidator.Validate(configuration);
                    if (!validation.IsOk) { Console.Error.WriteLine("Capture controller engine configuration refused: " + validation.Status); return 2; }
                    engine = new TranscriptionRunner(configuration, TimeSpan.FromSeconds(recording.TimeoutSeconds));
                }
                else
                {
                    // The user chooses the engine and model in Settings. They are read again at every start (cheap), so a new choice works on the next
                    // recording; until both name valid files nothing starts and the pill says dictation is not set up.
                    string settingsRoot = TranscriptionSetup.SettingsRoot();
                    TranscriptionRunner? cached = null;
                    string cachedKey = string.Empty, lastNotReady = string.Empty;
                    engineProvider = () =>
                    {
                        TranscriptionSetup.ReadGlobalSelection(settingsRoot, out string chosenEngine, out string chosenModel, out bool fastFinal);
                        TranscriptionSetupState state = TranscriptionSetup.Evaluate(chosenEngine, chosenModel);
                        if (!state.Ready)
                        {
                            string status = state.Status.ToString();
                            if (status != lastNotReady) { lastNotReady = status; trace("transcription-not-ready status=" + status); }
                            return null;
                        }
                        lastNotReady = string.Empty;
                        string key = chosenEngine + "|" + chosenModel + "|" + (fastFinal ? TranscriptionSetup.FastWindowMarginSeconds : 0);
                        if (cached == null || key != cachedKey)
                        {
                            cachedKey = key;
                            cached = new TranscriptionRunner(new EngineConfiguration(chosenEngine, chosenModel, TranscriptionSetup.DefaultLanguage)
                                { LeadingArguments = TranscriptionSetup.DefaultLeadingArguments, FastMarginSeconds = fastFinal ? TranscriptionSetup.FastWindowMarginSeconds : 0 }, TimeSpan.FromSeconds(recording.TimeoutSeconds));
                            trace("transcription-engine-selected model=" + Path.GetFileName(chosenModel) + " fastWindowMarginSeconds=" + (fastFinal ? TranscriptionSetup.FastWindowMarginSeconds : 0));
                        }
                        return cached;
                    };
                }
                using var insertion = CaptureInsertionHost.Create(
                    Environment.GetEnvironmentVariable(InsertionCoordinator.InsertGate),
                    Environment.GetEnvironmentVariable(InsertionCoordinator.CaptureGate), options.Owner, trace);
                // The extension signals this named event when the chat has been gone for a while. The controller then exits, but only once it is idle:
                // never in the middle of a recording, transcription or insertion, and never while a failed insertion's text is waiting for Copy or Dismiss.
                var activity = new ControllerActivity();
                if (insertion != null) activity.HasPendingWork = insertion.HasPendingWorkAsync;
                using var stopEvent = new EventWaitHandle(false, EventResetMode.ManualReset, ControllerStopSignal.EventName(options.Owner));
                _ = Task.Run(async () =>
                {
                    try
                    {
                        while (!cancel.IsCancellationRequested)
                        {
                            await Task.Delay(500, cancel.Token).ConfigureAwait(false);
                            if (await activity.TryStopAsync(() => stopEvent.WaitOne(0), () =>
                                {
                                    trace("controller-stop-requested reason=ChatGone");
                                    cancel.Cancel();
                                }).ConfigureAwait(false)) return;
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (ObjectDisposedException) { }
                });
                // The owner reconnects after a failure or a restart of its side. Keep serving (and keep any pending recovery in
                // the insertion host) instead of exiting, which used to leave the Mic permanently disabled. The pill is created
                // per connection because the server disposes it when the connection ends.
                while (true)
                {
                    using var pill = options.PillHost == null ? null : new CapturePill(options.PillHost, options.Owner,
                        reason => Console.Error.WriteLine("Optional capture pill unavailable: " + reason + "."), trace: trace);
                    try
                    {
                        CaptureControllerServer.RunAsync(options.Owner,
                            () => new RecordingOperation(() => new WaveInAudioSource(), recording.RecordSeconds, Path.GetTempPath()), engine, cancel.Token,
                            () => Console.WriteLine(insertion == null ? "Capture controller ready; explicit hardware gate enabled, no delivery." :
                                "Capture controller ready; gated best-effort insertion; sends only when the user's 'Send after inserting' setting is on (default off)."),
                            error => Console.Error.WriteLine("Capture controller operation failed: " + error.GetType().Name), pill,
                            CaptureControllerServer.MinimumTranscribableDuration, trace, insertion,
                            (seconds, computerAudio) => new RecordingOperation(
                                computerAudio ? (Func<IAudioSource>)(() => new ComputerAudioSource()) : () => new WaveInAudioSource(),
                                seconds > 0 ? seconds : recording.RecordSeconds, Path.GetTempPath()), LimitBeep,
                            CaptureControllerServer.IsForegroundWindow, engineProvider, bringForward, keyboard, activity).GetAwaiter().GetResult();
                        break;
                    }
                    catch (EndOfStreamException) when (!cancel.IsCancellationRequested)
                    {
                        Console.WriteLine(label + " disconnected; waiting for the owner to reconnect.");
                    }
                }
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