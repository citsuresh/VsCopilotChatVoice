using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Transcription;

namespace VsCopilotChatVoice.Capture
{
    // Removes every non-speech placeholder a speech engine prints for silence, noise or unclear audio ("[BLANK_AUDIO]", "(indistinct)",
    // "(music)", "[ Silence ]", "*sighs*", "(Speaker 1)", music notes). A speech engine puts such labels in square brackets, asterisks
    // or parentheses and never uses them for words the speaker said, so ALL square-bracket and asterisk labels and every parenthesised
    // phrase without a digit are removed (a fixed list of sound words missed "(indistinct)"). Parentheses holding digits, such as a
    // phone number or a calculation, are kept. Text outside the labels is never rewritten.
    internal static class NonSpeechText
    {
        private static readonly Regex Bracketed = new Regex(@"\[[^\[\]\r\n]{0,80}\]", RegexOptions.Compiled);
        private static readonly Regex Starred = new Regex(@"\*[^*\r\n]{1,40}\*", RegexOptions.Compiled);
        private static readonly Regex Parenthesised = new Regex(@"\(([^()\r\n]{1,80})\)", RegexOptions.Compiled);
        private static readonly Regex SpeakerLabel = new Regex(@"^\s*(speaker|person|voice|man|woman)\s*\d*\s*$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex MusicNotes = new Regex("[♪♫♬♩]+", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"[ \t]{2,}", RegexOptions.Compiled);

        // A parenthesised phrase is a placeholder unless it holds a digit (a phone number or a calculation); speaker labels always are.
        private static bool IsPlaceholder(string inner)
        {
            if (SpeakerLabel.IsMatch(inner)) return true;
            foreach (char c in inner) if (char.IsDigit(c)) return false;
            return true;
        }

        internal static string Strip(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            string result = Bracketed.Replace(text, string.Empty);
            result = Starred.Replace(result, string.Empty);
            result = MusicNotes.Replace(result, string.Empty);
            result = Parenthesised.Replace(result, match => IsPlaceholder(match.Groups[1].Value) ? string.Empty : match.Value);
            // Real speech without any label passes through byte for byte; whitespace is only tidied where something was removed.
            if (string.Equals(result, text, StringComparison.Ordinal)) return text;
            // Close the gaps the removals left, line by line, and drop lines that became empty.
            var lines = new System.Collections.Generic.List<string>();
            foreach (string line in result.Replace("\r\n", "\n").Split('\n'))
            {
                string cleaned = Spaces.Replace(line, " ").Trim();
                if (cleaned.Length != 0) lines.Add(cleaned);
            }
            return string.Join("\n", lines);
        }
    }

    internal enum TranscriptionStatus
    {
        Succeeded,
        InvalidRequest,
        Cancelled,
        TimedOut,
        Failed,
        EmptyTranscript,
        OutputTooLarge
    }

    // Text is set only for Succeeded. Detail never contains transcript text.
    internal sealed class TranscriptionResult
    {
        internal TranscriptionResult(TranscriptionStatus status, string text, string detail, int exitCode)
        {
            Status = status;
            Text = text;
            Detail = detail;
            ExitCode = exitCode;
        }

        internal TranscriptionStatus Status { get; }
        internal string Text { get; }
        internal string Detail { get; }
        internal int ExitCode { get; }
    }

    // Runs one request against a user-provided engine. Selectively adapts the process lifecycle of VoiceType
    // WhisperProcessRunner.cs (revision 7c0b6f8, with user permission) but does not copy its silent fallbacks:
    // a missing or invalid engine/model is refused, output is drained concurrently and bounded, the request is
    // time-limited and cancellable, and only exit code 0 with a non-empty transcript is success.
    internal sealed class TranscriptionRunner
    {
        internal const int DefaultMaxOutputChars = 64 * 1024;
        private const int PollMilliseconds = 25;
        private const int ExitWaitMilliseconds = 2000;
        private const int DrainWaitMilliseconds = 3000;

        private readonly EngineConfiguration configuration;
        private readonly TimeSpan timeout;
        private readonly int maxOutputChars;

        internal TranscriptionRunner(EngineConfiguration configuration, TimeSpan timeout, int maxOutputChars = DefaultMaxOutputChars)
        {
            if (configuration == null) throw new ArgumentNullException(nameof(configuration));
            if (timeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(timeout));
            if (maxOutputChars <= 0) throw new ArgumentOutOfRangeException(nameof(maxOutputChars));
            this.configuration = configuration;
            this.timeout = timeout;
            this.maxOutputChars = maxOutputChars;
        }

        internal TranscriptionResult Run(string wavPath, CancellationToken cancel) => RunCore(wavPath, cancel, false);

        // The same run at below-normal priority, for the live transcript preview: it must never starve the interface (the pill's
        // measurements of the chat go stale when the processor is saturated, which hides the pill) or the final transcription.
        internal TranscriptionResult RunBackground(string wavPath, CancellationToken cancel) => RunCore(wavPath, cancel, true);

