namespace VsCopilotChatVoice.Monitor;

internal static class CompletedReplyAdmissionPolicy
{
    internal static bool CanDeliver(bool sawResponding, bool sawNewTurn, bool hasNewBodyIdentity) =>
        sawResponding || (sawNewTurn && hasNewBodyIdentity);
}
