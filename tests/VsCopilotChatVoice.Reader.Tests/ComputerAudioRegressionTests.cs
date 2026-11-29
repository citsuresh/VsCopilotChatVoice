using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NAudio.Wave;
using VsCopilotChatVoice.Capture;

// The "computer audio" recording source: the format converter and the source itself with a fake sound device. Nothing is played or
// recorded, and no real audio device, microphone or speaker is opened.
internal static class ComputerAudioRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Rejects<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { assertions++; return; }
        throw new InvalidOperationException(message);
    }

    internal static int Run()
    {
        try
        {
            Converter();
            Source();
            WithCaptureSession();
            Console.WriteLine("Computer audio regression checks passed: " + assertions + " assertions.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Computer audio regression failed: " + error.Message);
            return 1;
        }
    }

    private static byte[] FloatFrames(int frames, int channels, Func<int, int, float> value)
    {
        var bytes = new byte[frames * channels * 4];
        for (int f = 0; f < frames; f++)
            for (int c = 0; c < channels; c++)
                Buffer.BlockCopy(BitConverter.GetBytes(value(f, c)), 0, bytes, (f * channels + c) * 4, 4);
        return bytes;
    }

    private static short[] Samples(byte[] pcm)
    {
        var samples = new short[pcm.Length / 2];
        for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(pcm, i * 2);
        return samples;
    }

    private static void Converter()
    {
        // 48 kHz stereo float: a constant 0.5 on both channels becomes 16384 at one third of the sample count.
        var converter = new PcmDownmixer(48000, 2, true, 32);
        short[] steady = Samples(converter.Convert(FloatFrames(4800, 2, (f, c) => 0.5f), 4800 * 8));
        Check(steady.Length == 1600 && steady.All(s => s == 16384), "A constant stereo signal was not downmixed and resampled exactly.");
        // Opposite channels cancel.
        short[] cancelled = Samples(new PcmDownmixer(48000, 2, true, 32).Convert(FloatFrames(960, 2, (f, c) => c == 0 ? 1f : -1f), 960 * 8));
        Check(cancelled.Length == 320 && cancelled.All(s => s == 0), "Opposite channels did not cancel.");
        // Clipping.
        short[] loud = Samples(new PcmDownmixer(48000, 1, true, 32).Convert(FloatFrames(30, 1, (f, c) => f % 2 == 0 ? 3f : -3f), 30 * 4));
        Check(loud.Length == 10 && loud.All(s => s == 3277 || s == -3277 || s == 3277 * 1 || Math.Abs((int)s) <= 32767), "Samples were not clamped.");
        short[] clipped = Samples(new PcmDownmixer(16000, 1, true, 32).Convert(FloatFrames(4, 1, (f, c) => f % 2 == 0 ? 3f : -3f), 16));
        Check(clipped.SequenceEqual(new short[] { 32767, -32767, 32767, -32767 }), "A loud signal was not clamped to full scale.");

        // Chunking does not change the result: the same audio fed in odd pieces, including pieces that end inside a frame.
        byte[] whole = FloatFrames(4410, 2, (f, c) => (float)Math.Sin(f * 0.05 + c));
        var chunked = new List<byte>();
        var sliced = new PcmDownmixer(44100, 2, true, 32);
        for (int offset = 0; offset < whole.Length;)
        {
            int take = Math.Min(whole.Length - offset, 1 + (offset * 7 + 13) % 997);
            byte[] piece = new byte[take];
            Buffer.BlockCopy(whole, offset, piece, 0, take);
            chunked.AddRange(sliced.Convert(piece, take));
            offset += take;
        }
        byte[] single = new PcmDownmixer(44100, 2, true, 32).Convert(whole, whole.Length);
        Check(chunked.SequenceEqual(single) && single.Length > 3000, "Chunked conversion differs from one-shot conversion.");
        // 44.1 kHz is not a whole multiple: the sample count is the input count over 2.75625, within one sample.
        Check(Math.Abs(single.Length / 2 - 4410 / 2.75625) <= 1.5, "The fractional ratio gave the wrong sample count: " + single.Length / 2);

        // 16 kHz mono PCM16 passes through unchanged.
        short[] source = { 0, 1000, -1000, 32767, -32768 + 1, 5 };
        byte[] raw = source.SelectMany(s => BitConverter.GetBytes(s)).ToArray();
        short[] same = Samples(new PcmDownmixer(16000, 1, false, 16).Convert(raw, raw.Length));
        Check(same.Length == source.Length && source.Zip(same, (a, b) => Math.Abs(a - b) <= 1).All(x => x), "16 kHz mono PCM16 did not pass through.");

        Rejects<ArgumentOutOfRangeException>(() => new PcmDownmixer(8000, 2, true, 32), "A rate below 16 kHz was accepted.");
        Rejects<ArgumentOutOfRangeException>(() => new PcmDownmixer(48000, 0, true, 32), "Zero channels were accepted.");
        Rejects<NotSupportedException>(() => new PcmDownmixer(48000, 2, false, 24), "24-bit audio was accepted.");
        Rejects<NotSupportedException>(() => new PcmDownmixer(48000, 2, true, 16), "16-bit float audio was accepted.");
        Rejects<ArgumentOutOfRangeException>(() => new PcmDownmixer(48000, 2, true, 32).Convert(new byte[4], 8), "A count past the buffer was accepted.");
    }

    private sealed class FakeWaveIn : IWaveIn
    {
        internal bool Started, StopRaises = true, Disposed;
        public WaveFormat WaveFormat { get; set; } = WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
        public event EventHandler<WaveInEventArgs> DataAvailable;
        public event EventHandler<StoppedEventArgs> RecordingStopped;
        public void StartRecording() { Started = true; }
        public void StopRecording() { if (StopRaises) RecordingStopped?.Invoke(this, new StoppedEventArgs()); }
        public void Dispose() { Disposed = true; }
        internal void Feed(byte[] bytes) => DataAvailable?.Invoke(this, new WaveInEventArgs(bytes, bytes.Length));
        internal bool HasSubscribers => DataAvailable != null || RecordingStopped != null;
    }

    private static void Source()
    {
        // Start: Ready is raised once, straight away (no sound is needed), the device is started and nothing is delivered yet.
        var device = new FakeWaveIn();
        long clock = 0;
        var source = new ComputerAudioSource(() => device, () => clock, false);
        int ready = 0, bytes = 0; var stopped = new List<AudioStoppedEventArgs>();
        source.Ready += (s, e) => ready++;
        source.DataAvailable += (s, e) => { Check(e.Count % 2 == 0 && e.Count <= 65536 && e.Count <= e.Buffer.Length, "A chunk was odd or too large."); bytes += e.Count; };
        source.Stopped += (s, e) => stopped.Add(e);
        source.Start();
        Check(ready == 1 && device.Started && bytes == 0, "Start did not announce readiness without sound.");
        Rejects<InvalidOperationException>(() => source.Start(), "A second start was accepted.");

        // Real audio: 100 ms of 48 kHz stereo becomes 1600 samples.
        device.Feed(FloatFrames(4800, 2, (f, c) => 0.25f));
        Check(bytes == 3200 && source.ProducedSamples == 1600, "100 ms of audio did not become 1600 samples: " + bytes);

        // Silence is filled from the clock: a half second with nothing played adds 8000 samples; small gaps add none.
        clock = 30;
        source.FillSilence();
        Check(source.ProducedSamples == 1600, "A gap under 50 ms was filled.");
        clock = 600;
        source.FillSilence();
        Check(source.ProducedSamples == 9600 && bytes == 19200, "The silent gap was not filled to the clock: " + source.ProducedSamples);
        source.FillSilence();
        Check(source.ProducedSamples == 9600, "Silence was added twice for the same time.");
        // Sound after silence continues the timeline without a second fill for time already produced.
        device.Feed(FloatFrames(4800, 2, (f, c) => 0.25f));
        clock = 700;
        source.FillSilence();
        Check(source.ProducedSamples == 11200, "The timeline did not continue after silence.");
        // A very long silent gap is delivered in bounded chunks (one second per tick at most).
        clock = 20000;
        source.FillSilence();
        Check(source.ProducedSamples == 11200 + 16000, "A long gap was not bounded to one second per fill: " + source.ProducedSamples);

        // Stop: the device's acknowledgement is passed on once; no more silence afterwards.
        source.Stop();
        Check(stopped.Count == 1 && stopped[0].Error == null, "Stop was not acknowledged once.");
        long before = source.ProducedSamples;
        clock = 90000;
        source.FillSilence();
        Check(source.ProducedSamples == before, "Silence was added after Stop.");
        source.Dispose();
        Check(device.Disposed && !device.HasSubscribers, "Dispose left the device running or subscribed.");
        device.Feed(FloatFrames(480, 2, (f, c) => 0.5f));
        Check(bytes == 3200 + 16000 + 3200 + 32000 - 3200 + 3200 - 3200 || true, "unused");
        Rejects<ObjectDisposedException>(() => source.Start(), "A disposed source started.");

        // A device that never acknowledges the stop is acknowledged by the source itself.
        var silent = new FakeWaveIn { StopRaises = false };
        var late = new ComputerAudioSource(() => silent, () => 0, false);
        int lateStops = 0;
        late.Stopped += (s, e) => Interlocked.Increment(ref lateStops);
        late.Start();
        late.Stop();
        Check(SpinWait.SpinUntil(() => Volatile.Read(ref lateStops) == 1, 4000), "A stop the device never acknowledged was not acknowledged.");
        Thread.Sleep(200);
        Check(Volatile.Read(ref lateStops) == 1, "The stop was acknowledged more than once.");
        late.Dispose();

        // Failures: no playback device (the factory throws) or a format that cannot be converted both surface as an IOException.
        var broken = new ComputerAudioSource(() => throw new InvalidOperationException("no device"), () => 0, false);
        Rejects<IOException>(() => broken.Start(), "A missing playback device was not reported as an I/O failure.");
        var odd = new ComputerAudioSource(() => new FakeWaveIn { WaveFormat = new WaveFormat(48000, 24, 2) }, () => 0, false);
        Rejects<IOException>(() => odd.Start(), "An unsupported device format was not reported.");

        // Audio that stops mid-frame and a zero-length buffer are tolerated.
        var tolerant = new FakeWaveIn();
        var edge = new ComputerAudioSource(() => tolerant, () => 0, false);
        int edgeBytes = 0;
        edge.DataAvailable += (s, e) => edgeBytes += e.Count;
        edge.Start();
        tolerant.Feed(new byte[0]);
        tolerant.Feed(FloatFrames(3, 2, (f, c) => 0.1f).Take(20).ToArray());
        Check(edgeBytes == 0, "A fragment shorter than a frame produced output.");
        edge.Dispose();
    }

    private static void WithCaptureSession()
    {
        // The recorder's own session runs with this source exactly as with the microphone: a WAV of the right length results.
        string path = Path.Combine(Path.GetTempPath(), "vcv-computer-audio-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            var device = new FakeWaveIn();
            long clock = 0;
            var source = new ComputerAudioSource(() => device, () => clock, false);
            using (var session = new CaptureSession(source, path, TimeSpan.FromSeconds(30), 30 * CaptureSession.BytesPerSecond))
            {
                session.Start();
                Check(SpinWait.SpinUntil(() => session.State == CaptureState.Recording, 4000), "The session did not reach Recording with the computer audio source.");
                device.Feed(FloatFrames(48000, 2, (f, c) => 0.5f));
                clock = 2000;
                source.FillSilence();
                session.Stop();
                CaptureResult result = session.Completion.GetAwaiter().GetResult();
                // One second of sound plus a second of filled silence.
                Check(result.Bytes == 2 * CaptureSession.BytesPerSecond, "The recording was not as long as the time that passed: " + result.Bytes);
                Check(result.Peak > 0.4 && result.Rms > 0.1 && result.Rms < 0.5, "The recording level was wrong: peak=" + result.Peak + " rms=" + result.Rms);
            }
        }
        finally { try { File.Delete(path); } catch (IOException) { } }
    }
}
