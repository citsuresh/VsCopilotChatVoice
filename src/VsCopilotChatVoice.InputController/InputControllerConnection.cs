using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Ipc;

namespace VsCopilotChatVoice.InputController;

internal sealed class InputControllerConnection : IDisposable
{
    private readonly NamedPipeServerStream pipe;
    private readonly SemaphoreSlim writer = new SemaphoreSlim(1, 1);
    private readonly int owner;
    private readonly int peer = Process.GetCurrentProcess().Id;
    private int pending;
    private Guid session;
    private bool windowMetadata;
    private bool pillStyle;
    private bool levels;
    private readonly object levelLock = new object();
    private long levelGeneration;
    private int latestLevel;
    private bool levelPending, levelPump;
    private CancellationToken levelCancel;

    internal InputControllerConnection(int owner)
    {
        this.owner = owner;
        pipe = new NamedPipeServerStream(InputControllerProtocol.PipeName(owner), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, PipePeerIdentity.UserOnlySecurity());
    }

    internal async Task BindAsync(InputMessageKind capability, CancellationToken cancel, Action ready)
    {
        if (capability != InputMessageKind.Offline && capability != InputMessageKind.CaptureBackend &&
            capability != InputMessageKind.CaptureWindowMetadata && capability != InputMessageKind.CaptureLevels &&
            capability != InputMessageKind.CaptureWindowLevels && capability != InputMessageKind.CaptureWindowLevelsStyle) throw new ArgumentException("Invalid controller capability.");
        pillStyle = capability == InputMessageKind.CaptureWindowLevelsStyle;
        windowMetadata = capability == InputMessageKind.CaptureWindowMetadata || capability == InputMessageKind.CaptureWindowLevels || pillStyle;
        ready();
        using (cancel.Register(pipe.Dispose)) await pipe.WaitForConnectionAsync(cancel).ConfigureAwait(false);
        if (PipePeerIdentity.Client(pipe) != (uint)owner) throw new InvalidDataException("Input controller peer does not match its selected owner.");
        await InputControllerProtocol.WriteAsync(pipe, new InputMessage(capability, Guid.Empty, 0, peer), cancel).ConfigureAwait(false);
        InputMessage bind;
        using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(cancel))
        {
            handshake.CancelAfter(TimeSpan.FromSeconds(5));
            bind = await InputControllerProtocol.ReadAsync(pipe, handshake.Token).ConfigureAwait(false);
        }
        bool supportsLevels = capability == InputMessageKind.CaptureLevels || capability == InputMessageKind.CaptureWindowLevels || pillStyle;
        if ((bind.Kind != InputMessageKind.Bind && !(supportsLevels && bind.Kind == InputMessageKind.BindLevels)) || bind.Peer != owner)
            throw new InvalidDataException("Input controller binding is invalid.");
        levels = bind.Kind == InputMessageKind.BindLevels;
        levelCancel = cancel;
        session = bind.Session;
        await SendAsync(InputMessageKind.Bound, 0, cancel).ConfigureAwait(false);
    }

    internal async Task<InputMessage> ReadAsync(CancellationToken cancel)
    {
        InputMessage command = await InputControllerProtocol.ReadAsync(pipe, cancel).ConfigureAwait(false);
        if (command.Peer != owner || command.Session != session || ((command.WindowHandle.HasValue || command.AutoSend || command.LivePreview || command.RecordSeconds != 0 || command.ComputerAudio) && !windowMetadata) ||
            (command.Kind != InputMessageKind.Start && command.Kind != InputMessageKind.Stop && command.Kind != InputMessageKind.Cancel &&
             !(pillStyle && command.Kind == InputMessageKind.PillStyle)))
            throw new InvalidDataException("Input controller command or origin is invalid.");
        return command;
    }

    internal async Task SendAsync(InputMessageKind kind, long generation, CancellationToken cancel)
    {
        if (kind == InputMessageKind.Stopped || kind == InputMessageKind.Cancelled || kind == InputMessageKind.Complete || kind == InputMessageKind.Failed)
            EndLevels(generation);
        if (Interlocked.Increment(ref pending) > 16)
        {
            Interlocked.Decrement(ref pending);
            throw new IOException("Input controller response queue is full.");
        }
        try
        {
            await writer.WaitAsync(cancel).ConfigureAwait(false);
            try { await InputControllerProtocol.WriteAsync(pipe, new InputMessage(kind, session, generation, peer), cancel).ConfigureAwait(false); }
            finally { writer.Release(); }
        }
        finally { Interlocked.Decrement(ref pending); }
    }

    internal void BeginLevels(long generation)
    {
        lock (levelLock) { levelGeneration = generation; levelPending = false; }
    }

    internal void EndLevels(long generation)
    {
        lock (levelLock) { if (levelGeneration == generation) { levelGeneration = 0; levelPending = false; } }
    }

    // One latest-value slot and one writer task: microphone callbacks never wait for pipe backpressure.
    internal void PublishLevel(long generation, double level)
    {
        if (!levels || double.IsNaN(level) || double.IsInfinity(level)) return;
        lock (levelLock)
        {
            if (levelGeneration != generation) return;
            latestLevel = (int)Math.Round(Math.Max(0, Math.Min(1, level)) * 1000);
            levelPending = true;
            if (levelPump) return;
            levelPump = true;
            _ = Task.Run(PumpLevelsAsync);
        }
    }

    private async Task PumpLevelsAsync()
    {
        try
        {
            while (true)
            {
                await Task.Delay(50, levelCancel).ConfigureAwait(false);
                await writer.WaitAsync(levelCancel).ConfigureAwait(false);
                try
                {
                    InputMessage message;
                    lock (levelLock)
                    {
                        if (!levelPending || levelGeneration == 0) { levelPump = false; return; }
                        message = new InputMessage(InputMessageKind.Level, session, levelGeneration, peer, null, latestLevel);
                        levelPending = false;
                    }
                    await InputControllerProtocol.WriteAsync(pipe, message, levelCancel).ConfigureAwait(false);
                }
                finally { writer.Release(); }
            }
        }
        catch (Exception error) when (error is IOException || error is ObjectDisposedException || error is OperationCanceledException)
        {
            lock (levelLock) { levelGeneration = 0; levelPending = false; levelPump = false; }
            pipe.Dispose(); // A failed telemetry channel retires the same capture connection, never an unobserved task.
        }
    }

    public void Dispose()
    {
        lock (levelLock) { levelGeneration = 0; levelPending = false; }
        pipe.Dispose();
    }
}