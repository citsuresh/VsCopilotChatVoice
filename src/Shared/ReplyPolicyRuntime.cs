#nullable enable
using System;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Lifetime;
using VsCopilotChatVoice.Settings;

namespace VsCopilotChatVoice.History;

internal sealed class ReplyPolicyRuntime : IDisposable
{
    private readonly SingleThreadGuard thread = new SingleThreadGuard();
    private readonly SpeakerStateModel speaker;
    private readonly ReplyDeliveryAdapter delivery;
    private bool disposed;

    private ReplyPolicyRuntime(string preferenceRoot, string? solutionPath, CapturedConversationIdentity origin,
        IReplyPlaybackClock clock, ICompletedReplySource source, IReplyPlaybackReader reader, Action<ReplyDeliveryStatus> report)
    {
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (reader == null) throw new ArgumentNullException(nameof(reader));
        if (report == null) throw new ArgumentNullException(nameof(report));
        if (clock == null) throw new ArgumentNullException(nameof(clock));
        if (source.Origin == null || reader.Origin == null || !origin.Matches(source.Origin) || !origin.Matches(reader.Origin))
            throw new ArgumentException("All runtime ports must retain the same originating conversation.");
        speaker = new SpeakerStateModel(preferenceRoot, solutionPath, SpeakerPreferences.Create("1", preferenceRoot)!);
        Driver = ReplyPolicyDriver.Create("1", origin, clock, reader)!;
        thread.Enter();
        bool ready = false;
        try
        {
            Driver.SetSpeaker(speaker.State.Value);
            delivery = ReplyDeliveryAdapter.Create("1", origin, source, Driver.Receive, report)!;
            ready = true;
        }
        finally { if (!ready) Driver.Dispose(); }
    }

    internal static ReplyPolicyRuntime? Create(string? optIn, string preferenceRoot, string? solutionPath,
        CapturedConversationIdentity origin, IReplyPlaybackClock clock, ICompletedReplySource source,
        IReplyPlaybackReader reader, Action<ReplyDeliveryStatus> report) => optIn == "1" ?
        new ReplyPolicyRuntime(preferenceRoot, solutionPath, origin, clock, source, reader, report) : null;

    internal ReplyPolicyDriver Driver { get; }
    internal EffectiveSetting<bool> Speaker { get { ThrowIfDisposed(); return speaker.State; } }

    internal EffectiveSetting<bool> SetSpeaker(SettingOrigin scope, bool? enabled)
    {
        ThrowIfDisposed();
        EffectiveSetting<bool> state = speaker.Set(scope, enabled);
        Driver.SetSpeaker(state.Value);
        return state;
    }

    internal void RefreshSpeaker()
    {
        ThrowIfDisposed();
        speaker.Refresh();
        Driver.SetSpeaker(speaker.State.Value);
    }

    private void ThrowIfDisposed()
    {
        if (disposed) throw new ObjectDisposedException(nameof(ReplyPolicyRuntime));
    }

    public void Dispose()
    {
        thread.Enter();
        if (disposed) return;
        disposed = true;
        OwnedResourceCleanup.DisposeAll(delivery, Driver);
    }
}