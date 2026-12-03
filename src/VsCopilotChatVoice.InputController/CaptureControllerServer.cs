#nullable enable
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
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
        // The chat window (HWND) this recording belongs to, or 0 when none was given; insertion waits for it to be the foreground window.
        internal long WindowHandle;
        // Time since the Start command was accepted, for the start-to-ready timing in the log.
        internal readonly Stopwatch Age = Stopwatch.StartNew();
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

    // How long a finished transcript waits for the chat window to come back to the front before insertion is attempted anyway (and,
    // if that fails, the text goes to the recovery window). The pill says "Waiting for Visual Studio" meanwhile.
    internal const int ForegroundWaitMilliseconds = 60_000;
    private const int ForegroundPollMilliseconds = 250;

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    internal static bool IsForegroundWindow(long window) => GetForegroundWindow().ToInt64() == window;

    // Returns true when it had to wait. Insertion types or pastes into whatever window is in front, and never brings a window forward
    // itself, so the only safe thing to do while another window is in front is to wait for the user to come back. Cancellation (Esc)
    // ends the wait by throwing OperationCanceledException; a timeout simply returns, and the caller then attempts insertion once.
    internal static async Task<bool> WaitForForegroundAsync(Func<bool> isForeground, int timeoutMilliseconds, int pollMilliseconds, Action? onWaiting, CancellationToken cancel,
        Func<Task>? onPoll = null)
    {
        if (isForeground()) return false;
        onWaiting?.Invoke();
        var clock = Stopwatch.StartNew();
        while (!isForeground() && clock.ElapsedMilliseconds < timeoutMilliseconds)
        {
            await Task.Delay(pollMilliseconds, cancel).ConfigureAwait(false);
            if (onPoll != null && !isForeground()) await onPoll().ConfigureAwait(false);
        }
        return true;
    }

    // The shortest recording the engine can transcribe (whisper.cpp refuses less than one second of audio).
    internal static readonly TimeSpan MinimumTranscribableDuration = TimeSpan.FromMilliseconds(1000);

    // minimumDuration (default: disabled) ends a shorter recording as Cancelled with a too-short pill notice without running the
    // engine. trace receives content-free diagnostics only (generation, terminal state, status or exception type names).
    internal static async Task RunAsync(int owner, Func<RecordingOperation> recordingFactory, TranscriptionRunner? engine,
        CancellationToken cancel, Action ready, Action<Exception> failed, CapturePill? pill = null,
        TimeSpan minimumDuration = default, Action<string>? trace = null, ICaptureInsertion? insertion = null,
        Func<int, bool, RecordingOperation>? configuredRecordingFactory = null, Action? limitSignal = null, Func<long, bool>? isForeground = null, Func<TranscriptionRunner?>? engineProvider = null,
        Func<long, bool, Task<bool>>? bringForward = null, ForegroundAccess.KeyboardQuiet? keyboard = null, ControllerActivity? activity = null)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        using var connection = new InputControllerConnection(owner);
        await connection.BindAsync(pill != null ? InputMessageKind.CaptureWindowLevelsStyle : insertion != null ? InputMessageKind.CaptureWindowLevels : InputMessageKind.CaptureLevels,
            lifetime.Token, ready).ConfigureAwait(false);
        pill?.Prewarm();
        Request? active = null;
        long last = 0;
        if (activity != null) activity.IsBusy = () => active != null && !active.Completion.IsCompleted;
        try
        {
            while (!lifetime.IsCancellationRequested)
            {
                InputMessage command = await connection.ReadAsync(lifetime.Token).ConfigureAwait(false);
                if (command.Kind == InputMessageKind.PillStyle)
                {
                    pill?.SetStyle(command.PillStyle!);
                    continue;
                }
                if (active != null && (active.Retired || active.Completion.IsCompleted))
                {
                    await active.Completion.ConfigureAwait(false);
                    active.Dispose();
                    active = null;
                }
                if (command.Kind == InputMessageKind.Start && active == null && command.Generation > last)
                {
                    if (activity != null && !activity.TryBeginStart()) return;
                    try
                    {
                        last = command.Generation;
                        // The user's engine and model (Settings) must be valid at the moment of the start; otherwise nothing starts, and the pill says why.
                        TranscriptionRunner? runner = engineProvider != null ? engineProvider() : engine;
                        if (runner == null)
                        {
                            pill?.Begin(command.WindowHandle);
                            pill?.Fail(PillFailure.NotConfigured);
                            trace?.Invoke("capture-refused generation=" + last + " reason=TranscriptionNotSetUp");
                            await connection.SendAsync(InputMessageKind.Failed, last, lifetime.Token).ConfigureAwait(false);
                            continue;
                        }
                        bool prepared = true, pendingRecovery = false;
                        // Show the pill at once: preparing the chat can take seconds, and a pill that only appears afterwards looks like a
                        // flash (or nothing) when the start is abandoned. Any failure below is then shown on it.
                        pill?.Begin(command.WindowHandle);
                        if (insertion != null)
                        {
                            var prepareClock = Stopwatch.StartNew();
                            try { prepared = await insertion.PrepareAsync(last, command.WindowHandle, command.AutoSend, lifetime.Token).ConfigureAwait(false); pendingRecovery = !prepared; }
                            catch (Exception error) when (error is IOException || error is InvalidOperationException || error is UiaProviderException)
                            { failed(error); prepared = false; }
                            // Content-free timing so a slow start can be attributed (the owner waits a bounded time for Ready).
                            trace?.Invoke("capture-prepare generation=" + last + " ms=" + prepareClock.ElapsedMilliseconds + " prepared=" + prepared);
                        }
                        if (!prepared)
                        {
                            // A transcript from an earlier failed insertion is still waiting for Copy or Dismiss; say so instead of ignoring the press silently.
                            pill?.Fail(pendingRecovery ? PillFailure.RecoveryPending : PillFailure.StartFailed);
                            await connection.SendAsync(InputMessageKind.Failed, last, lifetime.Token).ConfigureAwait(false);
                            continue;
                        }
                        // The user's maximum recording length (10..300 s) arrives with Start; without one the controller's default applies.
                        RecordingOperation operation = (command.RecordSeconds > 0 || command.ComputerAudio) && configuredRecordingFactory != null
                            ? configuredRecordingFactory(command.RecordSeconds, command.ComputerAudio) : recordingFactory();
                        active = new Request(last, operation, lifetime.Token) { WindowHandle = command.WindowHandle ?? 0 };
                        // Opt-in live transcript: only with a pill to show it on. The recording keeps an in-memory copy for interim passes.
                        if (command.LivePreview && pill != null) active.Recording.Live = new LiveAudioBuffer(active.Recording.MaximumBytes);
                        trace?.Invoke("capture-start generation=" + last + " livePreview=" + (active.Recording.Live != null) + " autoSend=" + command.AutoSend +
                            " source=" + (command.ComputerAudio ? "computer-audio" : "microphone") + " limitSeconds=" + (command.RecordSeconds > 0 ? command.RecordSeconds.ToString() : "default") + " window=" + (command.WindowHandle.HasValue ? "yes" : "no"));
                        active.Completion = ExecuteAsync(active, connection, runner, lifetime.Token, failed, pill, minimumDuration, trace, insertion, limitSignal, isForeground, bringForward, keyboard);
                    }
                    finally { activity?.EndStart(); }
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
            if (activity != null) activity.IsBusy = null;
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
        CancellationToken lifetime, Action<Exception> failed, CapturePill? pill, TimeSpan minimumDuration, Action<string>? trace, ICaptureInsertion? insertion, Action? limitSignal = null, Func<long, bool>? isForeground = null,
        Func<long, bool, Task<bool>>? bringForward = null, ForegroundAccess.KeyboardQuiet? keyboard = null)
    {
        InputMessageKind terminal;
        PillFailure pillFailure = PillFailure.WorkerFailure;
        bool tooShort = false, inserted = false;
        string? transcript = null;
        string reason = "None";
        LiveAudioBuffer? live = request.Recording.Live;
        using LivePreview? preview = live != null && pill != null
            ? new LivePreview(live, request.Recording.Directory, engine.RunBackground, pill.Preview, request.Cancel.Token, trace) : null;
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
                    trace?.Invoke("capture-ready generation=" + request.Generation + " ms=" + request.Age.ElapsedMilliseconds);
                    connection.SendAsync(InputMessageKind.Ready, request.Generation, lifetime).GetAwaiter().GetResult();
                    connection.BeginLevels(request.Generation);
                    preview?.Begin();
                }
                else if (update.Kind == RecordingProgressKind.Level)
                {
                    pill?.Level(update.Level);
                    if (request.CanPublishLevel) connection.PublishLevel(request.Generation, update.Level);
                }
                else if (update.Kind == RecordingProgressKind.Stopped)
                {
                    // End any interim pass first so the final pass has the engine (and the processor) to itself.
                    preview?.Stop();
                    // From here until the text is inserted, typing in another window keeps Visual Studio from being brought forward.
                    keyboard?.Begin();
                    tooShort = minimumDuration > TimeSpan.Zero && update.Capture != null && update.Capture.Duration < minimumDuration;
                    if (update.Capture != null)
                        trace?.Invoke("capture-stopped generation=" + request.Generation + " seconds=" + update.Capture.Duration.TotalSeconds.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) +
                            " reason=" + update.Capture.StopReason + " tooShort=" + tooShort);
                    if (!tooShort) pill?.Transcribing();
                    // The recording ended by itself at the maximum length (not by the user): beep, say so on the pill, and make sure the
                    // text is inserted but never sent, because the sentence may be cut off.
                    if (!tooShort && update.Capture != null && update.Capture.StopReason != CaptureStopReason.Requested)
                    {
                        trace?.Invoke("capture-limit-reached generation=" + request.Generation + " seconds=" + (int)update.Capture.Duration.TotalSeconds);
                        try { limitSignal?.Invoke(); } catch (Exception) { }
                        pill?.LimitReached();
                        try { insertion?.SuppressSendAsync(request.Generation).GetAwaiter().GetResult(); }
                        catch (Exception error) when (error is IOException || error is InvalidOperationException || error is ObjectDisposedException)
                        { trace?.Invoke("limit-suppress-send-failed error=" + error.GetType().Name); }
                    }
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
                    // The text is ready. If the chat window is not in front (the user went to another window), wait for them to come
                    // back instead of sending the text to recovery at once; the pill says what is going on.
                    if (isForeground != null && request.WindowHandle > 0)
                    {
                        long window = request.WindowHandle;
                        // With the "bring Visual Studio to the front" setting on, the chat window is brought forward (and restored if minimized)
                        // when the user is not working elsewhere; otherwise, or if that did not work, the wait below applies as before.
                        if (bringForward != null && !isForeground(window))
                        {
                            try { await bringForward(window, true).ConfigureAwait(false); }
                            catch (OperationCanceledException) { throw; }
                            catch (Exception error) when (error is InvalidOperationException || error is System.ComponentModel.Win32Exception)
                            { trace?.Invoke("capture-bring-forward-failed reason=" + error.GetType().Name); }
                        }
                        var waitClock = Stopwatch.StartNew();
                        bool waited = await WaitForForegroundAsync(() => isForeground(window), ForegroundWaitMilliseconds, ForegroundPollMilliseconds, () =>
                        {
                            trace?.Invoke("capture-waiting-for-window generation=" + request.Generation);
                            pill?.WaitingForWindow();
                        }, request.Cancel.Token, bringForward == null ? (Func<Task>?)null : async () =>
                        {
                            // While the user is busy elsewhere, ask again as soon as they have been idle long enough.
                            try { await bringForward(window, false).ConfigureAwait(false); }
                            catch (Exception error) when (error is InvalidOperationException || error is System.ComponentModel.Win32Exception) { }
                        }).ConfigureAwait(false);
                        if (waited)
                            trace?.Invoke("capture-window-wait-ended generation=" + request.Generation + " ms=" + waitClock.ElapsedMilliseconds + " foreground=" + isForeground(window));
                    }
                    // The transcript is ready and insertion starts: the pill stops saying "Transcribing" (and "Waiting") and says "Inserting".
                    pill?.Committing();
                    inserted = await insertion.CompleteAsync(request.Generation, transcript!, request.Cancel.Token, request.AdmitInsertion, phase =>
                    {
                        trace?.Invoke("capture-phase generation=" + request.Generation + " phase=" + phase);
                        if (phase == "Sending") pill?.Sending();
                    }).ConfigureAwait(false);
                    if (!inserted) { terminal = InputMessageKind.Failed; reason = "InsertionRecovery"; pillFailure = PillFailure.RecoveryPending; }
                }
                catch (OperationCanceledException) when (request.Cancel.IsCancellationRequested) { terminal = InputMessageKind.Cancelled; reason = "CancelledBeforeInsertion"; }
                catch (Exception error) when (error is IOException || error is InvalidOperationException || error is UiaProviderException)
                { failed(error); terminal = InputMessageKind.Failed; reason = "InsertionUnavailable"; pillFailure = PillFailure.WorkerFailure; }
                // A cancellation (for example the Exp window losing focus) that arrives after insertion failed must not destroy the
                // retained recovery: that would silently discard the user's transcript. Only the user's Copy/Dismiss resolves it.
                bool recoveryRetained = !inserted && terminal == InputMessageKind.Failed && pillFailure == PillFailure.RecoveryPending &&
                    await insertion.RecoveryPendingAsync(request.Generation).ConfigureAwait(false);
                if (!inserted && terminal == InputMessageKind.Failed && !recoveryRetained && pillFailure == PillFailure.RecoveryPending)
                {
                    pillFailure = PillFailure.WorkerFailure;
                    trace?.Invoke("capture-recovery-not-retained generation=" + request.Generation);
                }
                if (request.Seal() && !recoveryRetained)
                { terminal = InputMessageKind.Cancelled; reason = "CancelledBeforeInsertion"; await insertion.CancelAsync(request.Generation).ConfigureAwait(false); }
            }
            else await insertion.CancelAsync(request.Generation).ConfigureAwait(false);
        }
        transcript = null;
        keyboard?.End();
        trace?.Invoke("capture-terminal generation=" + request.Generation + " terminal=" + terminal + " reason=" + reason + " pillFailure=" + pillFailure);
        if (terminal == InputMessageKind.Complete)
        {
            if (inserted) pill?.Inserted();
            else pill?.Complete();
        }
        else if (terminal == InputMessageKind.Cancelled)
        {
            if (tooShort && !request.Cancel.IsCancellationRequested) pill?.Fail(PillFailure.TooShort);
            else pill?.Cancel();
        }
        else pill?.Fail(pillFailure == PillFailure.None ? PillFailure.WorkerFailure : pillFailure); // None (a successful transcription) must never reach Fail, or the pill stays on "Transcribing".
        request.Retired = true;
        if (!lifetime.IsCancellationRequested) await connection.SendAsync(terminal, request.Generation, lifetime).ConfigureAwait(false);
    }
}

