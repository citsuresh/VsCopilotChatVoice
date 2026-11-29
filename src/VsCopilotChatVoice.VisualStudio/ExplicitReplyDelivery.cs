using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.History;

namespace VsCopilotChatVoice.VisualStudio;

internal sealed class ExplicitReplySelection
{
    internal ExplicitReplySelection(BridgeTarget target, CapturedReply reply)
        : this(target.SessionId, target.ClientId, target.Epoch, reply) { }
    private ExplicitReplySelection(Guid sessionId, string clientId, Guid epoch, CapturedReply reply)
    { SessionId = sessionId; ClientId = clientId; Epoch = epoch; Reply = reply ?? throw new ArgumentNullException(nameof(reply)); }
    internal Guid SessionId { get; }
    internal string ClientId { get; }
    internal Guid Epoch { get; }
    internal CapturedReply Reply { get; }
    internal ExplicitReplySelection WithReply(CapturedReply reply) => new ExplicitReplySelection(SessionId, ClientId, Epoch, reply);
}

internal sealed class ExplicitReplyDelivery : IDisposable
{
    internal const string GateVariable = "VSCOPILOTCHATVOICE_EXPLICIT_REPLIES";
    private readonly ChatMetadataBridge metadata;
    private readonly ExplicitReplyInbox inbox;
    private readonly ExplicitReplyServer server;
    private readonly Action<Exception> report;
    private bool disposed;
    // Reply IDs this process handed over while the chat was still writing them (bounded; UI thread only).
    private readonly System.Collections.Generic.List<string> streamed = new System.Collections.Generic.List<string>();
    private const int MaxStreamedIds = 16;

    internal Guid InstanceId => metadata.InstanceId;
    internal event Action<ExplicitReplySelection>? Added;

    internal static bool IsEnabled() => NativeReaderPreview.IsEnabled() &&
        Environment.GetEnvironmentVariable(GateVariable) == "1";

    internal ExplicitReplyDelivery(ChatMetadataBridge metadata, Action<Exception> report)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        this.metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        inbox = new ExplicitReplyInbox(metadata.InstanceId);
        inbox.StreamedReply = id => streamed.Contains(id);
        try { server = new ExplicitReplyServer(ExplicitReplyProtocol.PipeName(Process.GetCurrentProcess().Id), metadata.InstanceId, ReceiveAsync, report); }
        catch { inbox.Dispose(); throw; }
        _ = server.Completion.ContinueWith(task => report(task.Exception!.GetBaseException()), CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    private async Task<string> ReceiveAsync(ExplicitReplyRequest request, CancellationToken cancellation)
    {
        BridgeTarget[] targets;
        string result;
        try
        {
            targets = await metadata.CaptureAsync(cancellation, report);
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (disposed) throw new ObjectDisposedException(nameof(ExplicitReplyDelivery));
            result = inbox.Receive(request, targets);
        }
        catch (Exception error) when (error is System.IO.InvalidDataException || error is ArgumentException ||
            error is InvalidOperationException || error is System.Reflection.AmbiguousMatchException || error is System.Reflection.TargetInvocationException)
        { report(error); return "TargetUnavailable"; }
        // Admission is complete; an observer failure must not change its response.
        NotifyAdded(inbox, request, targets, result, Added, report);
        return result;
    }

    private static void NotifyAdded(ExplicitReplyInbox inbox, ExplicitReplyRequest request, BridgeTarget[] targets,
        string result, Action<ExplicitReplySelection>? added, Action<Exception> report)
    {
        if (result != "Added" || added == null) return;
        CapturedReply? reply = inbox.Latest(targets);
        if (reply == null || reply.ReplyId != request.ReplyId || targets[0].SessionId != request.SessionId ||
            targets[0].ClientId != request.ClientId || targets[0].Epoch != request.Epoch) return;
        var selection = new ExplicitReplySelection(targets[0], reply);
        foreach (Action<ExplicitReplySelection> observer in added.GetInvocationList())
        {
            try { observer(selection); }
            catch (Exception error)
            {
                try { report(error); }
                catch (Exception reportingError)
                {
                    Trace.TraceError("Explicit reply Added observer reporting failed: {0} ({1}).",
                        reportingError.GetType().FullName, reportingError.HResult);
                }
            }
        }
    }

    // Hands a reply observed inside this process to the same admission path a delivered reply takes (same target checks, same inbox).
    internal Task<string> SubmitAsync(ExplicitReplyRequest request, CancellationToken cancellation) => ReceiveAsync(request, cancellation);

    // The first part of a reply the chat is still writing (streamed read aloud): admitted while the chat is responding. In-process only.
    internal async Task<string> SubmitStreamingAsync(ExplicitReplyRequest request, CancellationToken cancellation)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        if (!streamed.Contains(request.ReplyId))
        {
            if (streamed.Count == MaxStreamedIds) streamed.RemoveAt(0);
            streamed.Add(request.ReplyId);
        }
        return await ReceiveAsync(request, cancellation);
    }

    internal Task<BridgeTarget[]> TargetsAsync(CancellationToken cancellation) => metadata.CaptureAsync(cancellation, report);

    internal bool? IsResponding(System.Windows.FrameworkElement chat) => metadata.TryGetResponding(chat);

    internal async Task<ExplicitReplySelection?> LatestAsync(CancellationToken cancellation)
    {
        BridgeTarget[] targets = await metadata.CaptureAsync(cancellation, report);
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        cancellation.ThrowIfCancellationRequested();
        if (disposed) throw new ObjectDisposedException(nameof(ExplicitReplyDelivery));
        CapturedReply? reply = inbox.Latest(targets);
        return reply == null ? null : new ExplicitReplySelection(targets[0], reply);
    }

    internal async Task<bool> IsCurrentAsync(ExplicitReplySelection selection, CancellationToken cancellation)
    {
        ExplicitReplySelection? current = await LatestAsync(cancellation);
        return current != null && current.SessionId == selection.SessionId && current.ClientId == selection.ClientId &&
            current.Epoch == selection.Epoch && ReferenceEquals(current.Reply, selection.Reply);
    }

    internal async Task<bool> IsRetainedAsync(ExplicitReplySelection selection, CancellationToken cancellation)
    {
        BridgeTarget[] targets = await metadata.CaptureAsync(cancellation, report);
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        cancellation.ThrowIfCancellationRequested();
        if (disposed) throw new ObjectDisposedException(nameof(ExplicitReplyDelivery));
        return inbox.IsRetained(targets, selection.SessionId, selection.ClientId, selection.Epoch, selection.Reply);
    }

    internal async Task<bool> IsOriginCurrentAsync(ExplicitReplySelection selection, CancellationToken cancellation)
    {
        BridgeTarget[] targets = await metadata.CaptureAsync(cancellation, report);
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        cancellation.ThrowIfCancellationRequested();
        if (disposed) throw new ObjectDisposedException(nameof(ExplicitReplyDelivery));
        return inbox.IsOriginCurrent(targets, selection.SessionId, selection.ClientId, selection.Epoch, selection.Reply);
    }

    public void Dispose()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposed) return;
        disposed = true;
        try { server.Dispose(); }
        finally { inbox.Dispose(); }
    }
}