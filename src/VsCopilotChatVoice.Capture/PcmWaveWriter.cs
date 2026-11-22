using System;
using System.IO;
using System.Text;

namespace VsCopilotChatVoice.Capture
{
    // Adapted from VoiceType WavFileSessionWriter.cs and AudioLevelMeter.cs, revision 7c0b6f8,
    // with user permission. The session owns bounds, the stream and failure cleanup.
    internal sealed class PcmWaveWriter
    {
        private readonly FileStream stream;
        private int bytes;
        private double sumSquares;
        private double peak;

        internal PcmWaveWriter(FileStream stream)
        {
            this.stream = stream;
            using (var writer = new BinaryWriter(stream, Encoding.ASCII, true))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(0);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(CaptureSession.SampleRate);
                writer.Write(CaptureSession.BytesPerSecond);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data"));
                writer.Write(0);
            }
        }

        internal int Bytes => bytes;
        internal double Rms => bytes == 0 ? 0 : Math.Sqrt(sumSquares / (bytes / 2));
        internal double Peak => peak;

        internal void Append(byte[] buffer, int count)
        {
            stream.Write(buffer, 0, count);
            bytes += count;
            for (int i = 0; i < count; i += 2)
            {
                short sample = unchecked((short)(buffer[i] | buffer[i + 1] << 8));
                double value = sample / 32768.0;
                sumSquares += value * value;
                peak = Math.Max(peak, Math.Abs(value));
            }
        }

        internal void Complete()
        {
            using (var writer = new BinaryWriter(stream, Encoding.ASCII, true))
            {
                stream.Position = 4;
                writer.Write(bytes + 36);
                stream.Position = 40;
                writer.Write(bytes);
            }
            stream.Flush(true);
        }
    }
}
