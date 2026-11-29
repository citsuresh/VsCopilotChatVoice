#nullable enable
using System;
using VsCopilotChatVoice.Pill;

// Exercises the pill host's line protocol parser and dispatcher. No WPF, window, clock, process or microphone is used.
internal static class PillHostProtocolRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private sealed class CountingSurface : IPillSurface
    {
        internal int Applies;
        internal int Hides;
        internal PillPresentation? Last;
        internal PillAppearanceResult? LastAppearance;

        public void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform)
        {
            Applies++;
            Last = presentation;
            LastAppearance = appearance;
        }

        public void Hide() => Hides++;
    }

    private static PillHostController NewController(CountingSurface surface)
    {
        PillPlacementInput input = new PillPlacementInput
        {
            Anchor = new PillRect(100, 100, 800, 300),
            DraftKnown = true,
            VisibleArea = new PillRect(0, 0, 1920, 1080),
            DpiScale = 1.0,
        };
        return new PillHostController(surface, () => input, () => 0.5, PillAppearance.Resolve(null, 0.9, false),
            state => state == PillState.Listening ? 180 : 300, 44);
    }

    private static void Parsing()
    {
        Guid id = Guid.NewGuid();
        string g = id.ToString("D");

        Check(PillHostProtocol.TryParse("start " + g, out PillHostCommand c) && c.Kind == PillHostCommandKind.Start && c.RequestId == id && c.Hint == PillHint.None, "start defaults the hint to None");
        Check(PillHostProtocol.TryParse("start " + g + " ReleaseToStop", out c) && c.Hint == PillHint.ReleaseToStop, "start accepts ReleaseToStop");
        Check(PillHostProtocol.TryParse("start " + g + " PressToStop", out c) && c.Hint == PillHint.PressToStop, "start accepts PressToStop");

        (string Word, PillHostCommandKind Kind)[] simple =
        {
            ("ready", PillHostCommandKind.Ready), ("transcribing", PillHostCommandKind.Transcribing), ("committing", PillHostCommandKind.Committing),
            ("complete", PillHostCommandKind.Complete), ("inserted", PillHostCommandKind.Inserted), ("cancel", PillHostCommandKind.Cancel), ("clipboard", PillHostCommandKind.Clipboard),
        };
        foreach ((string word, PillHostCommandKind kind) in simple)
        {
            Check(PillHostProtocol.TryParse(word + " " + g, out c) && c.Kind == kind && c.RequestId == id, word + " parses with an id");
            Check(!PillHostProtocol.TryParse(word, out _), word + " without an id is refused");
            Check(!PillHostProtocol.TryParse(word + " " + g + " extra", out _), word + " with an extra token is refused");
            Check(!PillHostProtocol.TryParse(word + " not-a-guid", out _), word + " with a bad id is refused");
        }

        Check(PillHostProtocol.TryParse("fail " + g + " Timeout", out c) && c.Kind == PillHostCommandKind.Fail && c.RequestId == id && c.Failure == PillFailure.Timeout, "fail parses an id and a failure name");
        Check(PillHostProtocol.TryParse("reject RecordingBusy", out c) && c.Kind == PillHostCommandKind.Reject && c.Failure == PillFailure.RecordingBusy && c.RequestId == Guid.Empty, "reject parses a failure name");
        Check(PillHostProtocol.TryParse("abandon", out c) && c.Kind == PillHostCommandKind.Abandon, "abandon parses");
        Check(PillHostProtocol.TryParse("refresh", out c) && c.Kind == PillHostCommandKind.Refresh, "refresh parses");
        Check(PillHostProtocol.TryParse("quit", out c) && c.Kind == PillHostCommandKind.Quit, "quit parses");
        Check(PillHostProtocol.TryParse("level 0", out c) && c.Kind == PillHostCommandKind.Level && c.Level == 0, "level 0 parses");
        Check(PillHostProtocol.TryParse("level 1", out c) && c.Level == 1, "level 1 parses");
        Check(PillHostProtocol.TryParse("level 0.375", out c) && c.Level == 0.375, "A decimal level parses with the invariant point");
        foreach (string bad in new[] { "level", "level 1.01", "level 2", "level -0.5", "level +0.5", "level .5", "level 5.", "level 0.1.2", "level 1e-1", "level 0,5", "level NaN", "level Infinity", "level 0.123456789", "level 0.5 0.6", "level abc" })
            Check(!PillHostProtocol.TryParse(bad, out _), "Refused level: " + bad);

        Check(PillHostProtocol.TryParse("style #283593 0.5", out c) && c.Kind == PillHostCommandKind.Style && c.ColorText == "#283593" && c.Opacity == 0.5, "style parses a colour and an opacity");
        Check(PillHostProtocol.TryParse("style #80283593 1", out c) && c.ColorText == "#80283593" && c.Opacity == 1, "style accepts an alpha colour and opacity 1");
        Check(PillHostProtocol.TryParse("style default default", out c) && c.ColorText == null && c.Opacity == PillAppearance.DefaultOpacity, "style default default restores the defaults");
        Check(PillHostProtocol.TryParse("style default 0.2", out c) && c.ColorText == null && c.Opacity == 0.2, "style accepts the opacity floor");
        foreach (string bad in new[] { "style", "style #283593", "style #283593 0.5 x", "style blue 0.5", "style 283593 0.5", "style #28359 0.5", "style #28359G 0.5", "style #283593 0.19", "style #283593 0", "style #283593 1.01", "style #283593 -0.5", "style #283593 1e-1", "style #283593 abc", "style #283593 default2", "style Default 0.5", "style #283593 .5", "style #2835931 0.5" })
            Check(!PillHostProtocol.TryParse(bad, out _), "Refused style: " + bad);

        string built;
        Check(PillHostProtocol.TryBuildStyleLine("#006064", 30, out built) && built == "style #006064 0.70" && PillHostProtocol.TryParse(built, out c) && c.ColorText == "#006064" && c.Opacity == 0.7, "The settings build a style line (30 percent transparent = opacity 0.70)");
        Check(PillHostProtocol.TryBuildStyleLine(null, 0, out built) && built == "style default 1" && PillHostProtocol.TryParse(built, out c) && c.ColorText == null && c.Opacity == 1, "No colour and no transparency build 'style default 1'");
        Check(PillHostProtocol.TryBuildStyleLine("", 80, out built) && built == "style default 0.20" && PillHostProtocol.TryParse(built, out c) && c.Opacity == 0.2, "A blank colour means default and 80 percent is the transparency limit");
        Check(PillHostProtocol.TryBuildStyleLine("#abcdef", 5, out built) && built == "style #abcdef 0.95" && PillHostProtocol.TryParse(built, out _), "Lower-case hex digits are accepted and the line parses");
        for (int t = 0; t <= 80; t++)
            Check(PillHostProtocol.TryBuildStyleLine("#283593", t, out built) && PillHostProtocol.TryParse(built, out c) && Math.Abs(c.Opacity - (100 - t) / 100.0) < 1e-9, "Every allowed transparency builds a parseable line: " + t);
        foreach (int badTransparency in new[] { -1, 81, 100, int.MinValue, int.MaxValue })
            Check(!PillHostProtocol.TryBuildStyleLine("#283593", badTransparency, out built) && built == "", "Refused transparency: " + badTransparency);
        foreach (string badColor in new[] { "blue", "283593", "#28359", "#28359G", "#283593 0.5", "#2835931" })
            Check(!PillHostProtocol.TryBuildStyleLine(badColor, 30, out built) && built == "", "Refused colour for the style line: " + badColor);

        foreach (PillFailure failure in Enum.GetValues(typeof(PillFailure)))
        {
            bool accepted = PillHostProtocol.TryParse("reject " + failure, out _);
            Check(accepted == (failure != PillFailure.None), "reject accepts every failure name except None: " + failure);
        }

        string[] refused =
        {
            "", " ", "START " + g, "start", "start " + g + " 1", "start " + g + " Unknown", "start " + g + " ReleaseToStop extra",
            "fail " + g, "fail " + g + " 4", "fail " + g + " -1", "fail " + g + " None", "fail " + g + " timeout", "fail " + g + " Timeout extra",
            "reject", "reject 3", "reject None", "reject Timeout extra", "abandon now", "refresh 1", "quit now",
            " start " + g, "start " + g + " ", "start  " + g, "start\t" + g, "ready " + Guid.Empty.ToString("D"),
            "ready " + id.ToString("N"), "ready {" + g + "}", "ready " + g + "\r", "ready " + g + "\n", "ready \u00E9" + g,
            "unknown", "quit\0",
        };
        foreach (string line in refused) Check(!PillHostProtocol.TryParse(line, out _), "Refused: " + line.Replace("\0", "\\0"));

        Check(!PillHostProtocol.TryParse(null, out _), "null is refused");
        Check(!PillHostProtocol.TryParse("start " + g + new string(' ', PillHostProtocol.MaximumLineLength), out _), "An over-long line is refused");
        Check(!PillHostProtocol.TryParse("reject " + new string('A', PillHostProtocol.MaximumLineLength), out _), "An over-long name is refused");
    }

    private static void Dispatching()
    {
        CountingSurface surface = new CountingSurface();
        PillHostController controller = NewController(surface);
        Guid id = Guid.NewGuid();

        Check(PillHostProtocol.Dispatch(controller, Parse("start " + id.ToString("D") + " ReleaseToStop"), 0) && controller.Current.State == PillState.Starting && controller.Current.Hint == PillHint.ReleaseToStop, "start shows the Starting pill with its hint");
        Check(PillHostProtocol.Dispatch(controller, Parse("ready " + id.ToString("D")), 10) && controller.Current.State == PillState.Listening, "ready moves to Listening");
        Check(PillHostProtocol.Dispatch(controller, Parse("transcribing " + id.ToString("D")), 20) && controller.Current.State == PillState.Transcribing, "transcribing moves to Transcribing");
        Check(PillHostProtocol.Dispatch(controller, Parse("committing " + id.ToString("D")), 30) && controller.Current.State == PillState.Committing, "committing moves to Committing");
        Check(PillHostProtocol.Dispatch(controller, Parse("complete " + id.ToString("D")), 40) && controller.Current.State == PillState.Hidden, "complete hides the pill");

        Guid second = Guid.NewGuid();
        PillHostProtocol.Dispatch(controller, Parse("start " + second.ToString("D")), 100);
        int applies = surface.Applies;
        Check(PillHostProtocol.Dispatch(controller, Parse("ready " + id.ToString("D")), 110) && surface.Applies == applies && controller.Current.State == PillState.Starting, "A stale request id is ignored and keeps the host running");
        Check(PillHostProtocol.Dispatch(controller, Parse("fail " + second.ToString("D") + " Timeout"), 120) && controller.Current.State == PillState.Error && controller.Current.Failure == PillFailure.Timeout, "fail shows the error notice");
        Check(PillHostProtocol.Dispatch(controller, Parse("refresh"), 130) && !controller.Faulted, "refresh keeps the host running");
        Check(PillHostProtocol.Dispatch(controller, Parse("style #112233 0.4"), 130) && surface.LastAppearance != null && surface.LastAppearance.Opacity == 0.4 && !surface.LastAppearance.UseSystemColors && (surface.LastAppearance.Argb & 0xFFFFFF) == 0x112233, "style redraws with the new colour and opacity");
        Check(PillHostProtocol.Dispatch(controller, Parse("style #112233 0.4"), 130, null, () => true) && surface.LastAppearance!.UseSystemColors && surface.LastAppearance.Opacity == 1.0, "High Contrast still overrides a configured look");
        Check(PillHostProtocol.Dispatch(controller, Parse("style default default"), 130) && surface.LastAppearance!.Opacity == PillAppearance.DefaultOpacity && surface.LastAppearance.Argb >> 24 == (uint)Math.Round(PillAppearance.DefaultOpacity * 255.0) && !controller.Faulted, "style default default restores the translucent default");
        double stored = -1;
        Check(PillHostProtocol.Dispatch(controller, Parse("level 0.25"), 131, v => stored = v) && stored == 0.25, "level hands the value to the host's level holder");
        Check(PillHostProtocol.Dispatch(controller, Parse("level 0.5"), 132) && !controller.Faulted, "level without a holder is harmless");
        Check(PillHostProtocol.Dispatch(controller, Parse("reject RecordingBusy"), 140) && controller.Current.State == PillState.Error && controller.Current.Failure == PillFailure.RecordingBusy, "reject shows a notice without a request");
        Check(PillHostProtocol.Dispatch(controller, Parse("abandon"), 150) && controller.Current.State == PillState.Error, "abandon keeps a notice visible (the model never drops notices)");
        PillHostProtocol.Dispatch(controller, Parse("refresh"), 151);
        Guid active = Guid.NewGuid();
        PillHostProtocol.Dispatch(controller, Parse("start " + active.ToString("D")), 20000);
        Check(controller.Current.State == PillState.Starting, "A new request replaces an expired notice");
        Check(PillHostProtocol.Dispatch(controller, Parse("abandon"), 20010) && controller.Current.State == PillState.Hidden, "abandon hides an active request");

        Guid third = Guid.NewGuid();
        PillHostProtocol.Dispatch(controller, Parse("start " + third.ToString("D")), 30000);
        PillHostProtocol.Dispatch(controller, Parse("cancel " + third.ToString("D")), 30010);
        Check(controller.Current.State == PillState.Cancelled, "cancel shows the cancellation notice");
        controller.Tick(40000);
        Guid fourth = Guid.NewGuid();
        PillHostProtocol.Dispatch(controller, Parse("start " + fourth.ToString("D")), 40000);
        PillHostProtocol.Dispatch(controller, Parse("ready " + fourth.ToString("D")), 40002);
        PillHostProtocol.Dispatch(controller, Parse("transcribing " + fourth.ToString("D")), 40005);
        PillHostProtocol.Dispatch(controller, Parse("clipboard " + fourth.ToString("D")), 40010);
        Check(controller.Current.State == PillState.ClipboardFallback, "clipboard shows the clipboard notice");

        int hides = surface.Hides;
        Check(!PillHostProtocol.Dispatch(controller, Parse("quit"), 50000), "quit ends the host loop");
        Check(controller.Faulted && controller.Current.State == PillState.Hidden && surface.Hides == hides + 1, "quit hides the pill and shuts the controller down");

        bool refusedNull = false;
        try { PillHostProtocol.Dispatch(null!, Parse("quit"), 0); } catch (ArgumentNullException) { refusedNull = true; }
        Check(refusedNull, "A controller is required");
    }

    private static PillHostCommand Parse(string line)
    {
        Check(PillHostProtocol.TryParse(line, out PillHostCommand command), "Test line must parse: " + line);
        return command;
    }

    private static void InsertedSuccess()
    {
        foreach (bool capture in new[] { false, true })
        foreach (bool committing in new[] { false, true })
        {
            var surface = new CountingSurface();
            var controller = NewController(surface);
            Guid id = Guid.NewGuid(), stale = Guid.NewGuid();
            void Send(string line) => PillHostProtocol.Dispatch(controller, Parse(line), 100, captureLifecycle: capture);
            Send("inserted " + id);
            Check(!controller.Current.IsVisible && surface.Hides == 0, "Inserted without an active request was not ignored.");
            Send("start " + id);
            PillPresentation starting = controller.Current;
            Send("inserted " + id);
            Check(ReferenceEquals(controller.Current, starting), "Inserted bypassed Starting state guard.");
            Send("ready " + id);
            PillPresentation listening = controller.Current;
            Send("inserted " + id);
            Check(ReferenceEquals(controller.Current, listening), "Inserted bypassed Listening state guard.");
            Send("transcribing " + id);
            if (committing) Send("committing " + id);
            PillPresentation active = controller.Current;
            int applies = surface.Applies, hides = surface.Hides;
            Send("inserted " + stale);
            Check(ReferenceEquals(controller.Current, active) && surface.Applies == applies && surface.Hides == hides,
                "Stale inserted success changed an active request.");
            Send("inserted " + id);
            Check(controller.Current.State == PillState.Hidden && controller.Level == 0 && surface.Hides == hides + 1 && surface.Applies == applies,
                "Verified insertion did not hide immediately through existing completion in both host modes.");
            Send("inserted " + id); Send("complete " + id); Send("cancel " + id); Send("fail " + id + " WorkerFailure");
            Check(!controller.Current.IsVisible && surface.Hides == hides + 1 && surface.Applies == applies,
                "Duplicate or late terminal events resurrected a completed insertion.");
            Send("start " + stale); Send("ready " + stale); Send("transcribing " + stale);
            active = controller.Current; applies = surface.Applies; hides = surface.Hides;
            Send("inserted " + id);
            Check(ReferenceEquals(controller.Current, active) && surface.Applies == applies && surface.Hides == hides,
                "Old inserted success hid a newer request.");
            controller.Shutdown(); hides = surface.Hides;
            Send("inserted " + stale);
            Check(!controller.Current.IsVisible && surface.Hides == hides, "Inserted bypassed shutdown guard.");
        }

        foreach (string terminal in new[] { "complete", "cancel", "fail TooShort", "fail WorkerFailure", "fail RecoveryPending", "clipboard" })
        {
            var surface = new CountingSurface();
            var controller = NewController(surface);
            Guid id = Guid.NewGuid();
            void Send(string line) => PillHostProtocol.Dispatch(controller, Parse(line), 100, captureLifecycle: true);
            Send("start " + id); Send("ready " + id); Send("transcribing " + id);
            string[] parts = terminal.Split(' ');
            Send(parts[0] + " " + id + (parts.Length == 2 ? " " + parts[1] : ""));
            long duration = terminal == "complete" || terminal == "cancel" || terminal == "fail TooShort" ? 3000 : 10000;
            PillPresentation notice = controller.Current;
            int applies = surface.Applies, hides = surface.Hides;
            Check(notice.IsNotice && notice.ExpiresAtMilliseconds == 100 + duration, "Existing terminal dwell changed: " + terminal);
            Send("inserted " + id); Send("inserted " + Guid.NewGuid());
            Check(ReferenceEquals(controller.Current, notice) && surface.Applies == applies && surface.Hides == hides,
                "Inserted success replaced a completed/error/cancellation/recovery notice: " + terminal);
            controller.Tick(100 + duration - 1);
            Check(controller.Current.IsVisible, "Existing terminal notice expired early: " + terminal);
            controller.Tick(100 + duration);
            Check(!controller.Current.IsVisible && surface.Hides == hides + 1, "Existing terminal notice did not expire: " + terminal);
        }
    }

    internal static int Run()
    {
        try
        {
            Parsing();
            Dispatching();
            InsertedSuccess();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
        Console.WriteLine("PASS: synthetic pill host protocol, " + assertions + " assertions; no UI, process, clock or microphone used");
        return 0;
    }
}
