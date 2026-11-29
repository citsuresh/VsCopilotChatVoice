#nullable enable
using System;
using System.Globalization;
using System.Threading;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.Transcription;

namespace VsCopilotChatVoice.VoiceRunner
{
    // Turns capture/transcription progress into pill host protocol lines (see PillHostProtocol). Only request ids and
    // enumeration names are ever written; a transcript never reaches the pill. One request is active at a time, and a
    // terminal line (cancel, fail, complete, clipboard) ends it. If the host pipe fails the bridge stops writing and
    // reports HostLost; it never throws for a lost host.
    internal sealed class PillRunnerBridge
    {
        private readonly Action<string> send;
        private Guid active = Guid.Empty;

        internal PillRunnerBridge(Action<string> send)
        {
            this.send = send ?? throw new ArgumentNullException(nameof(send));
        }

        internal Guid ActiveRequest => active;
        internal bool HostLost { get; private set; }

        // Engine problems have no pill text of their own: a missing or unusable model keeps the model notices, anything
        // else about the engine, language or arguments is reported as a transcription failure.
        internal static PillFailure FailureFor(EngineValidationStatus status)
        {
            switch (status)
            {
                case EngineValidationStatus.ModelNotConfigured:
                case EngineValidationStatus.ModelMissing: return PillFailure.ModelMissing;
                case EngineValidationStatus.ModelInvalid: return PillFailure.ModelInvalid;
                default: return PillFailure.WorkerFailure;
            }
        }

        // Succeeded and Cancelled are not failures and map to None.
        internal static PillFailure FailureFor(TranscriptionStatus status)
        {
            switch (status)
            {
                case TranscriptionStatus.Succeeded:
                case TranscriptionStatus.Cancelled: return PillFailure.None;
                case TranscriptionStatus.TimedOut: return PillFailure.Timeout;
                case TranscriptionStatus.EmptyTranscript: return PillFailure.NoRecognizedText;
                case TranscriptionStatus.OutputTooLarge: return PillFailure.OutputTooLarge;
                default: return PillFailure.WorkerFailure;
            }
        }

        // Shows a notice (no request) when the engine configuration is not usable; returns true when it was rejected.
        internal bool RejectInvalidEngine(EngineValidation validation)
        {
            if (validation == null) throw new ArgumentNullException(nameof(validation));
            if (validation.IsOk) return false;
            Write("reject " + FailureFor(validation.Status));
            return true;
        }

        // Returns Guid.Empty and sends nothing while another request is active.
        internal Guid Begin(PillHint hint)
        {
            if (active != Guid.Empty) return Guid.Empty;
            active = Guid.NewGuid();
            Write(hint == PillHint.None ? "start " + active.ToString("D") : "start " + active.ToString("D") + " " + hint);
            return active;
        }

        internal bool Ready() => Step("ready");

        internal bool Transcribing() => Step("transcribing");

        internal bool Committing() => Step("committing");

        // The recording ended at the user's maximum length (sent after Transcribing; the pill shows it while transcribing).
        internal bool LimitReached() => Step("limit");

        // The text is ready but the chat window is not in front, so insertion is waiting for the user to return.
        internal bool WaitingForWindow() => Step("waiting");

        // The text is in the chat box and the send is being pressed ("Send after inserting").
        internal bool Sending() => Step("sending");

        internal bool Level(double level)
        {
            if (active == Guid.Empty) return false;
            if (double.IsNaN(level) || level < 0) level = 0;
            if (level > 1) level = 1;
            Write("level " + level.ToString("0.###", CultureInfo.InvariantCulture));
            return true;
        }

        // The opt-in interim transcript for the active request (normalized and bounded by the protocol). False when nothing was sent.
        internal bool Preview(string? text)
        {
            if (active == Guid.Empty || !PillPreviewText.TryBuildLine(active, text, out string line)) return false;
            Write(line);
            return true;
        }

        internal bool Cancel() => End("cancel");

        internal bool Complete() => End("complete");

        internal bool Inserted() => End("inserted");

        internal bool Clipboard() => End("clipboard");

        internal bool Fail(PillFailure failure)
        {
            if (failure == PillFailure.None) throw new ArgumentOutOfRangeException(nameof(failure));
            return End("fail", failure.ToString());
        }

        internal TranscriptionResult Record(RecordingOperation recording, Func<string, CancellationToken, TranscriptionResult> run,
            Action<RecordingProgress> progress, CancellationToken cancel)
        {
            if (recording == null) throw new ArgumentNullException(nameof(recording));
            if (run == null) throw new ArgumentNullException(nameof(run));
            if (progress == null) throw new ArgumentNullException(nameof(progress));
            if (active == Guid.Empty) throw new InvalidOperationException("No recording request is active.");
            try
            {
                TranscriptionResult result = recording.Run((wave, token) =>
                {
                    Transcribing();
                    return run(wave, token);
                }, progress, cancel);
                cancel.ThrowIfCancellationRequested();
                ReportOutcome(result);
                if (result.Status == TranscriptionStatus.Succeeded) Complete();
                return result;
            }
            catch (OperationCanceledException) { Cancel(); throw; }
            catch (Exception error) when (RecordingHygiene.IsDeviceFailure(error) || error is UnauthorizedAccessException || error is AggregateException)
            {
                Fail(error is AggregateException ? PillFailure.WorkerFailure : PillFailure.DeviceLost);
                throw;
            }
        }

        // Runs one transcription for the active request and reports the outcome. Success moves the pill to Committing and
        // leaves the request open for the caller to finish with Complete, Clipboard or Fail; every other outcome ends it.
        internal TranscriptionResult Transcribe(Func<string, CancellationToken, TranscriptionResult> run, string wavPath, CancellationToken cancel)
        {
            if (run == null) throw new ArgumentNullException(nameof(run));
            if (active == Guid.Empty) return new TranscriptionResult(TranscriptionStatus.InvalidRequest, string.Empty, "No request is active.", -1);
            Transcribing();
            TranscriptionResult result;
            try
            {
                result = run(wavPath, cancel);
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                result = new TranscriptionResult(TranscriptionStatus.Cancelled, string.Empty, "The transcription was cancelled.", -1);
            }
            catch (Exception)
            {
                result = new TranscriptionResult(TranscriptionStatus.Failed, string.Empty, "The transcription runner failed.", -1);
            }

            ReportOutcome(result);
            return result;
        }

        private void ReportOutcome(TranscriptionResult result)
        {
            if (result.Status == TranscriptionStatus.Succeeded) Committing();
            else if (result.Status == TranscriptionStatus.Cancelled) Cancel();
            else Fail(FailureFor(result.Status));
        }

        private bool Step(string verb)
        {
            if (active == Guid.Empty) return false;
            Write(verb + " " + active.ToString("D"));
            return true;
        }

        private bool End(string verb, string? argument = null)
        {
            if (active == Guid.Empty) return false;
            Write(verb + " " + active.ToString("D") + (argument == null ? string.Empty : " " + argument));
            active = Guid.Empty;
            return true;
        }

        private void Write(string line)
        {
            if (HostLost) return;
            try
            {
                send(line);
            }
            catch (Exception)
            {
                HostLost = true;
            }
        }
    }
}
