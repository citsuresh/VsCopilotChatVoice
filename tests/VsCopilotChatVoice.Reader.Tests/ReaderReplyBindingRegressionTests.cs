#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Documents;
using ReadAlongTrial;
using VsCopilotChatVoice.History;
using VsCopilotChatVoice.Settings;

internal static class ReaderReplyBindingRegressionTests
{
    private static int assertions;
    private static void Check(bool condition, string message)
    { assertions++; if (!condition) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action, string message) where T : Exception
    {
        bool caught = false; try { action(); } catch (T) { caught = true; }
        Check(caught, message);
    }
    private sealed class Clock : IReplyPlaybackClock { public TimeSpan Now { get; set; } }
    private sealed class Temp : IDisposable
    {
        internal readonly string Root = Path.Combine(Path.GetTempPath(), "vcv-p6d-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { if (Directory.Exists(Root)) Directory.Delete(Root, true); }
    }
    private sealed class Source : ICompletedReplySource
    {
        public CapturedConversationIdentity Origin { get; set; } = Identity();
        private Action<CapturedReplyInput>? completed;
        internal int Subscribers;
        internal bool FailUnsubscribe;
        public event Action<CapturedReplyInput> CompletedReply
        { add { completed += value; Subscribers++; } remove { completed -= value; Subscribers--; if (FailUnsubscribe) throw new IOException("Synthetic delivery removal failure."); } }
        internal void Emit(CapturedReplyInput input) => completed?.Invoke(input);
        internal Action<CapturedReplyInput>? Saved => completed;
    }
    private sealed class Entry : IReaderReplyEntryPoint
    {
        private Action<ReaderEntrySignal>? changed;
        internal int Subscribers;
        internal bool FailSubscribe, FailUnsubscribe;
        public event Action<ReaderEntrySignal> StateChanged
        {
            add { changed += value; Subscribers++; if (FailSubscribe) throw new IOException("Synthetic entry attachment failure."); }
            remove { changed -= value; Subscribers--; if (FailUnsubscribe) throw new IOException("Synthetic entry removal failure."); }
        }
        internal Action<ReaderEntrySignal>? Saved => changed;
        internal long Generation;
        internal bool AutoAck = true, Playing, Paused, FailStart;
        internal readonly List<string> Calls = new List<string>();
        internal readonly List<string> Starts = new List<string>();
        internal void Emit(ReaderEntryState state, long? generation = null) => changed?.Invoke(new ReaderEntrySignal(generation ?? Generation, state));
        public void LoadAndStart(CapturedReply reply, long generation)
        {
            Check(!Playing, "Entry started overlapping speech.");
            Generation = generation; Calls.Add("start"); Starts.Add(reply.ReplyId);
            if (FailStart) throw new IOException("Synthetic start failure.");
            Playing = true; Paused = false; if (AutoAck) Emit(ReaderEntryState.Speaking);
        }
        public void Pause(long generation)
        { Generation = generation; Calls.Add("pause"); Playing = false; Paused = true; if (AutoAck) Emit(ReaderEntryState.Paused); }
        public void Resume(long generation)
        { Generation = generation; Calls.Add("resume"); Playing = true; Paused = false; if (AutoAck) Emit(ReaderEntryState.Speaking); }
        public void Stop(long generation)
        { Generation = generation; Calls.Add("stop"); Playing = Paused = false; if (AutoAck) Emit(ReaderEntryState.Stopped); }
        internal void Complete() { Playing = false; Emit(ReaderEntryState.Finished); }
        internal void SwitchVersionPaused() { Playing = false; Paused = true; Emit(ReaderEntryState.Paused); }
    }
    private sealed class Native : INativeReplyEvents
    {
        public CapturedConversationIdentity Origin { get; set; } = Identity();
        internal Action<CapturedReplyInput>? Callback;
        internal int Subscriptions, Disposals;
        internal CapturedReplyInput? Replay;
        internal bool FailSubscribe;
        public IDisposable Subscribe(Action<CapturedReplyInput> completedReply)
        {
            if (FailSubscribe) throw new IOException("Synthetic native failure.");
            Subscriptions++; Callback = completedReply; if (Replay != null) completedReply(Replay);
            return new Token(() => { Disposals++; Callback = null; });
        }
        private sealed class Token : IDisposable
        {
            private Action? close;
            internal Token(Action action) { close = action; }
            public void Dispose() { Action? action = close; close = null; action?.Invoke(); }
        }
        internal void Emit(CapturedReplyInput input) => Callback?.Invoke(input);
    }
    private sealed class Dispatcher
    {
        private readonly Queue<Action> work = new Queue<Action>();
        internal void Post(Action action) { lock (work) work.Enqueue(action); }
        internal int Pending { get { lock (work) return work.Count; } }
        internal void Drain()
        {
            while (true)
            {
                Action action; lock (work) { if (work.Count == 0) return; action = work.Dequeue(); }
                action();
            }
        }
    }
    private static CapturedConversationIdentity Identity() => new CapturedConversationIdentity(Guid.NewGuid(), Guid.NewGuid(), "offline-reader");
    private static CapturedReplyInput Input(CapturedConversationIdentity origin, string id, bool concise = false) =>
        new CapturedReplyInput { Origin = origin, ReplyId = id, Completed = true,
            Detailed = new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = "Detailed synthetic " + id + "." } },
            Concise = concise ? new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = "Concise synthetic " + id + "." } } : null };

    private static void Binding()
    {
        using var temp = new Temp();
        var source = new Source(); var entry = new Entry(); var clock = new Clock();
        var reports = new List<ReplyDeliveryStatus>();
        foreach (string? gate in new[] { null, "", "0", "true", "01", " 1", "1 " })
            Check(ReaderReplyRuntime.Create(gate, "invalid", null, null!, null!, null!, null!, null!) == null, "Malformed gate touched an entry or storage.");
        using var runtime = ReaderReplyRuntime.Create("1", temp.Root, null, source.Origin, clock, source, entry, reports.Add)!;
        Check(source.Subscribers == 1 && entry.Subscribers == 1 && !Directory.Exists(temp.Root), "Binding changed real preferences or subscribed twice.");
        source.Emit(Input(source.Origin, "speaker-off", true));
        Check(entry.Calls.Count == 0 && runtime.Policy.Driver.History.Replies.Count == 1, "Default-Off Speaker started speech or dropped delivery.");
        runtime.Policy.SetSpeaker(SettingOrigin.Window, true);
        Check(entry.Starts.Count == 0, "Enabling Speaker replayed a past reply.");
        source.Emit(Input(source.Origin, "one", true));
        Check(runtime.Policy.Driver.Phase == ReplyPlaybackPhase.Playing && entry.Starts.SequenceEqual(new[] { "one" }), "Speaker did not dispatch/acknowledge the retained reply.");
        source.Emit(Input(source.Origin, "two")); source.Emit(Input(source.Origin, "three")); source.Emit(Input(source.Origin, "three"));
        Check(runtime.Policy.Driver.History.Replies.Count == 4 && entry.Starts.Count == 1, "Queue order or stable-ID dedup failed.");
        entry.SwitchVersionPaused();
        Check(runtime.Policy.Driver.Phase == ReplyPlaybackPhase.Paused && entry.Paused && entry.Calls.Last() == "pause", "Version switching did not preserve paused current playback.");
        runtime.Policy.Driver.Resume();
        Check(entry.Starts.Count == 1 && entry.Calls.Last() == "resume" && runtime.Policy.Driver.Phase == ReplyPlaybackPhase.Playing, "Resume restarted/replaced the current reply.");
        entry.Complete();
        Check(entry.Starts.SequenceEqual(new[] { "one", "three" }), "Finish-current-then-latest read the wrong reply.");
        long obsolete = entry.Generation - 1;
        entry.Emit(ReaderEntryState.Finished, obsolete); entry.Emit(ReaderEntryState.Failed, obsolete);
        Check(runtime.Policy.Driver.Phase == ReplyPlaybackPhase.Playing && entry.Starts.Count == 2, "An obsolete completion/failure advanced the queue.");
        source.Emit(Input(Identity(), "wrong"));
        Check(runtime.Policy.Driver.History.Replies.Count == 4, "Wrong-origin input entered the Reader catalog.");
        runtime.Policy.Driver.SetPolicy(ReplyQueuePolicy.SwitchImmediately);
        source.Emit(Input(source.Origin, "four"));
        Check(entry.Starts.Last() == "four" && entry.Calls[entry.Calls.Count - 2] == "stop", "Immediate policy started before acknowledged stop.");
        runtime.Policy.Driver.Pause();
        source.Emit(Input(source.Origin, "five"));
        // A newer reply ends the user pause: the paused reading is stopped and the new reply is read.
        Check(entry.Starts.Last() == "five" && entry.Playing && runtime.Policy.Driver.Phase == ReplyPlaybackPhase.Playing,
            "A new reply did not end the user pause and start under the immediate policy.");
        entry.Complete();
        var lateSource = source.Saved; var lateEntry = entry.Saved;
        runtime.Dispose(); runtime.Tick();
        Check(source.Subscribers == 0 && entry.Subscribers == 0 && runtime.Policy.Driver.IsClosed, "Close did not detach after acknowledged stop.");
        int count = entry.Calls.Count;
        lateSource?.Invoke(Input(source.Origin, "late")); lateEntry?.Invoke(new ReaderEntrySignal(entry.Generation, ReaderEntryState.Finished));
        Check(entry.Calls.Count == count, "A detached callback restarted Reader playback.");
        Check(!Directory.Exists(temp.Root), "Window-scoped tests wrote persistent preferences.");
        var failedEntry = new Entry { FailSubscribe = true };
        Throws<IOException>(() => new ReaderReplyBinding(source.Origin, failedEntry), "Failed entry attachment returned a binding.");
        Check(failedEntry.Subscribers == 0, "Failed entry attachment retained its subscriber.");
        foreach (bool cleanupFails in new[] { false, true })
        {
            var cleanupSource = new Source(); var cleanupEntry = new Entry();
            using var cleanupRuntime = ReaderReplyRuntime.Create("1", temp.Root, null, cleanupSource.Origin,
                new Clock(), cleanupSource, cleanupEntry, _ => { })!;
            cleanupRuntime.Policy.SetSpeaker(SettingOrigin.Window, true);
            cleanupSource.Emit(Input(cleanupSource.Origin, "outer-close"));
            Exception? wrongThread = Task.Run<Exception?>(() =>
            {
                try { cleanupRuntime.Dispose(); return null; }
                catch (Exception error) { return error; }
            }).GetAwaiter().GetResult();
            Check(wrongThread is InvalidOperationException && cleanupEntry.Playing && cleanupSource.Subscribers == 1 && cleanupEntry.Subscribers == 1,
                "Wrong-thread outer disposal poisoned ownership or retired a live entry.");
            cleanupEntry.SwitchVersionPaused();
            Check(cleanupRuntime.Policy.Driver.Phase == ReplyPlaybackPhase.Paused,
                "Rejected outer disposal removed the current-reply pause binding.");
            cleanupSource.FailUnsubscribe = cleanupEntry.FailUnsubscribe = cleanupFails;
            AggregateException? failure = null;
            try { cleanupRuntime.Dispose(); }
            catch (AggregateException error) { failure = error; }
            Check(cleanupFails ? failure != null && failure.InnerExceptions.Count == 2 &&
                failure.InnerExceptions[0] is AggregateException && failure.InnerExceptions[1] is IOException : failure == null,
                "Outer disposal erased cleanup failures or reported ordinary close as failed.");
            Check(!cleanupEntry.Playing && cleanupRuntime.Policy.Driver.IsClosed && cleanupSource.Subscribers == 0 && cleanupEntry.Subscribers == 0,
                "Policy cleanup failure skipped immediate entry retirement without a Tick or physical-disposal workaround.");
        }

        foreach (bool fail in new[] { false, true })
        {
            var nextSource = new Source(); var nextEntry = new Entry { AutoAck = fail, FailStart = fail }; var nextClock = new Clock();
            using var next = ReaderReplyRuntime.Create("1", temp.Root, null, nextSource.Origin, nextClock, nextSource, nextEntry, _ => { })!;
            next.Policy.SetSpeaker(SettingOrigin.Window, true); nextSource.Emit(Input(nextSource.Origin, "failure"));
            if (!fail)
            {
                Check(next.Policy.Driver.Phase == ReplyPlaybackPhase.Starting, "Submission was mistaken for speech acknowledgement.");
                nextClock.Now = ReplyPlaybackPolicy.StartupTimeout; next.Tick();
                Check(next.Policy.Driver.Failure == "ReaderTimeout" && nextEntry.Calls.Last() == "stop", "Unacknowledged start did not fail closed.");
                nextEntry.Emit(ReaderEntryState.Speaking);
                Check(next.Policy.Driver.Phase != ReplyPlaybackPhase.Playing, "Late speaking resurrected a timed-out start.");
                nextEntry.Emit(ReaderEntryState.Stopped);
            }
            else Check(next.Policy.Driver.Failure == "ReaderCommandFailed" && nextEntry.Calls.Last() == "stop", "Reader failure was not visible or safely stopped.");
            next.Dispose(); nextEntry.Emit(ReaderEntryState.Stopped); next.Tick();
            Check(nextEntry.Subscribers == 0 && next.Policy.Driver.IsClosed, "Verified failed-reader shutdown did not detach.");
        }

        var idleEntry = new Entry(); using var idleBinding = new ReaderReplyBinding(Identity(), idleEntry);
        var idleSignals = new List<ReplyReaderSignal>(); idleBinding.Changed += idleSignals.Add;
        idleBinding.Stop(new ReplyPlaybackDecision(ReplyPlaybackAction.Stop, 1, 1, null, "offline-idle"));
        Check(idleSignals.Count == 1 && idleSignals[0].Action == ReplyPlaybackAction.Stop, "Idle Stop did not acknowledge its generation.");
        Throws<InvalidOperationException>(() => Task.Run(() => idleBinding.Stop(new ReplyPlaybackDecision(ReplyPlaybackAction.Stop, 2, 1, null, "thread"))).GetAwaiter().GetResult(),
            "The Reader binding accepted a non-owning thread.");

        var stalledSource = new Source(); var stalledEntry = new Entry { AutoAck = false }; var stalledClock = new Clock();
        using var stalled = ReaderReplyRuntime.Create("1", temp.Root, null, stalledSource.Origin, stalledClock, stalledSource, stalledEntry, _ => { })!;
        stalled.Policy.SetSpeaker(SettingOrigin.Window, true); stalledSource.Emit(Input(stalledSource.Origin, "stalled-close"));
        Throws<InvalidOperationException>(() => stalled.ReaderDisposed(), "A live Reader was detached without requested shutdown.");
        stalled.Dispose();
        Check(!stalled.Policy.Driver.IsClosed && stalledEntry.Calls.Last() == "stop", "Close claimed an unacknowledged Stop.");
        stalledClock.Now = ReplyPlaybackPolicy.StopTimeout + TimeSpan.FromSeconds(1); stalled.Tick();
        Check(stalled.Policy.Driver.Failure == "ReaderStopTimeout", "Close timeout was hidden.");
        Check(!stalledEntry.Playing, "Fake speech instance was not stopped before final disposal.");
        stalled.ReaderDisposed();
        Check(stalled.Policy.Driver.IsClosed && stalledEntry.Subscribers == 0 && stalled.Policy.Driver.Failure == "ReaderStopTimeout",
            "Actual entry disposal failed to detach or erased its timeout reason.");

        using var catalog = new CapturedReplyCatalog(source.Origin);
        catalog.Capture(Input(source.Origin, "variants", true)); catalog.Capture(Input(source.Origin, "detailed-only"));
        string preference = Path.Combine(temp.Root, "version.txt"); ReplyVersionPreference.Save(preference, true);
        var docs = ReaderReplyDocuments.Prepare(catalog.Snapshot().Replies[0], ReplyVersionPreference.Load(preference), () => new FlowDocument());
        Check(docs.UseConcise && docs.ConciseSegments![0].Id == docs.DetailedSegments[0].Id, "Remembered Concise lost section identity.");
        Check(new TextRange(docs.Concise!.ContentStart, docs.Concise.ContentEnd).Text.Contains("Concise synthetic"), "Concise rendering did not reuse the validated Reader schema.");
        var detailedOnly = ReaderReplyDocuments.Prepare(catalog.Snapshot().Replies[1], ReplyVersionPreference.Load(preference), () => new FlowDocument());
        Check(!detailedOnly.UseConcise && detailedOnly.Concise == null && ReplyVersionPreference.Load(preference), "Detailed-only delivery overwrote remembered Concise intent.");
        ReplyVersionPreference.Save(preference, false);
        Check(!ReaderReplyDocuments.Prepare(catalog.Snapshot().Replies[0], ReplyVersionPreference.Load(preference), () => new FlowDocument()).UseConcise,
            "Remembered Detailed changed during delivered-reply loading.");
        var notices = new List<string>();
        File.WriteAllText(preference, "invalid-mode");
        byte[] corrupt = File.ReadAllBytes(preference);
        bool fallback = ReaderReplyDocuments.LoadPreference(() => ReplyVersionPreference.Load(preference), notices.Add);
        Check(!fallback && notices.Count == 1 && notices[0].StartsWith("Could not load reading mode; using Detailed for this reply: "),
            "Corrupt preference did not produce the legacy visible Detailed fallback.");
        Check(!ReaderReplyDocuments.Prepare(catalog.Snapshot().Replies[0], fallback, () => new FlowDocument()).UseConcise &&
            File.ReadAllBytes(preference).SequenceEqual(corrupt), "Corrupt preference was overwritten or prevented Detailed document preparation.");
        foreach (Exception error in new Exception[] { new IOException("Synthetic read failure."), new UnauthorizedAccessException("Synthetic access denied.") })
        {
            notices.Clear();
            Check(!ReaderReplyDocuments.LoadPreference(() => throw error, notices.Add) && notices.Count == 1 && notices[0].EndsWith(error.Message),
                "Operational preference failure escaped or lost its visible notice.");
            Check(File.ReadAllBytes(preference).SequenceEqual(corrupt), "Preference failure modified saved bytes.");
        }
        notices.Clear(); ReplyVersionPreference.Save(preference, true);
        Check(ReaderReplyDocuments.LoadPreference(() => ReplyVersionPreference.Load(preference), notices.Add) && notices.Count == 0,
            "Valid remembered Concise produced a fallback notice.");
        Throws<InvalidOperationException>(() => ReaderReplyDocuments.LoadPreference(() => throw new InvalidOperationException("Synthetic programmer failure."), notices.Add),
            "Preference fallback swallowed an unrelated programmer failure.");
        Throws<InvalidOperationException>(() => ReaderReplyDocuments.LoadPreference(() => throw new IOException("Synthetic failure."),
            _ => throw new InvalidOperationException("Synthetic notice failure.")), "Failed notice reporting was hidden.");
    }

    private static void Subscription()
    {
        var source = new Native(); var dispatcher = new Dispatcher(); var reports = new List<string>();
        foreach (string? gate in new[] { null, "", "0", "true", "01", " 1", "1 " })
            Check(NativeReplySubscription.Create(gate, null!, null!, null!, null!) == null, "Gate-off native subscription touched a provider.");
        Throws<ArgumentException>(() => NativeReplySubscription.Create("1", Identity(), source, dispatcher.Post, reports.Add), "Native source origin mismatch was accepted.");
        using var subscription = NativeReplySubscription.Create("1", source.Origin, source, dispatcher.Post, reports.Add)!;
        var replies = new List<CapturedReplyInput>(); subscription.CompletedReply += replies.Add;
        var input = Input(source.Origin, "one", true);
        Task.Run(() => source.Emit(input)).GetAwaiter().GetResult();
        input.Detailed![0].Text = "Mutated after callback."; input.ReplyId = "mutated";
        Check(replies.Count == 0 && dispatcher.Pending == 1, "Native callback bypassed its owning dispatcher.");
        dispatcher.Drain();
        Check(replies.Count == 1 && replies[0].ReplyId == "one" && replies[0].Detailed![0].Text.Contains("synthetic"), "Mutable native DTO crossed the dispatcher boundary.");
        source.Emit(Input(source.Origin, "two")); source.Emit(Input(source.Origin, "three")); dispatcher.Drain();
        Check(replies.Select(x => x.ReplyId).SequenceEqual(new[] { "one", "two", "three" }), "Native completion ordering changed.");
        source.Emit(Input(Identity(), "wrong"));
        var incomplete = Input(source.Origin, "streaming"); incomplete.Completed = false; source.Emit(incomplete);
        var invalid = Input(source.Origin, "bad"); invalid.Detailed![0].Text = ""; source.Emit(invalid); dispatcher.Drain();
        Check(reports.SequenceEqual(new[] { "WrongOrigin", "Incomplete", "InvalidReply" }) && replies.Count == 3, "Invalid native events were silently accepted.");
        for (int i = 0; i < 129; i++) source.Emit(Input(source.Origin, "bounded-" + i));
        dispatcher.Drain();
        Check(replies.Count == 131 && reports.Last() == "NativeReplyCapacity", "Native backlog did not enforce its bound explicitly.");
        source.Emit(Input(source.Origin, "origin-change")); source.Origin = Identity(); dispatcher.Drain();
        Check(replies.Count == 131 && reports.Last() == "WrongOrigin", "Origin changed between enqueue and delivery.");
        var callback = source.Callback; subscription.Dispose(); subscription.Dispose();
        callback?.Invoke(Input(subscription.Origin, "late")); dispatcher.Drain();
        Check(source.Disposals == 1 && replies.Count == 131, "Disposed native callback remained active.");

        var replaySource = new Native(); replaySource.Replay = Input(replaySource.Origin, "replay");
        using var replay = NativeReplySubscription.Create("1", replaySource.Origin, replaySource, action => action(), reports.Add)!;
        CapturedReplyInput? retained = null; replay.CompletedReply += value => retained = value;
        Check(retained?.ReplyId == "replay", "Synchronous subscription replay was lost before consumer attachment.");
        var queuedSource = new Native(); using var queued = NativeReplySubscription.Create("1", queuedSource.Origin, queuedSource, dispatcher.Post, reports.Add)!;
        int queuedCalls = 0; queued.CompletedReply += _ => queuedCalls++;
        queuedSource.Emit(Input(queuedSource.Origin, "cancel")); queued.Dispose(); dispatcher.Drain();
        Check(queuedCalls == 0 && queuedSource.Disposals == 1, "Queued callbacks survived subscription disposal.");
        var broken = new Native { FailSubscribe = true };
        Throws<IOException>(() => NativeReplySubscription.Create("1", broken.Origin, broken, dispatcher.Post, reports.Add), "Native subscription failure was hidden.");

        var failedDispatchSource = new Native();
        using var failedDispatch = NativeReplySubscription.Create("1", failedDispatchSource.Origin, failedDispatchSource,
            _ => throw new InvalidOperationException("Synthetic dispatcher failure."), reports.Add)!;
        failedDispatch.CompletedReply += _ => { };
        Throws<InvalidOperationException>(() => failedDispatchSource.Emit(Input(failedDispatchSource.Origin, "dispatch-failed")), "Dispatcher failure was hidden.");
        Check(failedDispatchSource.Disposals == 1, "Faulted scheduling left the native source subscribed.");
        var failedRefusalSource = new Native();
        using var failedRefusal = NativeReplySubscription.Create("1", failedRefusalSource.Origin, failedRefusalSource,
            _ => throw new InvalidOperationException("Synthetic refusal dispatcher failure."), reports.Add)!;
        Throws<InvalidOperationException>(() => failedRefusalSource.Emit(Input(Identity(), "refused-dispatch")), "Refusal scheduling failure was hidden.");
        Check(failedRefusalSource.Disposals == 1, "Refusal scheduling failure left a native subscription active.");
        var retainedSource = new Native(); retainedSource.Replay = Input(retainedSource.Origin, "retained-replay");
        bool failAttachment = false;
        using var retainedSubscription = NativeReplySubscription.Create("1", retainedSource.Origin, retainedSource,
            action => { if (failAttachment) throw new InvalidOperationException("Synthetic attachment dispatcher failure."); action(); }, reports.Add)!;
        failAttachment = true;
        Throws<InvalidOperationException>(() => retainedSubscription.CompletedReply += _ => { }, "Consumer attachment scheduling failure was hidden.");
        Check(retainedSource.Disposals == 1, "Consumer attachment failure leaked the native subscription and backlog.");
        var failedConsumerSource = new Native();
        using var failedConsumer = NativeReplySubscription.Create("1", failedConsumerSource.Origin, failedConsumerSource, dispatcher.Post, reports.Add)!;
        failedConsumer.CompletedReply += _ => throw new IOException("Synthetic consumer failure.");
        failedConsumerSource.Emit(Input(failedConsumerSource.Origin, "consumer-failed"));
        Throws<IOException>(dispatcher.Drain, "Consumer failure was hidden.");
        Check(failedConsumerSource.Disposals == 1, "Faulted consumption left a stalled native backlog.");

        using var temp = new Temp(); var integratedSource = new Native(); var integratedEntry = new Entry();
        using var integratedSubscription = NativeReplySubscription.Create("1", integratedSource.Origin, integratedSource, dispatcher.Post, reports.Add)!;
        using var integrated = ReaderReplyRuntime.Create("1", temp.Root, null, integratedSource.Origin, new Clock(), integratedSubscription, integratedEntry, _ => { })!;
        integrated.Policy.SetSpeaker(SettingOrigin.Window, true);
        integratedSource.Emit(Input(integratedSource.Origin, "first")); integratedSource.Emit(Input(integratedSource.Origin, "first")); dispatcher.Drain();
        Check(integratedEntry.Starts.SequenceEqual(new[] { "first" }) && integrated.Policy.Driver.History.Replies.Count == 1,
            "Native source to Reader policy path lost admission or deduplication.");
        integrated.Dispose(); integrated.Tick();
        Check(integratedEntry.Subscribers == 0 && integrated.Policy.Driver.IsClosed, "Integrated Reader close did not settle.");
    }
    internal static int Run(bool native)
    {
        assertions = 0;
        try
        {
            if (native) Subscription(); else Binding();
            Console.WriteLine("PASS: " + assertions + (native ? " native reply subscription assertions." : " Reader reply binding assertions.")); return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}