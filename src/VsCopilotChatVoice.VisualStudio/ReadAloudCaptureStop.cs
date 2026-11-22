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

    internal static async Task<IDisposable> StopAsync(CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        SpeechWorkerHost.CapturePause pause = SpeechWorkerHost.PauseForCapture();
        bool acknowledged = false;
        try
        {
            var stops = new List<Task>();
            Func<Task>[] snapshot;
            lock (readers) snapshot = readers.ToArray();
            foreach (Func<Task> stop in snapshot) stops.Add(stop());
            stops.Add(pause.StopOwnedAsync());
            Task acknowledgement = Task.WhenAll(stops);
            var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (cancellation.Register(() => cancelled.TrySetResult(true)))
            {
                if (await Task.WhenAny(acknowledgement, cancelled.Task) != acknowledgement)
                {
                    _ = ObserveRetirementAsync(acknowledgement);
                    throw new OperationCanceledException(cancellation);
                }
                await acknowledgement;
            }
            cancellation.ThrowIfCancellationRequested();
            acknowledged = true;
            return pause;
        }
        finally { if (!acknowledged) pause.Dispose(); }
    }

    private static async Task ObserveRetirementAsync(Task task)
    {
#pragma warning disable VSTHRD003 // Worker retirement runs independently of the dispatcher and must be observed after cancellation.
        try { await task; }
#pragma warning restore VSTHRD003
        catch (Exception error) when (error is System.IO.IOException || error is InvalidOperationException ||
            error is OperationCanceledException || error is TimeoutException)
        {
            Microsoft.VisualStudio.Shell.ActivityLog.LogError(nameof(VsCopilotChatVoice),
                "Read-aloud retirement failed after capture cancellation: " + error.GetType().FullName + ".");
        }
    }
}