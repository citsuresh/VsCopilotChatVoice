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

    internal InputControllerConnection(int owner)
    {
        this.owner = owner;
        pipe = new NamedPipeServerStream(InputControllerProtocol.PipeName(owner), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, PipePeerIdentity.UserOnlySecurity());
    }

    internal async Task BindAsync(InputMessageKind capability, CancellationToken cancel, Action ready)
    {
        if (capability != InputMessageKind.Offline && capability != InputMessageKind.CaptureBackend &&
            capability != InputMessageKind.CaptureWindowMetadata) throw new ArgumentException("Invalid controller capability.");
        windowMetadata = capability == InputMessageKind.CaptureWindowMetadata;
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
        if (bind.Kind != InputMessageKind.Bind || bind.Peer != owner) throw new InvalidDataException("Input controller binding is invalid.");
        session = bind.Session;
        await SendAsync(InputMessageKind.Bound, 0, cancel).ConfigureAwait(false);
    }

    internal async Task<InputMessage> ReadAsync(CancellationToken cancel)
    {
        InputMessage command = await InputControllerProtocol.ReadAsync(pipe, cancel).ConfigureAwait(false);
        if (command.Peer != owner || command.Session != session || (command.WindowHandle.HasValue && !windowMetadata) ||
            (command.Kind != InputMessageKind.Start && command.Kind != InputMessageKind.Stop && command.Kind != InputMessageKind.Cancel))
            throw new InvalidDataException("Input controller command or origin is invalid.");
        return command;
    }

    internal async Task SendAsync(InputMessageKind kind, long generation, CancellationToken cancel)
    {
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

    public void Dispose() => pipe.Dispose();
}