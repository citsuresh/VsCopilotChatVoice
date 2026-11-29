using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using NAudio.Wave;

namespace VsCopilotChatVoice.Capture
{
    // Streaming conversion of interleaved PCM16 or IEEE-float32 audio at any sample rate and channel count to the 16 kHz mono PCM16 the
    // recorder and the speech engine expect. Channels are averaged and each output sample is the average of the input over its time
    // slot (fractional weights at the edges), which also acts as the low-pass filter for the downsampling. Pure and deterministic.
    internal sealed class PcmDownmixer
    {
        private readonly int channels;
        private readonly bool isFloat;
        private readonly int frameBytes;
        private readonly double step;
        private byte[] carry = new byte[0];
        private double sum, filled;

        internal PcmDownmixer(int sampleRate, int channels, bool isFloat, int bitsPerSample)
        {
            if (sampleRate < CaptureSession.SampleRate || sampleRate > 384000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            if (channels < 1 || channels > 8) throw new ArgumentOutOfRangeException(nameof(channels));
            if (!(isFloat && bitsPerSample == 32) && !(!isFloat && bitsPerSample == 16))
                throw new NotSupportedException("Only 16-bit PCM and 32-bit float audio can be converted.");
            this.channels = channels;
            this.isFloat = isFloat;
            frameBytes = channels * (bitsPerSample / 8);
            step = sampleRate / (double)CaptureSession.SampleRate;
        }

        // Converts the next chunk of input; a partial frame at the end is kept for the next call. Returns whole PCM16 samples (little endian).
        internal byte[] Convert(byte[] input, int count)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (count < 0 || count > input.Length) throw new ArgumentOutOfRangeException(nameof(count));
            byte[] data = input;
            int length = count;
            if (carry.Length != 0)
            {
                data = new byte[carry.Length + count];
                Buffer.BlockCopy(carry, 0, data, 0, carry.Length);
                Buffer.BlockCopy(input, 0, data, carry.Length, count);
                length = data.Length;
                carry = new byte[0];
            }
            int frames = length / frameBytes;
            int leftover = length - frames * frameBytes;
            if (leftover > 0) { carry = new byte[leftover]; Buffer.BlockCopy(data, frames * frameBytes, carry, 0, leftover); }

            var output = new System.Collections.Generic.List<byte>((int)(frames / step * 2) + 4);
            for (int f = 0; f < frames; f++)
            {
                double mono = 0;
                int at = f * frameBytes;
                for (int c = 0; c < channels; c++)
                {
                    mono += isFloat ? BitConverter.ToSingle(data, at) : BitConverter.ToInt16(data, at) / 32768.0;
                    at += isFloat ? 4 : 2;
                }
                mono /= channels;
                double remaining = 1.0;
                while (remaining > 1e-12)
                {
                    double take = Math.Min(remaining, step - filled);
                    sum += mono * take;
                    filled += take;
                    remaining -= take;
                    if (filled >= step - 1e-9)
                    {
                        double value = Math.Max(-1.0, Math.Min(1.0, sum / step));
                        short sample = (short)Math.Round(value * 32767.0);
                        output.Add((byte)(sample & 0xFF));
                        output.Add((byte)((sample >> 8) & 0xFF));
                        sum = 0;
                        filled = 0;
                    }
                }
            }
            return output.ToArray();
        }
    }

    // Records what the computer is playing (the default playback device, through WASAPI loopback) as 16 kHz mono PCM16, the same
    // contract as the microphone source. Loopback delivers no data at all while nothing is playing, which would squeeze the pauses out of
    // a recording and leave the level at a frozen value, so a timer fills any gap with silence from the wall clock: the recording is as
    // long as the time that passed. Ready is raised as soon as the device has started (there may be no sound yet).
    public sealed class ComputerAudioSource : IAudioSource
    {
        private const int MaximumChunkBytes = 32768;
        private const int SilenceThresholdSamples = 800; // 50 ms
        private const int TimerMilliseconds = 50;
        private static readonly TimeSpan StopAcknowledgement = TimeSpan.FromMilliseconds(1500);
        private readonly Func<IWaveIn> createRecorder;
        private readonly Func<long> clockMilliseconds;
        private readonly bool useTimer;
        private readonly object gate = new object();
        private IWaveIn? input;
        private PcmDownmixer? converter;
        private Timer? silenceTimer, stopTimer;
        private long startedAt, producedSamples;
        private int stoppedRaised;
        private bool started, disposed, stopping;
        public event EventHandler? Ready;
        public event EventHandler<PcmDataEventArgs>? DataAvailable;
        public event EventHandler<AudioStoppedEventArgs>? Stopped;

