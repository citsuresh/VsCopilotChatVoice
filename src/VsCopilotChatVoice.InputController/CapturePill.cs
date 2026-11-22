#nullable enable
using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.VoiceRunner;

namespace VsCopilotChatVoice.InputController;

// Optional, external-only presentation. Its bounded writer never runs on the capture worker.
internal sealed class CapturePill : IDisposable
{
    private readonly object gate = new object();
    private readonly string hostPath;
    private readonly Action<string> unavailable;
    private readonly Func<long, bool> validWindow;
    private Host? host;
    private PillRunnerBridge? bridge;
    private long window;
    private bool disposed;

    internal CapturePill(string hostPath, int owner, Action<string> unavailable, Func<long, bool>? validWindow = null)
    {
        this.hostPath = hostPath ?? throw new ArgumentNullException(nameof(hostPath));
        this.unavailable = unavailable ?? throw new ArgumentNullException(nameof(unavailable));
        this.validWindow = validWindow ?? (handle => IsWindow(new IntPtr(handle)) &&
            GetWindowThreadProcessId(new IntPtr(handle), out uint pid) != 0 && pid == (uint)owner);
    }

    internal void Begin(long? handle)
    {
        lock (gate)
        {
            if (disposed) return;
            if (!handle.HasValue || handle.Value <= 0 || !validWindow(handle.Value))
            {
                CloseHost();
                return;
            }
            if (host == null || host.Lost || window != handle.Value)
            {
                CloseHost();
                host = Host.Start(hostPath, handle.Value, unavailable);
                if (host == null) return;
                window = handle.Value;
                bridge = new PillRunnerBridge(host.Send);
            }
            bridge!.Begin(PillHint.None);
        }
    }

    internal void Ready() { lock (gate) bridge?.Ready(); }
    internal void Level(double level) { lock (gate) bridge?.Level(level); }
    internal void Transcribing() { lock (gate) bridge?.Transcribing(); }
    internal void Complete() { lock (gate) bridge?.Complete(); }
    internal void Cancel() { lock (gate) bridge?.Cancel(); }
    internal void Fail(PillFailure failure) { lock (gate) bridge?.Fail(failure); }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            CloseHost();
        }
    }

    private void CloseHost()
    {
        bridge = null;
        host?.Dispose();
        host = null;
        window = 0;
    }

    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    private sealed class Host : IDisposable
    {
        private const int WriteTimeoutMilliseconds = 500;
        private readonly Process process;
        private readonly Stream input;
        private readonly Action<string> unavailable;
        private readonly BlockingCollection<string> lines = new BlockingCollection<string>(64);
        private readonly Task writer;
        private int lost, closing;
        internal bool Lost => Volatile.Read(ref lost) != 0;

        private Host(Process process, Action<string> unavailable)
        {
            this.process = process;
            this.unavailable = unavailable;
            input = process.StandardInput.BaseStream;
            writer = Task.Run(WriteAsync);
        }

        internal static Host? Start(string path, long window, Action<string> unavailable)
        {
            if (!File.Exists(path)) { unavailable("MissingHost"); return null; }
            var start = new ProcessStartInfo(path, "--chat-hwnd 0x" + window.ToString("X", CultureInfo.InvariantCulture) + " --capture-lifecycle")
            { UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true };
            start.EnvironmentVariables["VSCOPILOTCHATVOICE_PILL_UI"] = "1";
            start.EnvironmentVariables.Remove("DOTNET_ROOT");
            try
            {
                Process? process = Process.Start(start);
                if (process == null) { unavailable("StartFailed"); return null; }
                return new Host(process, unavailable);
            }
            catch (Exception error) when (error is Win32Exception || error is InvalidOperationException || error is IOException || error is UnauthorizedAccessException)
            { unavailable("StartFailed"); return null; }
        }

        internal void Send(string line)
        {
            if (Lost || Volatile.Read(ref closing) != 0) return;
            if (!PillHostProtocol.TryParse(line, out _)) throw new InvalidDataException("Invalid optional pill status.");
            if (!lines.TryAdd(line)) Lose("Backpressure");
        }

        private void Lose(string reason)
        {
            if (Interlocked.Exchange(ref lost, 1) == 0) unavailable(reason);
        }

        private async Task WriteAsync()
        {
            try
            {
                while (!Lost)
                {
                    if (process.HasExited) { Lose("HostExited"); break; }
                    if (!lines.TryTake(out string? line, 50))
                    {
                        if (Volatile.Read(ref closing) == 2) break;
                        continue;
                    }
                    byte[] frame = Encoding.ASCII.GetBytes(line + "\n");
                    Task write = WriteFrameAsync(frame);
                    if (await Task.WhenAny(write, Task.Delay(WriteTimeoutMilliseconds)).ConfigureAwait(false) != write)
                    {
                        Lose("WriteTimeout");
                        // Closing the owned pipe/host retires the write; observe a later fault without awaiting indefinitely.
                        _ = write.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                        break;
                    }
                    await write.ConfigureAwait(false);
                }
            }
            catch (Exception error) when (error is IOException || error is ObjectDisposedException || error is InvalidOperationException || error is Win32Exception)
            { Lose("PipeFailed"); }
            finally
            {
                try { input.Dispose(); }
                catch (IOException) { Lose("PipeCloseFailed"); }
                try
                {
                    if (!process.WaitForExit(1000))
                    {
                        process.Kill();
                        if (!process.WaitForExit(1000)) Lose("ExitTimeout");
                    }
                }
                catch (Exception error) when (error is Win32Exception || error is InvalidOperationException)
                { Lose("ExitFailed"); }
                finally { process.Dispose(); }
            }
        }

        public void Dispose()
        {
            if (Interlocked.CompareExchange(ref closing, 1, 0) != 0) return;
            if (!Lost && !lines.TryAdd("quit")) Lose("Backpressure");
            Volatile.Write(ref closing, 2);
            // The writer bounds each write and owned-process retirement; no capture/engine await depends on a host reply.
            if (!writer.Wait(4000)) Lose("RetirementTimeout");
            if (writer.IsCompleted) lines.Dispose();
        }

        private async Task WriteFrameAsync(byte[] frame)
        {
            await input.WriteAsync(frame, 0, frame.Length).ConfigureAwait(false);
            await input.FlushAsync().ConfigureAwait(false);
        }
    }
}