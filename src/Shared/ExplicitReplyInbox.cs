#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using VsCopilotChatVoice.History;

namespace VsCopilotChatVoice.Bridge;

// Caller-supplied completed content only, never an automatic Copilot event source.
internal sealed class ExplicitReplyInbox : IDisposable
{
    private readonly Guid instance;
    private readonly Dictionary<Guid, Entry> entries = new Dictionary<Guid, Entry>();
    private bool disposed;

    private sealed class Entry : IDisposable
    {
        internal readonly Guid Epoch;
        internal readonly CapturedReplyCatalog Catalog;
        internal Entry(Guid epoch, CapturedConversationIdentity origin)
        { Epoch = epoch; Catalog = new CapturedReplyCatalog(origin); }
        public void Dispose() => Catalog.Dispose();
    }

    internal ExplicitReplyInbox(Guid instance)
    {
        if (instance == Guid.Empty) throw new ArgumentException("An instance lifetime is required.", nameof(instance));
        this.instance = instance;
    }

    private void Prune(BridgeTarget[] targets)
    {
        foreach (Guid session in entries.Keys.ToArray())
        {
            Entry entry = entries[session];
            if (!targets.Any(t => Usable(t) && t.SessionId == session && t.Epoch == entry.Epoch &&
                t.ClientId == entry.Catalog.Origin.ClientId))
            { entry.Dispose(); entries.Remove(session); }
        }
    }

    // Replies this process hands over while the chat is still writing them (streamed read aloud). Only these may be admitted, looked up and kept
    // while the chat is responding; every other reply still requires an idle chat. Set by the in-process owner; never by a pipe client.
    internal Func<string, bool>? StreamedReply { get; set; }
    private bool Streamed(string? replyId) => replyId != null && StreamedReply?.Invoke(replyId) == true;

    private static bool Usable(BridgeTarget target) => target.Status == "Observed" && target.Trusted == true &&
        !target.ReadOnly && !target.Transcript;

    internal string Receive(ExplicitReplyRequest request, BridgeTarget[] targets)
    {
        if (disposed) throw new ObjectDisposedException(nameof(ExplicitReplyInbox));
        if (request.InstanceId != instance) return "WrongInstance";
        Prune(targets);
        BridgeTarget[] matching = targets.Where(t => t.SessionId == request.SessionId && t.ClientId == request.ClientId &&
            t.Epoch == request.Epoch).ToArray();
        if (matching.Length != 1 || !Usable(matching[0]) || (matching[0].Responding != false && !Streamed(request.ReplyId))) return "TargetUnavailable";
        if (entries.TryGetValue(request.SessionId, out Entry? entry) &&
            (entry.Epoch != request.Epoch || entry.Catalog.Origin.ClientId != request.ClientId))
        { entry.Dispose(); entries.Remove(request.SessionId); entry = null; }
        if (entry == null)
        {
            if (entries.Count >= BridgeProtocol.MaxTargets) return "CapacityExceeded";
            entry = new Entry(request.Epoch, new CapturedConversationIdentity(instance, request.SessionId, request.ClientId));
            entries.Add(request.SessionId, entry);
        }
        try
        {
            return entry.Catalog.Capture(new CapturedReplyInput { Origin = entry.Catalog.Origin, ReplyId = request.ReplyId,
                Completed = request.Completed, Detailed = request.Detailed, Concise = request.Concise }).ToString();
        }
        catch (ArgumentException) { return "InvalidReply"; }
    }

    internal CapturedReply? Latest(BridgeTarget[] targets)
    {
        if (disposed) throw new ObjectDisposedException(nameof(ExplicitReplyInbox));
        Prune(targets);
        // A single pane must not guess which of several visible conversations owns the request.
        if (targets.Length != 1 || !Usable(targets[0]) || !entries.TryGetValue(targets[0].SessionId, out Entry? entry)) return null;
        CapturedReplySnapshot snapshot = entry.Catalog.Snapshot();
        CapturedReply? latest = snapshot.Replies.Count == 0 ? null : snapshot.Replies[snapshot.Replies.Count - 1];
        return latest == null || (targets[0].Responding != false && !Streamed(latest.ReplyId)) ? null : latest;
    }

    internal bool IsRetained(BridgeTarget[] targets, Guid sessionId, string clientId, Guid epoch, CapturedReply reply)
        => ContainsRetainedOrigin(targets, sessionId, clientId, epoch, reply, requireIdle: true);

    internal bool IsOriginCurrent(BridgeTarget[] targets, Guid sessionId, string clientId, Guid epoch, CapturedReply reply)
        => ContainsRetainedOrigin(targets, sessionId, clientId, epoch, reply, requireIdle: false);

    private bool ContainsRetainedOrigin(BridgeTarget[] targets, Guid sessionId, string clientId, Guid epoch,
        CapturedReply reply, bool requireIdle)
    {
        if (disposed) throw new ObjectDisposedException(nameof(ExplicitReplyInbox));
        Prune(targets);
        if (targets.Length != 1 || !Usable(targets[0]) || (requireIdle && targets[0].Responding != false && !Streamed(reply.ReplyId)) ||
            targets[0].SessionId != sessionId || targets[0].ClientId != clientId || targets[0].Epoch != epoch ||
            !entries.TryGetValue(sessionId, out Entry? entry)) return false;
        return entry.Catalog.Snapshot().Replies.Any(retained => ReferenceEquals(retained, reply));
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (Entry entry in entries.Values) entry.Dispose();
        entries.Clear();
    }
}