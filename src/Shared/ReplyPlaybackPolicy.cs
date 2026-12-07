#nullable enable
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.History;

internal enum ReplyQueuePolicy { FinishCurrentThenLatest, SwitchImmediately, ReadAll }
internal enum ReplyPlaybackPhase { Stopped, Starting, Playing, Pausing, Paused, Resuming, Stopping, Failed }
internal enum ReplyPlaybackAction { None, Start, Pause, Resume, Stop }

internal interface IReplyPlaybackClock
{
    TimeSpan Now { get; }
}

internal sealed class ReplyPlaybackDecision
{
    internal ReplyPlaybackDecision(ReplyPlaybackAction action, long commandId, long generation,
        string? replyId, string reason, CaptureReplyResult? admission = null, string[]? skipped = null)
    {
        Action = action; CommandId = commandId; Generation = generation; ReplyId = replyId;
        Reason = reason; Admission = admission; SkippedReplyIds = Array.AsReadOnly(skipped ?? Array.Empty<string>());
    }

    internal ReplyPlaybackAction Action { get; }
    internal long CommandId { get; }
    internal long Generation { get; }
    internal string? ReplyId { get; }
    internal string Reason { get; }
    internal CaptureReplyResult? Admission { get; }
    internal ReadOnlyCollection<string> SkippedReplyIds { get; }
    public override string ToString() => Action + ":" + Reason;
}

// Decisions only. A future reader adapter must acknowledge commands; no reader, speech or clock implementation is owned here.
internal sealed class ReplyPlaybackPolicy : IDisposable
{
    internal static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(5);
    internal static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(20);
    // Stop waits for the speech worker to exit (up to 2 s graceful, then kill and 2 s more) and for audio to be restored.
    internal static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(15);
    private readonly CapturedReplyCatalog catalog;
    private readonly IReplyPlaybackClock clock;
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly List<CapturedReply> pending = new List<CapturedReply>();
    private CapturedReply? current;
    private long sequence, commandId, generation, captureGeneration;
    private TimeSpan lastTime, deadline;
    private bool speaker, userPaused, captureHeld, captureRetired, captureStopped, afterCapture,
        failed, disposed;

    internal ReplyPlaybackPolicy(CapturedConversationIdentity origin, IReplyPlaybackClock clock,
        ReplyQueuePolicy policy = ReplyQueuePolicy.FinishCurrentThenLatest)
    {
        ValidatePolicy(policy);
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        catalog = new CapturedReplyCatalog(origin);
        Policy = policy;
    }

    internal ReplyQueuePolicy Policy { get; private set; }
    internal ReplyPlaybackPhase Phase { get; private set; }
    internal bool SpeakerEnabled { get { Enter(); return speaker; } }
    internal bool CaptureHeld { get { Enter(); return captureHeld; } }
    internal bool ReadAloudStopped { get { Enter(); return captureStopped; } }
    internal CapturedReply? Current { get { Enter(); return current; } }
    internal CapturedReplySnapshot History { get { Enter(); return catalog.Snapshot(); } }
    internal ReadOnlyCollection<string> PendingReplyIds
    {
        get
        {
            Enter();
            return Array.AsReadOnly(pending.ConvertAll(reply => reply.ReplyId).ToArray());
        }
    }

    private void Enter()
    {
        thread.Enter();
        if (disposed) throw new ObjectDisposedException(nameof(ReplyPlaybackPolicy));
        TimeSpan now = clock.Now;
        if (now < TimeSpan.Zero || now < lastTime || now > TimeSpan.MaxValue - StartupTimeout)
            throw new InvalidOperationException("The playback clock must be monotonic and allow a bounded deadline.");
        lastTime = now;
    }

    private static void ValidatePolicy(ReplyQueuePolicy policy)
    {
        if (!Enum.IsDefined(typeof(ReplyQueuePolicy), policy)) throw new ArgumentOutOfRangeException(nameof(policy));
    }

    private ReplyPlaybackDecision None(string reason, CaptureReplyResult? admission = null) =>
        new ReplyPlaybackDecision(ReplyPlaybackAction.None, 0, generation, current?.ReplyId, reason, admission);

