#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Windows.Documents;
using ReadAlongTrial;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Lifetime;

namespace VsCopilotChatVoice.History;

internal enum ReaderEntryState { Speaking, Paused, Stopped, Finished, Failed }

internal sealed class ReaderReplyDocuments
{
    private ReaderReplyDocuments() { }
    internal FlowDocument Detailed { get; private set; } = null!;
    internal FlowDocument? Concise { get; private set; }
    internal List<Segment> DetailedSegments { get; private set; } = null!;
    internal List<Segment>? ConciseSegments { get; private set; }
    internal bool UseConcise { get; private set; }
    internal static bool LoadPreference(Func<bool> load, Action<string> showNotice)
    {
        try { return load(); }
        catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException)
        {
            showNotice("Could not load reading mode; using Detailed for this reply: " + ex.Message);
            return false;
        }
    }
    internal static ReaderReplyDocuments Prepare(CapturedReply reply, bool preferConcise, Func<FlowDocument> createDocument)
    {
        List<Segment> Load(FlowDocument document, IEnumerable<CapturedReplyBlock> blocks)
        {
            var dto = new List<ReplyBlock>();
            foreach (CapturedReplyBlock block in blocks)
                dto.Add(new ReplyBlock { Id = block.Id, Kind = block.Kind, Text = block.Text, Number = block.Number });
            using var json = new MemoryStream();
            new DataContractJsonSerializer(typeof(List<ReplyBlock>)).WriteObject(json, dto); json.Position = 0;
            return DocumentBuilder.LoadReply(document, json);
        }
        var result = new ReaderReplyDocuments { Detailed = createDocument() };
        result.DetailedSegments = Load(result.Detailed, reply.Detailed);
        if (reply.Concise != null)
        {
            result.Concise = createDocument(); result.ConciseSegments = Load(result.Concise, reply.Concise);
            DocumentBuilder.ValidateVersions(result.DetailedSegments, result.ConciseSegments);
        }
        result.UseConcise = preferConcise && result.Concise != null;
        return result;
    }
}

internal readonly struct ReaderEntrySignal
{
    internal ReaderEntrySignal(long generation, ReaderEntryState state) { Generation = generation; State = state; }
    internal long Generation { get; }
    internal ReaderEntryState State { get; }
}

// Implemented by the external Reader window. Tests supply a speech-free entry point.
internal interface IReaderReplyEntryPoint
{
    event Action<ReaderEntrySignal> StateChanged;
    void LoadAndStart(CapturedReply reply, long generation);
    void Pause(long generation);
    void Resume(long generation);
    void Stop(long generation);
}

