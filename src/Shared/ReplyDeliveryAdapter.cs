#nullable enable
using System;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.History;

internal interface ICompletedReplySource
{
    CapturedConversationIdentity Origin { get; }
    event Action<CapturedReplyInput> CompletedReply;
}

internal enum ReplyDeliveryStatus { Added, Duplicate, ConflictingReplyId, CapacityExceeded, WrongOrigin, Incomplete, InvalidReply }

internal sealed class ReplyDeliveryAdapter : IDisposable
{
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly CapturedConversationIdentity origin;
    private readonly ICompletedReplySource source;
    private readonly Func<CapturedReplyInput, CaptureReplyResult> receive;
    private readonly Action<ReplyDeliveryStatus> report;
    private bool disposed, receiving;

    private ReplyDeliveryAdapter(CapturedConversationIdentity origin, ICompletedReplySource source,
        Func<CapturedReplyInput, CaptureReplyResult> receive, Action<ReplyDeliveryStatus> report)
    {
        this.origin = origin ?? throw new ArgumentNullException(nameof(origin));
        this.source = source ?? throw new ArgumentNullException(nameof(source));
        this.receive = receive ?? throw new ArgumentNullException(nameof(receive));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        thread.Enter();
        if (source.Origin == null || !origin.Matches(source.Origin)) throw new ArgumentException("The reply source belongs to another conversation.");
        try { source.CompletedReply += OnReply; }
        catch (Exception initializationError)
        {
            disposed = true;
            try { source.CompletedReply -= OnReply; }
            catch (Exception retirementError) { throw new AggregateException(initializationError, retirementError); }
            throw;
        }
    }

    internal static ReplyDeliveryAdapter? Create(string? optIn, CapturedConversationIdentity origin, ICompletedReplySource source,
        Func<CapturedReplyInput, CaptureReplyResult> receive, Action<ReplyDeliveryStatus> report) =>
        optIn == "1" ? new ReplyDeliveryAdapter(origin, source, receive, report) : null;

    private void OnReply(CapturedReplyInput input)
    {
        thread.Enter();
        if (disposed) return;
        if (receiving) throw new InvalidOperationException("Reply delivery must not be reentrant.");
        receiving = true;
        ReplyDeliveryStatus status;
        try
        {
            if (source.Origin == null || !origin.Matches(source.Origin) || input?.Origin == null || !origin.Matches(input.Origin))
                status = ReplyDeliveryStatus.WrongOrigin;
            else if (!input.Completed) status = ReplyDeliveryStatus.Incomplete;
            else
            {
                try
                {
                    status = receive(input) switch
                    {
                        CaptureReplyResult.Added => ReplyDeliveryStatus.Added,
                        CaptureReplyResult.Duplicate => ReplyDeliveryStatus.Duplicate,
                        CaptureReplyResult.ConflictingReplyId => ReplyDeliveryStatus.ConflictingReplyId,
                        CaptureReplyResult.CapacityExceeded => ReplyDeliveryStatus.CapacityExceeded,
                        _ => throw new InvalidOperationException("Unknown reply admission result.")
                    };
                }
                catch (ArgumentException) { status = ReplyDeliveryStatus.InvalidReply; }
            }
            report(status);
        }
        finally { receiving = false; }
    }

    public void Dispose()
    {
        thread.Enter();
        if (disposed) return;
        disposed = true;
        source.CompletedReply -= OnReply;
    }
}