#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.History;

internal enum ReplyReaderSignalKind { Acknowledged, Completed, Failed }

internal readonly struct ReplyReaderSignal
{
    internal ReplyReaderSignal(ReplyReaderSignalKind kind, long generation, long commandId = 0,
        ReplyPlaybackAction action = ReplyPlaybackAction.None)
    {
        if (!Enum.IsDefined(typeof(ReplyReaderSignalKind), kind) || generation <= 0 || commandId < 0 ||
            !Enum.IsDefined(typeof(ReplyPlaybackAction), action) ||
            (kind == ReplyReaderSignalKind.Acknowledged && (commandId == 0 || action == ReplyPlaybackAction.None)) ||
            (kind != ReplyReaderSignalKind.Acknowledged && (commandId != 0 || action != ReplyPlaybackAction.None)))
            throw new ArgumentException("A valid correlated reader signal is required.");
        Kind = kind; Generation = generation; CommandId = commandId; Action = action;
    }
    internal ReplyReaderSignalKind Kind { get; }
    internal long Generation { get; }
    internal long CommandId { get; }
    internal ReplyPlaybackAction Action { get; }
}

// Bind these operations to reader entry points, and publish only their verified states, not task submission.
internal interface IReplyPlaybackReader
{
    CapturedConversationIdentity Origin { get; }
    event Action<ReplyReaderSignal> Changed;
    void Start(CapturedReply reply, ReplyPlaybackDecision command);
    void Pause(ReplyPlaybackDecision command);
    void Resume(ReplyPlaybackDecision command);
    void Stop(ReplyPlaybackDecision command);
}

internal sealed class ReplyPolicyDriver : IDisposable
{
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly CapturedConversationIdentity origin;
    private readonly IReplyPlaybackReader reader;
    private readonly ReplyPlaybackPolicy policy;
    private readonly Queue<ReplyPlaybackDecision> commands = new Queue<ReplyPlaybackDecision>();
    private readonly Queue<ReplyReaderSignal> signals = new Queue<ReplyReaderSignal>();
    private ReplyPlaybackDecision? sent;
    private long readerGeneration;
    private bool pumping, closing, disposed, verifiedStopped = true;

    private ReplyPolicyDriver(CapturedConversationIdentity origin, IReplyPlaybackClock clock, IReplyPlaybackReader reader)
    {
        this.origin = origin ?? throw new ArgumentNullException(nameof(origin));
        this.reader = reader ?? throw new ArgumentNullException(nameof(reader));
        if (reader.Origin == null || !origin.Matches(reader.Origin)) throw new ArgumentException("The reader belongs to another conversation.");
        policy = new ReplyPlaybackPolicy(origin, clock);
        thread.Enter();
        reader.Changed += OnSignal;
    }

    internal static ReplyPolicyDriver? Create(string? optIn, CapturedConversationIdentity origin,
        IReplyPlaybackClock clock, IReplyPlaybackReader reader) =>
        optIn == "1" ? new ReplyPolicyDriver(origin, clock, reader) : null;

    internal ReplyPlaybackPhase Phase { get { thread.Enter(); return policy.Phase; } }
    internal CapturedReplySnapshot History { get { thread.Enter(); return policy.History; } }
    internal bool ReaderStopped { get { thread.Enter(); return verifiedStopped; } }
    internal bool ReadAloudStopped { get { thread.Enter(); return policy.ReadAloudStopped; } }
    internal bool CaptureHeld { get { thread.Enter(); return policy.CaptureHeld; } }
    internal bool IsClosed { get { thread.Enter(); return disposed; } }
    internal ReplyPlaybackDecision? LastDecision { get; private set; }
    internal string? Failure { get; private set; }

    private void Enter()
    {
        thread.Enter();
        if (disposed || closing) throw new ObjectDisposedException(nameof(ReplyPolicyDriver));
    }

    internal CaptureReplyResult Receive(CapturedReplyInput input)
    {
        Enter();
        ReplyPlaybackDecision decision = policy.Receive(input);
        CaptureReplyResult result = decision.Admission ?? throw new InvalidOperationException("Reply admission was not returned.");
        Pump(decision);
        return result;
    }

    internal void SetSpeaker(bool enabled) { Enter(); Pump(policy.SetSpeaker(enabled)); }
    internal void SetPolicy(ReplyQueuePolicy value) { Enter(); Pump(policy.SetPolicy(value)); }
    internal void PlayLatest() { Enter(); Pump(policy.PlayLatest()); }
    internal void Pause() { Enter(); Pump(policy.Pause()); }
    internal void Resume() { Enter(); Pump(policy.Resume()); }
    internal void Stop() { Enter(); Pump(policy.Stop()); }
    internal void RequestReadAloudStop(long generation) { Enter(); Pump(policy.RequestReadAloudStop(generation)); }
    internal void ReadAloudStopAcknowledged(long generation, bool stopped) { Enter(); Pump(policy.ReadAloudStopAcknowledged(generation, stopped)); }
    internal void ObserveCapture(InputGestureDecision signal, bool stopped) { Enter(); Pump(policy.ObserveCapture(signal, stopped)); }
    internal void ResetFailure(bool verifiedStopped)
    {
        Enter();
        ReplyPlaybackDecision decision = policy.ResetFailure(verifiedStopped);
        if (decision.Reason == "ReaderFailureReset") { Failure = null; sent = null; this.verifiedStopped = verifiedStopped; }
        Pump(decision);
    }

