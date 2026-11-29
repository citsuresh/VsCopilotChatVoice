#nullable enable
using System;
using System.Diagnostics;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.InputController;

// A supplied port belongs to the caller and keeps its native owner alive until paste/restore and worker disposal finish.
internal sealed class RecoveryPasteClipboard : IUiaPasteClipboard
{
    private readonly Func<IRecoveryClipboardPort> createPort;
    private readonly bool disposePorts = true;
    private readonly Action wait;
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private UiaClipboardSnapshot? saved;
    private ClipboardStamp originalStamp, writtenStamp;
    private uint pendingSequence;
    private IntPtr transientOwner, restorationOwner;
    private bool hasWritten, active, restoreConsumed, writeConsumed;
    private bool pendingPublication;
    internal RecoveryPasteClipboard(Func<IRecoveryClipboardPort> createPort, Action? retryWait = null)
    {
        this.createPort = createPort ?? throw new ArgumentNullException(nameof(createPort));
        wait = retryWait ?? (() => Thread.Sleep(10));
    }
    internal RecoveryPasteClipboard(IRecoveryClipboardPort port, Action? retryWait = null)
        : this(() => port, retryWait)
    {
        if (port == null) throw new ArgumentNullException(nameof(port));
        disposePorts = false;
    }
    internal RecoveryClipboardReason LastReason { get; private set; }
    internal bool HasPendingOriginal => pendingPublication && saved != null;
    internal bool OwnershipUnresolved => pendingPublication && !hasWritten;
    private void Enter()
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("Paste clipboard requires its owning STA.");
        thread.Enter();
        if (active) throw new InvalidOperationException("Paste clipboard is already in use.");
        active = true;
        LastReason = RecoveryClipboardReason.None;
    }
    private bool Open(IRecoveryClipboardPort port, ClipboardStamp expected)
    {
        var deadline = Stopwatch.StartNew();
        for (int attempt = 0; attempt < 20 && deadline.Elapsed < TimeSpan.FromMilliseconds(200); attempt++)
        {
            ClipboardStamp now = port.Stamp;
            if (!expected.Matches(now))
            {
                LastReason = now.Sequence != expected.Sequence ? RecoveryClipboardReason.SequenceChanged : RecoveryClipboardReason.OwnerChanged;
                return false;
            }
            if (port.Open()) return true;
            if (attempt < 19) wait();
        }
        LastReason = RecoveryClipboardReason.Busy;
        return false;
    }
    private static void RequireStamp(IRecoveryClipboardPort port, ClipboardStamp expected)
    {
        ClipboardStamp now = port.Stamp;
        if (now.Sequence != expected.Sequence) throw new ClipboardRefusalException(RecoveryClipboardReason.SequenceChanged);
        if (now.Owner != expected.Owner) throw new ClipboardRefusalException(RecoveryClipboardReason.OwnerChanged);
    }
    private bool Release(IRecoveryClipboardPort? port, bool opened)
    {
        bool released = true;
        try { if (opened && port != null && !port.Close()) released = false; }
        catch { released = false; }
        finally
        {
            try { if (disposePorts) port?.Dispose(); }
            catch { released = false; }
        }
        if (!released) LastReason = RecoveryClipboardReason.CloseFailed;
        return released;
    }
    private void Note(Exception error) => LastReason = error is ClipboardRefusalException refusal ?
        refusal.Reason : error is EncoderFallbackException ? RecoveryClipboardReason.InvalidText : RecoveryClipboardReason.Uncertain;
    private bool IsNewExternalWriter(ClipboardStamp stamp)
    {
        uint advance = unchecked(stamp.Sequence - pendingSequence);
        return advance != 0 && advance < 0x80000000 && stamp.Owner != IntPtr.Zero &&
            stamp.Owner != transientOwner && stamp.Owner != restorationOwner;
    }

    public UiaClipboardSave Save()
    {
        Enter();
        IRecoveryClipboardPort? port = null;
        bool opened = false, success = false;
        ClipboardSnapshot? original = null;
        ClipboardStamp stamp = default;
        try
        {
            port = createPort(); stamp = port.Stamp;
            // Unknown/null-owner changes can be window retirement or synthesis, not a proved external replacement.
            if (HasPendingOriginal && !IsNewExternalWriter(stamp))
                throw new ClipboardRefusalException(RecoveryClipboardReason.Uncertain);
            opened = Open(port, stamp);
            if (opened)
            {
                RequireStamp(port, stamp);
                original = port.Read();
                RequireStamp(port, stamp);
                success = true;
            }
        }
        catch (Exception error) { Note(error); }
        finally { success = Release(port, opened) && success; active = false; }
        try
        {
            if (success && port != null) RequireStamp(port, stamp);
        }
        catch (Exception error) { Note(error); success = false; }
        if (success && original != null)
        {
            originalStamp = stamp;
            hasWritten = false; restoreConsumed = false; writeConsumed = false;
            pendingPublication = false; transientOwner = IntPtr.Zero; restorationOwner = IntPtr.Zero;
            saved = UiaClipboardSnapshot.FromNative(original);
            return new UiaClipboardSave(UiaClipboardSaveStatus.Saved, saved);
        }
        UiaClipboardSaveStatus status = LastReason == RecoveryClipboardReason.Busy ? UiaClipboardSaveStatus.Busy :
            LastReason == RecoveryClipboardReason.UnsupportedFormat || LastReason == RecoveryClipboardReason.SnapshotTooLarge ?
            UiaClipboardSaveStatus.UnsupportedFormats : UiaClipboardSaveStatus.Failed;
        return new UiaClipboardSave(status, null);
    }

    public bool TrySetText(string text)
    {
        Enter();
        IRecoveryClipboardPort? port = null;
        bool opened = false, success = false;
        ClipboardStamp owned = default;
        IntPtr owner = IntPtr.Zero;
        try
        {
            if (writeConsumed) throw new ClipboardRefusalException(RecoveryClipboardReason.Uncertain);
            writeConsumed = true;
            if (saved?.Native == null || string.IsNullOrWhiteSpace(text) ||
                text.Length > ExternalDraftRequest.MaximumTextLength || text.IndexOf('\0') >= 0)
                throw new ClipboardRefusalException(RecoveryClipboardReason.InvalidText);
            ClipboardSnapshot intended = ClipboardSnapshot.TextOnly(text);
            port = createPort(); owner = port.OwnerWindow;
            opened = Open(port, originalStamp);
            if (opened)
            {
                RequireStamp(port, originalStamp);
                // Re-read under the same lock, before removing the original native data.
                if (!saved.Native.MatchesExact(port.Read()))
                    throw new ClipboardRefusalException(RecoveryClipboardReason.ReadBackMismatch);
                RequireStamp(port, originalStamp);
                pendingPublication = true; pendingSequence = originalStamp.Sequence; transientOwner = owner;
                try { port.Publish(intended); }
                finally
                {
                    owned = port.Stamp;
                    hasWritten = owned.Owner == owner && owned.Sequence != originalStamp.Sequence;
                    if (hasWritten) pendingSequence = owned.Sequence;
                }
                if (!hasWritten) throw new ClipboardRefusalException(RecoveryClipboardReason.OwnerChanged);
                if (!intended.Matches(port.Read())) throw new ClipboardRefusalException(RecoveryClipboardReason.ReadBackMismatch);
                RequireStamp(port, owned);
                success = true;
            }
        }
        catch (Exception error) { Note(error); }
        finally { success = Release(port, opened) && success; active = false; }
        if (port != null && hasWritten)
        {
            try
            {
                ClipboardStamp retired = port.Stamp;
                // Destroying our short-lived owner window makes the owner null, not a new clipboard write.
                if (retired.Sequence != owned.Sequence || (retired.Owner != owner && retired.Owner != IntPtr.Zero))
                    throw new ClipboardRefusalException(RecoveryClipboardReason.SequenceChanged);
                writtenStamp = retired;
            }
            catch (Exception error) { Note(error); hasWritten = false; success = false; }
        }
        return success;
    }

    public bool Restore(UiaClipboardSnapshot snapshot)
    {
        if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
        Enter();
        IRecoveryClipboardPort? port = null;
        bool opened = false, success = false;
        ClipboardStamp restored = default;
        IntPtr owner = IntPtr.Zero;
        bool published = false;
        try
        {
            if (!ReferenceEquals(snapshot, saved) || snapshot.Native == null || restoreConsumed)
                throw new ClipboardRefusalException(RecoveryClipboardReason.RestoreFailed);
            restoreConsumed = true;
            if (OwnershipUnresolved) throw new ClipboardRefusalException(RecoveryClipboardReason.Uncertain);
            port = createPort(); owner = port.OwnerWindow;
            ClipboardStamp expected = hasWritten ? writtenStamp : originalStamp;
            opened = Open(port, expected);
            if (opened)
            {
                RequireStamp(port, expected);
                if (hasWritten)
                {
                    hasWritten = false; restorationOwner = owner;
                    published = true;
                    try { port.Publish(snapshot.Native); }
                    finally
                    {
                        restored = port.Stamp;
                        if (restored.Owner == owner && restored.Sequence != expected.Sequence) pendingSequence = restored.Sequence;
                    }
                    if (restored.Owner != owner || restored.Sequence == expected.Sequence)
                        throw new ClipboardRefusalException(RecoveryClipboardReason.RestoreFailed);
                }
                else restored = expected;
                if (!snapshot.Native.MatchesExact(port.Read()))
                    throw new ClipboardRefusalException(RecoveryClipboardReason.RestoreFailed);
                RequireStamp(port, restored);
                success = true;
            }
        }
        catch (Exception error) { Note(error); }
        finally { success = Release(port, opened) && success; active = false; }
        try
        {
            if (port != null && published && restored.Owner == owner)
            {
                ClipboardStamp final = port.Stamp;
                if (final.Sequence != restored.Sequence ||
                    (final.Owner != owner && final.Owner != IntPtr.Zero))
                    throw new ClipboardRefusalException(RecoveryClipboardReason.SequenceChanged);
                writtenStamp = final; hasWritten = true;
            }
            else if (success && port != null) RequireStamp(port, restored);
        }
        catch (Exception error) { Note(error); hasWritten = false; success = false; }
        // A failed restore retains the image in bounded memory but is never retried automatically.
        // Only verified restoration or a proved newer external writer can release the retained original.
        if (success) { saved = null; hasWritten = false; pendingPublication = false; }
        return success;
    }
}