    private ReplyPlaybackDecision Command(ReplyPlaybackAction action, string reason,
        CaptureReplyResult? admission = null, string[]? skipped = null)
    {
        commandId = checked(++sequence);
        if (action == ReplyPlaybackAction.Start) generation = commandId;
        deadline = lastTime + (action == ReplyPlaybackAction.Start ? StartupTimeout :
            action == ReplyPlaybackAction.Stop ? StopTimeout : CommandTimeout);
        Phase = action switch
        {
            ReplyPlaybackAction.Start => ReplyPlaybackPhase.Starting,
            ReplyPlaybackAction.Pause => ReplyPlaybackPhase.Pausing,
            ReplyPlaybackAction.Resume => ReplyPlaybackPhase.Resuming,
            ReplyPlaybackAction.Stop => ReplyPlaybackPhase.Stopping,
            _ => throw new ArgumentOutOfRangeException(nameof(action))
        };
        return new ReplyPlaybackDecision(action, commandId, generation, current?.ReplyId, reason, admission, skipped);
    }

    private ReplyPlaybackDecision Drive(string reason, CaptureReplyResult? admission = null)
    {
        if (!speaker || userPaused || captureHeld || afterCapture || failed || Phase != ReplyPlaybackPhase.Stopped || pending.Count == 0)
            return None(failed ? "ReaderFailure" : captureHeld ? "Dictating" : afterCapture ? "AwaitingPostCaptureReply" :
                userPaused ? "Paused" : reason, admission);
        int index = Policy == ReplyQueuePolicy.ReadAll ? 0 : pending.Count - 1;
        string[] skipped = pending.GetRange(0, index).ConvertAll(reply => reply.ReplyId).ToArray();
        current = pending[index];
        pending.RemoveRange(0, index + 1);
        return Command(ReplyPlaybackAction.Start, reason, admission, skipped);
    }

    internal ReplyPlaybackDecision Receive(CapturedReplyInput input)
    {
        Enter();
        CaptureReplyResult result = catalog.Capture(input);
        if (result != CaptureReplyResult.Added) return None(result.ToString(), result);
        CapturedReplySnapshot snapshot = catalog.Snapshot();
        if (!speaker) return None("SpeakerOff", result);
        pending.Add(snapshot.Replies[snapshot.Replies.Count - 1]);
        if (!captureHeld) afterCapture = false;
        // A newer reply ends a user pause: the paused reading is stale once a newer reply exists, and holding the new reply behind it meant
        // nothing was read until the person pressed Resume. The paused reading is stopped and the newest pending reply starts.
        if (userPaused)
        {
            userPaused = false;
            if (current != null && Phase != ReplyPlaybackPhase.Stopping && Phase != ReplyPlaybackPhase.Failed && !failed)
                return Command(ReplyPlaybackAction.Stop, "NewerReplyAfterPause", result);
        }
        if (Policy == ReplyQueuePolicy.SwitchImmediately && current != null && Phase != ReplyPlaybackPhase.Stopping && !failed)
            return Command(ReplyPlaybackAction.Stop, "NewerReply", result);
        return Drive("NewReply", result);
    }

    internal ReplyPlaybackDecision SetSpeaker(bool enabled)
    {
        Enter();
        if (speaker == enabled) return None("SpeakerUnchanged");
        speaker = enabled;
        if (enabled) return None("SpeakerOnForFutureReplies");
        pending.Clear(); userPaused = false;
        return StopCurrent("SpeakerOff");
    }

    // Explicit local enable/replay only; refreshing a stored preference must not replay history.
    internal ReplyPlaybackDecision PlayLatest()
    {
        Enter();
        if (!speaker || captureHeld || failed) return None(failed ? "ReaderFailure" : captureHeld ? "Dictating" : "SpeakerOff");
        CapturedReplySnapshot snapshot = catalog.Snapshot();
        if (snapshot.Replies.Count == 0) return None("NoCapturedReply");
        if (Phase != ReplyPlaybackPhase.Stopped && Phase != ReplyPlaybackPhase.Stopping) return None("ReaderBusy");
        pending.Clear(); userPaused = false; afterCapture = false;
        pending.Add(snapshot.Replies[snapshot.Replies.Count - 1]);
        if (Phase == ReplyPlaybackPhase.Stopping) return None("ExplicitLatestAfterStop");
        return Drive("ExplicitLatest");
    }

