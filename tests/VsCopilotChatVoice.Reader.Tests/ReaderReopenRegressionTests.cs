#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using ReadAlongTrial;
using VsCopilotChatVoice.History;

internal static class ReaderReopenRegressionTests
{
    private static int assertions;
    private static void Check(bool condition, string message)
    { assertions++; if (!condition) throw new InvalidOperationException(message); }
    private static void Throws<T>(Action action, string message) where T : Exception
    { bool caught = false; try { action(); } catch (T) { caught = true; } Check(caught, message); }
    private sealed class Clock : IReplyPlaybackClock { public TimeSpan Now { get; set; } }
    private sealed class Source : ICompletedReplySource
    {
        public CapturedConversationIdentity Origin { get; set; } = Identity();
        private Action<CapturedReplyInput>? changed;
        internal CapturedReplyInput? Replay;
        internal int Subscribers;
        public event Action<CapturedReplyInput> CompletedReply
        { add { changed += value; Subscribers++; if (Replay != null) value(Replay); } remove { changed -= value; Subscribers--; } }
        internal Action<CapturedReplyInput>? Saved => changed;
        internal void Emit(string id) => changed?.Invoke(Input(Origin, id));
        internal void Emit(CapturedReplyInput input) => changed?.Invoke(input);
    }
    private sealed class Timer : IDisposable
    {
        internal Action? Callback;
        internal int Starts, Disposals;
        internal bool FailStart, FailDispose;
        internal IDisposable Start(Action callback)
        {
            if (FailStart) throw new IOException("Synthetic timer start failure.");
            Callback = callback; Starts++; return this;
        }
        internal void Fire() => Callback?.Invoke();
        public void Dispose()
        {
            Disposals++; Callback = null;
            if (FailDispose) throw new IOException("Synthetic timer disposal failure.");
        }
    }
    private sealed class Host : IReaderReopenHost
    {
        public CapturedConversationIdentity Origin { get; set; } = Identity();
        private Action<ReaderReopenSignal>? changed;
        internal int Subscribers, Shows, Disposals;
        internal bool AutoOpen = true, FocusUnchanged = true, FailShow, FailDeliver, FailDispose;
        internal long Generation;
        internal Action? DuringShow, DuringDeliver;
        internal Action<ReaderReopenSignal>? Saved => changed;
        internal Action<ReaderReopenSignal>? LastCallback;
        internal readonly List<string> Replies = new List<string>();
        internal readonly List<string> Texts = new List<string>();
        internal readonly List<ReaderReopenContext> Contexts = new List<ReaderReopenContext>();
        public event Action<ReaderReopenSignal> Changed
        { add { changed += value; LastCallback = value; Subscribers++; } remove { changed -= value; Subscribers--; } }
        public void ShowWithoutActivation(long generation)
        {
            Shows++; Generation = generation; DuringShow?.Invoke();
            if (FailShow) throw new IOException("Synthetic show failure.");
            if (AutoOpen) Signal(ReaderReopenState.Opened, FocusUnchanged);
        }
        internal void Signal(ReaderReopenState state, bool unchanged = false, long? generation = null) =>
            changed?.Invoke(new ReaderReopenSignal(generation ?? Generation, state, unchanged));
        public void Deliver(CapturedReply reply, ReaderReopenContext context)
        {
            if (FailDeliver) throw new IOException("Synthetic delivery failure.");
            Replies.Add(reply.ReplyId); Texts.Add(reply.Detailed[0].Text); Contexts.Add(context); DuringDeliver?.Invoke();
        }
        public void Dispose()
        { Disposals++; if (FailDispose) throw new IOException("Synthetic host cleanup failure."); }
    }
    private sealed class Fixture : IDisposable
    {
        internal readonly string Root = Path.Combine(Path.GetTempPath(), "vcv-reopen-" + Guid.NewGuid().ToString("N"));
        internal readonly Source Source = new Source();
        internal readonly Clock Clock = new Clock();
        internal readonly Timer Timer = new Timer();
        internal readonly List<Host> Hosts = new List<Host>();
        internal readonly List<ReaderReopenStatus> Status = new List<ReaderReopenStatus>();
        internal readonly List<ReplyDeliveryStatus> Admissions = new List<ReplyDeliveryStatus>();
        internal ReaderReopenIntent Intent = new ReaderReopenIntent(true);
        internal Action<Host>? Configure;
        internal Func<ReaderReopenContext, IReaderReopenHost>? Factory;
        internal ReaderReopenCoordinator? Coordinator;
        internal Action<CapturedReplyInput>? SavedSource;
        internal Action? SavedTimer;
        internal string Version => Path.Combine(Root, "version.txt");
        internal ReaderReopenCoordinator Bind()
        {
            Coordinator = ReaderReopenCoordinator.Create("1", Source.Origin, Root, Version, Source, Clock, () => Intent,
                context =>
                {
                    if (Factory != null) return Factory(context);
                    var host = new Host { Origin = context.Origin }; Configure?.Invoke(host); Hosts.Add(host); return host;
                }, Timer.Start, Admissions.Add, Status.Add)!;
            SavedSource = Source.Saved; SavedTimer = Timer.Callback;
            return Coordinator;
        }
        public void Dispose()
        { try { Coordinator?.Dispose(); } finally { if (Directory.Exists(Root)) Directory.Delete(Root, true); } }
    }
    private static CapturedConversationIdentity Identity() => new CapturedConversationIdentity(Guid.NewGuid(), Guid.NewGuid(), "offline-reopen");
    private static CapturedReplyInput Input(CapturedConversationIdentity origin, string id) => new CapturedReplyInput
    {
        Origin = origin, ReplyId = id, Completed = true,
        Detailed = new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = "Synthetic reply " + id + "." } },
        Concise = new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = "Short synthetic " + id + "." } }
    };
    private static void Terminal(Fixture fixture, ReaderReopenStatus failure)
    {
        Check(fixture.Coordinator!.Failure == failure && fixture.Status.Contains(failure) && fixture.Source.Subscribers == 0 && fixture.Timer.Disposals == 1,
            "Terminal failure did not retain its notice and release the source/timer.");
        int status = fixture.Status.Count, admissions = fixture.Admissions.Count, hosts = fixture.Hosts.Count;
        fixture.SavedSource?.Invoke(Input(fixture.Source.Origin, "late-terminal")); fixture.SavedTimer?.Invoke();
        foreach (Host host in fixture.Hosts)
            if (host.Generation > 0) host.LastCallback?.Invoke(new ReaderReopenSignal(host.Generation, ReaderReopenState.Opened, true));
        fixture.Coordinator.Dispose();
        Check(fixture.Status.Count == status && fixture.Admissions.Count == admissions && fixture.Hosts.Count == hosts && fixture.Timer.Disposals == 1,
            "Saved terminal callbacks were active or repeated disposal changed ownership.");
        var catalog = (CapturedReplyCatalog)typeof(ReaderReopenCoordinator).GetField("catalog", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(fixture.Coordinator)!;
        Throws<ObjectDisposedException>(() => catalog.Snapshot(), "Terminal failure retained reply content in a live catalog.");
    }
    private static void Policy()
    {
        foreach (string? gate in new[] { null, "", "0", "true", "01", " 1", "1 " })
            Check(ReaderReopenCoordinator.Create(gate, null!, "", "", null!, null!, null!, null!, null!, null!, null!) == null,
                "Gate-off reopen touched source, preferences, timer or factory.");
        using var fixture = new Fixture();
        fixture.Intent = new ReaderReopenIntent(false); fixture.Bind();
        Check(fixture.Source.Subscribers == 1 && fixture.Timer.Starts == 1 && !Directory.Exists(fixture.Root), "Binding changed preferences or ownership.");
        fixture.Source.Emit("speaker-off");
        Check(fixture.Hosts.Count == 0 && fixture.Status.Last() == ReaderReopenStatus.Suppressed, "Speaker Off reopened the Reader.");
        fixture.Intent = new ReaderReopenIntent(true, paused: true); fixture.Source.Emit("paused");
        fixture.Intent = new ReaderReopenIntent(true, dictating: true); fixture.Source.Emit("dictating");
        Check(fixture.Hosts.Count == 0, "Paused or dictating state reopened the Reader.");
        fixture.Intent = new ReaderReopenIntent(true); fixture.Timer.Fire();
        Check(fixture.Hosts.Count == 0, "Resuming replayed an old suppressed reply.");
        ReplyVersionPreference.Save(fixture.Version, true); byte[] remembered = File.ReadAllBytes(fixture.Version);
        fixture.Source.Emit("first");
        Host first = fixture.Hosts.Single();
        Check(first.Shows == 1 && first.Replies.SequenceEqual(new[] { "first" }) && fixture.Status.Contains(ReaderReopenStatus.Opened), "New accepted reply did not reopen/deliver after acknowledgement.");
        Check(first.Contexts[0].PreferenceRoot == fixture.Root && first.Contexts[0].VersionPreferencePath == fixture.Version &&
            first.Contexts[0].Intent.Speaker && File.ReadAllBytes(fixture.Version).SequenceEqual(remembered), "Reopen lost pinned preference paths or modified saved mode.");
        fixture.Source.Emit("first");
        var conflict = Input(fixture.Source.Origin, "first"); conflict.Detailed![0].Text = "Conflicting synthetic reply."; fixture.Source.Emit(conflict);
        Check(first.Replies.Count == 1 && fixture.Admissions.Last() == ReplyDeliveryStatus.ConflictingReplyId, "Duplicate/conflicting ID triggered another reopen.");
        fixture.Source.Emit(Input(Identity(), "wrong"));
        var incomplete = Input(fixture.Source.Origin, "incomplete"); incomplete.Completed = false; fixture.Source.Emit(incomplete);
        Check(first.Replies.Count == 1 && fixture.Admissions.Last() == ReplyDeliveryStatus.Incomplete, "Wrong-origin or incomplete reply entered delivery.");
        fixture.Intent = new ReaderReopenIntent(true, paused: true); fixture.Source.Emit("paused-visible");
        Check(first.Replies.Last() == "paused-visible" && first.Contexts.Last().Intent.Paused && first.Shows == 1, "Visible-reader delivery erased the pause intent or re-showed it.");
        fixture.Intent = new ReaderReopenIntent(false); fixture.Source.Emit("off-visible");
        Check(!first.Contexts.Last().Intent.Speaker, "Visible host did not receive Speaker Off intent.");
        var firstLate = first.Saved;
        first.Signal(ReaderReopenState.Closed);
        Check(first.Disposals == 1 && first.Subscribers == 0, "Dismissed host resources were not retired.");
        Check(fixture.Source.Subscribers == 1 && fixture.Timer.Disposals == 0, "Ordinary dismissal incorrectly disposed the reusable coordinator.");
        fixture.Source.Emit("off-after-close");
        fixture.Intent = new ReaderReopenIntent(true); fixture.Source.Emit("first"); fixture.Timer.Fire();
        Check(fixture.Hosts.Count == 1, "Duplicate/resume reopened a dismissed Reader.");
        fixture.Source.Emit("fresh-after-close");
        Check(fixture.Hosts.Count == 2 && fixture.Hosts[1].Replies.SequenceEqual(new[] { "fresh-after-close" }), "Fresh post-dismissal reply did not create a new isolated host.");
        Check(fixture.Hosts[1].Contexts[0].VersionPreferencePath == fixture.Version && ReplyVersionPreference.Load(fixture.Version), "Reopen did not preserve saved Concise intent.");
        firstLate?.Invoke(new ReaderReopenSignal(first.Generation, ReaderReopenState.Closed));
        Check(fixture.Hosts[1].Disposals == 0, "An old host callback retired the replacement host.");

        using var delayed = new Fixture(); delayed.Configure = host => host.AutoOpen = false; delayed.Bind();
        var mutable = Input(delayed.Source.Origin, "one"); delayed.Source.Emit(mutable);
        mutable.Detailed![0].Text = "Changed after admission.";
        delayed.Source.Emit("two"); delayed.Source.Emit("three");
        Host pending = delayed.Hosts.Single();
        Check(pending.Replies.Count == 0 && pending.Shows == 1, "Submission was treated as acknowledged visibility or created parallel hosts.");
        pending.Signal(ReaderReopenState.Opened, true, pending.Generation + 1);
        Check(pending.Replies.Count == 0, "Wrong-generation visibility delivered pending replies.");
        pending.Signal(ReaderReopenState.Opened, true);
        Check(pending.Replies.SequenceEqual(new[] { "one", "two", "three" }), "Rapid accepted replies were coalesced out of read-all ordering.");
        Check(pending.Texts[0] == "Synthetic reply one.", "Pending reopen retained caller-mutable reply data.");
        pending.Signal(ReaderReopenState.Opened, true);
        Check(pending.Replies.Count == 3, "Duplicate visibility acknowledgement replayed replies.");

        using var capacity = new Fixture(); capacity.Configure = host => host.AutoOpen = false; capacity.Bind();
        for (int i = 0; i < CapturedReplyCatalog.MaxReplies + 1; i++) capacity.Source.Emit("capacity-" + i);
        Check(capacity.Hosts.Count == 1 && capacity.Admissions.Last() == ReplyDeliveryStatus.CapacityExceeded, "Reopen bypassed the existing catalog capacity.");
        capacity.Hosts[0].Signal(ReaderReopenState.Opened, true);
        Check(capacity.Hosts[0].Replies.Count == CapturedReplyCatalog.MaxReplies, "Capacity overflow delivered a rejected reply.");

        using var replay = new Fixture(); replay.Source.Replay = Input(replay.Source.Origin, "subscription-replay"); replay.Bind();
        Check(replay.Hosts.Single().Replies.SequenceEqual(new[] { "subscription-replay" }) && replay.Timer.Starts == 1, "Synchronous source replay raced timer/subscription ownership.");
    }
    private static void Cleanup()
    {
        using var timeout = new Fixture(); timeout.Configure = host => host.AutoOpen = false; timeout.Bind(); timeout.Source.Emit("timeout");
        Host stalled = timeout.Hosts.Single(); var late = stalled.Saved;
        timeout.Clock.Now = TimeSpan.FromSeconds(5); timeout.Timer.Fire();
        Check(timeout.Coordinator!.Failure == ReaderReopenStatus.OpenTimeout && stalled.Disposals == 1 && stalled.Subscribers == 0,
            "Bounded reopen timeout did not report failure and retire host ownership.");
        late?.Invoke(new ReaderReopenSignal(stalled.Generation, ReaderReopenState.Opened, true)); timeout.Source.Emit("no-retry");
        Check(stalled.Replies.Count == 0 && timeout.Hosts.Count == 1, "Late acknowledgement or fresh reply retried a failed reopen.");
        Terminal(timeout, ReaderReopenStatus.OpenTimeout);
        using var signalledFailure = new Fixture(); signalledFailure.Configure = host => host.AutoOpen = false;
        signalledFailure.Bind(); signalledFailure.Source.Emit("host-signalled-failure");
        signalledFailure.Hosts[0].Signal(ReaderReopenState.Failed);
        Check(signalledFailure.Hosts[0].Disposals == 1, "A signalled host failure did not retire its lease.");
        Terminal(signalledFailure, ReaderReopenStatus.HostFailed);

        using var failedTerminalTimer = new Fixture(); failedTerminalTimer.Configure = host => host.AutoOpen = false;
        failedTerminalTimer.Bind(); failedTerminalTimer.Source.Emit("terminal-timer-failure"); failedTerminalTimer.Timer.FailDispose = true;
        failedTerminalTimer.Clock.Now = TimeSpan.FromSeconds(5);
        Throws<IOException>(failedTerminalTimer.Timer.Fire, "Terminal timer disposal failure was hidden.");
        Check(failedTerminalTimer.Hosts[0].Disposals == 1, "Timer disposal failure skipped terminal host cleanup.");
        Terminal(failedTerminalTimer, ReaderReopenStatus.OpenTimeout);
        foreach (ReaderReopenStatus failure in new[] { ReaderReopenStatus.FocusChanged, ReaderReopenStatus.HostFailed, ReaderReopenStatus.HostOriginChanged })
        {
            using var fixture = new Fixture();
            fixture.Configure = host =>
            {
                if (failure == ReaderReopenStatus.FocusChanged) host.FocusUnchanged = false;
                if (failure == ReaderReopenStatus.HostFailed) host.FailShow = true;
                if (failure == ReaderReopenStatus.HostOriginChanged) host.Origin = Identity();
            };
            fixture.Bind(); fixture.Source.Emit("refusal");
            Check(fixture.Coordinator!.Failure == failure && fixture.Hosts.Single().Disposals == 1 && fixture.Hosts[0].Replies.Count == 0,
                "Presentation failure was hidden or delivered content before acceptance.");
            Terminal(fixture, failure);
        }
        using var owner = new Fixture(); owner.Configure = host => host.AutoOpen = false; owner.Bind(); owner.Source.Emit("owner");
        Host owned = owner.Hosts.Single(); var ownerLate = owned.Saved; var sourceLate = owner.Source.Saved; var timerLate = owner.Timer.Callback;
        owner.Coordinator!.OwnerExited(); owner.Coordinator.Dispose();
        Check(owner.Source.Subscribers == 0 && owned.Subscribers == 0 && owned.Disposals == 1 && owner.Timer.Disposals == 1,
            "Owner exit did not release host, event subscription and timer exactly once.");
        ownerLate?.Invoke(new ReaderReopenSignal(owned.Generation, ReaderReopenState.Opened, true));
        sourceLate?.Invoke(Input(owner.Source.Origin, "late-source")); timerLate?.Invoke();
        Check(owner.Hosts.Count == 1 && owned.Replies.Count == 0 && !Directory.Exists(owner.Root), "Late callbacks after shutdown recreated resources or preferences.");

        using var cancelDuringShow = new Fixture(); cancelDuringShow.Configure = host => host.DuringShow = () => cancelDuringShow.Coordinator!.OwnerExited();
        cancelDuringShow.Bind(); cancelDuringShow.Source.Emit("closing-show");
        Check(cancelDuringShow.Hosts.Single().Disposals == 1 && cancelDuringShow.Hosts[0].Replies.Count == 0 && cancelDuringShow.Timer.Disposals == 1,
            "Synchronous owner exit during Show revived its acknowledgement.");
        using var closeDuringDelivery = new Fixture(); closeDuringDelivery.Configure = host => { host.AutoOpen = false; host.DuringDeliver = () => host.Signal(ReaderReopenState.Closed); };
        closeDuringDelivery.Bind(); closeDuringDelivery.Source.Emit("one"); closeDuringDelivery.Source.Emit("two");
        closeDuringDelivery.Hosts[0].Signal(ReaderReopenState.Opened, true);
        Check(closeDuringDelivery.Hosts[0].Replies.SequenceEqual(new[] { "one" }) && closeDuringDelivery.Hosts[0].Disposals == 1,
            "Closure during delivery continued into another queued reply.");
        using var intentChange = new Fixture(); intentChange.Configure = host => host.AutoOpen = false; intentChange.Bind(); intentChange.Source.Emit("intent-change");
        intentChange.Intent = new ReaderReopenIntent(true, dictating: true); intentChange.Hosts[0].Signal(ReaderReopenState.Opened, true);
        Check(intentChange.Hosts[0].Disposals == 1 && intentChange.Hosts[0].Replies.Count == 0 && intentChange.Status.Last() == ReaderReopenStatus.Suppressed,
            "Dictation started during presentation but did not suppress the pending delivery.");

        using var badDelivery = new Fixture(); badDelivery.Configure = host => host.FailDeliver = true; badDelivery.Bind(); badDelivery.Source.Emit("deliver-failed");
        Check(badDelivery.Coordinator!.Failure == ReaderReopenStatus.HostFailed && badDelivery.Hosts[0].Disposals == 1, "Failed host delivery did not retire explicitly.");
        Terminal(badDelivery, ReaderReopenStatus.HostFailed);
        using var badCleanup = new Fixture(); badCleanup.Configure = host => host.FailDispose = true; badCleanup.Bind(); badCleanup.Source.Emit("cleanup-failed");
        badCleanup.Hosts[0].Signal(ReaderReopenState.Closed);
        Check(badCleanup.Coordinator!.Failure == ReaderReopenStatus.CleanupFailed && badCleanup.Status.Contains(ReaderReopenStatus.CleanupFailed) && badCleanup.Hosts[0].Subscribers == 0,
            "Failed host disposal was hidden or left its callback attached.");
        Check(badCleanup.Status.Last() == ReaderReopenStatus.CleanupFailed, "A success-shaped Closed notice overwrote cleanup failure.");
        Terminal(badCleanup, ReaderReopenStatus.CleanupFailed);

        using var changedOrigin = new Fixture(); changedOrigin.Bind(); changedOrigin.Source.Emit("origin-one");
        changedOrigin.Hosts[0].Origin = Identity(); changedOrigin.Source.Emit("origin-two");
        Check(changedOrigin.Coordinator!.Failure == ReaderReopenStatus.HostOriginChanged && changedOrigin.Hosts[0].Replies.Count == 1 && changedOrigin.Hosts[0].Disposals == 1,
            "Visible host origin changes were not fenced before another delivery.");
        Terminal(changedOrigin, ReaderReopenStatus.HostOriginChanged);
        using var factoryFailure = new Fixture(); factoryFailure.Factory = _ => throw new IOException("Synthetic factory failure."); factoryFailure.Bind(); factoryFailure.Source.Emit("factory-failed");
        Check(factoryFailure.Coordinator!.Failure == ReaderReopenStatus.HostFailed && factoryFailure.Admissions.Last() == ReplyDeliveryStatus.Added,
            "Factory failure hid the admitted reply or did not report presentation failure.");
        Terminal(factoryFailure, ReaderReopenStatus.HostFailed);

        using var failedStart = new Fixture(); failedStart.Timer.FailStart = true;
        Throws<IOException>(() => failedStart.Bind(), "Timer setup failure was hidden.");
        Check(failedStart.Source.Subscribers == 0, "Timer construction failure leaked the reply subscription.");
        using var failedReplayIntent = new Fixture();
        failedReplayIntent.Source.Replay = Input(failedReplayIntent.Source.Origin, "failed-replay-intent");
        Throws<IOException>(() => ReaderReopenCoordinator.Create("1", failedReplayIntent.Source.Origin, failedReplayIntent.Root,
            failedReplayIntent.Version, failedReplayIntent.Source, failedReplayIntent.Clock,
            () => throw new IOException("Synthetic replay context failure."), _ => new Host(),
            failedReplayIntent.Timer.Start, failedReplayIntent.Admissions.Add, failedReplayIntent.Status.Add),
            "Post-timer replay setup failure was hidden.");
        Check(failedReplayIntent.Source.Subscribers == 0 && failedReplayIntent.Timer.Starts == 1 && failedReplayIntent.Timer.Disposals == 1,
            "Post-timer construction failure leaked its timer or source lease.");
        failedReplayIntent.Timer.Fire();
        Check(failedReplayIntent.Hosts.Count == 0 && !Directory.Exists(failedReplayIntent.Root), "A failed constructor's timer remained live.");
        using var failedTimerDispose = new Fixture(); failedTimerDispose.Bind(); failedTimerDispose.Source.Emit("timer-cleanup"); failedTimerDispose.Timer.FailDispose = true;
        Throws<IOException>(() => failedTimerDispose.Coordinator!.Dispose(), "Timer disposal failure was hidden.");
        Check(failedTimerDispose.Hosts[0].Disposals == 1 && failedTimerDispose.Source.Subscribers == 0, "Timer failure skipped host/source cleanup.");

        using var lateFactory = new Fixture(); lateFactory.Bind();
        var returned = new Host { Origin = lateFactory.Source.Origin };
        lateFactory.Factory = _ => { lateFactory.Coordinator!.OwnerExited(); return returned; };
        lateFactory.Source.Emit("late-factory");
        Check(returned.Disposals == 1 && returned.Shows == 0 && lateFactory.Timer.Disposals == 1, "Obsolete factory result became the current host.");

        using var affinity = new Fixture(); affinity.Bind();
        Throws<InvalidOperationException>(() => Task.Run(() => affinity.Coordinator!.Tick()).GetAwaiter().GetResult(), "Non-owner timer callback was accepted.");
        affinity.Clock.Now = TimeSpan.FromSeconds(1); affinity.Timer.Fire(); affinity.Clock.Now = TimeSpan.Zero;
        Throws<InvalidOperationException>(affinity.Timer.Fire, "Backwards clock was silently accepted.");
        affinity.Clock.Now = TimeSpan.FromSeconds(1);
        Throws<ArgumentException>(() => new ReaderReopenSignal(0, ReaderReopenState.Opened), "Invalid presentation generation was accepted.");
        using var relative = new Fixture();
        Throws<ArgumentException>(() => ReaderReopenCoordinator.Create("1", relative.Source.Origin, "relative", relative.Version,
            relative.Source, relative.Clock, () => relative.Intent, _ => new Host(), relative.Timer.Start, relative.Admissions.Add, relative.Status.Add),
            "A relative preference root was accepted.");
        Check(relative.Source.Subscribers == 0 && relative.Timer.Starts == 0 && !Directory.Exists(relative.Root), "Invalid path validation created owned effects.");
    }
    internal static int Run(bool cleanup)
    {
        assertions = 0;
        try { if (cleanup) Cleanup(); else Policy(); Console.WriteLine("PASS: " + assertions + (cleanup ? " reopen cleanup assertions." : " reopen policy assertions.")); return 0; }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}