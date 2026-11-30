using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using VsCopilotChatVoice.Gestures;

// Offline probe for the real UI Automation provider, the single STA worker and the opt-in smoke logic. Every UI Automation,
// Win32 and process effect is a fake behind IUiaDesktop / IUiaTree / IUiaElement; nothing here touches a real window, a UIA
// provider, the clipboard, the keyboard, Send or a microphone, and nothing here loads UiaRealPlatform.cs (it is only
// source-scanned). The provider is an unwired, opt-in component.
internal static class InputUiaProviderRegressionTests
{
    private static int assertions;
    private const string Transcript = "SYNTHETIC-PROVIDER-TRANSCRIPT-318";
    private const string UserText = "SYNTHETIC-PROVIDER-DRAFT-577";
    private static readonly IntPtr Win = new IntPtr(0x2000);
    private const int Pid = 777;
    private const long StartTicks = 5555;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return true; }
        return false;
    }

    internal sealed class FEl : IUiaElement, IUiaSendButton
    {
        // Counts presses of this element; a Send button is the only element the provider may ever press.
        internal int Invokes;
        internal Exception InvokeFault;
        public void Invoke()
        {
            Touch(0);
            Invokes++;
            if (InvokeFault != null) throw InvokeFault;
        }

        internal string Key = "rt-1", NameValue = "Ask Copilot", Id = "WpfTextView", Class = "WpfTextView", Parent = "WpfTextViewHost";
        internal bool Offscreen, EnabledValue = true, Focus = true, Password, Value = true, TextP = true, Invokable;
        internal bool? ReadOnly = false;
        internal bool? TextReadOnly;
        internal bool Stale, Complete = true, ValueNull, CaretFault, CaretEnd = true, Selection = false;
        internal string Text = "", TextOverride;
        internal int Reads;
        internal readonly List<string> Sets = new List<string>();
        internal Exception SetFault, ReadFault;
        internal ManualResetEventSlim SetBlock;
        internal Action<string> SetHook;
        internal Func<string, string> SetTransform;

        private T Touch<T>(T value)
        {
            Reads++;
            if (Stale) throw new UiaElementStaleException();
            if (ReadFault != null) throw ReadFault;
            return value;
        }

        public string RuntimeKey => Touch(Key);
        public string Name => Touch(NameValue);
        public string AutomationId => Touch(Id);
        public string ClassName => Touch(Class);
        public string ParentAutomationId => Touch(Parent);
        public bool IsOffscreen => Touch(Offscreen);
        public bool IsEnabled => Touch(EnabledValue);
        public bool HasKeyboardFocus => Touch(Focus);
        public bool IsPassword => Touch(Password);
        public bool SupportsValue => Touch(Value);
        public bool SupportsText => Touch(TextP);
        public bool SupportsInvoke => Touch(Invokable);
        public bool? ValueIsReadOnly => Touch(ReadOnly);
        public bool? TextIsReadOnly => Touch(TextReadOnly);
        public string ReadValue() => Touch(ValueNull ? null : Text);
        public UiaTextRead ReadText(int max) => Touch(new UiaTextRead(TextOverride ?? Text, Complete));

        public UiaCaretRead ReadCaret()
        {
            Touch(0);
            if (CaretFault) throw new IOException("Synthetic caret fault.");
            return new UiaCaretRead(CaretEnd, Selection);
        }

        public void SetValue(string value)
        {
            Touch(0);
            Sets.Add(value);
            SetHook?.Invoke(value);
            SetBlock?.Wait();
            if (SetFault != null) throw SetFault;
            Text = SetTransform != null ? SetTransform(value) : value;
        }
    }

    internal sealed class FTree : IUiaTree
    {
        internal readonly List<FEl> Inputs = new List<FEl>();
        internal readonly List<FEl> Buttons = new List<FEl>();
        internal int Finds;
        internal bool Throw;
        internal ManualResetEventSlim Block;
        internal Action<int> OnFind;
        internal IntPtr LastWindow;
        internal string LastInput;
        internal string[] LastButtons;

        public UiaTreeFind Find(IntPtr window, string inputName, IReadOnlyList<string> buttonNames)
        {
            Finds++;
            LastWindow = window;
            LastInput = inputName;
            LastButtons = buttonNames.ToArray();
            OnFind?.Invoke(Finds);
            Block?.Wait();
            if (Throw) throw new IOException("Synthetic find fault.");
            return new UiaTreeFind(Inputs.Cast<IUiaElement>().ToList(), Buttons.Cast<IUiaElement>().ToList());
        }
    }

    internal sealed class FDesktop : IUiaDesktop
    {
        internal readonly Dictionary<IntPtr, int> Owners = new Dictionary<IntPtr, int>();
        internal readonly Dictionary<int, long> Ticks = new Dictionary<int, long>();
        internal IntPtr Foreground;
        internal bool Throw;
        internal ManualResetEventSlim Block;
        internal int Calls;

        public bool TryGetWindowOwner(IntPtr window, out int processId)
        {
            Calls++;
            Block?.Wait();
            if (Throw) throw new IOException("Synthetic desktop fault.");
            return Owners.TryGetValue(window, out processId);
        }

        public bool TryGetProcessStartTicks(int processId, out long startTicks)
        {
            Calls++;
            return Ticks.TryGetValue(processId, out startTicks);
        }

        public IntPtr ForegroundWindow() => Foreground;
    }

    internal sealed class Rig : IDisposable
    {
        internal readonly FDesktop Desktop = new FDesktop();
        internal readonly FTree Tree = new FTree();
        internal readonly FEl Input = new FEl();
        internal readonly FEl Send = new FEl { NameValue = "Send", Id = "SendButton", Class = "Button", Parent = "Controls", Key = "rt-send", Invokable = true, Value = false, TextP = false, ReadOnly = null };
        internal readonly CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "uia-provider-a", Guid.NewGuid());
        internal UiaChatProvider Provider;
        internal int Pauses;

        internal Rig(bool attach = true, int timeoutMs = 2000, UiaPasteServices paste = null)
        {
            Desktop.Owners[Win] = Pid;
            Desktop.Ticks[Pid] = StartTicks;
            Desktop.Foreground = Win;
            Tree.Inputs.Add(Input);
            Tree.Buttons.Add(Send);
            if (attach) Provider = UiaChatProvider.Attach(Desktop, Tree, Win, Pid, Origin, new UiaProviderOptions(TimeSpan.FromMilliseconds(timeoutMs)), null, paste);
        }

        internal UiaComposerObservation Observe() => Provider.Observer.Observe(Origin);

        internal UiaMutationGuard Guard(UiaComposerObservation obs, UiaMechanism mechanism = UiaMechanism.ValuePattern) =>
            new UiaMutationGuard(mechanism, Origin, obs.InstanceId, obs.ProcessId, obs.ProcessStartTicks, obs.Window, obs.PromptId, obs.Revision);

        internal UiaDraftHelper Helper(bool accept = true, int attempts = 3, bool allowBusy = false, IUiaSendInvoker sender = null, bool sendAuthorized = false,
            bool allowNonEmpty = false) =>
            new UiaDraftHelper(Provider.Observer, Provider.Writers, sender,
                new UiaInsertionOptions(enabled: true, allowNonEmptyDraft: allowNonEmpty, acceptBestEffortGuard: accept, readBackAttempts: attempts,
                    readBackInterval: TimeSpan.Zero, allowBusyDraft: allowBusy, sendAuthorized: sendAuthorized), d => Pauses++);

        public void Dispose() => Provider?.Dispose();
    }

    private static UiaProviderException Attaching(Action action)
    {
        try { action(); }
        catch (UiaProviderException ex) { return ex; }
        return null;
    }

    // ---- Options, tracker, worker ------------------------------------------------------------------------------

    private static void OptionsAndTracker()
    {
        UiaProviderOptions d = UiaProviderOptions.Default;
        Check(d.OperationTimeout == TimeSpan.FromSeconds(5) && d.InputName == "Ask Copilot" && d.InputIdentity == "WpfTextView" &&
            d.HostAutomationId == "WpfTextViewHost" && d.SendButtonName == "Send", "Provider defaults wrong.");
        Check(d.BusyButtonNames.SequenceEqual(new[] { "Stop", "Cancel" }), "Busy names wrong.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaProviderOptions(TimeSpan.FromMilliseconds(10))), "Tiny timeout accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaProviderOptions(TimeSpan.FromSeconds(61))), "Unbounded timeout accepted.");
        Check(Throws<ArgumentException>(() => new UiaProviderOptions(null, " ")), "Blank input name accepted.");
        Check(Throws<ArgumentException>(() => new UiaProviderOptions(null, "a", "")), "Blank identity accepted.");
        Check(Throws<ArgumentException>(() => new UiaProviderOptions(null, "a", "b", "")), "Blank host accepted.");
        Check(Throws<ArgumentException>(() => new UiaProviderOptions(null, "a", "b", "c", "")), "Blank send name accepted.");

        var t = new UiaRevisionTracker();
        Check(t.Current == 0, "Tracker not at zero.");
        Check(t.Observe("k", "a") == 1, "First observation is not revision 1.");
        Check(t.Observe("k", "a") == 1, "Unchanged text advanced the revision.");
        Check(t.Observe("k", "ab") == 2, "Changed text did not advance the revision.");
        Check(t.Observe("k", null) == 2, "An unreadable observation advanced the revision.");
        Check(t.Observe("k", "ab") == 2, "Text after an unreadable observation advanced the revision.");
        // Documented limitation: an edit that is made and reverted between two polls is invisible. This is exactly why the
        // revision is a best-effort preflight value and never an atomic guard.
        t.Observe("k", "ab");
        Check(t.Observe("k", "ab") == 2, "Revert limitation changed.");
        Check(t.Observe("other", "ab") == 1, "A new element key did not restart the revision.");
        t.Reset();
        Check(t.Current == 0, "Reset did not clear the revision.");
    }

    private static void WorkerBehavior()
    {
        using (var w = new UiaStaWorker())
        {
            Check(w.WorkerThreadId == 0 && w.WorkerApartment == null && !w.Poisoned, "Worker started eagerly.");
            Check(w.Run(() => 41 + 1, TimeSpan.FromSeconds(2)) == 42, "Worker did not return a result.");
            int first = w.WorkerThreadId;
            Check(first != 0 && first != Thread.CurrentThread.ManagedThreadId, "Worker ran on the caller thread.");
            Check(w.WorkerApartment == ApartmentState.STA, "Worker is not an STA thread.");
            int seen = w.Run(() => Thread.CurrentThread.ManagedThreadId, TimeSpan.FromSeconds(2));
            Check(seen == first && w.WorkerThreadId == first, "Worker did not keep a single thread.");
            Check(w.Run(() => Thread.CurrentThread.GetApartmentState(), TimeSpan.FromSeconds(2)) == ApartmentState.STA, "Job did not run in an STA apartment.");
            Check(w.Run(() => Thread.CurrentThread.IsBackground, TimeSpan.FromSeconds(2)), "Worker thread is not a background thread.");

            UiaWorkerJobException fault = null;
            try { w.Run<int>(() => throw new IOException("job fault"), TimeSpan.FromSeconds(2)); }
            catch (UiaWorkerJobException ex) { fault = ex; }
            Check(fault != null && fault.InnerException is IOException, "A job fault was not wrapped.");
            Check(!w.Poisoned, "A job fault poisoned the worker.");

            UiaWorkerJobException reentrant = null;
            try { w.Run(() => w.Run(() => 1, TimeSpan.FromSeconds(1)), TimeSpan.FromSeconds(2)); }
            catch (UiaWorkerJobException ex) { reentrant = ex; }
            Check(reentrant != null && reentrant.InnerException is InvalidOperationException, "Re-entrant job was allowed.");

            Check(Throws<ArgumentNullException>(() => w.Run<int>(null, TimeSpan.FromSeconds(1))), "Null job accepted.");
            Check(Throws<ArgumentOutOfRangeException>(() => w.Run(() => 1, TimeSpan.FromMilliseconds(10))), "Tiny worker timeout accepted.");
            Check(Throws<ArgumentOutOfRangeException>(() => w.Run(() => 1, TimeSpan.FromSeconds(61))), "Unbounded worker timeout accepted.");
        }
        Check(Throws<ArgumentException>(() => new UiaStaWorker(" ")), "Blank worker name accepted.");

        var disposed = new UiaStaWorker();
        disposed.Run(() => 1, TimeSpan.FromSeconds(2));
        disposed.Dispose();
        disposed.Dispose();
        UiaProviderException afterDispose = Attaching(() => disposed.Run(() => 1, TimeSpan.FromSeconds(1)));
        Check(afterDispose != null && afterDispose.Reason == UiaProviderRefusal.WorkerDisposed, "Disposed worker ran a job.");

        // A timeout poisons the worker; the abandoned job may still be running, so nothing else is ever queued.
        using (var gate = new ManualResetEventSlim(false))
        using (var w = new UiaStaWorker())
        {
            UiaProviderException timeout = Attaching(() => w.Run(() => { gate.Wait(); return 0; }, TimeSpan.FromMilliseconds(100)));
            Check(timeout != null && timeout.Reason == UiaProviderRefusal.WorkerTimeout && timeout.OperationMayHaveRun, "Started job timeout not reported as possibly running.");
            Check(w.Poisoned, "Timeout did not poison the worker.");
            UiaProviderException later = Attaching(() => w.Run(() => 1, TimeSpan.FromSeconds(1)));
            Check(later != null && later.Reason == UiaProviderRefusal.WorkerFaulted && !later.OperationMayHaveRun, "Poisoned worker accepted another job.");
            gate.Set();
            Check(!timeout.Message.Contains("SYNTHETIC"), "Timeout message carries content.");
        }

        // A job queued behind a hung one never runs, so its timeout is a no-effect refusal.
        using (var gate = new ManualResetEventSlim(false))
        using (var started = new ManualResetEventSlim(false))
        using (var w = new UiaStaWorker())
        {
            var hung = new Thread(() => Attaching(() => w.Run(() => { started.Set(); gate.Wait(); return 0; }, TimeSpan.FromSeconds(20)))) { IsBackground = true };
            hung.Start();
            Check(started.Wait(TimeSpan.FromSeconds(5)), "Hung job did not start.");
            bool queuedRan = false;
            UiaProviderException timeout = Attaching(() => w.Run(() => { queuedRan = true; return 0; }, TimeSpan.FromMilliseconds(100)));
            Check(timeout != null && timeout.Reason == UiaProviderRefusal.WorkerTimeout && !timeout.OperationMayHaveRun, "Never-run job reported as possibly running.");
            gate.Set();
            hung.Join(TimeSpan.FromSeconds(5));
            Thread.Sleep(50);
            Check(!queuedRan, "An abandoned queued job ran later.");
        }
    }

    // ---- Attach ----------------------------------------------------------------------------------------------------

    private static void Attach()
    {
        using (var rig = new Rig())
        {
            UiaChatProvider p = rig.Provider;
            Check(p.Window == Win && p.OwnerProcessId == Pid && p.Origin.Equals(rig.Origin) && p.InstanceId != Guid.Empty, "Attach state wrong.");
            Check(rig.Tree.Finds == 0 && rig.Input.Reads == 0 && rig.Send.Reads == 0, "Attach read the UI.");
            Check(p.Worker.WorkerApartment == ApartmentState.STA, "Provider worker is not STA.");
            Check(p.LastRefusal == UiaProviderRefusal.None && p.CurrentRevision == 0, "Fresh provider state wrong.");
            Check(p.Writers.Count == 3 && p.Writers[0] == p.ValueWriter, "Writer list wrong.");
            Check(p.Writers.Select(w => w.Mechanism).SequenceEqual(new[] { UiaMechanism.ValuePattern, UiaMechanism.TextPatternClipboard, UiaMechanism.SyntheticKeys }), "Writer mechanisms wrong.");
        }

        var d = new FDesktop();
        d.Owners[Win] = Pid;
        d.Ticks[Pid] = StartTicks;
        var tree = new FTree();
        var origin = new CommitOrigin(Guid.NewGuid(), "uia-provider-x", Guid.NewGuid());
        Guid a, b;
        using (var p = UiaChatProvider.Attach(d, tree, Win, Pid, origin)) a = p.InstanceId;
        using (var p = UiaChatProvider.Attach(d, tree, Win, Pid, origin)) b = p.InstanceId;
        d.Ticks[Pid] = StartTicks + 1;
        Guid c;
        using (var p = UiaChatProvider.Attach(d, tree, Win, Pid, origin)) c = p.InstanceId;
        Check(a == b && a != c, "Instance id does not follow the process lifetime.");

        d.Ticks[Pid] = StartTicks;
        UiaProviderException wrongPid = Attaching(() => UiaChatProvider.Attach(d, tree, Win, Pid + 1, origin));
        Check(wrongPid != null && wrongPid.Reason == UiaProviderRefusal.OwnerPidMismatch, "Wrong owner pid attached.");
        UiaProviderException gone = Attaching(() => UiaChatProvider.Attach(d, tree, new IntPtr(0x9999), Pid, origin));
        Check(gone != null && gone.Reason == UiaProviderRefusal.WindowGone, "A dead window attached.");
        d.Ticks.Remove(Pid);
        UiaProviderException noTicks = Attaching(() => UiaChatProvider.Attach(d, tree, Win, Pid, origin));
        Check(noTicks != null && noTicks.Reason == UiaProviderRefusal.OwnerProcessChanged, "Unreadable process lifetime attached.");
        d.Ticks[Pid] = 0;
        Check(Attaching(() => UiaChatProvider.Attach(d, tree, Win, Pid, origin)).Reason == UiaProviderRefusal.OwnerProcessChanged, "Zero start time attached.");
        d.Ticks[Pid] = StartTicks;
        Check(tree.Finds == 0, "A refused attach searched the UI.");

        Check(Throws<ArgumentNullException>(() => UiaChatProvider.Attach(null, tree, Win, Pid, origin)), "Null desktop accepted.");
        Check(Throws<ArgumentNullException>(() => UiaChatProvider.Attach(d, null, Win, Pid, origin)), "Null tree accepted.");
        Check(Throws<ArgumentNullException>(() => UiaChatProvider.Attach(d, tree, Win, Pid, null)), "Null origin accepted.");
        Check(Throws<ArgumentException>(() => UiaChatProvider.Attach(d, tree, IntPtr.Zero, Pid, origin)), "Implicit window accepted.");
        Check(Throws<ArgumentException>(() => UiaChatProvider.Attach(d, tree, Win, 0, origin)), "Implicit owner pid accepted.");
        Check(Throws<ArgumentException>(() => UiaChatProvider.Attach(d, tree, Win, -3, origin)), "Negative owner pid accepted.");

        d.Throw = true;
        UiaProviderException fault = Attaching(() => UiaChatProvider.Attach(d, tree, Win, Pid, origin));
        Check(fault != null && fault.Reason == UiaProviderRefusal.ReadFailed, "A desktop fault was not refused.");
        d.Throw = false;
        using (var gate = new ManualResetEventSlim(false))
        {
            d.Block = gate;
            UiaProviderException slow = Attaching(() => UiaChatProvider.Attach(d, tree, Win, Pid, origin, new UiaProviderOptions(TimeSpan.FromMilliseconds(100))));
            Check(slow != null && slow.Reason == UiaProviderRefusal.WorkerTimeout, "A hung attach did not time out.");
            gate.Set();
        }
        d.Block = null;

        using (var shared = new UiaStaWorker())
        {
            using (UiaChatProvider.Attach(d, tree, Win, Pid, origin, null, shared)) { }
            Check(shared.Run(() => 7, TimeSpan.FromSeconds(1)) == 7, "A provider disposed a borrowed worker.");
        }
        var rig2 = new Rig();
        rig2.Dispose();
        Check(rig2.Observe() == null && rig2.Provider.LastRefusal == UiaProviderRefusal.WorkerDisposed, "A disposed provider observed.");
    }

    // ---- Observation -----------------------------------------------------------------------------------------------

    private static void Observation()
    {
        using (var rig = new Rig())
        {
            Check(Throws<ArgumentNullException>(() => rig.Provider.Observer.Observe(null)), "Null origin observed.");
            UiaComposerObservation o = rig.Observe();
            Check(o != null && o.Origin.Equals(rig.Origin) && o.InstanceId == rig.Provider.InstanceId, "Observation origin/instance wrong.");
            Check(o.ProcessId == Pid && o.ProcessStartTicks == StartTicks && o.Window == Win && o.ForegroundWindow == Win, "Observation process/window wrong.");
            Check(o.PromptUnique == true && o.Trusted == true && o.PromptId.StartsWith("ask-copilot:", StringComparison.Ordinal), "Observation identity wrong.");
            Check(o.Enabled == true && o.Focused == true && o.ReadOnly == false && o.Responding == false, "Observation state wrong.");
            Check(o.Text == "" && o.TextComplete && o.ValuePatternSupported && o.TextPatternSupported && o.Revision == 1, "Observation text wrong.");
            Check(o.CaretAtEnd == true && o.HasSelection == false, "Caret read wrong.");
            Check(rig.Tree.LastWindow == Win && rig.Tree.LastInput == "Ask Copilot" && rig.Tree.LastButtons.SequenceEqual(new[] { "Send", "Stop", "Cancel" }), "Search arguments wrong.");
            Check(rig.Tree.Finds == 1 && rig.Provider.LastRefusal == UiaProviderRefusal.None, "One observation did not do exactly one search.");
            Check(rig.Input.Sets.Count == 0 && rig.Send.Sets.Count == 0, "Observation wrote.");

            Check(rig.Observe().Revision == 1, "Unchanged text advanced the revision.");
            rig.Input.Text = UserText;
            UiaComposerObservation changed = rig.Observe();
            Check(changed.Text == UserText && changed.Revision == 2, "Changed text did not advance the revision.");

            int finds = rig.Tree.Finds;
            var other = new CommitOrigin(Guid.NewGuid(), "uia-provider-other", Guid.NewGuid());
            Check(rig.Provider.Observer.Observe(other) == null && rig.Provider.LastRefusal == UiaProviderRefusal.IdentityMismatch, "A different origin was observed.");
            Check(rig.Tree.Finds == finds, "A different origin triggered UI work.");

            // The read-back right after a write reads the bound input directly: no new window search, same text/revision/state.
            var quick = (IUiaWriteVerificationObserver)rig.Provider.Observer;
            rig.Input.Text = UserText + "x";
            UiaComposerObservation after = quick.ObserveAfterWrite(rig.Origin);
            Check(rig.Tree.Finds == finds, "The read-back after a write searched the window again.");
            Check(after != null && after.Text == UserText + "x" && after.Revision == 3 && after.Responding == false && after.Trusted == true &&
                after.PromptUnique == true && after.Focused == true && after.ForegroundWindow == Win, "The read-back after a write lost state.");
            Check(quick.ObserveAfterWrite(other) == null && rig.Provider.LastRefusal == UiaProviderRefusal.IdentityMismatch, "A different origin was read back.");
        }

        using (var rig = new Rig())
        {
            rig.Input.Value = false;
            rig.Input.ReadOnly = null;
            rig.Input.Text = UserText;
            UiaComposerObservation o = rig.Observe();
            Check(o != null && !o.ValuePatternSupported && o.TextPatternSupported && o.Text == UserText && o.TextComplete && o.ReadOnly == false, "TextPattern fallback read wrong.");
            rig.Input.Complete = false;
            o = rig.Observe();
            Check(o != null && !o.TextComplete, "An incomplete text read was complete.");
            rig.Input.Value = true;
            rig.Input.ValueNull = true;
            rig.Input.ReadOnly = false;
            o = rig.Observe();
            Check(o != null && o.Text == null && !o.TextComplete, "A null value read counted as complete.");
            rig.Input.Value = false;
            rig.Input.TextP = false;
            o = rig.Observe();
            Check(o != null && o.Text == null && !o.TextComplete && !o.ValuePatternSupported && !o.TextPatternSupported, "No readable pattern still produced text.");
        }

        using (var rig = new Rig())
        {
            rig.Input.CaretFault = true;
            UiaComposerObservation o = rig.Observe();
            Check(o != null && o.CaretAtEnd == null && o.HasSelection == null, "A caret fault was not kept unknown.");
        }

        // Every identity refusal returns no observation and a precise provider reason.
        Func<Action<Rig>, UiaProviderRefusal> refusal = arrange =>
        {
            using (var rig = new Rig())
            {
                arrange(rig);
                Check(rig.Observe() == null, "An untrusted composer was observed.");
                Check(rig.Input.Sets.Count == 0, "A refused observation wrote.");
                return rig.Provider.LastRefusal;
            }
        };
        Check(refusal(r => r.Tree.Inputs.Clear()) == UiaProviderRefusal.ElementNotFound, "Missing input not refused.");
        Check(refusal(r => r.Input.Offscreen = true) == UiaProviderRefusal.ElementNotFound, "Hidden-only input not refused.");
        Check(refusal(r => { r.Input.Id = "Other"; r.Input.Class = "Other"; }) == UiaProviderRefusal.ElementChanged, "Wrong identity not refused.");
        Check(refusal(r => r.Input.Parent = "Elsewhere") == UiaProviderRefusal.HostMismatch, "Wrong host not refused.");
        Check(refusal(r => r.Input.Parent = null) == UiaProviderRefusal.HostMismatch, "Missing host not refused.");
        Check(refusal(r => r.Input.Password = true) == UiaProviderRefusal.PasswordField, "Password field not refused.");
        Check(refusal(r => r.Input.Key = "") == UiaProviderRefusal.ElementChanged, "Empty runtime key not refused.");
        Check(refusal(r => r.Input.Key = new string('k', 201)) == UiaProviderRefusal.ElementChanged, "Oversized runtime key not refused.");
        // An unbound input that cannot even be read is simply not a candidate.
        Check(refusal(r => r.Input.Stale = true) == UiaProviderRefusal.ElementNotFound, "Stale input not refused.");
        Check(refusal(r => r.Input.ReadFault = new IOException("fault")) == UiaProviderRefusal.ElementNotFound, "A faulting unbound input was accepted.");
        Check(refusal(r => r.Tree.Throw = true) == UiaProviderRefusal.ReadFailed, "A search fault was not refused.");
        Check(refusal(r => r.Desktop.Owners.Clear()) == UiaProviderRefusal.WindowGone, "A vanished window was observed.");
        Check(refusal(r => r.Desktop.Owners[Win] = Pid + 1) == UiaProviderRefusal.OwnerPidMismatch, "A re-owned window was observed.");
        Check(refusal(r => r.Desktop.Ticks[Pid] = StartTicks + 9) == UiaProviderRefusal.OwnerProcessChanged, "A restarted process was observed.");
        Check(refusal(r => r.Desktop.Ticks.Remove(Pid)) == UiaProviderRefusal.OwnerProcessChanged, "A vanished process was observed.");

        // Ambiguity still yields an observation so the adapter can report PromptNotUnique.
        using (var rig = new Rig())
        {
            rig.Tree.Inputs.Add(new FEl { Key = "rt-2" });
            UiaComposerObservation o = rig.Observe();
            Check(o != null && o.PromptUnique == false && rig.Provider.LastRefusal == UiaProviderRefusal.ElementAmbiguous, "Two chat panes not ambiguous.");
            Check(rig.Input.Reads == 0 || rig.Input.Sets.Count == 0, "Ambiguity wrote.");
        }
        using (var rig = new Rig())
        {
            Check(rig.Observe().PromptUnique == true, "Single pane not unique.");
            var second = new FEl { Key = "rt-2" };
            rig.Tree.Inputs.Add(second);
            Check(rig.Observe().PromptUnique == false && rig.Provider.LastRefusal == UiaProviderRefusal.ElementAmbiguous, "A pane appearing after bind was not ambiguous.");
            second.Offscreen = true;
            Check(rig.Observe().PromptUnique == true, "A hidden second pane still blocked.");
        }

        using (var rig = new Rig())
        {
            Check(rig.Observe() != null, "Bind failed.");
            rig.Input.Offscreen = true;
            Check(rig.Observe() == null && rig.Provider.LastRefusal == UiaProviderRefusal.ElementHidden, "A hidden bound input not refused.");
        }
        using (var rig = new Rig())
        {
            Check(rig.Observe() != null, "Bind failed.");
            rig.Input.Key = "rt-9";
            UiaComposerObservation o = rig.Observe();
            Check(o == null || !o.PromptUnique.GetValueOrDefault() || rig.Provider.LastRefusal != UiaProviderRefusal.None, "A replaced runtime key was accepted silently.");
            rig.Input.Key = "rt-1";
            rig.Input.Id = "Different";
            rig.Input.Class = "Different";
            Check(rig.Observe() == null && rig.Provider.LastRefusal == UiaProviderRefusal.ElementChanged, "A changed identity was accepted.");
        }

        // Stale latch: nothing silently re-resolves; Rebind is an explicit, caller-requested action.
        using (var rig = new Rig())
        {
            Check(rig.Observe().Revision == 1, "Bind failed.");
            rig.Input.Text = UserText;
            Check(rig.Observe().Revision == 2, "Revision did not advance.");
            rig.Input.Stale = true;
            Check(rig.Observe() == null && rig.Provider.LastRefusal == UiaProviderRefusal.ElementStale, "Stale element observed.");
            rig.Input.Stale = false;
            int finds = rig.Tree.Finds;
            Check(rig.Observe() == null && rig.Provider.LastRefusal == UiaProviderRefusal.ElementStale, "A stale element silently recovered.");
            Check(rig.Tree.Finds == finds, "A latched stale element searched the UI again.");
            rig.Provider.Rebind();
            UiaComposerObservation o = rig.Observe();
            Check(o != null && o.Revision == 1 && o.Text == UserText, "Rebind did not restart observation.");
            Check(rig.Provider.CurrentRevision == 1, "Revision not restarted by Rebind.");
        }
        using (var rig = new Rig())
        {
            Check(rig.Observe() != null, "Bind failed.");
            var replacement = new FEl { Key = "rt-2", Text = "" };
            rig.Input.Stale = true;
            rig.Tree.Inputs.Clear();
            rig.Tree.Inputs.Add(replacement);
            UiaComposerObservation replaced = rig.Observe();
            Check(replaced == null || replaced.PromptUnique == false, "A replaced element was used without Rebind.");
            Check(rig.Input.Sets.Count == 0 && replacement.Sets.Count == 0, "A replaced element was written.");
            rig.Provider.Rebind();
            Check(rig.Observe() != null && rig.Input.Sets.Count == 0, "A replaced element was not bound after Rebind.");
        }

        // Responding state from the buttons (visible, never touched beyond reading).
        Func<Action<Rig>, bool?> responding = arrange =>
        {
            using (var rig = new Rig())
            {
                arrange(rig);
                UiaComposerObservation o = rig.Observe();
                Check(o != null, "Observation missing for a button state.");
                return o.Responding;
            }
        };
        Check(responding(r => { }) == false, "Idle chat not recognized.");
        Check(responding(r => r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "rt-stop" })) == true, "Stop button not recognized as busy.");
        Check(responding(r => r.Tree.Buttons.Add(new FEl { NameValue = "Cancel", Key = "rt-cancel" })) == true, "Cancel button not recognized as busy.");
        Check(responding(r => { r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "rt-stop", Offscreen = true }); }) == false, "A hidden Stop button counted as busy.");
        Check(responding(r => r.Tree.Buttons.Clear()) == null, "No Send button counted as idle.");
        Check(responding(r => r.Send.Offscreen = true) == null, "A hidden Send button counted as idle.");
        Check(responding(r => r.Tree.Buttons.Add(new FEl { NameValue = "Send", Key = "rt-send2" })) == null, "Two Send buttons counted as idle.");
        Check(responding(r => r.Send.ReadFault = new IOException("fault")) == null, "A faulting button counted as idle.");
        Check(responding(r => { r.Tree.Buttons.Clear(); r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "s" }); r.Tree.Buttons.Add(new FEl { NameValue = "Send", Key = "t" }); }) == true, "Send plus Stop not busy.");
        using (var rig = new Rig())
        {
            rig.Observe();
            Check(rig.Send.Sets.Count == 0 && rig.Input.Sets.Count == 0, "Reading the buttons wrote.");
        }

        using (var rig = new Rig())
        {
            rig.Desktop.Foreground = new IntPtr(0x3000);
            UiaComposerObservation o = rig.Observe();
            Check(o != null && o.ForegroundWindow == new IntPtr(0x3000) && o.Window == Win, "Foreground not reported.");
        }

        // A hung search times out, refuses and poisons the worker; later calls do not queue anything.
        using (var gate = new ManualResetEventSlim(false))
        using (var rig = new Rig(timeoutMs: 100))
        {
            rig.Tree.Block = gate;
            Check(rig.Observe() == null && rig.Provider.LastRefusal == UiaProviderRefusal.WorkerTimeout, "A hung search did not time out.");
            Check(rig.Provider.Worker.Poisoned, "A hung search did not poison the worker.");
            int finds = rig.Tree.Finds;
            Check(rig.Observe() == null && rig.Provider.LastRefusal == UiaProviderRefusal.WorkerFaulted, "A poisoned worker observed.");
            Check(rig.Tree.Finds == finds, "A poisoned worker searched again.");
            Check(rig.Provider.Probe().Kind == UiaCapabilityKind.Unavailable, "A poisoned worker probed as available.");
            gate.Set();
        }
    }

    // ---- Writer ----------------------------------------------------------------------------------------------------

    private static void WriterBehavior()
    {
        Check(Throws<ArgumentNullException>(() => { using (var r = new Rig()) r.Provider.ValueWriter.Write(null, "", "x"); }), "Null guard accepted.");
        using (var rig = new Rig())
        {
            UiaComposerObservation o = rig.Observe();
            IUiaDraftWriter w = rig.Provider.ValueWriter;
            Check(w.Mechanism == UiaMechanism.ValuePattern && !w.EnforcesMutationBoundaryGuard, "The ValuePattern writer claims a verified guard.");
            Check(w is IUiaBestEffortGuardWriter marker && marker.PerformsBoundaryPreflight, "The ValuePattern writer lacks the best-effort marker.");
            Check(Throws<ArgumentNullException>(() => w.Write(rig.Guard(o), null, "x")), "Null baseline accepted.");
            Check(Throws<ArgumentException>(() => w.Write(rig.Guard(o), "", "")), "Empty payload accepted.");
            Check(rig.Input.Sets.Count == 0, "A rejected argument wrote.");
            UiaWriteReceipt receipt = w.Write(rig.Guard(o), "", Transcript);
            Check(receipt.Status == UiaWriteStatus.Attempted && rig.Input.Sets.SequenceEqual(new[] { Transcript }) && rig.Input.Text == Transcript, "Guarded write failed.");
            Check(rig.Send.Sets.Count == 0, "The write touched the Send button.");
            Check(rig.Provider.LastRefusal == UiaProviderRefusal.None, "A successful write left a refusal.");
        }

        Func<Action<Rig>, Action<Rig, UiaComposerObservation>, UiaProviderRefusal> refused = (arrange, mutate) =>
        {
            using (var rig = new Rig())
            {
                UiaComposerObservation o = rig.Observe();
                UiaMutationGuard guard = rig.Guard(o);
                arrange(rig);
                mutate?.Invoke(rig, o);
                UiaWriteReceipt receipt = rig.Provider.ValueWriter.Write(guard, "", Transcript);
                Check(receipt.Status == UiaWriteStatus.Rejected, "A preflight refusal was not Rejected.");
                Check(rig.Input.Sets.Count == 0 && rig.Send.Sets.Count == 0, "A preflight refusal wrote.");
                return rig.Provider.LastRefusal;
            }
        };
        Check(refused(r => r.Input.Focus = false, null) == UiaProviderRefusal.NotFocused, "Focus loss not refused.");
        Check(refused(r => r.Desktop.Foreground = new IntPtr(0x3000), null) == UiaProviderRefusal.ForegroundChanged, "Foreground change not refused.");
        Check(refused(r => r.Input.Text = UserText, null) == UiaProviderRefusal.RevisionChanged, "A draft edit not refused as a revision change.");
        Check(refused(r => r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "s" }), null) == UiaProviderRefusal.ChatBusy, "A busy chat not refused.");
        Check(refused(r => r.Tree.Buttons.Clear(), null) == UiaProviderRefusal.ChatStateUnknown, "An unknown chat state not refused.");
        Check(refused(r => r.Input.EnabledValue = false, null) == UiaProviderRefusal.NotEnabled, "A disabled input not refused.");
        Check(refused(r => r.Input.ReadOnly = true, null) == UiaProviderRefusal.ReadOnly, "A read-only input not refused.");
        Check(refused(r => { r.Input.Value = false; r.Input.ReadOnly = null; }, null) == UiaProviderRefusal.ReadOnly, "A non-ValuePattern input not refused.");
        Check(refused(r => r.Tree.Inputs.Add(new FEl { Key = "rt-2" }), null) == UiaProviderRefusal.ElementAmbiguous, "A second pane not refused.");
        Check(refused(r => r.Input.Stale = true, null) == UiaProviderRefusal.ElementStale, "A stale element not refused.");
        Check(refused(r => r.Desktop.Owners[Win] = Pid + 1, null) == UiaProviderRefusal.OwnerPidMismatch, "A re-owned window not refused.");
        Check(refused(r => r.Input.Password = true, null) == UiaProviderRefusal.PasswordField, "A password field not refused.");

        // Baseline text that differs from the live text with an unchanged revision.
        using (var rig = new Rig())
        {
            UiaComposerObservation o = rig.Observe();
            UiaWriteReceipt receipt = rig.Provider.ValueWriter.Write(rig.Guard(o), UserText, Transcript);
            Check(receipt.Status == UiaWriteStatus.Rejected && rig.Provider.LastRefusal == UiaProviderRefusal.BaselineChanged && rig.Input.Sets.Count == 0, "A changed baseline not refused.");
        }

        // Guard identity mismatches never reach the element.
        Func<Func<UiaComposerObservation, Rig, UiaMutationGuard>, UiaProviderRefusal> identity = make =>
        {
            using (var rig = new Rig())
            {
                UiaComposerObservation o = rig.Observe();
                UiaWriteReceipt receipt = rig.Provider.ValueWriter.Write(make(o, rig), "", Transcript);
                Check(receipt.Status == UiaWriteStatus.Rejected && rig.Input.Sets.Count == 0, "A foreign guard wrote.");
                return rig.Provider.LastRefusal;
            }
        };
        Func<UiaComposerObservation, Rig, Guid?, int?, long?, IntPtr?, string, UiaMutationGuard> build = (o, r, inst, pid, ticks, win, prompt) =>
            new UiaMutationGuard(UiaMechanism.ValuePattern, r.Origin, inst ?? o.InstanceId, pid ?? o.ProcessId, ticks ?? o.ProcessStartTicks, win ?? o.Window, prompt ?? o.PromptId, o.Revision);
        Check(identity((o, r) => build(o, r, Guid.NewGuid(), null, null, null, null)) == UiaProviderRefusal.IdentityMismatch, "Foreign instance written.");
        Check(identity((o, r) => build(o, r, null, Pid + 5, null, null, null)) == UiaProviderRefusal.IdentityMismatch, "Foreign pid written.");
        Check(identity((o, r) => build(o, r, null, null, StartTicks + 5, null, null)) == UiaProviderRefusal.IdentityMismatch, "Foreign process lifetime written.");
        Check(identity((o, r) => build(o, r, null, null, null, new IntPtr(0x7777), null)) == UiaProviderRefusal.IdentityMismatch, "Foreign window written.");
        Check(identity((o, r) => build(o, r, null, null, null, null, "ask-copilot:other")) == UiaProviderRefusal.IdentityMismatch, "Foreign prompt written.");
        Check(identity((o, r) => new UiaMutationGuard(UiaMechanism.ValuePattern, new CommitOrigin(Guid.NewGuid(), "x", Guid.NewGuid()), o.InstanceId, o.ProcessId, o.ProcessStartTicks, o.Window, o.PromptId, o.Revision)) == UiaProviderRefusal.IdentityMismatch, "Foreign origin written.");
        Check(identity((o, r) => new UiaMutationGuard(UiaMechanism.SyntheticKeys, r.Origin, o.InstanceId, o.ProcessId, o.ProcessStartTicks, o.Window, o.PromptId, o.Revision)) == UiaProviderRefusal.NotSupported, "A foreign mechanism guard written.");

        // SetValue faults are uncertain, never a clean refusal.
        using (var rig = new Rig())
        {
            UiaComposerObservation o = rig.Observe();
            rig.Input.SetFault = new IOException("set fault");
            UiaWriteReceipt receipt = rig.Provider.ValueWriter.Write(rig.Guard(o), "", Transcript);
            Check(receipt.Status == UiaWriteStatus.Uncertain && rig.Provider.LastRefusal == UiaProviderRefusal.WriteFailed && rig.Input.Sets.Count == 1, "A SetValue fault was not uncertain.");
        }
        using (var rig = new Rig())
        {
            UiaComposerObservation o = rig.Observe();
            rig.Input.SetFault = new UiaElementStaleException();
            Check(rig.Provider.ValueWriter.Write(rig.Guard(o), "", Transcript).Status == UiaWriteStatus.Uncertain, "A stale SetValue was not uncertain.");
        }

        // A hung SetValue is uncertain (it may still complete), and the worker is poisoned afterwards.
        using (var gate = new ManualResetEventSlim(false))
        using (var rig = new Rig(timeoutMs: 150))
        {
            UiaComposerObservation o = rig.Observe();
            rig.Input.SetBlock = gate;
            UiaWriteReceipt receipt = rig.Provider.ValueWriter.Write(rig.Guard(o), "", Transcript);
            Check(receipt.Status == UiaWriteStatus.Uncertain && rig.Provider.LastRefusal == UiaProviderRefusal.WorkerTimeout, "A hung SetValue was not uncertain.");
            Check(rig.Provider.Worker.Poisoned, "A hung SetValue did not poison the worker.");
            Check(rig.Provider.ValueWriter.Write(rig.Guard(o), "", Transcript).Status == UiaWriteStatus.Rejected && rig.Provider.LastRefusal == UiaProviderRefusal.WorkerFaulted, "A poisoned worker wrote again.");
            Check(rig.Input.Sets.Count == 1, "A poisoned worker called SetValue again.");
            gate.Set();
        }

        // A write job that never started cannot mutate, so it is a clean refusal.
        using (var gate = new ManualResetEventSlim(false))
        using (var started = new ManualResetEventSlim(false))
        using (var rig = new Rig(timeoutMs: 150))
        {
            UiaComposerObservation o = rig.Observe();
            rig.Tree.OnFind = n => { started.Set(); };
            rig.Tree.Block = gate;
            var hung = new Thread(() => rig.Provider.Observer.Observe(rig.Origin)) { IsBackground = true };
            hung.Start();
            Check(started.Wait(TimeSpan.FromSeconds(5)), "The hung observation did not start.");
            UiaWriteReceipt receipt = rig.Provider.ValueWriter.Write(rig.Guard(o), "", Transcript);
            Check(receipt.Status == UiaWriteStatus.Rejected && rig.Provider.LastRefusal == UiaProviderRefusal.WorkerTimeout, "A never-run write was not a clean refusal.");
            gate.Set();
            hung.Join(TimeSpan.FromSeconds(5));
            Thread.Sleep(50);
            Check(rig.Input.Sets.Count == 0, "A never-run write ran later.");
        }

        // Clipboard paste and synthetic keys are explicitly unsupported in this slice.
        using (var rig = new Rig())
        {
            UiaComposerObservation o = rig.Observe();
            int finds = rig.Tree.Finds;
            foreach (UiaMechanism mechanism in new[] { UiaMechanism.TextPatternClipboard, UiaMechanism.SyntheticKeys })
            {
                IUiaDraftWriter w = rig.Provider.Writers.Single(x => x.Mechanism == mechanism);
                Check(!w.EnforcesMutationBoundaryGuard && !(w is IUiaBestEffortGuardWriter), "An unsupported writer declares a guard.");
                UiaWriteReceipt receipt = w.Write(rig.Guard(o, mechanism), "", Transcript);
                Check(receipt.Status == UiaWriteStatus.Rejected && rig.Provider.LastRefusal == UiaProviderRefusal.NotSupported, "An unsupported mechanism did not refuse as NotSupported.");
                Check(receipt.ClipboardRestored == null, "An unsupported writer reports clipboard use.");
            }
            Check(rig.Tree.Finds == finds && rig.Input.Sets.Count == 0, "An unsupported writer touched the UI.");
            Check(UiaChatProvider.UnsupportedReason == "NotSupported" && new UiaCapabilityVerdict().ClipboardPaste == "NotSupported" && new UiaCapabilityVerdict().SyntheticKeys == "NotSupported", "NotSupported label wrong.");
        }

        // The smoke restore replaces only an exact expected draft.
        using (var rig = new Rig())
        {
            rig.Input.Text = Transcript;
            rig.Observe();
            Check(Throws<ArgumentNullException>(() => rig.Provider.ReplaceDraftForSmoke(null, "")), "Null expected draft accepted.");
            Check(Throws<ArgumentNullException>(() => rig.Provider.ReplaceDraftForSmoke("", null)), "Null replacement accepted.");
            UiaSetOutcome mismatch = rig.Provider.ReplaceDraftForSmoke(UserText, "");
            Check(mismatch.Status == UiaWriteStatus.Rejected && mismatch.Reason == UiaProviderRefusal.BaselineChanged && rig.Input.Text == Transcript && rig.Input.Sets.Count == 0, "A restore overwrote a different draft.");
            UiaSetOutcome ok = rig.Provider.ReplaceDraftForSmoke(Transcript, "");
            Check(ok.Status == UiaWriteStatus.Attempted && rig.Input.Text == "" && rig.Input.Sets.SequenceEqual(new[] { "" }), "The exact draft was not restored.");
        }
        using (var rig = new Rig())
        {
            rig.Input.Text = Transcript;
            rig.Observe();
            rig.Input.Text = Transcript + " user";
            UiaSetOutcome outcome = rig.Provider.ReplaceDraftForSmoke(Transcript, "");
            Check(outcome.Status == UiaWriteStatus.Rejected && outcome.Reason == UiaProviderRefusal.RevisionChanged && rig.Input.Sets.Count == 0, "A restore overwrote a concurrent user edit.");
        }
    }

    // ---- Capability verdict ----------------------------------------------------------------------------------------

    private static void Capability()
    {
        using (var rig = new Rig())
        {
            UiaCapabilityVerdict v = rig.Provider.Probe();
            Check(v.Kind == UiaCapabilityKind.BestEffortValuePattern && v.Refusal == UiaProviderRefusal.None, "A ready composer is not BestEffortValuePattern.");
            Check(v.InputCandidates == 1 && v.Bound && v.ValuePatternSupported && v.TextPatternSupported && v.ValueReadOnly == false, "Verdict patterns wrong.");
            Check(v.Enabled == true && v.Focused == true && v.Foreground && v.Responding == false && v.DraftLength == 0, "Verdict state wrong.");
            Check(v.ValueAndTextAgree == true && v.SendButtons == 1 && v.SendEnabled == true && v.SendInvokable == true && v.BusyButtons == 0, "Verdict buttons wrong.");
            Check(!v.AtomicNoOverwrite && !v.SendInvoked && v.ClipboardPaste == "NotSupported" && v.SyntheticKeys == "NotSupported", "Verdict constants wrong.");
            Check(rig.Input.Sets.Count == 0 && rig.Send.Sets.Count == 0, "Probe wrote.");

            rig.Input.TextOverride = "different";
            Check(rig.Provider.Probe().ValueAndTextAgree == false, "A value/text disagreement not reported.");
            rig.Input.TextOverride = null;
            rig.Input.Text = UserText;
            UiaCapabilityVerdict withDraft = rig.Provider.Probe();
            Check(withDraft.DraftLength == UserText.Length && withDraft.Kind == UiaCapabilityKind.BestEffortValuePattern, "Draft length wrong.");
            Check(!withDraft.ToString().Contains(UserText), "Verdict carries draft text.");
        }
        Func<Action<Rig>, UiaCapabilityVerdict> probe = arrange => { using (var rig = new Rig()) { arrange(rig); return rig.Provider.Probe(); } };
        Check(probe(r => r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "s" })).Kind == UiaCapabilityKind.ObserveOnly, "A busy chat is writable.");
        Check(probe(r => r.Input.ReadOnly = true).Kind == UiaCapabilityKind.ObserveOnly, "A read-only input is writable.");
        Check(probe(r => { r.Input.Value = false; r.Input.ReadOnly = null; }).Kind == UiaCapabilityKind.ObserveOnly, "A text-only input is writable.");
        Check(probe(r => r.Input.EnabledValue = false).Kind == UiaCapabilityKind.ObserveOnly, "A disabled input is writable.");
        Check(probe(r => r.Tree.Inputs.Clear()).Kind == UiaCapabilityKind.Unavailable, "A missing input is available.");
        Check(probe(r => r.Tree.Inputs.Add(new FEl { Key = "rt-2" })).Kind == UiaCapabilityKind.Unavailable, "An ambiguous composer is available.");
        Check(probe(r => r.Tree.Inputs.Add(new FEl { Key = "rt-2" })).InputCandidates == 2, "Candidate count wrong.");
        Check(probe(r => r.Input.Stale = true).Kind == UiaCapabilityKind.Unavailable, "A stale input is available.");
        Check(probe(r => r.Tree.Buttons.Clear()).SendButtons == 0, "Send count wrong.");
    }

    // ---- Adapter + provider end to end ------------------------------------------------------------------------------

    private static bool TryAppend(UiaDraftHelper helper, string text, out DraftInsertStatus status, out bool uncertain)
    {
        uncertain = false;
        status = DraftInsertStatus.Failed;
        try
        {
            DraftInsertResult result = ExternalDraftContract.Append(helper.NewRequest(text), helper);
            status = result.Status;
            return true;
        }
        catch (InvalidDataException) { uncertain = true; return false; }
    }

    private static void EndToEnd()
    {
        // Honest default: the real writer cannot declare an atomic guard, so the adapter refuses it.
        using (var rig = new Rig())
        {
            UiaDraftHelper strict = rig.Helper(accept: false);
            UiaBeginResult begin = strict.Begin(Guid.NewGuid(), rig.Origin);
            Check(!begin.Accepted && begin.Reason == UiaRefusal.MutationGuardUnavailable, "The adapter admitted the real writer without the best-effort option.");
            Check(rig.Input.Sets.Count == 0 && !strict.LastReport.BestEffortGuard && !strict.LastReport.ClaimsAtomicNoOverwrite, "Default refusal wrote or claimed atomicity.");
        }

        using (var rig = new Rig())
        {
            rig.Input.Focus = true;
            UiaDraftHelper helper = rig.Helper();
            Guid id = Guid.NewGuid();
            UiaBeginResult begin = helper.Begin(id, rig.Origin);
            Check(begin.Accepted && begin.Mechanism == UiaMechanism.ValuePattern && !begin.DraftHasText, "Best-effort Begin refused: " + begin.Reason);
            Check(begin.Binding.Backend == ExternalDraftBackend.RevisionGuardedAppend, "Binding backend wrong.");
            Check(TryAppend(helper, Transcript, out DraftInsertStatus status, out bool uncertain) && status == DraftInsertStatus.Inserted && !uncertain, "End-to-end insertion failed: " + helper.LastReport);
            Check(rig.Input.Text == Transcript && rig.Input.Sets.SequenceEqual(new[] { Transcript }), "The draft is not exactly the transcript.");
            Check(helper.LastReport.BestEffortGuard && !helper.LastReport.ClaimsAtomicNoOverwrite && helper.LastReport.MutationAttempted && helper.LastReport.Mechanism == UiaMechanism.ValuePattern, "Report is not honest.");
            Check(helper.VerifyAppended(rig.Origin, Transcript) == true, "Read-back verification failed.");
            Check(rig.Send.Sets.Count == 0 && !helper.SendEnabled && helper.Send(rig.Origin) == SendStatus.Rejected, "Send was not refused.");
            helper.End(id);
        }

        Func<Action<Rig>, UiaRefusal> begins = arrange =>
        {
            using (var rig = new Rig())
            {
                arrange(rig);
                UiaDraftHelper helper = rig.Helper();
                UiaBeginResult begin = helper.Begin(Guid.NewGuid(), rig.Origin);
                Check(!begin.Accepted, "A refused Begin was accepted.");
                Check(rig.Input.Sets.Count == 0 && rig.Send.Sets.Count == 0, "A refused Begin wrote.");
                return begin.Reason;
            }
        };
        Check(begins(r => r.Input.Text = UserText) == UiaRefusal.DraftNotEmpty, "A non-empty draft not refused.");
        Check(begins(r => r.Input.Focus = false) == UiaRefusal.FocusLost, "Focus loss not refused.");
        Check(begins(r => r.Desktop.Foreground = new IntPtr(0x3000)) == UiaRefusal.ForegroundChanged, "A background window not refused.");
        Check(begins(r => r.Tree.Inputs.Add(new FEl { Key = "rt-2" })) == UiaRefusal.PromptNotUnique, "An ambiguous composer not refused.");
        Check(begins(r => r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "s" })) == UiaRefusal.ChatBusy, "A busy chat not refused.");
        Check(begins(r => r.Input.ReadOnly = true) == UiaRefusal.PromptReadOnly, "A read-only input not refused.");
        Check(begins(r => r.Input.EnabledValue = false) != UiaRefusal.None, "A disabled input not refused.");
        Check(begins(r => r.Input.Stale = true) == UiaRefusal.ObserverUnavailable, "A stale input not refused.");
        Check(begins(r => r.Tree.Inputs.Clear()) == UiaRefusal.ObserverUnavailable, "A missing input not refused.");
        Check(begins(r => r.Desktop.Owners[Win] = Pid + 1) == UiaRefusal.ObserverUnavailable, "A wrong owner not refused.");
        Check(begins(r => r.Input.Value = false) != UiaRefusal.None, "A text-only input not refused.");
        Check(begins(r => { r.Input.Value = false; r.Input.TextP = false; }) != UiaRefusal.None, "An unreadable input not refused.");
        Check(begins(r => r.Tree.Buttons.Clear()) != UiaRefusal.None, "An unknown chat state not refused.");
        Check(begins(r => r.Input.Password = true) == UiaRefusal.ObserverUnavailable, "A password field not refused.");

        using (var rig = new Rig())
        {
            UiaDraftHelper helper = rig.Helper();
            var other = new CommitOrigin(Guid.NewGuid(), "uia-provider-other", Guid.NewGuid());
            UiaBeginResult begin = helper.Begin(Guid.NewGuid(), other);
            Check(!begin.Accepted && begin.Reason == UiaRefusal.ObserverUnavailable && rig.Tree.Finds == 0, "An origin mismatch reached the UI.");
        }

        // Draft changed mid-flight, focus lost mid-flight, window/foreground changed mid-flight.
        using (var rig = new Rig())
        {
            UiaDraftHelper helper = rig.Helper();
            helper.Begin(Guid.NewGuid(), rig.Origin);
            rig.Input.Text = UserText;
            Check(!TryAppend(helper, Transcript, out DraftInsertStatus status, out bool uncertain) || status != DraftInsertStatus.Inserted, "An edited draft was appended to.");
            Check(rig.Input.Sets.Count == 0 && rig.Input.Text == UserText && !helper.LastReport.MutationAttempted, "A draft edited after Begin was written or lost.");
        }
        using (var rig = new Rig())
        {
            UiaDraftHelper helper = rig.Helper();
            helper.Begin(Guid.NewGuid(), rig.Origin);
            rig.Input.Focus = false;
            TryAppend(helper, Transcript, out _, out _);
            Check(rig.Input.Sets.Count == 0 && helper.LastReport.Reason == UiaRefusal.FocusLost, "Focus lost after Begin still wrote.");
        }
        using (var rig = new Rig())
        {
            UiaDraftHelper helper = rig.Helper();
            helper.Begin(Guid.NewGuid(), rig.Origin);
            rig.Desktop.Foreground = new IntPtr(0x3000);
            TryAppend(helper, Transcript, out _, out _);
            Check(rig.Input.Sets.Count == 0 && helper.LastReport.Reason == UiaRefusal.ForegroundChanged, "A foreground change after Begin still wrote.");
        }

        // The edit lands after the adapter's own check, inside the writer's job: the provider preflight still refuses.
        using (var rig = new Rig())
        {
            UiaDraftHelper helper = rig.Helper();
            helper.Begin(Guid.NewGuid(), rig.Origin);
            int arm = rig.Tree.Finds + 3;
            rig.Tree.OnFind = n => { if (n == arm) rig.Input.Text = UserText; };
            bool ok = TryAppend(helper, Transcript, out DraftInsertStatus status, out bool uncertain);
            Check(rig.Input.Sets.Count == 0 && rig.Input.Text == UserText, "A mid-flight edit was overwritten.");
            Check(!ok || status != DraftInsertStatus.Inserted, "A mid-flight edit reported success.");
            Check(helper.LastReport.Reason == UiaRefusal.GuardRejected && !helper.LastReport.MutationAttempted, "A provider preflight refusal was not reported as GuardRejected.");
            Check(rig.Provider.LastRefusal == UiaProviderRefusal.RevisionChanged, "Provider reason wrong for a mid-flight edit.");
        }
        using (var rig = new Rig())
        {
            UiaDraftHelper helper = rig.Helper();
            helper.Begin(Guid.NewGuid(), rig.Origin);
            int arm = rig.Tree.Finds + 3;
            rig.Tree.OnFind = n => { if (n == arm) rig.Input.Focus = false; };
            TryAppend(helper, Transcript, out _, out _);
            Check(rig.Input.Sets.Count == 0 && helper.LastReport.Reason == UiaRefusal.GuardRejected && rig.Provider.LastRefusal == UiaProviderRefusal.NotFocused, "Focus lost inside the writer job still wrote.");
        }

        // Read-back mismatch, no retry, no further write.
        using (var rig = new Rig())
        {
            rig.Input.SetTransform = v => v + "!";
            UiaDraftHelper helper = rig.Helper();
            helper.Begin(Guid.NewGuid(), rig.Origin);
            bool ok = TryAppend(helper, Transcript, out DraftInsertStatus status, out bool uncertain);
            Check(!(ok && status == DraftInsertStatus.Inserted), "A read-back mismatch reported success.");
            Check(helper.LastReport.Reason == UiaRefusal.ReadBackMismatch && helper.LastReport.MutationAttempted && rig.Input.Sets.Count == 1, "A read-back mismatch was retried or hidden.");
        }
        using (var rig = new Rig())
        {
            rig.Input.SetFault = new IOException("set fault");
            UiaDraftHelper helper = rig.Helper();
            helper.Begin(Guid.NewGuid(), rig.Origin);
            bool ok = TryAppend(helper, Transcript, out DraftInsertStatus status, out bool uncertain);
            Check(!(ok && status == DraftInsertStatus.Inserted) && helper.LastReport.MutationAttempted && rig.Input.Sets.Count == 1, "A SetValue fault was reported as no-effect or retried.");
        }

        // Cancellation.
        using (var rig = new Rig())
        {
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                UiaBeginResult begin = rig.Helper().Begin(Guid.NewGuid(), rig.Origin, cts.Token);
                Check(!begin.Accepted && begin.Reason == UiaRefusal.Cancelled && rig.Input.Sets.Count == 0, "A cancelled Begin proceeded.");
            }
        }
        using (var rig = new Rig())
        using (var cts = new CancellationTokenSource())
        {
            UiaDraftHelper helper = rig.Helper();
            Check(helper.Begin(Guid.NewGuid(), rig.Origin, cts.Token).Accepted, "Begin refused.");
            cts.Cancel();
            TryAppend(helper, Transcript, out _, out _);
            Check(rig.Input.Sets.Count == 0 && helper.LastReport.Reason == UiaRefusal.Cancelled, "A cancelled Append wrote.");
        }

        // Send stays default-off and policy-gated: there is no send invoker in the provider at all.
        using (var rig = new Rig())
        {
            var options = new UiaInsertionOptions(enabled: true, sendAuthorized: true, acceptBestEffortGuard: true, readBackInterval: TimeSpan.Zero);
            var helper = new UiaDraftHelper(rig.Provider.Observer, rig.Provider.Writers, null, options, d => { });
            Check(!helper.SendEnabled && helper.Send(rig.Origin) == SendStatus.Rejected, "Send enabled without a send invoker.");
            Check(rig.Send.Reads == 0 && rig.Send.Sets.Count == 0, "Send was reached.");
        }
    }

    // ---- Smoke gating and runner -----------------------------------------------------------------------------------

    private static void SmokeParse()
    {
        Check(UiaSmokeOptions.GateVariable == "VSCOPILOTCHATVOICE_INSERT_SMOKE" && UiaSmokeOptions.FixedText == "voice insertion smoke test", "Smoke constants wrong.");
        string[] good = { "--hwnd", "0x1A2B", "--owner-pid", "4321" };
        Check(Throws<ArgumentNullException>(() => UiaSmokeParse.Parse(null, "1")), "Null args accepted.");
        foreach (string gate in new string[] { null, "", "0", "true", "yes", " 1", "1 ", "01" })
        {
            UiaSmokeParse p = UiaSmokeParse.Parse(good, gate);
            Check(p.Options == null && p.InertReason == "EnvironmentGate" && p.UsageError == null, "The route ran without the exact gate value: [" + gate + "].");
        }
        Check(UiaSmokeParse.Parse(new string[0], null).InertReason == "EnvironmentGate", "Gate not checked first.");
        Check(UiaSmokeParse.Parse(new[] { "--bogus" }, null).InertReason == "EnvironmentGate", "Bogus args ran without the gate.");

        UiaSmokeParse ok = UiaSmokeParse.Parse(good, "1");
        Check(ok.Options != null && ok.Options.Window == new IntPtr(0x1A2B) && ok.Options.OwnerProcessId == 4321 && ok.Options.WaitSeconds == 0 && ok.Options.TimeoutMilliseconds == 5000, "Parsed options wrong.");
        Check(ok.InertReason == null && ok.UsageError == null, "A valid parse is inert or invalid.");
        UiaSmokeParse full = UiaSmokeParse.Parse(new[] { "--timeout-ms", "250", "--wait-seconds", "30", "--owner-pid", "9", "--hwnd", "ff" }, "1");
        Check(full.Options != null && full.Options.Window == new IntPtr(0xFF) && full.Options.OwnerProcessId == 9 && full.Options.WaitSeconds == 30 && full.Options.TimeoutMilliseconds == 250, "Option order or hex handle wrong.");

        Check(UiaSmokeParse.Parse(new[] { "--owner-pid", "4321" }, "1").InertReason == "MissingHwnd", "A missing hwnd ran.");
        Check(UiaSmokeParse.Parse(new[] { "--hwnd", "0x1A2B" }, "1").InertReason == "MissingOwnerPid", "A missing owner pid ran.");
        Check(UiaSmokeParse.Parse(new string[0], "1").InertReason == "MissingHwnd", "No args ran.");
        Func<string[], string> usage = a => UiaSmokeParse.Parse(a, "1").UsageError;
        Check(usage(new[] { "--hwnd" }) == "MissingValue", "Dangling name accepted.");
        Check(usage(new[] { "--hwnd", "0", "--owner-pid", "1" }) == "InvalidHwnd", "A zero hwnd accepted.");
        Check(usage(new[] { "--hwnd", "0x", "--owner-pid", "1" }) == "InvalidHwnd", "An empty hex hwnd accepted.");
        Check(usage(new[] { "--hwnd", "zz", "--owner-pid", "1" }) == "InvalidHwnd", "A non-hex hwnd accepted.");
        Check(usage(new[] { "--hwnd", "-5", "--owner-pid", "1" }) == "InvalidHwnd", "A negative hwnd accepted.");
        Check(usage(new[] { "--hwnd", "12345678901234567", "--owner-pid", "1" }) == "InvalidHwnd", "An oversized hwnd accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "0" }) == "InvalidOwnerPid", "A zero pid accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "-1" }) == "InvalidOwnerPid", "A negative pid accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "abc" }) == "InvalidOwnerPid", "A non-numeric pid accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "99999999999" }) == "InvalidOwnerPid", "An oversized pid accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "1", "--wait-seconds", "121" }) == "InvalidWait", "An unbounded wait accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "1", "--wait-seconds", "-1" }) == "InvalidWait", "A negative wait accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "1", "--timeout-ms", "99" }) == "InvalidTimeout", "A tiny timeout accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "1", "--timeout-ms", "30001" }) == "InvalidTimeout", "An unbounded timeout accepted.");
        Check(usage(new[] { "--hwnd", "1", "--hwnd", "2", "--owner-pid", "1" }) == "DuplicateArgument", "A duplicate hwnd accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "1", "--owner-pid", "2" }) == "DuplicateArgument", "A duplicate pid accepted.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "1", "--text", "x" }) == "UnknownArgument", "The inserted text is configurable.");
        Check(usage(new[] { "--hwnd", "1", "--owner-pid", "1", "--send", "1" }) == "UnknownArgument", "A send option exists.");
        Check(usage(new[] { "hwnd", "1" }) == "UnknownArgument", "A bare name accepted.");
        Check(Throws<ArgumentException>(() => new UiaSmokeOptions(IntPtr.Zero, 1, 0, 5000)), "Options accepted a zero window.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaSmokeOptions(Win, 0, 0, 5000)), "Options accepted a zero pid.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaSmokeOptions(Win, 1, 121, 5000)), "Options accepted an unbounded wait.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaSmokeOptions(Win, 1, 0, 99)), "Options accepted a tiny timeout.");

        string inert = UiaSmokeResult.InertJson("EnvironmentGate");
        Check(inert == "{\"smoke\":\"inert\",\"reason\":\"EnvironmentGate\"}" && !inert.Contains("\n"), "Inert JSON wrong.");
        Check(UiaSmokeResult.UsageJson("Bad\"\\Arg\n") == "{\"smoke\":\"usage\",\"error\":\"Bad\\\"\\\\Arg \"}", "Usage JSON not escaped.");
    }

    private static UiaSmokeResult RunSmoke(Rig rig, int waitSeconds = 0, Action<int> onPause = null, long[] clock = null)
    {
        long[] time = clock ?? new long[1];
        return UiaSmokeRunner.Run(new UiaSmokeOptions(Win, Pid, waitSeconds, 2000), rig.Desktop, rig.Tree,
            d => { rig.Pauses++; time[0] += (long)d.TotalMilliseconds; onPause?.Invoke(rig.Pauses); }, () => time[0]);
    }

    private static void CheckJson(UiaSmokeResult r, params string[] secrets)
    {
        string json = r.ToJson();
        Check(json.StartsWith("{\"smoke\":\"voice-insertion\"", StringComparison.Ordinal) && json.EndsWith("}", StringComparison.Ordinal), "JSON shape wrong.");
        Check(json.IndexOf('\n') < 0 && json.IndexOf('\r') < 0, "JSON is not one line.");
        Check(json.Contains("\"sendInvoked\":false") && json.Contains("\"atomicNoOverwrite\":false") && !json.Contains("\"sendInvoked\":true") && !json.Contains("\"atomicNoOverwrite\":true"), "JSON claims send or atomicity.");
        int depth = 0, quotes = 0;
        foreach (char c in json) { if (c == '{') depth++; else if (c == '}') depth--; else if (c == '"') quotes++; }
        Check(depth == 0 && quotes % 2 == 0, "JSON is unbalanced.");
        foreach (string secret in secrets) Check(!json.Contains(secret), "JSON carries content: " + secret);
        Check(!json.Contains(UiaSmokeOptions.FixedText) && !json.Contains(UserText) && !json.Contains(Transcript), "JSON carries draft text.");
    }

    private static void SmokeRunner()
    {
        using (var rig = new Rig(attach: false))
        {
            UiaSmokeResult r = RunSmoke(rig);
            Check(r.Success && r.ExitCode == 0 && r.Status == "ok" && r.Stage == "Restore", "Smoke did not succeed: " + r.ToJson());
            Check(r.Inserted && r.ReadBackExact == true && r.Restored == true && r.MutationAttempted && r.BestEffortGuard && r.Mechanism == UiaMechanism.ValuePattern, "Smoke flags wrong: " + r.ToJson());
            Check(!r.SendInvoked && !r.AtomicNoOverwrite && r.Capability != null && r.Capability.Kind == UiaCapabilityKind.BestEffortValuePattern, "Smoke verdict wrong.");
            Check(rig.Input.Sets.SequenceEqual(new[] { UiaSmokeOptions.FixedText, "" }) && rig.Input.Text == "", "Smoke did not insert then restore exactly: " + string.Join("|", rig.Input.Sets));
            Check(rig.Send.Sets.Count == 0, "Smoke touched Send.");
            CheckJson(r);
            Check(r.ToJson().Contains("\"status\":\"ok\"") && r.ToJson().Contains("\"restored\":true") && r.ToJson().Contains("\"inserted\":true") && r.ToJson().Contains("\"capability\":{\"verdict\":\"BestEffortValuePattern\""), "JSON status wrong.");
        }

        using (var rig = new Rig(attach: false))
        {
            rig.Input.Text = UserText;
            UiaSmokeResult r = RunSmoke(rig);
            Check(!r.Success && r.ExitCode == 1 && r.Status == "refused" && r.Stage == "Begin" && r.Reason == UiaRefusal.DraftNotEmpty, "A non-empty draft was not refused: " + r.ToJson());
            Check(rig.Input.Sets.Count == 0 && rig.Input.Text == UserText && !r.Inserted && !r.MutationAttempted, "A non-empty draft was touched.");
            CheckJson(r, UserText);
        }

        using (var rig = new Rig(attach: false))
        {
            rig.Desktop.Owners[Win] = Pid + 1;
            UiaSmokeResult r = RunSmoke(rig);
            Check(r.Status == "attach-refused" && r.Stage == "Attach" && r.ProviderReason == UiaProviderRefusal.OwnerPidMismatch && rig.Input.Sets.Count == 0 && rig.Tree.Finds == 0, "A wrong pid attached: " + r.ToJson());
            CheckJson(r);
        }
        using (var rig = new Rig(attach: false))
        {
            rig.Desktop.Owners.Clear();
            Check(RunSmoke(rig).ProviderReason == UiaProviderRefusal.WindowGone, "A dead window ran the smoke.");
            rig.Desktop.Owners[Win] = Pid;
            rig.Desktop.Throw = true;
            UiaSmokeResult r = RunSmoke(rig);
            Check(!r.Success && r.Status == "attach-refused" && rig.Input.Sets.Count == 0, "A desktop fault ran the smoke.");
        }

        // Disabled / read-only / stale / missing inputs never write and report the refusal.
        Func<Action<Rig>, UiaSmokeResult> run = arrange => { using (var rig = new Rig(attach: false)) { arrange(rig); UiaSmokeResult r = RunSmoke(rig); Check(rig.Input.Sets.Count == 0, "A refused smoke wrote."); Check(!r.Success && r.ExitCode == 1, "A refused smoke succeeded."); CheckJson(r); return r; } };
        Check(run(r => r.Input.EnabledValue = false).Status == "refused", "A disabled input smoke not refused.");
        Check(run(r => r.Input.ReadOnly = true).Reason == UiaRefusal.PromptReadOnly, "A read-only input smoke not refused.");
        Check(run(r => r.Input.Stale = true).ProviderReason == UiaProviderRefusal.ElementNotFound, "A stale input smoke not refused.");
        Check(run(r => r.Tree.Inputs.Clear()).ProviderReason == UiaProviderRefusal.ElementNotFound, "A missing input smoke not refused.");
        Check(run(r => r.Tree.Inputs.Add(new FEl { Key = "rt-2" })).Reason == UiaRefusal.PromptNotUnique, "An ambiguous smoke not refused.");
        Check(run(r => r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "s" })).Reason == UiaRefusal.ChatBusy, "A busy chat smoke not refused.");
        Check(run(r => r.Tree.Throw = true).Status == "refused", "A search fault smoke not refused.");

        // The user must put the chat in front: bounded polling, never taking focus itself.
        using (var rig = new Rig(attach: false))
        {
            rig.Desktop.Foreground = new IntPtr(0x3000);
            UiaSmokeResult r = RunSmoke(rig, 0);
            Check(r.Status == "refused" && r.Reason == UiaRefusal.ForegroundChanged && rig.Pauses == 0, "Zero wait polled or ran.");
        }
        using (var rig = new Rig(attach: false))
        {
            rig.Desktop.Foreground = new IntPtr(0x3000);
            long[] clock = { 0 };
            UiaSmokeResult r = RunSmoke(rig, 2, null, clock);
            Check(r.Status == "refused" && r.Reason == UiaRefusal.ForegroundChanged && rig.Pauses >= 4 && rig.Pauses <= 12 && rig.Input.Sets.Count == 0, "Bounded wait wrong: " + rig.Pauses);
            Check(r.ElapsedMilliseconds >= 2000 && r.ElapsedMilliseconds < 4000, "Elapsed time wrong.");
        }
        using (var rig = new Rig(attach: false))
        {
            rig.Desktop.Foreground = new IntPtr(0x3000);
            UiaSmokeResult r = RunSmoke(rig, 5, n => { if (n == 3) rig.Desktop.Foreground = Win; });
            Check(r.Success && rig.Input.Text == "" && rig.Input.Sets.Count == 2, "The smoke did not proceed once the chat was foreground: " + r.ToJson());
        }
        using (var rig = new Rig(attach: false))
        {
            rig.Input.Focus = false;
            UiaSmokeResult r = RunSmoke(rig, 5, n => { if (n == 2) rig.Input.Focus = true; });
            Check(r.Success && rig.Input.Sets.Count == 2, "The smoke did not wait for focus: " + r.ToJson());
        }
        using (var rig = new Rig(attach: false))
        {
            rig.Input.Text = UserText;
            UiaSmokeResult r = RunSmoke(rig, 5);
            Check(r.Reason == UiaRefusal.DraftNotEmpty && rig.Pauses == 0, "A non-empty draft was polled instead of refused.");
        }

        // Restore failure is loud and never silent.
        using (var rig = new Rig(attach: false))
        {
            int sets = 0;
            rig.Input.SetTransform = v => ++sets == 1 ? v : rig.Input.Text;
            UiaSmokeResult r = RunSmoke(rig);
            Check(!r.Success && r.ExitCode == 1 && r.Status == "restore-failed" && r.Inserted && r.ReadBackExact == true && r.Restored == false, "A failed restore was not reported: " + r.ToJson());
            CheckJson(r);
            Check(r.ToJson().Contains("\"restored\":false") && r.ToJson().Contains("\"inserted\":true"), "Restore failure JSON wrong.");
        }
        using (var rig = new Rig(attach: false))
        {
            rig.Input.SetFault = null;
            int sets = 0;
            rig.Input.SetHook = v => { if (++sets == 2) rig.Input.SetFault = new IOException("restore fault"); };
            UiaSmokeResult r = RunSmoke(rig);
            Check(!r.Success && r.Status == "restore-failed" && r.Restored == false, "A restore fault was not reported.");
        }

        // A read-back that does not match is reported, and the exact fixed text is still cleared.
        using (var rig = new Rig(attach: false))
        {
            int sets = 0;
            rig.Input.SetTransform = v => ++sets == 1 ? v + "!" : v;
            UiaSmokeResult r = RunSmoke(rig);
            Check(!r.Success && r.ExitCode == 1 && r.Stage != "Begin" && r.MutationAttempted, "A mismatched read-back reported success: " + r.ToJson());
            Check(rig.Input.Sets.Count >= 1, "No write happened in the mismatch scenario.");
            CheckJson(r);
        }
    }

    // ---- Static guarantees ------------------------------------------------------------------------------------------

    private static string FindRoot()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "VsCopilotChatVoice.slnx")))
            directory = Path.GetDirectoryName(directory.TrimEnd('\\'));
        if (directory == null) throw new InvalidOperationException("Repository root was not found.");
        return directory;
    }

    // The provider's guarded Send: presses exactly one visible Send button, once, only when everything still matches and the chat is idle.
    private static void SendInvocation()
    {
        Func<Action<Rig>, Rig, SendStatus> invoke = (arrange, rig) =>
        {
            rig.Input.Text = "Dictated text";
            UiaComposerObservation o = rig.Observe();
            UiaMutationGuard guard = rig.Guard(o);
            arrange(rig);
            return rig.Provider.InvokeSend(guard);
        };
        using (var rig = new Rig())
        {
            Check(invoke(r => { }, rig) == SendStatus.Accepted && rig.Send.Invokes == 1 && rig.Input.Sets.Count == 0, "A fully matching idle chat did not press Send once.");
        }
        var rejections = new (string Name, Action<Rig> Arrange)[]
        {
            ("busy", r => r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "busy-stop" })),
            ("cancel-button", r => r.Tree.Buttons.Add(new FEl { NameValue = "Cancel", Key = "busy-cancel" })),
            ("no focus", r => r.Input.Focus = false),
            ("foreground", r => r.Desktop.Foreground = new IntPtr(0x3000)),
            ("draft edited", r => r.Input.Text = "Dictated text plus more"),
            ("draft emptied", r => r.Input.Text = ""),
            ("send disabled", r => r.Send.EnabledValue = false),
            ("send not invokable", r => r.Send.Invokable = false),
            ("two send buttons", r => r.Tree.Buttons.Add(new FEl { NameValue = "Send", Key = "send-2", Invokable = true })),
            ("no buttons", r => r.Tree.Buttons.Clear()),
            ("offscreen send", r => r.Send.Offscreen = true),
            ("read only", r => r.Input.ReadOnly = true),
            ("disabled input", r => r.Input.EnabledValue = false),
            ("second pane", r => r.Tree.Inputs.Add(new FEl { Key = "rt-2" })),
            ("stale input", r => r.Input.Stale = true),
            ("stale send", r => r.Send.Stale = true),
            ("re-owned window", r => r.Desktop.Owners[Win] = Pid + 1)
        };
        foreach (var item in rejections)
            using (var rig = new Rig())
            {
                Check(invoke(item.Arrange, rig) == SendStatus.Rejected, "A changed chat did not reject Send: " + item.Name);
                Check(rig.Send.Invokes == 0 && rig.Tree.Buttons.All(b => ((FEl)b).Invokes == 0), "A rejected Send still pressed a button: " + item.Name);
            }
        // Steer/Stop/Cancel are never pressed, even when they are the only buttons.
        using (var rig = new Rig())
        {
            var stop = new FEl { NameValue = "Stop", Key = "only-stop", Invokable = true };
            rig.Tree.Buttons.Clear(); rig.Tree.Buttons.Add(rig.Send); rig.Tree.Buttons.Add(stop);
            Check(invoke(r => { }, rig) == SendStatus.Rejected && stop.Invokes == 0 && rig.Send.Invokes == 0, "A Stop button was pressed or Send was pressed beside it.");
        }
        using (var rig = new Rig())
        {
            rig.Send.InvokeFault = new IOException("Synthetic press failure.");
            Check(invoke(r => { }, rig) == SendStatus.Uncertain && rig.Send.Invokes == 1, "A fault while pressing Send was not uncertain and single.");
        }
        // The controller's mutation admission is SINGLE-USE (the paste claims it), so the send must not depend on it. It would
        // otherwise be refused every time (the original live failure); cancellation is the helper's request-token check instead.
        using (var rig = new Rig())
        {
            bool claimed = false;
            rig.Provider.MutationAdmission = () => { if (claimed) return false; claimed = true; return true; };
            Check(rig.Provider.MutationAdmission() && invoke(r => { }, rig) == SendStatus.Accepted && rig.Send.Invokes == 1,
                "A spent single-use mutation admission blocked the send.");
        }
        // Each refusal names a content-free reason through the provider, which the coordinator logs.
        foreach (var named in new (string Name, Action<Rig> Arrange, UiaProviderRefusal Reason)[]
        {
            ("busy", r => r.Tree.Buttons.Add(new FEl { NameValue = "Stop", Key = "n-stop" }), UiaProviderRefusal.ChatBusy),
            ("no focus", r => r.Input.Focus = false, UiaProviderRefusal.NotFocused),
            ("foreground", r => r.Desktop.Foreground = new IntPtr(0x3000), UiaProviderRefusal.ForegroundChanged),
            ("send disabled", r => r.Send.EnabledValue = false, UiaProviderRefusal.SendButtonUnavailable),
            ("send not invokable", r => r.Send.Invokable = false, UiaProviderRefusal.SendButtonUnavailable),
            // Two visible Send buttons make the chat state unknown (idle needs exactly one), which is refused before any button check.
            ("two sends", r => r.Tree.Buttons.Add(new FEl { NameValue = "Send", Key = "n-send2", Invokable = true }), UiaProviderRefusal.ChatStateUnknown),
            ("no buttons", r => r.Tree.Buttons.Clear(), UiaProviderRefusal.ChatStateUnknown),
            ("read only", r => r.Input.ReadOnly = true, UiaProviderRefusal.ReadOnly)
        })
            using (var rig = new Rig())
            {
                Check(invoke(named.Arrange, rig) == SendStatus.Rejected && rig.Provider.LastRefusal == named.Reason,
                    "The send refusal did not name its reason: " + named.Name + " gave " + rig.Provider.LastRefusal);
            }
        using (var rig = new Rig())
        {
            invoke(r => { }, rig);
            Check(rig.Provider.LastRefusal == UiaProviderRefusal.None, "A successful send left a stale refusal.");
        }
        using (var rig = new Rig())
        {
            rig.Input.Text = "Dictated text";
            UiaComposerObservation o = rig.Observe();
            var otherPrompt = new UiaMutationGuard(UiaMechanism.ValuePattern, rig.Origin, o.InstanceId, o.ProcessId, o.ProcessStartTicks, o.Window, "ask-copilot:other", o.Revision);
            var otherRevision = new UiaMutationGuard(UiaMechanism.ValuePattern, rig.Origin, o.InstanceId, o.ProcessId, o.ProcessStartTicks, o.Window, o.PromptId, o.Revision + 1);
            var otherInstance = new UiaMutationGuard(UiaMechanism.ValuePattern, rig.Origin, Guid.NewGuid(), o.ProcessId, o.ProcessStartTicks, o.Window, o.PromptId, o.Revision);
            Check(rig.Provider.InvokeSend(otherPrompt) == SendStatus.Rejected && rig.Provider.InvokeSend(otherRevision) == SendStatus.Rejected &&
                rig.Provider.InvokeSend(otherInstance) == SendStatus.Rejected && rig.Send.Invokes == 0, "A guard for another prompt, revision or instance pressed Send.");
            Check(Throws<ArgumentNullException>(() => rig.Provider.InvokeSend(null)), "A null send guard was accepted.");
        }
    }

    private static void Isolation()
    {
        Check(typeof(UiaChatProvider).Namespace == "VsCopilotChatVoice.Gestures", "Provider namespace wrong.");
        Func<Type, string[]> methods = t => t.GetMethods().Where(m => !m.IsSpecialName).Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
        Check(methods(typeof(IUiaElement)).SequenceEqual(new[] { "ReadCaret", "ReadText", "ReadValue", "SetValue" }), "IUiaElement exposes an unexpected action.");
        Check(methods(typeof(IUiaDesktop)).SequenceEqual(new[] { "ForegroundWindow", "TryGetProcessStartTicks", "TryGetWindowOwner" }), "IUiaDesktop exposes an unexpected action.");
        Check(methods(typeof(IUiaTree)).SequenceEqual(new[] { "Find" }), "IUiaTree exposes an unexpected action.");
        foreach (Type t in new[] { typeof(IUiaElement), typeof(IUiaDesktop), typeof(IUiaTree) })
            // SupportsInvoke is a read-only capability flag (IsInvokePatternAvailable), never an action.
            foreach (string name in t.GetMembers().Select(m => m.Name).Where(n => n != "get_SupportsInvoke" && n != "SupportsInvoke"))
                foreach (string forbidden in new[] { "Invoke", "Click", "SetFocus", "Activate", "Select", "Clipboard", "SendKeys", "Toggle", "Expand", "Press" })
                    Check(name.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) < 0, "A UIA interface has an action member: " + name);

        Assembly self = typeof(InputUiaProviderRegressionTests).Assembly;
        foreach (string absent in new[] { "UiaRealDesktop", "UiaRealTree", "UiaRealElement" })
            Check(self.GetType("VsCopilotChatVoice.Gestures." + absent, false) == null, "The real UIA binding is compiled into the test executable: " + absent);
        foreach (Type type in self.GetTypes())
        {
            if (type.IsInterface) continue;
            bool real = typeof(IUiaElement).IsAssignableFrom(type) || typeof(IUiaTree).IsAssignableFrom(type) || typeof(IUiaDesktop).IsAssignableFrom(type);
            if (real) Check(type.DeclaringType == typeof(InputUiaProviderRegressionTests), "A non-fake implements a UIA layer interface: " + type.FullName);
            // Only test fakes may implement the send invoker or the send button inside this executable; the real ones live in
            // UiaRealSender.cs, which is source-scanned below and is never linked into the tests or the VSIX.
            Check((!typeof(IUiaSendInvoker).IsAssignableFrom(type) && !typeof(IUiaSendButton).IsAssignableFrom(type)) ||
                type.DeclaringType == typeof(InputInsertionAdapterRegressionTests) || type.DeclaringType == typeof(InputInsertionCoordinatorRegressionTests) ||
                type.DeclaringType == typeof(InputUiaProviderRegressionTests), "A production type invokes Send: " + type.FullName);
        }
        Check(typeof(IUiaDraftWriter).IsAssignableFrom(typeof(UiaChatProvider).GetNestedTypes(BindingFlags.NonPublic).Single(t => t.Name == "ValuePatternWriter")), "ValuePatternWriter missing.");

        string root = FindRoot();
        string dir = Path.Combine(root, "src", "VsCopilotChatVoice.InputController", "Insertion");
        foreach (string file in new[] { "UiaPlatform.cs", "UiaStaWorker.cs", "UiaChatProvider.cs", "UiaSmokeRunner.cs", "UiaDraftAdapter.cs" })
        {
            string source = File.ReadAllText(Path.Combine(dir, file));
            foreach (string forbidden in new[]
            {
                "System.Windows", "UIAutomation", "AutomationElement", "InvokePattern", "Clipboard.SetText", "Clipboard.GetText", "Clipboard.SetData", "Clipboard.Clear", "SendInput", "keybd_event",
                "SetForegroundWindow", "SetFocus", "DllImport", "user32", "System.Diagnostics", "Process.", "File.", "Console.",
                "NAudio", "VsCopilotChatVoice.Capture", "Environment.GetEnvironmentVariable", "System.Net", "IUiaSendInvoker()"
            })
                Check(source.IndexOf(forbidden, StringComparison.Ordinal) < 0, file + " reaches an effect API: " + forbidden);
            if (file != "UiaDraftAdapter.cs") Check(!source.Contains("IUiaSendInvoker"), file + " mentions a send invoker.");
        }
        // The single place that presses a chat button: exactly one InvokePattern press, no other action API, never linked into the
        // tests, the smoke tool or the VSIX, and reachable only through the provider's guarded InvokeSend.
        string sender = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InputController", "InsertionRuntime", "UiaRealSender.cs"));
        foreach (string forbidden in new[]
        {
            "SetFocus", "SetForegroundWindow", "Clipboard", "SendInput", "SendKeys", "keybd_event", "mouse_event", "ExpandCollapse", "TogglePattern",
            "SelectionItemPattern", "ScrollItem", "WindowPattern", ".Click", "PostMessage", "SendMessage", "ShowWindow", "BringWindowToTop", "DllImport",
            "File.", "Console.", "Process.", "NAudio", "Registry", ".SetValue(", "ValuePattern"
        })
            Check(sender.IndexOf(forbidden, StringComparison.Ordinal) < 0, "UiaRealSender.cs reaches a forbidden API: " + forbidden);
        Check(Regex.Matches(sender, @"\.Invoke\(\)").Count == 1 && Regex.Matches(sender, "InvokePattern").Count == 2 &&
            sender.Contains("InvokePattern.Pattern") && sender.Contains("provider.InvokeSend(guard)") && sender.Contains("EnforcesMutationBoundaryGuard => true"),
            "UiaRealSender.cs presses in an unexpected number of places or no longer routes through the guarded provider send.");
        string providerSource = File.ReadAllText(Path.Combine(dir, "UiaChatProvider.cs"));
        Check(Regex.Matches(providerSource, @"button\.Invoke\(\)").Count == 1 && Regex.Matches(providerSource, @"internal SendStatus InvokeSend\(").Count == 1 &&
            providerSource.Contains("reading.SendButtons != 1") && providerSource.Contains("obs.Responding != false"),
            "The provider presses Send in an unexpected place or lost its single-button and idle-chat checks.");
        foreach (string callerFile in Directory.GetFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(callerFile);
            if (text.Contains("InvokePattern") && !callerFile.EndsWith("UiaRealSender.cs", StringComparison.OrdinalIgnoreCase) && !callerFile.EndsWith("UiaRealPlatform.cs", StringComparison.OrdinalIgnoreCase))
                Check(false, "InvokePattern is used outside the dedicated send binding: " + Path.GetFileName(callerFile));
        }
        string runner = File.ReadAllText(Path.Combine(dir, "UiaSmokeRunner.cs"));
        Check(runner.Contains("sendAuthorized: false") && !runner.Contains("sendAuthorized: true") && !runner.Contains(".Send(") && !runner.Contains("UiaSendInvoker"), "The smoke runner has a send path.");

        string real2 = File.ReadAllText(Path.Combine(dir, "UiaRealPlatform.cs"));
        foreach (string forbidden in new[]
        {
            "InvokePattern.Pattern", "(InvokePattern", "InvokePattern)", ".Invoke(", "SetFocus", "SetForegroundWindow", "Clipboard", "SendInput", "SendKeys",
            "keybd_event", "mouse_event", "ExpandCollapse", "TogglePattern", "SelectionItemPattern", "ScrollItem", "WindowPattern", ".Click", "PostMessage",
            "SendMessage", "ShowWindow", "BringWindowToTop", "AttachThreadInput", "SetWindowPos", "File.", "Console.", "NAudio", "Registry"
        })
            Check(real2.IndexOf(forbidden, StringComparison.Ordinal) < 0, "The real UIA binding reaches a forbidden API: " + forbidden);
        Check(real2.Contains("ValuePattern") && real2.Contains(".SetValue("), "The real binding lost its ValuePattern write.");
        Check(real2.Split(new[] { ".SetValue(" }, StringSplitOptions.None).Length == 2, "The real binding has more than one write call.");
        string[] dllImports = real2.Split(new[] { "[DllImport" }, StringSplitOptions.None).Skip(1).Select(s => s.Substring(0, s.IndexOf(';'))).ToArray();
        Check(dllImports.Length == 3 && dllImports.All(s => s.Contains("IsWindow") || s.Contains("GetWindowThreadProcessId") || s.Contains("GetForegroundWindow")), "The real binding imports an unexpected Win32 function.");

        string program = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InsertSmoke", "Program.cs"));
        Check(program.Contains("UiaSmokeOptions.GateVariable") && program.Contains("GetEnvironmentVariable") && program.Contains("return 2;"), "The smoke entry point is not gated.");
        Check(program.IndexOf("UiaSmokeRunner.Run", StringComparison.Ordinal) > program.IndexOf("InertJson", StringComparison.Ordinal), "The smoke runs before its inert checks.");
        string smokeProject = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InsertSmoke", "VsCopilotChatVoice.InsertSmoke.csproj"));
        foreach (string forbidden in new[] { "ProjectReference", "NAudio", "Capture", "VoiceRunner", "PillHost", "Pill.", "InputController.csproj", "VisualStudio", "Reader.csproj" })
            Check(smokeProject.IndexOf(forbidden, StringComparison.Ordinal) < 0, "The smoke project references " + forbidden);
        string slnx = File.ReadAllText(Path.Combine(root, "VsCopilotChatVoice.slnx"));
        Check(slnx.IndexOf("InsertSmoke", StringComparison.OrdinalIgnoreCase) < 0, "The smoke project is part of the default solution build.");
        string tests = File.ReadAllText(Path.Combine(root, "tests", "VsCopilotChatVoice.Reader.Tests", "VsCopilotChatVoice.Reader.Tests.csproj"));
        Check(tests.IndexOf("UiaRealPlatform", StringComparison.Ordinal) < 0 && tests.IndexOf("InsertSmoke", StringComparison.Ordinal) < 0, "The test executable links the real binding.");
        string controller = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InputController", "VsCopilotChatVoice.InputController.csproj"));
        Check(controller.Contains("<Compile Remove=\"Insertion\\**\\*.cs\" />") && controller.Contains("<Compile Include=\"Insertion\\UiaChatProvider.cs\" />") &&
            controller.IndexOf("InsertSmoke", StringComparison.Ordinal) < 0, "The external provider include or smoke exclusion changed.");
        string vsix = VsixProjectGuard.Text(File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.VisualStudio", "VsCopilotChatVoice.VisualStudio.csproj")));
        foreach (string forbidden in new[] { "Insertion", "InsertSmoke", "UiaChat", "UiaStaWorker", "UiaReal", "UiaDraft", "VsCopilotChatVoice.InputController", "VsCopilotChatVoice.Capture", "NAudio", "VoiceRunner", "PillHost" })
            Check(vsix.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) < 0, "The VSIX project references " + forbidden);

        var binaries = new List<string>
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.VisualStudio.dll"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.Reader.exe")
        };
        foreach (string binary in binaries.Where(File.Exists))
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(binary);
            foreach (string name in new[] { "UiaChatProvider", "UiaStaWorker", "UiaRealDesktop", "UiaRealTree", "UiaRealElement", "UiaSmokeRunner", "UiaRealClipboard", "UiaRealKeySender", "UiaPasteServices", "IUiaPasteClipboard", "IUiaKeySender", "IUiaElement", "IUiaTree", "IUiaDesktop", "UiaProviderRefusal" })
                Check(assembly.GetType("VsCopilotChatVoice.Gestures." + name, false) == null, "The opt-in UIA provider entered " + Path.GetFileName(binary));
        }
        Check(!UiaInsertionOptions.Default.Enabled && !UiaInsertionOptions.Default.AcceptBestEffortGuard && !UiaInsertionOptions.Default.SendAuthorized, "Adapter defaults are not all off.");
    }

    internal static int Run()
    {
        try
        {
            OptionsAndTracker(); WorkerBehavior(); Attach(); Observation(); WriterBehavior(); Capability(); EndToEnd();
            SendInvocation(); SmokeParse(); SmokeRunner(); Isolation();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex);
            return 1;
        }
        Console.WriteLine("PASS: UIA provider, STA worker and smoke logic, " + assertions + " assertions (fake desktop/tree/elements only; no real UIA, window, clipboard, keys, send or microphone)");
        return 0;
    }
}