    internal ReplyPlaybackDecision SetPolicy(ReplyQueuePolicy policy)
    {
        Enter(); ValidatePolicy(policy);
        Policy = policy;
        if (policy == ReplyQueuePolicy.SwitchImmediately && pending.Count != 0 && current != null &&
            Phase != ReplyPlaybackPhase.Stopping && !failed)
            return Command(ReplyPlaybackAction.Stop, "PolicyChanged");
        return Drive("PolicyChanged");
    }

    internal ReplyPlaybackDecision Pause()
    {
        Enter(); userPaused = true;
        if (Phase == ReplyPlaybackPhase.Playing) return Command(ReplyPlaybackAction.Pause, "UserPause");
        return None("UserPause");
    }

    internal ReplyPlaybackDecision Resume()
    {
        Enter();
        if (!speaker || captureHeld || failed) return None(failed ? "ReaderFailure" : captureHeld ? "Dictating" : "SpeakerOff");
        userPaused = false; afterCapture = false;
        if (Phase == ReplyPlaybackPhase.Paused) return Command(ReplyPlaybackAction.Resume, "UserResume");
        return Drive("UserResume");
    }

    internal ReplyPlaybackDecision Stop()
    {
        Enter(); pending.Clear(); userPaused = false;
        return StopCurrent("UserStop");
    }

    private ReplyPlaybackDecision StopCurrent(string reason)
    {
        if (Phase == ReplyPlaybackPhase.Failed || Phase == ReplyPlaybackPhase.Stopping) return None(reason);
        if (current != null) return Command(ReplyPlaybackAction.Stop, reason);
        commandId = 0; generation = checked(++sequence);
        Phase = failed ? ReplyPlaybackPhase.Failed : ReplyPlaybackPhase.Stopped;
        return None(reason);
    }

    internal bool IsCurrentCommand(ReplyPlaybackDecision decision)
    {
        Enter();
        if (decision == null) throw new ArgumentNullException(nameof(decision));
        if (commandId == 0 || decision.CommandId != commandId || decision.Generation != generation ||
            current == null || decision.ReplyId != current.ReplyId || lastTime >= deadline) return false;
        bool matches = decision.Action switch
        {
            ReplyPlaybackAction.Start => Phase == ReplyPlaybackPhase.Starting,
            ReplyPlaybackAction.Pause => Phase == ReplyPlaybackPhase.Pausing,
            ReplyPlaybackAction.Resume => Phase == ReplyPlaybackPhase.Resuming,
            ReplyPlaybackAction.Stop => Phase == ReplyPlaybackPhase.Stopping,
            _ => false
        };
        return matches && ((decision.Action != ReplyPlaybackAction.Start && decision.Action != ReplyPlaybackAction.Resume) ||
            (speaker && !captureHeld && !afterCapture && !failed));
    }

    internal ReplyPlaybackDecision Acknowledge(long acknowledgedCommand)
    {
        Enter();
        if (acknowledgedCommand <= 0 || commandId != acknowledgedCommand || Phase == ReplyPlaybackPhase.Failed)
            return None("LateAcknowledgement");
        if (lastTime >= deadline) return Expire();
        commandId = 0;
        switch (Phase)
        {
            case ReplyPlaybackPhase.Starting:
            case ReplyPlaybackPhase.Resuming:
                Phase = ReplyPlaybackPhase.Playing;
                return userPaused ? Command(ReplyPlaybackAction.Pause, "UserPause") : None("Playing");
            case ReplyPlaybackPhase.Pausing:
                Phase = ReplyPlaybackPhase.Paused;
                return userPaused ? None("Paused") : Command(ReplyPlaybackAction.Resume, "UserResume");
            case ReplyPlaybackPhase.Stopping:
                current = null;
                Phase = failed ? ReplyPlaybackPhase.Failed : ReplyPlaybackPhase.Stopped;
                return Drive("ReaderStopped");
            default:
                return None("LateAcknowledgement");
        }
    }

    internal ReplyPlaybackDecision Complete(long completedGeneration)
    {
        Enter();
        if (completedGeneration != generation || current == null || Phase == ReplyPlaybackPhase.Stopped ||
            Phase == ReplyPlaybackPhase.Stopping || Phase == ReplyPlaybackPhase.Failed)
            return None("LateCompletion");
        commandId = 0; current = null; Phase = ReplyPlaybackPhase.Stopped;
        return Drive("ReplyCompleted");
    }

