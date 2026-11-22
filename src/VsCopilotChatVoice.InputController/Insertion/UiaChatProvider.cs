#nullable enable
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace VsCopilotChatVoice.Gestures;

// Real (but still unwired and opt-in) UI Automation provider behind UiaDraftHelper's observer/writer interfaces. It
// attaches to ONE chat window given as an explicit HWND plus the expected owner process id, finds the single Copilot chat
// input (an Edit named "Ask Copilot" whose AutomationId or class is WpfTextView, inside a WpfTextViewHost parent) and
// describes the Send button without ever being able to invoke it. It reads the draft through ValuePattern, else
// TextPattern, and writes only through ValuePattern.SetValue.
//
// It does NOT provide an atomic no-overwrite guarantee and never claims one: UI Automation has no compare-and-set. Its
// ValuePattern writer therefore declares EnforcesMutationBoundaryGuard = false and only the explicit best-effort marker,
// which UiaDraftHelper admits only when UiaInsertionOptions.AcceptBestEffortGuard is set for an approved experiment. The
// best-effort preflight (identity, foreground, focus, idle chat, baseline and revision, all in the same worker job as
// the write) narrows the race window but cannot close it, and an exact read-back cannot reveal an overwritten edit.
// Clipboard paste and synthetic keys are unimplemented: their writers refuse with NotSupported. No Send invoker exists.
//
// Every UI Automation call runs on one STA worker under a bounded wait. A stale element, a changed identity, a second
// candidate input or any timeout refuses; the provider never silently reacquires a different element (Rebind is an
// explicit caller action). Reports, reasons and exceptions never contain draft or transcript text.

internal sealed class UiaProviderOptions
{
    internal UiaProviderOptions(TimeSpan? operationTimeout = null, string inputName = "Ask Copilot",
        string inputIdentity = "WpfTextView", string hostAutomationId = "WpfTextViewHost", string sendButtonName = "Send",
        IReadOnlyList<string>? busyButtonNames = null)
    {
        TimeSpan timeout = operationTimeout ?? TimeSpan.FromSeconds(5);
        if (timeout < UiaStaWorker.MinimumTimeout || timeout > UiaStaWorker.MaximumTimeout)
            throw new ArgumentOutOfRangeException(nameof(operationTimeout));
        if (string.IsNullOrWhiteSpace(inputName) || string.IsNullOrWhiteSpace(inputIdentity) ||
            string.IsNullOrWhiteSpace(hostAutomationId) || string.IsNullOrWhiteSpace(sendButtonName))
            throw new ArgumentException("Names must not be empty.");
        OperationTimeout = timeout;
        InputName = inputName;
        InputIdentity = inputIdentity;
        HostAutomationId = hostAutomationId;
        SendButtonName = sendButtonName;
        BusyButtonNames = busyButtonNames ?? new[] { "Stop", "Cancel" };
    }

    internal static UiaProviderOptions Default { get; } = new UiaProviderOptions();

    internal TimeSpan OperationTimeout { get; }
    internal string InputName { get; }
    // Matched against the AutomationId or the class name of the input element.
    internal string InputIdentity { get; }
    internal string HostAutomationId { get; }
    internal string SendButtonName { get; }
    // A visible button with one of these names means the chat is responding. Unverified live names; configurable.
    internal IReadOnlyList<string> BusyButtonNames { get; }
}

// A poll-based revision: it advances whenever an observation sees different text. It cannot see an edit that was made
// and reverted between two observations, which is exactly why it is not an atomic guard.
internal sealed class UiaRevisionTracker
{
    private readonly object gate = new object();
    private string? key;
    private string? text;
    private long revision;

    internal long Observe(string elementKey, string? current)
    {
        lock (gate)
        {
            if (!string.Equals(key, elementKey, StringComparison.Ordinal))
            {
                key = elementKey;
                text = current;
                revision = 1;
                return revision;
            }
            if (current != null && !string.Equals(text, current, StringComparison.Ordinal))
            {
                text = current;
                revision++;
            }
            return revision;
        }
    }

    internal long Current { get { lock (gate) return revision; } }

    internal void Reset()
    {
        lock (gate)
        {
            key = null;
            text = null;
            revision = 0;
        }
    }
}

