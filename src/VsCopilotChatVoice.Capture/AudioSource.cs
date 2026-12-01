using System;
using System.IO;
using System.Threading;
using NAudio.Wave;

namespace VsCopilotChatVoice.Capture
{
    public sealed class PcmDataEventArgs : EventArgs
    {
        public PcmDataEventArgs(byte[] buffer, int count) { Buffer = buffer; Count = count; }
        public byte[] Buffer { get; }
        public int Count { get; }
    }

    public sealed class AudioStoppedEventArgs : EventArgs
    {
        public AudioStoppedEventArgs(Exception? error = null) { Error = error; }
        public Exception? Error { get; }
    }

    public interface IAudioSource : IDisposable
    {
        event EventHandler? Ready;
        event EventHandler<PcmDataEventArgs>? DataAvailable;
        event EventHandler<AudioStoppedEventArgs>? Stopped;
        void Start();
        void Stop();
    }

    // Adapted from VoiceType AudioCaptureService.cs, revision 7c0b6f8, with user permission.
    // All lifecycle calls belong to the external capture driver, never the VS package.
    // NAudio's WaveInEvent.StartRecording returns before its queued recording loop runs, and that loop
    // then unconditionally sets its state to Capturing, discarding an earlier StopRecording. Ready is
    // therefore published from the first delivered buffer, and Start does not return until then.
    public sealed class WaveInAudioSource : IAudioSource
    {
        // A redirected (Remote Desktop) microphone delivered its first buffer after 2.1-2.5 s, so two seconds reported a working microphone as lost.
        internal static readonly TimeSpan DefaultStartupTimeout = TimeSpan.FromSeconds(6);
        private readonly Func<IWaveIn> createRecorder;
        private readonly TimeSpan startupTimeout;
        private readonly ManualResetEventSlim loopEntered = new ManualResetEventSlim();
        private IWaveIn? input;
        private Exception? startupFailure;
        private int ready;
        private bool started;
        private bool disposed;
        public event EventHandler? Ready;
        public event EventHandler<PcmDataEventArgs>? DataAvailable;
        public event EventHandler<AudioStoppedEventArgs>? Stopped;

        public WaveInAudioSource() : this(CreateDefaultRecorder, DefaultStartupTimeout) { }

        internal WaveInAudioSource(Func<IWaveIn> createRecorder, TimeSpan startupTimeout)
        {
            this.createRecorder = createRecorder ?? throw new ArgumentNullException(nameof(createRecorder));
            if (startupTimeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(startupTimeout));
            this.startupTimeout = startupTimeout;
        }

        private static IWaveIn CreateDefaultRecorder()
        {
            if (WaveInEvent.DeviceCount == 0) throw new InvalidOperationException("No microphone capture device is available.");
            return new WaveInEvent
            {
                DeviceNumber = -1,
                WaveFormat = new WaveFormat(CaptureSession.SampleRate, 16, 1),
                BufferMilliseconds = 50
            };
        }

        public void Start()
        {
            if (disposed) throw new ObjectDisposedException(nameof(WaveInAudioSource));
            if (started) throw new InvalidOperationException("The microphone source is single-use.");
            started = true;
            IWaveIn recorder = createRecorder();
            recorder.DataAvailable += OnData;
            recorder.RecordingStopped += OnStopped;
            input = recorder;
            recorder.StartRecording();
            if (!loopEntered.Wait(startupTimeout))
                throw new TimeoutException("The microphone did not deliver audio within the startup limit.");
            if (startupFailure != null) throw new IOException("The microphone stopped during startup.", startupFailure);
        }

        private void OnData(object? sender, WaveInEventArgs args)
        {
            if (Interlocked.Exchange(ref ready, 1) == 0)
            {
                try { Ready?.Invoke(this, EventArgs.Empty); }
                finally { loopEntered.Set(); }
            }
            DataAvailable?.Invoke(this, new PcmDataEventArgs(args.Buffer, args.BytesRecorded));
        }

        private void OnStopped(object? sender, StoppedEventArgs args)
        {
            if (Volatile.Read(ref ready) == 0)
            {
                startupFailure = args.Exception ?? new IOException("The microphone stopped before delivering audio.");
                loopEntered.Set();
            }
            Stopped?.Invoke(this, new AudioStoppedEventArgs(args.Exception));
        }

        public void Stop()
        {
            if (disposed) throw new ObjectDisposedException(nameof(WaveInAudioSource));
            IWaveIn? recorder = input;
            // A recorder whose loop never delivered audio cannot acknowledge a stop (NAudio only acknowledges
            // from a running loop), so the source acknowledges it rather than leave the driver waiting.
            if (recorder == null || Volatile.Read(ref ready) == 0)
            {
                try { recorder?.StopRecording(); }
                finally { Stopped?.Invoke(this, new AudioStoppedEventArgs()); }
            }
            else recorder.StopRecording();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            IWaveIn? recorder = input;
            input = null;
            if (recorder == null) return;
            recorder.DataAvailable -= OnData;
            recorder.RecordingStopped -= OnStopped;
            recorder.Dispose();
        }
    }
}