#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.History;

internal readonly struct ReaderReopenIntent
{
    internal ReaderReopenIntent(bool speaker, bool paused = false, bool dictating = false)
    { Speaker = speaker; Paused = paused; Dictating = dictating; }
    internal bool Speaker { get; }
    internal bool Paused { get; }
    internal bool Dictating { get; }
    internal bool MayOpen => Speaker && !Paused && !Dictating;
}

internal sealed class ReaderReopenContext
{
    internal ReaderReopenContext(CapturedConversationIdentity origin, string preferenceRoot,
        string versionPreferencePath, ReaderReopenIntent intent)
    { Origin = origin; PreferenceRoot = preferenceRoot; VersionPreferencePath = versionPreferencePath; Intent = intent; }
    internal CapturedConversationIdentity Origin { get; }
    internal string PreferenceRoot { get; }
    internal string VersionPreferencePath { get; }
    internal ReaderReopenIntent Intent { get; }
}

internal enum ReaderReopenState { Opened, Closed, Failed }
internal readonly struct ReaderReopenSignal
{
    internal ReaderReopenSignal(long generation, ReaderReopenState state, bool focusUnchanged = false)
    {
        if (generation <= 0 || !Enum.IsDefined(typeof(ReaderReopenState), state)) throw new ArgumentException("A valid correlated presentation signal is required.");
        Generation = generation; State = state; FocusUnchanged = focusUnchanged;
    }
    internal long Generation { get; }
    internal ReaderReopenState State { get; }
    internal bool FocusUnchanged { get; }
}

// All callbacks run on the owner dispatcher. Disposal must retire the host's speech, timer and handles.
internal interface IReaderReopenHost : IDisposable
{
    CapturedConversationIdentity Origin { get; }
    event Action<ReaderReopenSignal> Changed;
    void ShowWithoutActivation(long generation);
    void Deliver(CapturedReply reply, ReaderReopenContext context);
}

internal enum ReaderReopenStatus { Opening, Opened, Delivered, Suppressed, Closed, OpenTimeout,
    HostFailed, HostOriginChanged, FocusChanged, CleanupFailed, OwnerExited }

internal sealed class ReaderReopenCoordinator : IDisposable
{
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly CapturedConversationIdentity origin;
    private readonly CapturedReplyCatalog catalog;
    private readonly ReplyDeliveryAdapter delivery;
    private readonly IReplyPlaybackClock clock;
    private readonly Func<ReaderReopenIntent> intent;
    private readonly Func<ReaderReopenContext, IReaderReopenHost> create;
    private readonly Action<ReaderReopenStatus> report;
    private readonly string preferenceRoot, versionPreferencePath;
    private readonly Queue<CapturedReply> pending = new Queue<CapturedReply>();
    private IDisposable? timer;
    private IReaderReopenHost? host;
    private Action<ReaderReopenSignal>? handler;
    private long generation;
    private TimeSpan lastTime, deadline;
    private bool disposed, opening, draining, initializing = true;
    internal ReaderReopenStatus? Failure { get; private set; }