        // The live preview needs speed, not the final quality (only the final pass is ever inserted), so its passes use plain greedy decoding
        // instead of the configured beam search, and limit the audio context to the length of the clip (the engine otherwise always works on a
        // 30 second window, however short the audio). Any beam-size or best-of options in the configured arguments are replaced.
        internal static string PreviewArguments(string leadingArguments, double audioSeconds)
        {
            string[] tokens = (leadingArguments ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var kept = new List<string>();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] == "-bs" || tokens[i] == "-bo" || tokens[i] == "-ac") { i++; continue; }
                kept.Add(tokens[i]);
            }
            // 50 audio frames per second, a margin so the end of the clip is never cut, and never more than the engine's 30 second window.
            int context = (int)Math.Min(1500, Math.Max(256, Math.Ceiling(audioSeconds * 50) + 100));
            kept.Add("-bs"); kept.Add("1"); kept.Add("-bo"); kept.Add("1"); kept.Add("-ac"); kept.Add(context.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(" ", kept);
        }

        // The final pass with "Faster transcription" on: keeps the configured arguments and sets the audio window to the clip length plus a margin
        // (50 frames per second of audio, never more than the engine's 30 second window, never less than 256 frames). Clips longer than
        // maxSeconds, or a zero margin, get the arguments unchanged.
        internal static string FinalArguments(string leadingArguments, double audioSeconds, int marginSeconds, int maxSeconds)
        {
            string leading = (leadingArguments ?? string.Empty).Trim();
            if (marginSeconds <= 0 || audioSeconds > maxSeconds) return leading;
            string[] tokens = leading.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var kept = new List<string>();
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] == "-ac") { i++; continue; }
                kept.Add(tokens[i]);
            }
            int context = (int)Math.Min(1500, Math.Max(256, Math.Ceiling((audioSeconds + marginSeconds) * 50)));
            kept.Add("-ac"); kept.Add(context.ToString(System.Globalization.CultureInfo.InvariantCulture));
            return string.Join(" ", kept);
        }

        private TranscriptionResult RunCore(string wavPath, CancellationToken cancel, bool lowPriority)
        {
            EngineValidation validation = EngineValidator.Validate(configuration);
            if (!validation.IsOk) return Invalid(validation.Status + ": " + validation.Detail);
            if (EngineValidator.CheckPath(wavPath) != null) return Invalid("The audio path must be a normalized absolute local path.");
            if (!File.Exists(wavPath)) return Invalid("The audio file does not exist.");
            if (cancel.IsCancellationRequested) return new TranscriptionResult(TranscriptionStatus.Cancelled, string.Empty, "Cancelled before the engine started.", -1);

            string arguments = (configuration.LeadingArguments ?? string.Empty).Trim();
            if (lowPriority)
            {
                double seconds = 10;
                try { seconds = Math.Max(0, new FileInfo(wavPath).Length - 44) / (double)CaptureSession.BytesPerSecond; }
                catch (IOException) { }
                arguments = PreviewArguments(arguments, seconds);
            }
            else if (configuration.FastMarginSeconds > 0)
            {
                double seconds = double.MaxValue;
                try { seconds = Math.Max(0, new FileInfo(wavPath).Length - 44) / (double)CaptureSession.BytesPerSecond; }
                catch (IOException) { }
                arguments = FinalArguments(arguments, seconds, configuration.FastMarginSeconds, EngineConfiguration.FastMaximumSeconds);
            }
            arguments = (arguments.Length == 0 ? string.Empty : arguments + " ")
                + "-m \"" + configuration.ModelPath + "\" -f \"" + wavPath + "\" -l " + configuration.Language + " -nt -np";
            ProcessStartInfo start = new ProcessStartInfo(configuration.ExecutablePath, arguments)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            ProcessJob? job = null;
            Process? process = null;
            try
            {
                job = new ProcessJob();
                process = Process.Start(start);
                if (process == null) return Failed("The engine process did not start.", -1);
                if (lowPriority)
                {
                    try { process.PriorityClass = ProcessPriorityClass.BelowNormal; }
                    catch (Exception priorityError) when (priorityError is InvalidOperationException || priorityError is System.ComponentModel.Win32Exception || priorityError is NotSupportedException) { }
                }
                // A process that already exited cannot be assigned. A child it spawned before the assignment is not contained (known limitation).
                if (!job.Assign(process.Handle) && !SafeHasExited(process))
                {
                    Terminate(process, job);
                    return Failed("The engine process could not be contained.", -1);
                }

                Task<Drained> output = Task.Run(() => Drain(process.StandardOutput, maxOutputChars, false));
                Task<Drained> error = Task.Run(() => Drain(process.StandardError, 1, true));

                TranscriptionStatus? stopped = null;
                Stopwatch clock = Stopwatch.StartNew();
                while (!process.WaitForExit(PollMilliseconds))
                {
                    if (cancel.IsCancellationRequested) { stopped = TranscriptionStatus.Cancelled; break; }
                    if (clock.Elapsed >= timeout) { stopped = TranscriptionStatus.TimedOut; break; }
                }

                if (stopped.HasValue)
                {
                    if (!Terminate(process, job)) return Failed("The engine stop could not be confirmed.", -1);
                    DrainsFinished(output, error);
                    return new TranscriptionResult(stopped.Value, string.Empty,
                        stopped.Value == TranscriptionStatus.Cancelled ? "Cancelled; the engine was stopped." : "The engine did not finish in time and was stopped.", -1);
                }

                int exitCode = process.ExitCode;
                if (!DrainsFinished(output, error))
                {
                    // A process outside the job still holds a pipe; end ours and report the failure.
                    job.Dispose();
                    if (!DrainsFinished(output, error)) return Failed("The engine output did not close.", exitCode);
                }

                return Complete(exitCode, output.Result, error.Result);
            }
            catch (Exception error) when (error is InvalidOperationException || error is System.ComponentModel.Win32Exception || error is IOException)
            {
                return Failed("The engine could not be run: " + error.GetType().Name + ".", -1);
            }
            finally
            {
                if (process != null)
                {
                    if (!SafeHasExited(process)) Terminate(process, job);
                    process.Dispose();
                }
                if (job != null) job.Dispose();
            }
        }

        private static TranscriptionResult Invalid(string detail)
        {
            return new TranscriptionResult(TranscriptionStatus.InvalidRequest, string.Empty, detail, -1);
        }

        private static TranscriptionResult Failed(string detail, int exitCode)
        {
            return new TranscriptionResult(TranscriptionStatus.Failed, string.Empty, detail, exitCode);
        }

        internal static TranscriptionResult Complete(int exitCode, Drained output, Drained error)
        {
            // Neither a partial stdout read nor stderr content is trustworthy completion evidence.
            if (output.ReadFailed || error.ReadFailed) return Failed("The engine output could not be read completely.", exitCode);
            if (exitCode != 0) return Failed("The engine exited with code " + exitCode + ".", exitCode);
            if (output.Overflow) return new TranscriptionResult(TranscriptionStatus.OutputTooLarge, string.Empty, "The engine output exceeded the allowed size.", exitCode);
            string text = output.Text.Trim();
            if (text.Length == 0) return new TranscriptionResult(TranscriptionStatus.EmptyTranscript, string.Empty, "The engine reported success but produced no text.", exitCode);
            // The engine labels silence and noise instead of staying quiet ("[BLANK_AUDIO]", "(music)"). Those are not speech and must
            // never reach a chat draft; a recording with nothing else is reported as no recognized text.
            text = NonSpeechText.Strip(text);
            if (text.Length == 0) return new TranscriptionResult(TranscriptionStatus.EmptyTranscript, string.Empty, "The engine produced only non-speech annotations.", exitCode);
            return new TranscriptionResult(TranscriptionStatus.Succeeded, text, string.Empty, exitCode);
        }

        private static bool SafeHasExited(Process process)
        {
            try { return process.HasExited; }
            catch (InvalidOperationException) { return true; }
        }

        // Closing the job ends the whole process tree; Kill covers a process the job could not hold.
        private static bool Terminate(Process process, ProcessJob? job)
        {
            try { job?.Dispose(); } catch (Exception) { }
            try { if (!process.HasExited) process.Kill(); } catch (Exception error) when (error is InvalidOperationException || error is System.ComponentModel.Win32Exception) { }
            try { return process.WaitForExit(ExitWaitMilliseconds); }
            catch (Exception error) when (error is InvalidOperationException || error is System.ComponentModel.Win32Exception) { return false; }
        }

        private static bool DrainsFinished(Task<Drained> output, Task<Drained> error)
        {
            try { return Task.WaitAll(new Task[] { output, error }, DrainWaitMilliseconds); }
            catch (AggregateException) { return false; }
        }

        internal sealed class Drained
        {
            internal string Text = string.Empty;
            internal bool Overflow;
            internal bool ReadFailed;
        }

        // Reads to the end so the engine never blocks on a full pipe. Keeps the first limit characters, or the
        // last limit characters when keepTail is set; excess output is discarded and flagged.
        internal static Drained Drain(TextReader reader, int limit, bool keepTail)
        {
            StringBuilder text = new StringBuilder();
            Drained result = new Drained();
            char[] buffer = new char[4096];
            try
            {
                int count;
                while ((count = reader.Read(buffer, 0, buffer.Length)) > 0)
                {
                    if (keepTail)
                    {
                        text.Append(buffer, 0, count);
                        if (text.Length > limit) text.Remove(0, text.Length - limit);
                    }
                    else if (text.Length + count <= limit) text.Append(buffer, 0, count);
                    else result.Overflow = true;
                }
            }
            catch (Exception error) when (error is IOException || error is ObjectDisposedException || error is InvalidOperationException)
            { result.ReadFailed = true; }
            result.Text = text.ToString();
            return result;
        }
    }
}
