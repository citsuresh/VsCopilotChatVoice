#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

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
    internal bool Matches(ClipboardStamp other) => Sequence == other.Sequence && Owner == other.Owner;
}

// Managed true-colour bitmap bits, not a borrowed HBITMAP or an arbitrary object payload.
internal sealed class ClipboardBitmap
{
    private readonly byte[] pixels;
    internal ClipboardBitmap(int width, int height, int stride, ushort bitsPerPixel, byte[] pixels)
    {
        if (width <= 0 || height <= 0 || (bitsPerPixel != 24 && bitsPerPixel != 32) ||
            stride != ((long)width * bitsPerPixel + 15) / 16 * 2 || pixels == null || (long)stride * height != pixels.Length)
            throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
        if (pixels.Length > ClipboardSnapshot.MaximumBytes)
            throw new ClipboardRefusalException(RecoveryClipboardReason.SnapshotTooLarge);
        Width = width; Height = height; Stride = stride; BitsPerPixel = bitsPerPixel;
        this.pixels = (byte[])pixels.Clone();
    }
    internal int Width { get; }
    internal int Height { get; }
    internal int Stride { get; }
    internal ushort BitsPerPixel { get; }
    internal int ByteCount => pixels.Length;
    internal byte[] CopyPixels() => (byte[])pixels.Clone();
    internal bool Matches(ClipboardBitmap other) => Width == other.Width && Height == other.Height &&
        Stride == other.Stride && BitsPerPixel == other.BitsPerPixel && pixels.SequenceEqual(other.pixels);
}

internal sealed class ClipboardSnapshot
{
    internal const int MaximumFormats = 64, MaximumBytes = 16 * 1024 * 1024;
    private readonly Dictionary<uint, byte[]> data;
    internal ClipboardSnapshot(IDictionary<uint, byte[]> values, ClipboardBitmap? bitmap = null)
    {
        if (values == null) throw new ArgumentNullException(nameof(values));
        if (values.Any(pair => pair.Key == 0 || pair.Key == 2 || pair.Value == null || pair.Value.Length == 0))
            throw new ClipboardRefusalException(RecoveryClipboardReason.UnsupportedFormat);
        if (values.Count + (bitmap == null ? 0 : 1) > MaximumFormats ||
            values.Values.Sum(value => (long)value.Length) + (bitmap?.ByteCount ?? 0) > MaximumBytes)
            throw new ClipboardRefusalException(RecoveryClipboardReason.SnapshotTooLarge);
        data = values.ToDictionary(pair => pair.Key, pair => (byte[])pair.Value.Clone());
        Bitmap = bitmap;
    }
    internal ClipboardBitmap? Bitmap { get; }
    internal Dictionary<uint, byte[]> Copy() => data.ToDictionary(pair => pair.Key, pair => (byte[])pair.Value.Clone());
    internal ClipboardSnapshot WithText(string text)
    {
        Dictionary<uint, byte[]> copy = Copy();
        copy.Remove(1); copy.Remove(7); copy.Remove(13); copy.Remove(16);
        copy[13] = new UnicodeEncoding(false, false, true).GetBytes(text + "\0");
        return new ClipboardSnapshot(copy, Bitmap);
    }
    internal static ClipboardSnapshot TextOnly(string text) => new ClipboardSnapshot(new Dictionary<uint, byte[]>
        { { 13, new UnicodeEncoding(false, false, true).GetBytes(text + "\0") } });
    internal bool MatchesExact(ClipboardSnapshot other) => BitmapMatches(other) && data.Count == other.data.Count &&
        data.All(pair => other.data.TryGetValue(pair.Key, out byte[] value) && pair.Value.SequenceEqual(value));
    private bool BitmapMatches(ClipboardSnapshot other) => Bitmap == null ? other.Bitmap == null :
        other.Bitmap != null && Bitmap.Matches(other.Bitmap);
    internal bool Matches(ClipboardSnapshot other)
    {
        Dictionary<uint, byte[]> expected = Copy(), copy = other.Copy();
        if (expected.ContainsKey(13) && copy.ContainsKey(13))
        {
            expected[13] = UnicodePayload(expected[13]); copy[13] = UnicodePayload(copy[13]);
            foreach (uint format in new uint[] { 1, 7, 16 }) { expected.Remove(format); copy.Remove(format); }
        }
        return BitmapMatches(other) && expected.Count == copy.Count && expected.All(pair =>
            copy.TryGetValue(pair.Key, out byte[] value) && pair.Value.SequenceEqual(value));
    }
    private static byte[] UnicodePayload(byte[] bytes)
    {
        for (int i = 0; i + 1 < bytes.Length; i += 2)
            if (bytes[i] == 0 && bytes[i + 1] == 0) return bytes.Take(i + 2).ToArray();
        throw new ClipboardRefusalException(RecoveryClipboardReason.ReadFailed);
    }
}

internal interface IRecoveryClipboardPort : IDisposable
{
    IntPtr OwnerWindow { get; }
    // Stamp remains readable on the owning STA after Dispose, to fence native owner-window retirement.
    ClipboardStamp Stamp { get; }
    bool Open();
    bool Close();
    ClipboardSnapshot Read();
    void Publish(ClipboardSnapshot snapshot);
}