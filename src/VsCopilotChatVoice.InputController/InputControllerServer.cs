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
        using var connection = new InputControllerConnection(owner);
        await connection.BindAsync(InputMessageKind.Offline, cancel, ready).ConfigureAwait(false);
        long active = 0, last = 0;
        while (!cancel.IsCancellationRequested)
        {
            InputMessage command = await connection.ReadAsync(cancel).ConfigureAwait(false);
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
            await connection.SendAsync(answer, command.Generation, cancel).ConfigureAwait(false);
            if (answer == InputMessageKind.Stopped)
                await connection.SendAsync(InputMessageKind.Complete, command.Generation, cancel).ConfigureAwait(false);
        }
    }
}