#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.Capture;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.InputController;

internal static class InputInsertionCoordinatorRegressionTests
{
    private static int assertions;
    private const string Payload = "SYNTHETIC-INSERTION-COORDINATOR-961";
    private static readonly IntPtr Window = new IntPtr(0x2000);
    private const int Owner = 777;
    private static void Check(bool condition, string reason)
    { assertions++; if (!condition) throw new InvalidOperationException(reason); }
    private static void Reject<T>(Action action) where T : Exception
    { try { action(); } catch (T) { Check(true, "Expected refusal."); return; } throw new InvalidOperationException("Expected " + typeof(T).Name); }

    private sealed class Resolver : IInsertionTargetResolver
    {
        internal readonly BridgeTarget Metadata;
        internal Guid Instance = Guid.NewGuid();
        internal int Calls;
        internal bool Missing;
        internal Resolver(CommitOrigin origin) => Metadata = new BridgeTarget
        { SessionId = origin.SessionId, ClientId = origin.ClientId, Epoch = origin.Epoch, Revision = 4,
            Status = "Observed", Trusted = true, Responding = false };
        public InsertionTargetModel? Resolve(IntPtr window, int owner, CancellationToken cancellation)
        { Calls++; cancellation.ThrowIfCancellationRequested(); return Missing ? null : new InsertionTargetModel(Instance, window, owner, Metadata); }
    }
    private sealed class Clipboard : IUiaPasteClipboard
    {
        internal string? Text = "SYNTHETIC-PREVIOUS-CLIPBOARD";
        internal UiaClipboardSaveStatus Status = UiaClipboardSaveStatus.Saved;
        internal int Saves, Sets, Restores;
        internal bool SetOk = true;
        internal Action? Saving;
        public UiaClipboardSave Save()
        { Saves++; Saving?.Invoke(); return new UiaClipboardSave(Status, Status == UiaClipboardSaveStatus.Saved ? new UiaClipboardSnapshot(Text) : null); }
        public bool TrySetText(string text) { Sets++; if (!SetOk) return false; Text = text; return true; }
        public bool Restore(UiaClipboardSnapshot snapshot) { Restores++; Text = snapshot.Text; return true; }
    }
    private sealed class Keys : IUiaKeySender
    {
        internal readonly List<UiaKeyChord> Sent = new List<UiaKeyChord>();
        internal readonly InputUiaProviderRegressionTests.FEl Input;
        internal readonly Clipboard Clipboard;
        internal bool Mismatch, Refuse;
        // True models a real composer: Ctrl+V inserts at the caret (the end), appending to existing text, instead of replacing an empty draft.
        internal bool Append;
        // Ctrl+End: moves the caret to the end and clears a selection (never changes text). It can be made ineffective or refused.
        internal bool CaretToEndWorks = true, RefuseCaretKey;
        internal Action? AfterSend;
        internal Keys(InputUiaProviderRegressionTests.FEl input, Clipboard clipboard) { Input = input; Clipboard = clipboard; }
        public UiaKeySendResult Send(UiaKeyChord chord, IntPtr expectedForeground)
        {
            Sent.Add(chord);
            if (chord == UiaKeyChord.CaretToEnd)
            {
                if (RefuseCaretKey) return UiaKeySendResult.NotSent;
                if (CaretToEndWorks) { Input.CaretEnd = true; Input.Selection = false; }
                return UiaKeySendResult.Sent;
            }
            if (Refuse) return UiaKeySendResult.NotSent;
            Input.Text = Mismatch ? "SYNTHETIC-MISMATCH" : Append ? Input.Text + Clipboard.Text : Clipboard.Text!;
            AfterSend?.Invoke();
            return UiaKeySendResult.Sent;
        }
    }
    // Test-only sender: the production invoker lives in UiaRealSender.cs and is never linked here. It routes through the same
    // guarded provider send, so these tests exercise the real guard logic against fake UIA elements.
    private sealed class TestSender : IUiaSendInvoker
    {
        private readonly World world;
        internal TestSender(World world) => this.world = world;
        public bool EnforcesMutationBoundaryGuard => true;
        public SendStatus Send(UiaMutationGuard guard) => world.Rig.Provider.InvokeSend(guard);
    }
    private sealed class Clicker : IUiaInputClicker
    {
        internal int Calls;
        internal bool Ok = true;
        internal Action? After;
        public bool Click(IUiaElement input, IntPtr window, int owner)
        { Calls++; ((InputUiaProviderRegressionTests.FEl)input).Focus = Ok; After?.Invoke(); return Ok; }
    }
    private sealed class Surfaces : IInsertionRecoverySurfaceFactory
    {
        internal Surface? Last;
        internal int Calls;
        internal bool Fail;
        public IntPtr RecoveryWindow => new IntPtr(0x3000);
        public IOriginRecoverySurface Create(ExternalDraftBinding binding)
        { Calls++; if (Fail) throw new InvalidOperationException("Synthetic surface failure."); return Last = new Surface(binding); }
    }
    private sealed class Surface : IOriginRecoverySurface
    {
        private readonly ExternalDraftBinding binding;
        internal RecoveryPresentation? Last;
        internal Surface(ExternalDraftBinding binding) => this.binding = binding;
        public Guid InstanceId => binding.InstanceId;
        public IntPtr Window => binding.Window;
        public bool IsAlive => true;
        public void Present(RecoveryPresentation presentation) => Last = presentation;
    }
    private sealed class Adapter : IInsertionAdapter
    {
        private readonly World world;
        private readonly UiaDraftHelper helper;
        internal Adapter(World world, InsertionTargetModel target)
        {
            this.world = world;
            world.Rig.Provider = UiaChatProvider.Attach(world.Rig.Desktop, world.Rig.Tree, Window, Owner, target.Origin,
                world.AllowBusy || world.AllowNonEmpty ? new UiaProviderOptions(allowBusyDraft: world.AllowBusy, allowNonEmptyDraft: world.AllowNonEmpty) : null,
                paste: new UiaPasteServices(world.PasteClipboard, world.Keys, verifyAttempts: 1, verifyInterval: TimeSpan.Zero));
            helper = world.Rig.Helper(allowBusy: world.AllowBusy, sender: world.AutoSend ? new TestSender(world) : null, sendAuthorized: world.AutoSend, allowNonEmpty: world.AllowNonEmpty);
            Target = new UiaCommitTarget(helper);
        }
        public ICommitTarget Target { get; }
        public UiaInsertionReport Report => helper.LastReport;
        public UiaProviderRefusal ProviderRefusal => world.Rig.Provider.LastRefusal;
        public void SetMutationAdmission(Func<bool> admitMutation) => world.Rig.Provider.MutationAdmission = admitMutation;
        public UiaBeginResult Begin(Guid request, CommitOrigin origin, CancellationToken cancellation) => helper.Begin(request, origin, cancellation);
        public UiaProviderRefusal Focus(ExternalDraftBinding binding, CancellationToken cancellation)
        {
            world.FocusCalls++;
            if (world.CancelOnFocus != null) world.CancelOnFocus.Cancel();
            return world.Rig.Provider.FocusIdentifiedInput(new UiaGuardedInputFocuser(world.Rig.Desktop, world.Clicker), binding, cancellation);
        }
        public void Dispose() { helper.End(helper.ActiveRequestId); world.Rig.Provider.Dispose(); }
    }
    private sealed class World : IDisposable
    {
        internal readonly InputUiaProviderRegressionTests.Rig Rig = new InputUiaProviderRegressionTests.Rig(attach: false);
        internal readonly Resolver Resolver;
        internal readonly Clipboard PasteClipboard = new Clipboard(), RecoveryClipboard = new Clipboard();
        internal readonly Keys Keys;
        internal readonly Clicker Clicker = new Clicker();
        internal readonly Surfaces Surfaces = new Surfaces();
        internal readonly List<string> Reports = new List<string>();
        internal int Factories, FocusCalls;
        internal CancellationTokenSource? CancelOnFocus;
        internal InsertionCoordinator Coordinator;
        internal readonly bool AllowBusy, AutoSend, AllowNonEmpty;
        internal World(long window = 0x2000, bool allowBusy = false, bool autoSend = false, bool allowNonEmpty = false)
        {
            AllowBusy = allowBusy; AutoSend = autoSend; AllowNonEmpty = allowNonEmpty;
            Rig.Input.Value = false; Rig.Input.ReadOnly = null;
            Resolver = new Resolver(Rig.Origin); Keys = new Keys(Rig.Input, PasteClipboard) { Append = allowNonEmpty };
            Coordinator = Create("1", "1", window)!;
        }
        internal InsertionCoordinator? Create(string? insert, string? capture, long window = 0x2000) =>
            InsertionCoordinator.Create(insert, capture, Guid.NewGuid(), new IntPtr(window), Owner, Resolver,
                target => { Factories++; return LastAdapter = new Adapter(this, target); }, RecoveryClipboard, Surfaces, Reports.Add, allowBusyDraft: AllowBusy, autoSend: AutoSend);
        internal Adapter? LastAdapter;
        public void Dispose() { Coordinator.Dispose(); Rig.Dispose(); }
    }

