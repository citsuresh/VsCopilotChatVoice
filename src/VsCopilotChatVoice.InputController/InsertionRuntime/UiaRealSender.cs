#nullable enable
using System;
using System.Windows.Automation;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.Gestures
{
    // The one place that presses a chat button. It is reachable only through UiaChatProvider.InvokeSend, which re-verifies the
    // whole composer and chat state in the same STA operation and only ever hands it the single visible Send button.
    internal sealed partial class UiaRealElement : IUiaSendButton
    {
        public void Invoke()
        {
            try
            {
                if (!element.TryGetCurrentPattern(InvokePattern.Pattern, out object? pattern))
                    throw new InvalidOperationException("The Send button no longer supports Invoke.");
                ((InvokePattern)pattern).Invoke();
            }
            catch (ElementNotAvailableException) { throw new UiaElementStaleException(); }
        }
    }
}

namespace VsCopilotChatVoice.InputController
{
    // The guard-declaring sender the insertion helper requires. Send is attempted at most once by the helper (never retried).
    internal sealed class UiaProviderSendInvoker : IUiaSendInvoker
    {
        private readonly UiaChatProvider provider;

        internal UiaProviderSendInvoker(UiaChatProvider provider) =>
            this.provider = provider ?? throw new ArgumentNullException(nameof(provider));

        // The provider re-checks identity, focus, idle state, the verified revision and the single Send button inside the press itself.
        public bool EnforcesMutationBoundaryGuard => true;

        public SendStatus Send(UiaMutationGuard guard) => provider.InvokeSend(guard);
    }
}
