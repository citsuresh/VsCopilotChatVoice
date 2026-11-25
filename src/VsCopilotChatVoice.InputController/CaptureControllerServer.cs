#nullable enable
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.VoiceRunner;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InputController;

internal static class CaptureControllerServer
{
    private sealed class Request : IDisposable
    {
        internal readonly long Generation;
        internal readonly RecordingOperation Recording;
        internal readonly CancellationTokenSource Cancel;
        internal Task Completion = Task.CompletedTask;
        internal volatile bool Retired;
        private int terminalState, stop;
        internal Request(long generation, RecordingOperation recording, CancellationToken lifetime)
        { Generation = generation; Recording = recording; Cancel = CancellationTokenSource.CreateLinkedTokenSource(lifetime); }
        internal bool StopOnce()
        {
            if (Volatile.Read(ref terminalState) != 0 || Interlocked.Exchange(ref stop, 1) != 0) return false;
            Recording.Stop();
            return true;
        }
        internal bool CancelOnce()
        {
            if (Interlocked.CompareExchange(ref terminalState, 2, 0) != 0) return false;
            Cancel.Cancel();
            return true;
        }
        internal bool Seal() => Interlocked.CompareExchange(ref terminalState, 1, 0) == 2 || Cancel.IsCancellationRequested;
        internal bool AdmitInsertion() => Interlocked.CompareExchange(ref terminalState, 1, 0) == 0 && !Cancel.IsCancellationRequested;
        internal bool CanPublishLevel => Volatile.Read(ref stop) == 0 && Volatile.Read(ref terminalState) == 0 && !Cancel.IsCancellationRequested;
        public void Dispose() => Cancel.Dispose();
    }

    // The shortest recording the engine can transcribe (whisper.cpp refuses less than one second of audio).
    internal static readonly TimeSpan MinimumTranscribableDuration = TimeSpan.FromMilliseconds(1000);

