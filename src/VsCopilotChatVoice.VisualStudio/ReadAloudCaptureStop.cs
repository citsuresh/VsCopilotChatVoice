using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Speech;

namespace VsCopilotChatVoice.VisualStudio;

// UI stop invalidates queued reader starts; owned-process retirement acknowledges actual silence.
internal static class ReadAloudCaptureStop
{
    private static readonly List<Func<Task>> readers = new List<Func<Task>>();
    private static int captureLeases;
    internal static bool IsCaptureHeld => Volatile.Read(ref captureLeases) != 0;

    private sealed class CaptureLease : IDisposable
    {
        private IDisposable? pause;
        internal CaptureLease(IDisposable pause) { this.pause = pause; }
        public void Dispose()
        {
            IDisposable? owned = Interlocked.Exchange(ref pause, null);
            if (owned == null) return;
            try { owned.Dispose(); }
            finally { Interlocked.Decrement(ref captureLeases); }
        }
    }

    internal static IDisposable Register(Func<Task> stop)
    {
        if (stop == null) throw new ArgumentNullException(nameof(stop));
        lock (readers) readers.Add(stop);
        return new Registration(stop);
    }

    private sealed class Registration : IDisposable
    {
        private Func<Task>? stop;
        internal Registration(Func<Task> stop) { this.stop = stop; }
        public void Dispose()
        {
            if (stop == null) return;
            lock (readers) readers.Remove(stop);
            stop = null;
        }
    }

    internal static Task<IDisposable> StopAsync(CancellationToken cancellation) => StopCoreAsync(cancellation, error =>
        Microsoft.VisualStudio.Shell.ActivityLog.LogError(nameof(VsCopilotChatVoice),
            "Read-aloud retirement failed after capture cancellation: " + error.GetType().FullName + "."));

    private static async Task<IDisposable> StopCoreAsync(CancellationToken cancellation, Action<Exception> reportRetirement)
    {
        cancellation.ThrowIfCancellationRequested();
        SpeechWorkerHost.CapturePause pause = SpeechWorkerHost.PauseForCapture();
        Interlocked.Increment(ref captureLeases);
        bool acknowledged = false;
        try
        {
            var stops = new List<Task>();
            Func<Task>[] snapshot;
            lock (readers) snapshot = readers.ToArray();
            foreach (Func<Task> stop in snapshot)
            {
                try { stops.Add(stop() ?? Task.FromException(new InvalidOperationException("Reader stop returned no acknowledgement."))); }
                catch (Exception error) { stops.Add(Task.FromException(error)); }
            }
            stops.Add(pause.StopOwnedAsync());
            Task acknowledgement = Task.WhenAll(stops);
            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellation.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(acknowledgement, cancelled.Task) != acknowledgement)
                {
                    _ = ObserveRetirementAsync(acknowledgement, reportRetirement);
                    throw new OperationCanceledException(cancellation);
                }
                await acknowledgement;
            }
            cancellation.ThrowIfCancellationRequested();
            acknowledged = true;
            return new CaptureLease(pause);
        }
        finally
        {
            if (!acknowledged)
            {
                try { pause.Dispose(); }
                finally { Interlocked.Decrement(ref captureLeases); }
            }
        }
    }

    private static async Task ObserveRetirementAsync(Task task, Action<Exception> reportRetirement)
    {
#pragma warning disable VSTHRD003 // Worker retirement runs independently of the dispatcher and must be observed after cancellation.
        try { await task; }
#pragma warning restore VSTHRD003
        catch (Exception error) { reportRetirement(error); }
    }
}