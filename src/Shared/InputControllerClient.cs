#nullable enable
using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Ipc;

namespace VsCopilotChatVoice.Input;

internal sealed class InputControllerClient : IDisposable
{
    // Cover the external backend's 30-second capture and 600-second engine limit, including cleanup.
    private const int CaptureCompletionSeconds = 640;
    private const int TranscriptionCompletionSeconds = 610;
    private readonly int owner;
    private readonly Action<InputMessage> received;
    private readonly Action<bool> connectionChanged;
    private readonly Action<Exception> failed;
    private readonly bool captureBackend;
    private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    private readonly SemaphoreSlim writer = new SemaphoreSlim(1, 1);
    private NamedPipeClientStream? pipe;
    private int pendingWrites;
    private int server;
    private volatile bool disposed;
    private volatile bool connected;
    private bool windowMetadata;
    private bool levels;
    internal bool SupportsPillStyle { get; private set; }
    private long levelGeneration;
    private readonly object pendingLock = new object();
    private readonly Dictionary<(InputMessageKind, long), long> awaiting = new Dictionary<(InputMessageKind, long), long>();
    private CancellationTokenSource? responses;
    internal Guid Session { get; } = Guid.NewGuid();
    internal bool Connected => connected;

    internal InputControllerClient(int owner, Action<InputMessage> received, Action<bool> connectionChanged, Action<Exception> failed,
        bool captureBackend = false)
    {
        this.owner = owner > 0 ? owner : throw new ArgumentOutOfRangeException(nameof(owner));
        this.received = received ?? throw new ArgumentNullException(nameof(received));
        this.connectionChanged = connectionChanged ?? throw new ArgumentNullException(nameof(connectionChanged));
        this.failed = failed ?? throw new ArgumentNullException(nameof(failed));
        this.captureBackend = captureBackend;
    }

