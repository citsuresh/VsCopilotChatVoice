#nullable enable
using System;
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
        internal Keys(InputUiaProviderRegressionTests.FEl input, Clipboard clipboard) { Input = input; Clipboard = clipboard; }
        public UiaKeySendResult Send(UiaKeyChord chord, IntPtr expectedForeground)
        {
            Sent.Add(chord);
            if (Refuse) return UiaKeySendResult.NotSent;
            Input.Text = Mismatch ? "SYNTHETIC-MISMATCH" : Clipboard.Text!;
            return UiaKeySendResult.Sent;
        }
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
        internal Adapter(World world)
        {
            this.world = world;
            world.Rig.Provider = UiaChatProvider.Attach(world.Rig.Desktop, world.Rig.Tree, Window, Owner, world.Rig.Origin,
                paste: new UiaPasteServices(world.PasteClipboard, world.Keys, verifyAttempts: 1, verifyInterval: TimeSpan.Zero));
            helper = world.Rig.Helper(); Target = new UiaCommitTarget(helper);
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
        internal World(long window = 0x2000)
        {
            Rig.Input.Value = false; Rig.Input.ReadOnly = null;
            Resolver = new Resolver(Rig.Origin); Keys = new Keys(Rig.Input, PasteClipboard);
            Coordinator = Create("1", "1", window)!;
        }
        internal InsertionCoordinator? Create(string? insert, string? capture, long window = 0x2000) =>
            InsertionCoordinator.Create(insert, capture, Guid.NewGuid(), new IntPtr(window), Owner, Resolver,
                target => { Factories++; return new Adapter(this); }, RecoveryClipboard, Surfaces, Reports.Add);
        public void Dispose() { Coordinator.Dispose(); Rig.Dispose(); }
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
        public Task<bool> PrepareAsync(long generation, long? window, CancellationToken cancellation)
        { Prepared++; return Task.FromResult(AllowStart); }
        public async Task<bool> CompleteAsync(long generation, string text, CancellationToken cancellation, Func<bool> admitMutation)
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
    }
    private static void CaptureCases()
    {
        string root = Path.Combine(Path.GetTempPath(), "vcv-insertion-probe-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        File.WriteAllBytes(Path.Combine(root, "model.bin"), new byte[] { 0x6c, 0x6d, 0x67, 0x67, 1, 2, 3, 4 });
        try
        {
            foreach (string test in new[] { "success", "refused", "pending-recovery", "cancel", "owner-exit", "cancel-insertion-preflight", "cancel-after-admission", "cancel-state-before-token" })
            {
                int pid = Process.GetCurrentProcess().Id, starts = 0;
                var adapter = new CaptureAdapter { AllowStart = test != "pending-recovery", Inserted = test != "refused",
                    Hold = test.StartsWith("cancel-insertion", StringComparison.Ordinal) || test == "cancel-after-admission",
                    AdmitBeforeWait = test == "cancel-after-admission", CancelStateBeforeToken = test == "cancel-state-before-token" };
                var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                var failures = new List<Exception>();
                using var cancellation = new CancellationTokenSource();
                Task host = Task.Run(() => CaptureControllerServer.RunAsync(pid, () =>
                {
                    Interlocked.Increment(ref starts);
                    return new RecordingOperation(() => new InputBackendRegressionTests.Source(), 30, root,
                        @"Local\VsCopilotChatVoice.Recording.test." + Guid.NewGuid().ToString("N"));
                }, InputBackendRegressionTests.Engine(root, "ok"), cancellation.Token, () => ready.TrySetResult(true),
                    error => { lock (failures) failures.Add(error); }, insertion: adapter));
                Check(ready.Task.Wait(5000), "Fake insertion capture pipe was not ready.");
                Guid session = Guid.NewGuid();
                using var pipe = InputBackendRegressionTests.ConnectPipe(pid, pid, session, InputMessageKind.CaptureWindowMetadata);
                void Send(InputMessageKind kind) => InputControllerProtocol.WriteAsync(pipe,
                    new InputMessage(kind, session, 1, pid, kind == InputMessageKind.Start ? 0x2000 : (long?)null), CancellationToken.None).GetAwaiter().GetResult();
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
                                Send(InputMessageKind.Cancel);
                                if (adapter.AdmitBeforeWait) Check(Read() == InputMessageKind.Ignored, "Late cancel claimed to undo an admitted mutation.");
                                else Check(SpinWait.SpinUntil(() => adapter.CompleteCancellation.IsCancellationRequested, 3000),
                                    "Cancel was not accepted during insertion preflight.");
                                adapter.Release.TrySetResult(true);
                            }
                            InputMessageKind expected = test == "cancel-insertion-preflight" || test == "cancel-state-before-token" ? InputMessageKind.Cancelled :
                                test == "refused" ? InputMessageKind.Failed : InputMessageKind.Complete;
                            InputMessageKind actual = Read();
                            Check(actual == expected, "Insertion outcome did not map to terminal status: " + test + " expected " + expected + ", actual " + actual);
                            Check(adapter.Completed == 1 && !string.IsNullOrEmpty(adapter.Text), "Successful transcription was discarded before insertion.");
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
                if (test == "cancel" || test == "owner-exit") Check(adapter.Cancelled == 1 && adapter.Completed == 0, "Cancelled/owner-exited capture delivered a transcript.");
                if (test == "cancel-insertion-preflight") Check(adapter.Cancelled == 1, "Cancel during insertion preflight was ignored.");
                if (test == "cancel-state-before-token") Check(adapter.Cancelled == 1, "Accepted cancellation before token publication skipped cleanup.");
                if (test == "cancel-after-admission") Check(adapter.Cancelled == 0, "Late cancel misreported a committed insertion.");
            }
        }
        finally { Directory.Delete(root, true); }
    }
    internal static int Run()
    {
        try { CoordinatorCases(); FocusCases(); CaptureCases(); Isolation(); }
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