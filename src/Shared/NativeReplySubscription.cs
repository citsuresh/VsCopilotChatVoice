#nullable enable
using System;
using System.Collections.Generic;
using ReadAlongTrial;

namespace VsCopilotChatVoice.History;

internal interface INativeReplyEvents
{
    CapturedConversationIdentity Origin { get; }
    IDisposable Subscribe(Action<CapturedReplyInput> completedReply);
}

// No native provider is selected here; the caller must supply it and its owning-dispatcher scheduler.
internal sealed class NativeReplySubscription : ICompletedReplySource, IDisposable
{
    private readonly object gate = new object();
    private readonly Queue<CapturedReplyInput> queue = new Queue<CapturedReplyInput>();
    private readonly INativeReplyEvents source;
    private readonly Action<Action> dispatch;
    private readonly Action<string> report;
    private IDisposable? subscription;
    private bool disposed, scheduled;
    private Action<CapturedReplyInput>? completedReply;
    private NativeReplySubscription(CapturedConversationIdentity origin, INativeReplyEvents source,
        Action<Action> dispatch, Action<string> report)
    {
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        this.dispatch = dispatch ?? throw new ArgumentNullException(nameof(dispatch));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        if (!origin.Matches(source.Origin)) throw new ArgumentException("Native reply events belong to another conversation.");
        subscription = source.Subscribe(OnReply) ?? throw new InvalidOperationException("Native reply subscription was not acknowledged.");
    }
    internal static NativeReplySubscription? Create(string? optIn, CapturedConversationIdentity origin,
        INativeReplyEvents source, Action<Action> dispatch, Action<string> report) => optIn == "1" ?
        new NativeReplySubscription(origin, source, dispatch, report) : null;
    public CapturedConversationIdentity Origin { get; }
    public event Action<CapturedReplyInput>? CompletedReply
    {
        add
        {
            bool post = false;
            lock (gate)
            {
                if (disposed) throw new ObjectDisposedException(nameof(NativeReplySubscription));
                completedReply += value;
                if (queue.Count != 0 && !scheduled) { scheduled = true; post = true; }
            }
            if (post) Dispatch(Drain);
        }
        remove { lock (gate) completedReply -= value; }
    }
    private void OnReply(CapturedReplyInput input)
    {
        string? refusal = null;
        bool post = false;
        lock (gate)
        {
            if (disposed) return;
            if (!Origin.Matches(source.Origin) || input?.Origin == null || !Origin.Matches(input.Origin)) refusal = "WrongOrigin";
            else if (!input.Completed) refusal = "Incomplete";
            else if (queue.Count >= 128) refusal = "NativeReplyCapacity";
            else
            {
                try { queue.Enqueue(Copy(input)); }
                catch (Exception ex) when (ex is ArgumentException || ex is System.IO.InvalidDataException) { refusal = "InvalidReply"; }
                if (refusal == null && !scheduled) { scheduled = true; post = true; }
            }
        }
        if (refusal != null) { Dispatch(() => { lock (gate) { if (disposed) return; } report(refusal); }); return; }
        if (post) Dispatch(Drain);
    }
    private void Dispatch(Action action)
    {
        try { dispatch(action); }
        catch { Dispose(); throw; }
    }
    private void Drain()
    {
        try { DrainCore(); }
        catch { Dispose(); throw; }
    }
    private void DrainCore()
    {
        while (true)
        {
            CapturedReplyInput input;
            lock (gate)
            {
                if (disposed) return;
                if (queue.Count == 0 || completedReply == null) { scheduled = false; return; }
                input = queue.Dequeue();
            }
            if (!Origin.Matches(source.Origin)) report("WrongOrigin");
            else completedReply?.Invoke(input);
        }
    }
    private static CapturedReplyInput Copy(CapturedReplyInput input)
    {
        // Reuse catalog validation and defensive snapshots before crossing the dispatcher boundary.
        using var catalog = new CapturedReplyCatalog(input.Origin!);
        if (catalog.Capture(input) != CaptureReplyResult.Added) throw new ArgumentException("The native reply exceeds the catalog boundary.");
        CapturedReply reply = catalog.Snapshot().Replies[0];
        ReplyBlock[] Blocks(IReadOnlyList<CapturedReplyBlock> blocks)
        {
            var result = new ReplyBlock[blocks.Count];
            for (int i = 0; i < result.Length; i++)
                result[i] = new ReplyBlock { Id = blocks[i].Id, Kind = blocks[i].Kind, Text = blocks[i].Text, Number = blocks[i].Number };
            return result;
        }
        return new CapturedReplyInput { Origin = input.Origin, ReplyId = reply.ReplyId, Completed = true,
            Detailed = Blocks(reply.Detailed), Concise = reply.Concise == null ? null : Blocks(reply.Concise), Metadata = reply.Metadata };
    }
    public void Dispose()
    {
        IDisposable? owned;
        lock (gate)
        { if (disposed) return; disposed = true; queue.Clear(); completedReply = null; owned = subscription; subscription = null; }
        owned?.Dispose();
    }
}