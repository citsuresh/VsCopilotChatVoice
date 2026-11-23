#nullable enable
using System;
using System.Threading;

namespace VsCopilotChatVoice.Gestures;

internal interface IUiaInputClicker
{
    bool Click(IUiaElement identifiedInput, IntPtr window, int ownerProcessId);
}

internal interface IUiaInputFocuser
{
    UiaProviderRefusal Focus(IUiaElement identifiedInput, string runtimeKey, IntPtr window,
        int ownerProcessId, long processStartTicks, CancellationToken cancellation);
}

// The click mechanism is injected; all target/focus checks are exercised without native input.
internal sealed class UiaGuardedInputFocuser : IUiaInputFocuser
{
    private readonly IUiaDesktop desktop;
    private readonly IUiaInputClicker clicker;
    internal UiaGuardedInputFocuser(IUiaDesktop desktop, IUiaInputClicker clicker)
    {
        this.desktop = desktop ?? throw new ArgumentNullException(nameof(desktop));
        this.clicker = clicker ?? throw new ArgumentNullException(nameof(clicker));
    }

    public UiaProviderRefusal Focus(IUiaElement input, string key, IntPtr window, int owner, long start,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        UiaProviderRefusal reason = Check(input, key, window, owner, start);
        if (reason != UiaProviderRefusal.None) return reason;
        if (!input.HasKeyboardFocus)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!clicker.Click(input, window, owner)) return UiaProviderRefusal.NotFocused;
        }
        reason = Check(input, key, window, owner, start);
        return reason != UiaProviderRefusal.None ? reason : input.HasKeyboardFocus ?
            UiaProviderRefusal.None : UiaProviderRefusal.NotFocused;
    }

    private UiaProviderRefusal Check(IUiaElement input, string key, IntPtr window, int owner, long start)
    {
        if (!desktop.TryGetWindowOwner(window, out int pid)) return UiaProviderRefusal.WindowGone;
        if (pid != owner) return UiaProviderRefusal.OwnerPidMismatch;
        if (!desktop.TryGetProcessStartTicks(pid, out long ticks) || ticks != start) return UiaProviderRefusal.OwnerProcessChanged;
        if (desktop.ForegroundWindow() != window) return UiaProviderRefusal.ForegroundChanged;
        if (input.RuntimeKey != key) return UiaProviderRefusal.ElementChanged;
        if (input.IsOffscreen || input.IsPassword) return UiaProviderRefusal.ElementHidden;
        return input.IsEnabled ? UiaProviderRefusal.None : UiaProviderRefusal.NotEnabled;
    }
}