#nullable enable
using System;
using System.IO;

namespace VsCopilotChatVoice.Gestures;

// Offline contract only: neither native atomic insertion nor the existing non-atomic UIA script implements it.
// A future external helper must prove identity-to-HWND/prompt binding and revision-guarded, append-only mutation.
internal enum ExternalDraftBackend { NativeUnsupported, LegacyUiaUnsupported, RevisionGuardedAppend }

internal sealed class ExternalDraftBinding
{
    internal ExternalDraftBinding(Guid instanceId, CommitOrigin origin, IntPtr window, string promptId, long revision,
        bool? trusted, bool? responding, ExternalDraftBackend backend)
    {
        if (instanceId == Guid.Empty) throw new ArgumentException("An instance identity is required.", nameof(instanceId));
        if (window == IntPtr.Zero) throw new ArgumentException("A window identity is required.", nameof(window));
        if (string.IsNullOrWhiteSpace(promptId) || promptId.Length > 256)
            throw new ArgumentException("A bounded prompt identity is required.", nameof(promptId));
        foreach (char c in promptId)
            if (char.IsControl(c)) throw new ArgumentException("Invalid prompt identity.", nameof(promptId));
        if (revision < 0) throw new ArgumentOutOfRangeException(nameof(revision));
        if (!Enum.IsDefined(typeof(ExternalDraftBackend), backend)) throw new ArgumentOutOfRangeException(nameof(backend));
        InstanceId = instanceId;
        Origin = origin ?? throw new ArgumentNullException(nameof(origin));
        Window = window;
        PromptId = promptId;
        Revision = revision;
        Trusted = trusted;
        Responding = responding;
        Backend = backend;
    }

    internal Guid InstanceId { get; }
    internal CommitOrigin Origin { get; }
    internal IntPtr Window { get; }
    internal string PromptId { get; }
    internal long Revision { get; }
    internal bool? Trusted { get; }
    internal bool? Responding { get; }
    internal ExternalDraftBackend Backend { get; }

    internal bool SameTarget(ExternalDraftBinding other) => InstanceId == other.InstanceId && Origin.Equals(other.Origin) &&
        Window == other.Window && string.Equals(PromptId, other.PromptId, StringComparison.Ordinal);
}

internal sealed class ExternalDraftRequest
{
    internal const int MaximumTextLength = 20000;

    internal ExternalDraftRequest(Guid requestId, ExternalDraftBinding binding, string text)
    {
        if (requestId == Guid.Empty) throw new ArgumentException("A request identity is required.", nameof(requestId));
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumTextLength || text.IndexOf('\0') >= 0)
            throw new ArgumentException("Invalid transcript length or content.", nameof(text));
        RequestId = requestId;
        Binding = binding ?? throw new ArgumentNullException(nameof(binding));
        Text = text;
    }

    internal Guid RequestId { get; }
    internal ExternalDraftBinding Binding { get; }
    internal string Text { get; }
}

// No transcript, draft content or raw helper diagnostics in acknowledgements.
internal sealed class ExternalDraftReply
{
    internal ExternalDraftReply(Guid requestId, ExternalDraftBinding binding, DraftInsertStatus status, long newRevision,
        bool mutationAttempted, bool appendOnly, bool? exactReadBack)
    {
        RequestId = requestId;
        Binding = binding ?? throw new ArgumentNullException(nameof(binding));
        Status = status;
        NewRevision = newRevision;
        MutationAttempted = mutationAttempted;
        AppendOnly = appendOnly;
        ExactReadBack = exactReadBack;
    }

    internal Guid RequestId { get; }
    internal ExternalDraftBinding Binding { get; }
    internal DraftInsertStatus Status { get; }
    internal long NewRevision { get; }
    internal bool MutationAttempted { get; }
    internal bool AppendOnly { get; }
    internal bool? ExactReadBack { get; }
}

internal interface IExternalDraftHelper
{
    ExternalDraftBinding? Inspect(CommitOrigin origin);
    ExternalDraftReply? Append(ExternalDraftRequest request);
}

internal static class ExternalDraftContract
{
    // Never retries or redirects. The owning GuardedCommitPolicy supplies deduplication and recovery.
    // allowBusy (off by default) lets a draft append proceed while the chat is responding: its composer is still editable.
    // It never relaxes trust, target identity, revision or read-back, and it is not a send authorization.
    internal static DraftInsertResult Append(ExternalDraftRequest request, IExternalDraftHelper helper, bool allowBusy = false)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        if (helper == null) throw new ArgumentNullException(nameof(helper));
        ExternalDraftBinding expected = request.Binding;
        if (expected.Backend != ExternalDraftBackend.RevisionGuardedAppend)
            return new DraftInsertResult(DraftInsertStatus.Failed);
        ExternalDraftBinding? current = helper.Inspect(expected.Origin);
        if (current == null || !expected.SameTarget(current) || expected.Trusted != true || current.Trusted != true)
            return new DraftInsertResult(DraftInsertStatus.Unreachable);
        if (current.Revision != expected.Revision) return new DraftInsertResult(DraftInsertStatus.RevisionMismatch);
        if (!allowBusy && (expected.Responding != false || current.Responding != false)) return new DraftInsertResult(DraftInsertStatus.Busy);
        if (current.Backend != ExternalDraftBackend.RevisionGuardedAppend)
            return new DraftInsertResult(DraftInsertStatus.Failed);

        ExternalDraftReply? reply = helper.Append(request);
        if (reply == null || reply.RequestId != request.RequestId || !expected.SameTarget(reply.Binding) ||
            reply.Binding.Revision != expected.Revision || reply.Binding.Backend != expected.Backend ||
            reply.Binding.Trusted != true || (reply.Binding.Responding != false && !allowBusy))
            throw new InvalidDataException("Uncorrelated external draft acknowledgement; insertion is uncertain.");
        switch (reply.Status)
        {
            case DraftInsertStatus.Inserted:
                if (!reply.MutationAttempted || !reply.AppendOnly || reply.ExactReadBack != true || reply.NewRevision <= expected.Revision)
                    throw new InvalidDataException("External append was not verified; insertion is uncertain.");
                return new DraftInsertResult(DraftInsertStatus.Inserted, reply.NewRevision, mutationAttempted: true);
            case DraftInsertStatus.RevisionMismatch:
            case DraftInsertStatus.Busy:
            case DraftInsertStatus.Unreachable:
            case DraftInsertStatus.Failed:
                if (reply.MutationAttempted)
                    throw new InvalidDataException("External mutation may have occurred; insertion is uncertain.");
                return new DraftInsertResult(reply.Status, mutationAttempted: false);
            default:
                throw new InvalidDataException("Unknown external draft acknowledgement; insertion is uncertain.");
        }
    }
}