using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using ReadAlongTrial;

// This reusable owner verifies its supplied dispatcher, not the VS Shell's global main thread.
// InvokeAsync never blocks; every continuation touching the model explicitly returns to that dispatcher.
#pragma warning disable VSTHRD001, VSTHRD010

namespace VsCopilotChatVoice.VisualStudio;

internal enum ReaderPlaybackPhase { Stopped, Starting, Speaking, Pausing, Paused, Resuming, Finished, Error, Disposed }

// One reply only. This owner has no view, activation, focus, scrolling or preference-file side effects.
internal sealed class ReaderPlaybackController : IDisposable
{
    private readonly Dispatcher dispatcher;
    private readonly IReaderSpeechBackend backend;
    private readonly Guid replyId;
    private readonly List<Segment> detailed;
    private readonly List<Segment>? concise;
    private List<Segment> segments;
    private bool useConcise;
    private long version = 1;
    private long operation;
    private int index;
    private int position;
    private int promptBase;
    private ReaderPlaybackPhase phase;
    private string? error;
    private IReaderSpeechSession? session;
    private PromptOperation? active;
    private readonly List<Task> starting = new List<Task>();
    private Task retirement = Task.CompletedTask;
    private Task workerRetirement = Task.CompletedTask;
    private bool retirementUnverified;
    // A reply that is still being written: reading the last section waits for more (phase stays Speaking or Paused) instead of finishing,
    // until EndStream. Appended sections continue the same reading without restarting it.
    private bool streamOpen;
    private bool waitingForMore;
    private readonly IDisposable captureStopRegistration;

    internal ReaderPlaybackController(Dispatcher dispatcher, IReaderSpeechBackend backend, Guid replyId,
        List<Segment> detailed, List<Segment>? concise, bool useConcise)
    {
        dispatcher.VerifyAccess();
        if (dispatcher.HasShutdownStarted) throw new InvalidOperationException("The reader dispatcher is shutting down.");
        if (replyId == Guid.Empty) throw new ArgumentException("A reply lifetime identity is required.", nameof(replyId));
        Validate(detailed);
        if (concise != null) { Validate(concise); DocumentBuilder.ValidateVersions(detailed, concise); }
        if (useConcise && concise == null) throw new InvalidOperationException("No Concise version supplied for this reply.");
        this.dispatcher = dispatcher;
        this.backend = backend ?? throw new ArgumentNullException(nameof(backend));
        this.replyId = replyId;
        this.detailed = new List<Segment>(detailed);
        this.concise = concise == null ? null : new List<Segment>(concise);
        this.useConcise = useConcise;
        segments = useConcise ? this.concise! : this.detailed;
        captureStopRegistration = ReadAloudCaptureStop.Register(StopForCaptureAsync);
    }

