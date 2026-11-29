#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.InputController;

internal static class RecoveryClipboardRegressionTests
{
    private const string Text = "SYNTHETIC-RECOVERY-COPY\r\nsecond line";
    private static int assertions;
    private static void Check(bool value, string reason)
    { assertions++; if (!value) throw new InvalidOperationException(reason); }
    private static void Throws<T>(Action action) where T : Exception
    {
        bool thrown = false;
        try { action(); } catch (T) { thrown = true; }
        Check(thrown, "Required refusal was not raised: " + typeof(T).Name);
    }
    private static ClipboardSnapshot Original() => new ClipboardSnapshot(new Dictionary<uint, byte[]>
    {
        { 13, Encoding.Unicode.GetBytes("SYNTHETIC-ORIGINAL\0") },
        { 15, new byte[] { 1, 3, 5, 7 } },
        { 49152, new byte[] { 2, 4, 6, 8 } }
    });
    private sealed class Port : IRecoveryClipboardPort
    {
        internal ClipboardSnapshot Data = Original();
        internal uint Sequence = 5;
        internal IntPtr Owner = new IntPtr(17);
        internal int Busy, Opens, Closes, Reads, Publishes, FailPublishAt, Disposes;
        internal bool Unsupported, CloseFails, RestoreMismatch, StampFails;
        internal Action? OnOpen, OnRead, OnClose, OnDispose, OnPublish;
        internal readonly List<ClipboardSnapshot> Writes = new List<ClipboardSnapshot>();
        public IntPtr OwnerWindow => new IntPtr(99);
        public ClipboardStamp Stamp => StampFails ? throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed) :
            new ClipboardStamp(Sequence, Owner);
        public bool Open() { Opens++; OnOpen?.Invoke(); return Opens > Busy; }
        public bool Close() { Closes++; OnClose?.Invoke(); return !CloseFails; }
        public ClipboardSnapshot Read()
        {
            Reads++; OnRead?.Invoke();
            if (Unsupported) throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
            return Data;
        }
        public void Publish(ClipboardSnapshot snapshot)
        {
            Publishes++; Owner = OwnerWindow; Sequence++;
            Data = snapshot; Writes.Add(snapshot);
            OnPublish?.Invoke();
            if (Publishes == FailPublishAt) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
            if (RestoreMismatch && Publishes >= 2) Data = new ClipboardSnapshot(new Dictionary<uint, byte[]>());
        }
        public void Dispose() { Disposes++; OnDispose?.Invoke(); }
    }
    private static void UncertainSnapshotRetention()
    {
        foreach (string mode in new[] { "write-retirement-sequence", "write-retirement-stamp", "publication-stamp", "restore-retirement-sequence", "restore-retirement-stamp" })
        {
            var port = new Port { Data = Image() };
            var clipboard = new RecoveryPasteClipboard(() => port, () => { });
            ClipboardSnapshot original = port.Data;
            UiaClipboardSnapshot snapshot = clipboard.Save().Snapshot!;
            uint pendingBase = port.Sequence;
            bool restoring = mode.StartsWith("restore", StringComparison.Ordinal);
            if (mode == "publication-stamp")
                port.OnPublish = () => { if (port.Publishes == 1) port.StampFails = true; };
            else
                port.OnDispose = () =>
                {
                    if (port.Disposes != (restoring ? 3 : 2)) return;
                    pendingBase = port.Sequence;
                    port.Owner = IntPtr.Zero;
                    if (mode.EndsWith("sequence", StringComparison.Ordinal)) port.Sequence++;
                    else port.StampFails = true;
                };
            bool written = clipboard.TrySetText(Text);
            Check(written == restoring, "Uncertain write retirement reported success: " + mode);
            if (restoring)
                Check(!clipboard.Restore(snapshot), "Uncertain restore retirement reported success: " + mode);
            port.StampFails = false; port.OnDispose = null; port.OnPublish = null;
            Check(clipboard.HasPendingOriginal && clipboard.OwnershipUnresolved, "Uncertain ownership lost pending original: " + mode);
            int publishes = port.Publishes, reads = port.Reads, opens = port.Opens;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                UiaClipboardSave blocked = clipboard.Save();
                Check(blocked.Status == UiaClipboardSaveStatus.Failed && blocked.Snapshot == null &&
                    clipboard.LastReason == RecoveryClipboardReason.Uncertain && clipboard.HasPendingOriginal,
                    "New save silently replaced an uncertain original: " + mode);
            }
            Check(!clipboard.TrySetText(Text) && !clipboard.Restore(snapshot) && port.Publishes == publishes &&
                port.Reads == reads && port.Opens == opens, "Unresolved ownership retried a clipboard effect: " + mode);

            port.Owner = IntPtr.Zero; port.Sequence++;
            Check(clipboard.Save().Status == UiaClipboardSaveStatus.Failed && clipboard.HasPendingOriginal,
                "A null-owner sequence change was mistaken for an external writer: " + mode);
            port.Owner = port.OwnerWindow;
            Check(clipboard.Save().Status == UiaClipboardSaveStatus.Failed && clipboard.HasPendingOriginal,
                "Our owner handle was mistaken for an external writer: " + mode);
            port.Owner = new IntPtr(555); port.Sequence = pendingBase;
            Check(clipboard.Save().Status == UiaClipboardSaveStatus.Failed && clipboard.HasPendingOriginal,
                "An owner-only change discarded an uncertain original: " + mode);
            port.Sequence = unchecked(pendingBase - 1);
            Check(clipboard.Save().Status == UiaClipboardSaveStatus.Failed && clipboard.HasPendingOriginal,
                "A backward/stale external stamp discarded an uncertain original: " + mode);

            port.Sequence = unchecked(pendingBase + 1);
            ClipboardSnapshot external = ClipboardSnapshot.TextOnly("SYNTHETIC-NEWER-EXTERNAL-COPY");
            port.Data = external; port.Unsupported = true;
            Check(clipboard.Save().Status == UiaClipboardSaveStatus.UnsupportedFormats && clipboard.HasPendingOriginal,
                "Failed external snapshot read discarded the only retained original: " + mode);
            port.Unsupported = false;
            UiaClipboardSave replacement = clipboard.Save();
            Check(replacement.Status == UiaClipboardSaveStatus.Saved && replacement.Snapshot!.Native!.MatchesExact(external) &&
                !clipboard.HasPendingOriginal && !clipboard.OwnershipUnresolved && !ReferenceEquals(replacement.Snapshot, snapshot),
                "Proved newer external writer did not retire pending ownership safely: " + mode);
            Check(!clipboard.Restore(snapshot) && port.Publishes == publishes && port.Data.MatchesExact(external),
                "Retired original overwrote a newer external writer: " + mode);
            Check(clipboard.TrySetText(Text) && clipboard.Restore(replacement.Snapshot!) && port.Data.MatchesExact(external) &&
                !port.Data.MatchesExact(original), "New transaction did not preserve the newer external copy: " + mode);
        }
        var wrapped = new Port { Data = Image(), Sequence = uint.MaxValue - 1 };
        var wrapping = new RecoveryPasteClipboard(() => wrapped, () => { });
        wrapping.Save();
        Check(wrapping.TrySetText(Text), "Wraparound pending setup failed.");
        wrapped.Sequence = 0; wrapped.Owner = new IntPtr(555);
        wrapped.Data = ClipboardSnapshot.TextOnly("SYNTHETIC-WRAPPED-EXTERNAL-COPY");
        Check(wrapping.Save().Status == UiaClipboardSaveStatus.Saved && !wrapping.HasPendingOriginal,
            "A forward-wrapped external clipboard sequence was not recognized.");
    }
    private static ClipboardSnapshot Image()
    {
        return new ClipboardSnapshot(new Dictionary<uint, byte[]>
        {
            { 49152, new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 } },
            { 49153, new byte[] { 0, 0, 0, 0 } },
            { 49154, new byte[] { 1, 0, 0, 0 } }
        }, new ClipboardBitmap(2, 2, 8, 32, Enumerable.Range(1, 16).Select(value => (byte)value).ToArray()));
    }
    private static void PasteTransactions()
    {
        var owned = new Port { Data = Image() };
        var persistent = new RecoveryPasteClipboard(owned, () => { });
        UiaClipboardSnapshot persistentSnapshot = persistent.Save().Snapshot!;
        Check(persistent.TrySetText(Text) && owned.Disposes == 0, "Transient clipboard owner retired before the paste was consumed.");
        Check(persistent.Restore(persistentSnapshot) && owned.Data.MatchesExact(Image()) && owned.Disposes == 0 && owned.Closes == 3,
            "Caller-owned native port was disposed or left locked before exact restoration.");
        owned.Dispose();
        Check(owned.Disposes == 1, "Caller-owned port was not retired exactly once by its owner.");
        var port = new Port { Data = Image() };
        ClipboardSnapshot image = port.Data;
        var backend = new RecoveryPasteClipboard(() => port, () => { });
        UiaClipboardSave saved = backend.Save();
        Check(saved.Status == UiaClipboardSaveStatus.Saved && saved.Snapshot!.Native!.MatchesExact(image), "Image save lost typed formats.");
        Check(port.Publishes == 0 && port.Disposes == 1, "Save mutated data or retained a native port.");
        Check(backend.TrySetText(Text) && port.Data.Matches(ClipboardSnapshot.TextOnly(Text)), "Image clipboard did not admit text paste.");
        Check(port.Data.Bitmap == null && port.Data.Copy().Count == 1, "Temporary clipboard can paste an image instead of text.");
        Check(!backend.TrySetText(Text) && port.Publishes == 1, "Transient clipboard write was automatically repeated.");
        Check(backend.Save().Status == UiaClipboardSaveStatus.Failed && port.Publishes == 1,
            "Unverified paste discarded its retained image snapshot.");
        Check(backend.Restore(saved.Snapshot!) && port.Data.MatchesExact(image) && port.Publishes == 2, "Image/PNG/metadata were not restored exactly once.");
        Check(!backend.Restore(saved.Snapshot!) && port.Publishes == 2 && port.Closes == 3 && port.Disposes == 4,
            "Restore was repeated or clipboard leases survived a call.");

        foreach (bool ownerOnly in new[] { false, true })
        {
            var changed = new Port { Data = Image() };
            var paste = new RecoveryPasteClipboard(() => changed, () => { });
            UiaClipboardSnapshot snapshot = paste.Save().Snapshot!;
            if (ownerOnly) changed.Owner = new IntPtr(55); else changed.Sequence++;
            Check(!paste.TrySetText(Text) && changed.Publishes == 0 && !paste.Restore(snapshot), "Save-to-write competitor was overwritten.");
            Check(changed.Data.MatchesExact(Image()), "Rejected write dropped original image data.");
        }
        foreach (bool ownerOnly in new[] { false, true })
        {
            var changed = new Port { Data = Image() };
            var paste = new RecoveryPasteClipboard(() => changed, () => { });
            UiaClipboardSnapshot snapshot = paste.Save().Snapshot!;
            Check(paste.TrySetText(Text), "Competitor setup failed.");
            if (ownerOnly) changed.Owner = new IntPtr(55); else changed.Sequence++;
            changed.Data = ClipboardSnapshot.TextOnly("SYNTHETIC-COMPETITOR");
            Check(!paste.Restore(snapshot) && changed.Publishes == 1, "Write-to-restore competitor was overwritten.");
        }
        foreach (bool onRead in new[] { false, true })
        {
            var changed = new Port { Data = Image() };
            var paste = new RecoveryPasteClipboard(() => changed, () => { });
            UiaClipboardSnapshot snapshot = paste.Save().Snapshot!;
            Action mutate = () => changed.Sequence++;
            if (onRead) changed.OnRead = mutate; else changed.OnOpen = mutate;
            Check(!paste.TrySetText(Text) && changed.Publishes == 0 && changed.Disposes == 2, "Open/read race reached text mutation.");
            changed.OnRead = null; changed.OnOpen = null;
            Check(!paste.Restore(snapshot) && changed.Publishes == 0, "Open/read race reached restoration.");
        }
        foreach (int failAt in new[] { 1, 2 })
        {
            var partial = new Port { Data = Image(), FailPublishAt = failAt };
            var paste = new RecoveryPasteClipboard(() => partial, () => { });
            UiaClipboardSnapshot snapshot = paste.Save().Snapshot!;
            Check(paste.TrySetText(Text) == (failAt == 2), "Partial write was misreported as verified.");
            bool restored = paste.Restore(snapshot);
            Check(restored == (failAt == 1) && partial.Data.MatchesExact(Image()) && partial.Publishes == 2,
                "Partial publish rollback/visible restore failure was wrong.");
            Check(!paste.Restore(snapshot) && partial.Publishes == 2, "Uncertain restore was automatically retried.");
            if (failAt == 2)
                Check(paste.Save().Status == UiaClipboardSaveStatus.Failed, "Uncertain restoration dropped its saved image.");
        }
        foreach (bool missingFormat in new[] { false, true })
        {
            var mismatch = new Port { Data = Image() };
            var paste = new RecoveryPasteClipboard(() => mismatch, () => { });
            UiaClipboardSnapshot snapshot = paste.Save().Snapshot!;
            Check(paste.TrySetText(Text), "Mismatch setup failed.");
            mismatch.OnRead = () =>
            {
                if (mismatch.Publishes != 2) return;
                Dictionary<uint, byte[]> bytes = mismatch.Data.Copy();
                if (missingFormat) bytes.Remove(49153); else bytes[49154][0] = 9;
                mismatch.Data = new ClipboardSnapshot(bytes, mismatch.Data.Bitmap);
            };
            Check(!paste.Restore(snapshot) && paste.LastReason == RecoveryClipboardReason.RestoreFailed, "Changed metadata claimed restoration.");
            Check(paste.Save().Status == UiaClipboardSaveStatus.Failed, "Mismatched restoration discarded its original image.");
        }
        var aliases = Original().Copy(); aliases[1] = new byte[] { 65, 0 };
        Check(Original().Matches(new ClipboardSnapshot(aliases)) && !Original().MatchesExact(new ClipboardSnapshot(aliases)),
            "Exact restore silently accepted text-format differences.");
        var bitmapBytes = Image().Bitmap!.CopyPixels(); bitmapBytes[0]++;
        Check(!Image().MatchesExact(new ClipboardSnapshot(Image().Copy(), new ClipboardBitmap(2, 2, 8, 32, bitmapBytes))),
            "Changed bitmap pixels claimed restoration.");
        var bounded = new Dictionary<uint, byte[]>();
        for (uint i = 1000; i < 1064; i++) bounded.Add(i, new byte[] { 1 });
        Throws<ClipboardRefusalException>(() => new ClipboardSnapshot(bounded, Image().Bitmap));
        Throws<ClipboardRefusalException>(() => new ClipboardBitmap(2, 2, 8, 8, new byte[16]));
        Throws<ClipboardRefusalException>(() => new ClipboardSnapshot(new Dictionary<uint, byte[]> { { 2, new byte[] { 1 } } }));
        var malformed = new Port { Data = Image() };
        var encoding = new RecoveryPasteClipboard(() => malformed);
        UiaClipboardSnapshot encodingSnapshot = encoding.Save().Snapshot!;
        Check(!encoding.TrySetText("A\uD800B") && encoding.LastReason == RecoveryClipboardReason.InvalidText && malformed.Publishes == 0,
            "Malformed UTF16 reached native clipboard mutation.");
        Check(encoding.Restore(encodingSnapshot) && malformed.Data.MatchesExact(Image()), "Refused text changed original image.");

        var retired = new Port { Data = Image() };
        retired.OnDispose = () => { if (retired.Owner == retired.OwnerWindow) retired.Owner = IntPtr.Zero; };
        var retiring = new RecoveryPasteClipboard(() => retired, () => { });
        UiaClipboardSnapshot retiringSnapshot = retiring.Save().Snapshot!;
        Check(retiring.TrySetText(Text) && retired.Owner == IntPtr.Zero && retiring.Restore(retiringSnapshot), "Owner-window retirement broke exact restore fencing.");
        var closeRace = new Port { Data = Image() };
        var racing = new RecoveryPasteClipboard(() => closeRace, () => { });
        UiaClipboardSnapshot racingSnapshot = racing.Save().Snapshot!;
        closeRace.OnClose = () => { closeRace.Sequence++; closeRace.Owner = new IntPtr(555); };
        Check(!racing.TrySetText(Text) && !racing.Restore(racingSnapshot) && closeRace.Publishes == 1, "Post-close competitor was mistaken for our write.");

        var busy = new Port { Busy = 100, Data = Image() };
        var waiting = new RecoveryPasteClipboard(() => busy, () => { });
        Check(waiting.Save().Status == UiaClipboardSaveStatus.Busy && busy.Opens == 20 && busy.Publishes == 0 && busy.Disposes == 1,
            "Busy save was unbounded, destructive or leaked its port.");
        var unsupported = new Port { Unsupported = true, Data = Image() };
        Check(new RecoveryPasteClipboard(() => unsupported).Save().Status == UiaClipboardSaveStatus.UnsupportedFormats && unsupported.Publishes == 0,
            "Unreconstructable formats were not refused before mutation.");
        var close = new Port { CloseFails = true, Data = Image() };
        var failing = new RecoveryPasteClipboard(() => close);
        Check(failing.Save().Status == UiaClipboardSaveStatus.Failed && close.Disposes == 1 && failing.LastReason == RecoveryClipboardReason.CloseFailed,
            "Failed close retained resources or claimed a saved image.");
        foreach (ApartmentState apartment in new[] { ApartmentState.STA, ApartmentState.MTA })
        {
            Exception? error = null;
            var worker = new Thread(() => { try { backend.Save(); } catch (Exception ex) { error = ex; } });
            worker.SetApartmentState(apartment); worker.Start();
            Check(worker.Join(TimeSpan.FromSeconds(3)) && error is InvalidOperationException, "Foreign-thread paste snapshot was accepted.");
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        internal uint Size;
        internal int Width, Height;
        internal ushort Planes, Bits;
        internal uint Compression, SizeImage;
        internal int X, Y;
        internal uint Used, Important, Red, Green, Blue;
    }
    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage,
        out IntPtr pixels, IntPtr section, uint offset);
    private static void BitmapPrimitives()
    {
        ClipboardBitmap bitmap = Image().Bitmap!;
        IntPtr handle = NativeRecoveryClipboard.PrepareBitmap(bitmap);
        try { Check(bitmap.Matches(NativeRecoveryClipboard.ReadBitmap(handle)), "Generated in-memory bitmap did not round-trip."); }
        finally { Check(NativeRecoveryClipboard.DeleteObject(handle), "Generated bitmap was not released."); }
        Throws<ClipboardRefusalException>(() => NativeRecoveryClipboard.ReadBitmap(IntPtr.Zero));
        Check(!NativeRecoveryClipboard.IsPrivateFormat("PNG") && !NativeRecoveryClipboard.IsPrivateFormat("CanUploadToCloudClipboard") &&
            !NativeRecoveryClipboard.IsPrivateFormat("CanIncludeInClipboardHistory"), "Observed portable image formats were refused.");
        foreach (string name in new[] { "Rich Text Format", "HTML Format", "Xaml", "System.String" })
            Check(!NativeRecoveryClipboard.IsPrivateFormat(name), "Public rich-text byte format was classified as private.");
        foreach (string name in new[] { "Ole Private Data", "DataObject", "Object Descriptor", "FileContents", "Embedded Object" })
            Check(NativeRecoveryClipboard.IsPrivateFormat(name), "Unreconstructable private registered format was admitted.");
        foreach (bool canonical in new[] { false, true })
        {
            var info = new BitmapInfo
            {
                Size = 40, Width = 2, Height = 2, Planes = 1, Bits = 32, Compression = 3,
                Red = canonical ? 0x00ff0000u : 0x000000ffu, Green = 0x0000ff00,
                Blue = canonical ? 0x000000ffu : 0x00ff0000u
            };
            IntPtr dib = CreateDIBSection(IntPtr.Zero, ref info, 0, out IntPtr pixels, IntPtr.Zero, 0);
            Check(dib != IntPtr.Zero && pixels != IntPtr.Zero, "Generated BITFIELDS bitmap was not allocated.");
            try
            {
                byte[] data = bitmap.CopyPixels(); Marshal.Copy(data, 0, pixels, data.Length);
                if (!canonical) Throws<ClipboardRefusalException>(() => NativeRecoveryClipboard.ReadBitmap(dib));
                else
                {
                    ClipboardBitmap read = NativeRecoveryClipboard.ReadBitmap(dib);
                    IntPtr clone = NativeRecoveryClipboard.PrepareBitmap(read);
                    try { Check(read.Matches(NativeRecoveryClipboard.ReadBitmap(clone)), "Canonical RGB BITFIELDS bitmap did not round-trip."); }
                    finally { Check(NativeRecoveryClipboard.DeleteObject(clone), "BITFIELDS reconstruction was not released."); }
                }
            }
            finally { Check(NativeRecoveryClipboard.DeleteObject(dib), "Generated BITFIELDS bitmap was not released."); }
        }
    }
    private static void Transactions()
    {
        var port = new Port();
        using var backend = new RecoveryClipboardBackend(port, () => { });
        var adapter = new GuardedClipboardAdapter(backend);
        ClipboardSnapshot original = port.Data;
        Check(adapter.TrySetText(Text), "Persistent Copy failed.");
        Check(port.Publishes == 1 && port.Closes == 1 && backend.LastReason == RecoveryClipboardReason.None, "Copy was repeated or unclosed.");
        Check(port.Data.Matches(ClipboardSnapshot.TextOnly(Text)), "Copy did not publish plain transcript text.");
        Check(port.Data.Copy().Count == 1 && port.Data.Bitmap == null && port.Reads == 1,
            "Copy read the original formats or retained image/rich/private payloads.");
        Check(!port.Data.Matches(original), "Persistent Copy was immediately restored.");
        int initialOpens = port.Opens;
        foreach (string malformed in new[] { "A\uD800B", "A\uDC00B" })
            Check(!adapter.TrySetText(malformed) && backend.LastReason == RecoveryClipboardReason.InvalidText && port.Opens == initialOpens,
                "Malformed UTF16 reached the clipboard or was silently replaced.");
        Check(adapter.TrySetText("A\uD83D\uDE00B") && port.Data.Matches(ClipboardSnapshot.TextOnly("A\uD83D\uDE00B")),
            "Valid surrogate-pair text was altered or refused.");
        port.Busy = port.Opens + 3;
        int beforeRetry = port.Opens;
        Check(adapter.TrySetText(Text) && port.Opens == beforeRetry + 4, "Bounded contention retry did not complete.");
        Throws<ArgumentException>(() => adapter.TrySetText("bad\0text"));
        int reads = port.Reads;
        port.OnRead = () => Throws<InvalidOperationException>(() => adapter.TrySetText(Text));
        Check(adapter.TrySetText(Text) && port.Reads == reads + 1, "Reentrant refusal damaged the outer write.");
        port.OnRead = null;
        Check(backend.ToString()!.IndexOf(Text, StringComparison.Ordinal) < 0, "Diagnostic leaked transcript.");

        foreach (bool ownerChange in new[] { false, true })
        {
            var changed = new Port();
            using var b = new RecoveryClipboardBackend(changed, () => { });
            long revision = b.InspectRevision()!.Value;
            if (ownerChange) changed.Owner = new IntPtr(18); else changed.Sequence++;
            Check(b.WriteText(revision, Text).Status == ClipboardWriteStatus.RevisionMismatch && changed.Publishes == 0 && changed.Opens == 0,
                "Changed clipboard reached mutation.");
            Check(b.LastReason == (ownerChange ? RecoveryClipboardReason.OwnerChanged : RecoveryClipboardReason.SequenceChanged), "Wrong refusal reason.");
        }
        foreach (bool onRead in new[] { false, true })
        {
            var changed = new Port();
            Action mutate = () => changed.Sequence++;
            if (onRead) changed.OnRead = mutate; else changed.OnOpen = mutate;
            using var b = new RecoveryClipboardBackend(changed, () => { });
            bool copied = onRead ? b.Smoke("1") : new GuardedClipboardAdapter(b).TrySetText(Text);
            Check(!copied && changed.Publishes == 0 && changed.Closes == 1,
                "Mid-operation sequence change wrote to the clipboard.");
        }
        var busy = new Port { Busy = 30 };
        int waits = 0;
        using (var b = new RecoveryClipboardBackend(busy, () => waits++))
        {
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && b.LastReason == RecoveryClipboardReason.Busy,
                "Busy clipboard did not refuse visibly.");
            Check(busy.Opens == 20 && waits == 19 && busy.Publishes == 0 && busy.Closes == 0, "Retries were not bounded before mutation.");
        }
        foreach (RecoveryClipboardReason originalRefusal in new[] { RecoveryClipboardReason.UnsupportedFormat, RecoveryClipboardReason.SnapshotTooLarge })
        foreach (ClipboardSnapshot data in new[] { Original(), Image(), new ClipboardSnapshot(new Dictionary<uint, byte[]>()) })
        {
            var unsupported = new Port { Data = data };
            unsupported.OnRead = () =>
            {
                if (unsupported.Publishes == 0) throw new ClipboardRefusalException(originalRefusal);
            };
            var reported = new List<RecoveryClipboardReason>();
            using var b = new RecoveryClipboardBackend(unsupported, () => { }, reported.Add);
            Check(new GuardedClipboardAdapter(b).TrySetText(Text) && unsupported.Publishes == 1 && unsupported.Reads == 1,
                "Explicit Copy required a reconstructable original clipboard.");
            Check(unsupported.Data.MatchesExact(ClipboardSnapshot.TextOnly(Text)) && unsupported.Data.Bitmap == null,
                "Explicit Copy retained formats that could paste an image or rich text instead of the transcript.");
            Check(reported.SequenceEqual(new[] { RecoveryClipboardReason.None }), "Copy result was not reported content-free.");
        }
        var fail = new Port { FailPublishAt = 1 };
        using (var b = new RecoveryClipboardBackend(fail, () => { }))
        {
            long revision = b.InspectRevision()!.Value;
            Check(b.WriteText(revision, Text).Status == ClipboardWriteStatus.Uncertain && fail.Publishes == 1,
                "Partial explicit Copy claimed success or automatically repeated a write.");
            Check(b.LastReason == RecoveryClipboardReason.WriteFailed, "Write refusal was hidden.");
        }
        var mismatch = new Port();
        mismatch.OnRead = () => mismatch.Data = new ClipboardSnapshot(new Dictionary<uint, byte[]>());
        using (var b = new RecoveryClipboardBackend(mismatch, () => { }))
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && mismatch.Publishes == 1 && b.LastReason == RecoveryClipboardReason.ReadBackMismatch,
                "Unverified explicit Copy claimed success or retried publication.");
        var competitor = new Port();
        competitor.OnRead = () => { competitor.Sequence++; competitor.Owner = new IntPtr(1234); };
        using (var b = new RecoveryClipboardBackend(competitor, () => { }))
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && competitor.Publishes == 1 && competitor.Owner == new IntPtr(1234) &&
                b.LastReason == RecoveryClipboardReason.SequenceChanged, "Competitor-owned clipboard was overwritten after explicit Copy.");
        var close = new Port { CloseFails = true };
        using (var b = new RecoveryClipboardBackend(close, () => { }))
            Check(!new GuardedClipboardAdapter(b).TrySetText(Text) && b.LastReason == RecoveryClipboardReason.CloseFailed, "Failed close claimed Copy success.");
        var tooLarge = new Dictionary<uint, byte[]>();
        for (uint i = 1; i <= 65; i++) tooLarge[i] = new byte[] { 1 };
        Throws<ClipboardRefusalException>(() => new ClipboardSnapshot(tooLarge));
        Throws<ClipboardRefusalException>(() => new ClipboardSnapshot(new Dictionary<uint, byte[]> { { 13, new byte[ClipboardSnapshot.MaximumBytes + 1] } }));
    }
    private static void SmokeAndThreads()
    {
        var port = new Port();
        ClipboardSnapshot original = port.Data;
        using var backend = new RecoveryClipboardBackend(port, () => { });
        Check(!backend.Smoke(null) && port.Opens == 0 && backend.LastReason == RecoveryClipboardReason.SmokeGateRequired,
            "Ungated smoke touched clipboard.");
        Check(!backend.Smoke("true") && port.Opens == 0, "Non-exact gate was accepted.");
        Check(backend.Smoke("1") && port.Publishes == 2 && port.Data.Matches(original) && port.Closes == 1,
            "Smoke failed to restore original supported formats in the same transaction.");
        var bad = new Port { RestoreMismatch = true };
        using (var b = new RecoveryClipboardBackend(bad, () => { }))
            Check(!b.Smoke("1") && b.LastReason == RecoveryClipboardReason.RestoreFailed, "Smoke restoration failure claimed success.");
        var unsupported = new Port { Unsupported = true };
        using (var b = new RecoveryClipboardBackend(unsupported, () => { }))
            Check(!b.Smoke("1") && b.LastReason == RecoveryClipboardReason.UnsupportedFormat && unsupported.Publishes == 0,
                "Smoke weakened original-format preservation.");
        foreach (ApartmentState apartment in new[] { ApartmentState.STA, ApartmentState.MTA })
        {
            Exception? error = null;
            var worker = new Thread(() => { try { backend.InspectRevision(); } catch (Exception ex) { error = ex; } });
            worker.SetApartmentState(apartment); worker.Start();
            Check(worker.Join(TimeSpan.FromSeconds(3)) && error is InvalidOperationException, "Foreign clipboard thread was accepted.");
        }
    }
    private sealed class Target : ICommitTarget
    {
        internal readonly CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "synthetic-recovery", Guid.NewGuid());
        public CommitTargetState Inspect(CommitOrigin origin) => new CommitTargetState(false, null, false, true, 5, false);
        public DraftInsertResult AppendText(CommitOrigin origin, long revision, string text) => throw new InvalidOperationException("No insertion.");
        public bool? VerifyAppended(CommitOrigin origin, string text) => throw new InvalidOperationException("No draft reading.");
        public SendStatus Send(CommitOrigin origin) => throw new InvalidOperationException("No send.");
    }
    private sealed class Surface : IOriginRecoverySurface
    {
        internal RecoveryPresentation? Current;
        public Guid InstanceId { get; set; } = Guid.NewGuid();
        public IntPtr Window { get; set; } = new IntPtr(321);
        public bool IsAlive { get; set; } = true;
        public void Present(RecoveryPresentation value) => Current = value;
    }
    private static void Actions()
    {
        var target = new Target(); var surface = new Surface(); var port = new Port { Busy = 100 };
        using var backend = new RecoveryClipboardBackend(port, () => { });
        var binding = new ExternalDraftBinding(surface.InstanceId, target.Origin, surface.Window, "prompt", 5, true, false, ExternalDraftBackend.NativeUnsupported);
        ExternalDraftBinding? current = binding;
        foreach (var gate in new[] { ("0", "1", true), ("1", "0", true), ("1", "1", false) })
            Check(RecoveryActionController.Create(gate.Item1, gate.Item2, gate.Item3, binding, target, backend, surface, () => current) == null && port.Opens == 0,
                "Disabled/main-instance composition had side effects.");
        RecoveryActionController controller = RecoveryActionController.Create("1", "1", true, binding, target, backend, surface, () => current)!;
        var request = new CommitRequest(Guid.NewGuid(), target.Origin, 5, Text, TranscriptStatus.Completed, false, true);
        Check(controller.Complete(request).Outcome == CommitOutcome.ClipboardFailed && controller.View.Available, "Unreachable failed Copy was not retained.");
        Check(surface.Current?.Copy != null && surface.Current.Dismiss != null, "Origin surface did not offer reachable actions.");
        surface.Current!.Copy!();
        Check(surface.Current.Notice!.Message.Contains("Busy") && controller.View.Available, "Failure reason was not presented or text was lost.");
        Action staleCopy = surface.Current.Copy!;
        current = new ExternalDraftBinding(surface.InstanceId, target.Origin, surface.Window, "different-prompt", 5, true, false, ExternalDraftBackend.NativeUnsupported);
        int opens = port.Opens;
        Throws<InvalidOperationException>(staleCopy);
        Check(port.Opens == opens && controller.View.Available, "Changed prompt copied or discarded recovery.");
        current = binding; port.Busy = 0;
        staleCopy();
        Check(surface.Current.Notice!.Outcome == CommitOutcome.ClipboardCopied && !controller.View.Available && port.Data.Matches(ClipboardSnapshot.TextOnly(Text)),
            "Origin-bound explicit Copy did not succeed persistently.");
        port.Busy = port.Opens + 30;
        request = new CommitRequest(Guid.NewGuid(), target.Origin, 5, Text, TranscriptStatus.Completed, false, true);
        controller.Complete(request); controller.Refresh();
        Action dismiss = surface.Current.Dismiss!;
        controller.Detach();
        Throws<ObjectDisposedException>(dismiss);
        Check(controller.View.Available && surface.Current.Copy == null, "Detach discarded text or retained live callbacks.");

        var failedPort = new Port { Busy = 100 };
        var failedSurface = new Surface();
        using var failedBackend = new RecoveryClipboardBackend(failedPort, () => { });
        var failedBinding = new ExternalDraftBinding(failedSurface.InstanceId, target.Origin, failedSurface.Window,
            "prompt", 5, true, false, ExternalDraftBackend.NativeUnsupported);
        RecoveryActionController failedController = RecoveryActionController.Create("1", "1", true, failedBinding,
            target, failedBackend, failedSurface, () => failedBinding)!;
        failedController.Complete(new CommitRequest(Guid.NewGuid(), target.Origin, 5, Text, TranscriptStatus.Completed, false, true));
        failedPort.Busy = 0; failedPort.Unsupported = true;
        failedSurface.Current!.Copy!();
        Check(failedController.View.Available && failedSurface.Current.Copy != null && failedPort.Publishes == 1,
            "Uncertain explicit Copy discarded the transcript or automatically retried publication.");
        failedPort.Unsupported = false;
        failedSurface.Current.Copy!();
        Check(!failedController.View.Available && failedPort.Publishes == 2 && failedPort.Data.MatchesExact(ClipboardSnapshot.TextOnly(Text)),
            "A later explicit Copy did not recover the retained transcript as plain text.");
    }
    private static void Isolation()
    {
        foreach (string binary in new[] { "VsCopilotChatVoice.VisualStudio.dll", "VsCopilotChatVoice.Reader.exe" })
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, binary));
            foreach (string name in new[] { "RecoveryClipboardBackend", "NativeRecoveryClipboard", "RecoveryActionController" })
                Check(assembly.GetType("VsCopilotChatVoice.InputController." + name, false) == null, "Recovery code leaked into VSIX/Reader.");
        }
    }
    internal static int Run()
    {
        try
        {
            Transactions(); SmokeAndThreads(); PasteTransactions(); UncertainSnapshotRetention(); BitmapPrimitives(); Actions(); Isolation();
            Console.WriteLine("PASS: production recovery/paste clipboard adapters, " + assertions + " assertions; fake clipboard/surface and generated in-memory GDI bitmap only, no desktop clipboard, preferences or real UI.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
    }
}