        public ComputerAudioSource() : this(() => new NAudio.Wave.WasapiLoopbackCapture(), () => Stopwatch.GetTimestamp() * 1000 / Stopwatch.Frequency, true) { }

        internal ComputerAudioSource(Func<IWaveIn> createRecorder, Func<long> clockMilliseconds, bool useTimer)
        {
            this.createRecorder = createRecorder ?? throw new ArgumentNullException(nameof(createRecorder));
            this.clockMilliseconds = clockMilliseconds ?? throw new ArgumentNullException(nameof(clockMilliseconds));
            this.useTimer = useTimer;
        }

        internal long ProducedSamples { get { lock (gate) return producedSamples; } }

        public void Start()
        {
            if (disposed) throw new ObjectDisposedException(nameof(ComputerAudioSource));
            if (started) throw new InvalidOperationException("The computer audio source is single-use.");
            started = true;
            IWaveIn recorder;
            try
            {
                recorder = createRecorder();
                WaveFormat format = recorder.WaveFormat;
                if (format is WaveFormatExtensible extensible) format = extensible.ToStandardWaveFormat();
                converter = new PcmDownmixer(format.SampleRate, format.Channels, format.Encoding == WaveFormatEncoding.IeeeFloat, format.BitsPerSample);
                recorder.DataAvailable += OnData;
                recorder.RecordingStopped += OnStopped;
                input = recorder;
                startedAt = clockMilliseconds();
                recorder.StartRecording();
            }
            catch (Exception error) when (!(error is OutOfMemoryException))
            {
                throw new IOException("Computer audio capture could not start (is there a default playback device?).", error);
            }
            if (useTimer) silenceTimer = new Timer(_ => FillSilence(), null, TimerMilliseconds, TimerMilliseconds);
            Ready?.Invoke(this, EventArgs.Empty);
        }

        private void OnData(object? sender, WaveInEventArgs args)
        {
            PcmDownmixer? current = converter;
            if (current == null || args.BytesRecorded <= 0) return;
            byte[] pcm = current.Convert(args.Buffer, args.BytesRecorded);
            if (pcm.Length != 0) Deliver(pcm, pcm.Length);
        }

        // Called by the timer (and directly by tests): injects silence for any stretch the device did not deliver.
        internal void FillSilence()
        {
            lock (gate)
            {
                if (disposed || stopping || input == null) return;
            }
            long expected = (clockMilliseconds() - startedAt) * CaptureSession.SampleRate / 1000;
            long deficit;
            lock (gate) deficit = expected - producedSamples;
            if (deficit < SilenceThresholdSamples) return;
            byte[] silence = new byte[(int)Math.Min(deficit, CaptureSession.SampleRate) * 2];
            Deliver(silence, silence.Length);
        }

        private void Deliver(byte[] pcm, int count)
        {
            for (int offset = 0; offset < count; offset += MaximumChunkBytes)
            {
                int length = Math.Min(MaximumChunkBytes, count - offset) & ~1;
                if (length <= 0) break;
                byte[] chunk = new byte[length];
                Buffer.BlockCopy(pcm, offset, chunk, 0, length);
                lock (gate) producedSamples += length / 2;
                DataAvailable?.Invoke(this, new PcmDataEventArgs(chunk, length));
            }
        }

        private void OnStopped(object? sender, StoppedEventArgs args) => RaiseStopped(args.Exception);

        private void RaiseStopped(Exception? error)
        {
            if (Interlocked.Exchange(ref stoppedRaised, 1) != 0) return;
            Stopped?.Invoke(this, new AudioStoppedEventArgs(error));
        }

        public void Stop()
        {
            if (disposed) throw new ObjectDisposedException(nameof(ComputerAudioSource));
            IWaveIn? recorder;
            lock (gate) { stopping = true; recorder = input; }
            silenceTimer?.Dispose();
            silenceTimer = null;
            if (recorder == null) { RaiseStopped(null); return; }
            try { recorder.StopRecording(); }
            catch (Exception error) when (!(error is OutOfMemoryException)) { RaiseStopped(error); return; }
            // The capture loop acknowledges a stop itself; if it never does (a device that went away), acknowledge it here so the
            // recording driver is not left waiting.
            stopTimer = new Timer(_ => RaiseStopped(null), null, StopAcknowledgement, Timeout.InfiniteTimeSpan);
        }

        public void Dispose()
        {
            if (disposed) return;
            lock (gate) { disposed = true; stopping = true; }
            silenceTimer?.Dispose();
            stopTimer?.Dispose();
            IWaveIn? recorder = input;
            input = null;
            if (recorder == null) return;
            recorder.DataAvailable -= OnData;
            recorder.RecordingStopped -= OnStopped;
            recorder.Dispose();
        }
    }
}
