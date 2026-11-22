using System;

namespace VsCopilotChatVoice.Capture
{
    // Live microphone level for the toolbar Mic fill and the pill waveform. Derived from the RMS
    // idea in VoiceType AudioLevelMeter.cs (revision 7c0b6f8), but mapped through dBFS so quiet
    // speech is visible, and smoothed with a fast attack and slower release. Pure and clock-free:
    // time advances only by the duration of the PCM supplied.
    internal sealed class LevelMeter
    {
        internal const double FloorDb = -60.0;
        internal const double AttackSeconds = 0.03;
        internal const double ReleaseSeconds = 0.15;
        private double value;

        internal double Value => value;

        internal static double Measure(byte[] buffer, int count)
        {
            if (buffer == null || count < 2 || count > buffer.Length) return 0;
            int samples = count / 2;
            double sumSquares = 0;
            for (int i = 0; i < samples; i++)
            {
                double sample = unchecked((short)(buffer[i * 2] | buffer[i * 2 + 1] << 8)) / 32768.0;
                sumSquares += sample * sample;
            }
            double rms = Math.Sqrt(sumSquares / samples);
            if (rms <= 0) return 0;
            double db = 20.0 * Math.Log10(rms);
            if (double.IsNaN(db) || db <= FloorDb) return 0;
            return Math.Min(1.0, (db - FloorDb) / -FloorDb);
        }

        internal double Update(byte[] buffer, int count)
        {
            double target = Measure(buffer, count);
            double seconds = (count / 2) / (double)CaptureSession.SampleRate;
            double tau = target > value ? AttackSeconds : ReleaseSeconds;
            value += (target - value) * (1.0 - Math.Exp(-seconds / tau));
            if (value < 0.0005) value = 0;
            return value;
        }

        internal void Reset() { value = 0; }
    }
}