// Whether the controller has work it must not lose: a recording, transcription or insertion in progress, or a failed insertion whose text is
// held for the person's Copy or Dismiss. Used to stop the controller only when it is idle after the extension asks it to (the chat is gone).
internal sealed class ControllerActivity
{
    private readonly object admission = new object();
    private bool preparing, stopping;
    private long version;
    internal Func<bool>? IsBusy { get; set; }
    internal Func<Task<bool>>? HasPendingWork { get; set; }

    internal bool TryBeginStart()
    {
        lock (admission)
        {
            if (stopping) return false;
            preparing = true;
            version++;
            return true;
        }
    }

    internal void EndStart()
    {
        lock (admission) preparing = false;
    }

    internal async Task<bool> TryStopAsync(Func<bool> stopRequested, Action stop)
    {
        long observed;
        lock (admission)
        {
            if (stopping || !stopRequested() || preparing || IsBusy?.Invoke() == true) return false;
            observed = version;
        }
        Func<Task<bool>>? pending = HasPendingWork;
        if (pending != null && await pending().ConfigureAwait(false)) return false;
        lock (admission)
        {
            // A start may have prepared and finished while the dispatcher checked recovery; its result is stale even if idle again.
            if (stopping || observed != version || !stopRequested() || preparing || IsBusy?.Invoke() == true) return false;
            stopping = true;
            stop();
            return true;
        }
    }
}
