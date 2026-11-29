#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.VoiceRunner;

// The maximum recording length: its Start frame field, the recorder's range, and the pill message shown when a recording ends at the
// limit. (Settings persistence is in the settings probe; the send suppression is in the insertion coordinator probe.)
internal static class RecordLimitRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Rejects<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { assertions++; return; }
        throw new InvalidOperationException(message);
    }

    internal static int Run()
    {
        try
        {
            StartFrames();
            RecorderRange();
            PillLimit();
            PillWaiting();
            ForegroundWait();
            StartingWave();
            PillTrace();
            PillShrink();
            PillSending();
            Console.WriteLine("Record limit regression checks passed: " + assertions + " assertions.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Record limit regression failed: " + error.Message);
            return 1;
        }
    }

    private static void StartFrames()
    {
        Guid session = Guid.NewGuid();
        // Every combination of the two flags with and without a limit round-trips; the limit forces the flags field ("0" when neither is on).
        foreach (bool send in new[] { false, true })
        foreach (bool preview in new[] { false, true })
        foreach (bool computer in new[] { false, true })
        foreach (int seconds in new[] { 0, 10, 120, 300 })
        {
            var message = new InputMessage(InputMessageKind.Start, session, 5, 42, 0x1234, null, send, preview, seconds, computer);
            string frame = InputControllerProtocol.Format(message);
            int flags = (send ? 1 : 0) | (preview ? 2 : 0) | (computer ? 4 : 0);
            string expectedTail = seconds == 0 ? (flags == 0 ? "" : "|" + flags) : "|" + flags + "|" + seconds;
            Check(frame.EndsWith("|" + 0x1234 + expectedTail, StringComparison.Ordinal) && frame.Length <= InputControllerProtocol.MaximumFrameBytes, "Frame tail wrong: " + frame);
            InputMessage parsed = InputControllerProtocol.Parse(frame);
            Check(parsed.AutoSend == send && parsed.LivePreview == preview && parsed.ComputerAudio == computer && parsed.RecordSeconds == seconds && parsed.WindowHandle == 0x1234, "Frame did not round-trip: " + frame);
        }
        string baseFrame = InputControllerProtocol.Format(new InputMessage(InputMessageKind.Start, session, 5, 42, 0x1234));
        // The older frame shapes still parse exactly as before.
        Check(InputControllerProtocol.Parse(baseFrame).RecordSeconds == 0 && InputControllerProtocol.Parse(baseFrame + "|3").RecordSeconds == 0, "Older frames changed meaning.");
        foreach (string bad in new[] { "|0", "|0|9", "|0|301", "|0|0", "|0|010", "|0|+60", "|0|60 ", "|0| 60", "|0|6e1", "|0|-60", "|0|abc", "|0|", "|1|9", "|3|301", "|8|60", "|0|60|1", "|7|301", "|9" })
            Rejects<InvalidDataException>(() => InputControllerProtocol.Parse(baseFrame + bad), "A malformed recording limit frame was accepted: " + bad);
        string stop = InputControllerProtocol.Format(new InputMessage(InputMessageKind.Stop, session, 5, 42));
        Rejects<InvalidDataException>(() => InputControllerProtocol.Parse(stop + "|5|0|60"), "A Stop frame carried a recording limit.");
        Rejects<ArgumentException>(() => new InputMessage(InputMessageKind.Start, session, 5, 42, null, null, false, false, 60), "A limit without the origin window was accepted.");
        Rejects<ArgumentException>(() => new InputMessage(InputMessageKind.Stop, session, 5, 42, null, null, false, false, 60), "A limit on Stop was accepted.");
        Rejects<ArgumentException>(() => new InputMessage(InputMessageKind.Start, session, 5, 42, null, null, false, false, 0, true), "Computer audio without the origin window was accepted.");
        Rejects<ArgumentException>(() => new InputMessage(InputMessageKind.Stop, session, 5, 42, null, null, false, false, 0, true), "Computer audio on Stop was accepted.");
        Rejects<InvalidDataException>(() => InputControllerProtocol.Parse(stop + "|5|4"), "A Stop frame carried the recording source.");
        foreach (int outside in new[] { -1, 1, 9, 301, 100000 })
            Rejects<ArgumentException>(() => new InputMessage(InputMessageKind.Start, session, 5, 42, 0x1234, null, false, false, outside), "An out-of-range limit was accepted: " + outside);
    }

    private static void RecorderRange()
    {
        string dir = Path.GetTempPath();
        foreach (int seconds in new[] { 1, 30, 120, 300 }) _ = new RecordingOperation(() => throw new InvalidOperationException(), seconds, dir);
        foreach (int seconds in new[] { 0, -1, 301, 3600 })
            Rejects<ArgumentOutOfRangeException>(() => new RecordingOperation(() => throw new InvalidOperationException(), seconds, dir), "A recording length outside 1..300 was accepted: " + seconds);
        Check(new RecordingOperation(() => throw new InvalidOperationException(), 120, dir).MaximumBytes == 120 * CaptureSession.BytesPerSecond, "The byte ceiling does not follow the length.");
    }

    private static void PillSending()
    {
        var model = new PillModel();
        Guid id = Guid.NewGuid();
        model.Start(id, PillHint.None, 0); model.Ready(id);
        Check(!model.Sending(id), "Sending was shown while listening.");
        model.Transcribing(id);
        Check(!model.Sending(id), "Sending was shown before insertion started.");
        model.Committing(id);
        Check(PillMessages.For(model.Current).Primary == "Inserting...", "Committing does not say Inserting.");
        Check(model.Sending(id) && model.Current.Sending && model.Current.State == PillState.Committing, "Sending was not recorded while committing.");
        PillText text = PillMessages.For(model.Current);
        Check(text.Primary == "Sending..." && text.Secondary == "Your text is in the chat box", "The sending message is wrong.");
        Check(!model.Sending(id) && !model.Sending(Guid.NewGuid()), "A repeated or foreign sending counted as a change.");
        Check(model.Inserted(id) && !model.Current.IsVisible, "A sent insertion did not complete.");
        // A waiting or limit pill becomes Inserting (not Transcribing) the moment insertion starts, and sending cannot leak into a later request.
        var next = new PillModel();
        Guid other = Guid.NewGuid();
        next.Start(other, PillHint.None, 0); next.Ready(other); next.Transcribing(other); next.WaitingForWindow(other);
        Check(PillMessages.For(next.Current).Primary == "Waiting for Visual Studio", "Waiting was not shown.");
        next.Committing(other);
        Check(PillMessages.For(next.Current).Primary == "Inserting..." && !next.Current.WaitingForWindow, "Insertion did not replace the waiting message.");
        Check(PillHostProtocol.TryParse("sending " + other.ToString("D"), out PillHostCommand command) && command.Kind == PillHostCommandKind.Sending && command.RequestId == other, "The sending command did not parse.");
        foreach (string bad in new[] { "sending", "sending x", "sending " + Guid.Empty.ToString("D"), "sending " + other.ToString("D") + " now" })
            Check(!PillHostProtocol.TryParse(bad, out _), "A malformed sending command was accepted: " + bad);
        var lines = new List<string>();
        var bridge = new PillRunnerBridge(lines.Add);
        Check(!bridge.Sending() && lines.Count == 0, "Sending was sent without an active request.");
        Guid active = bridge.Begin(PillHint.None);
        Check(bridge.Sending() && lines.Last() == "sending " + active.ToString("D") && PillHostProtocol.TryParse(lines.Last(), out _), "The bridge did not send a valid sending line.");
    }

    private static void PillShrink()
    {
        PillPlacementInput Input(double anchorWidth, double wanted, double minimum) => new PillPlacementInput
        {
            Anchor = new PillRect(100, 0, 100 + (int)anchorWidth, 400), DraftKnown = true, VisibleArea = new PillRect(-100, -500, 1100, 600),
            DpiScale = 1, PillWidthDip = wanted, PillHeightDip = 32, PillMinimumWidthDip = minimum,
        };
        // Wide enough: unchanged. Too narrow for the nominal width but not for the minimum: shrinks to the textbox, centred and visible.
        PillPlacementResult wide = PillPlacement.Compute(Input(500, 300, 150));
        Check(wide.Visible && wide.Bounds.Width == 300, "A pill that fits was resized.");
        PillPlacementResult shrunk = PillPlacement.Compute(Input(250, 300, 150));
        Check(shrunk.Visible && shrunk.Bounds.Width == 250 && shrunk.Bounds.Left == 100, "A message pill did not shrink to a narrow textbox.");
        PillPlacementResult exact = PillPlacement.Compute(Input(150, 300, 150));
        Check(exact.Visible && exact.Bounds.Width == 150, "A textbox exactly the minimum width was refused.");
        Check(PillPlacement.Compute(Input(149, 300, 150)).Reason == PillHideReason.NoRoom, "A textbox below the minimum did not hide the pill.");
        // Overhang: below the minimum the pill keeps the minimum width, centred on the textbox and moved inside the visible area.
        PillPlacementInput Over(int left, int right, int visibleLeft, int visibleRight) => new PillPlacementInput
        {
            Anchor = new PillRect(left, 0, right, 400), DraftKnown = true, VisibleArea = new PillRect(visibleLeft, -500, visibleRight, 600),
            DpiScale = 1, PillWidthDip = 300, PillHeightDip = 32, PillMinimumWidthDip = 150, PillMayOverhang = true,
        };
        PillPlacementResult over = PillPlacement.Compute(Over(500, 600, 0, 1000));
        Check(over.Visible && over.Bounds.Width == 150 && over.Bounds.Left == 475, "A very narrow textbox was not overhung and centred.");
        PillPlacementResult edgeLeft = PillPlacement.Compute(Over(10, 60, 0, 1000));
        Check(edgeLeft.Visible && edgeLeft.Bounds.Left == 0 && edgeLeft.Bounds.Width == 150, "An overhang past the left edge was not moved inside.");
        PillPlacementResult edgeRight = PillPlacement.Compute(Over(940, 990, 0, 1000));
        Check(edgeRight.Visible && edgeRight.Bounds.Right == 1000, "An overhang past the right edge was not moved inside.");
        Check(PillPlacement.Compute(Over(500, 600, 0, 120)).Reason == PillHideReason.OutsideVisibleArea, "A window narrower than the pill did not hide it.");
        PillPlacementInput noOver = Over(500, 600, 0, 1000); noOver.PillMayOverhang = false;
        Check(PillPlacement.Compute(noOver).Reason == PillHideReason.NoRoom, "Overhang happened without permission.");
        // The default (no minimum) keeps the old rule: it must fit at its nominal width.
        Check(PillPlacement.Compute(Input(250, 300, 0)).Reason == PillHideReason.NoRoom, "A pill without a minimum shrank.");
        Check(PillPlacement.Compute(Input(250, 180, 0)).Visible, "A compact pill that fits was refused.");
        // A minimum larger than the wanted width never makes the pill wider than wanted.
        Check(PillPlacement.Compute(Input(500, 180, 400)).Bounds.Width == 180, "The minimum widened the pill.");
        // High DPI: the minimum is in dips like the wanted width.
        var scaled = Input(250 * 2, 300, 150); scaled.DpiScale = 2; scaled.Anchor = new PillRect(100, 0, 100 + 500, 400);
        Check(PillPlacement.Compute(scaled).Bounds.Width == 500, "A shrunken pill ignored the display scale.");

        // The controller allows a message pill to shrink, but never the listening bars.
        PillPlacementInput? last = null;
        var narrow = new PillHostController(new Surface(), () => last = Input(250, 0, 0), () => 0, PillAppearance.Resolve(null, 0.7, false), state => state == PillState.Listening ? 180 : 300, 32);
        Guid id = Guid.NewGuid();
        narrow.Start(id, PillHint.None, 0);
        Check(last != null && last.PillMinimumWidthDip == PillHostController.MinimumShrunkWidthDip && last.PillWidthDip == 300 && last.PillMayOverhang, "Starting may not shrink or overhang.");
        narrow.Ready(id);
        Check(last!.PillMinimumWidthDip == PillHostController.MinimumListeningWidthDip && last.PillWidthDip == 180 && last.PillMayOverhang, "The listening pill may not shrink or overhang.");
        narrow.Transcribing(id);
        Check(last!.PillMinimumWidthDip == PillHostController.MinimumShrunkWidthDip && last.PillMayOverhang, "Transcribing may not shrink or overhang.");
    }

    private static void PillTrace()
    {
        var lines = new List<string>();
        PillPlacementInput? placement = null;
        var surface = new Surface();
        var controller = new PillHostController(surface, () => placement, () => 0, PillAppearance.Resolve(null, 0.7, false), state => 300, 32, trace: lines.Add);
        Guid id = Guid.NewGuid();
        controller.Start(id, PillHint.None, 0);
        controller.Refresh(); controller.Refresh();
        Check(lines.SequenceEqual(new[] { "pill-hidden reason=NoMeasurement state=Starting" }), "A missing measurement was not explained once: " + string.Join(" | ", lines));
        placement = new PillPlacementInput { Anchor = new PillRect(0, 0, 1000, 400), DraftKnown = true, VisibleArea = new PillRect(-100, -500, 1100, 600), DpiScale = 1 };
        controller.Refresh(); controller.Refresh();
        Check(lines.Last() == "pill-shown state=Starting widthDip=300 anchorDip=1000" && lines.Count == 2, "The pill being shown was not logged once: " + lines.Last());
        placement = new PillPlacementInput { Anchor = new PillRect(0, 0, 100, 400), DraftKnown = true, VisibleArea = new PillRect(-100, -500, 1100, 600), DpiScale = 1 };
        controller.Refresh();
        Check(lines.Last() == "pill-shown state=Starting widthDip=150 anchorDip=100", "A shrunk pill was not explained with the room: " + lines.Last());
        placement = new PillPlacementInput { Anchor = new PillRect(0, 0, 100, 400), DraftKnown = true, VisibleArea = new PillRect(0, 0, 120, 600), DpiScale = 1 };
        controller.Refresh();
        Check(lines.Last() == "pill-hidden reason=OutsideVisibleArea state=Starting anchorDip=100 wantedDip=300", "A refusal inside a tiny window was not explained: " + lines.Last());
        controller.Cancel(id, 0);
        Check(lines.All(line => !line.Contains(id.ToString("D"))), "A diagnostic carried the request id.");
        var quiet = new PillHostController(surface, () => placement, () => 0, PillAppearance.Resolve(null, 0.7, false), state => 300, 32, trace: _ => throw new InvalidOperationException("trace fault"));
        Guid other = Guid.NewGuid();
        quiet.Start(other, PillHint.None, 0);
        Check(!quiet.Faulted, "A failing diagnostic faulted the pill.");
    }

    private static void StartingWave()
    {
        double[] a = PillWaveform.StartingDotOffsets(0.3, 5, 4), b = PillWaveform.StartingDotOffsets(0.75, 5, 4);
        Check(a.Length == 5 && a.All(o => o >= -4 - 1e-9 && o <= 4 + 1e-9), "The starting dots left their small range.");
        Check(!a.SequenceEqual(b) && a.Max() - a.Min() > 2, "The starting dots do not move or are flat.");
        // The wave travels: the next dot, one step on, does what its neighbour did.
        double[] c = PillWaveform.StartingDotOffsets(0.5, 5, 4), d = PillWaveform.StartingDotOffsets(1.4, 5, 4);
        Check(Math.Abs(c[0] - d[1]) < 1e-9 && Math.Abs(c[3] - d[4]) < 1e-9, "The starting wave does not travel along the row.");
        Rejects<ArgumentOutOfRangeException>(() => PillWaveform.StartingDotOffsets(double.NaN, 5, 4), "A NaN phase was accepted.");
        Rejects<ArgumentOutOfRangeException>(() => PillWaveform.StartingDotOffsets(0, 0, 4), "Zero dots were accepted.");
        Check(PillWindow.WidthDipFor(PillState.Starting) == PillWindow.MessageWidthDip && PillWindow.WidthDipFor(PillState.Listening) == PillWindow.CompactWidthDip &&
            PillWindow.WidthDipFor(PillState.Transcribing) == PillWindow.MessageWidthDip, "Starting is not a message pill.");
        Check(PillMessages.For(new PillModel().Current).Primary.Length == 0, "Hidden has text.");
        var starting = new PillModel(); starting.Start(Guid.NewGuid(), PillHint.None, 0);
        Check(PillMessages.For(starting.Current).Primary == "Starting recording...", "The starting message is wrong.");

        Exception? failure = null;
        var thread = new System.Threading.Thread(() =>
        {
            try
            {
                var window = new PillWindow();
                var model = new PillModel();
                Guid id = Guid.NewGuid();
                model.Start(id, PillHint.None, 0);
                window.ApplyContent(model.Current, true);
                Check(window.StartDotsVisible && !window.BarsVisible && window.TextVisible && window.PrimaryText == "Starting recording...", "Starting did not show moving dots with its message.");
                double[] first = window.DotOffsets();
                window.ApplyContent(model.Current, true);
                double[] second = window.DotOffsets();
                Check(!first.SequenceEqual(second), "The starting dots did not advance on a new frame.");
                window.ApplyContent(model.Current, false);
                Check(window.DotOffsets().SequenceEqual(second), "A layout-only update advanced the starting dots.");
                Check(second.All(o => o >= -4 - 1e-9 && o <= 4 + 1e-9), "The starting dots left their small range in the window.");
                // In a narrow chat panel the message gets less room (the pill shrinks) and is trimmed, never hidden.
                window.ApplyContent(model.Current, false, 200);
                Check(window.TextMaxWidth > 40 && window.TextMaxWidth < 272 - 40, "The starting text did not shrink with the pill.");
                window.ApplyContent(model.Current, false, 60);
                Check(window.TextMaxWidth == 40, "The text limit has no floor.");
                model.Ready(id);
                model.Level(id, 1.0);
                window.ApplyContent(model.Current, true);
                Check(window.BarsVisible && !window.StartDotsVisible && !window.TextVisible && window.VisibleBarCount == PillWaveform.BarCount, "Listening did not switch to the full live bars.");
                // A narrow pill shows fewer bars (the newest), never fewer than 8, and never more than there are.
                window.ApplyContent(model.Current, false, 100);
                Check(window.VisibleBarCount == 14, "A 100 dip pill did not show 14 bars: " + window.VisibleBarCount);
                window.ApplyContent(model.Current, false, 40);
                Check(window.VisibleBarCount == 8, "The bar count has no floor.");
                window.ApplyContent(model.Current, false, 400);
                Check(window.VisibleBarCount == PillWaveform.BarCount, "A wide pill did not show every bar.");
                model.Transcribing(id);
                window.ApplyContent(model.Current, true);
                Check(!window.BarsVisible && !window.StartDotsVisible && window.TextVisible, "Transcribing did not switch back to its message.");
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new InvalidOperationException(failure.Message, failure);
    }

    private static void PillWaiting()
    {
        var model = new PillModel();
        Guid id = Guid.NewGuid();
        model.Start(id, PillHint.None, 0);
        Check(!model.WaitingForWindow(id), "Waiting was shown before capture was ready.");
        model.Ready(id);
        Check(!model.WaitingForWindow(id), "Waiting was shown while listening.");
        model.Transcribing(id);
        Check(model.WaitingForWindow(id) && model.Current.WaitingForWindow && model.Current.State == PillState.Transcribing, "Waiting was not recorded while transcribing.");
        PillText text = PillMessages.For(model.Current);
        Check(text.Primary == "Waiting for Visual Studio" && text.Secondary == "Click back into Visual Studio to insert", "The waiting message is wrong.");
        Check(!model.WaitingForWindow(id) && !model.WaitingForWindow(Guid.NewGuid()), "A repeated or foreign waiting counted as a change.");
        // It wins over the limit message (it is the one the user can act on) and both survive until insertion starts.
        Check(model.LimitReached(id) && model.Current.LimitReached && model.Current.WaitingForWindow && PillMessages.For(model.Current).Primary == "Waiting for Visual Studio", "Waiting and the limit message conflicted.");
        model.Committing(id);
        Check(!model.Current.WaitingForWindow && !model.Current.LimitReached && PillMessages.For(model.Current).Primary == "Inserting...", "Waiting outlived the wait.");
        Check(model.Inserted(id) && !model.Current.IsVisible, "A waited insertion did not complete.");

        Guid other = Guid.NewGuid();
        Check(PillHostProtocol.TryParse("waiting " + other.ToString("D"), out PillHostCommand command) && command.Kind == PillHostCommandKind.Waiting && command.RequestId == other, "The waiting command did not parse.");
        foreach (string bad in new[] { "waiting", "waiting x", "waiting " + Guid.Empty.ToString("D"), "waiting " + other.ToString("D") + " now" })
            Check(!PillHostProtocol.TryParse(bad, out _), "A malformed waiting command was accepted: " + bad);

        var surface = new Surface();
        var controller = new PillHostController(surface, () => new PillPlacementInput { Anchor = new PillRect(0, 0, 1000, 400), DraftKnown = true, VisibleArea = new PillRect(-100, -500, 1100, 600), DpiScale = 1 },
            () => 0, PillAppearance.Resolve(null, 0.7, false), state => 300, 32);
        Guid request = Guid.NewGuid();
        controller.Start(request, PillHint.None, 0); controller.Ready(request); controller.Transcribing(request);
        PillHostProtocol.Dispatch(controller, new PillHostCommand(PillHostCommandKind.Waiting, request, PillHint.None, PillFailure.None), 0);
        Check(surface.Last!.WaitingForWindow, "The controller did not draw the waiting message.");
        controller.Committing(request);
        Check(!surface.Last!.WaitingForWindow && surface.Last.State == PillState.Committing, "The controller kept the waiting message after insertion started.");

        var lines = new List<string>();
        var bridge = new PillRunnerBridge(lines.Add);
        Check(!bridge.WaitingForWindow() && lines.Count == 0, "Waiting was sent without an active request.");
        Guid active = bridge.Begin(PillHint.None);
        Check(bridge.WaitingForWindow() && lines.Last() == "waiting " + active.ToString("D") && PillHostProtocol.TryParse(lines.Last(), out _), "The bridge did not send a valid waiting line.");
    }

    private static void ForegroundWait()
    {
        // Already in front: no wait, no message.
        int shown = 0;
        Check(!VsCopilotChatVoice.InputController.CaptureControllerServer.WaitForForegroundAsync(() => true, 1000, 5, () => shown++, System.Threading.CancellationToken.None).GetAwaiter().GetResult() && shown == 0,
            "A window already in front caused a wait.");
        // It comes back after a few polls: one message, then insertion may proceed.
        int polls = 0; shown = 0;
        bool waited = VsCopilotChatVoice.InputController.CaptureControllerServer.WaitForForegroundAsync(() => ++polls > 4, 5000, 5, () => shown++, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
        Check(waited && shown == 1 && polls > 4, "The wait did not end when the window returned, or announced itself more than once.");
        // It never returns: the wait gives up at the timeout (the caller then attempts insertion once, which goes to recovery).
        shown = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        waited = VsCopilotChatVoice.InputController.CaptureControllerServer.WaitForForegroundAsync(() => false, 120, 10, () => shown++, System.Threading.CancellationToken.None).GetAwaiter().GetResult();
        Check(waited && shown == 1 && clock.ElapsedMilliseconds >= 100 && clock.ElapsedMilliseconds < 2000, "The wait did not give up at its timeout.");
        // Esc/cancel ends the wait at once.
        using var cancel = new System.Threading.CancellationTokenSource();
        var task = VsCopilotChatVoice.InputController.CaptureControllerServer.WaitForForegroundAsync(() => false, 60_000, 10, () => cancel.CancelAfter(30), cancel.Token);
        Rejects<OperationCanceledException>(() => task.GetAwaiter().GetResult(), "A cancelled wait did not stop.");
        Check(VsCopilotChatVoice.InputController.CaptureControllerServer.ForegroundWaitMilliseconds == 60_000, "The wait is not 60 seconds.");
    }

    private sealed class Surface : IPillSurface
    {
        internal PillPresentation? Last;
        public void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform) => Last = presentation;
        public void Hide() { }
    }

    private static void PillLimit()
    {
        var model = new PillModel();
        Guid id = Guid.NewGuid();
        model.Start(id, PillHint.None, 0);
        Check(!model.LimitReached(id), "The limit was shown before capture was ready.");
        model.Ready(id);
        Check(!model.LimitReached(id), "The limit was shown while listening.");
        model.Transcribing(id);
        Check(!model.Current.LimitReached && PillMessages.For(model.Current).Primary == "Transcribing...", "Transcribing carried the limit without being told.");
        Check(model.LimitReached(id) && model.Current.LimitReached && model.Current.State == PillState.Transcribing, "The limit was not recorded while transcribing.");
        PillText text = PillMessages.For(model.Current);
        Check(text.Primary == "Recording limit reached" && text.Secondary == "Transcribing what was recorded...", "The limit message is wrong.");
        Check(!model.LimitReached(id) && !model.LimitReached(Guid.NewGuid()), "A repeated or foreign limit counted as a change.");
        model.Committing(id);
        Check(!model.Current.LimitReached && PillMessages.For(model.Current).Primary == "Inserting...", "The limit message outlived transcribing.");

        Guid other = Guid.NewGuid();
        Check(PillHostProtocol.TryParse("limit " + other.ToString("D"), out PillHostCommand command) && command.Kind == PillHostCommandKind.Limit && command.RequestId == other, "The limit command did not parse.");
        foreach (string bad in new[] { "limit", "limit x", "limit " + Guid.Empty.ToString("D"), "limit " + other.ToString("D") + " now", "LIMIT " + other.ToString("D") })
            Check(!PillHostProtocol.TryParse(bad, out _), "A malformed limit command was accepted: " + bad);

        var surface = new Surface();
        var controller = new PillHostController(surface, () => new PillPlacementInput { Anchor = new PillRect(0, 0, 1000, 400), DraftKnown = true, VisibleArea = new PillRect(-100, -500, 1100, 600), DpiScale = 1 },
            () => 0, PillAppearance.Resolve(null, 0.7, false), state => 300, 32);
        Guid request = Guid.NewGuid();
        controller.Start(request, PillHint.None, 0); controller.Ready(request);
        Check(!PillHostProtocol.Dispatch(controller, new PillHostCommand(PillHostCommandKind.Limit, request, PillHint.None, PillFailure.None), 0) == false && !surface.Last!.LimitReached, "A limit while listening changed the pill.");
        controller.Transcribing(request);
        PillHostProtocol.Dispatch(controller, new PillHostCommand(PillHostCommandKind.Limit, request, PillHint.None, PillFailure.None), 0);
        Check(surface.Last!.LimitReached && surface.Last.State == PillState.Transcribing, "The controller did not draw the limit message.");

        var lines = new List<string>();
        var bridge = new PillRunnerBridge(lines.Add);
        Check(!bridge.LimitReached() && lines.Count == 0, "A limit was sent without an active request.");
        Guid active = bridge.Begin(PillHint.None);
        Check(bridge.LimitReached() && lines.Last() == "limit " + active.ToString("D") && PillHostProtocol.TryParse(lines.Last(), out _), "The bridge did not send a valid limit line.");
    }
}