    // Clears a reader failure when the reader is verified silent; used only for an explicit user request to play again.
    internal bool RecoverFailure(bool readerQuiet)
    {
        Enter();
        if (policy.Phase != ReplyPlaybackPhase.Failed) return false;
        ResetFailure(verifiedStopped || readerQuiet);
        return policy.Phase == ReplyPlaybackPhase.Stopped;
    }

    internal void Tick()
    {
        thread.Enter();
        if (!disposed) Pump(policy.Tick());
    }

    private void OnSignal(ReplyReaderSignal signal)
    {
        thread.Enter();
        if (disposed) return;
        if (signals.Count >= 128) throw new InvalidOperationException("The reader signal queue exceeded its bound.");
        signals.Enqueue(signal);
        Pump(null);
    }

    private void Pump(ReplyPlaybackDecision? decision)
    {
        if (decision != null) Enqueue(decision);
        if (pumping) return;
        pumping = true;
        try
        {
            int iterations = 0;
            while (!disposed && (commands.Count != 0 || signals.Count != 0))
            {
                if (++iterations > 512) throw new InvalidOperationException("Reader callbacks did not settle within the dispatch bound.");
                if (commands.Count != 0) Dispatch(commands.Dequeue());
                else Handle(signals.Dequeue());
                if (closing && policy.Phase == ReplyPlaybackPhase.Stopped) Detach();
            }
        }
        finally { pumping = false; }
    }

    private void Enqueue(ReplyPlaybackDecision decision)
    {
        if (commands.Count >= 128) throw new InvalidOperationException("The reader command queue exceeded its bound.");
        commands.Enqueue(decision);
    }

    private void Dispatch(ReplyPlaybackDecision decision)
    {
        LastDecision = decision;
        if (decision.Reason == "ReaderTimeout" || decision.Reason == "ReaderStopTimeout") Failure = decision.Reason;
        if (decision.Action == ReplyPlaybackAction.None || !policy.IsCurrentCommand(decision)) return;
        if (reader.Origin == null || !origin.Matches(reader.Origin))
        {
            Failure = "ReaderOriginChanged";
            if (decision.Action != ReplyPlaybackAction.Stop) Enqueue(policy.ReaderFailed(decision.Generation));
            return;
        }
        sent = decision; readerGeneration = decision.Generation;
        try
        {
            switch (decision.Action)
            {
                case ReplyPlaybackAction.Start:
                    verifiedStopped = false;
                    CapturedReply reply = policy.Current ?? throw new InvalidOperationException("The selected reply was not retained.");
                    reader.Start(reply, decision); break;
                case ReplyPlaybackAction.Pause: reader.Pause(decision); break;
                case ReplyPlaybackAction.Resume: verifiedStopped = false; reader.Resume(decision); break;
                case ReplyPlaybackAction.Stop: reader.Stop(decision); break;
                default: throw new InvalidOperationException("Unknown reader operation.");
            }
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is TimeoutException)
        {
            Failure = "ReaderCommandFailed";
            Enqueue(policy.ReaderFailed(decision.Generation));
        }
    }

    private void Handle(ReplyReaderSignal signal)
    {
        if (reader.Origin == null || !origin.Matches(reader.Origin))
        {
            Failure = "ReaderOriginChanged";
            Enqueue(policy.ReaderFailed(readerGeneration));
            return;
        }
        ReplyPlaybackDecision decision;
        if (signal.Kind == ReplyReaderSignalKind.Acknowledged)
        {
            bool matchesSent = sent != null && signal.CommandId == sent.CommandId && signal.Generation == sent.Generation &&
                signal.Action == sent.Action;
            if (!matchesSent || !policy.IsCurrentCommand(sent!))
            {
                // A Stop that finished after its deadline still proves the reader is silent, so a later explicit Play can recover.
                if (matchesSent && signal.Action == ReplyPlaybackAction.Stop) { sent = null; verifiedStopped = true; }
                Pump(policy.Tick());
                return;
            }
            sent = null;
            if (signal.Action == ReplyPlaybackAction.Stop) verifiedStopped = true;
            decision = policy.Acknowledge(signal.CommandId);
        }
        else if (signal.Kind == ReplyReaderSignalKind.Completed)
        {
            decision = policy.Complete(signal.Generation);
            if (signal.Generation == readerGeneration && decision.Reason != "LateCompletion") verifiedStopped = true;
        }
        else
        {
            decision = policy.ReaderFailed(signal.Generation);
            if (decision.Reason != "LateFailure") Failure = "ReaderFailed";
        }
        Enqueue(decision);
        if (closing && verifiedStopped && policy.Phase == ReplyPlaybackPhase.Failed) Detach();
    }

    public void Dispose()
    {
        thread.Enter();
        if (disposed || closing) return;
        closing = true;
        if (verifiedStopped && policy.Phase == ReplyPlaybackPhase.Failed) { Detach(); return; }
        Pump(policy.Stop());
        if (!disposed && policy.Phase == ReplyPlaybackPhase.Stopped) Detach();
    }

    // The external host calls this only after disposing its speech instance, including a timed-out Stop.
    internal void ReaderDisposed() => DetachForRetirement();

    // Detach UI policy before dispatcher shutdown; this does not acknowledge worker retirement.
    internal void DetachForRetirement()
    {
        thread.Enter();
        if (disposed) return;
        if (!closing) throw new InvalidOperationException("Reader shutdown has not been requested.");
        Detach();
    }

    private void Detach()
    {
        disposed = true;
        reader.Changed -= OnSignal;
        commands.Clear(); signals.Clear(); sent = null;
        policy.Dispose();
    }
}