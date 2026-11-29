#nullable enable
using System;

namespace VsCopilotChatVoice.Pill;

// What the host draws on. PillWindow implements it; tests use a fake. Hide must be safe to call at any time.
internal interface IPillSurface
{
    void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform);
    void Hide();
}

// Pure, UI-free controller for the external pill host process. It owns the pill model and the level poller, turns every
// state change and every level sample into one render on the surface, and fails safe: if the placement source, the level
// source or the surface throws, the pill is hidden, the model is shut down and Faulted becomes true so the host can exit.
// Nothing here reads a clock, a window or a microphone: the host passes `now` (monotonic milliseconds), the textbox
// measurements (placement source) and the level source. Call everything on the host's single dispatcher thread.
//
// The placement source returns the chat prompt textbox measurements (anchor = the textbox bounds only, never the whole
// tool window), or null when the textbox cannot be measured, which hides the pill. The controller fills in the pill size
// for the state being shown, so a compact Listening pill and a wider message pill are both centred on the textbox.
internal sealed class PillHostController
{
    private readonly IPillSurface surface;
    private readonly Func<PillPlacementInput?> placementSource;
    private readonly Func<PillState, double> widthDipFor;
    private readonly double heightDip;
    // Size while an interim transcript is shown (0 = not supported by this surface: the preview is then never drawn larger).
    private readonly double previewWidthDip, previewHeightDip;
    // Optional content-free diagnostics (state and reason names only), written once per change so a hidden pill can be explained.
    private readonly Action<string>? trace;
    private string lastTrace = "";
    internal const double MinimumShrunkWidthDip = 150;
    internal const double MinimumListeningWidthDip = 100;

    private void Note(string message)
    {
        if (trace == null || message == lastTrace) return;
        lastTrace = message;
        try { trace(message); }
        catch (Exception) { }
    }
    private PillAppearanceResult appearance;
    // The last requested look, kept so a High Contrast change can be re-resolved without a new style command.
    private string? styleColor;
    private double styleOpacity = PillAppearance.DefaultOpacity;
    private bool highContrast;
    private readonly PillModel model = new PillModel();
    private readonly PillLevelPoller poller;
    // Optional: true when another window covers the final pill rectangle (the textbox poll only samples inside the textbox, so
    // a window covering just the overhang or the strip above it would otherwise leave the topmost pill floating over it).
    private readonly Func<PillRect, bool>? boundsCovered;

    internal PillHostController(IPillSurface surface, Func<PillPlacementInput?> placementSource, Func<double> levelSource,
        PillAppearanceResult appearance, Func<PillState, double> widthDipFor, double heightDip,
        long levelIntervalMilliseconds = PillLevelPoller.DefaultIntervalMilliseconds, Func<PillRect, bool>? boundsCovered = null,
        double previewWidthDip = 0, double previewHeightDip = 0, Action<string>? trace = null)
    {
        this.trace = trace;
        this.previewWidthDip = previewWidthDip;
        this.previewHeightDip = previewHeightDip;
        this.boundsCovered = boundsCovered;
        this.surface = surface ?? throw new ArgumentNullException(nameof(surface));
        this.placementSource = placementSource ?? throw new ArgumentNullException(nameof(placementSource));
        if (levelSource == null) throw new ArgumentNullException(nameof(levelSource));
        this.appearance = appearance ?? throw new ArgumentNullException(nameof(appearance));
        highContrast = appearance.UseSystemColors;
        this.widthDipFor = widthDipFor ?? throw new ArgumentNullException(nameof(widthDipFor));
        this.heightDip = heightDip;
        poller = new PillLevelPoller(model, levelSource, levelIntervalMilliseconds);
    }

    internal PillPresentation Current => model.Current;
    // The smoothed level for other consumers (the toolbar mic button) as a plain value; zero unless Listening.
    internal double Level => model.Current.State == PillState.Listening ? model.Current.Level : 0;
    // True after a failure or Shutdown: the pill is hidden for good and the host should exit.
    internal bool Faulted { get; private set; }

    internal bool Start(Guid requestId, PillHint hint, long now) => Apply(model.Start(requestId, hint, now), false);

    // Capture is actually ready: start sampling the level.
    internal bool Ready(Guid requestId)
    {
        if (Faulted) return false;
        bool changed = model.Ready(requestId);
        if (changed) poller.Begin(requestId);
        return Apply(changed, false);
    }

    internal bool Transcribing(Guid requestId) => Leave(model.Transcribing(requestId));
    internal bool Sending(Guid requestId) => Apply(!Faulted && model.Sending(requestId), false);
    internal bool WaitingForWindow(Guid requestId) => Apply(!Faulted && model.WaitingForWindow(requestId), false);
    internal bool LimitReached(Guid requestId) => Apply(!Faulted && model.LimitReached(requestId), false);
    // A newer interim transcript for the Listening request; redrawn without advancing the waveform.
    internal bool Preview(Guid requestId, string? text) => Apply(!Faulted && model.Preview(requestId, text), false);
    internal bool Committing(Guid requestId) => Leave(model.Committing(requestId));
    internal bool Complete(Guid requestId) => Leave(model.Complete(requestId));
    internal bool Inserted(Guid requestId) => Leave(model.Inserted(requestId));
    internal bool TranscriptionComplete(Guid requestId, long now) => Leave(model.TranscriptionComplete(requestId, now));
    internal bool Cancel(Guid requestId, long now) => Leave(model.Cancel(requestId, now));
    internal bool Fail(Guid requestId, PillFailure failure, long now) => Leave(model.Fail(requestId, failure, now));
    internal bool ClipboardCopied(Guid requestId, long now) => Leave(model.ClipboardCopied(requestId, now));
    internal bool Reject(PillFailure failure, long now) => Leave(model.Reject(failure, now));
    internal bool Abandon() => Leave(model.Abandon());