internal sealed class ReaderReplyBinding : IReplyPlaybackReader, IDisposable
{
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly IReaderReplyEntryPoint entry;
    private ReplyPlaybackDecision? pending;
    private long generation;
    private bool disposed;
    internal ReaderReplyBinding(CapturedConversationIdentity origin, IReaderReplyEntryPoint entry)
    {
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        this.entry = entry ?? throw new ArgumentNullException(nameof(entry));
        thread.Enter();
        try { entry.StateChanged += OnState; }
        catch (Exception initializationError)
        {
            disposed = true;
            try { entry.StateChanged -= OnState; }
            catch (Exception retirementError) { throw new AggregateException(initializationError, retirementError); }
            throw;
        }
    }
    public CapturedConversationIdentity Origin { get; }
    public event Action<ReplyReaderSignal>? Changed;
    internal event Action? UserPaused;
    private void Begin(ReplyPlaybackDecision command)
    {
        thread.Enter();
        if (disposed) throw new ObjectDisposedException(nameof(ReaderReplyBinding));
        generation = command.Generation; pending = command;
    }
    public void Start(CapturedReply reply, ReplyPlaybackDecision command)
    { Begin(command); entry.LoadAndStart(reply, command.Generation); }
    public void Pause(ReplyPlaybackDecision command) { Begin(command); entry.Pause(command.Generation); }
    public void Resume(ReplyPlaybackDecision command) { Begin(command); entry.Resume(command.Generation); }
    public void Stop(ReplyPlaybackDecision command) { Begin(command); entry.Stop(command.Generation); }
    private void OnState(ReaderEntrySignal signal)
    {
        thread.Enter();
        if (disposed || signal.Generation != generation) return;
        if (signal.State == ReaderEntryState.Finished || signal.State == ReaderEntryState.Failed)
        {
            pending = null;
            Changed?.Invoke(new ReplyReaderSignal(signal.State == ReaderEntryState.Finished ? ReplyReaderSignalKind.Completed :
                ReplyReaderSignalKind.Failed, generation));
            return;
        }
        ReplyPlaybackDecision? command = pending;
        bool acknowledged = command != null && (command.Action == ReplyPlaybackAction.Start && signal.State == ReaderEntryState.Speaking ||
            command.Action == ReplyPlaybackAction.Resume && signal.State == ReaderEntryState.Speaking ||
            command.Action == ReplyPlaybackAction.Pause && signal.State == ReaderEntryState.Paused ||
            command.Action == ReplyPlaybackAction.Stop && signal.State == ReaderEntryState.Stopped);
        if (acknowledged)
        {
            pending = null;
            Changed?.Invoke(new ReplyReaderSignal(ReplyReaderSignalKind.Acknowledged, generation, command!.CommandId, command.Action));
        }
        else if (command == null && signal.State == ReaderEntryState.Paused) UserPaused?.Invoke();
    }
    public void Dispose()
    {
        thread.Enter(); if (disposed) return;
        disposed = true; pending = null; entry.StateChanged -= OnState;
    }
}

internal sealed class ReaderReplyRuntime : IDisposable
{
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly ReaderReplyBinding binding;
    private bool disposed;
    private ReaderReplyRuntime(string preferenceRoot, string? solution, CapturedConversationIdentity origin,
        IReplyPlaybackClock clock, ICompletedReplySource source, IReaderReplyEntryPoint entry, Action<ReplyDeliveryStatus> report)
    {
        thread.Enter();
        binding = new ReaderReplyBinding(origin, entry);
        try { Policy = ReplyPolicyRuntime.Create("1", preferenceRoot, solution, origin, clock, source, binding, report)!; }
        catch (Exception initializationError)
        {
            try { binding.Dispose(); }
            catch (Exception retirementError) { throw new AggregateException(initializationError, retirementError); }
            throw;
        }
        binding.UserPaused += OnUserPaused;
    }
    internal static ReaderReplyRuntime? Create(string? optIn, string preferenceRoot, string? solution,
        CapturedConversationIdentity origin, IReplyPlaybackClock clock, ICompletedReplySource source,
        IReaderReplyEntryPoint entry, Action<ReplyDeliveryStatus> report) => optIn == "1" ?
        new ReaderReplyRuntime(preferenceRoot, solution, origin, clock, source, entry, report) : null;
    internal ReplyPolicyRuntime Policy { get; }
    private void OnUserPaused()
    {
        if (!disposed && Policy.Driver.Phase == ReplyPlaybackPhase.Playing) Policy.Driver.Pause();
    }
    internal void Tick()
    {
        thread.Enter();
        Policy.Driver.Tick();
        if (disposed && Policy.Driver.IsClosed) binding.Dispose();
    }
    internal void ReaderDisposed()
    {
        thread.Enter();
        if (!disposed) throw new InvalidOperationException("Reader shutdown has not been requested.");
        OwnedResourceCleanup.RunAll(Policy.Driver.ReaderDisposed, () => { if (Policy.Driver.IsClosed) binding.Dispose(); });
    }
    public void Dispose()
    {
        thread.Enter();
        if (disposed) return;
        disposed = true; binding.UserPaused -= OnUserPaused;
        OwnedResourceCleanup.RunAll(Policy.Dispose, () => { if (Policy.Driver.IsClosed) binding.Dispose(); });
    }
}