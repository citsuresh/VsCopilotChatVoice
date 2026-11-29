#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace VsCopilotChatVoice.InputController;

internal interface ICaptureInsertion
{
    // autoSend: the user asked to send the dictated text after it is inserted (only into an empty composer, only when idle).
    Task<bool> PrepareAsync(long generation, long? window, bool autoSend, CancellationToken cancellation);
    // phase (optional) is called with "Sending" when the text is in the chat box and the send is about to be pressed.
    Task<bool> CompleteAsync(long generation, string transcript, CancellationToken cancellation, Func<bool> admitMutation, Action<string>? phase = null);
    Task CancelAsync(long generation);
    // The recording ended at the maximum length, so the sentence may be cut off: insert the text but never send it, whatever the
    // "send after inserting" choice was when recording started.
    Task SuppressSendAsync(long generation);
    // True while a failed insertion's transcript is retained for the user's explicit Copy/Dismiss decision.
    Task<bool> RecoveryPendingAsync(long generation);
}