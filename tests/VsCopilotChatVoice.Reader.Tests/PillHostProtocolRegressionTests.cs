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

        public void Apply(PillPresentation presentation, PillPlacementResult placement, PillAppearanceResult appearance, bool advanceWaveform)
        {
            Applies++;
            Last = presentation;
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
            ("complete", PillHostCommandKind.Complete), ("cancel", PillHostCommandKind.Cancel), ("clipboard", PillHostCommandKind.Clipboard),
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

    internal static int Run()
    {
        try
        {
            Parsing();
            Dispatching();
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