    private static void Validate(List<Segment> values)
    {
        if (values == null || values.Count == 0) throw new ArgumentException("Readable sections are required.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (Segment value in values)
            if (value == null || string.IsNullOrWhiteSpace(value.Id) || !ids.Add(value.Id) ||
                string.IsNullOrWhiteSpace(value.Spoken) || value.Words.Count == 0 || value.SentenceStarts.Count == 0)
                throw new ArgumentException("Valid, uniquely identified reader sections are required.");
    }

    internal Guid ReplyId { get { dispatcher.VerifyAccess(); return replyId; } }
    internal long Version { get { dispatcher.VerifyAccess(); return version; } }
    internal long Operation { get { dispatcher.VerifyAccess(); return operation; } }
    internal bool IsConcise { get { dispatcher.VerifyAccess(); return useConcise; } }
    internal ReaderPlaybackPhase Phase { get { dispatcher.VerifyAccess(); return phase; } }
    internal string? Error { get { dispatcher.VerifyAccess(); return error; } }
    internal ReadingPosition Position { get { dispatcher.VerifyAccess(); return new ReadingPosition(index, position); } }
    internal int PromptBase { get { dispatcher.VerifyAccess(); return promptBase; } }
    internal long SpeechGeneration { get { dispatcher.VerifyAccess(); return active?.Generation ?? 0; } }
    internal WordAnchor? SelectedWord { get { dispatcher.VerifyAccess(); return segments[index].FindWord(position); } }
    internal bool StreamOpen { get { dispatcher.VerifyAccess(); return streamOpen; } }
    internal bool WaitingForMore { get { dispatcher.VerifyAccess(); return waitingForMore; } }
    internal int SegmentCount { get { dispatcher.VerifyAccess(); return segments.Count; } }

    internal void BeginStream()
    {
        VerifyAlive();
        if (useConcise) throw new InvalidOperationException("Only the single reply version can be streamed.");
        streamOpen = true;
    }

    // Adds sections to the end of the reply. If reading was waiting at the end, it continues with the first new section (or, when paused,
    // resumes there later).
    internal void AppendSegments(List<Segment> added)
    {
        VerifyAlive();
        if (!streamOpen) throw new InvalidOperationException("Sections can only be appended while the reply is streaming.");
        if (added == null || added.Count == 0) return;
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (Segment existing in detailed) ids.Add(existing.Id);
        foreach (Segment value in added)
            if (value == null || string.IsNullOrWhiteSpace(value.Id) || !ids.Add(value.Id) ||
                string.IsNullOrWhiteSpace(value.Spoken) || value.Words.Count == 0 || value.SentenceStarts.Count == 0)
                throw new ArgumentException("Valid, uniquely identified reader sections are required.");
        detailed.AddRange(added);
        if (waitingForMore)
        {
            waitingForMore = false;
            index++;
            position = 0;
            promptBase = 0;
            if (phase == ReaderPlaybackPhase.Speaking) { Track(StartSegmentAsync()); return; }
        }
        Notify();
    }

    // The reply is complete: reading that was waiting at the end finishes now; otherwise it finishes normally at its last section.
    internal void EndStream()
    {
        VerifyAlive();
        if (!streamOpen) return;
        streamOpen = false;
        if (!waitingForMore) return;
        waitingForMore = false;
        if (phase == ReaderPlaybackPhase.Speaking || phase == ReaderPlaybackPhase.Paused) { phase = ReaderPlaybackPhase.Finished; Notify(); }
    }

    // Changed is synchronous on the supplied dispatcher; BackgroundWork passes tasks only, including queued drains.
    internal event Action<ReaderPlaybackController>? Changed;
    internal event Action<Task>? BackgroundWork;
    private void Notify() => Changed?.Invoke(this);
    private void Track(Task task) => BackgroundWork?.Invoke(task);

    internal Task PlayAsync()
    {
        VerifyAlive();
        ReaderSpeechBackend.Log?.Invoke("reader play: phase=" + phase + " section=" + index + "/" + segments.Count + " session=" + (session != null) +
            " waitingForMore=" + waitingForMore + " retirementUnverified=" + retirementUnverified);
        if (waitingForMore && phase == ReaderPlaybackPhase.Paused) { phase = ReaderPlaybackPhase.Speaking; Notify(); return Task.CompletedTask; }
        if (phase == ReaderPlaybackPhase.Paused && active != null) return ChangeStateAsync(false);
        if (phase == ReaderPlaybackPhase.Starting || phase == ReaderPlaybackPhase.Speaking ||
            phase == ReaderPlaybackPhase.Pausing || phase == ReaderPlaybackPhase.Resuming) return Task.CompletedTask;
        if (phase == ReaderPlaybackPhase.Finished) { index = 0; position = 0; }
        return StartSegmentAsync();
    }

    internal Task PauseAsync()
    {
        VerifyAlive();
        if (waitingForMore && phase == ReaderPlaybackPhase.Speaking) { phase = ReaderPlaybackPhase.Paused; Notify(); return Task.CompletedTask; }
        return phase == ReaderPlaybackPhase.Speaking && active != null ? ChangeStateAsync(true) : Task.CompletedTask;
    }

    internal Task SeekAsync(ReadingPosition target)
    {
        VerifyAlive();
        if (target.Segment < 0 || target.Segment >= segments.Count || target.Offset < 0 ||
            target.Offset >= segments[target.Segment].Spoken.Length) throw new ArgumentOutOfRangeException(nameof(target));
        bool playing = phase == ReaderPlaybackPhase.Speaking;
        bool paused = phase == ReaderPlaybackPhase.Paused || phase == ReaderPlaybackPhase.Pausing;
        index = target.Segment;
        position = target.Offset;
        promptBase = 0;
        error = null;
        waitingForMore = false;
        phase = paused ? ReaderPlaybackPhase.Paused : ReaderPlaybackPhase.Stopped;
        long selectedVersion = version;
        Task release = InvalidateAsync(true, out long selectedAt);
        Notify();
        return playing && operation == selectedAt && version == selectedVersion && phase == ReaderPlaybackPhase.Stopped ?
            StartSegmentAsync() : release;
    }

    internal Task NavigateAsync(int direction, bool paragraph)
    {
        VerifyAlive();
        ReadingPosition target = ReadingNavigation.Move(segments, new ReadingPosition(index, position), direction, paragraph);
        return target.Segment == index && target.Offset == position ? Task.CompletedTask : SeekAsync(target);
    }

    internal Task SwitchVersionAsync(bool requestedConcise)
    {
        VerifyAlive();
        if (useConcise == requestedConcise) return Task.CompletedTask;
        if (requestedConcise && concise == null) throw new InvalidOperationException("No Concise version supplied for this reply.");
        string section = segments[index].Id;
        useConcise = requestedConcise;
        version++;
        segments = useConcise ? concise! : detailed;
        index = segments.FindIndex(value => value.Id == section);
        position = segments[index].Words[0].Start;
        promptBase = 0;
        error = null;
        phase = ReaderPlaybackPhase.Paused;
        Task release = InvalidateAsync(true);
        Notify();
        return release;
    }

    internal Task StopAsync()
    {
        VerifyAlive();
        ReaderSpeechBackend.Log?.Invoke("reader stop: phase=" + phase + " session=" + (session != null));
        phase = ReaderPlaybackPhase.Stopped;
        waitingForMore = false;
        error = null;
        Task release = InvalidateAsync(true);
        Notify();
        return release;
    }

    internal Task HideAsync() => StopAsync();

#pragma warning disable VSTHRD003, VSTHRD109 // Dispatcher-only synchronous entry; independent retirement never blocks its caller.
    internal Task RetirePlaybackAsync()
    {
        dispatcher.VerifyAccess();
        Task stopped = phase == ReaderPlaybackPhase.Disposed ? retirement : StopAsync();
        return Task.WhenAll(stopped, workerRetirement, Task.WhenAll(starting));
    }
#pragma warning restore VSTHRD003, VSTHRD109

    private Task StopForCaptureAsync()
    {
#pragma warning disable VSTHRD109 // Synchronous registry callbacks run on this owner's dispatcher, just like StopAsync.
        dispatcher.VerifyAccess();
#pragma warning restore VSTHRD109
        return phase == ReaderPlaybackPhase.Disposed ? retirement : StopAsync();
    }

    public void Dispose()
    {
        dispatcher.VerifyAccess();
        if (phase == ReaderPlaybackPhase.Disposed) return;
        captureStopRegistration.Dispose();
        Task release = retirement = InvalidateAsync(true);
        phase = ReaderPlaybackPhase.Disposed;
        Notify();
        Track(release);
    }

    private void VerifyAlive()
    {
        dispatcher.VerifyAccess();
        if (phase == ReaderPlaybackPhase.Disposed) throw new ObjectDisposedException(nameof(ReaderPlaybackController));
    }

    private bool Current(PromptOperation value) => active == value && value.Id == operation && value.Version == version &&
        phase != ReaderPlaybackPhase.Disposed;

    private Task OnDispatcherAsync(Action action)
    {
        if (dispatcher.CheckAccess()) { action(); return Task.CompletedTask; }
        return dispatcher.InvokeAsync(action).Task;
    }

    private Task StartSegmentAsync()
    {
        error = null;
        promptBase = position;
        var value = new PromptOperation(this, ++operation, version, promptBase, segments[index].Spoken.Substring(promptBase));
        active = value;
        phase = ReaderPlaybackPhase.Starting;
        Notify();
        if (!Current(value)) return Task.CompletedTask;
        value.Start = StartAsync(value, session, retirement);
        starting.RemoveAll(task => task.Status == TaskStatus.RanToCompletion);
        starting.Add(value.Start);
        return value.Start;
    }

    private async Task StartAsync(PromptOperation value, IReaderSpeechSession? existing, Task released)
    {
        IReaderSpeechSession? created = null;
        try
        {
            bool waitedForRetirement = !released.IsCompleted;
            if (waitedForRetirement) ReaderSpeechBackend.Log?.Invoke("reader start waiting for the previous speech worker to retire");
#pragma warning disable VSTHRD003 // Owned cancellation/retirement is asynchronous; no caller blocks the dispatcher.
            await released.ConfigureAwait(false);
#pragma warning restore VSTHRD003
            if (waitedForRetirement) ReaderSpeechBackend.Log?.Invoke("reader start: previous speech worker retired");
            if (existing == null)
            {
                Task<IReaderSpeechSession>? launch = null;
                await OnDispatcherAsync(() =>
                {
                    if (!Current(value)) { ReaderSpeechBackend.Log?.Invoke("reader start superseded before launch"); return; }
                    if (retirementUnverified) throw new IOException("The previous speech worker's retirement could not be confirmed.");
                    launch = backend.LaunchAsync(value.Token);
                }).ConfigureAwait(false);
                if (launch == null) return;
                created = await launch.ConfigureAwait(false);
                if (created == null) throw new InvalidOperationException("The speech backend returned no session.");
                value.Token.ThrowIfCancellationRequested();
                await OnDispatcherAsync(() =>
                {
                    if (!Current(value)) return;
                    session = created;
                    existing = created;
                    created = null;
                }).ConfigureAwait(false);
            }
            Task<long>? start = null;
            await OnDispatcherAsync(() =>
            {
                if (!Current(value)) return;
                value.Attach(existing!);
                ReaderSpeechBackend.Log?.Invoke("speech command dispatched chars=" + value.Text.Length);
                start = existing!.SpeakAsync(value.Text, value.Token);
            }).ConfigureAwait(false);
            if (start == null) return;
            long generation = await start.ConfigureAwait(false);
            ReaderSpeechBackend.Log?.Invoke("speech command acknowledged generation=" + generation);
            await OnDispatcherAsync(() =>
            {
                if (!Current(value)) return;
                if (generation < 1) { Fail("The speech backend returned an invalid generation."); return; }
                value.Generation = generation;
                phase = ReaderPlaybackPhase.Speaking;
                Notify();
                if (Current(value)) value.Ready();
            }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is OperationCanceledException ||
            ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception || ex is TimeoutException)
        {
            ReaderSpeechBackend.Log?.Invoke("reader start failed: " + ex.GetType().Name + ": " + ex.Message);
            if (!dispatcher.HasShutdownStarted)
                await OnDispatcherAsync(() => { if (Current(value)) Fail("Speech could not start: " + ex.Message); }).ConfigureAwait(false);
        }
        finally
        {
            // Retire an ignored-cancellation launch's local result, never the owner's newer session.
            if (created != null)
            {
                IReaderSpeechSession abandoned = created;
                Task? release = null;
                if (dispatcher.HasShutdownStarted) release = RetireWorkerAsync(abandoned);
                else
                {
                    try { await OnDispatcherAsync(() => release = RetireWorkerAsync(abandoned)).ConfigureAwait(false); }
                    catch (OperationCanceledException) when (dispatcher.HasShutdownStarted)
                    { release = RetireWorkerAsync(abandoned); }
                }
                await release!.ConfigureAwait(false);
            }
        }
    }

    private async Task ChangeStateAsync(bool pause)
    {
        PromptOperation value = active!;
        long command = ++value.Command;
        phase = pause ? ReaderPlaybackPhase.Pausing : ReaderPlaybackPhase.Resuming;
        Notify();
        if (!Current(value) || value.Command != command) return;
        try
        {
            Task<bool> acknowledgement = pause ? value.Session!.PauseAsync(value.Generation, value.Token) :
                value.Session!.ResumeAsync(value.Generation, value.Token);
            if (!await acknowledgement.ConfigureAwait(false)) return;
            await OnDispatcherAsync(() =>
            {
                if (Current(value) && value.Command == command)
                {
                    phase = pause ? ReaderPlaybackPhase.Paused : ReaderPlaybackPhase.Speaking;
                    Notify();
                }
            }).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is OperationCanceledException || ex is TimeoutException)
        {
            if (!dispatcher.HasShutdownStarted)
                await OnDispatcherAsync(() => { if (Current(value) && value.Command == command) Fail("Speech state change failed: " + ex.Message); }).ConfigureAwait(false);
        }
    }

    private Task InvalidateAsync(bool retire) => InvalidateAsync(retire, out _);

    private Task InvalidateAsync(bool retire, out long retiredAt)
    {
        PromptOperation? previous = active;
        active = null;
        retiredAt = ++operation;
        previous?.Close();
        if (!retire || session == null) return previous?.Start ?? retirement;
        IReaderSpeechSession owned = session;
        session = null;
        retirement = ReleaseAsync(owned);
        return retirement;
    }

    private async Task ReleaseAsync(IReaderSpeechSession owned)
    {
        workerRetirement = RetireWorkerAsync(owned);
        try { await workerRetirement.ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is OperationCanceledException || ex is TimeoutException)
        {
            ReaderSpeechBackend.Log?.Invoke("speech worker retirement failed: " + ex.GetType().Name + ": " + ex.Message);
            if (!dispatcher.HasShutdownStarted)
                await OnDispatcherAsync(() =>
                {
                    retirementUnverified = true;
                    if (phase == ReaderPlaybackPhase.Stopped || phase == ReaderPlaybackPhase.Paused)
                    { error = "Speech cancellation failed: " + ex.Message; phase = ReaderPlaybackPhase.Error; Notify(); }
                }).ConfigureAwait(false);
        }
    }

    private static async Task RetireWorkerAsync(IReaderSpeechSession owned)
    {
        try
        {
            if (!await owned.CancelAsync().ConfigureAwait(false))
                throw new IOException("The speech worker's retirement was not acknowledged.");
        }
        finally { owned.Dispose(); }
    }

    private void Fail(string message)
    {
        ReaderSpeechBackend.Log?.Invoke("reader failed: " + message);
        Task release = InvalidateAsync(true);
        error = message;
        waitingForMore = false;
        phase = ReaderPlaybackPhase.Error;
        Notify();
        Track(release);
    }

    private void Drain(PromptOperation value, int offset, bool completed, string? fault)
    {
        dispatcher.VerifyAccess();
        if (!Current(value) || value.Version != version) return;
        if (fault != null) { Fail(fault); return; }
        if (offset >= 0 && offset >= value.LastOffset &&
            (phase == ReaderPlaybackPhase.Speaking || phase == ReaderPlaybackPhase.Pausing || phase == ReaderPlaybackPhase.Resuming))
        {
            value.LastOffset = offset;
            WordAnchor? word = segments[index].FindWord(value.Base + offset);
            if (word != null) { position = word.Start; Notify(); }
        }
        // Presentation notifications can synchronously close, seek or switch versions via BringIntoView.
        if (!completed || !Current(value)) return;
        bool pause = phase == ReaderPlaybackPhase.Paused || phase == ReaderPlaybackPhase.Pausing;
        bool statePending = phase == ReaderPlaybackPhase.Pausing || phase == ReaderPlaybackPhase.Resuming;
        Task release = InvalidateAsync(statePending, out long completedAt);
        Track(release);
        if (operation != completedAt || version != value.Version || phase == ReaderPlaybackPhase.Disposed) return;
        if (index + 1 == segments.Count)
        {
            // A reply that is still being written waits here for more sections instead of finishing.
            if (streamOpen) { waitingForMore = true; phase = pause ? ReaderPlaybackPhase.Paused : ReaderPlaybackPhase.Speaking; Notify(); return; }
            phase = ReaderPlaybackPhase.Finished; Notify(); return;
        }
        index++;
        position = 0;
        promptBase = 0;
        if (pause) { phase = ReaderPlaybackPhase.Paused; Notify(); }
        else Track(StartSegmentAsync());
    }

    // A single queued dispatcher callback and at most 16 early generation slots per prompt. Progress coalesces
    // monotonically; completion is sticky until Speak returns its generation. No unbounded worker/UI event queue.
    private sealed class PromptOperation
    {
        private sealed class Pending { internal int Offset = -1; internal bool Completed; }
        private readonly ReaderPlaybackController owner;
        private readonly object sync = new object();
        private readonly Dictionary<long, Pending> pending = new Dictionary<long, Pending>();
        private readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        private DispatcherOperation? queued;
        private bool closed;
        private bool ready;
        private string? fault;
        internal readonly long Id;
        internal readonly long Version;
        internal readonly int Base;
        internal readonly string Text;
        internal readonly CancellationToken Token;
        internal Task Start = Task.CompletedTask;
        internal IReaderSpeechSession? Session;
        internal long Generation;
        internal long Command;
        internal int LastOffset = -1;
        internal bool FirstProgressLogged;

        internal PromptOperation(ReaderPlaybackController owner, long id, long version, int promptBase, string text)
        {
            this.owner = owner; Id = id; Version = version; Base = promptBase; Text = text; Token = cancellation.Token;
        }

        internal void Attach(IReaderSpeechSession value)
        {
            Session = value;
            value.Progress += Progress;
            value.Completed += Completed;
            value.Faulted += Faulted;
        }

        private void Progress(long generation, int offset)
        {
            if (offset < 0 || offset >= Text.Length) return;
            if (!FirstProgressLogged)
            {
                FirstProgressLogged = true;
                ReaderSpeechBackend.Log?.Invoke("first speech progress generation=" + generation + " offset=" + offset);
            }
            Receive(generation, offset, false);
        }
        private void Completed(long generation)
        {
            ReaderSpeechBackend.Log?.Invoke("speech completed generation=" + generation);
            Receive(generation, -1, true);
        }
        private void Faulted(string message)
        {
            lock (sync) { if (closed) return; fault = "Speech failed: " + message; Schedule(); }
        }

        private void Receive(long generation, int offset, bool completed)
        {
            lock (sync)
            {
                if (closed || generation < 1 || (ready && generation != Generation)) return;
                if (!pending.TryGetValue(generation, out Pending value))
                {
                    if (pending.Count == 16) { fault = "Speech event capacity exceeded before start acknowledgement."; Schedule(); return; }
                    value = new Pending(); pending.Add(generation, value);
                }
                value.Offset = Math.Max(value.Offset, offset);
                value.Completed |= completed;
                Schedule();
            }
        }

        internal void Ready()
        {
            lock (sync)
            {
                ready = true;
                Pending? matching = pending.TryGetValue(Generation, out Pending value) ? value : null;
                pending.Clear();
                if (matching != null) pending.Add(Generation, matching);
                Schedule();
            }
        }

        private void Schedule()
        {
            if (!ready || queued != null || owner.dispatcher.HasShutdownStarted) return;
            queued = owner.dispatcher.InvokeAsync(Drain);
            owner.Track(queued.Task);
        }

        private void Drain()
        {
            int offset = -1; bool completed = false; string? failure;
            lock (sync)
            {
                queued = null;
                if (closed) return;
                if (pending.TryGetValue(Generation, out Pending value)) { offset = value.Offset; completed = value.Completed; }
                pending.Clear(); failure = fault; fault = null;
            }
            owner.Drain(this, offset, completed, failure);
        }

        internal void Close()
        {
            lock (sync) { closed = true; queued?.Abort(); queued = null; pending.Clear(); fault = null; }
            if (Session != null) { Session.Progress -= Progress; Session.Completed -= Completed; Session.Faulted -= Faulted; }
            cancellation.Cancel(); cancellation.Dispose();
        }
    }
}
