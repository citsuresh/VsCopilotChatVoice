#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InputController;

internal enum RecoveryClipboardReason
{
    None, Busy, SequenceChanged, OwnerChanged, UnsupportedFormat, SnapshotTooLarge, ReadFailed,
    WriteFailed, ReadBackMismatch, RestoreFailed, CloseFailed, Uncertain, SmokeGateRequired, InvalidText
}

internal sealed class ClipboardRefusalException : Exception
{
    internal ClipboardRefusalException(RecoveryClipboardReason reason) : base(reason.ToString()) => Reason = reason;
    internal RecoveryClipboardReason Reason { get; }
}

internal readonly struct ClipboardStamp
{
    internal ClipboardStamp(uint sequence, IntPtr owner) { Sequence = sequence; Owner = owner; }
    internal uint Sequence { get; }
    internal IntPtr Owner { get; }
}

internal sealed class ClipboardSnapshot
{
    internal const int MaximumFormats = 64, MaximumBytes = 16 * 1024 * 1024;
    private readonly Dictionary<uint, byte[]> data;
    internal ClipboardSnapshot(IDictionary<uint, byte[]> values)
    {
        if (values == null) throw new ArgumentNullException(nameof(values));
        if (values.Any(pair => pair.Key == 0 || pair.Value == null || pair.Value.Length == 0))
            throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
        if (values.Count > MaximumFormats || values.Values.Sum(value => (long)value.Length) > MaximumBytes)
            throw new ClipboardRefusalException(RecoveryClipboardReason.SnapshotTooLarge);
        data = values.ToDictionary(pair => pair.Key, pair => (byte[])pair.Value.Clone());
    }
    internal Dictionary<uint, byte[]> Copy() => data.ToDictionary(pair => pair.Key, pair => (byte[])pair.Value.Clone());
    internal ClipboardSnapshot WithText(string text)
    {
        Dictionary<uint, byte[]> copy = Copy();
        copy.Remove(1); copy.Remove(7); copy.Remove(13); copy.Remove(16);
        copy[13] = new UnicodeEncoding(false, false, true).GetBytes(text + "\0");
        return new ClipboardSnapshot(copy);
    }
    internal bool Matches(ClipboardSnapshot other)
    {
        Dictionary<uint, byte[]> expected = Copy(), copy = other.Copy();
        if (expected.ContainsKey(13) && copy.ContainsKey(13))
            foreach (uint format in new uint[] { 1, 7, 16 }) { expected.Remove(format); copy.Remove(format); }
        return expected.Count == copy.Count && expected.All(pair => copy.TryGetValue(pair.Key, out byte[] value) && pair.Value.SequenceEqual(value));
    }
}

internal interface IRecoveryClipboardPort : IDisposable
{
    IntPtr OwnerWindow { get; }
    ClipboardStamp Stamp { get; }
    bool Open();
    bool Close();
    ClipboardSnapshot Read();
    void Publish(ClipboardSnapshot snapshot);
}

// Persistent recovery Copy. Smoke tests and unsuccessful writes restore while still holding the same clipboard lock.
internal sealed class RecoveryClipboardBackend : IGuardedClipboardBackend, IDisposable
{
    private readonly IRecoveryClipboardPort port;
    private readonly Action wait;
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private ClipboardStamp inspected;
    private bool hasInspection, active, disposed;
    internal RecoveryClipboardBackend(IRecoveryClipboardPort port, Action? retryWait = null)
    {
        this.port = port ?? throw new ArgumentNullException(nameof(port));
        wait = retryWait ?? (() => Thread.Sleep(10));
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
        if (!hasInspection || expectedRevision != inspected.Sequence)
            return Refuse(RecoveryClipboardReason.SequenceChanged, ClipboardWriteStatus.RevisionMismatch);
        return Write(text, false);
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
            original = port.Read();
            changed = Changed();
            if (changed != RecoveryClipboardReason.None) return Refuse(changed, ClipboardWriteStatus.RevisionMismatch);
            ClipboardSnapshot intended = original.WithText(text);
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
                try { port.Publish(original); }
                finally { written = port.Stamp; }
                if (!original.Matches(port.Read())) throw new ClipboardRefusalException(RecoveryClipboardReason.RestoreFailed);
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
                        if (!original.Matches(port.Read())) LastReason = RecoveryClipboardReason.RestoreFailed;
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