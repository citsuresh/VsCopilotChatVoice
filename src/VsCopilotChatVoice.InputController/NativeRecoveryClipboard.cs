#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace VsCopilotChatVoice.InputController;

internal sealed class NativeRecoveryClipboard : IRecoveryClipboardPort
{
    private readonly int thread = Environment.CurrentManagedThreadId;
    private IntPtr window;
    private bool opened;
    internal NativeRecoveryClipboard()
    {
        if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
            throw new InvalidOperationException("Native clipboard requires STA.");
        window = CreateWindowEx(0, "STATIC", "", 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (window == IntPtr.Zero) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
    }
    private void Check()
    {
        if (thread != Environment.CurrentManagedThreadId) throw new InvalidOperationException("Native clipboard belongs to another STA.");
        if (window == IntPtr.Zero) throw new ObjectDisposedException(nameof(NativeRecoveryClipboard));
    }
    public IntPtr OwnerWindow { get { Check(); return window; } }
    public ClipboardStamp Stamp
    {
        get
        {
            if (thread != Environment.CurrentManagedThreadId) throw new InvalidOperationException("Native clipboard belongs to another STA.");
            uint sequence = GetClipboardSequenceNumber();
            IntPtr owner = GetClipboardOwner();
            if (sequence != GetClipboardSequenceNumber())
                throw new ClipboardRefusalException(RecoveryClipboardReason.SequenceChanged);
            return new ClipboardStamp(sequence, owner);
        }
    }
    public bool Open() { Check(); if (opened) throw new InvalidOperationException("Clipboard already open."); return opened = OpenClipboard(window); }
    public bool Close() { Check(); if (!opened) return true; bool closed = CloseClipboard(); if (closed) opened = false; return closed; }
    public ClipboardSnapshot Read()
    {
        Check();
        if (!opened) throw new InvalidOperationException("Clipboard is not open.");
        var values = new Dictionary<uint, byte[]>();
        ClipboardBitmap? bitmap = null;
        uint format = 0;
        long total = 0;
        while (true)
        {
            SetLastError(0);
            format = EnumClipboardFormats(format);
            if (format == 0)
            {
                if (Marshal.GetLastWin32Error() != 0) throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed);
                break;
            }
            if (values.Count + (bitmap == null ? 0 : 1) >= ClipboardSnapshot.MaximumFormats)
                throw new ClipboardRefusalException(RecoveryClipboardReason.SnapshotTooLarge);
            if (format == 2)
            {
                bitmap = ReadBitmap(GetClipboardData(format), ClipboardSnapshot.MaximumBytes - (int)total);
                // Prove that this representation can be reconstructed before allowing any clipboard mutation.
                IntPtr clone = PrepareBitmap(bitmap);
                if (!DeleteObject(clone)) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
                total += bitmap.ByteCount;
                continue;
            }
            // Palette/metafile/owner-display/private handles cannot be reconstructed as movable byte blocks.
            if (format == 3 || format == 9 || format == 14 || (format >= 0x80 && format <= 0x8e) ||
                (format >= 0x200 && format <= 0x3ff))
                throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
            if (format >= 0xc000)
            {
                var name = new StringBuilder(256);
                if (GetClipboardFormatName(format, name, name.Capacity) == 0)
                    throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed);
                if (IsPrivateFormat(name.ToString()))
                    throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
            }
            IntPtr handle = GetClipboardData(format);
            if (handle == IntPtr.Zero) throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed);
            ulong size = GlobalSize(handle).ToUInt64();
            if (size == 0) throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
            total += (long)Math.Min(size, (ulong)ClipboardSnapshot.MaximumBytes + 1);
            if (total > ClipboardSnapshot.MaximumBytes || values.Count >= ClipboardSnapshot.MaximumFormats)
                throw new ClipboardRefusalException(RecoveryClipboardReason.SnapshotTooLarge);
            IntPtr memory = GlobalLock(handle);
            if (memory == IntPtr.Zero) throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed);
            try
            {
                var bytes = new byte[(int)size]; Marshal.Copy(memory, bytes, 0, bytes.Length);
                values.Add(format, bytes);
            }
            finally { GlobalUnlock(handle); }
        }
        return new ClipboardSnapshot(values, bitmap);
    }
    internal static bool IsPrivateFormat(string name) =>
        name.IndexOf("Private", StringComparison.OrdinalIgnoreCase) >= 0 ||
        name.Equals("DataObject", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Object Descriptor", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Link Source Descriptor", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Embedded Object", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Embed Source", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Link Source", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("FileContents", StringComparison.OrdinalIgnoreCase);

    internal static ClipboardBitmap ReadBitmap(IntPtr handle, int maximumBytes = ClipboardSnapshot.MaximumBytes)
    {
        if (handle == IntPtr.Zero) throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed);
        int obtained = GetObject(handle, Marshal.SizeOf(typeof(DibSection)), out DibSection section);
        NativeBitmap value = section.Bitmap;
        if (obtained < Marshal.SizeOf(typeof(NativeBitmap)) || value.Planes != 1 ||
            (value.BitsPixel != 24 && value.BitsPixel != 32) || value.Width <= 0 || value.Height <= 0 ||
            value.WidthBytes != ((long)value.Width * value.BitsPixel + 15) / 16 * 2 ||
            (obtained > Marshal.SizeOf(typeof(NativeBitmap)) && section.Header.Compression != 0 &&
                (section.Header.Compression != 3 || section.Mask1 != 0x00ff0000 ||
                    section.Mask2 != 0x0000ff00 || section.Mask3 != 0x000000ff)))
            throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
        long count = (long)value.WidthBytes * value.Height;
        if (count <= 0 || count > maximumBytes) throw new ClipboardRefusalException(RecoveryClipboardReason.SnapshotTooLarge);
        var bytes = new byte[(int)count];
        if (GetBitmapBits(handle, bytes.Length, bytes) != bytes.Length)
            throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed);
        return new ClipboardBitmap(value.Width, value.Height, value.WidthBytes, value.BitsPixel, bytes);
    }

    internal static IntPtr PrepareBitmap(ClipboardBitmap bitmap)
    {
        IntPtr handle = CreateBitmap(bitmap.Width, bitmap.Height, 1, bitmap.BitsPerPixel, bitmap.CopyPixels());
        if (handle == IntPtr.Zero) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
        try
        {
            if (!bitmap.Matches(ReadBitmap(handle)))
                throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
            return handle;
        }
        catch { DeleteObject(handle); throw; }
    }
    public void Publish(ClipboardSnapshot snapshot)
    {
        Check();
        if (!opened) throw new InvalidOperationException("Clipboard is not open.");
        var prepared = new Dictionary<uint, IntPtr>();
        IntPtr preparedBitmap = IntPtr.Zero;
        try
        {
            // Allocate every format before EmptyClipboard; failed allocation leaves the previous clipboard untouched.
            if (snapshot.Bitmap != null) preparedBitmap = PrepareBitmap(snapshot.Bitmap);
            foreach (KeyValuePair<uint, byte[]> pair in snapshot.Copy())
            {
                IntPtr handle = GlobalAlloc(0x42, new UIntPtr((uint)pair.Value.Length));
                if (handle == IntPtr.Zero) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
                prepared.Add(pair.Key, handle);
                IntPtr memory = GlobalLock(handle);
                if (memory == IntPtr.Zero) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
                try { Marshal.Copy(pair.Value, 0, memory, pair.Value.Length); }
                finally { GlobalUnlock(handle); }
            }
            if (!EmptyClipboard()) throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
            if (preparedBitmap != IntPtr.Zero)
            {
                if (SetClipboardData(2, preparedBitmap) == IntPtr.Zero)
                    throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
                preparedBitmap = IntPtr.Zero;
            }
            foreach (uint format in new List<uint>(prepared.Keys))
            {
                if (SetClipboardData(format, prepared[format]) == IntPtr.Zero)
                    throw new ClipboardRefusalException(RecoveryClipboardReason.WriteFailed);
                prepared[format] = IntPtr.Zero;
            }
            SettlePublication();
        }
        finally
        {
            if (preparedBitmap != IntPtr.Zero) DeleteObject(preparedBitmap);
            foreach (IntPtr handle in prepared.Values) if (handle != IntPtr.Zero) GlobalFree(handle);
        }
    }
    private void SettlePublication()
    {
        // Windows synthesizes text aliases at CloseClipboard, advancing the sequence before acknowledgement.
        if (!Close()) throw new ClipboardRefusalException(RecoveryClipboardReason.CloseFailed);
        ClipboardStamp expected = Stamp;
        if (expected.Owner != window) throw new ClipboardRefusalException(RecoveryClipboardReason.OwnerChanged);
        var deadline = Stopwatch.StartNew();
        for (int attempt = 0; attempt < 20 && deadline.Elapsed < TimeSpan.FromMilliseconds(200); attempt++)
        {
            RequirePublication(expected);
            if (Open())
            {
                RequirePublication(expected);
                return;
            }
            if (attempt < 19) Thread.Sleep(10);
        }
        throw new ClipboardRefusalException(RecoveryClipboardReason.Busy);
    }
    private void RequirePublication(ClipboardStamp expected)
    {
        ClipboardStamp current = Stamp;
        if (current.Sequence != expected.Sequence)
            throw new ClipboardRefusalException(RecoveryClipboardReason.SequenceChanged);
        if (current.Owner != expected.Owner)
            throw new ClipboardRefusalException(RecoveryClipboardReason.OwnerChanged);
    }
    public void Dispose()
    {
        Check();
        bool closed = !opened || Close();
        bool destroyed = DestroyWindow(window);
        window = IntPtr.Zero;
        if (!closed || !destroyed) throw new ClipboardRefusalException(RecoveryClipboardReason.CloseFailed);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeBitmap
    {
        internal int Type, Width, Height, WidthBytes;
        internal ushort Planes, BitsPixel;
        internal IntPtr Bits;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        internal uint Size;
        internal int Width, Height;
        internal ushort Planes, Bits;
        internal uint Compression, SizeImage;
        internal int XPels, YPels;
        internal uint Used, Important;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct DibSection
    {
        internal NativeBitmap Bitmap;
        internal BitmapInfoHeader Header;
        internal uint Mask1, Mask2, Mask3;
        internal IntPtr Section;
        internal uint Offset;
    }
    [DllImport("gdi32.dll", EntryPoint = "GetObjectW")] private static extern int GetObject(IntPtr handle, int size, out DibSection bitmap);
    [DllImport("gdi32.dll")] private static extern int GetBitmapBits(IntPtr bitmap, int count, [Out] byte[] bits);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateBitmap(int width, int height, uint planes, uint bits, byte[] data);
    [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(int ex, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] private static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll", SetLastError = true)] private static extern uint EnumClipboardFormats(uint format);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern int GetClipboardFormatName(uint format, StringBuilder name, int capacity);
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr GetClipboardData(uint format);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool EmptyClipboard();
    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetClipboardData(uint format, IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern UIntPtr GlobalSize(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalLock(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalUnlock(IntPtr handle);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr GlobalFree(IntPtr handle);
    [DllImport("kernel32.dll")] private static extern void SetLastError(uint error);
}