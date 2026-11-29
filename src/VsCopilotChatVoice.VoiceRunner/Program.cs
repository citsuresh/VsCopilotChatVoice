using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.Transcription;

namespace VsCopilotChatVoice.VoiceRunner
{
    // External controller: starts the pill host for one Visual Studio window, holds its standard input and drives the
    // pill from engine validation and one file transcription, or, only with VSCOPILOTCHATVOICE_CAPTURE_HW=1, from one
    // short default-microphone recording (--record-seconds) that is always deleted. It never inserts text and is
    // never referenced by, or bundled into, the Visual Studio extension. Exit codes: 0 success, 1 cancelled,
    // 2 usage, 3 engine/transcription/capture failure (shown on the pill), 5 pill host could not be started.
    internal static class Program
    {
        private const int NoticeHoldMilliseconds = 11000;
        private const int HostExitWaitMilliseconds = 3000;
        private const string HardwareGate = "VSCOPILOTCHATVOICE_CAPTURE_HW";

        private static int Main(string[] args)
        {
            if (!RunnerOptions.TryParse(args, out RunnerOptions options, out string error))
            {
                Console.Error.WriteLine(error);
                Console.Error.WriteLine(RunnerOptions.Usage);
                return 2;
            }

            if (options.Mode == RunnerMode.Record && !string.Equals(Environment.GetEnvironmentVariable(HardwareGate), "1", StringComparison.Ordinal))
            {
                Console.Error.WriteLine("Recording uses the microphone and requires " + HardwareGate + "=1 and explicit user approval.");
                return 2;
            }

            using (CancellationTokenSource cancel = new CancellationTokenSource())
            {
                Console.CancelKeyPress += (sender, e) => { e.Cancel = true; cancel.Cancel(); };
                Process? host = null;
                try
                {
                    Action<string> send = line => { };
                    if (!options.NoPill)
                    {
                        host = StartHost(options, out string hostError);
                        if (host == null)
                        {
                            Console.Error.WriteLine(hostError);
                            return 5;
                        }

                        StreamWriter input = new StreamWriter(host.StandardInput.BaseStream, new ASCIIEncoding()) { AutoFlush = true, NewLine = "\n" };
                        send = line => input.WriteLine(line);
                    }

                    return Run(options, new PillRunnerBridge(send), cancel.Token);
                }
                finally
                {
                    StopHost(host);
                }
            }
        }

        private static int Run(RunnerOptions options, PillRunnerBridge bridge, CancellationToken cancel)
        {
            EngineConfiguration configuration = new EngineConfiguration(options.EnginePath, options.ModelPath, options.Language) { LeadingArguments = options.LeadingArguments };
            EngineValidation validation = EngineValidator.Validate(configuration);
            Console.WriteLine("Engine check: " + validation.Status + (validation.IsOk ? string.Empty : " - " + validation.Detail));
            if (bridge.RejectInvalidEngine(validation))
            {
                HoldNotice(cancel);
                return 3;
            }

            if (options.Mode == RunnerMode.Check) return 0;

            TranscriptionRunner runner = new TranscriptionRunner(configuration, TimeSpan.FromSeconds(options.TimeoutSeconds));
            if (options.Mode == RunnerMode.Record) return Record(options, runner, bridge, cancel);

            bridge.Begin(PillHint.None);
            bridge.Ready();
            return Transcribe(runner, options.WavePath, bridge, cancel);
        }

