using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Pill;

namespace VsCopilotChatVoice.VoiceRunner
{
    // External controller: starts the pill host for one Visual Studio window, holds its standard input and drives the
    // pill from engine validation and one file transcription. It never uses the microphone, never inserts text and is
    // never referenced by, or bundled into, the Visual Studio extension. Exit codes: 0 success, 1 cancelled,
    // 2 usage, 3 engine/transcription failure (shown on the pill), 5 pill host could not be started.
    internal static class Program
    {
        private const int NoticeHoldMilliseconds = 11000;
        private const int HostExitWaitMilliseconds = 3000;

        private static int Main(string[] args)
        {
            if (!RunnerOptions.TryParse(args, out RunnerOptions options, out string error))
            {
                Console.Error.WriteLine(error);
                Console.Error.WriteLine(RunnerOptions.Usage);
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

            bridge.Begin(PillHint.None);
            bridge.Ready();
            TranscriptionRunner runner = new TranscriptionRunner(configuration, TimeSpan.FromSeconds(options.TimeoutSeconds));
            TranscriptionResult result = bridge.Transcribe(runner.Run, options.WavePath, cancel);
            // The text itself is not printed or kept: this program only reports the outcome.
            Console.WriteLine("Transcription: " + result.Status + (result.Status == TranscriptionStatus.Succeeded ? " (" + result.Text.Length + " characters)" : " - " + result.Detail));
            if (result.Status == TranscriptionStatus.Succeeded)
            {
                bridge.Complete();
                return 0;
            }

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
                error = "The pill host was not found: " + hostPath + " (use --host, or --no-pill).";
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
                error = "The pill host did not start: " + ex.Message;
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
                    if (!host.WaitForExit(HostExitWaitMilliseconds)) host.Kill();
                }
            }
            catch (InvalidOperationException)
            {
            }
            finally
            {
                host.Dispose();
            }
        }
    }
}
