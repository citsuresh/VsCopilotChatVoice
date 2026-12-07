using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using ReadAlongTrial;
using VsCopilotChatVoice.History;
using VsCopilotChatVoice.Monitor;

// All policy callbacks and actual-controller observations belong to the injected dispatcher.
#pragma warning disable VSTHRD001, VSTHRD003, VSTHRD010, VSTHRD109

namespace VsCopilotChatVoice.VisualStudio;

internal sealed class NativeReplyPlayback : IReplyPlaybackReader, IDisposable
{
    private sealed class Clock : IReplyPlaybackClock
    {
        private readonly Stopwatch watch = Stopwatch.StartNew();
        public TimeSpan Now => watch.Elapsed;
    }

    private readonly Dispatcher dispatcher;
    private readonly Func<CapturedReply, CancellationToken, Task<NativeReaderView>> present;
    private readonly Action<Exception> report;
    private readonly CancellationTokenSource lifetime;
    private readonly Dictionary<string, CapturedReply> replies = new Dictionary<string, CapturedReply>(StringComparer.Ordinal);
    private readonly IDisposable captureRegistration;
    private readonly ReplyPolicyDriver driver;
    private NativeReaderView? view;
    private NativeReaderView? stoppingView;
    private CapturedReply? displayedReply;
    private CancellationTokenSource? commandCancellation;
    private ReplyPlaybackDecision? command;
    private long generation;
    private bool speaker, disposed, retiring, handlingState;
    private Task stopping = Task.CompletedTask;
    private Task retirement = Task.CompletedTask;
    private string? reportedFailure;

    internal NativeReplyPlayback(Dispatcher dispatcher, CapturedConversationIdentity origin,
        Func<CapturedReply, CancellationToken, Task<NativeReaderView>> present,
        Action<Exception> report, CancellationToken cancellation)
    {
        dispatcher.VerifyAccess();
        this.dispatcher = dispatcher;
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        this.present = present ?? throw new ArgumentNullException(nameof(present));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        driver = ReplyPolicyDriver.Create("1", origin, new Clock(), this)!;
        captureRegistration = ReadAloudCaptureStop.Register(StopForCaptureAsync);
    }

    public CapturedConversationIdentity Origin { get; }
    public event Action<ReplyReaderSignal>? Changed;
    internal ReplyPlaybackPhase Phase { get { dispatcher.VerifyAccess(); return driver.Phase; } }

    // Replies handed over before they were finished: blocks appended to them are applied to the reply being shown, when it is shown.
    private ReplyStreamRegistry? streams;
    internal ReplyStreamRegistry? Streams
    {
        get { dispatcher.VerifyAccess(); return streams; }
        set
        {
            VerifyAlive();
            if (streams != null) streams.Changed -= OnStreamChanged;
            streams = value;
            if (streams != null) streams.Changed += OnStreamChanged;
        }
    }

    private void OnStreamChanged(string replyId)
    {
        if (disposed || retiring || view == null || view.IsDisposed || displayedReply?.ReplyId != replyId) return;
        try { SyncStream(view, replyId); }
        catch (Exception error) { report(error); }
    }

    // Brings the shown reply up to date with its stream: opens streaming on the view once, appends what it has not seen, closes when finished.
    private void SyncStream(NativeReaderView selected, string replyId)
    {
        if (streams == null || !streams.TryGet(replyId, out IReadOnlyList<ReceivedReplyBlock> appended, out bool closed)) return;
        if (!selected.StreamBegun)
        {
            if (closed && appended.Count == 0) return;
            selected.BeginStream();
        }
        if (appended.Count > selected.StreamApplied)
        {
            var missing = new ReceivedReplyBlock[appended.Count - selected.StreamApplied];
            for (int i = 0; i < missing.Length; i++) missing[i] = appended[selected.StreamApplied + i];
            selected.AppendBlocks(missing);
        }
        if (closed) selected.EndStream();
    }

    internal void Receive(CapturedReply reply, bool allowAutomatic = true)
    {
        VerifyAlive();
        if (replies.TryGetValue(reply.ReplyId, out CapturedReply? previous))
        {
            if (!ReferenceEquals(previous, reply)) throw new InvalidOperationException("A retained reply identity changed.");
            return;
        }
        if (replies.Count >= CapturedReplyCatalog.MaxReplies) throw new InvalidOperationException("The native reply queue reached its bound.");
        replies.Add(reply.ReplyId, reply);
        try
        {
            driver.SetSpeaker(allowAutomatic && speaker && !ReadAloudCaptureStop.IsCaptureHeld);
            CaptureReplyResult result = driver.Receive(new CapturedReplyInput
            {
                Origin = Origin, ReplyId = reply.ReplyId, Completed = true,
                Detailed = Blocks(reply.Detailed), Concise = reply.Concise == null ? null : Blocks(reply.Concise), Metadata = reply.Metadata
            });
            if (result != CaptureReplyResult.Added) throw new InvalidOperationException("Native policy admission failed: " + result + ".");
            if (!allowAutomatic) driver.SetSpeaker(speaker && !ReadAloudCaptureStop.IsCaptureHeld);
            ReportFailure();
        }
        catch { replies.Remove(reply.ReplyId); throw; }
    }