internal sealed class UiaSetOutcome
{
    internal UiaSetOutcome(UiaWriteStatus status, UiaProviderRefusal reason)
    {
        Status = status;
        Reason = reason;
    }

    internal UiaWriteStatus Status { get; }
    internal UiaProviderRefusal Reason { get; }
}

internal enum UiaCapabilityKind { Unavailable, ObserveOnly, BestEffortValuePattern }

// Content-free description of what the provider found. The draft length is the only draft-derived number.
internal sealed class UiaCapabilityVerdict
{
    internal UiaCapabilityKind Kind { get; set; }
    internal UiaProviderRefusal Refusal { get; set; }
    internal int InputCandidates { get; set; }
    internal bool Bound { get; set; }
    internal bool ValuePatternSupported { get; set; }
    internal bool TextPatternSupported { get; set; }
    internal bool? ValueReadOnly { get; set; }
    internal bool? Enabled { get; set; }
    internal bool? Focused { get; set; }
    internal bool Foreground { get; set; }
    internal bool? Responding { get; set; }
    internal int DraftLength { get; set; } = -1;
    internal bool? ValueAndTextAgree { get; set; }
    internal int SendButtons { get; set; }
    internal bool? SendEnabled { get; set; }
    internal bool? SendInvokable { get; set; }
    internal int BusyButtons { get; set; }
    // Constants of this slice: stated so no consumer can infer more than exists.
    internal string ClipboardPaste => "NotSupported";
    internal string SyntheticKeys => "NotSupported";
    internal bool AtomicNoOverwrite => false;
    internal bool SendInvoked => false;
}

internal sealed class UiaChatProvider : IDisposable
{
    internal const string UnsupportedReason = "NotSupported";

    private sealed class Reading
    {
        internal UiaProviderRefusal Refusal;
        internal UiaComposerObservation? Observation;
        internal IUiaElement? Element;
        internal int InputCandidates;
        internal bool Bound;
        internal int SendButtons;
        internal bool? SendEnabled;
        internal bool? SendInvokable;
        internal int BusyButtons;
        internal bool? ValueAndTextAgree;
    }

    private readonly IUiaDesktop desktop;
    private readonly IUiaTree tree;
    private readonly UiaStaWorker worker;
    private readonly bool ownsWorker;
    private readonly UiaProviderOptions options;
    private readonly IReadOnlyList<string> buttonNames;
    private readonly IntPtr window;
    private readonly int ownerProcessId;
    private readonly long ownerStartTicks;
    private readonly Guid instanceId;
    private readonly CommitOrigin origin;
    private readonly UiaRevisionTracker tracker = new UiaRevisionTracker();
    private readonly object gate = new object();
    // Touched only on the worker thread.
    private IUiaElement? bound;
    private string boundKey = "";
    private string boundAutomationId = "";
    private string boundClass = "";
    private bool stale;
    private UiaProviderRefusal lastRefusal;

