#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace VsCopilotChatVoice.InputController;

internal interface ICaptureInsertion
{
    Task<bool> PrepareAsync(long generation, long? window, CancellationToken cancellation);
    Task<bool> CompleteAsync(long generation, string transcript, CancellationToken cancellation, Func<bool> admitMutation);
    Task CancelAsync(long generation);
}