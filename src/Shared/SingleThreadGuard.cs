#nullable enable
using System;
using System.Threading;

namespace VsCopilotChatVoice.Gestures;

// Bind on first use, not construction, so ownership can be handed to its dispatcher.
internal sealed class SingleThreadGuard
{
    private int owner;

    internal void Enter()
    {
        int current = Environment.CurrentManagedThreadId;
        int bound = Interlocked.CompareExchange(ref owner, current, 0);
        if (bound != 0 && bound != current)
            throw new InvalidOperationException("This object is bound to one thread; serialize all calls on its dispatcher.");
    }
}