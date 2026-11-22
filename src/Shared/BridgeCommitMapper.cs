#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using VsCopilotChatVoice.Bridge;

namespace VsCopilotChatVoice.Gestures;

// Pure, fail-closed mapping from the passive metadata bridge's BridgeTarget to the commit policy's origin and target
// state. It reads no draft content, performs no native, UI, clipboard or send work, and is not wired into production.
// BridgeTarget already carries the content-free draft revision and epoch from the native observation, so no other
// observation type is needed here. Every unknown or unproven value resolves to the safer answer:
//   * identity or validity doubt, an invalidated epoch, a read-only chat or a transcript view => not reachable;
//   * trusted unknown => untrusted; responding unknown => responding (the policy then refuses with TargetBusy);
//   * draft emptiness unknown (the bridge has no text source) => the draft is treated as having text, which only
//     ever disables auto-send and never changes whether the guarded append runs.

internal enum DraftTextKnowledge { Unknown, Empty, HasText }

internal static class BridgeCommitMapper
{
    // A target with no valid identity cannot be an origin.
    internal static CommitOrigin? TryOrigin(BridgeTarget? target)
    {
        if (!IsValid(target)) return null;
        return new CommitOrigin(target!.SessionId, target.ClientId, target.Epoch);
    }

    // Exactly one snapshot entry must carry the origin's session, epoch and client; none or several is not a target.
    internal static BridgeTarget? Find(IEnumerable<BridgeTarget?>? snapshot, CommitOrigin origin)
    {
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        if (snapshot == null) return null;
        BridgeTarget? found = null;
        foreach (BridgeTarget? candidate in snapshot)
        {
            if (candidate == null || !Same(candidate, origin)) continue;
            if (found != null) return null;
            found = candidate;
        }
        return found;
    }

    internal static CommitTargetState ToState(BridgeTarget? target, CommitOrigin origin,
        DraftTextKnowledge text = DraftTextKnowledge.Unknown)
    {
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        if (target == null || !IsValid(target) || !Same(target, origin) || target.Status != "Observed" ||
            target.ReadOnly || target.Transcript)
            return Unreachable();
        return new CommitTargetState(true, origin, target.Trusted == true, target.Responding != false,
            target.Revision, text != DraftTextKnowledge.Empty);
    }

    internal static CommitTargetState Inspect(IEnumerable<BridgeTarget?>? snapshot, CommitOrigin origin,
        DraftTextKnowledge text = DraftTextKnowledge.Unknown) => ToState(Find(snapshot, origin), origin, text);

    internal static CommitTargetState Unreachable() => new CommitTargetState(false, null, false, true, 0, true);

    private static bool Same(BridgeTarget target, CommitOrigin origin) =>
        target.SessionId == origin.SessionId && target.Epoch == origin.Epoch &&
        string.Equals(target.ClientId, origin.ClientId, StringComparison.Ordinal);

    private static bool IsValid(BridgeTarget? target)
    {
        if (target == null) return false;
        try { target.Validate(); return true; }
        catch (InvalidDataException) { return false; }
    }
}
