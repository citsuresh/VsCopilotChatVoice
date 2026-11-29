#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InputController;

// Explicit recovery Copy replaces the clipboard with plain text. Only the gated smoke snapshots/restores the original.
internal sealed class RecoveryClipboardBackend : IGuardedClipboardBackend, IDisposable
{
    private readonly IRecoveryClipboardPort port;
    private readonly Action wait;
    private readonly Action<RecoveryClipboardReason>? report;
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private ClipboardStamp inspected;
    private bool hasInspection, active, disposed;
    internal RecoveryClipboardBackend(IRecoveryClipboardPort port, Action? retryWait = null,
        Action<RecoveryClipboardReason>? report = null)
    {
        this.port = port ?? throw new ArgumentNullException(nameof(port));
        wait = retryWait ?? (() => Thread.Sleep(10));
        this.report = report;
    }
    internal RecoveryClipboardReason LastReason { get; private set; }
    private void Enter()
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("Recovery clipboard requires its owning STA.");
        thread.Enter();
        if (disposed) throw new ObjectDisposedException(nameof(RecoveryClipboardBackend));
        if (active) throw new InvalidOperationException("Recovery clipboard is already in use.");
    }
    public long? InspectRevision()
    {
        Enter(); inspected = port.Stamp; hasInspection = true; LastReason = RecoveryClipboardReason.None;
        return inspected.Sequence;
    }
    public ClipboardWriteReceipt WriteText(long expectedRevision, string text)
    {
        Enter();
        try
        {
            if (!hasInspection || expectedRevision != inspected.Sequence)
                return Refuse(RecoveryClipboardReason.SequenceChanged, ClipboardWriteStatus.RevisionMismatch);
            return Write(text, false);
        }
        finally { report?.Invoke(LastReason); }
    }
    internal bool Smoke(string? gate)
    {
        Enter();
        if (gate != "1") { LastReason = RecoveryClipboardReason.SmokeGateRequired; return false; }
        InspectRevision();
        return Write("SYNTHETIC-RECOVERY-CLIPBOARD-SMOKE", true).Status == ClipboardWriteStatus.Written;
    }
    private ClipboardWriteReceipt Refuse(RecoveryClipboardReason reason, ClipboardWriteStatus status)
    {
        LastReason = reason; return new ClipboardWriteReceipt(status);
    }
    private RecoveryClipboardReason Changed()
    {
        ClipboardStamp stamp = port.Stamp;
        if (stamp.Sequence != inspected.Sequence) return RecoveryClipboardReason.SequenceChanged;
        return stamp.Owner != inspected.Owner ? RecoveryClipboardReason.OwnerChanged : RecoveryClipboardReason.None;
    }
    private ClipboardWriteReceipt Write(string text, bool smoke)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > ExternalDraftRequest.MaximumTextLength || text.IndexOf('\0') >= 0)
            throw new ArgumentException("Invalid recovery text.", nameof(text));
        try { new UnicodeEncoding(false, false, true).GetByteCount(text); }
        catch (EncoderFallbackException) { hasInspection = false; return Refuse(RecoveryClipboardReason.InvalidText, ClipboardWriteStatus.Failed); }
        active = true; hasInspection = false;
        ClipboardSnapshot? original = null;
        bool opened = false, attempted = false;
        ClipboardStamp written = default;
        ClipboardWriteReceipt result = new ClipboardWriteReceipt(ClipboardWriteStatus.Failed);
        try
        {
            var retryDeadline = Stopwatch.StartNew();
            for (int attempt = 0; attempt < 20; attempt++)
            {
                if (retryDeadline.Elapsed >= TimeSpan.FromMilliseconds(200)) break;
                RecoveryClipboardReason change = Changed();
                if (change != RecoveryClipboardReason.None) return Refuse(change, ClipboardWriteStatus.RevisionMismatch);
                if (port.Open()) { opened = true; break; }
                if (attempt < 19) wait();
            }
            if (!opened) return Refuse(RecoveryClipboardReason.Busy, ClipboardWriteStatus.Busy);
            RecoveryClipboardReason changed = Changed();
            if (changed != RecoveryClipboardReason.None) return Refuse(changed, ClipboardWriteStatus.RevisionMismatch);
            if (smoke) original = port.Read();
            ClipboardSnapshot intended = smoke ? original!.WithText(text) : ClipboardSnapshot.TextOnly(text);
            changed = Changed();
            if (changed != RecoveryClipboardReason.None) return Refuse(changed, ClipboardWriteStatus.RevisionMismatch);
            attempted = true;
            try { port.Publish(intended); }
            finally { written = port.Stamp; }
            if (written.Owner != port.OwnerWindow) throw new ClipboardRefusalException(RecoveryClipboardReason.OwnerChanged);
            if (written.Sequence <= inspected.Sequence)
                throw new ClipboardRefusalException(RecoveryClipboardReason.SequenceChanged);
            if (!intended.Matches(port.Read())) throw new ClipboardRefusalException(RecoveryClipboardReason.ReadBackMismatch);
            ClipboardStamp verified = port.Stamp;
            if (verified.Sequence != written.Sequence || verified.Owner != written.Owner)
                throw new ClipboardRefusalException(RecoveryClipboardReason.SequenceChanged);
            if (smoke)
            {
                try { port.Publish(original!); }
                finally { written = port.Stamp; }
                if (!original!.MatchesExact(port.Read())) throw new ClipboardRefusalException(RecoveryClipboardReason.RestoreFailed);
            }
            LastReason = RecoveryClipboardReason.None;
            result = new ClipboardWriteReceipt(ClipboardWriteStatus.Written, written.Sequence, true);
        }
        catch (ClipboardRefusalException ex)
        {
            LastReason = ex.Reason;
            if (attempted && original != null)
            {
                // A changed clipboard belongs to someone else. Never roll that user's data back to our snapshot.
                ClipboardStamp now = port.Stamp;
                bool ours = now.Owner == port.OwnerWindow && now.Sequence == written.Sequence && now.Owner == written.Owner;
                if (ours)
                {
                    try
                    {
                        port.Publish(original);
                        if (!original.MatchesExact(port.Read())) LastReason = RecoveryClipboardReason.RestoreFailed;
                    }
                    catch (ClipboardRefusalException) { LastReason = RecoveryClipboardReason.RestoreFailed; }
                }
                else LastReason = RecoveryClipboardReason.Uncertain;
            }
            result = new ClipboardWriteReceipt(attempted ? ClipboardWriteStatus.Uncertain : ClipboardWriteStatus.Failed);
        }
        finally
        {
            if (opened && !port.Close())
            {
                LastReason = RecoveryClipboardReason.CloseFailed;
                result = new ClipboardWriteReceipt(ClipboardWriteStatus.Uncertain);
            }
            active = false;
        }
        return result;
    }
    public void Dispose()
    {
        Enter(); port.Dispose(); disposed = true;
    }
}