#nullable enable
using System;
using System.IO;
using System.Threading;

namespace VsCopilotChatVoice.Gestures;

internal enum ClipboardWriteStatus { Written, Busy, RevisionMismatch, Failed, Uncertain }

internal sealed class ClipboardWriteReceipt
{
    internal ClipboardWriteReceipt(ClipboardWriteStatus status, long revision = 0, bool? exactReadBack = null)
    {
        Status = status;
        Revision = revision;
        ExactReadBack = exactReadBack;
    }

    internal ClipboardWriteStatus Status { get; }
    internal long Revision { get; }
    internal bool? ExactReadBack { get; }
}

// Offline injected backend only. A future external implementation must own the clipboard transaction, compare
// expectedRevision before writing, and verify ordinally exact text at the returned revision before releasing it.
// Busy/RevisionMismatch/Failed mean no write; uncertainty must never be retried automatically.
internal interface IGuardedClipboardBackend
{
    long? InspectRevision();
    ClipboardWriteReceipt? WriteText(long expectedRevision, string text);
}

internal sealed class GuardedClipboardAdapter : ICommitClipboard
{
    private readonly IGuardedClipboardBackend backend;
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private bool copying;

    internal GuardedClipboardAdapter(IGuardedClipboardBackend backend) =>
        this.backend = backend ?? throw new ArgumentNullException(nameof(backend));

    public bool TrySetText(string text)
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("Clipboard operations require the owning STA dispatcher.");
        thread.Enter();
        if (string.IsNullOrWhiteSpace(text) || text.Length > ExternalDraftRequest.MaximumTextLength || text.IndexOf('\0') >= 0)
            throw new ArgumentException("Invalid recovery text length or content.", nameof(text));
        if (copying) throw new InvalidOperationException("A clipboard copy is already in progress.");
        copying = true;
        try
        {
            long? revision = backend.InspectRevision();
            if (!revision.HasValue) return false;
            if (revision.Value < 0) throw new InvalidDataException("Invalid clipboard revision.");
            ClipboardWriteReceipt? receipt = backend.WriteText(revision.Value, text);
            if (receipt == null) return false;
            switch (receipt.Status)
            {
                case ClipboardWriteStatus.Written:
                    return receipt.Revision > revision.Value && receipt.ExactReadBack == true;
                case ClipboardWriteStatus.Busy:
                case ClipboardWriteStatus.RevisionMismatch:
                case ClipboardWriteStatus.Failed:
                case ClipboardWriteStatus.Uncertain:
                    return false;
                default:
                    throw new InvalidDataException("Unknown clipboard acknowledgement.");
            }
        }
        finally { copying = false; }
    }
}