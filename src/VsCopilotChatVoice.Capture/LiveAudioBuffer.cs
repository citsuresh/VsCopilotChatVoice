#nullable enable
using System;
using System.IO;
using System.Text;

namespace VsCopilotChatVoice.Capture;

// In-memory copy of the PCM16 mono 16 kHz audio captured so far, for the opt-in live transcript only. It is filled by the
// capture session while recording and never written anywhere by itself; a caller takes a snapshot of the most recent audio and
// writes it to a short-lived WAV for an interim pass. Bounded by the recording limit, so it cannot grow without end.
// Thread-safe: the capture callback appends while the preview worker takes snapshots.
internal sealed class LiveAudioBuffer
{
    private readonly object gate = new object();
    private readonly byte[] data;
    private int count;

    internal LiveAudioBuffer(int capacityBytes)
    {
        if (capacityBytes < 2 || capacityBytes % 2 != 0 || capacityBytes > CaptureSession.BytesPerSecond * 300)
            throw new ArgumentOutOfRangeException(nameof(capacityBytes));
        data = new byte[capacityBytes];
    }

    internal int Bytes { get { lock (gate) return count; } }
    internal TimeSpan Duration => TimeSpan.FromTicks((long)Bytes * TimeSpan.TicksPerSecond / CaptureSession.BytesPerSecond);

    // Appends whole samples; anything past the capacity is dropped (the recording itself stops at the same limit).
    internal void Append(byte[] buffer, int length)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (length < 0 || length > buffer.Length) throw new ArgumentOutOfRangeException(nameof(length));
        lock (gate)
        {
            int take = Math.Min(length, data.Length - count) & ~1;
            if (take <= 0) return;
            Buffer.BlockCopy(buffer, 0, data, count, take);
            count += take;
        }
    }

    // The most recent audio, at most maximumBytes (whole samples).
    internal byte[] SnapshotTail(int maximumBytes)
    {
        if (maximumBytes < 2) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        lock (gate)
        {
            int take = Math.Min(count, maximumBytes) & ~1;
            var copy = new byte[take];
            Buffer.BlockCopy(data, count - take, copy, 0, take);
            return copy;
        }
    }

    // Writes a complete 16 kHz mono PCM16 WAV of the given samples to a new file (never overwrites).
    internal static void WriteWave(string path, byte[] pcm)
    {
        if (pcm == null) throw new ArgumentNullException(nameof(pcm));
        if (pcm.Length % 2 != 0) throw new ArgumentException("PCM16 data must hold whole samples.", nameof(pcm));
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(stream, Encoding.ASCII);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + pcm.Length);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(CaptureSession.SampleRate);
        writer.Write(CaptureSession.BytesPerSecond);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(pcm.Length);
        writer.Write(pcm);
    }
}