    // The focus step is tried again a few times (a click held back by a key still down, a window still taking focus) before it is refused.
    private static void FocusRetryCases()
    {
        using (var world = new World())
        {
            world.Coordinator.Prepare(CancellationToken.None);
            world.Rig.Input.Focus = false; world.Clicker.Ok = false;
            world.Clicker.After = () => { if (world.Clicker.Calls >= 2) world.Clicker.Ok = true; };
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Clicker.Calls == 3 && world.Rig.Input.Text == Payload && !world.Coordinator.Recovery.Available,
                "A focus that took two retries was not inserted: calls=" + world.Clicker.Calls + " " + string.Join(" | ", world.Reports));
            Check(world.Reports.Count(line => line.StartsWith("insertion-focus-retried")) == 2, "The focus retries were not logged.");
        }
        using (var world = new World())
        {
            world.Coordinator.Prepare(CancellationToken.None);
            world.Rig.Input.Focus = false; world.Clicker.Ok = false;
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available && world.Clicker.Calls == 1 + InsertionCoordinator.FocusRetries &&
                world.Coordinator.Refusal == "NotFocused", "A focus that never worked was not limited to the retries and sent to recovery: calls=" + world.Clicker.Calls);
        }
    }

    // A recording that started while another window was in front could not be bound. Once the chat window is in front again, binding is
    // retried once before the text is inserted; any other refusal stands.
    private static void RebindCases()
    {
        using (var world = new World())
        {
            IntPtr front = world.Rig.Desktop.Foreground;
            world.Rig.Desktop.Foreground = new IntPtr(9);
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Refusal == "ForegroundChanged" && world.Coordinator.CanRebind, "A start behind another window was not marked for re-binding: " + world.Coordinator.Refusal);
            world.Coordinator.Rebind(CancellationToken.None);
            Check(world.Coordinator.Refusal == "ForegroundChanged" && world.Coordinator.CanRebind, "Re-binding while still behind another window did not stay refused.");
            world.Rig.Desktop.Foreground = front;
            world.Coordinator.Rebind(CancellationToken.None);
            Check(world.Coordinator.Refusal == "None" && !world.Coordinator.CanRebind && world.Reports.Contains("insertion-rebind"), "Re-binding with the chat in front did not bind: " + world.Coordinator.Refusal);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Payload && !world.Coordinator.Recovery.Available,
                "The text was not inserted after re-binding: " + string.Join(" | ", world.Reports));
        }
        using (var world = new World())
        {
            world.Resolver.Metadata.Trusted = false;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.CanRebind, "An untrusted start was marked for re-binding.");
            world.Coordinator.Rebind(CancellationToken.None);
            Check(!world.Reports.Contains("insertion-rebind") && !world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available,
                "An untrusted start was retried instead of going to recovery.");
        }
        using (var world = new World())
        {
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.CanRebind, "A successful start was marked for re-binding.");
            world.Coordinator.Rebind(CancellationToken.None);
            Check(!world.Reports.Contains("insertion-rebind") && world.Coordinator.Complete(Payload, CancellationToken.None), "A bound start was re-bound.");
        }
    }

    // A responding chat still has an editable composer: with the busy allowance the transcript is appended to the empty draft
    // by Paste only, and neither Send nor Steer is ever invoked. Every other guard still refuses to a recoverable failure.
    private static void BusyInsertCases()
    {
        var busyStop = new Func<World, InputUiaProviderRegressionTests.FEl>(w => new InputUiaProviderRegressionTests.FEl { NameValue = "Stop", Key = "busy-stop" });
        foreach (string phase in new[] { "busy-at-start", "busy-at-complete" })
        using (var world = new World(allowBusy: true))
        {
            bool atStart = phase == "busy-at-start";
            if (atStart) { world.Resolver.Metadata.Responding = true; world.Rig.Tree.Buttons.Add(busyStop(world)); }
            world.Coordinator.Prepare(CancellationToken.None);
            if (!atStart) { world.Resolver.Metadata.Responding = true; world.Rig.Tree.Buttons.Add(busyStop(world)); }
            Check(world.Coordinator.Complete(Payload, CancellationToken.None),
                "A responding chat refused a draft insertion: " + phase + " (" + string.Join(" | ", world.Reports) + "; provider refusal " +
                world.Rig.Provider.LastRefusal + "; adapter report " + world.LastAdapter?.Report.Stage + "/" + world.LastAdapter?.Report.Reason + "; focus calls " + world.FocusCalls + "; keys " + world.Keys.Sent.Count + "; input '" + world.Rig.Input.Text + "')");
            Check(world.Rig.Input.Text == Payload && world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }), "Busy insertion sent something other than Paste: " + phase);
            Check(world.Rig.Send.Sets.Count == 0 && world.Surfaces.Calls == 0 && !world.Coordinator.Recovery.Available, "Busy insertion sent, steered or displayed recovery: " + phase);
            Check(world.Reports.All(line => !line.Contains(Payload) && !line.Contains("ChatBusy")), "Busy insertion leaked text or reported a busy refusal: " + phase);
        }
        var stillGuarded = new (string Name, Action<World> Before)[]
        {
            ("untrusted", w => w.Resolver.Metadata.Trusted = false),
            ("nonempty", w => w.Rig.Input.Text = "SYNTHETIC-USER-DRAFT"),
            ("missing", w => w.Resolver.Missing = true),
            ("not-foreground", w => w.Rig.Desktop.Foreground = new IntPtr(9)),
        };
        foreach (var item in stillGuarded)
        {
            using var world = new World(allowBusy: true);
            world.Resolver.Metadata.Responding = true; world.Rig.Tree.Buttons.Add(busyStop(world)); item.Before(world);
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available,
                "The busy allowance relaxed another guard: " + item.Name);
            Check(world.Rig.Input.Text != Payload && world.Rig.Send.Sets.Count == 0, "A refused busy insertion changed the draft or sent: " + item.Name);
        }
    }

    // Dictating into a composer that already has text appends to it (found live: the draft was refused to recovery). It is appended
    // only with the caret at the very end and nothing selected, verified as old text plus the payload exactly, and never sent.
    private static void ExistingDraftCases()
    {
        const string Typed = "SYNTHETIC-USER-DRAFT";
        foreach (bool autoSend in new[] { false, true })
        using (var world = new World(allowBusy: true, autoSend: autoSend, allowNonEmpty: true))
        {
            world.Rig.Input.Text = Typed;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None), "A typed draft was refused instead of appended to (auto-send " + autoSend + ").");
            Check(world.Rig.Input.Text == Typed + " " + Payload && world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }),
                "The transcript was not appended after the typed text with a single space (auto-send " + autoSend + ").");
            Check(world.Rig.Send.Invokes == 0 && world.Surfaces.Calls == 0 && !world.Coordinator.Recovery.Available,
                "An existing draft was sent to or routed to recovery (auto-send " + autoSend + ").");
            Check(world.Reports.Contains("insertion-complete:InsertedNoSend" + (autoSend ? ":ExistingDraft" : "")), "An existing-draft insertion was not reported as inserted only: " +
                string.Join(" | ", world.Reports));
        }
        // A typed draft that ends in whitespace needs no extra space.
        using (var world = new World(allowBusy: true, allowNonEmpty: true))
        {
            world.Rig.Input.Text = Typed + " ";
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Typed + " " + Payload, "A trailing-space draft got a doubled space.");
        }
        // Found live: a draft whose caret was not at the end, or that had a selection, was refused at the START of recording.
        // Dictation means "append", so the caret is moved to the end (Ctrl+End changes no text), verified there, and only then pasted.
        foreach (string state in new[] { "caret-not-at-end", "selection", "caret-not-at-end-and-selection" })
        using (var world = new World(allowBusy: true, allowNonEmpty: true))
        {
            world.Rig.Input.Text = Typed;
            if (state != "selection") world.Rig.Input.CaretEnd = false;
            if (state != "caret-not-at-end") world.Rig.Input.Selection = true;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Typed + " " + Payload &&
                world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.CaretToEnd, UiaKeyChord.Paste }) && world.Rig.Send.Invokes == 0 && world.Surfaces.Calls == 0,
                "A draft with the caret elsewhere or a selection was not normalized and appended: " + state);
        }
        // An already-correct caret needs no extra key.
        using (var world = new World(allowBusy: true, allowNonEmpty: true))
        {
            world.Rig.Input.Text = Typed;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }), "A caret already at the end still got an extra key.");
        }
        // Anything that still cannot be verified at the end after the move is refused to recovery with nothing pasted or changed.
        foreach (string state in new[] { "caret-unknown", "key-ineffective", "key-refused" })
        using (var world = new World(allowBusy: true, allowNonEmpty: true))
        {
            world.Rig.Input.Text = Typed;
            world.Rig.Input.CaretEnd = false;
            if (state == "caret-unknown") world.Rig.Input.CaretFault = true;
            else if (state == "key-ineffective") world.Keys.CaretToEndWorks = false;
            else world.Keys.RefuseCaretKey = true;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Typed &&
                world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.CaretToEnd }) && world.Coordinator.Recovery.Available && world.PasteClipboard.Sets == 0,
                "An unverifiable caret was pasted into, or the clipboard was touched: " + state);
        }
        // The text changing between the check and the keys (a mid-text edit) is refused or recovered, never silently accepted.
        using (var world = new World(allowBusy: true, allowNonEmpty: true))
        {
            world.Rig.Input.Text = Typed;
            world.Coordinator.Prepare(CancellationToken.None);
            world.Rig.Input.Text = Typed + " more typing";
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Keys.Sent.Count == 0, "A draft edited after the check was pasted into.");
        }
        // Without the opt-in a non-empty draft is still refused exactly as before.
        using (var world = new World(allowBusy: true))
        {
            world.Rig.Input.Text = Typed;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Typed && world.Keys.Sent.Count == 0,
                "The non-empty-draft refusal changed without the opt-in.");
        }
    }

    // "Send after inserting": only when the user's setting was on, the composer was verified empty, the chat is idle at that exact
    // moment, and the draft equals the inserted text. The Send button is pressed once and never retried; Stop/Steer never.
    private static void AutoSendCases()
    {
        var stop = new Func<InputUiaProviderRegressionTests.FEl>(() => new InputUiaProviderRegressionTests.FEl { NameValue = "Stop", Key = "busy-stop" });
        using (var world = new World(allowBusy: true, autoSend: true))
        {
            world.Coordinator.Prepare(CancellationToken.None);
            // The controller's real admission is single-use: the first mutating call (the paste) claims it and every later call is
            // refused (CaptureControllerServer.Request.AdmitInsertion). The send must work with such a permit; a reusable test permit
            // hid exactly this bug in the first live run.
            bool claimed = false;
            Func<bool> singleUse = () => { if (claimed) return false; claimed = true; return true; };
            var phases = new List<string>();
            int sendsWhenPhased = -1;
            Check(world.Coordinator.Complete(Payload, CancellationToken.None, singleUse, phase => { phases.Add(phase); sendsWhenPhased = world.Rig.Send.Invokes; }), "An idle empty chat refused insertion with auto-send on.");
            Check(phases.SequenceEqual(new[] { "Sending" }) && sendsWhenPhased == 0 && world.Rig.Input.Text == Payload,
                "The Sending phase was not announced exactly once, after the text was in and before Send was pressed: " + string.Join(",", phases) + " sends=" + sendsWhenPhased);
            Check(claimed && world.Rig.Send.Invokes == 1, "A single-use admission starved the send.");
            Check(world.Rig.Input.Text == Payload && world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }) && world.Rig.Send.Invokes == 1,
                "Auto-send did not insert by Paste and press Send exactly once.");
            Check(world.Surfaces.Calls == 0 && !world.Coordinator.Recovery.Available && world.Reports.Contains("insertion-complete:InsertedAndSent"),
                "A sent transcript was routed to recovery or not reported as sent.");
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Send.Invokes == 1, "A replay pressed Send a second time.");
            Check(world.Reports.All(line => !line.Contains(Payload)), "Auto-send diagnostics leaked a transcript.");
        }
        using (var world = new World(allowBusy: true, autoSend: false))
        {
            world.Coordinator.Prepare(CancellationToken.None);
            var offPhases = new List<string>();
            Check(world.Coordinator.Complete(Payload, CancellationToken.None, null, offPhases.Add) && world.Rig.Input.Text == Payload && world.Rig.Send.Invokes == 0 &&
                world.Reports.Contains("insertion-complete:InsertedNoSend"), "With auto-send off an idle chat was sent to.");
            Check(offPhases.Count == 0, "A Sending phase was announced although nothing is sent.");
        }
        // The recording stopped at the maximum length: inserted for the user to finish, never sent, whatever the setting said at the start.
        using (var world = new World(allowBusy: true, autoSend: true))
        {
            world.Coordinator.Prepare(CancellationToken.None);
            world.Coordinator.SuppressSend();
            world.Coordinator.SuppressSend();
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Payload && world.Rig.Send.Invokes == 0 &&
                world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }) && world.Surfaces.Calls == 0 && !world.Coordinator.Recovery.Available,
                "A recording that hit the limit was sent, or not inserted.");
            Check(world.Reports.Count(line => line == "insertion-send-suppressed:RecordingLimit") == 1 && world.Reports.Contains("insertion-complete:InsertedNoSend") &&
                !world.Reports.Contains("insertion-complete:InsertedAndSent"), "The suppressed send was not reported once as inserted only.");
        }
        foreach (string phase in new[] { "busy-at-start", "busy-after-insert" })
        using (var world = new World(allowBusy: true, autoSend: true))
        {
            InputUiaProviderRegressionTests.FEl busy = stop();
            void MakeBusy() { world.Resolver.Metadata.Responding = true; world.Rig.Tree.Buttons.Add(busy); }
            if (phase == "busy-at-start") MakeBusy(); else world.Keys.AfterSend = MakeBusy;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Payload, "A working chat refused a draft-only insertion: " + phase);
            Check(world.Rig.Send.Invokes == 0 && busy.Invokes == 0 && world.Surfaces.Calls == 0 && !world.Coordinator.Recovery.Available,
                "A working chat was sent to, steered, stopped or sent to recovery: " + phase);
            Check(world.Reports.Any(line => line.StartsWith("insertion-complete:InsertedNoSend", StringComparison.Ordinal)), "A working chat was not reported as inserted only: " + phase);
        }
        // The request being cancelled (for example the owner leaving) after the paste but before the press: inserted, never sent.
        using (var world = new World(allowBusy: true, autoSend: true))
        {
            using var lifetime = new CancellationTokenSource();
            world.Coordinator.Prepare(lifetime.Token);
            world.Keys.AfterSend = () => lifetime.Cancel();
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Input.Text == Payload && world.Rig.Send.Invokes == 0 &&
                world.Surfaces.Calls == 0, "A cancelled request sent, or routed inserted text to recovery.");
        }
        // A refusal names its reason in the controller diagnostics (content-free), so a live failure is attributable.
        using (var world = new World(allowBusy: true, autoSend: true))
        {
            world.Keys.AfterSend = () => world.Rig.Send.EnabledValue = false;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Send.Invokes == 0 &&
                world.Reports.Any(line => line.StartsWith("insertion-refused:SendButtonUnavailable", StringComparison.Ordinal)),
                "A rejected send did not log its reason: " + string.Join(" | ", world.Reports));
        }
        // A non-empty composer is never sent (it is refused to recovery by the empty-draft guard, as before).
        using (var world = new World(allowBusy: true, autoSend: true))
        {
            world.Rig.Input.Text = "SYNTHETIC-USER-DRAFT";
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Rig.Send.Invokes == 0 && world.Rig.Input.Text == "SYNTHETIC-USER-DRAFT",
                "A non-empty composer was sent to or overwritten.");
        }
        // The press itself failing, or the provider rejecting it, never routes the inserted text to recovery or retries.
        // (A draft edited after insertion is covered at the provider and adapter level, where the read-back precedes the press.)
        foreach (string failure in new[] { "press-fault", "send-disabled-after-insert" })
        using (var world = new World(allowBusy: true, autoSend: true))
        {
            if (failure == "press-fault") world.Rig.Send.InvokeFault = new IOException("Synthetic press failure.");
            else world.Keys.AfterSend = () => world.Rig.Send.EnabledValue = false;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(world.Coordinator.Complete(Payload, CancellationToken.None) && world.Surfaces.Calls == 0 && !world.Coordinator.Recovery.Available,
                "A failed or rejected send routed inserted text to recovery: " + failure);
            Check(world.Rig.Send.Invokes == (failure == "press-fault" ? 1 : 0), "Send was retried, or pressed after the state changed: " + failure);
        }
    }

    private static void RetryCases()
    {
        foreach (bool autoSend in new[] { false, true })
        using (var world = new World(autoSend: autoSend))
        {
            world.Coordinator.RetryInsertion = () => world.Coordinator.TryAgain(() => true, CancellationToken.None);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available,
                "A failed first insertion did not retain the transcript for retry.");
            Action retry = world.Surfaces.Last!.Last!.Retry!;
            Check(retry != null && !world.Coordinator.Recovery.TextMayBeInDraft, "A safe recovery did not offer retry.");
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Saved;
            retry!();
            Check(world.Rig.Input.Text == Payload && !world.Coordinator.Recovery.Available && world.Surfaces.Last.Last!.Retry == null,
                "A successful retry did not insert exactly the kept transcript and release recovery.");
            Check(world.Rig.Send.Invokes == 0 && world.Surfaces.Calls == 1 && world.RecoveryClipboard.Sets == 0,
                "A retry sent, copied automatically or opened another recovery surface.");
            int keys = world.Keys.Sent.Count;
            retry!();
            Check(world.Keys.Sent.Count == keys && world.Surfaces.Last.Last!.Notice!.Reason == CommitMessages.AlreadyDecided,
                "A stale successful retry inserted twice.");
        }

        using (var world = new World())
        {
            world.Coordinator.RetryInsertion = () => world.Coordinator.TryAgain(() => true, CancellationToken.None);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available,
                "The observation-refresh fixture did not retain recovery.");
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Saved;
            world.Resolver.Metadata.Epoch = Guid.NewGuid();
            world.Resolver.Metadata.Revision++;
            world.Surfaces.Last!.Last!.Retry!();
            Check(world.Rig.Input.Text == Payload && !world.Coordinator.Recovery.Available,
                "A recreated observation epoch blocked a safe retry.");
        }

        var refusals = new (string Name, Action<World> Change)[]
        {
            ("other-chat", w => w.Resolver.Metadata.SessionId = Guid.NewGuid()),
            ("other-instance", w => w.Resolver.Instance = Guid.NewGuid()),
            ("changed-draft", w => { w.Resolver.Metadata.Revision++; w.Rig.Input.Text = "SYNTHETIC-NEW-DRAFT"; }),
            ("missing", w => w.Resolver.Missing = true),
            ("untrusted", w => w.Resolver.Metadata.Trusted = false),
            ("window-gone", w => w.Rig.Desktop.Owners.Clear()),
            ("clipboard-busy", w => w.PasteClipboard.Status = UiaClipboardSaveStatus.Busy),
        };
        foreach (var item in refusals)
        using (var world = new World())
        {
            world.Coordinator.RetryInsertion = () => world.Coordinator.TryAgain(() => true, CancellationToken.None);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None), "Retry fixture unexpectedly inserted.");
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Saved;
            item.Change(world);
            string before = world.Rig.Input.Text;
            world.Surfaces.Last!.Last!.Retry!();
            Check(world.Rig.Input.Text == before && world.Coordinator.Recovery.Transcript == Payload && world.Surfaces.Calls == 1,
                "A refused retry changed a draft or lost the original transcript: " + item.Name);
            Check(world.Surfaces.Last.Last!.Notice!.Reason == "RetryFailed" && world.Surfaces.Last.Last.Copy != null &&
                world.Surfaces.Last.Last.Dismiss != null && world.Surfaces.Last.Last.Retry != null && world.Rig.Send.Invokes == 0,
                "A refused retry lost its notice/actions or sent: " + item.Name);
            Check(world.Reports.All(line => !line.Contains(Payload)), "Retry diagnostics leaked the retained text.");
            if (item.Name == "clipboard-busy")
            {
                world.PasteClipboard.Status = UiaClipboardSaveStatus.Saved;
                world.Surfaces.Last.Last.Retry!();
                Check(world.Rig.Input.Text == Payload && !world.Coordinator.Recovery.Available && world.Surfaces.Calls == 1,
                    "A retry after another recoverable retry failure did not succeed on the same recovery window.");
            }
        }

        using (var world = new World())
        {
            world.Coordinator.RetryInsertion = () => world.Coordinator.TryAgain(() => true, CancellationToken.None);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.Prepare(CancellationToken.None);
            world.Coordinator.Complete(Payload, CancellationToken.None);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Saved;
            world.Keys.Mismatch = true;
            Action stale = world.Surfaces.Last!.Last!.Retry!;
            stale();
            Check(world.Coordinator.Recovery.Available && world.Coordinator.Recovery.TextMayBeInDraft && world.Surfaces.Last.Last!.Retry == null &&
                world.Surfaces.Last.Last.Notice!.Message.Contains("may already be"), "An unverified retry was offered again or falsely claimed nothing was inserted.");
            int keys = world.Keys.Sent.Count;
            stale(); world.Coordinator.RefreshRecovery();
            Check(world.Keys.Sent.Count == keys && world.Surfaces.Last.Last!.Retry == null && world.Coordinator.Recovery.TextMayBeInDraft,
                "A stale callback or refresh reopened an uncertain retry.");
            world.Surfaces.Last.Last.Copy!();
            Check(world.RecoveryClipboard.Text == Payload && !world.Coordinator.Recovery.Available,
                "An uncertain retry lost the original transcript's Copy action.");
        }

        foreach (bool throws in new[] { false, true })
        using (var world = new World())
        {
            world.Coordinator.RetryInsertion = () => world.Coordinator.TryAgain(
                () => throws ? throw new InvalidOperationException("Synthetic foreground failure.") : false, CancellationToken.None);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.Prepare(CancellationToken.None);
            world.Coordinator.Complete(Payload, CancellationToken.None);
            int factories = world.Factories;
            world.Surfaces.Last!.Last!.Retry!();
            Check(world.Factories == factories && world.Coordinator.Recovery.Transcript == Payload && world.Surfaces.Last.Last!.Notice!.Reason == "RetryFailed",
                "A failed foreground attempt created an insertion adapter or lost recovery.");
            if (throws) Check(world.Reports.Contains("insertion-retry-failed:InvalidOperationException"), "A retry exception was not reported.");
        }

        using (var world = new World())
        {
            world.Coordinator.RetryInsertion = () => world.Coordinator.TryAgain(() => true, CancellationToken.None);
            world.Resolver.Missing = true;
            world.Coordinator.Prepare(CancellationToken.None);
            world.Coordinator.Complete(Payload, CancellationToken.None);
            world.Resolver.Missing = false;
            Check(world.Surfaces.Last!.Last!.Retry == null && world.Coordinator.TryAgain(() => true, CancellationToken.None).Failure == "OriginUnavailable",
                "An unresolved original chat was allowed to rebind to the currently open chat.");
        }
        using (var world = new World())
        using (var cancellation = new CancellationTokenSource())
        {
            world.Coordinator.RetryInsertion = () => world.Coordinator.TryAgain(() => throw new InvalidOperationException("Must not bring forward."), cancellation.Token);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.Prepare(CancellationToken.None);
            world.Coordinator.Complete(Payload, CancellationToken.None);
            cancellation.Cancel();
            world.Surfaces.Last!.Last!.Retry!();
            Check(world.Factories == 1 && world.Coordinator.Recovery.Transcript == Payload && !world.Coordinator.Recovery.TextMayBeInDraft &&
                world.Reports.Contains("insertion-retry-failed:OperationCanceledException"), "A cancelled retry moved focus, created an adapter or discarded text.");
        }
    }

    private static void AsyncRetryCases()
    {
        using (var world = new World())
        {
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.RetryInsertionAsync = cancellation => Task.FromResult(new RecoveryRetryResult("RetryCancelled"));
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available,
                "The async retry fixture did not retain recovery.");
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Saved;
            Task retry = world.Surfaces.Last!.Last!.RetryAsync!(CancellationToken.None);
            retry.GetAwaiter().GetResult();
            Check(world.Rig.Input.Text.Length == 0 && world.Coordinator.Recovery.Available &&
                world.Surfaces.Last.Last!.RetryAsync != null && world.Surfaces.Last.Last.Copy != null &&
                world.Surfaces.Last.Last.Dismiss != null,
                "A superseded async retry inserted late or failed to restore recovery actions.");
        }

        using (var world = new World())
        {
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Busy;
            world.Coordinator.RetryInsertionAsync = cancellation => Task.FromResult(world.Coordinator.TryAgain(() => true, cancellation));
            world.Coordinator.Prepare(CancellationToken.None);
            world.Coordinator.Complete(Payload, CancellationToken.None);
            world.PasteClipboard.Status = UiaClipboardSaveStatus.Saved;
            world.Surfaces.Last!.Last!.RetryAsync!(CancellationToken.None).GetAwaiter().GetResult();
            Check(world.Rig.Input.Text == Payload && !world.Coordinator.Recovery.Available &&
                world.Surfaces.Last.Last!.RetryAsync == null && world.Surfaces.Last.Last.Copy == null &&
                world.Surfaces.Last.Last.Dismiss == null,
                "A successful async retry did not insert once or clear recovery actions.");
        }
    }

    private static void CoordinatorCases()
    {
        using (var world = new World())
        {
            foreach (string? insert in new[] { null, "0", "true", " 1", "1" })
            foreach (string? capture in new[] { null, "0", "true", "1 " })
                Check(world.Create(insert, capture) == null, "An unset or inexact gate enabled insertion.");
            Check(world.Resolver.Calls == 0 && world.Factories == 0 && world.FocusCalls == 0 && world.Surfaces.Calls == 0,
                "Gate-off touched an effect.");
            Reject<InvalidOperationException>(() => world.Coordinator.Complete(Payload, CancellationToken.None));
            world.Coordinator.Prepare(CancellationToken.None);
            Reject<InvalidOperationException>(() => world.Coordinator.Prepare(CancellationToken.None));
            Check(world.Coordinator.Complete(Payload, CancellationToken.None), "Exact-origin paste did not complete.");
            Check(world.Rig.Input.Text == Payload && world.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }), "Insertion sent something other than Paste.");
            Check(world.PasteClipboard.Restores == 1 && world.RecoveryClipboard.Sets == 0 && world.Surfaces.Calls == 0,
                "Successful paste failed to restore or displayed recovery.");
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Keys.Sent.Count == 1, "Replay inserted twice.");
            Check(world.Reports.All(line => !line.Contains(Payload)), "Diagnostics leaked a transcript.");
        }
        var cases = new (string Name, Action<World> Before, Action<World> After)[]
        {
            ("nonempty", w => w.Rig.Input.Text = "SYNTHETIC-USER-DRAFT", w => { }),
            ("busy-start", w => w.Resolver.Metadata.Responding = true, w => { }),
            ("missing-start", w => w.Resolver.Missing = true, w => { }),
            ("changed-draft", w => { }, w => w.Rig.Input.Text = "SYNTHETIC-USER-DRAFT"),
            ("edit-revert-revision", w => { }, w => w.Resolver.Metadata.Revision++),
            ("switched-chat", w => { }, w => w.Resolver.Metadata.Epoch = Guid.NewGuid()),
            ("switched-instance", w => { }, w => w.Resolver.Instance = Guid.NewGuid()),
            ("busy-complete", w => { }, w => w.Resolver.Metadata.Responding = true),
            ("window-gone", w => { }, w => w.Rig.Desktop.Owners.Clear()),
            ("focus-lost", w => { }, w => w.Rig.Desktop.Foreground = new IntPtr(9)),
            ("unsupported-clipboard", w => { }, w => w.PasteClipboard.Status = UiaClipboardSaveStatus.UnsupportedFormats),
            ("clipboard-busy", w => { }, w => w.PasteClipboard.Status = UiaClipboardSaveStatus.Busy),
            ("clipboard-write-failed", w => { }, w => w.PasteClipboard.SetOk = false),
            ("key-refused", w => { }, w => w.Keys.Refuse = true),
            ("readback-mismatch", w => { }, w => w.Keys.Mismatch = true),
            ("click-refused", w => { }, w => { w.Rig.Input.Focus = false; w.Clicker.Ok = false; }),
            ("origin-unreachable", w => { }, w => w.Resolver.Missing = true)
        };
        foreach (var item in cases)
        {
            using var world = new World(); item.Before(world); world.Coordinator.Prepare(CancellationToken.None); item.After(world);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None), "Refusal inserted: " + item.Name);
            Check(world.Coordinator.Recovery.Available && world.Surfaces.Last?.Last?.Copy != null, "Refusal lost Copy recovery: " + item.Name);
            Check(world.RecoveryClipboard.Sets == 0, "Refusal copied without explicit action: " + item.Name);
            Check(world.Keys.Sent.All(chord => chord == UiaKeyChord.Paste) && world.Rig.Send.Sets.Count == 0, "Refusal invoked Send.");
            if (item.Name != "readback-mismatch") Check(world.Rig.Input.Text != Payload, "A refused insertion changed the draft.");
            Check(world.Reports.All(line => !line.Contains(Payload)), "Refusal report leaked a transcript.");
            world.RecoveryClipboard.SetOk = false; world.Surfaces.Last!.Last!.Copy!();
            Check(world.Coordinator.Recovery.Available, "Failed Copy discarded recovery.");
            world.RecoveryClipboard.SetOk = true; world.Surfaces.Last.Last!.Copy!();
            Check(!world.Coordinator.Recovery.Available && world.RecoveryClipboard.Text == Payload, "Explicit Copy did not complete.");
        }
        using (var world = new World(0))
        {
            world.Coordinator.Prepare(CancellationToken.None);
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available &&
                world.Resolver.Calls == 0 && world.Factories == 0 && world.Surfaces.Last!.Window == world.Surfaces.RecoveryWindow,
                "Missing HWND did not recover without resolving a fabricated target.");
        }
        using (var world = new World())
        {
            world.Resolver.Missing = true; world.Coordinator.Prepare(CancellationToken.None); world.Surfaces.Fail = true;
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Coordinator.Recovery.Available,
                "Surface failure lost the retained transcript.");
            Check(world.Reports.Any(line => line.StartsWith("insertion-recovery-surface-unavailable:", StringComparison.Ordinal)),
                "Surface failure was hidden.");
            world.Surfaces.Fail = false; world.Coordinator.RefreshRecovery();
            world.Surfaces.Last!.Last!.Copy!();
            Check(!world.Coordinator.Recovery.Available && world.RecoveryClipboard.Text == Payload && world.Keys.Sent.Count == 0,
                "Retrying recovery presentation retried insertion or lost Copy.");
        }
        using (var world = new World())
        using (var cancellation = new CancellationTokenSource())
        {
            world.Coordinator.Prepare(CancellationToken.None); world.CancelOnFocus = cancellation;
            Reject<OperationCanceledException>(() => world.Coordinator.Complete(Payload, cancellation.Token));
            Check(world.Keys.Sent.Count == 0 && world.PasteClipboard.Sets == 0, "Cancellation during focus admitted a write.");
        }
        using (var world = new World())
        using (var cancellation = new CancellationTokenSource())
        {
            world.Coordinator.Prepare(CancellationToken.None); world.PasteClipboard.Saving = cancellation.Cancel;
            Check(!world.Coordinator.Complete(Payload, cancellation.Token) && world.PasteClipboard.Sets == 0 && world.Keys.Sent.Count == 0 &&
                !world.Coordinator.Recovery.Available, "Cancellation at clipboard-save boundary mutated or retained a cancelled transcript.");
        }
        using (var world = new World())
        {
            world.Coordinator.Prepare(CancellationToken.None); world.Coordinator.Cancel();
            Check(!world.Coordinator.Complete(Payload, CancellationToken.None) && world.Keys.Sent.Count == 0 && !world.Coordinator.Recovery.Available,
                "Cancelled request mutated or retained a transcript.");
        }
    }
    private static void FocusCases()
    {
        var mutations = new Action<InputUiaProviderRegressionTests.Rig>[]
        {
            rig => rig.Desktop.Owners.Clear(), rig => rig.Desktop.Owners[Window] = 8,
            rig => rig.Desktop.Ticks[Owner]++, rig => rig.Desktop.Foreground = new IntPtr(9),
            rig => rig.Input.Key = "changed", rig => rig.Input.Offscreen = true,
            rig => rig.Input.Password = true, rig => rig.Input.EnabledValue = false
        };
        foreach (var mutate in mutations)
        foreach (bool after in new[] { false, true })
        {
            using var rig = new InputUiaProviderRegressionTests.Rig(attach: false);
            rig.Input.Focus = false; var clicker = new Clicker();
            if (after) clicker.After = () => mutate(rig); else mutate(rig);
            var focuser = new UiaGuardedInputFocuser(rig.Desktop, clicker);
            Check(focuser.Focus(rig.Input, "rt-1", Window, Owner, 5555, CancellationToken.None) != UiaProviderRefusal.None,
                "Unsafe focus was admitted.");
            Check(clicker.Calls == (after ? 1 : 0), "Invalid preflight clicked an element.");
        }
        using (var rig = new InputUiaProviderRegressionTests.Rig(attach: false))
        {
            var clicker = new Clicker(); var focuser = new UiaGuardedInputFocuser(rig.Desktop, clicker);
            Check(focuser.Focus(rig.Input, "rt-1", Window, Owner, 5555, CancellationToken.None) == UiaProviderRefusal.None && clicker.Calls == 0,
                "Already-focused input was clicked.");
            rig.Input.Focus = false;
            Check(focuser.Focus(rig.Input, "rt-1", Window, Owner, 5555, CancellationToken.None) == UiaProviderRefusal.None && clicker.Calls == 1,
                "Verified identified input was not focused.");
        }
    }
    private sealed class CaptureAdapter : ICaptureInsertion
    {
        internal bool AllowStart = true, Inserted = true;
        internal int Prepared, Completed, Cancelled;
        internal string? Text;
        internal bool Hold, AdmitBeforeWait, CancelStateBeforeToken;
        internal CancellationToken CompleteCancellation;
        internal readonly TaskCompletionSource<bool> Entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<bool> Release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        internal bool AutoSendSeen;
        public Task<bool> PrepareAsync(long generation, long? window, bool autoSend, CancellationToken cancellation)
        { Prepared++; AutoSendSeen |= autoSend; return Task.FromResult(AllowStart); }
        public async Task<bool> CompleteAsync(long generation, string text, CancellationToken cancellation, Func<bool> admitMutation, Action<string> phase = null)
        {
            Completed++; Text = text; CompleteCancellation = cancellation;
            bool admitted = AdmitBeforeWait && admitMutation();
            Entered.TrySetResult(true);
            if (Hold) await Release.Task.ConfigureAwait(false);
            if (!admitted) cancellation.ThrowIfCancellationRequested();
            if (CancelStateBeforeToken)
                admitMutation.Target!.GetType().GetField("terminalState", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(admitMutation.Target, 2);
            return Inserted && (admitted || admitMutation());
        }
        public Task CancelAsync(long generation) { Cancelled++; return Task.CompletedTask; }
        internal int Suppressed;
        public Task SuppressSendAsync(long generation) { Suppressed++; return Task.CompletedTask; }
        internal bool RecoveryRetained;
        public Task<bool> RecoveryPendingAsync(long generation) => Task.FromResult(RecoveryRetained);
    }
    private static readonly string[] AllCaptureTests = { "success", "refused", "pending-recovery", "cancel", "owner-exit", "cancel-insertion-preflight",
        "cancel-after-admission", "cancel-state-before-token", "cancel-with-recovery", "autosend-start" };
    private static void CaptureCases(string[]? tests = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "vcv-insertion-probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "model.bin"), new byte[] { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 });
        const string logVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_LOG", modeVariable = "VSCOPILOTCHATVOICE_FAKE_PILL_MODE";
        string? previousLog = Environment.GetEnvironmentVariable(logVariable), previousMode = Environment.GetEnvironmentVariable(modeVariable);
        try
        {
            Environment.SetEnvironmentVariable(modeVariable, null);
            foreach (string test in tests ?? AllCaptureTests)
            {
                int pid = Process.GetCurrentProcess().Id, starts = 0;
                string pillLog = Path.Combine(root, test + ".pill.log");
                Environment.SetEnvironmentVariable(logVariable, pillLog);
                // cancel-with-recovery: insertion fails and a recovery is retained, then a late cancellation (Exp focus loss) arrives.
                var adapter = new CaptureAdapter { AllowStart = test != "pending-recovery", Inserted = test != "refused" && test != "cancel-with-recovery" && test != "autosend-start",
                    Hold = test.StartsWith("cancel-insertion", StringComparison.Ordinal) || test == "cancel-after-admission",
                    AdmitBeforeWait = test == "cancel-after-admission",
                    CancelStateBeforeToken = test == "cancel-state-before-token" || test == "cancel-with-recovery",
                    RecoveryRetained = test == "cancel-with-recovery" };
                var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var failures = new List<Exception>();
                var traces = new ConcurrentQueue<string>();
                using var cancellation = new CancellationTokenSource();
                using var pill = new CapturePill(Assembly.GetExecutingAssembly().Location, pid, traces.Enqueue,
                    handle => handle == 0x2000, () => null, traces.Enqueue);
                Task host = Task.Run(() => CaptureControllerServer.RunAsync(pid, () =>
                {
                    Interlocked.Increment(ref starts);
                    return new RecordingOperation(() => new InputBackendRegressionTests.Source(), 30, root,
                        @"Local\VsCopilotChatVoice.Recording.test." + Guid.NewGuid().ToString("N"));
                }, InputBackendRegressionTests.Engine(root, "ok"), cancellation.Token, () => ready.TrySetResult(true),
                    error => { lock (failures) failures.Add(error); }, pill: pill, trace: traces.Enqueue, insertion: adapter));
                Check(ready.Task.Wait(5000), "Fake insertion capture pipe was not ready.");
                Guid session = Guid.NewGuid();
                using var pipe = InputBackendRegressionTests.ConnectPipe(pid, pid, session, InputMessageKind.CaptureWindowMetadata);
                void Send(InputMessageKind kind) => InputControllerProtocol.WriteAsync(pipe,
                    new InputMessage(kind, session, 1, pid, kind == InputMessageKind.Start ? 0x2000 : (long?)null, null,
                        kind == InputMessageKind.Start && test == "autosend-start"), CancellationToken.None).GetAwaiter().GetResult();
                InputMessageKind Read()
                {
                    using var timeout = new CancellationTokenSource(12000);
                    InputMessage frame = InputControllerProtocol.ReadAsync(pipe, timeout.Token).GetAwaiter().GetResult();
                    Check(!InputControllerProtocol.Format(frame).Contains("transcription") && frame.Generation == 1, "Terminal IPC leaked payload or changed generation.");
                    return frame.Kind;
                }
                try
                {
                    Send(InputMessageKind.Start);
                    if (test == "pending-recovery") Check(Read() == InputMessageKind.Failed && starts == 0, "Pending recovery opened a capture source.");
                    else
                    {
                        Check(Read() == InputMessageKind.Ready, "Fake capture did not start after preparation.");
                        if (test == "owner-exit") cancellation.Cancel();
                        else if (test == "cancel") { Send(InputMessageKind.Cancel); Check(Read() == InputMessageKind.Cancelled, "Cancelled capture failed to clear insertion."); }
                        else
                        {
                            Send(InputMessageKind.Stop); Check(Read() == InputMessageKind.Stopped, "Fake capture did not stop.");
                            if (adapter.Hold)
                            {
                                Check(adapter.Entered.Task.Wait(6000), "Insertion fake never entered preflight.");
                                Check(SpinWait.SpinUntil(() => File.Exists(pillLog), 3000), "Fake pill did not start during insertion preflight.");
                                using (var file = new FileStream(pillLog, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                                using (var reader = new StreamReader(file))
                                    Check(!reader.ReadToEnd().Split('\n').Any(line => line.StartsWith("inserted ")),
                                        "Inserted success was published before CompleteAsync returned.");
                                Send(InputMessageKind.Cancel);
                                if (adapter.AdmitBeforeWait) Check(Read() == InputMessageKind.Ignored, "Late cancel claimed to undo an admitted mutation.");
                                else Check(SpinWait.SpinUntil(() => adapter.CompleteCancellation.IsCancellationRequested, 3000),
                                    "Cancel was not accepted during insertion preflight.");
                                adapter.Release.TrySetResult(true);
                            }
                            InputMessageKind expected = test == "cancel-insertion-preflight" || test == "cancel-state-before-token" ? InputMessageKind.Cancelled :
                                test == "refused" || test == "cancel-with-recovery" || test == "autosend-start" ? InputMessageKind.Failed : InputMessageKind.Complete;
                            InputMessageKind actual = Read();
                            Check(actual == expected, "Insertion outcome did not map to terminal status: " + test + " expected " + expected + ", actual " + actual);
                            Check(adapter.Completed == 1 && !string.IsNullOrEmpty(adapter.Text), "Successful transcription was discarded before insertion.");
                            if (test == "refused")
                                Check(traces.Any(trace => trace.Contains("terminal=Failed reason=InsertionRecovery pillFailure=RecoveryPending")),
                                    "An insertion refusal was incorrectly presented as a failed clipboard copy.");
                        }
                    }
                }
                finally
                {
                    cancellation.Cancel(); adapter.Release.TrySetResult(true); pipe.Dispose();
                    Check(SpinWait.SpinUntil(() => host.IsCompleted, 6000), "Insertion capture host did not retire.");
                    try { host.GetAwaiter().GetResult(); }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
                    Check(Directory.GetFiles(root, "vcv-record-*.wav").Length == 0, "Insertion capture retained a WAV.");
                }
                pill.Dispose();
                string[] pillLines = File.Exists(pillLog) ? File.ReadAllLines(pillLog) : Array.Empty<string>();
                bool insertedSuccess = test == "success" || test == "cancel-after-admission";
                Check(pillLines.Count(line => line.StartsWith("inserted ")) == (insertedSuccess ? 1 : 0) &&
                    !pillLines.Any(line => line.StartsWith("complete ")), "Controller published wrong insertion terminal: " + test +
                    " (pill log kinds: " + string.Join(",", pillLines.Select(line => line.Split(' ')[0])) + "; log exists: " + File.Exists(pillLog) +
                    "; traces: " + string.Join(" | ", traces.Take(12)) + ")");
                if (insertedSuccess)
                {
                    string id = pillLines.First(line => line.StartsWith("start ")).Substring(6);
                    Check(pillLines.Contains("inserted " + id) && Array.IndexOf(pillLines, "transcribing " + id) < Array.IndexOf(pillLines, "inserted " + id),
                        "Inserted terminal lost request identity or transcription ordering.");
                }
                if (test == "cancel" || test == "owner-exit") Check(adapter.Cancelled == 1 && adapter.Completed == 0, "Cancelled/owner-exited capture delivered a transcript.");
                if (test == "cancel-insertion-preflight") Check(adapter.Cancelled == 1, "Cancel during insertion preflight was ignored.");
                if (test == "cancel-state-before-token") Check(adapter.Cancelled == 1, "Accepted cancellation before token publication skipped cleanup.");
                if (test == "cancel-after-admission") Check(adapter.Cancelled == 0, "Late cancel misreported a committed insertion.");
                // The user's send-after-inserting choice reaches the insertion host only through a Start frame that asked for it.
                Check(adapter.AutoSendSeen == (test == "autosend-start"), "The send-after-inserting choice did not follow the Start frame: " + test);
                if (test == "cancel-with-recovery")
                    Check(adapter.Cancelled == 0 && traces.Any(trace => trace.Contains("terminal=Failed reason=InsertionRecovery pillFailure=RecoveryPending")),
                        "A late cancellation destroyed a pending recovery and its transcript.");
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable(logVariable, previousLog);
            Environment.SetEnvironmentVariable(modeVariable, previousMode);
            Directory.Delete(root, true);
        }
    }
    internal static int Run()
    {
        // The recovery-retention case runs first and alone: its assertions do not depend on the fake pill log, so it stays
        // meaningful even when the fake pill pipe fails (a pre-existing PipeFailed seen in the "success" case of 0.5.45).
        try { CoordinatorCases(); RetryCases(); AsyncRetryCases(); RebindCases(); FocusRetryCases(); BusyInsertCases(); ExistingDraftCases(); AutoSendCases(); FocusCases(); CaptureCases(new[] { "cancel-with-recovery", "autosend-start" }); CaptureCases(); Isolation(); }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        Console.WriteLine("PASS: gated insertion coordinator, focus and capture lifecycle, " + assertions + " assertions (fake effects only; no Send or live actions).");
        return 0;
    }

    private static void Isolation()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        Assembly controller = Assembly.LoadFrom(Path.Combine(directory, "VsCopilotChatVoice.InputController.exe"));
        foreach (string name in new[] { "UiaDraftHelper", "UiaChatProvider", "UiaStaWorker", "UiaRealDesktop", "UiaRealTree", "UiaRealElement",
            "UiaRealClipboard", "UiaRealKeySender", "UiaGuardedInputFocuser" })
            Check(controller.GetType("VsCopilotChatVoice.Gestures." + name, false) != null, "External controller is missing " + name);
        Check(controller.GetType("VsCopilotChatVoice.Gestures.UiaSmokeRunner", false) == null, "Controller includes the live smoke runner.");
        Type host = controller.GetType("VsCopilotChatVoice.InputController.CaptureInsertionHost", true)!;
        MethodInfo create = host.GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic)!;
        Check(create.Invoke(null, new object?[] { null, "1", Owner, new Action<string>(line => { }) }) == null &&
            create.Invoke(null, new object?[] { "1", null, Owner, new Action<string>(line => { }) }) == null,
            "Gate-off production composition starts a dispatcher or effect.");
        foreach (string binary in new[] { "VsCopilotChatVoice.Reader.exe", "VsCopilotChatVoice.VisualStudio.dll" })
        {
            Assembly isolated = Assembly.ReflectionOnlyLoadFrom(Path.Combine(directory, binary));
            foreach (string name in new[] { "VsCopilotChatVoice.Gestures.UiaChatProvider", "VsCopilotChatVoice.Gestures.UiaGuardedInputFocuser",
                "VsCopilotChatVoice.InputController.InsertionCoordinator", "VsCopilotChatVoice.InputController.CaptureInsertionHost" })
                Check(isolated.GetType(name, false) == null, "Insertion runtime entered " + binary);
        }
    }
}