    internal ReplyPlaybackDecision ReaderFailed(long failedGeneration)
    {
        Enter();
        if (failedGeneration != generation || current == null) return None("LateFailure");
        failed = true; pending.Clear();
        return StopCurrent("ReaderFailure");
    }

    internal ReplyPlaybackDecision Tick()
    {
        Enter();
        return commandId != 0 && lastTime >= deadline ? Expire() : None("NoDeadlineExpired");
    }

    private ReplyPlaybackDecision Expire()
    {
        failed = true; pending.Clear();
        if (Phase != ReplyPlaybackPhase.Stopping) return Command(ReplyPlaybackAction.Stop, "ReaderTimeout");
        commandId = 0; Phase = ReplyPlaybackPhase.Failed;
        return None("ReaderStopTimeout");
    }

    internal ReplyPlaybackDecision ResetFailure(bool readerStopped)
    {
        Enter();
        if (!readerStopped) return None("ReadAloudStopRequired");
        if (!failed) return None("NoReaderFailure");
        failed = false; current = null; pending.Clear(); commandId = 0;
        if (captureRetired) { captureHeld = false; captureStopped = true; }
        generation = checked(++sequence); Phase = ReplyPlaybackPhase.Stopped;
        return None("ReaderFailureReset");
    }

    internal ReplyPlaybackDecision RequestReadAloudStop(long requestedCaptureGeneration)
    {
        Enter();
        if (requestedCaptureGeneration <= 0) throw new ArgumentOutOfRangeException(nameof(requestedCaptureGeneration));
        if (requestedCaptureGeneration <= captureGeneration) return None("LateCaptureRequest");
        captureGeneration = requestedCaptureGeneration; captureRetired = false; captureStopped = false;
        captureHeld = true; afterCapture = true; pending.Clear();
        return StopCurrent("ReadAloudStopRequired");
    }

    internal ReplyPlaybackDecision ReadAloudStopAcknowledged(long acknowledgedCaptureGeneration, bool stopped)
    {
        Enter();
        if (acknowledgedCaptureGeneration != captureGeneration || acknowledgedCaptureGeneration <= 0 || captureRetired)
            return None("LateReadAloudStop");
        if (!stopped)
        {
            failed = true; pending.Clear();
            return StopCurrent("ReadAloudStopFailed");
        }
        captureStopped = true; commandId = 0; current = null;
        generation = checked(++sequence);
        Phase = failed ? ReplyPlaybackPhase.Failed : ReplyPlaybackPhase.Stopped;
        return None("ReadAloudStopped");
    }

    internal ReplyPlaybackDecision ObserveCapture(InputGestureDecision signal, bool readAloudStopped)
    {
        Enter();
        if (!Enum.IsDefined(typeof(GestureState), signal.State)) throw new ArgumentOutOfRangeException(nameof(signal));
        if (signal.Generation > captureGeneration)
        {
            captureGeneration = signal.Generation; captureRetired = false; captureStopped = false;
            captureHeld = true; afterCapture = true; failed = true; pending.Clear();
            return StopCurrent("UnpreparedCaptureSignal");
        }
        if (signal.Generation != captureGeneration || signal.Generation <= 0 || captureRetired)
            return None("LateCaptureSignal");
        if (readAloudStopped && !captureStopped)
        {
            captureStopped = true; current = null; commandId = 0; generation = checked(++sequence);
            Phase = failed ? ReplyPlaybackPhase.Failed : ReplyPlaybackPhase.Stopped;
        }
        if (signal.State == GestureState.Transcribing || signal.State == GestureState.Idle)
        {
            captureHeld = !captureStopped; captureRetired = true;
            if (!captureStopped) { failed = true; return StopCurrent("ReadAloudStopUnverified"); }
            return None("CaptureRetiredNoAutomaticResume");
        }
        captureHeld = true;
        return captureStopped ? None("Dictating") : StopCurrent("ReadAloudStopRequired");
    }

    internal ReplyPlaybackDecision Clear()
    {
        Enter(); catalog.Clear(); pending.Clear(); userPaused = false;
        return StopCurrent("HistoryCleared");
    }

    public void Dispose()
    {
        thread.Enter();
        if (disposed) return;
        disposed = true; pending.Clear(); current = null; catalog.Dispose();
        commandId = 0; generation = checked(++sequence); Phase = ReplyPlaybackPhase.Stopped;
    }
}