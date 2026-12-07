#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using ReadAlongTrial;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.History;
using VsCopilotChatVoice.Settings;

internal static class ReplyIntegrationRegressionTests
{
    private static int assertions;
    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }
    private static void Throws<T>(Action action, string message) where T : Exception
    {
        bool caught = false;
        try { action(); }
        catch (T) { caught = true; }
        Check(caught, message);
    }

    private sealed class Temp : IDisposable
    {
        internal readonly string Root = Path.Combine(Path.GetTempPath(), "vcv-p6b-" + Guid.NewGuid().ToString("N"));
        public void Dispose() { if (Directory.Exists(Root)) Directory.Delete(Root, true); }
    }
    private sealed class Clock : IReplyPlaybackClock { public TimeSpan Now { get; set; } }
    private sealed class Source : ICompletedReplySource
    {
        public CapturedConversationIdentity Origin { get; set; } = OriginIdentity();
        private Action<CapturedReplyInput>? changed;
        internal int Subscribers;
        internal bool FailSubscribe, FailUnsubscribe;
        internal CapturedReplyInput? Replay;
        internal Action<CapturedReplyInput>? LastAttached;
        public event Action<CapturedReplyInput> CompletedReply
        {
            add
            {
                if (FailSubscribe) throw new IOException("Synthetic subscription failure.");
                changed += value; Subscribers++;
                LastAttached = value;
                if (Replay != null) value(Replay);
            }
            remove { changed -= value; Subscribers = changed?.GetInvocationList().Length ?? 0; if (FailUnsubscribe) throw new IOException("Synthetic unsubscribe failure."); }
        }
        internal Action<CapturedReplyInput>? Saved => changed;
        internal void Emit(CapturedReplyInput input) => changed?.Invoke(input);
    }
    private sealed class Reader : IReplyPlaybackReader
    {
        public CapturedConversationIdentity Origin { get; set; } = OriginIdentity();
        private Action<ReplyReaderSignal>? changed;
        internal int Subscribers;
        public event Action<ReplyReaderSignal> Changed
        {
            add { changed += value; Subscribers++; }
            remove { changed -= value; Subscribers--; }
        }
        internal bool AutoAck = true, Playing, FailStart, FailStop;
        internal Action? DuringStart;
        internal readonly List<ReplyPlaybackDecision> Commands = new List<ReplyPlaybackDecision>();
        internal readonly List<string> Starts = new List<string>();
        internal long Generation;
        internal Action<ReplyReaderSignal>? Saved => changed;
        internal void Signal(ReplyReaderSignal value) => changed?.Invoke(value);
        internal void Ack(ReplyPlaybackDecision command) => Signal(new ReplyReaderSignal(ReplyReaderSignalKind.Acknowledged,
            command.Generation, command.CommandId, command.Action));
        public void Start(CapturedReply reply, ReplyPlaybackDecision command)
        {
            Commands.Add(command);
            if (FailStart) throw new IOException("Synthetic start failure.");
            Check(!Playing && reply.ReplyId == command.ReplyId, "Overlapping or mismatched reader start.");
            Starts.Add(reply.ReplyId); Playing = true; Generation = command.Generation;
            DuringStart?.Invoke();
            if (AutoAck) Ack(command);
        }
        public void Pause(ReplyPlaybackDecision command) { Commands.Add(command); Playing = false; if (AutoAck) Ack(command); }
        public void Resume(ReplyPlaybackDecision command) { Commands.Add(command); Playing = true; if (AutoAck) Ack(command); }
        public void Stop(ReplyPlaybackDecision command)
        {
            Commands.Add(command);
            if (FailStop) throw new TimeoutException("Synthetic stop failure.");
            Playing = false;
            if (AutoAck) Ack(command);
        }
        internal void Complete() { Playing = false; Signal(new ReplyReaderSignal(ReplyReaderSignalKind.Completed, Generation)); }
    }
    private static CapturedConversationIdentity OriginIdentity() => new CapturedConversationIdentity(Guid.NewGuid(), Guid.NewGuid(), "offline-reply");
    private static CapturedReplyInput Input(CapturedConversationIdentity origin, string id, string text = "Synthetic reply.") => new CapturedReplyInput
    {
        Origin = origin, ReplyId = id, Completed = true,
        Detailed = new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = text } }
    };
    private static VoiceSettingsPatch SpeakerPatch(bool? value) =>
        new VoiceSettingsPatch(new VoiceOverrides(speakerEnabled: value), new[] { VoiceSetting.SpeakerEnabled });

    private static void Persistence()
    {
        using var temp = new Temp();
        foreach (string? gate in new[] { null, "", "0", "true", "01", " 1", "1 " })
            Check(SpeakerPreferences.Create(gate, "invalid path") == null, "An unset/malformed gate activated storage.");
        var port = SpeakerPreferences.Create("1", temp.Root)!;
        string solution = Path.Combine(temp.Root, "first.sln"), otherSolution = Path.Combine(temp.Root, "second.slnx");
        var model = new SpeakerStateModel(temp.Root, solution, port);
        Check(!model.State.Value && model.State.Origin == SettingOrigin.BuiltIn && !Directory.Exists(temp.Root), "Missing read changed storage or default Off.");
        model.Set(SettingOrigin.Global, true);
        Check(File.Exists(Path.Combine(temp.Root, "global.xml")), "Global Speaker was not persisted.");
        Check(!File.Exists(Path.Combine(temp.Root, "unused-legacy.txt")),
            "Speaker persistence imported or created a legacy preference.");
        var reopened = new SpeakerStateModel(temp.Root, solution, SpeakerPreferences.Create("1", temp.Root)!);
        Check(reopened.State.Value && reopened.State.Origin == SettingOrigin.Global, "Reopen lost global state.");
        model.Set(SettingOrigin.Solution, false);
        reopened.Refresh();
        Check(!reopened.State.Value && reopened.State.Origin == SettingOrigin.Solution, "Solution precedence was not persisted.");
        var other = new SpeakerStateModel(temp.Root, otherSolution, port);
        Check(other.State.Value && other.State.Origin == SettingOrigin.Global, "Solution values leaked to another solution.");
        model.Set(SettingOrigin.Window, true);
        Check(model.State.Value && !new SpeakerStateModel(temp.Root, solution, port).State.Value, "Window override reached disk.");
        model.Set(SettingOrigin.Window, null); model.Set(SettingOrigin.Solution, null);
        Check(model.State.Value && model.State.Origin == SettingOrigin.Global, "Removing an override lost inheritance.");
        Check(new SpeakerStateModel(temp.Root.ToUpperInvariant(), solution.ToUpperInvariant(), port).State.Value, "Canonical root/solution identity changed.");

        var store = new ScopedSettingsStore(temp.Root, Path.Combine(temp.Root, "unused-legacy.txt"), importLegacy: false);
        store.UpdateGlobal(new VoiceSettingsPatch(new VoiceOverrides(rate: 4, volume: 71, holdKey: HoldGestureKey.RightCtrl),
            new[] { VoiceSetting.Rate, VoiceSetting.Volume, VoiceSetting.HoldKey }));
        string path = Path.Combine(temp.Root, "global.xml");
        byte[] original = File.ReadAllBytes(path);
        using (var previous = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
        {
            model.Set(SettingOrigin.Global, false);
            using var bytes = new MemoryStream(); previous.CopyTo(bytes);
            Check(bytes.ToArray().SequenceEqual(original), "Atomic publication changed a held previous revision.");
        }
        VoiceOverrides persisted = port.Read(temp.Root, SettingOrigin.Global, null);
        Check(persisted.SpeakerEnabled == false && persisted.Rate == 4 && persisted.Volume == 71 &&
            persisted.HoldKey == HoldGestureKey.RightCtrl, "Speaker patch destroyed unrelated settings.");
        Check(Directory.GetFiles(temp.Root, "*.tmp").Length == 0, "Atomic publication left a pending file.");

        long revision = store.PeekGlobal().Revision;
        Task.WaitAll(Enumerable.Range(0, 12).Select(i => Task.Run(() =>
            SpeakerPreferences.Create("1", temp.Root)!.Update(temp.Root, SettingOrigin.Global, null, SpeakerPatch(i % 2 == 0)))).ToArray());
        Check(store.PeekGlobal().Revision == revision + 12 && store.PeekGlobal().Values.Rate == 4, "Concurrent updates lost a revision or unrelated field.");
        foreach (bool? value in new bool?[] { true, false, null })
        {
            model.Set(SettingOrigin.Global, value);
            Check(port.Read(temp.Root, SettingOrigin.Global, null).SpeakerEnabled == value, "Exact nullable receipt failed.");
        }
        Throws<ArgumentException>(() => port.Read(temp.Root + "-other", SettingOrigin.Global, null), "Another preference root was accepted.");
        Throws<ArgumentException>(() => port.Read(temp.Root, SettingOrigin.Window, null), "Window values were persisted.");
        Throws<ArgumentException>(() => port.Read(temp.Root, SettingOrigin.Global, solution), "Global scope accepted a solution.");
        Throws<ArgumentException>(() => port.Read(temp.Root, SettingOrigin.Solution, null), "Missing solution was accepted.");
        Throws<ArgumentException>(() => port.Read(temp.Root, SettingOrigin.Solution, Path.Combine(temp.Root, "bad.txt")), "Invalid solution was accepted.");
        Throws<ArgumentException>(() => port.Update(temp.Root, SettingOrigin.Global, null,
            new VoiceSettingsPatch(new VoiceOverrides(rate: 1), new[] { VoiceSetting.Rate })), "The Speaker port changed another field.");
        Throws<ArgumentException>(() => port.Update(temp.Root, SettingOrigin.Global, null,
            new VoiceSettingsPatch(new VoiceOverrides(speakerEnabled: true, rate: 4), new[] { VoiceSetting.SpeakerEnabled, VoiceSetting.Rate })),
            "A multi-field patch entered the Speaker port.");
        Check(!Directory.Exists(temp.Root + "-other"), "Root refusal created storage.");
        Throws<InvalidOperationException>(() => Task.Run(() => model.Set(SettingOrigin.Window, true)).GetAwaiter().GetResult(), "Speaker model lost thread affinity.");

        model.Set(SettingOrigin.Global, true);
        byte[] beforeFailure = File.ReadAllBytes(path);
        using (var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Throws<IOException>(() => model.Set(SettingOrigin.Global, false), "A locked preference returned a success receipt.");
            Check(model.State.Value, "Failed write changed the remembered state.");
        }
        Check(File.ReadAllBytes(path).SequenceEqual(beforeFailure), "A failed write changed preference bytes.");
        foreach (string corrupt in new[] { "<broken", "<voiceSettings version=\"9\" revision=\"1\"/>",
            "<voiceSettings version=\"1\" revision=\"1\" speaker=\"invalid\"/>",
            "<!DOCTYPE voiceSettings [<!ENTITY x 'true'>]><voiceSettings version=\"1\" revision=\"1\" speaker=\"&x;\"/>",
            "<voiceSettings version=\"1\" revision=\"1\" unknown=\"true\"/>", new string('x', 16385) })
        {
            File.WriteAllText(path, corrupt, new UTF8Encoding(false));
            byte[] damaged = File.ReadAllBytes(path);
            Throws<InvalidDataException>(() => model.Refresh(), "Corruption was silently defaulted.");
            Check(model.State.Value, "Failed refresh discarded the last confirmed state.");
            Throws<InvalidDataException>(() => model.Set(SettingOrigin.Global, false), "Corrupt settings were overwritten.");
            Check(File.ReadAllBytes(path).SequenceEqual(damaged) && Directory.GetFiles(temp.Root, "*.tmp").Length == 0,
                "Corrupt update mutated storage or left pending files.");
        }
    }

    private static void Delivery()
    {
        var origin = OriginIdentity(); var source = new Source { Origin = origin };
        using var catalog = new CapturedReplyCatalog(origin);
        var statuses = new List<ReplyDeliveryStatus>();
        foreach (string? gate in new[] { null, "0", "true", "1 " })
            Check(ReplyDeliveryAdapter.Create(gate, origin, source, catalog.Capture, statuses.Add) == null && source.Subscribers == 0,
                "Disabled delivery subscribed to events.");
        using var adapter = ReplyDeliveryAdapter.Create("1", origin, source, catalog.Capture, statuses.Add)!;
        Check(source.Subscribers == 1, "Enabled delivery did not subscribe exactly once.");
        var a = Input(origin, "A"); source.Emit(a);
        a.Detailed![0].Text = "Mutated caller text.";
        Check(catalog.Snapshot().Replies[0].Detailed[0].Text == "Synthetic reply.", "Delivery retained mutable caller data.");
        source.Emit(Input(origin, "A"));
        source.Emit(Input(origin, "A", "Conflicting text."));
        source.Emit(Input(origin, "B"));
        Check(statuses.SequenceEqual(new[] { ReplyDeliveryStatus.Added, ReplyDeliveryStatus.Duplicate,
            ReplyDeliveryStatus.ConflictingReplyId, ReplyDeliveryStatus.Added }), "Delivery lost explicit admission outcomes.");
        Check(catalog.Snapshot().Replies.Select(r => r.ReplyId).SequenceEqual(new[] { "A", "B" }), "Arrival order or deduplication changed.");
        var partial = Input(origin, "partial"); partial.Completed = false; source.Emit(partial);
        Check(statuses.Last() == ReplyDeliveryStatus.Incomplete, "Partial reply was admitted.");
        source.Emit(Input(OriginIdentity(), "wrong"));
        Check(statuses.Last() == ReplyDeliveryStatus.WrongOrigin, "Another conversation was admitted.");
        source.Origin = OriginIdentity(); source.Emit(Input(origin, "switched"));
        Check(statuses.Last() == ReplyDeliveryStatus.WrongOrigin, "A switched source reused the old origin.");
        source.Origin = origin;
        var malformed = Input(origin, "invalid"); malformed.Detailed = null; source.Emit(malformed);
        Check(statuses.Last() == ReplyDeliveryStatus.InvalidReply, "Malformed content was not reported.");
        for (int i = 2; i < CapturedReplyCatalog.MaxReplies; i++) source.Emit(Input(origin, "R" + i));
        source.Emit(Input(origin, "overflow"));
        Check(statuses.Last() == ReplyDeliveryStatus.CapacityExceeded && catalog.Snapshot().Replies.Count == 64,
            "Capacity overflow evicted a captured reply.");
        Throws<InvalidOperationException>(() => Task.Run(() => source.Emit(Input(origin, "wrong-thread"))).GetAwaiter().GetResult(),
            "Delivery accepted a non-owning thread.");
        Action<CapturedReplyInput>? late = source.Saved;
        adapter.Dispose(); adapter.Dispose();
        int count = statuses.Count;
        source.Emit(Input(origin, "detached")); late!(Input(origin, "late"));
        Check(source.Subscribers == 0 && statuses.Count == count, "Detached delivery processed a late callback.");
        Throws<ArgumentException>(() => ReplyDeliveryAdapter.Create("1", origin, new Source(), catalog.Capture, statuses.Add),
            "Another source identity was bound.");
        foreach (bool rollbackFails in new[] { false, true })
        {
            var replaying = new Source { Origin = origin, Replay = Input(origin, "replayed"), FailUnsubscribe = rollbackFails };
            var replayFailure = new IOException("Synthetic replay receipt failure.");
            int admitted = 0;
            Exception? failure = null;
            try
            {
                ReplyDeliveryAdapter.Create("1", origin, replaying, _ => { admitted++; return CaptureReplyResult.Added; }, _ => throw replayFailure);
            }
            catch (Exception error) { failure = error; }
            Check(rollbackFails ? failure is AggregateException aggregate && ReferenceEquals(aggregate.InnerExceptions[0], replayFailure) &&
                aggregate.InnerExceptions[1] is IOException : ReferenceEquals(failure, replayFailure),
                "Replay rollback erased initialization/retirement failure or returned a successful adapter.");
            Check(replaying.Subscribers == 0, "Failed replay construction retained its source subscriber.");
            replaying.LastAttached!(Input(origin, "late-replay"));
            Check(admitted == 1, "A retained callback revived a failed replay construction.");
        }
    }

    private static ReplyPolicyDriver Driver(Clock clock, Reader reader)
    {
        var driver = ReplyPolicyDriver.Create("1", reader.Origin, clock, reader)!;
        driver.SetSpeaker(true);
        return driver;
    }
    private static void Playback()
    {
        foreach (ReplyQueuePolicy policy in Enum.GetValues(typeof(ReplyQueuePolicy)))
        {
            var reader = new Reader(); var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.SetPolicy(policy); driver.Receive(Input(reader.Origin, "A"));
            Check(driver.Phase == ReplyPlaybackPhase.Playing && reader.Starts.SequenceEqual(new[] { "A" }), "Start acknowledgement was not connected.");
            driver.Receive(Input(reader.Origin, "B")); driver.Receive(Input(reader.Origin, "C"));
            if (policy == ReplyQueuePolicy.SwitchImmediately)
                Check(reader.Starts.SequenceEqual(new[] { "A", "B", "C" }) && reader.Commands.Count(c => c.Action == ReplyPlaybackAction.Stop) == 2,
                    "Immediate policy did not stop before each acknowledged switch.");
            else
            {
                reader.Complete();
                Check(reader.Starts.Last() == (policy == ReplyQueuePolicy.ReadAll ? "B" : "C"), "Completion did not drive the selected queue policy.");
                if (policy == ReplyQueuePolicy.ReadAll) reader.Complete();
                Check(reader.Starts.Last() == "C", "Read-all lost its final reply.");
            }
            driver.Pause(); Check(driver.Phase == ReplyPlaybackPhase.Paused && !reader.Playing, "Pause acknowledgement was not connected.");
            driver.Resume(); Check(driver.Phase == ReplyPlaybackPhase.Playing && reader.Playing, "Resume acknowledgement was not connected.");
            driver.SetSpeaker(false); Check(driver.Phase == ReplyPlaybackPhase.Stopped && !reader.Playing, "Speaker Off did not stop playback.");
            driver.Receive(Input(reader.Origin, "silent"));
            Check(reader.Starts.Last() == "C" && driver.History.Replies.Count == 4, "Speaker Off lost history or spoke a future reply.");
        }
        {
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "A")); var start = reader.Commands.Last();
            Check(driver.Phase == ReplyPlaybackPhase.Starting && !driver.ReaderStopped, "Submission was treated as a start acknowledgement or stopped playback.");
            reader.Ack(start); driver.SetPolicy(ReplyQueuePolicy.SwitchImmediately);
            driver.Receive(Input(reader.Origin, "B")); var stop = reader.Commands.Last();
            driver.Receive(Input(reader.Origin, "C"));
            Check(reader.Starts.Count == 1 && stop.Action == ReplyPlaybackAction.Stop && !driver.ReaderStopped, "Newest reply started or silence was claimed before stop acknowledgement.");
            reader.Ack(start); Check(reader.Starts.Count == 1, "Late start acknowledgement advanced a stop.");
            reader.Signal(new ReplyReaderSignal(ReplyReaderSignalKind.Acknowledged, stop.Generation, stop.CommandId, ReplyPlaybackAction.Pause));
            Check(reader.Starts.Count == 1, "Wrong-action acknowledgement advanced a stop.");
            reader.Ack(stop); Check(reader.Starts.SequenceEqual(new[] { "A", "C" }), "Rapid replies were not coalesced after stop acknowledgement.");
            reader.AutoAck = true; reader.Ack(reader.Commands.Last()); driver.Stop();
            Check(driver.ReaderStopped, "Acknowledged Stop did not publish verified silence.");
        }
        {
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "A")); var start = reader.Commands.Last();
            clock.Now = ReplyPlaybackPolicy.CommandTimeout; driver.Tick();
            Check(driver.Phase == ReplyPlaybackPhase.Starting && driver.Failure == null && reader.Commands.Count == 1,
                "Driver stopped cold startup at the control command deadline.");
            clock.Now = ReplyPlaybackPolicy.StartupTimeout; driver.Tick(); var stop = reader.Commands.Last();
            Check(driver.Failure == "ReaderTimeout" && stop.Action == ReplyPlaybackAction.Stop, "Missing start acknowledgement did not fail visibly and stop.");
            reader.Ack(start); Check(reader.Commands.Count == 2, "Expired acknowledgement resurrected start.");
            clock.Now += ReplyPlaybackPolicy.StopTimeout; driver.Tick();
            Check(driver.Phase == ReplyPlaybackPhase.Failed && driver.Failure == "ReaderStopTimeout" && !driver.ReaderStopped, "Missing stop acknowledgement claimed silence.");
            driver.ResetFailure(false); Check(driver.Phase == ReplyPlaybackPhase.Failed && !driver.ReaderStopped, "Failure reset without stop proof succeeded.");
            driver.ResetFailure(true); Check(driver.Phase == ReplyPlaybackPhase.Stopped && driver.Failure == null && driver.ReaderStopped, "Verified stop did not reset failure or publish its stop proof.");
        }
        {
            // A user Stop whose worker retirement outlived its deadline must not silently disable every later Play.
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); using var driver = Driver(clock, reader);
            Check(ReplyPlaybackPolicy.StopTimeout > ReplyPlaybackPolicy.CommandTimeout, "Stop deadline does not cover worker retirement.");
            driver.Receive(Input(reader.Origin, "long")); reader.Ack(reader.Commands.Last());
            driver.Stop(); var stop = reader.Commands.Last();
            clock.Now = ReplyPlaybackPolicy.CommandTimeout; driver.Tick();
            Check(driver.Phase == ReplyPlaybackPhase.Stopping && driver.Failure == null, "Stop failed at the short control deadline.");
            clock.Now = ReplyPlaybackPolicy.StopTimeout; driver.Tick();
            Check(driver.Phase == ReplyPlaybackPhase.Failed && driver.Failure == "ReaderStopTimeout" && !driver.ReaderStopped, "Expired stop was not visible.");
            int commands = reader.Commands.Count;
            driver.PlayLatest(); Check(reader.Commands.Count == commands, "Failed policy played without recovery.");
            Check(!driver.RecoverFailure(false) && driver.Phase == ReplyPlaybackPhase.Failed, "Recovery without stop proof succeeded.");
            reader.Playing = false; reader.Ack(stop);
            Check(driver.ReaderStopped && driver.Phase == ReplyPlaybackPhase.Failed, "Late stop acknowledgement was not kept as stop proof.");
            Check(driver.RecoverFailure(false) && driver.Phase == ReplyPlaybackPhase.Stopped && driver.Failure == null, "Late-acknowledged stop did not allow recovery.");
            driver.PlayLatest();
            Check(reader.Starts.SequenceEqual(new[] { "long", "long" }) && driver.Phase == ReplyPlaybackPhase.Starting, "Play after a late stop did not start.");
            reader.Ack(reader.Commands.Last()); driver.Receive(Input(reader.Origin, "next"));
            Check(!driver.RecoverFailure(true), "Recovery reported success without a failure.");
        }
        {
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "quiet")); reader.Ack(reader.Commands.Last());
            driver.Stop(); clock.Now = ReplyPlaybackPolicy.StopTimeout; driver.Tick();
            reader.Playing = false;
            Check(driver.RecoverFailure(true) && driver.Phase == ReplyPlaybackPhase.Stopped, "A host-verified quiet reader did not recover.");
        }
        {
            var reader = new Reader(); var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "A")); long old = reader.Generation;
            driver.RequestReadAloudStop(7);
            Check(!reader.Playing && !driver.ReadAloudStopped && driver.CaptureHeld, "A single reader stop claimed the aggregate capture acknowledgement.");
            driver.ReadAloudStopAcknowledged(7, true);
            var gestures = new InputGestureCoordinator(); InputGestureDecision signal = gestures.MouseDown(true, true);
            signal = new InputGestureDecision(new GestureDecision(GestureAction.None, 7, "Synthetic"), GestureState.Listening,
                InputGestureSource.Mouse, true);
            driver.ObserveCapture(signal, true); driver.Receive(Input(reader.Origin, "during"));
            Check(reader.Starts.Count == 1 && driver.CaptureHeld, "Reply spoke during dictation.");
            signal = new InputGestureDecision(new GestureDecision(GestureAction.None, 7, "Synthetic"), GestureState.Transcribing,
                InputGestureSource.Mouse, true);
            driver.ObserveCapture(signal, true); driver.ReadAloudStopAcknowledged(7, true);
            reader.Signal(new ReplyReaderSignal(ReplyReaderSignalKind.Completed, old));
            Check(reader.Starts.Count == 1 && !driver.CaptureHeld, "Capture retirement or late completion resumed old speech.");
            driver.Receive(Input(reader.Origin, "after"));
            Check(reader.Starts.Last() == "after", "A post-capture reply did not restart permitted playback.");
        }
        {
            var reader = new Reader { FailStart = true }; var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "failure"));
            Check(driver.Phase == ReplyPlaybackPhase.Failed && driver.Failure == "ReaderCommandFailed" && !reader.Playing,
                "Reader failure left an active-looking phase.");
            driver.ResetFailure(true);
        }
        {
            var reader = new Reader(); var clock = new Clock(); using var driver = Driver(clock, reader);
            reader.DuringStart = driver.Stop;
            driver.Receive(Input(reader.Origin, "cancel-inline"));
            Check(driver.Phase == ReplyPlaybackPhase.Stopped && !reader.Playing && reader.Commands.Count == 2,
                "Synchronous cancellation was overwritten by a late start acknowledgement.");
        }
        {
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "close")); Action<ReplyReaderSignal>? late = reader.Saved;
            driver.Dispose(); var stop = reader.Commands.Last();
            Check(!driver.IsClosed && reader.Subscribers == 1, "Dispose detached before stop acknowledgement.");
            Throws<ObjectDisposedException>(() => driver.Receive(Input(reader.Origin, "too-late")), "Closing driver accepted a new reply.");
            reader.Ack(stop); Check(driver.IsClosed && reader.Subscribers == 0, "Acknowledged close did not detach.");
            late!(new ReplyReaderSignal(ReplyReaderSignalKind.Completed, stop.Generation)); driver.Dispose();
            Check(reader.Commands.Count == 2, "Late callback or repeated disposal restarted the reader.");
        }
        {
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "detach-while-retiring"));
            Throws<InvalidOperationException>(driver.DetachForRetirement, "A live driver detached without requesting shutdown.");
            driver.Dispose();
            driver.DetachForRetirement(); driver.DetachForRetirement();
            Check(driver.IsClosed && !driver.ReaderStopped && reader.Subscribers == 0,
                "Dispatcher teardown retained callbacks or falsely acknowledged worker retirement.");
            Throws<ObjectDisposedException>(() => driver.PlayLatest(), "A detached retiring driver allowed replay.");
        }
        {
            var reader = new Reader(); var clock = new Clock(); using var driver = Driver(clock, reader);
            CapturedConversationIdentity original = reader.Origin;
            reader.Origin = OriginIdentity(); driver.Receive(Input(original, "wrong"));
            Check(driver.Failure == "ReaderOriginChanged" && reader.Commands.Count == 0, "A changed reader binding received an originating-chat command.");
            reader.Origin = original;
            driver.ResetFailure(true);
            Throws<InvalidOperationException>(() => Task.Run(() => driver.SetSpeaker(false)).GetAwaiter().GetResult(), "Driver accepted a non-owning thread.");
        }
        {
            var reader = new Reader(); var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.Stop(); driver.RequestReadAloudStop(1);
            Check(reader.Commands.Count == 0 && !driver.ReadAloudStopped, "Idle stop fabricated a reader or aggregate-stop acknowledgement.");
            driver.ReadAloudStopAcknowledged(1, false);
            Check(!driver.ReadAloudStopped, "Failed aggregate stop was treated as silence.");
            driver.ResetFailure(true);
        }
        {
            var reader = new Reader { FailStop = true }; var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.Receive(Input(reader.Origin, "stop-failure")); driver.Stop();
            Check(driver.Failure == "ReaderCommandFailed" && reader.Playing, "Failed stop claimed the reader was silent.");
            clock.Now = ReplyPlaybackPolicy.StopTimeout; driver.Tick();
            Check(driver.Phase == ReplyPlaybackPhase.Failed && driver.Failure == "ReaderStopTimeout", "Failed stop had no bounded terminal failure.");
            reader.Playing = false; reader.FailStop = false; driver.ResetFailure(true);
        }
        foreach (bool resuming in new[] { false, true })
        {
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); using var driver = Driver(clock, reader);
            driver.SetPolicy(ReplyQueuePolicy.ReadAll);
            driver.Receive(Input(reader.Origin, "A")); reader.Ack(reader.Commands.Last());
            driver.Receive(Input(reader.Origin, "B")); driver.Pause();
            if (resuming) { reader.Ack(reader.Commands.Last()); driver.Resume(); }
            var oldState = reader.Commands.Last(); reader.Complete();
            if (!resuming)
            {
                Check(driver.Phase == ReplyPlaybackPhase.Stopped && reader.Starts.Count == 1 && !reader.Playing,
                    "Completion bypassed the user's pause intent.");
                reader.Ack(oldState); driver.Resume();
            }
            var next = reader.Commands.Last();
            Check(next.Action == ReplyPlaybackAction.Start && next.ReplyId == "B", "Completion during a state acknowledgement stranded the queue.");
            reader.Ack(oldState); Check(driver.Phase == ReplyPlaybackPhase.Starting, "An old state acknowledgement changed the next reply.");
            reader.Ack(next); reader.AutoAck = true; driver.Stop();
        }
        {
            var reader = new Reader { AutoAck = false }; var clock = new Clock(); using var driver = Driver(clock, reader);
            var original = reader.Origin; driver.Receive(Input(original, "changed-during-start")); var start = reader.Commands.Last();
            reader.Origin = OriginIdentity(); reader.Ack(start);
            Check(driver.Failure == "ReaderOriginChanged" && driver.Phase == ReplyPlaybackPhase.Stopping,
                "A changed reader origin acknowledged another conversation's command.");
            reader.Origin = original; reader.Playing = false; driver.ResetFailure(true);
        }
    }

    private static void Runtime()
    {
        using var temp = new Temp(); var origin = OriginIdentity(); var source = new Source { Origin = origin };
        var reader = new Reader { Origin = origin }; var clock = new Clock(); var statuses = new List<ReplyDeliveryStatus>();
        foreach (string? gate in new[] { null, "0", "true", "01", "1 " })
            Check(ReplyPolicyRuntime.Create(gate, temp.Root, null, origin, clock, source, reader, statuses.Add) == null &&
                !Directory.Exists(temp.Root) && source.Subscribers == 0 && reader.Subscribers == 0, "Disabled runtime created a side effect.");
        var runtime = ReplyPolicyRuntime.Create("1", temp.Root, null, origin, clock, source, reader, statuses.Add)!;
        source.Emit(Input(origin, "off")); Check(!runtime.Speaker.Value && reader.Starts.Count == 0, "Missing remembered state enabled playback.");
        runtime.SetSpeaker(SettingOrigin.Global, true);
        source.Emit(Input(origin, "on")); Check(reader.Starts.SequenceEqual(new[] { "on" }), "Persisted Speaker state was not applied to policy.");
        runtime.SetSpeaker(SettingOrigin.Window, false);
        Check(!reader.Playing && !runtime.Speaker.Value, "Window Off did not stop.");
        runtime.Dispose();
        Check(source.Subscribers == 0 && reader.Subscribers == 0, "Runtime close leaked subscriptions.");
        runtime = ReplyPolicyRuntime.Create("1", temp.Root, null, origin, clock, source, reader, statuses.Add)!;
        Check(runtime.Speaker.Value && reader.Starts.Count == 1, "Restart lost persisted Speaker or replayed old history.");
        source.Emit(Input(origin, "future")); runtime.Dispose();
        Check(reader.Starts.Last() == "future" && !reader.Playing, "Reopened runtime did not handle only subsequent replies.");
        Check(statuses.All(status => status == ReplyDeliveryStatus.Added), "Composition changed delivery receipts.");
        runtime = ReplyPolicyRuntime.Create("1", temp.Root, null, origin, clock, source, reader, statuses.Add)!;
        source.Emit(Input(origin, "unsubscribe-failure"));
        Exception? wrongThread = Task.Run(() =>
        {
            try { runtime.Dispose(); return null; }
            catch (Exception error) { return error; }
        }).GetAwaiter().GetResult();
        Check(wrongThread is InvalidOperationException && reader.Playing && source.Subscribers == 1 && reader.Subscribers == 1,
            "Wrong-thread disposal poisoned ownership or touched active reader resources.");
        source.FailUnsubscribe = true;
        Throws<AggregateException>(runtime.Dispose, "Failed source retirement became a successful runtime close.");
        Check(!reader.Playing && reader.Subscribers == 0 && runtime.Driver.IsClosed && source.Subscribers == 0,
            "Failed source retirement skipped reader Stop and driver disposal.");
        runtime.Dispose(); source.FailUnsubscribe = false;
        source.FailSubscribe = true;
        Throws<IOException>(() => ReplyPolicyRuntime.Create("1", temp.Root, null, origin, clock, source, reader, statuses.Add),
            "Failed subscription returned a runtime.");
        Check(source.Subscribers == 0 && reader.Subscribers == 0, "Failed construction leaked a reader subscription.");
    }

    private static void Isolation(string dll)
    {
        Assembly reader = typeof(ReaderWindow).Assembly, extension = Assembly.LoadFrom(dll);
        foreach (Type type in new[] { typeof(SpeakerPreferences), typeof(ReplyDeliveryAdapter), typeof(ReplyPolicyDriver), typeof(ReplyPolicyRuntime) })
        {
            Type actual = reader.GetType(type.FullName!, true)!;
            Type? native = extension.GetType(type.FullName!, false);
            Check(type == typeof(ReplyPolicyDriver) ? native != null && !native.IsPublic : native == null,
                "Native command-driver sharing widened the API or imported external source/storage adapters.");
            MethodInfo create = actual.GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic)!;
            object?[] arguments = new object?[create.GetParameters().Length];
            Check(create.Invoke(null, arguments) == null, "Actual Reader default gate activated an adapter.");
        }
        Check(reader.GetType("VsCopilotChatVoice.Gestures.GuardedCommitPolicy", false) == null, "Recovery logic was imported just to reuse the thread guard.");
        foreach (AssemblyName reference in reader.GetReferencedAssemblies())
            Check(reference.Name!.IndexOf("Capture", StringComparison.OrdinalIgnoreCase) < 0 && reference.Name.IndexOf("NAudio", StringComparison.OrdinalIgnoreCase) < 0 &&
                reference.Name.IndexOf("InputController", StringComparison.OrdinalIgnoreCase) < 0 && reference.Name.IndexOf("Pill", StringComparison.OrdinalIgnoreCase) < 0,
                "External Reader gained an unrelated capture/controller/pill dependency.");
    }

    internal static int Run(string route, string dll)
    {
        assertions = 0;
        try
        {
            switch (route)
            {
                case "speaker": Persistence(); break;
                case "delivery": Delivery(); break;
                case "driver": Playback(); Runtime(); break;
                default: throw new ArgumentException("Unknown integration probe.");
            }
            Isolation(dll);
            Console.WriteLine("PASS: " + assertions + " " + route + " integration assertions; isolated preferences and fake reply/reader ports only.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }
}