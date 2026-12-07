#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ReadAlongTrial;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.History;
using VsCopilotChatVoice.Settings;

internal static class ReplyPolicyRegressionTests
{
    private static int assertions;
    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        bool thrown = false;
        try { action(); }
        catch (T) { thrown = true; }
        Check(thrown, message);
    }

    private sealed class Clock : IReplyPlaybackClock
    {
        public TimeSpan Now { get; set; }
    }

    private sealed class Reader
    {
        internal bool Playing;
        internal long Generation;
        internal readonly List<string> Starts = new List<string>();
        internal void Apply(ReplyPlaybackDecision decision)
        {
            Check(decision.CommandId > 0 && decision.Generation > 0 && decision.ReplyId != null, "Uncorrelated reader command.");
            switch (decision.Action)
            {
                case ReplyPlaybackAction.Start:
                    Check(!Playing, "A new reply overlapped the old reader.");
                    Generation = decision.Generation; Starts.Add(decision.ReplyId!); Playing = true;
                    break;
                case ReplyPlaybackAction.Resume: Playing = true; break;
                case ReplyPlaybackAction.Pause:
                case ReplyPlaybackAction.Stop: Playing = false; break;
                default: throw new InvalidOperationException("An empty decision reached the reader.");
            }
        }
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly CapturedConversationIdentity Origin = new CapturedConversationIdentity(Guid.NewGuid(), Guid.NewGuid(), "synthetic-client");
        internal readonly Clock Clock = new Clock();
        internal readonly Reader Reader = new Reader();
        internal readonly ReplyPlaybackPolicy Model;
        internal Fixture(ReplyQueuePolicy policy = ReplyQueuePolicy.FinishCurrentThenLatest)
        {
            Model = new ReplyPlaybackPolicy(Origin, Clock, policy);
            Model.SetSpeaker(true);
        }
        internal CapturedReplyInput Input(string id, string text = "Synthetic reply.") => new CapturedReplyInput
        {
            Origin = Origin, ReplyId = id, Completed = true,
            Detailed = new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = text } }
        };
        internal ReplyPlaybackDecision Add(string id, string text = "Synthetic reply.") => Model.Receive(Input(id, text));
        internal void Settle(ReplyPlaybackDecision decision)
        {
            for (int i = 0; decision.Action != ReplyPlaybackAction.None; i++)
            {
                if (i == 4) throw new InvalidOperationException("Reader decisions did not settle.");
                Check(Model.IsCurrentCommand(decision), "Obsolete command reached the fake reader.");
                Reader.Apply(decision);
                decision = Model.Acknowledge(decision.CommandId);
            }
        }
        internal ReplyPlaybackDecision Finish()
        {
            Reader.Playing = false;
            return Model.Complete(Reader.Generation);
        }
        public void Dispose() => Model.Dispose();
    }

    private static void Queues()
    {
        foreach (ReplyQueuePolicy policy in Enum.GetValues(typeof(ReplyQueuePolicy)))
        {
            using var f = new Fixture(policy);
            f.Settle(f.Add("A"));
            ReplyPlaybackDecision b = f.Add("B"), c = f.Add("C");
            Check(f.Model.PendingReplyIds.SequenceEqual(new[] { "B", "C" }), "Pending history order changed.");
            if (policy == ReplyQueuePolicy.SwitchImmediately)
            {
                Check(b.Action == ReplyPlaybackAction.Stop && c.Action == ReplyPlaybackAction.None, "Rapid replies repeated a pending stop.");
                Check(f.Model.Complete(f.Reader.Generation).Reason == "LateCompletion", "Preempted completion advanced the queue.");
                f.Reader.Apply(b);
                ReplyPlaybackDecision next = f.Model.Acknowledge(b.CommandId);
                Check(next.ReplyId == "C" && next.SkippedReplyIds.SequenceEqual(new[] { "B" }), "Immediate policy chose an obsolete reply.");
                f.Settle(next);
            }
            else
            {
                Check(b.Action == ReplyPlaybackAction.None && c.Action == ReplyPlaybackAction.None, "Queued reply interrupted the current reader.");
                ReplyPlaybackDecision next = f.Finish();
                Check(next.ReplyId == (policy == ReplyQueuePolicy.ReadAll ? "B" : "C"), "Queue policy chose the wrong next reply.");
                Check(next.SkippedReplyIds.Count == (policy == ReplyQueuePolicy.ReadAll ? 0 : 1), "Skipped replies were not reported.");
                f.Settle(next);
                if (policy == ReplyQueuePolicy.ReadAll) f.Settle(f.Finish());
            }
            Check(f.Model.Current?.ReplyId == "C" && f.Model.History.Replies.Count == 3, "Policy discarded captured history.");
            f.Settle(f.Finish());
            Check(f.Model.Phase == ReplyPlaybackPhase.Stopped && !f.Reader.Playing, "End of queue did not stop.");
        }

        using (var f = new Fixture())
        {
            f.Settle(f.Add("A"));
            for (int i = 1; i <= 40; i++) Check(f.Add("R" + i).Action == ReplyPlaybackAction.None, "Finish-current interrupted during rapid arrivals.");
            ReplyPlaybackDecision newest = f.Finish();
            Check(newest.ReplyId == "R40" && newest.SkippedReplyIds.Count == 39, "Rapid replies did not coalesce at the playback boundary.");
            Check(newest.SkippedReplyIds[0] == "R1" && newest.SkippedReplyIds[38] == "R39", "Skip receipt lost order.");
            f.Settle(newest);
            Check(f.Model.History.Replies.Count == 41, "Coalescing evicted history.");
        }

        using (var f = new Fixture())
        {
            f.Settle(f.Add("A")); f.Add("B"); f.Add("C");
            Check(f.Model.SetPolicy(ReplyQueuePolicy.ReadAll).Action == ReplyPlaybackAction.None, "Read-all interrupted the current reply.");
            ReplyPlaybackDecision next = f.Finish();
            Check(next.ReplyId == "B" && next.SkippedReplyIds.Count == 0, "Switching policy lost deferred replies.");
            f.Settle(next); f.Add("D");
            ReplyPlaybackDecision stop = f.Model.SetPolicy(ReplyQueuePolicy.SwitchImmediately);
            Check(stop.Action == ReplyPlaybackAction.Stop, "Policy switch did not request immediate stop.");
            f.Model.SetPolicy(ReplyQueuePolicy.ReadAll);
            f.Reader.Apply(stop);
            next = f.Model.Acknowledge(stop.CommandId);
            Check(next.ReplyId == "C" && next.SkippedReplyIds.Count == 0, "Policy was frozen before the stop acknowledgement.");
            f.Settle(next); f.Settle(f.Finish());
            Check(f.Reader.Starts.SequenceEqual(new[] { "A", "B", "C", "D" }), "Mid-queue switching reordered read-all.");
        }
    }

    private static void AdmissionAndBounds()
    {
        using var f = new Fixture(ReplyQueuePolicy.ReadAll);
        f.Settle(f.Add("R0"));
        for (int i = 1; i < CapturedReplyCatalog.MaxReplies; i++)
        {
            Check(f.Add("R" + i).Admission == CaptureReplyResult.Added, "Capacity rejected a valid reply early.");
            Check(f.Add("R" + i).Admission == CaptureReplyResult.Duplicate, "Duplicate reply entered the queue twice.");
        }
        string[] before = f.Model.PendingReplyIds.ToArray();
        Check(f.Add("overflow").Admission == CaptureReplyResult.CapacityExceeded, "History overflow was not explicit.");
        Check(f.Add("R0").Admission == CaptureReplyResult.Duplicate, "Duplicate at capacity was rejected.");
        Check(f.Add("R0", "Different synthetic content.").Admission == CaptureReplyResult.ConflictingReplyId, "Conflicting stable identity was accepted.");
        Check(f.Model.PendingReplyIds.SequenceEqual(before) && f.Model.History.Replies.Count == 64, "Refused admission mutated the queue/history.");
        CapturedReplyInput wrong = f.Input("wrong");
        wrong.Origin = new CapturedConversationIdentity(Guid.NewGuid(), f.Origin.SessionId, f.Origin.ClientId);
        Throws<ArgumentException>(() => f.Model.Receive(wrong), "Wrong instance was accepted.");
        wrong = f.Input("partial"); wrong.Completed = false;
        Throws<ArgumentException>(() => f.Model.Receive(wrong), "Partial reply was accepted.");
        Throws<ArgumentOutOfRangeException>(() => f.Model.SetPolicy((ReplyQueuePolicy)99), "Unknown queue policy was accepted.");
        Throws<NotSupportedException>(() => ((IList<string>)f.Model.PendingReplyIds).Add("injected"), "Mutable queue snapshot escaped.");
        for (int i = 1; i < 64; i++)
        {
            ReplyPlaybackDecision next = f.Finish();
            Check(next.ReplyId == "R" + i && next.SkippedReplyIds.Count == 0, "Read-all dropped/reordered a reply.");
            f.Settle(next);
        }
        f.Settle(f.Finish());
        Check(f.Reader.Starts.Count == 64, "Read-all did not consume every accepted reply exactly once.");
        f.Model.Clear();
        Check(f.Model.History.Replies.Count == 0 && f.Model.PendingReplyIds.Count == 0, "Clear retained queued history.");
        f.Settle(f.Add("R0"));
        Check(f.Reader.Starts.Count == 65, "Cleared catalog could not accept the same ID in a new lifetime.");

        using var budget = new Fixture(ReplyQueuePolicy.ReadAll);
        string large = new string('s', CapturedReplyCatalog.MaxBlockTextUnits);
        for (int i = 0; i < 10; i++)
        {
            ReplyPlaybackDecision added = budget.Add("large" + i, large);
            Check(added.Admission == CaptureReplyResult.Added, "Exact text capacity was refused.");
            if (i == 0) budget.Settle(added);
        }
        Check(budget.Add("over-text", "s").Admission == CaptureReplyResult.CapacityExceeded, "Text-budget overflow entered playback.");
        Check(budget.Model.PendingReplyIds.Count == 9 && budget.Model.History.RetainedTextUnits == 1000000, "Text overflow partially mutated state.");
    }

    private static void ExplicitLatestReplay()
    {
        using var f = new Fixture();
        f.Model.SetSpeaker(false);
        f.Add("A");
        Check(f.Model.PlayLatest().Reason == "SpeakerOff" && f.Model.Phase == ReplyPlaybackPhase.Stopped,
            "Explicit latest bypassed Speaker Off.");
        f.Model.SetSpeaker(true);
        Check(f.Model.Phase == ReplyPlaybackPhase.Stopped && f.Model.PendingReplyIds.Count == 0,
            "Passive Speaker enable replayed history.");
        f.Settle(f.Model.PlayLatest());
        Check(f.Model.Current?.ReplyId == "A" && f.Model.Phase == ReplyPlaybackPhase.Playing,
            "Explicit latest did not start the retained reply.");
        ReplyPlaybackDecision stop = f.Model.SetSpeaker(false);
        f.Model.SetSpeaker(true);
        f.Add("B");
        ReplyPlaybackDecision deferred = f.Model.PlayLatest();
        Check(deferred.Action == ReplyPlaybackAction.None && deferred.Reason == "ExplicitLatestAfterStop" &&
            f.Model.PendingReplyIds.SequenceEqual(new[] { "B" }), "Rapid Speaker re-enable lost or prematurely dispatched latest replay.");
        f.Settle(stop);
        Check(f.Model.Current?.ReplyId == "B" && f.Model.Phase == ReplyPlaybackPhase.Playing,
            "Verified Stop did not release the deferred latest replay.");
        stop = f.Model.Stop();
        f.Model.PlayLatest();
        f.Model.SetSpeaker(false);
        f.Settle(stop);
        Check(f.Model.Phase == ReplyPlaybackPhase.Stopped && f.Model.PendingReplyIds.Count == 0,
            "Speaker Off did not cancel deferred explicit replay.");
    }

    private static void Automatic()
    {
        using var f = new Fixture();
        f.Model.SetSpeaker(false);
        Check(f.Add("off-history").Action == ReplyPlaybackAction.None, "Speaker Off scheduled playback.");
        Check(f.Model.SetSpeaker(true).Action == ReplyPlaybackAction.None && f.Model.PendingReplyIds.Count == 0, "Speaker On replayed old history.");
        ReplyPlaybackDecision start = f.Add("A");
        Check(f.Model.Phase == ReplyPlaybackPhase.Starting && start.Action == ReplyPlaybackAction.Start, "Automatic start was not acknowledged separately.");
        f.Model.Pause();
        f.Settle(start);
        Check(f.Model.Phase == ReplyPlaybackPhase.Paused && !f.Reader.Playing, "Pause during startup was lost.");
        // A newer reply ends the pause: the paused reading is stopped and the new reply is read (it used to wait behind the paused one).
        ReplyPlaybackDecision superseding = f.Add("B");
        Check(superseding.Action == ReplyPlaybackAction.Stop && superseding.Reason == "NewerReplyAfterPause", "A new reply did not end the user pause.");
        f.Settle(superseding);
        Check(f.Model.Current?.ReplyId == "B" && f.Model.Phase == ReplyPlaybackPhase.Playing && f.Reader.Playing, "The new reply was not read after the pause was ended.");
        long playingGeneration = f.Reader.Generation;
        f.Add("C");
        Check(f.Model.Current?.ReplyId == "B", "A later reply moved current playback while one was playing.");
        f.Settle(f.Model.Pause());
        Check(f.Model.Phase == ReplyPlaybackPhase.Paused, "A second pause was lost.");
        ReplyPlaybackDecision resume = f.Model.Resume();
        Check(resume.Action == ReplyPlaybackAction.Resume && resume.Generation == playingGeneration, "Resume restarted or changed reply generation.");
        f.Settle(resume);
        ReplyPlaybackDecision pause = f.Model.Pause();
        f.Model.Resume(); f.Settle(pause);
        Check(f.Model.Phase == ReplyPlaybackPhase.Playing, "Resume while pause was pending was lost.");
        Check(f.Model.Acknowledge(pause.CommandId).Reason == "LateAcknowledgement", "Duplicate pause acknowledgement was consumed.");
        ReplyPlaybackDecision off = f.Model.SetSpeaker(false);
        Check(off.Action == ReplyPlaybackAction.Stop && f.Model.PendingReplyIds.Count == 0, "Speaker Off did not cancel pending playback.");
        Check(f.Model.Complete(playingGeneration).Action == ReplyPlaybackAction.None, "Cancelled completion scheduled another reply.");
        f.Model.SetSpeaker(true); f.Settle(off);
        Check(f.Model.Phase == ReplyPlaybackPhase.Stopped && f.Reader.Starts.Count == 2, "Speaker On resurrected cleared work.");
        f.Settle(f.Add("D")); f.Add("E");
        f.Settle(f.Model.Stop());
        Check(f.Model.SpeakerEnabled && f.Model.History.Replies.Count == 6 && f.Model.PendingReplyIds.Count == 0, "Stop changed preference or discarded history.");
        f.Settle(f.Add("F"));
        Check(f.Model.Current?.ReplyId == "F", "New reply did not start after explicit stop.");

        using var switched = new Fixture(ReplyQueuePolicy.SwitchImmediately);
        switched.Settle(switched.Add("A")); switched.Settle(switched.Model.Pause());
        switched.Settle(switched.Add("B"));
        Check(switched.Model.Current?.ReplyId == "B" && switched.Model.PendingReplyIds.Count == 0, "A new reply did not end the user pause under the immediate policy.");
    }

    private static void DictationAndDeadlines()
    {
        using (var f = new Fixture(ReplyQueuePolicy.ReadAll))
        {
            f.Settle(f.Add("A")); f.Add("old-pending");
            long oldGeneration = f.Reader.Generation;
            ReplyPlaybackDecision stop = f.Model.RequestReadAloudStop(1);
            Check(stop.Action == ReplyPlaybackAction.Stop && !f.Model.ReadAloudStopped && f.Model.CaptureHeld, "Dictation did not require stop acknowledgement.");
            f.Settle(stop);
            Check(!f.Model.ReadAloudStopped, "Reader command ack was mistaken for the capture stop barrier.");
            f.Model.ReadAloudStopAcknowledged(1, true);
            var gestures = new InputGestureCoordinator(control: GestureKey.LeftCtrl);
            InputGestureDecision signal = gestures.MouseDown(true, f.Model.ReadAloudStopped);
            Check(signal.State == GestureState.Starting, "Existing gesture gate did not accept acknowledged silence.");
            Check(f.Model.ObserveCapture(signal, true).Action == ReplyPlaybackAction.None, "Starting capture scheduled speech.");
            signal = gestures.CaptureReady(1);
            Check(signal.State == GestureState.Listening && f.Model.ObserveCapture(signal, true).Action == ReplyPlaybackAction.None, "Listening was not playback-blocked.");
            Check(f.Add("during-capture").Action == ReplyPlaybackAction.None && !f.Reader.Playing, "A reply spoke while dictating.");
            Check(f.Model.Resume().Reason == "Dictating", "Resume bypassed dictation.");
            Check(f.Model.Complete(oldGeneration).Action == ReplyPlaybackAction.None, "Old reader completion bypassed dictation.");
            signal = gestures.MouseUp(true); f.Model.ObserveCapture(signal, true);
            signal = gestures.CaptureStopped(1);
            Check(f.Model.ObserveCapture(signal, true).Reason == "CaptureRetiredNoAutomaticResume", "Capture retirement auto-resumed speech.");
            Check(!f.Model.CaptureHeld && f.Model.Current == null && f.Reader.Starts.Count == 1, "Interrupted reply resumed automatically.");
            Check(f.Model.ReadAloudStopAcknowledged(1, true).Reason == "LateReadAloudStop", "Late barrier acknowledgement revived retired capture.");
            signal = new InputGestureDecision(new GestureDecision(GestureAction.None, 1, "synthetic"), GestureState.Listening, InputGestureSource.Mouse, true);
            Check(f.Model.ObserveCapture(signal, true).Reason == "LateCaptureSignal", "Late Listening revived capture.");
            f.Settle(f.Add("after-capture"));
            Check(f.Model.Current?.ReplyId == "during-capture" && f.Reader.Starts.SequenceEqual(new[] { "A", "during-capture" }), "Read-all lost post-stop arrivals or resumed the interrupted reply.");
            f.Settle(f.Finish());
            Check(f.Model.Current?.ReplyId == "after-capture", "Post-capture order was wrong.");
            f.Settle(f.Model.RequestReadAloudStop(2)); f.Model.ReadAloudStopAcknowledged(2, true);
            Check(f.Model.ObserveCapture(signal, true).Reason == "LateCaptureSignal" && f.Model.CaptureHeld, "Old capture signal retired a newer request.");
            signal = new InputGestureDecision(new GestureDecision(GestureAction.None, 2, "synthetic"), GestureState.Idle, InputGestureSource.None, true);
            f.Model.ObserveCapture(signal, true);
            Check(f.Model.Resume().Action == ReplyPlaybackAction.None, "Capture cancellation replayed old pending work.");
            Check(f.Model.RequestReadAloudStop(2).Reason == "LateCaptureRequest", "Duplicate capture request was accepted.");
        }

        using (var f = new Fixture())
        {
            ReplyPlaybackDecision start = f.Add("A"); f.Reader.Apply(start);
            Check(ReplyPlaybackPolicy.StartupTimeout == TimeSpan.FromSeconds(20) &&
                ReplyPlaybackPolicy.CommandTimeout == TimeSpan.FromSeconds(5) && ReplyPlaybackPolicy.StopTimeout == TimeSpan.FromSeconds(15),
                "Startup and control deadline bounds changed.");
            f.Clock.Now = ReplyPlaybackPolicy.CommandTimeout;
            Check(f.Model.Tick().Action == ReplyPlaybackAction.None && f.Model.IsCurrentCommand(start),
                "Cold startup was retired at the short control deadline.");
            f.Clock.Now = ReplyPlaybackPolicy.StartupTimeout - TimeSpan.FromTicks(1);
            Check(f.Model.Tick().Action == ReplyPlaybackAction.None, "Deadline fired early.");
            f.Clock.Now = ReplyPlaybackPolicy.StartupTimeout;
            ReplyPlaybackDecision stop = f.Model.Tick();
            Check(stop.Action == ReplyPlaybackAction.Stop && stop.Reason == "ReaderTimeout", "Unacknowledged start did not fail boundedly.");
            Check(f.Model.Acknowledge(start.CommandId).Reason == "LateAcknowledgement", "Expired startup acknowledgement was accepted.");
            f.Clock.Now += ReplyPlaybackPolicy.CommandTimeout;
            Check(f.Model.Tick().Action == ReplyPlaybackAction.None && f.Model.Phase == ReplyPlaybackPhase.Stopping, "Stop expired at the control deadline.");
            f.Clock.Now += ReplyPlaybackPolicy.StopTimeout - ReplyPlaybackPolicy.CommandTimeout;
            Check(f.Model.Tick().Reason == "ReaderStopTimeout" && f.Model.Phase == ReplyPlaybackPhase.Failed, "Never-acknowledged stop did not fail visibly.");
            Check(f.Add("B").Action == ReplyPlaybackAction.None && f.Model.Resume().Reason == "ReaderFailure", "Failure started queued playback.");
            Check(f.Model.ResetFailure(false).Reason == "ReadAloudStopRequired", "Failure reset assumed reader silence.");
            f.Reader.Playing = false; f.Model.ResetFailure(true);
            f.Settle(f.Add("C"));
            Check(f.Model.Current?.ReplyId == "C", "Acknowledged reset did not recover for future replies.");
            TimeSpan valid = f.Clock.Now; f.Clock.Now -= TimeSpan.FromTicks(1);
            Throws<InvalidOperationException>(() => f.Model.Tick(), "Backward fake clock was accepted.");
            f.Clock.Now = valid;
            f.Settle(f.Model.ReaderFailed(f.Reader.Generation));
            Check(f.Model.Phase == ReplyPlaybackPhase.Failed, "Reader failure left stale Playing state.");
            Throws<InvalidOperationException>(() => Task.Run(() => f.Model.Stop()).GetAwaiter().GetResult(), "Cross-thread playback mutation was accepted.");
        }

        using (var f = new Fixture())
        {
            Check(f.Model.Stop().Action == ReplyPlaybackAction.None, "Idle stop created a reader command.");
            f.Model.RequestReadAloudStop(1);
            Check(f.Model.ReadAloudStopAcknowledged(1, false).Reason == "ReadAloudStopFailed", "Stop refusal was not visible.");
            Check(f.Model.Phase == ReplyPlaybackPhase.Failed, "Idle barrier failure was not a visible Failed state.");
            Check(f.Add("A").Action == ReplyPlaybackAction.None, "Failed capture barrier allowed playback.");
            var signal = new InputGestureDecision(new GestureDecision(GestureAction.None, 1, "synthetic"), GestureState.Idle, InputGestureSource.None, true);
            Check(f.Model.ObserveCapture(signal, false).Reason == "ReadAloudStopUnverified", "Cancellation assumed unverified silence.");
            f.Model.ResetFailure(true);
            Check(!f.Model.CaptureHeld, "Verified reset retained a stale capture block.");
        }

        using (var f = new Fixture())
        {
            f.Settle(f.Add("A"));
            var signal = new InputGestureDecision(new GestureDecision(GestureAction.None, 3, "synthetic"), GestureState.Listening, InputGestureSource.Mouse, true);
            Check(f.Model.ObserveCapture(signal, false).Action == ReplyPlaybackAction.Stop, "Unprepared capture was ignored while playback continued.");
            Check(f.Add("B").Action == ReplyPlaybackAction.None, "Unprepared capture allowed speech.");
            f.Model.Dispose();
            Throws<ObjectDisposedException>(() => f.Model.Complete(f.Reader.Generation), "Disposed completion was accepted.");
        }

        using (var f = new Fixture())
        {
            ReplyPlaybackDecision delayedStart = f.Add("A");
            Check(f.Model.IsCurrentCommand(delayedStart), "Fresh start was not dispatchable.");
            ReplyPlaybackDecision stop = f.Model.RequestReadAloudStop(1);
            Check(!f.Model.IsCurrentCommand(delayedStart), "Queued start remained dispatchable after dictation intent.");
            f.Settle(stop); f.Model.ReadAloudStopAcknowledged(1, true);
            Check(!f.Model.IsCurrentCommand(delayedStart), "Retired start remained dispatchable after stop acknowledgement.");
            var signal = new InputGestureDecision(new GestureDecision(GestureAction.None, 1, "synthetic"), GestureState.Listening, InputGestureSource.Mouse, true);
            f.Model.ObserveCapture(signal, true);
            Check(!f.Model.IsCurrentCommand(delayedStart) && !f.Reader.Playing, "Delayed dispatch could speak while dictating.");
            Throws<ArgumentNullException>(() => f.Model.IsCurrentCommand(null!), "Null command was accepted.");
        }

        foreach (bool resuming in new[] { false, true })
        using (var f = new Fixture())
        {
            f.Settle(f.Add("control-deadline"));
            if (resuming) f.Settle(f.Model.Pause());
            ReplyPlaybackDecision control = resuming ? f.Model.Resume() : f.Model.Pause();
            f.Clock.Now = ReplyPlaybackPolicy.CommandTimeout - TimeSpan.FromTicks(1);
            Check(f.Model.Tick().Action == ReplyPlaybackAction.None && f.Model.IsCurrentCommand(control),
                "Pause/resume timed out before the control deadline.");
            f.Clock.Now = ReplyPlaybackPolicy.CommandTimeout;
            ReplyPlaybackDecision stop = f.Model.Tick();
            Check(stop.Action == ReplyPlaybackAction.Stop && stop.Reason == "ReaderTimeout",
                "Pause/resume inherited the longer cold-start deadline.");
            f.Settle(stop);
        }

        using (var f = new Fixture())
        {
            ReplyPlaybackDecision start = f.Add("A");
            f.Clock.Now = ReplyPlaybackPolicy.StartupTimeout;
            Check(!f.Model.IsCurrentCommand(start), "Expired start remained dispatchable.");
            Check(f.Model.Acknowledge(start.CommandId).Reason == "ReaderTimeout", "Acknowledgement at the deadline was accepted.");
            f.Clock.Now = TimeSpan.MaxValue;
            Throws<InvalidOperationException>(() => f.Model.Tick(), "Clock overflow was accepted.");
        }
    }

    private static void CompletionRaces()
    {
        foreach (ReplyPlaybackPhase phase in new[] { ReplyPlaybackPhase.Starting, ReplyPlaybackPhase.Pausing,
            ReplyPlaybackPhase.Paused, ReplyPlaybackPhase.Resuming })
        {
            using var f = new Fixture(ReplyQueuePolicy.ReadAll);
            ReplyPlaybackDecision outstanding = f.Add("A");
            f.Reader.Apply(outstanding);
            // A reply that arrives while the user has paused now ends the pause, so for the paused phases the next reply is queued first.
            bool queuedEarly = phase == ReplyPlaybackPhase.Pausing || phase == ReplyPlaybackPhase.Paused;
            if (phase != ReplyPlaybackPhase.Starting)
            {
                f.Model.Acknowledge(outstanding.CommandId);
                if (queuedEarly) f.Add("B");
                outstanding = f.Model.Pause();
                if (phase == ReplyPlaybackPhase.Paused || phase == ReplyPlaybackPhase.Resuming)
                    f.Settle(outstanding);
                if (phase == ReplyPlaybackPhase.Resuming) outstanding = f.Model.Resume();
            }
            if (!queuedEarly) f.Add("B");
            Check(f.Model.Phase == phase, "Completion race fixture entered the wrong phase.");
            ReplyPlaybackDecision completion = f.Finish();
            Check(f.Model.Current?.ReplyId != "A" && !f.Model.IsCurrentCommand(outstanding), "Terminal completion left an obsolete current command.");
            Check(f.Model.Acknowledge(outstanding.CommandId).Reason == "LateAcknowledgement", "Old acknowledgement resurrected completed playback.");
            if (phase == ReplyPlaybackPhase.Pausing || phase == ReplyPlaybackPhase.Paused)
            {
                Check(completion.Action == ReplyPlaybackAction.None && f.Model.PendingReplyIds.SequenceEqual(new[] { "B" }),
                    "Completion bypassed the user's paused intent.");
                completion = f.Model.Resume();
            }
            Check(completion.Action == ReplyPlaybackAction.Start && completion.ReplyId == "B", "Completed reply blocked the next queued reply.");
            f.Settle(completion);
            Check(f.Reader.Starts.SequenceEqual(new[] { "A", "B" }), "Completion race repeated or lost playback.");
        }
    }

    private sealed class Preferences : ISpeakerPreferences
    {
        internal readonly Dictionary<string, VoiceOverrides> Values = new Dictionary<string, VoiceOverrides>(StringComparer.Ordinal);
        internal bool FailWrite, FailSolutionRead, BadReceipt;
        internal Action? Updating;
        internal int Writes;
        private static string Key(string path, SettingOrigin scope, string? solution) => path + "|" + scope + "|" + solution;
        public VoiceOverrides Read(string path, SettingOrigin scope, string? solution)
        {
            Check(path.Contains("VCV-SPEAKER-PROBE-"), "A real preference path reached the fake backend.");
            if (FailSolutionRead && scope == SettingOrigin.Solution) throw new IOException("Synthetic read failure.");
            return Values.TryGetValue(Key(path, scope, solution), out VoiceOverrides value) ? value : new VoiceOverrides();
        }
        public VoiceOverrides Update(string path, SettingOrigin scope, string? solution, VoiceSettingsPatch patch)
        {
            Check(scope != SettingOrigin.Window && scope != SettingOrigin.BuiltIn, "Temporary/default scope was persisted.");
            if (FailWrite) throw new IOException("Synthetic write failure.");
            Updating?.Invoke();
            VoiceOverrides next = patch.Apply(Read(path, scope, solution));
            if (BadReceipt) return new VoiceOverrides();
            Values[Key(path, scope, solution)] = next; Writes++;
            return next;
        }
        internal void Seed(string path, SettingOrigin scope, string? solution, VoiceOverrides values) =>
            Values[Key(SettingsIdentity.CanonicalPath(path), scope, solution == null ? null : SettingsIdentity.CanonicalPath(solution))] = values;
    }

    private static void Speaker()
    {
        string path = Path.Combine(Path.GetTempPath(), "vcv-speaker-probe-" + Guid.NewGuid().ToString("N"));
        const string solution = @"C:\synthetic\voice.slnx";
        var preferences = new Preferences();
        var model = new SpeakerStateModel(path, solution, preferences);
        Check(!model.State.Value && model.State.Origin == SettingOrigin.BuiltIn, "Default Speaker was not Off.");
        preferences.Seed(path, SettingOrigin.Global, null, new VoiceOverrides(voiceName: "Synthetic", volume: 37));
        model.Refresh();
        Check(model.Set(SettingOrigin.Global, true).Origin == SettingOrigin.Global, "Global Speaker did not resolve.");
        VoiceOverrides saved = preferences.Read(model.PreferencePath, SettingOrigin.Global, null);
        Check(saved.SpeakerEnabled == true && saved.Volume == 37 && saved.VoiceName == "Synthetic", "Speaker write rewrote other settings.");
        var peer = new SpeakerStateModel(path, solution, preferences);
        Check(peer.State.Value, "Recreated model did not remember the stored Global state.");
        Check(!model.Set(SettingOrigin.Solution, false).Value && model.State.Origin == SettingOrigin.Solution, "Solution did not override Global.");
        peer.Refresh(); Check(!peer.State.Value, "Same solution did not share its persisted state.");
        int writes = preferences.Writes;
        Check(model.Set(SettingOrigin.Window, true).Value && model.State.Origin == SettingOrigin.Window, "Window did not override Solution.");
        Check(preferences.Writes == writes && !peer.State.Value, "Window override leaked into persistent/peer state.");
        var reopened = new SpeakerStateModel(path, solution, preferences);
        Check(!reopened.State.Value && reopened.State.Origin == SettingOrigin.Solution, "Window state survived instance lifetime.");
        Check(!model.Set(SettingOrigin.Window, null).Value, "Use inherited did not clear Window state.");
        Check(model.Set(SettingOrigin.Solution, null).Value && model.State.Origin == SettingOrigin.Global, "Solution inheritance did not restore Global.");
        Check(!model.Set(SettingOrigin.Global, null).Value && model.State.Origin == SettingOrigin.BuiltIn, "Global inheritance did not restore built-in Off.");
        var independent = new SpeakerStateModel(path + "-other", solution, preferences);
        model.Set(SettingOrigin.Global, true);
        independent.Refresh(); Check(!independent.State.Value, "Injectable paths shared state.");
        var otherSolution = new SpeakerStateModel(path, @"C:\synthetic\other.sln", preferences);
        model.Set(SettingOrigin.Solution, false);
        Check(otherSolution.State.Value, "Different solution inherited another solution's override.");
        var casePeer = new SpeakerStateModel(path.ToUpperInvariant(), solution.ToUpperInvariant(), preferences);
        Check(!casePeer.State.Value, "Canonical scope identity was inconsistent.");
        var noSolution = new SpeakerStateModel(path, null, preferences);
        Throws<InvalidOperationException>(() => noSolution.Set(SettingOrigin.Solution, true), "Missing solution accepted a write.");
        Throws<ArgumentOutOfRangeException>(() => model.Set(SettingOrigin.BuiltIn, true), "Built-in scope accepted a write.");
        Throws<ArgumentException>(() => new SpeakerStateModel("relative", solution, preferences), "Relative preference path was accepted.");
        Throws<ArgumentException>(() => new SpeakerStateModel(path, @"C:\synthetic\bad.txt", preferences), "Invalid solution identity was accepted.");
        preferences.FailWrite = true;
        Throws<IOException>(() => model.Set(SettingOrigin.Solution, true), "Save failure was hidden.");
        Check(!model.State.Value, "Save failure changed remembered state.");
        preferences.FailWrite = false; preferences.BadReceipt = true;
        Throws<InvalidOperationException>(() => model.Set(SettingOrigin.Solution, true), "Inexact save receipt was accepted.");
        Check(!model.State.Value, "Inexact save receipt changed state.");
        preferences.BadReceipt = false; preferences.FailSolutionRead = true;
        preferences.Seed(path, SettingOrigin.Global, null, new VoiceOverrides(speakerEnabled: false));
        Throws<IOException>(() => model.Refresh(), "Read failure was hidden.");
        model.Set(SettingOrigin.Window, null);
        Check(!model.State.Value && model.State.Origin == SettingOrigin.Solution, "Failed refresh partially replaced scope state.");
        preferences.FailSolutionRead = false;
        Check(model.Set(SettingOrigin.Solution, null).Value && model.State.Origin == SettingOrigin.Global,
            "Failed refresh applied the Global half of a torn snapshot.");
        model.Set(SettingOrigin.Solution, false);
        preferences.Updating = () => Throws<InvalidOperationException>(() => model.Set(SettingOrigin.Window, true), "Reentrant preference edit was accepted.");
        model.Set(SettingOrigin.Solution, true);
        Check(model.State.Value && model.State.Origin == SettingOrigin.Solution, "Reentrant refusal corrupted the successful edit.");
        preferences.Updating = null;
        Throws<InvalidOperationException>(() => Task.Run(() => model.Set(SettingOrigin.Window, false)).GetAwaiter().GetResult(), "Cross-thread Speaker mutation was accepted.");
        Check(!Directory.Exists(path), "Pure preference model created a directory.");
    }

    private static void Isolation(string dll)
    {
        Assembly extension = Assembly.LoadFrom(dll), reader = typeof(ReaderWindow).Assembly;
        foreach (Type type in new[] { typeof(ReplyPlaybackPolicy), typeof(ReplyPlaybackDecision), typeof(ReplyQueuePolicy),
            typeof(ReplyPlaybackPhase), typeof(ReplyPlaybackAction), typeof(IReplyPlaybackClock), typeof(SpeakerStateModel), typeof(ISpeakerPreferences) })
        {
            Type? native = extension.GetType(type.FullName!, false);
            bool externalStorage = type == typeof(SpeakerStateModel) || type == typeof(ISpeakerPreferences);
            Check(externalStorage ? native == null : native != null && !native.IsPublic,
                "Native policy sharing widened the API or imported external preference ownership.");
            Check(reader.GetType(type.FullName!, false) != null, "The external Reader is missing the gated production policy type.");
        }
    }

    internal static int Run(string route, string dll)
    {
        assertions = 0;
        try
        {
            switch (route)
            {
                case "queue": Queues(); AdmissionAndBounds(); break;
                case "automatic": Automatic(); ExplicitLatestReplay(); DictationAndDeadlines(); CompletionRaces(); break;
                case "speaker": Speaker(); break;
                default: throw new ArgumentException("Unknown pure-policy probe.", nameof(route));
            }
            Isolation(dll);
            Console.WriteLine("PASS: " + assertions + " " + route + " policy assertions; fake clock/reader/preferences only.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}