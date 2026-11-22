using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Ipc;
using VsCopilotChatVoice.Input;

namespace VsCopilotChatVoice.InputController;

// Slice 1 is explicitly offline: it cannot open audio, load an engine or carry text.
internal static class InputControllerServer
{
    internal static async Task RunAsync(int owner, CancellationToken cancel, Action ready)
    {
        using var pipe = new NamedPipeServerStream(InputControllerProtocol.PipeName(owner), PipeDirection.InOut, 1,
            PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, PipePeerIdentity.UserOnlySecurity());
        ready();
        await pipe.WaitForConnectionAsync(cancel).ConfigureAwait(false);
        if (PipePeerIdentity.Client(pipe) != (uint)owner)
            throw new InvalidDataException("Input controller peer does not match its selected owner.");
        int server = Process.GetCurrentProcess().Id;
        await InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Offline, Guid.Empty, 0, server), cancel).ConfigureAwait(false);
        InputMessage bind;
        using (var handshake = CancellationTokenSource.CreateLinkedTokenSource(cancel))
        {
            handshake.CancelAfter(TimeSpan.FromSeconds(5));
            bind = await InputControllerProtocol.ReadAsync(pipe, handshake.Token).ConfigureAwait(false);
        }
        if (bind.Kind != InputMessageKind.Bind || bind.Peer != owner)
            throw new InvalidDataException("Input controller binding is invalid.");
        await InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Bound, bind.Session, 0, server), cancel).ConfigureAwait(false);
        long active = 0, last = 0;
        while (!cancel.IsCancellationRequested)
        {
            InputMessage command = await InputControllerProtocol.ReadAsync(pipe, cancel).ConfigureAwait(false);
            if (command.Peer != owner || command.Session != bind.Session)
                throw new InvalidDataException("Input controller origin changed.");
            InputMessageKind answer;
            switch (command.Kind)
            {
                case InputMessageKind.Start when active == 0 && command.Generation > last:
                    active = last = command.Generation;
                    answer = InputMessageKind.Ready;
                    break;
                case InputMessageKind.Stop when command.Generation == active:
                    active = 0;
                    answer = InputMessageKind.Stopped;
                    break;
                case InputMessageKind.Cancel when command.Generation == active:
                    active = 0;
                    answer = InputMessageKind.Cancelled;
                    break;
                case InputMessageKind.Start:
                case InputMessageKind.Stop:
                case InputMessageKind.Cancel:
                    answer = InputMessageKind.Ignored;
                    break;
                default:
                    throw new InvalidDataException("Unexpected input controller command.");
            }
            await InputControllerProtocol.WriteAsync(pipe, new InputMessage(answer, bind.Session, command.Generation, server), cancel).ConfigureAwait(false);
            if (answer == InputMessageKind.Stopped)
                await InputControllerProtocol.WriteAsync(pipe, new InputMessage(InputMessageKind.Complete, bind.Session, command.Generation, server), cancel).ConfigureAwait(false);
        }
    }
}