        // Records from the default microphone for the requested time, feeds the live level to the pill, then transcribes.
        // The temporary recording is deleted on every path; only durations, levels and the outcome are printed.
        private static int Record(RunnerOptions options, TranscriptionRunner runner, PillRunnerBridge bridge, CancellationToken cancel)
        {
            var operation = new RecordingOperation(() => new WaveInAudioSource(), options.RecordSeconds, Path.GetTempPath());
            bridge.Begin(PillHint.None);
            try
            {
                var watch = new Stopwatch();
                TranscriptionResult result = bridge.Record(operation, (wave, token) =>
                {
                    watch.Start();
                    try { return runner.Run(wave, token); }
                    finally { watch.Stop(); }
                }, update =>
                {
                    switch (update.Kind)
                    {
                        case RecordingProgressKind.Swept: Console.WriteLine("Old temporary recordings deleted: " + update.Swept); break;
                        case RecordingProgressKind.Ready:
                            Console.WriteLine("Recording started.");
                            bridge.Ready();
                            break;
                        case RecordingProgressKind.Level: bridge.Level(update.Level); break;
                        case RecordingProgressKind.Stopped:
                            CaptureResult captured = update.Capture!;
                            Console.WriteLine("Recording: " + captured.Duration.TotalSeconds.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s, " + captured.Bytes + " bytes, rms " +
                                captured.Rms.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + ", peak " + captured.Peak.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture) + ", stop " + captured.StopReason);
                            break;
                        case RecordingProgressKind.Deleted: Console.WriteLine("Temporary recording deleted: True"); break;
                    }
                }, cancel);
                return ReportTranscription(result, watch.ElapsedMilliseconds, cancel);
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("Recording: cancelled");
                return 1;
            }
            catch (Exception ex) when (RecordingHygiene.IsDeviceFailure(ex) || ex is UnauthorizedAccessException || ex is AggregateException)
            {
                Console.WriteLine("Recording: failed");
                HoldNotice(cancel);
                return 3;
            }
        }

        private static int Transcribe(TranscriptionRunner runner, string wavePath, PillRunnerBridge bridge, CancellationToken cancel)
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            TranscriptionResult result = bridge.Transcribe(runner.Run, wavePath, cancel);
            watch.Stop();
            if (result.Status == TranscriptionStatus.Succeeded) bridge.Complete();
            return ReportTranscription(result, watch.ElapsedMilliseconds, cancel);
        }

        private static int ReportTranscription(TranscriptionResult result, long elapsedMilliseconds, CancellationToken cancel)
        {
            // The text itself is not printed or kept: this program only reports the outcome.
            Console.WriteLine("Transcription: " + result.Status + (result.Status == TranscriptionStatus.Succeeded ? " (" + result.Text.Length + " characters)" : " - " + result.Detail) + ", " + elapsedMilliseconds + " ms");
            if (result.Status == TranscriptionStatus.Succeeded) return 0;

            if (result.Status == TranscriptionStatus.Cancelled) return 1;
            HoldNotice(cancel);
            return 3;
        }

        // A notice lasts about 10 seconds on the pill, and the host hides everything when it quits.
        private static void HoldNotice(CancellationToken cancel) => cancel.WaitHandle.WaitOne(NoticeHoldMilliseconds);

        private static Process? StartHost(RunnerOptions options, out string error)
        {
            string hostPath = options.HostPath.Length != 0
                ? options.HostPath
                : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.PillHost.exe");
            if (!File.Exists(hostPath))
            {
                error = "The pill host was not found (use --host, or --no-pill).";
                return null;
            }

            string arguments = "--chat-hwnd " + options.ChatWindow + (options.Solution.Length == 0 ? string.Empty : " --solution \"" + options.Solution + "\"");
            ProcessStartInfo start = new ProcessStartInfo(hostPath, arguments)
            {
                UseShellExecute = false,
                RedirectStandardInput = true,
                CreateNoWindow = true,
            };
            start.EnvironmentVariables["VSCOPILOTCHATVOICE_PILL_UI"] = "1";
            start.EnvironmentVariables.Remove("DOTNET_ROOT");
            try
            {
                Process? host = Process.Start(start);
                if (host == null)
                {
                    error = "The pill host did not start.";
                    return null;
                }

                error = string.Empty;
                return host;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
            {
                error = "The pill host did not start: " + ex.GetType().Name + ".";
                return null;
            }
        }

        private static void StopHost(Process? host)
        {
            if (host == null) return;
            try
            {
                if (!host.HasExited)
                {
                    try { host.StandardInput.WriteLine("quit"); host.StandardInput.Flush(); host.StandardInput.Close(); } catch (IOException) { }
                    if (!host.WaitForExit(HostExitWaitMilliseconds))
                    {
                        host.Kill();
                        if (!host.WaitForExit(HostExitWaitMilliseconds)) Console.Error.WriteLine("The owned pill host exit could not be confirmed.");
                    }
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
            {
                Console.Error.WriteLine("The owned pill host cleanup failed: " + ex.GetType().Name + ".");
            }
            finally
            {
                host.Dispose();
            }
        }
    }
}