    private UiaChatProvider(IUiaDesktop desktop, IUiaTree tree, UiaStaWorker worker, bool ownsWorker, UiaProviderOptions options,
        IntPtr window, int ownerProcessId, long ownerStartTicks, CommitOrigin origin)
    {
        this.desktop = desktop;
        this.tree = tree;
        this.worker = worker;
        this.ownsWorker = ownsWorker;
        this.options = options;
        this.window = window;
        this.ownerProcessId = ownerProcessId;
        this.ownerStartTicks = ownerStartTicks;
        this.origin = origin;
        var names = new List<string> { options.SendButtonName };
        names.AddRange(options.BusyButtonNames);
        buttonNames = names;
        using (var md5 = MD5.Create())
        {
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("vcv-uia-instance:" + ownerProcessId + ":" + ownerStartTicks));
            instanceId = new Guid(hash);
        }
        Observer = new ChatObserver(this);
        ValueWriter = new ValuePatternWriter(this);
        Writers = new IUiaDraftWriter[]
        {
            ValueWriter, new UnsupportedWriter(this, UiaMechanism.TextPatternClipboard), new UnsupportedWriter(this, UiaMechanism.SyntheticKeys)
        };
    }

    // Attaches to one window by explicit handle and verifies, on the STA worker, that it is a live window owned by the
    // expected process. Reads no element. Throws UiaProviderException with a content-free reason.
    internal static UiaChatProvider Attach(IUiaDesktop desktop, IUiaTree tree, IntPtr window, int ownerProcessId,
        CommitOrigin origin, UiaProviderOptions? options = null, UiaStaWorker? worker = null)
    {
        if (desktop == null) throw new ArgumentNullException(nameof(desktop));
        if (tree == null) throw new ArgumentNullException(nameof(tree));
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        if (window == IntPtr.Zero) throw new ArgumentException("An explicit window handle is required.", nameof(window));
        if (ownerProcessId <= 0) throw new ArgumentException("An explicit owner process id is required.", nameof(ownerProcessId));
        UiaProviderOptions effective = options ?? UiaProviderOptions.Default;
        bool owns = worker == null;
        UiaStaWorker effectiveWorker = worker ?? new UiaStaWorker();
        try
        {
            long ticks = Unwrap(() => effectiveWorker.Run(() =>
            {
                if (!desktop.TryGetWindowOwner(window, out int pid)) throw new UiaProviderException(UiaProviderRefusal.WindowGone);
                if (pid != ownerProcessId) throw new UiaProviderException(UiaProviderRefusal.OwnerPidMismatch);
                if (!desktop.TryGetProcessStartTicks(pid, out long start) || start <= 0)
                    throw new UiaProviderException(UiaProviderRefusal.OwnerProcessChanged);
                return start;
            }, effective.OperationTimeout));
            return new UiaChatProvider(desktop, tree, effectiveWorker, owns, effective, window, ownerProcessId, ticks, origin);
        }
        catch
        {
            if (owns) effectiveWorker.Dispose();
            throw;
        }
    }

    internal IUiaComposerObserver Observer { get; }
    // The only mechanism with an implementation in this slice. Best-effort preflight; never a verified guard.
    internal IUiaDraftWriter ValueWriter { get; }
    // ValuePattern first, then the two explicitly unsupported mechanisms (clipboard paste, synthetic keys).
    internal IReadOnlyList<IUiaDraftWriter> Writers { get; }
    internal CommitOrigin Origin => origin;
    internal IntPtr Window => window;
    internal int OwnerProcessId => ownerProcessId;
    internal Guid InstanceId => instanceId;
    internal UiaStaWorker Worker => worker;
    internal UiaProviderRefusal LastRefusal { get { lock (gate) return lastRefusal; } }
    internal long CurrentRevision => tracker.Current;

    // Explicit caller action after a stale or replaced element; the next observation binds afresh and the revision restarts.
    internal void Rebind()
    {
        try
        {
            Unwrap(() => worker.Run(() =>
            {
                bound = null;
                boundKey = "";
                stale = false;
                return 0;
            }, options.OperationTimeout));
        }
        catch (UiaProviderException) { return; }
        tracker.Reset();
    }

    public void Dispose()
    {
        if (ownsWorker) worker.Dispose();
        tracker.Reset();
    }

    private static T Unwrap<T>(Func<T> call)
    {
        try { return call(); }
        catch (UiaWorkerJobException ex)
        {
            if (ex.InnerException is UiaProviderException inner) throw new UiaProviderException(inner.Reason, inner.OperationMayHaveRun);
            throw new UiaProviderException(UiaProviderRefusal.ReadFailed);
        }
    }

    private void Note(UiaProviderRefusal reason)
    {
        lock (gate) lastRefusal = reason;
    }

    // ---- Observation (runs on the worker) ------------------------------------------------------------------

    private static Reading Refused(UiaProviderRefusal reason) => new Reading { Refusal = reason };

    private Reading ReadOnWorker(bool probe)
    {
        if (!desktop.TryGetWindowOwner(window, out int pid)) return Refused(UiaProviderRefusal.WindowGone);
        if (pid != ownerProcessId) return Refused(UiaProviderRefusal.OwnerPidMismatch);
        if (!desktop.TryGetProcessStartTicks(pid, out long ticks) || ticks != ownerStartTicks)
            return Refused(UiaProviderRefusal.OwnerProcessChanged);
        if (stale) return Refused(UiaProviderRefusal.ElementStale);

        UiaTreeFind find;
        try { find = tree.Find(window, options.InputName, buttonNames); }
        catch (Exception) { return Refused(UiaProviderRefusal.ReadFailed); }

        var visible = new List<IUiaElement>();
        foreach (IUiaElement candidate in find.Inputs)
        {
            try { if (!candidate.IsOffscreen) visible.Add(candidate); }
            catch (Exception) { /* a vanished candidate is simply not a candidate */ }
        }

        var reading = new Reading { InputCandidates = visible.Count };
        IUiaElement element;
        if (bound == null)
        {
            if (visible.Count == 0) return Refused(UiaProviderRefusal.ElementNotFound);
            if (visible.Count > 1) return Ambiguous(reading, pid, ticks, "ambiguous-prompt");
            UiaProviderRefusal identity = TryBind(visible[0]);
            if (identity != UiaProviderRefusal.None) return Refused(identity);
            element = bound!;
        }
        else
        {
            element = bound!;
            foreach (IUiaElement other in visible)
            {
                string otherKey;
                try { otherKey = other.RuntimeKey; }
                catch (Exception) { continue; }
                if (!string.Equals(otherKey, boundKey, StringComparison.Ordinal)) return Ambiguous(reading, pid, ticks, PromptIdFor(boundKey));
            }
        }
        reading.Bound = true;
        reading.Element = element;

        var obs = new UiaComposerObservation
        {
            Origin = origin, InstanceId = instanceId, ProcessId = pid, ProcessStartTicks = ticks, Window = window,
            PromptId = PromptIdFor(boundKey), PromptUnique = true
        };
        try
        {
            if (!string.Equals(element.RuntimeKey, boundKey, StringComparison.Ordinal)) return Refused(UiaProviderRefusal.ElementChanged);
            if (element.IsOffscreen) return Refused(UiaProviderRefusal.ElementHidden);
            if (!string.Equals(element.AutomationId, boundAutomationId, StringComparison.Ordinal) ||
                !string.Equals(element.ClassName, boundClass, StringComparison.Ordinal))
                return Refused(UiaProviderRefusal.ElementChanged);
            if (!string.Equals(element.ParentAutomationId, options.HostAutomationId, StringComparison.Ordinal))
                return Refused(UiaProviderRefusal.HostMismatch);
            if (element.IsPassword) return Refused(UiaProviderRefusal.PasswordField);

            obs.Enabled = element.IsEnabled;
            obs.Focused = element.HasKeyboardFocus;
            obs.ValuePatternSupported = element.SupportsValue;
            obs.TextPatternSupported = element.SupportsText;
            obs.ReadOnly = element.SupportsValue ? element.ValueIsReadOnly : null;

            string? text = null;
            bool complete = false;
            if (element.SupportsValue)
            {
                text = element.ReadValue();
                complete = text != null;
            }
            else if (element.SupportsText)
            {
                UiaTextRead read = element.ReadText(UiaDraftHelper.MaximumDraftLength + 1);
                text = read.Text;
                complete = read.Text != null && read.Complete;
            }
            obs.Text = text;
            obs.TextComplete = complete;
            if (probe && element.SupportsValue && element.SupportsText && text != null)
            {
                UiaTextRead second = element.ReadText(UiaDraftHelper.MaximumDraftLength + 1);
                reading.ValueAndTextAgree = second.Text != null && second.Complete && string.Equals(second.Text, text, StringComparison.Ordinal);
            }
            if (element.SupportsText)
            {
                try
                {
                    UiaCaretRead caret = element.ReadCaret();
                    obs.CaretAtEnd = caret.AtEnd;
                    obs.HasSelection = caret.HasSelection;
                }
                catch (Exception) { /* unknown caret simply keeps paste/keys inadmissible */ }
            }
            obs.Revision = tracker.Observe(boundKey, text);
        }
        catch (Exception)
        {
            // Any failure on the bound element is treated as replaced: refuse until the caller rebinds explicitly.
            stale = true;
            return Refused(UiaProviderRefusal.ElementStale);
        }

        DescribeButtons(find, reading, obs);
        obs.ForegroundWindow = desktop.ForegroundWindow();
        obs.Trusted = true;
        reading.Observation = obs;
        return reading;
    }

    private Reading Ambiguous(Reading reading, int pid, long ticks, string promptId)
    {
        reading.Refusal = UiaProviderRefusal.ElementAmbiguous;
        reading.Observation = new UiaComposerObservation
        {
            Origin = origin, InstanceId = instanceId, ProcessId = pid, ProcessStartTicks = ticks, Window = window,
            PromptId = promptId, PromptUnique = false, Trusted = true, Revision = Math.Max(tracker.Current, 1),
            ForegroundWindow = desktop.ForegroundWindow()
        };
        return reading;
    }

    private UiaProviderRefusal TryBind(IUiaElement candidate)
    {
        try
        {
            string automationId = candidate.AutomationId;
            string className = candidate.ClassName;
            bool identified = string.Equals(automationId, options.InputIdentity, StringComparison.Ordinal) ||
                string.Equals(className, options.InputIdentity, StringComparison.Ordinal);
            if (!identified) return UiaProviderRefusal.ElementChanged;
            if (!string.Equals(candidate.ParentAutomationId, options.HostAutomationId, StringComparison.Ordinal))
                return UiaProviderRefusal.HostMismatch;
            string key = candidate.RuntimeKey;
            if (string.IsNullOrWhiteSpace(key) || key.Length > 200) return UiaProviderRefusal.ElementChanged;
            bound = candidate;
            boundKey = key;
            boundAutomationId = automationId;
            boundClass = className;
            return UiaProviderRefusal.None;
        }
        catch (Exception) { return UiaProviderRefusal.ElementStale; }
    }

    private static string PromptIdFor(string key) => "ask-copilot:" + key;

    // The Send button is only described. Idle needs exactly one visible Send button and no visible busy (Stop/Cancel)
    // button; anything else is an unknown chat state, which refuses.
    private void DescribeButtons(UiaTreeFind find, Reading reading, UiaComposerObservation obs)
    {
        int send = 0, busy = 0;
        bool? sendEnabled = null, sendInvokable = null;
        bool unknown = false;
        foreach (IUiaElement button in find.Buttons)
        {
            try
            {
                if (button.IsOffscreen) continue;
                string name = button.Name;
                if (string.Equals(name, options.SendButtonName, StringComparison.Ordinal))
                {
                    send++;
                    sendEnabled = button.IsEnabled;
                    sendInvokable = button.SupportsInvoke;
                }
                else if (ContainsName(options.BusyButtonNames, name)) busy++;
            }
            catch (Exception) { unknown = true; }
        }
        reading.SendButtons = send;
        reading.BusyButtons = busy;
        reading.SendEnabled = send == 1 ? sendEnabled : null;
        reading.SendInvokable = send == 1 ? sendInvokable : null;
        obs.Responding = unknown ? (bool?)null : busy > 0 ? true : send == 1 ? false : (bool?)null;
    }

    private static bool ContainsName(IReadOnlyList<string> names, string name)
    {
        foreach (string candidate in names) if (string.Equals(candidate, name, StringComparison.Ordinal)) return true;
        return false;
    }

    // ---- Observer ------------------------------------------------------------------------------------------

    private sealed class ChatObserver : IUiaComposerObserver
    {
        private readonly UiaChatProvider owner;
        internal ChatObserver(UiaChatProvider owner) => this.owner = owner;

        public UiaComposerObservation? Observe(CommitOrigin requested)
        {
            if (requested == null) throw new ArgumentNullException(nameof(requested));
            if (!owner.origin.Equals(requested))
            {
                owner.Note(UiaProviderRefusal.IdentityMismatch);
                return null;
            }
            Reading reading;
            try { reading = Unwrap(() => owner.worker.Run(() => owner.ReadOnWorker(false), owner.options.OperationTimeout)); }
            catch (UiaProviderException ex)
            {
                owner.Note(ex.Reason);
                return null;
            }
            owner.Note(reading.Refusal);
            // An ambiguous composer still yields an observation so the adapter reports PromptNotUnique, not a vague fault.
            return reading.Observation;
        }
    }

    // ---- Writer --------------------------------------------------------------------------------------------

    private sealed class ValuePatternWriter : IUiaDraftWriter, IUiaBestEffortGuardWriter
    {
        private readonly UiaChatProvider owner;
        internal ValuePatternWriter(UiaChatProvider owner) => this.owner = owner;

        public UiaMechanism Mechanism => UiaMechanism.ValuePattern;
        // Honest: there is no verified conditional operation behind SetValue.
        public bool EnforcesMutationBoundaryGuard => false;
        public bool PerformsBoundaryPreflight => true;

        public UiaWriteReceipt? Write(UiaMutationGuard guard, string baseline, string payload)
        {
            if (guard == null) throw new ArgumentNullException(nameof(guard));
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (string.IsNullOrEmpty(payload)) throw new ArgumentException("A payload is required.", nameof(payload));
            if (guard.Mechanism != UiaMechanism.ValuePattern)
            {
                owner.Note(UiaProviderRefusal.NotSupported);
                return new UiaWriteReceipt(UiaWriteStatus.Rejected);
            }
            UiaSetOutcome outcome = owner.SetGuarded(guard, baseline, baseline + payload);
            owner.Note(outcome.Reason);
            return new UiaWriteReceipt(outcome.Status);
        }
    }

    private sealed class UnsupportedWriter : IUiaDraftWriter
    {
        private readonly UiaChatProvider owner;
        internal UnsupportedWriter(UiaChatProvider owner, UiaMechanism mechanism)
        {
            this.owner = owner;
            Mechanism = mechanism;
        }

        public UiaMechanism Mechanism { get; }
        public bool EnforcesMutationBoundaryGuard => false;

        public UiaWriteReceipt? Write(UiaMutationGuard guard, string baseline, string payload)
        {
            owner.Note(UiaProviderRefusal.NotSupported);
            return new UiaWriteReceipt(UiaWriteStatus.Rejected);
        }
    }

    // One worker job: re-read everything, compare with the frozen guard, then SetValue. A refusal before SetValue has no
    // effect (Rejected); a SetValue that throws or a timeout after the job started is Uncertain (it may be partial).
    private UiaSetOutcome SetGuarded(UiaMutationGuard guard, string expectedBaseline, string newValue)
    {
        if (!origin.Equals(guard.Origin)) return new UiaSetOutcome(UiaWriteStatus.Rejected, UiaProviderRefusal.IdentityMismatch);
        return RunSet(expectedBaseline, newValue, guard.ExpectedRevision, guard);
    }

    // Opt-in smoke restore only: replaces a draft that must still equal expectedCurrent with newValue, under the same
    // preflight and the revision last observed by this provider. The adapter itself never clears or rewrites a draft.
    internal UiaSetOutcome ReplaceDraftForSmoke(string expectedCurrent, string newValue)
    {
        if (expectedCurrent == null) throw new ArgumentNullException(nameof(expectedCurrent));
        if (newValue == null) throw new ArgumentNullException(nameof(newValue));
        return RunSet(expectedCurrent, newValue, tracker.Current, null);
    }

    private UiaSetOutcome RunSet(string expectedBaseline, string newValue, long expectedRevision, UiaMutationGuard? guard)
    {
        try
        {
            return Unwrap(() => worker.Run(() => SetOnWorker(expectedBaseline, newValue, expectedRevision, guard), options.OperationTimeout));
        }
        catch (UiaProviderException ex)
        {
            // A queued-but-never-run job cannot mutate; one that had started may still complete on the hung thread.
            if (ex.Reason == UiaProviderRefusal.WorkerTimeout && ex.OperationMayHaveRun)
                return new UiaSetOutcome(UiaWriteStatus.Uncertain, UiaProviderRefusal.WorkerTimeout);
            if (ex.Reason == UiaProviderRefusal.ReadFailed) return new UiaSetOutcome(UiaWriteStatus.Uncertain, ex.Reason);
            return new UiaSetOutcome(UiaWriteStatus.Rejected, ex.Reason);
        }
    }

    private UiaSetOutcome SetOnWorker(string expectedBaseline, string newValue, long expectedRevision, UiaMutationGuard? guard)
    {
        Reading reading;
        try { reading = ReadOnWorker(false); }
        catch (Exception) { return new UiaSetOutcome(UiaWriteStatus.Rejected, UiaProviderRefusal.ReadFailed); }
        UiaComposerObservation? obs = reading.Observation;
        if (obs == null || reading.Element == null) return new UiaSetOutcome(UiaWriteStatus.Rejected, reading.Refusal);
        UiaProviderRefusal refusal = Preflight(obs, expectedBaseline, expectedRevision, guard);
        if (refusal != UiaProviderRefusal.None) return new UiaSetOutcome(UiaWriteStatus.Rejected, refusal);
        try { reading.Element.SetValue(newValue); }
        catch (Exception) { return new UiaSetOutcome(UiaWriteStatus.Uncertain, UiaProviderRefusal.WriteFailed); }
        return new UiaSetOutcome(UiaWriteStatus.Attempted, UiaProviderRefusal.None);
    }

    private UiaProviderRefusal Preflight(UiaComposerObservation obs, string expectedBaseline, long expectedRevision, UiaMutationGuard? guard)
    {
        if (guard != null)
        {
            if (guard.InstanceId != obs.InstanceId || guard.ProcessId != obs.ProcessId ||
                guard.ProcessStartTicks != obs.ProcessStartTicks || guard.Window != obs.Window ||
                !string.Equals(guard.PromptId, obs.PromptId, StringComparison.Ordinal))
                return UiaProviderRefusal.IdentityMismatch;
        }
        if (obs.PromptUnique != true) return UiaProviderRefusal.ElementAmbiguous;
        if (obs.Trusted != true) return UiaProviderRefusal.IdentityMismatch;
        if (obs.Responding == null) return UiaProviderRefusal.ChatStateUnknown;
        if (obs.Responding == true) return UiaProviderRefusal.ChatBusy;
        if (obs.Enabled != true) return UiaProviderRefusal.NotEnabled;
        if (!obs.ValuePatternSupported || obs.ReadOnly != false) return UiaProviderRefusal.ReadOnly;
        if (obs.ForegroundWindow != obs.Window) return UiaProviderRefusal.ForegroundChanged;
        if (obs.Focused != true) return UiaProviderRefusal.NotFocused;
        if (obs.Text == null) return UiaProviderRefusal.ReadFailed;
        if (!obs.TextComplete) return UiaProviderRefusal.TextIncomplete;
        if (obs.Revision != expectedRevision) return UiaProviderRefusal.RevisionChanged;
        if (!string.Equals(obs.Text, expectedBaseline, StringComparison.Ordinal)) return UiaProviderRefusal.BaselineChanged;
        return UiaProviderRefusal.None;
    }

    // ---- Capability probe ------------------------------------------------------------------------------------

    // Read-only: one observation plus a second text-pattern read to compare with the value. Never writes or invokes.
    internal UiaCapabilityVerdict Probe()
    {
        var verdict = new UiaCapabilityVerdict();
        Reading reading;
        try { reading = Unwrap(() => worker.Run(() => ReadOnWorker(true), options.OperationTimeout)); }
        catch (UiaProviderException ex)
        {
            Note(ex.Reason);
            verdict.Refusal = ex.Reason;
            verdict.Kind = UiaCapabilityKind.Unavailable;
            return verdict;
        }
        Note(reading.Refusal);
        verdict.Refusal = reading.Refusal;
        verdict.InputCandidates = reading.InputCandidates;
        verdict.Bound = reading.Bound;
        verdict.SendButtons = reading.SendButtons;
        verdict.SendEnabled = reading.SendEnabled;
        verdict.SendInvokable = reading.SendInvokable;
        verdict.BusyButtons = reading.BusyButtons;
        verdict.ValueAndTextAgree = reading.ValueAndTextAgree;
        UiaComposerObservation? obs = reading.Observation;
        if (obs == null)
        {
            verdict.Kind = UiaCapabilityKind.Unavailable;
            return verdict;
        }
        verdict.ValuePatternSupported = obs.ValuePatternSupported;
        verdict.TextPatternSupported = obs.TextPatternSupported;
        verdict.ValueReadOnly = obs.ReadOnly;
        verdict.Enabled = obs.Enabled;
        verdict.Focused = obs.Focused;
        verdict.Foreground = obs.ForegroundWindow == obs.Window;
        verdict.Responding = obs.Responding;
        verdict.DraftLength = obs.Text == null ? -1 : obs.Text.Length;
        bool writable = reading.Refusal == UiaProviderRefusal.None && obs.ValuePatternSupported && obs.ReadOnly == false &&
            obs.Enabled == true && obs.Text != null && obs.TextComplete && obs.Responding == false;
        verdict.Kind = writable ? UiaCapabilityKind.BestEffortValuePattern
            : obs.Text != null ? UiaCapabilityKind.ObserveOnly : UiaCapabilityKind.Unavailable;
        return verdict;
    }
}