    // minimumDuration (default: disabled) ends a shorter recording as Cancelled with a too-short pill notice without running the
    // engine. trace receives content-free diagnostics only (generation, terminal state, status or exception type names).
    internal static async Task RunAsync(int owner, Func<RecordingOperation> recordingFactory, TranscriptionRunner engine,
        CancellationToken cancel, Action ready, Action<Exception> failed, CapturePill? pill = null,
        TimeSpan minimumDuration = default, Action<string>? trace = null, ICaptureInsertion? insertion = null)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        using var connection = new InputControllerConnection(owner);
        await connection.BindAsync(pill == null && insertion == null ? InputMessageKind.CaptureLevels : InputMessageKind.CaptureWindowLevels,
            lifetime.Token, ready).ConfigureAwait(false);
        pill?.Prewarm();
        Request? active = null;
        long last = 0;
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                InputMessage command = await connection.ReadAsync(lifetime.Token).ConfigureAwait(false);
                if (active != null && (active.Retired || active.Completion.IsCompleted))
                {
                    await active.Completion.ConfigureAwait(false);
                    active.Dispose();
                    active = null;
                }
                if (command.Kind == InputMessageKind.Start && active == null && command.Generation > last)
                {
                    last = command.Generation;
                    bool prepared = true;
                    if (insertion != null)
                    {
                        try { prepared = await insertion.PrepareAsync(last, command.WindowHandle, lifetime.Token).ConfigureAwait(false); }
                        catch (Exception error) when (error is IOException || error is InvalidOperationException || error is UiaProviderException)
                        { failed(error); prepared = false; }
                    }
                    if (!prepared)
                    {
                        await connection.SendAsync(InputMessageKind.Failed, last, lifetime.Token).ConfigureAwait(false);
                        continue;
                    }
                    active = new Request(last, recordingFactory(), lifetime.Token);
                    pill?.Begin(command.WindowHandle);
                    active.Completion = ExecuteAsync(active, connection, engine, lifetime.Token, failed, pill, minimumDuration, trace, insertion);
                }
                else if (active != null && command.Generation == active.Generation && command.Kind == InputMessageKind.Stop && active.StopOnce())
                { connection.EndLevels(active.Generation); continue; }
                else if (active != null && command.Generation == active.Generation && command.Kind == InputMessageKind.Cancel && active.CancelOnce())
                { connection.EndLevels(active.Generation); pill?.Cancel(); continue; }
                else await connection.SendAsync(InputMessageKind.Ignored, command.Generation, lifetime.Token).ConfigureAwait(false);
            }
        }
        finally
        {
            lifetime.Cancel();
            pill?.Dispose();
            if (active != null)
            {
                active.Cancel.Cancel();
                try { await active.Completion.ConfigureAwait(false); }
                finally { active.Dispose(); }
            }
        }
    }

    private static async Task ExecuteAsync(Request request, InputControllerConnection connection, TranscriptionRunner engine,
        CancellationToken lifetime, Action<Exception> failed, CapturePill? pill, TimeSpan minimumDuration, Action<string>? trace, ICaptureInsertion? insertion)
    {
        InputMessageKind terminal;
        PillFailure pillFailure = PillFailure.WorkerFailure;
        bool tooShort = false;
        string? transcript = null;
        string reason = "None";
        try
        {
            TranscriptionResult result = await Task.Factory.StartNew(() => request.Recording.Run((wave, token) =>
                tooShort ? new TranscriptionResult(TranscriptionStatus.Cancelled, string.Empty, "The recording was too short.", -1) : engine.Run(wave, token),
                update =>
            {
                if (request.Cancel.IsCancellationRequested) return;
                if (update.Kind == RecordingProgressKind.Ready)
                {
                    pill?.Ready();
                    connection.SendAsync(InputMessageKind.Ready, request.Generation, lifetime).GetAwaiter().GetResult();
                    connection.BeginLevels(request.Generation);
                }
                else if (update.Kind == RecordingProgressKind.Level)
                {
                    pill?.Level(update.Level);
                    if (request.CanPublishLevel) connection.PublishLevel(request.Generation, update.Level);
                }
                else if (update.Kind == RecordingProgressKind.Stopped)
                {
                    tooShort = minimumDuration > TimeSpan.Zero && update.Capture != null && update.Capture.Duration < minimumDuration;
                    if (!tooShort) pill?.Transcribing();
                    connection.SendAsync(InputMessageKind.Stopped, request.Generation, lifetime).GetAwaiter().GetResult();
                }
            }, request.Cancel.Token), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default).ConfigureAwait(false);
            terminal = request.Cancel.IsCancellationRequested || result.Status == TranscriptionStatus.Cancelled ? InputMessageKind.Cancelled :
                result.Status == TranscriptionStatus.Succeeded ? InputMessageKind.Complete : InputMessageKind.Failed;
            pillFailure = PillRunnerBridge.FailureFor(result.Status);
            reason = tooShort ? "TooShort" : result.Status.ToString();
            if (terminal == InputMessageKind.Complete) transcript = result.Text;
            if (terminal == InputMessageKind.Failed) failed(new IOException("External transcription failed: " + result.Status + "."));
        }
        catch (OperationCanceledException) when (request.Cancel.IsCancellationRequested) { terminal = InputMessageKind.Cancelled; reason = "Cancelled"; }
        catch (Exception error) when (RecordingHygiene.IsDeviceFailure(error) || error is UnauthorizedAccessException || error is AggregateException)
        {
            failed(error); terminal = InputMessageKind.Failed; reason = error.GetType().Name;
            pillFailure = error is AggregateException ? PillFailure.WorkerFailure : PillFailure.DeviceLost;
        }
        if ((insertion == null || terminal != InputMessageKind.Complete) && request.Seal() && terminal != InputMessageKind.Failed)
            terminal = InputMessageKind.Cancelled;
        if (insertion != null)
        {
            if (terminal == InputMessageKind.Complete)
            {
                try
                {
                    bool inserted = await insertion.CompleteAsync(request.Generation, transcript!, request.Cancel.Token, request.AdmitInsertion).ConfigureAwait(false);
                    if (!inserted) { terminal = InputMessageKind.Failed; reason = "InsertionRecovery"; }
                }
                catch (OperationCanceledException) when (request.Cancel.IsCancellationRequested) { terminal = InputMessageKind.Cancelled; reason = "CancelledBeforeInsertion"; }
                catch (Exception error) when (error is IOException || error is InvalidOperationException || error is UiaProviderException)
                { failed(error); terminal = InputMessageKind.Failed; reason = "InsertionUnavailable"; }
                if (request.Seal())
                { terminal = InputMessageKind.Cancelled; reason = "CancelledBeforeInsertion"; await insertion.CancelAsync(request.Generation).ConfigureAwait(false); }
            }
            else await insertion.CancelAsync(request.Generation).ConfigureAwait(false);
        }
        transcript = null;
        trace?.Invoke("capture-terminal generation=" + request.Generation + " terminal=" + terminal + " reason=" + reason);
        if (terminal == InputMessageKind.Complete) pill?.Complete();
        else if (terminal == InputMessageKind.Cancelled)
        {
            if (tooShort && !request.Cancel.IsCancellationRequested) pill?.Fail(PillFailure.TooShort);
            else pill?.Cancel();
        }
        else pill?.Fail(pillFailure);
        request.Retired = true;
        if (!lifetime.IsCancellationRequested) await connection.SendAsync(terminal, request.Generation, lifetime).ConfigureAwait(false);
    }
}