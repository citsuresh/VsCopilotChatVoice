#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.VoiceRunner;

namespace VsCopilotChatVoice.InputController;

// Optional, external-only presentation. Nothing here may delay or fail capture: every member except Dispose is
// non-blocking and failure-isolated (a fault is dropped and traced, never thrown), each host is launched and written by its
// own worker thread, commands queue until the host is running, and a lost or surplus host is killed immediately.
// Dispose is the only bounded wait, so that no PillHost outlives the controller.
internal sealed class CapturePill : IDisposable
{
    private const int CrashLoopMilliseconds = 2000;
    private const int RetireWaitMilliseconds = 3000;

    private readonly object gate = new object();
    private readonly List<Host> live = new List<Host>();
    private readonly string hostPath;
    private readonly int owner;
    private readonly Action<string> unavailable;
    private readonly Func<long, bool> validWindow;
    private readonly Func<long?> prewarmWindow;
    private readonly Action<string>? trace;
    private Host? host;
    private PillRunnerBridge? bridge;
    private long window;
    private long lastWindow;
    private string? styleLine;
    private bool disposed;
    private int diagnosticCallbackFailures;
    internal int DiagnosticCallbackFailures => Volatile.Read(ref diagnosticCallbackFailures);

    internal CapturePill(string hostPath, int owner, Action<string> unavailable, Func<long, bool>? validWindow = null,
        Func<long?>? prewarmWindow = null, Action<string>? trace = null)
    {
        this.hostPath = hostPath ?? throw new ArgumentNullException(nameof(hostPath));
        this.owner = owner;
        this.unavailable = unavailable ?? throw new ArgumentNullException(nameof(unavailable));
        this.validWindow = validWindow ?? (handle => IsWindow(new IntPtr(handle)) &&
            GetWindowThreadProcessId(new IntPtr(handle), out uint pid) != 0 && pid == (uint)owner);
        this.prewarmWindow = prewarmWindow ?? OwnerMainWindow;
        this.trace = trace;
    }

    // Starts an idle, hidden host for the owner's main window so the first press does not pay for process launch.
    // The host takes its window at launch, so a start for another window replaces it.
    internal void Prewarm()
    {
        try
        {
            lock (gate)
            {
                if (disposed || host != null) return;
                long handle = lastWindow != 0 ? lastWindow : prewarmWindow() ?? 0;
                if (handle <= 0 || !validWindow(handle)) return;
                Launch(handle);
            }
        }
        catch (Exception error) { Isolated("Prewarm", error); }
    }

    // Queues a start for the request; it is delivered as soon as the host is running.
    internal void Begin(long? handle)
    {
        try
        {
            lock (gate)
            {
                if (disposed) return;
                bridge = null;
                if (!handle.HasValue || handle.Value <= 0 || !validWindow(handle.Value)) return;
                if (host == null || host.Lost || window != handle.Value)
                {
                    RetireHost();
                    Launch(handle.Value);
                }
                lastWindow = handle.Value;
                if (host == null) return;
                bridge = new PillRunnerBridge(host.Send);
                bridge.Begin(PillHint.None);
            }
        }
        catch (Exception error) { Isolated("Begin", error); }
    }

    internal void Ready() => Call(current => current.Ready());
    internal void Level(double level) => Call(current => current.Level(level));
    internal void Transcribing() => Call(current => current.Transcribing());
    internal void LimitReached() => Call(current => current.LimitReached());
    internal void WaitingForWindow() => Call(current => current.WaitingForWindow());
    internal void Sending() => Call(current => current.Sending());
    internal void Committing() => Call(current => current.Committing());
    internal void Preview(string text) => Call(current => current.Preview(text));
    internal void Complete() => Call(current => current.Complete());
    internal void Inserted() => Call(current => current.Inserted());
    internal void Cancel() => Call(current => current.Cancel());
    internal void Fail(PillFailure failure) => Call(current => current.Fail(failure));

    internal void SetStyle(InputPillStyle style)
    {
        if (style == null) throw new ArgumentNullException(nameof(style));
        if (!PillHostProtocol.TryBuildStyleLine(style.Color, style.Transparency, out string line))
            throw new ArgumentException("Invalid pill appearance.", nameof(style));
        try
        {
            lock (gate)
            {
                if (disposed || line == styleLine) return;
                styleLine = line;
                host?.Send(line);
            }
        }
        catch (Exception error) { Isolated("Style", error); }
    }