    internal async Task RunAsync()
    {
        if (disposed) throw new ObjectDisposedException(nameof(InputControllerClient));
        if (pipe != null) throw new InvalidOperationException("Input controller connection already active.");
        using var current = new NamedPipeClientStream(".", InputControllerProtocol.PipeName(owner), PipeDirection.InOut, PipeOptions.Asynchronous);
        using var responseTimeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        pipe = current;
        try
        {
            await current.ConnectAsync(1000, lifetime.Token).ConfigureAwait(false);
            server = checked((int)PipePeerIdentity.Server(current));
            using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token))
            {
                handshake.CancelAfter(TimeSpan.FromSeconds(5));
                InputMessage hello = await InputControllerProtocol.ReadAsync(current, handshake.Token).ConfigureAwait(false);
                if (!(captureBackend ? hello.Kind == InputMessageKind.CaptureBackend || hello.Kind == InputMessageKind.CaptureWindowMetadata ||
                    hello.Kind == InputMessageKind.CaptureLevels || hello.Kind == InputMessageKind.CaptureWindowLevels || hello.Kind == InputMessageKind.CaptureWindowLevelsStyle :
                    hello.Kind == InputMessageKind.Offline) || hello.Peer != server)
                    throw new InvalidDataException(captureBackend ? "An explicit capture input controller is required." : "An explicit offline input controller is required.");
                SupportsPillStyle = hello.Kind == InputMessageKind.CaptureWindowLevelsStyle;
                windowMetadata = hello.Kind == InputMessageKind.CaptureWindowMetadata || hello.Kind == InputMessageKind.CaptureWindowLevels || SupportsPillStyle;
                levels = hello.Kind == InputMessageKind.CaptureLevels || hello.Kind == InputMessageKind.CaptureWindowLevels || SupportsPillStyle;
                await InputControllerProtocol.WriteAsync(current, new InputMessage(levels ? InputMessageKind.BindLevels : InputMessageKind.Bind, Session, 0, owner), handshake.Token).ConfigureAwait(false);
                InputMessage bound = await InputControllerProtocol.ReadAsync(current, handshake.Token).ConfigureAwait(false);
                if (bound.Kind != InputMessageKind.Bound || bound.Session != Session || bound.Peer != server)
                    throw new InvalidDataException("Input controller binding was not acknowledged.");
            }
            lock (pendingLock) responses = responseTimeout;
            connected = true;
            connectionChanged(true);
            while (!lifetime.IsCancellationRequested)
            {
                InputMessage message = await InputControllerProtocol.ReadAsync(current, responseTimeout.Token).ConfigureAwait(false);
                if (message.Session != Session || message.Peer != server ||
                    (message.Kind != InputMessageKind.Ready && message.Kind != InputMessageKind.Stopped &&
                     message.Kind != InputMessageKind.Complete && message.Kind != InputMessageKind.Cancelled && message.Kind != InputMessageKind.Ignored &&
                     !(captureBackend && message.Kind == InputMessageKind.Failed) && !(levels && message.Kind == InputMessageKind.Level)))
                    throw new InvalidDataException("Unexpected input controller acknowledgement.");
                if (message.Kind == InputMessageKind.Level)
                {
                    lock (pendingLock) { if (message.Generation != levelGeneration) continue; }
                    received(message);
                    continue; // Telemetry must never acknowledge a command or extend its deadline.
                }
                lock (pendingLock)
                {
                    if (captureBackend)
                    {
                        if (message.Kind == InputMessageKind.Ready && awaiting.Remove((InputMessageKind.Start, message.Generation)))
                        {
                            awaiting[(InputMessageKind.Complete, message.Generation)] = Stopwatch.GetTimestamp() + CaptureCompletionSeconds * Stopwatch.Frequency;
                            if (!awaiting.ContainsKey((InputMessageKind.Stop, message.Generation)) && !awaiting.ContainsKey((InputMessageKind.Cancel, message.Generation)))
                                levelGeneration = message.Generation;
                        }
                        else if (message.Kind == InputMessageKind.Stopped)
                        {
                            awaiting.Remove((InputMessageKind.Stop, message.Generation));
                            if (awaiting.ContainsKey((InputMessageKind.Complete, message.Generation)))
                                awaiting[(InputMessageKind.Complete, message.Generation)] = Stopwatch.GetTimestamp() + TranscriptionCompletionSeconds * Stopwatch.Frequency;
                        }
                        else if (message.Kind == InputMessageKind.Complete || message.Kind == InputMessageKind.Failed || message.Kind == InputMessageKind.Cancelled)
                        {
                            awaiting.Remove((InputMessageKind.Start, message.Generation));
                            awaiting.Remove((InputMessageKind.Stop, message.Generation));
                            awaiting.Remove((InputMessageKind.Cancel, message.Generation));
                            awaiting.Remove((InputMessageKind.Complete, message.Generation));
                        }
                        else if (message.Kind == InputMessageKind.Ignored)
                        {
                            awaiting.Remove((InputMessageKind.Start, message.Generation));
                            awaiting.Remove((InputMessageKind.Stop, message.Generation));
                            awaiting.Remove((InputMessageKind.Cancel, message.Generation));
                        }
                        if (message.Kind != InputMessageKind.Ready && message.Generation == levelGeneration) levelGeneration = 0;
                    }
                    else if (message.Kind == InputMessageKind.Ready) awaiting.Remove((InputMessageKind.Start, message.Generation));
                    else if (message.Kind == InputMessageKind.Complete) awaiting.Remove((InputMessageKind.Stop, message.Generation));
                    else if (message.Kind == InputMessageKind.Cancelled) awaiting.Remove((InputMessageKind.Cancel, message.Generation));
                    else if (message.Kind == InputMessageKind.Ignored)
                    {
                        awaiting.Remove((InputMessageKind.Start, message.Generation));
                        awaiting.Remove((InputMessageKind.Stop, message.Generation));
                        awaiting.Remove((InputMessageKind.Cancel, message.Generation));
                    }
                    SetResponseDeadline();
                }
                received(message);
            }
        }
        catch (OperationCanceledException error) { if (!lifetime.IsCancellationRequested) failed(new TimeoutException("Input controller acknowledgement timed out.", error)); }
        catch (IOException error) { if (!disposed) failed(error); }
        catch (InvalidDataException error) when (captureBackend) { if (!disposed) failed(error); }
        catch (TimeoutException error) { if (!disposed) failed(error); }
        catch (Win32Exception error) { if (!disposed) failed(error); }
        catch (UnauthorizedAccessException error) { if (!disposed) failed(error); }
        catch (ObjectDisposedException error) { if (!disposed) failed(error); }
        finally
        {
            connected = false;
            lock (pendingLock) { responses = null; awaiting.Clear(); levelGeneration = 0; }
            pipe = null;
            connectionChanged(false);
        }
    }

    internal Task SendAsync(InputMessageKind kind, long generation) => SendAsync(kind, generation, null);

    internal Task SendAsync(InputMessageKind kind, long generation, long? windowHandle) => SendAsync(kind, generation, windowHandle, false);

    // autoSend (Start only, and only with the origin window) carries the user's "send after inserting" choice to the controller.
    internal Task SendAsync(InputMessageKind kind, long generation, long? windowHandle, bool autoSend) => SendAsync(kind, generation, windowHandle, autoSend, false);

    // livePreview (Start only, with the origin window) asks the controller to show an interim transcript on the pill.
    internal Task SendAsync(InputMessageKind kind, long generation, long? windowHandle, bool autoSend, bool livePreview) => SendAsync(kind, generation, windowHandle, autoSend, livePreview, 0);

    // recordSeconds (Start only, with the origin window; 0 = none) is the user's longest allowed recording.
    internal Task SendAsync(InputMessageKind kind, long generation, long? windowHandle, bool autoSend, bool livePreview, int recordSeconds) =>
        SendAsync(kind, generation, windowHandle, autoSend, livePreview, recordSeconds, false);

    // computerAudio (Start only, with the origin window) asks the controller to record the computer's own audio instead of the microphone.
    internal async Task SendAsync(InputMessageKind kind, long generation, long? windowHandle, bool autoSend, bool livePreview, int recordSeconds, bool computerAudio)
    {
        if (computerAudio && (kind != InputMessageKind.Start || !windowHandle.HasValue))
            throw new ArgumentException("A recording source requires a Start frame with a window handle.", nameof(computerAudio));
        if (recordSeconds != 0 && (kind != InputMessageKind.Start || !windowHandle.HasValue))
            throw new ArgumentException("A recording limit requires a Start frame with a window handle.", nameof(recordSeconds));
        if (kind != InputMessageKind.Start && kind != InputMessageKind.Stop && kind != InputMessageKind.Cancel)
            throw new ArgumentException("Only lifecycle commands may be sent.", nameof(kind));
        if (windowHandle.HasValue && (kind != InputMessageKind.Start || windowHandle.Value <= 0))
            throw new ArgumentException("Window metadata requires a positive Start handle.", nameof(windowHandle));
        if (autoSend && (kind != InputMessageKind.Start || !windowHandle.HasValue))
            throw new ArgumentException("Send metadata requires a Start frame with a window handle.", nameof(autoSend));
        if (livePreview && (kind != InputMessageKind.Start || !windowHandle.HasValue))
            throw new ArgumentException("Preview metadata requires a Start frame with a window handle.", nameof(livePreview));
        var message = new InputMessage(kind, Session, generation, owner, windowMetadata ? windowHandle : null, null, windowMetadata && autoSend, windowMetadata && livePreview, windowMetadata ? recordSeconds : 0, windowMetadata && computerAudio);
        if (Interlocked.Increment(ref pendingWrites) > 16)
        {
            Interlocked.Decrement(ref pendingWrites);
            throw new InvalidOperationException("Input controller command queue is full.");
        }
        try
        {
            await writer.WaitAsync(lifetime.Token).ConfigureAwait(false);
            try
            {
                NamedPipeClientStream current = pipe ?? throw new IOException("Input controller unavailable.");
                if (!Connected) throw new IOException("Input controller unavailable.");
                lock (pendingLock)
                {
                    if (kind == InputMessageKind.Stop || kind == InputMessageKind.Cancel) levelGeneration = 0;
                    if (awaiting.Count >= 16 && !awaiting.ContainsKey((kind, generation)))
                        throw new InvalidOperationException("Input controller acknowledgement queue is full.");
                    // Start is answered only after the controller has prepared the chat (a UI Automation read that can legitimately take
                    // many seconds, bounded by the controller's own 20 s limit), so it gets a longer deadline than the other commands.
                    // Waiting only 5 s abandoned the start while the controller was still working (seen live: the pill flashed and closed).
                    if (!awaiting.ContainsKey((kind, generation)))
                        awaiting.Add((kind, generation), Stopwatch.GetTimestamp() + (kind == InputMessageKind.Start ? StartAnswerSeconds : 5) * Stopwatch.Frequency);
                    SetResponseDeadline();
                }
                await InputControllerProtocol.WriteAsync(current, message, lifetime.Token).ConfigureAwait(false);
            }
            finally { writer.Release(); }
        }
        finally { Interlocked.Decrement(ref pendingWrites); }
    }

    internal const int StartAnswerSeconds = 25;

    internal async Task SendPillStyleAsync(InputPillStyle style)
    {
        if (style == null) throw new ArgumentNullException(nameof(style));
        if (!SupportsPillStyle) throw new InvalidOperationException("The input controller does not support live pill appearance.");
        if (Interlocked.Increment(ref pendingWrites) > 16)
        {
            Interlocked.Decrement(ref pendingWrites);
            throw new InvalidOperationException("Input controller command queue is full.");
        }
        try
        {
            await writer.WaitAsync(lifetime.Token).ConfigureAwait(false);
            try
            {
                NamedPipeClientStream current = pipe ?? throw new IOException("Input controller unavailable.");
                if (!Connected) throw new IOException("Input controller unavailable.");
                await InputControllerProtocol.WriteAsync(current, new InputMessage(InputMessageKind.PillStyle, Session, 0, owner, null, pillStyle: style), lifetime.Token).ConfigureAwait(false);
            }
            finally { writer.Release(); }
        }
        finally { Interlocked.Decrement(ref pendingWrites); }
    }

    private void SetResponseDeadline()
    {
        if (responses == null) return;
        if (awaiting.Count == 0) { responses.CancelAfter(Timeout.Infinite); return; }
        long first = long.MaxValue;
        foreach (long deadline in awaiting.Values) if (deadline < first) first = deadline;
        responses.CancelAfter(Math.Max(1, (int)Math.Ceiling((first - Stopwatch.GetTimestamp()) * 1000.0 / Stopwatch.Frequency)));
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        lifetime.Cancel();
        pipe?.Dispose();
    }
}