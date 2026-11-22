#nullable enable
using System;

namespace VsCopilotChatVoice.Pill;

// Pure, UI-free sampler that feeds a live microphone level into the pill model while a request is Listening. The host owns the
// timer and the level source (an external capture session); this type owns only the cadence and the safety rules, so it can be
// tested without audio, a window or a clock.
//
// Poll reports "sampled" separately from "changed": the waveform is a history of one bar per sample, so a steady level must still
// advance it once per sample even though the model's level did not change. The poller ends itself when the request is no longer
// the Listening one, and a failing source ends it without exposing the exception text (Faulted is the only signal).
internal sealed class PillLevelPoller
{
    internal const long DefaultIntervalMilliseconds = 50;

    private readonly PillModel model;
    private readonly Func<double> source;
    private readonly long intervalMilliseconds;
    private Guid requestId;
    private long lastSampleAt;

    internal PillLevelPoller(PillModel model, Func<double> source, long intervalMilliseconds = DefaultIntervalMilliseconds)
    {
        if (model == null) throw new ArgumentNullException(nameof(model));
        if (source == null) throw new ArgumentNullException(nameof(source));
        if (intervalMilliseconds < 1) throw new ArgumentOutOfRangeException(nameof(intervalMilliseconds));
        this.model = model;
        this.source = source;
        this.intervalMilliseconds = intervalMilliseconds;
    }

    internal bool IsActive => requestId != Guid.Empty;
    internal Guid RequestId => requestId;
    // True after the level source threw; cleared by the next Begin.
    internal bool Faulted { get; private set; }

    // Start sampling for a request. The first Poll after Begin samples immediately.
    internal void Begin(Guid requestId)
    {
        if (requestId == Guid.Empty) throw new ArgumentException("A request id is required.", nameof(requestId));
        this.requestId = requestId;
        Faulted = false;
        lastSampleAt = long.MinValue;
    }

    internal void End() => requestId = Guid.Empty;

    // Takes one sample when due. Returns true when a sample was taken (the host re-renders and advances the waveform), and
    // reports through changed whether the model's level value differs from before.
    internal bool Poll(long now, out bool changed)
    {
        changed = false;
        if (!IsActive) return false;
        PillPresentation current = model.Current;
        if (current.State != PillState.Listening || current.RequestId != requestId)
        {
            End();
            return false;
        }
        // A clock that moved backwards counts as due, so a sample is never delayed by more than one interval.
        if (lastSampleAt != long.MinValue && now >= lastSampleAt && now - lastSampleAt < intervalMilliseconds) return false;
        double level;
        try
        {
            level = source();
        }
        catch (Exception)
        {
            Faulted = true;
            End();
            return false;
        }
        lastSampleAt = now;
        changed = model.Level(requestId, level);
        return true;
    }
}