    // The host calls this on its timer: ends expired notices and takes one level sample when due, drawing once per sample so
    // the waveform advances one bar per sample. Returns true when something was drawn.
    internal bool Tick(long now)
    {
        if (Faulted) return false;
        bool expired = model.Tick(now);
        bool sampled = poller.Poll(now, out _);
        if (poller.Faulted) return Fault();
        // While the microphone is starting the pill shows an animated dot wave, so it redraws (and advances) on every tick.
        bool starting = model.Current.State == PillState.Starting;
        if (!sampled && !expired && !starting) return false;
        Render(advanceWaveform: sampled || starting);
        return !Faulted;
    }

    // Changes the pill look (colour text or null for the default, opacity) and redraws. High Contrast still wins.
    internal bool SetStyle(string? colorText, double opacity, bool highContrast)
    {
        if (Faulted) return false;
        styleColor = colorText;
        styleOpacity = opacity;
        this.highContrast = highContrast;
        appearance = PillAppearance.Resolve(colorText, opacity, highContrast);
        Render(advanceWaveform: false);
        return !Faulted;
    }

    // The system High Contrast state changed while running: switch between system colours and the saved look, redrawing only on a change.
    internal bool SetHighContrast(bool on)
    {
        if (Faulted) return false;
        if (on == highContrast) return true;
        highContrast = on;
        appearance = PillAppearance.Resolve(styleColor, styleOpacity, on);
        Render(advanceWaveform: false);
        return !Faulted;
    }

    // Scroll, move, resize, minimize/restore, DPI or covering changes: re-place and redraw without advancing the waveform.
    internal bool Refresh()
    {
        if (Faulted) return false;
        Render(advanceWaveform: false);
        return !Faulted;
    }

    internal void Shutdown()
    {
        poller.End();
        model.Shutdown();
        HideSafely();
        Faulted = true;
    }

    private bool Leave(bool changed)
    {
        if (Faulted) return false;
        // Every transition out of Listening ends sampling; the poller would also end itself on its next poll.
        if (changed && model.Current.State != PillState.Listening) poller.End();
        return Apply(changed, false);
    }

    private bool Apply(bool changed, bool advanceWaveform)
    {
        if (Faulted || !changed) return false;
        Render(advanceWaveform);
        return !Faulted;
    }

    private void Render(bool advanceWaveform)
    {
        try
        {
            PillPresentation current = model.Current;
            if (!current.IsVisible)
            {
                surface.Hide();
                Note("pill-idle");
                return;
            }
            PillPlacementInput? input = placementSource();
            if (input == null)
            {
                surface.Hide();
                Note("pill-hidden reason=NoMeasurement state=" + current.State);
                return;
            }
            bool preview = current.HasPreview && previewWidthDip > 0 && previewHeightDip > 0;
            input.PillWidthDip = preview ? Math.Max(previewWidthDip, widthDipFor(current.State)) : widthDipFor(current.State);
            // Both pills may shrink to a narrow chat panel (the waveform shows fewer bars, a message is trimmed), and below their minimum
            // they overhang the panel inside the window, so the pill is always visible while an operation is in progress.
            input.PillMinimumWidthDip = Math.Min(input.PillWidthDip, current.State == PillState.Listening ? MinimumListeningWidthDip : MinimumShrunkWidthDip);
            input.PillMayOverhang = true;
            input.PillHeightDip = preview ? Math.Max(previewHeightDip, heightDip) : heightDip;
            PillPlacementResult placement = PillPlacement.Compute(input);
            if (placement.Visible && boundsCovered != null && boundsCovered(placement.Bounds))
            {
                surface.Hide();
                Note("pill-hidden reason=Covered state=" + current.State);
                return;
            }
            surface.Apply(current, placement, appearance, advanceWaveform);
            string room = " anchorDip=" + (int)(input.Anchor.Width / input.DpiScale);
            Note(placement.Visible ? "pill-shown state=" + current.State + " widthDip=" + (int)(placement.Bounds.Width / input.DpiScale) + room
                : "pill-hidden reason=" + placement.Reason + " state=" + current.State + room + " wantedDip=" + (int)input.PillWidthDip);
        }
        catch (Exception)
        {
            Fault();
        }
    }

    private bool Fault()
    {
        poller.End();
        model.Shutdown();
        HideSafely();
        Faulted = true;
        return false;
    }

    private void HideSafely()
    {
        try { surface.Hide(); }
        catch (Exception) { }
    }
}