    public void Dispose()
    {
        Host[] all;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            bridge = null;
            host = null;
            window = 0;
            all = live.ToArray();
        }
        foreach (Host retiring in all) retiring.Retire();
        var waited = Stopwatch.StartNew();
        foreach (Host retiring in all)
            if (!retiring.WaitDone(Math.Max(0, RetireWaitMilliseconds - (int)waited.ElapsedMilliseconds))) retiring.Abort();
        foreach (Host retiring in all)
            if (!retiring.WaitDone(1000)) RecordingHygiene.ReportFailure("Optional pill retirement", new TimeoutException());
    }

    private void Call(Action<PillRunnerBridge> action)
    {
        try
        {
            lock (gate)
            {
                if (!disposed && bridge != null) action(bridge);
            }
        }
        catch (Exception error) { Isolated("Call", error); }
    }

    private void Launch(long handle)
    {
        if (!File.Exists(hostPath)) { Notify("MissingHost"); return; }
        var created = new Host(hostPath, handle, Trace, OnLost, OnEnded);
        live.Add(created);
        host = created;
        window = handle;
        if (styleLine != null) created.Send(styleLine);
        created.Begin();
    }

    private void RetireHost()
    {
        bridge = null;
        host?.Retire();
        host = null;
        window = 0;
    }

    private void OnLost(Host lost, string reason)
    {
        Notify(reason);
        Trace("pill-lost reason=" + reason);
        try
        {
            lock (gate)
            {
                if (host != lost) return;
                host = null;
                bridge = null;
                window = 0;
                // A host that died almost at once is not respawned ahead of time; the next start tries again lazily.
                if (disposed || lastWindow == 0 || lost.AgeMilliseconds < CrashLoopMilliseconds || !validWindow(lastWindow)) return;
                Launch(lastWindow);
            }
        }
        catch (Exception error) { Isolated("Respawn", error); }
    }

    private void OnEnded(Host ended)
    {
        lock (gate) live.Remove(ended);
    }

    private void Notify(string reason)
    {
        try { unavailable(reason); }
        catch (Exception error) { ReportCallbackFailure("notice", error); }
    }

    private void Trace(string message)
    {
        try { if (trace != null) trace(message); else RecordingHygiene.ReportDiagnostic(message); }
        catch (Exception error) { ReportCallbackFailure("trace", error); }
    }

    private void ReportCallbackFailure(string callback, Exception error)
    {
        Interlocked.Increment(ref diagnosticCallbackFailures);
        RecordingHygiene.ReportFailure("Optional pill " + callback + " callback", error);
    }

    private void Isolated(string where, Exception error) => Trace("pill-isolated where=" + where + " error=" + error.GetType().Name);

    private long? OwnerMainWindow()
    {
        using Process process = Process.GetProcessById(owner);
        long handle = process.MainWindowHandle.ToInt64();
        return handle > 0 ? handle : (long?)null;
    }

    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    private sealed class Host
    {
        // The redirected stdin pipe has no buffer, so the first write blocks until the host starts reading, which a cold WPF host
        // only does after its startup; later writes only stall when the host is hung.
        private const int StartupWriteTimeoutMilliseconds = 10000;
        private const int WriteTimeoutMilliseconds = 500;
        private const int QueueCapacity = 64;
        private const int LevelDropThreshold = 48;
        private readonly string path;
        private readonly long window;
        private readonly Action<string>? trace;
        private readonly Action<Host, string> lostCallback;
        private readonly Action<Host> endedCallback;
        private readonly BlockingCollection<string> lines = new BlockingCollection<string>(QueueCapacity);
        private readonly ManualResetEventSlim done = new ManualResetEventSlim(false);
        private readonly Stopwatch age = Stopwatch.StartNew();
        private readonly object processGate = new object();
        private Process? process;
        private int lost, closing;

        internal Host(string path, long window, Action<string>? trace, Action<Host, string> lostCallback, Action<Host> endedCallback)
        {
            this.path = path;
            this.window = window;
            this.trace = trace;
            this.lostCallback = lostCallback;
            this.endedCallback = endedCallback;
        }

        internal bool Lost => Volatile.Read(ref lost) != 0;
        internal long AgeMilliseconds => age.ElapsedMilliseconds;

        internal void Begin()
        {
            var worker = new Thread(Run) { IsBackground = true, Name = "CapturePillHost" };
            worker.Start();
        }

        // Called from the capture path: it only queues. A full queue means the host is not keeping up and is lost.
        internal void Send(string line)
        {
            if (Lost || Volatile.Read(ref closing) != 0) return;
            if (!PillHostProtocol.TryParse(line, out _)) throw new InvalidDataException("Invalid optional pill status.");
            // Levels and previews are superseded by the next one, so they are dropped rather than queued behind a slow host.
            if ((line.StartsWith("level ", StringComparison.Ordinal) || line.StartsWith("preview ", StringComparison.Ordinal)) && lines.Count > LevelDropThreshold) return;
            bool added;
            try { added = lines.TryAdd(line); }
            catch (InvalidOperationException) { return; }
            if (!added) Lose("Backpressure");
        }

        // Graceful and non-blocking: queued lines are delivered, then the host is told to quit.
        internal void Retire()
        {
            if (Interlocked.Exchange(ref closing, 1) != 0) return;
            try
            {
                lines.TryAdd("quit");
                lines.CompleteAdding();
            }
            catch (InvalidOperationException) { }
        }

        // Forced end without a notice: the host is killed even if it is still being launched.
        internal void Abort()
        {
            Interlocked.Exchange(ref lost, 1);
            Kill();
        }

        internal bool WaitDone(int milliseconds) => done.Wait(milliseconds);

        private void Lose(string reason)
        {
            if (Interlocked.Exchange(ref lost, 1) != 0) return;
            Kill();
            lostCallback(this, reason);
        }

        private void Kill()
        {
            Process? target;
            lock (processGate) target = process;
            if (target == null) return;
            try
            {
                if (!target.HasExited) target.Kill();
            }
            catch (Exception error) when (error is InvalidOperationException || error is Win32Exception || error is NotSupportedException)
            { RecordingHygiene.ReportFailure("Optional pill process stop", error); }
        }

        private Process? StartProcess()
        {
            if (!File.Exists(path)) { Lose("MissingHost"); return null; }
            var start = new ProcessStartInfo(path, "--chat-hwnd 0x" + window.ToString("X", CultureInfo.InvariantCulture) + " --capture-lifecycle")
            { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
            start.EnvironmentVariables["VSCOPILOTCHATVOICE_PILL_UI"] = "1";
            start.EnvironmentVariables.Remove("DOTNET_ROOT");
            try
            {
                Process? started = Process.Start(start);
                if (started == null) Lose("StartFailed");
                return started;
            }
            catch (Exception error) when (error is Win32Exception || error is InvalidOperationException || error is IOException || error is UnauthorizedAccessException)
            { Lose("StartFailed"); return null; }
        }

        private void Run()
        {
            Process? started = null;
            Stream? input = null;
            bool primed = false;
            try
            {
                started = StartProcess();
                if (started == null) return;
                lock (processGate) process = started;
                // Lost or aborted while the process was launching: Finish kills it.
                if (Lost) return;
                input = started.StandardInput.BaseStream;
                while (!Lost)
                {
                    if (lines.IsCompleted) break;
                    if (started.HasExited) { Lose("HostExited"); break; }
                    if (!lines.TryTake(out string? line, 50)) continue;
                    byte[] frame = Encoding.ASCII.GetBytes(line + "\n");
                    Task write = WriteFrameAsync(input, frame);
                    bool finished;
                    try { finished = write.Wait(primed ? WriteTimeoutMilliseconds : StartupWriteTimeoutMilliseconds); primed |= finished; }
                    catch (AggregateException) { Lose("PipeFailed"); break; }
                    if (!finished)
                    {
                        // Observe a later fault of the abandoned write; killing the host retires it.
                        _ = write.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                        Lose("WriteTimeout");
                        break;
                    }
                }
            }
            catch (Exception error) when (error is IOException || error is ObjectDisposedException || error is InvalidOperationException || error is Win32Exception)
            { Lose("PipeFailed"); }
            finally { Finish(started, input); }
        }

        private void Finish(Process? started, Stream? input)
        {
            try
            {
                if (started != null)
                {
                    // A lost host is killed before anything waits on its pipe; a retired one is given a moment to quit.
                    if (Lost) Kill();
                    try { input?.Dispose(); }
                    catch (Exception error) when (error is IOException || error is ObjectDisposedException || error is InvalidOperationException) { }
                    try
                    {
                        if (!started.WaitForExit(1000))
                        {
                            Kill();
                            if (!started.WaitForExit(1000)) Trace("pill-exit-timeout");
                        }
                    }
                    catch (Exception error) when (error is Win32Exception || error is InvalidOperationException)
                    { RecordingHygiene.ReportFailure("Optional pill exit verification", error); Kill(); }
                }
            }
            finally
            {
                lock (processGate) process = null;
                try { started?.Dispose(); }
                catch (Exception error) when (error is InvalidOperationException || error is Win32Exception)
                { RecordingHygiene.ReportFailure("Optional pill process disposal", error); }
                done.Set();
                try { endedCallback(this); }
                catch (Exception error) { RecordingHygiene.ReportFailure("Optional pill retirement callback", error); }
            }
        }

        private void Trace(string message) => trace?.Invoke(message);

        private static async Task WriteFrameAsync(Stream input, byte[] frame)
        {
            await input.WriteAsync(frame, 0, frame.Length).ConfigureAwait(false);
            await input.FlushAsync().ConfigureAwait(false);
        }
    }
}