    private ReaderReopenCoordinator(CapturedConversationIdentity origin, string preferenceRoot, string versionPreferencePath,
        ICompletedReplySource source, IReplyPlaybackClock clock, Func<ReaderReopenIntent> intent,
        Func<ReaderReopenContext, IReaderReopenHost> create, Func<Action, IDisposable> startTimer,
        Action<ReplyDeliveryStatus> reportDelivery, Action<ReaderReopenStatus> report)
    {
        this.origin = origin ?? throw new ArgumentNullException(nameof(origin));
        this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        this.intent = intent ?? throw new ArgumentNullException(nameof(intent));
        this.create = create ?? throw new ArgumentNullException(nameof(create));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        if (startTimer == null) throw new ArgumentNullException(nameof(startTimer));
        this.preferenceRoot = Absolute(preferenceRoot);
        this.versionPreferencePath = Absolute(versionPreferencePath);
        thread.Enter(); catalog = new CapturedReplyCatalog(origin);
        try
        {
            delivery = ReplyDeliveryAdapter.Create("1", origin, source, Receive, reportDelivery)!;
            timer = startTimer(Tick) ?? throw new InvalidOperationException("The reopen timer was not owned.");
            initializing = false;
            if (pending.Count != 0)
            {
                ReaderReopenContext context = Context();
                if (context.Intent.MayOpen) Open(context);
                else { pending.Clear(); report(ReaderReopenStatus.Suppressed); }
            }
        }
        catch
        {
            disposed = true;
            try { delivery?.Dispose(); }
            finally { try { Retire(); } finally { catalog.Dispose(); } }
            throw;
        }
    }
    internal static ReaderReopenCoordinator? Create(string? optIn, CapturedConversationIdentity origin,
        string preferenceRoot, string versionPreferencePath, ICompletedReplySource source, IReplyPlaybackClock clock,
        Func<ReaderReopenIntent> intent, Func<ReaderReopenContext, IReaderReopenHost> create,
        Func<Action, IDisposable> startTimer, Action<ReplyDeliveryStatus> reportDelivery, Action<ReaderReopenStatus> report) =>
        optIn == "1" ? new ReaderReopenCoordinator(origin, preferenceRoot, versionPreferencePath, source, clock,
            intent, create, startTimer, reportDelivery, report) : null;
    private static string Absolute(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) throw new ArgumentException("An absolute injected preference path is required.");
        return Path.GetFullPath(path);
    }
    private ReaderReopenContext Context() => new ReaderReopenContext(origin, preferenceRoot, versionPreferencePath, intent());
    private void ObserveClock()
    {
        TimeSpan now = clock.Now;
        if (now < lastTime) throw new InvalidOperationException("The reopen clock moved backwards.");
        lastTime = now;
    }
    private CaptureReplyResult Receive(CapturedReplyInput input)
    {
        thread.Enter();
        if (disposed) throw new ObjectDisposedException(nameof(ReaderReopenCoordinator));
        ObserveClock();
        CaptureReplyResult admission = catalog.Capture(input);
        if (admission != CaptureReplyResult.Added) return admission;
        CapturedReplySnapshot snapshot = catalog.Snapshot();
        CapturedReply reply = snapshot.Replies[snapshot.Replies.Count - 1];
        if (initializing) { pending.Enqueue(reply); return admission; }
        if (Failure != null) { report(ReaderReopenStatus.Suppressed); return admission; }
        ReaderReopenContext context = Context();
        if (disposed) return admission;
        if (host == null && !context.Intent.MayOpen) { report(ReaderReopenStatus.Suppressed); return admission; }
        pending.Enqueue(reply);
        if (host == null) Open(context);
        else if (!opening) Drain();
        return admission;
    }
    private void Open(ReaderReopenContext context)
    {
        long request = checked(++generation);
        opening = true; deadline = lastTime + ReplyPlaybackPolicy.CommandTimeout;
        IReaderReopenHost? created = null;
        try
        {
            created = create(context) ?? throw new InvalidOperationException("The reader host was not created.");
            if (disposed || generation != request) { created.Dispose(); return; }
            host = created;
            if (!origin.Matches(created.Origin)) { Fail(ReaderReopenStatus.HostOriginChanged); return; }
            handler = signal => OnSignal(created, request, signal);
            created.Changed += handler;
            report(ReaderReopenStatus.Opening);
            if (!disposed && ReferenceEquals(host, created) && generation == request) created.ShowWithoutActivation(request);
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is TimeoutException || ex is UnauthorizedAccessException)
        {
            if (!disposed) Fail(ReaderReopenStatus.HostFailed);
            else report(ReaderReopenStatus.CleanupFailed);
        }
    }
    private void OnSignal(IReaderReopenHost owner, long request, ReaderReopenSignal signal)
    {
        thread.Enter();
        if (disposed || !ReferenceEquals(host, owner) || generation != request || signal.Generation != request) return;
        ObserveClock();
        if (!origin.Matches(owner.Origin)) { Fail(ReaderReopenStatus.HostOriginChanged); return; }
        if (signal.State == ReaderReopenState.Closed)
        { Retire(); if (Failure == null) report(ReaderReopenStatus.Closed); return; }
        if (signal.State == ReaderReopenState.Failed) { Fail(ReaderReopenStatus.HostFailed); return; }
        if (!opening) return;
        if (lastTime >= deadline) { Fail(ReaderReopenStatus.OpenTimeout); return; }
        if (!signal.FocusUnchanged) { Fail(ReaderReopenStatus.FocusChanged); return; }
        ReaderReopenContext context = Context();
        if (disposed || !ReferenceEquals(host, owner)) return;
        if (!context.Intent.MayOpen) { Retire(); if (Failure == null) report(ReaderReopenStatus.Suppressed); return; }
        opening = false; report(ReaderReopenStatus.Opened);
        Drain();
    }
    private void Drain()
    {
        if (draining) return;
        draining = true;
        try
        {
            while (!disposed && host != null && !opening && pending.Count != 0)
            {
                IReaderReopenHost owner = host;
                if (!origin.Matches(owner.Origin)) { Fail(ReaderReopenStatus.HostOriginChanged); return; }
                ReaderReopenContext context = Context();
                if (disposed || !ReferenceEquals(host, owner)) return;
                CapturedReply reply = pending.Dequeue();
                try { owner.Deliver(reply, context); }
                catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is TimeoutException || ex is UnauthorizedAccessException)
                { Fail(ReaderReopenStatus.HostFailed); return; }
                if (!disposed && ReferenceEquals(host, owner)) report(ReaderReopenStatus.Delivered);
            }
        }
        finally { draining = false; }
    }
    private void Fail(ReaderReopenStatus reason)
    {
        Failure = reason;
        try { Dispose(); }
        finally { report(reason); }
    }
    private void Retire()
    {
        IReaderReopenHost? owned = host; Action<ReaderReopenSignal>? changed = handler;
        host = null; handler = null; opening = false; pending.Clear(); generation = checked(generation + 1);
        if (owned == null) return;
        try { if (changed != null) owned.Changed -= changed; }
        finally
        {
            try { owned.Dispose(); }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is TimeoutException || ex is UnauthorizedAccessException)
            {
                Failure = ReaderReopenStatus.CleanupFailed;
                try { if (!disposed) Dispose(); }
                finally { report(ReaderReopenStatus.CleanupFailed); }
            }
        }
    }
    internal void Tick()
    {
        thread.Enter(); if (disposed) return;
        ObserveClock();
        if (opening && lastTime >= deadline) Fail(ReaderReopenStatus.OpenTimeout);
    }
    internal void OwnerExited()
    {
        thread.Enter(); if (disposed) return;
        try { report(ReaderReopenStatus.OwnerExited); }
        finally { Dispose(); }
    }
    public void Dispose()
    {
        thread.Enter(); if (disposed) return;
        disposed = true;
        IDisposable? ownedTimer = timer; timer = null;
        try { delivery.Dispose(); }
        finally
        {
            try { ownedTimer?.Dispose(); }
            finally { try { Retire(); } finally { catalog.Dispose(); } }
        }
    }
}