    private static ReplyBlock[] Blocks(IReadOnlyList<CapturedReplyBlock> values)
    {
        var result = new ReplyBlock[values.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = new ReplyBlock { Id = values[i].Id, Kind = values[i].Kind, Text = values[i].Text, Number = values[i].Number };
        return result;
    }

    internal void SetPreferences(bool enabled, ReplyQueuePolicy policy, bool replayLatest = false)
    {
        VerifyAlive();
        bool reenabled = enabled && !speaker;
        speaker = enabled;
        driver.SetSpeaker(enabled && !ReadAloudCaptureStop.IsCaptureHeld);
        driver.SetPolicy(policy);
        if (reenabled && !replayLatest && !ReadAloudCaptureStop.IsCaptureHeld) RecoverFailure("read-aloud on");
        if (enabled && replayLatest && !ReadAloudCaptureStop.IsCaptureHeld)
        {
            RecoverFailure("replay latest");
            driver.PlayLatest();
        }
        if (!enabled) DetachView();
        ReportFailure();
    }

    internal void Tick() { VerifyAlive(); driver.Tick(); ReportFailure(); }
    internal Task StopAsync() { VerifyAlive(); driver.Stop(); return stopping; }

    private Task StopForCaptureAsync()
    {
        dispatcher.VerifyAccess();
        if (disposed) return stopping;
        driver.SetSpeaker(false);
        return stopping;
    }

    public void Start(CapturedReply reply, ReplyPlaybackDecision decision) => Submit(decision, async token =>
    {
        CapturedReply retained = replies[reply.ReplyId];
        NativeReaderView selected = await present(retained, token).ConfigureAwait(false);
        await dispatcher.InvokeAsync(() =>
        {
            token.ThrowIfCancellationRequested();
            if (disposed || !ReferenceEquals(command, decision)) throw new OperationCanceledException("Native playback was superseded.");
            if (ReadAloudCaptureStop.IsCaptureHeld) throw new InvalidOperationException("Native playback is held for capture.");
            AttachView(selected);
            displayedReply = retained;
        }).Task.ConfigureAwait(false);
        Task? playback = null;
        await dispatcher.InvokeAsync(() =>
        {
            token.ThrowIfCancellationRequested();
            if (disposed || !ReferenceEquals(command, decision)) throw new OperationCanceledException("Native playback was superseded.");
            if (!selected.CanPlay) throw new InvalidOperationException("The native frame cannot acknowledge playback.");
            SyncStream(selected, retained.ReplyId);
            playback = selected.Controller.PlayAsync();
        }).Task.ConfigureAwait(false);
        if (playback != null) await playback.ConfigureAwait(false);
    });

    public void Pause(ReplyPlaybackDecision decision) => Submit(decision, async token =>
    {
        Task? pause = null;
        await dispatcher.InvokeAsync(() => { token.ThrowIfCancellationRequested(); pause = RequireView().Controller.PauseAsync(); }).Task.ConfigureAwait(false);
        await pause!.ConfigureAwait(false);
    });

    public void Resume(ReplyPlaybackDecision decision) => Submit(decision, async token =>
    {
        Task? resume = null;
        await dispatcher.InvokeAsync(() => { token.ThrowIfCancellationRequested(); resume = RequireView().Controller.PlayAsync(); }).Task.ConfigureAwait(false);
        await resume!.ConfigureAwait(false);
    });

    public void Stop(ReplyPlaybackDecision decision)
    {
        NativeReaderView? owned = view;
        if (owned != null) stoppingView = owned;
        Task previousStop = stopping;
        Submit(decision, async token =>
        {
            Task? stop = null;
            await dispatcher.InvokeAsync(() => { token.ThrowIfCancellationRequested(); stop = owned?.StopAsync() ?? previousStop; }).Task.ConfigureAwait(false);
            await stop!.ConfigureAwait(false);
            await dispatcher.InvokeAsync(() =>
            {
                token.ThrowIfCancellationRequested();
                if (owned != null && !owned.IsDisposed && owned.Controller.Phase != ReaderPlaybackPhase.Stopped)
                    throw new InvalidOperationException(owned.Controller.Error ?? "The native reader did not remain stopped after retirement.");
            }).Task.ConfigureAwait(false);
        });
        stopping = commandWork;
    }

    private Task commandWork = Task.CompletedTask;
    private void Submit(ReplyPlaybackDecision decision, Func<CancellationToken, Task> operation)
    {
        VerifyAlive();
        commandCancellation?.Cancel();
        commandCancellation?.Dispose();
        commandCancellation = decision.Action == ReplyPlaybackAction.Stop ? new CancellationTokenSource() :
            CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        command = decision; generation = decision.Generation;
        Log("policy command: " + Describe(decision) + " view=" + (view != null));
        commandWork = ExecuteAsync(decision, commandCancellation.Token, operation);
    }

    private async Task ExecuteAsync(ReplyPlaybackDecision decision, CancellationToken token, Func<CancellationToken, Task> operation)
    {
        try
        {
            await operation(token).ConfigureAwait(false);
            await dispatcher.InvokeAsync(() =>
            {
                if (disposed || token.IsCancellationRequested || !ReferenceEquals(command, decision)) return;
                if (decision.Action == ReplyPlaybackAction.Stop && (view == null || view.Controller.Phase == ReaderPlaybackPhase.Stopped))
                    Acknowledge(decision);
                else OnState(view?.Controller);
            }).Task.ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested || disposed) { Log("policy command cancelled: " + Describe(decision)); }
        catch (Exception error)
        {
            Log("policy command failed: " + Describe(decision));
            report(error);
            if (disposed || token.IsCancellationRequested) return;
            await dispatcher.InvokeAsync(() =>
            {
                if (!disposed && ReferenceEquals(command, decision))
                {
                    command = null;
                    Changed?.Invoke(new ReplyReaderSignal(ReplyReaderSignalKind.Failed, decision.Generation));
                    ReportFailure();
                }
            }).Task.ConfigureAwait(false);
        }
    }

    private void AttachView(NativeReaderView selected)
    {
        if (ReferenceEquals(view, selected)) return;
        DetachView(); view = selected;
        selected.Controller.Changed += OnState;
        selected.PolicyTogglePlayback = TogglePolicyAsync;
        selected.PlaybackStopped = StopFromUser;
    }

    private void DetachView()
    {
        if (view == null) return;
        view.Controller.Changed -= OnState;
        view.PolicyTogglePlayback = null;
        view.PlaybackStopped = null;
        view = null;
    }

    private Task TogglePolicyAsync()
    {
        VerifyAlive();
        ReaderPlaybackPhase phase = RequireView().Controller.Phase;
        if (!speaker) Log("policy toggle with read-aloud off: reader=" + phase + " (direct)");
        if (!speaker)
            return phase == ReaderPlaybackPhase.Speaking ? RequireView().Controller.PauseAsync() : RequireView().Controller.PlayAsync();
        ReplyPlaybackDecision? before = command;
        string chosen = phase == ReaderPlaybackPhase.Speaking ? "Pause" :
            phase == ReaderPlaybackPhase.Paused && driver.Phase == ReplyPlaybackPhase.Paused ? "Resume" : "PlayLatest";
        Log("policy toggle: reader=" + phase + " policy=" + driver.Phase + " -> " + chosen + " pending=" + Describe(command));
        if (chosen == "Pause") driver.Pause();
        else if (chosen == "Resume") driver.Resume();
        else { RecoverFailure("play"); driver.PlayLatest(); }
        if (ReferenceEquals(before, command))
            Log("policy toggle issued no new command: policy=" + driver.Phase + " failure=" + (driver.Failure ?? "none"));
        ReportFailure();
        return commandWork;
    }

    // A failed Stop (late or unconfirmed) left the policy Failed, which ignored every later Play and new reply until the chat was reopened.
    // A user request to play again clears it once the reader is verified silent: its Stop was acknowledged late, or no command is
    // outstanding, every Stop has finished, and the shown reader is stopped.
    private void RecoverFailure(string trigger)
    {
        if (driver.Phase != ReplyPlaybackPhase.Failed) return;
        ReaderPlaybackPhase? shown = view?.Controller.Phase;
        bool quiet = command == null && stopping.IsCompleted &&
            (shown == null || shown == ReaderPlaybackPhase.Stopped || shown == ReaderPlaybackPhase.Finished);
        string failure = driver.Failure ?? "none";
        bool recovered = driver.RecoverFailure(quiet);
        Log("policy failure " + failure + " on " + trigger + ": " + (recovered ? "cleared" : "kept") +
            " verifiedStopped=" + driver.ReaderStopped + " quiet=" + quiet + " reader=" + (shown?.ToString() ?? "none"));
        if (recovered) reportedFailure = null;
    }

    private void StopFromUser()
    {
        Log("user stop: policy=" + driver.Phase + " pending=" + Describe(command) + " disposed=" + disposed + " retiring=" + retiring);
        if (!disposed && !retiring) driver.Stop();
    }

    private static void Log(string message) => ReaderSpeechBackend.Log?.Invoke(message);
    private static string Describe(ReplyPlaybackDecision? decision) =>
        decision == null ? "none" : decision.Action + "#" + decision.CommandId + "/g" + decision.Generation;

    private NativeReaderView RequireView() => view ?? throw new InvalidOperationException("The native reply view is unavailable.");
    internal bool IsDisplaying(CapturedReply reply)
    {
        VerifyAlive();
        return view != null && !view.IsDisposed && ReferenceEquals(displayedReply, reply);
    }

    internal void AttachManualView(NativeReaderView selected, CapturedReply reply)
    {
        VerifyAlive();
        if (driver.Phase != ReplyPlaybackPhase.Stopped || command != null)
            throw new InvalidOperationException("Manual reader attachment requires verified stopped playback.");
        if (!replies.TryGetValue(reply.ReplyId, out CapturedReply? retained) || !ReferenceEquals(retained, reply))
            throw new InvalidOperationException("The manual reply is not retained by this playback owner.");
        AttachView(selected);
        displayedReply = reply;
    }
    private void Acknowledge(ReplyPlaybackDecision decision)
    {
        command = null;
        Changed?.Invoke(new ReplyReaderSignal(ReplyReaderSignalKind.Acknowledged, decision.Generation, decision.CommandId, decision.Action));
    }

    private void OnState(ReaderPlaybackController? owner)
    {
        dispatcher.VerifyAccess();
        if (disposed || retiring || owner == null || handlingState || !ReferenceEquals(owner, view?.Controller)) return;
        handlingState = true;
        try
        {
            ReplyPlaybackDecision? pending = command;
            if (pending == null && driver.Phase == ReplyPlaybackPhase.Stopped) return;
            if (owner.Phase == ReaderPlaybackPhase.Error)
            {
                command = null;
                report(new InvalidOperationException(owner.Error ?? "Native reader playback failed."));
                Changed?.Invoke(new ReplyReaderSignal(ReplyReaderSignalKind.Failed, generation));
            }
            else if (owner.Phase == ReaderPlaybackPhase.Finished && pending?.Action != ReplyPlaybackAction.Stop)
            {
                command = null;
                Changed?.Invoke(new ReplyReaderSignal(ReplyReaderSignalKind.Completed, generation));
            }
            else if (pending != null && ((pending.Action == ReplyPlaybackAction.Start || pending.Action == ReplyPlaybackAction.Resume) &&
                owner.Phase == ReaderPlaybackPhase.Speaking || pending.Action == ReplyPlaybackAction.Pause && owner.Phase == ReaderPlaybackPhase.Paused))
                Acknowledge(pending);
            else if (pending == null && owner.Phase == ReaderPlaybackPhase.Paused) driver.Pause();
            ReportFailure();
        }
        finally { handlingState = false; }
    }

    private void ReportFailure()
    {
        if (driver.Failure == null || reportedFailure == driver.Failure) return;
        reportedFailure = driver.Failure;
        report(new InvalidOperationException("Native reply policy failed: " + driver.Failure + "."));
    }

    private void VerifyAlive()
    {
        dispatcher.VerifyAccess();
        if (disposed || retiring) throw new ObjectDisposedException(nameof(NativeReplyPlayback));
    }

    public void Dispose()
    {
        dispatcher.VerifyAccess();
        if (disposed || retiring) return;
        captureRegistration.Dispose();
        if (streams != null) { streams.Changed -= OnStreamChanged; streams = null; }
        driver.Dispose();
        retiring = true;
        lifetime.Cancel();
        commandCancellation?.Cancel();
        retirement = FinishDisposalAsync();
    }

    internal Task RetireAsync() { Dispose(); return retirement; }

    private async Task FinishDisposalAsync()
    {
        try
        {
            Task lastStop = RetireViewAsync(view);
            Task previousStop = ReferenceEquals(view, stoppingView) ? Task.CompletedTask : RetireViewAsync(stoppingView);
            disposed = true;
            DetachView(); stoppingView = null;
            driver.DetachForRetirement(); replies.Clear();
            await Task.WhenAll(previousStop, lastStop).ConfigureAwait(false);
        }
        catch (Exception error) { report(error); throw; }
        finally { commandCancellation?.Dispose(); lifetime.Dispose(); }
    }

    private static async Task RetireViewAsync(NativeReaderView? selected)
    {
        if (selected != null) await selected.RetirePlaybackAsync().ConfigureAwait(false);
    }
}