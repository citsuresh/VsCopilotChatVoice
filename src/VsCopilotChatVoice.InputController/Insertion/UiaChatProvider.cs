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
// The TextPatternClipboard mechanism (focus-then-paste, for the real input that exposes TextPattern only) exists only when the
// caller supplies UiaPasteServices at Attach; it is likewise best-effort and non-atomic, never pastes into a non-empty draft,
// restores the clipboard only after the paste was read back (unless persistent recovery is requested) and can send only the
// chords Ctrl+V, Ctrl+A and Delete. Without those services, and always for typed synthetic keys, the writer refuses NotSupported.
// No Send invoker exists.
//
// Every UI Automation call runs on one STA worker under a bounded wait. A stale element, a changed identity, a second
// candidate input or any timeout refuses; the provider never silently reacquires a different element (Rebind is an
// explicit caller action). Reports, reasons and exceptions never contain draft or transcript text.

internal sealed class UiaProviderOptions
{
    internal UiaProviderOptions(TimeSpan? operationTimeout = null, string inputName = "Ask Copilot",
        string inputIdentity = "WpfTextView", string hostAutomationId = "WpfTextViewHost", string sendButtonName = "Send",
        IReadOnlyList<string>? busyButtonNames = null, bool allowBusyDraft = false, bool allowNonEmptyDraft = false,
        bool inspectChatButtons = true)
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
        AllowBusyDraft = allowBusyDraft;
        AllowNonEmptyDraft = allowNonEmptyDraft;
        InspectChatButtons = inspectChatButtons;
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
    // Off by default: a responding (or unknown-state) chat refuses every write. On, only draft writes proceed while responding.
    internal bool AllowBusyDraft { get; }
    // Off by default: paste is admitted only for an empty draft. On, the paste may APPEND to existing text, but only with the caret
    // at the very end and nothing selected, and the result must equal the old draft plus the payload exactly.
    internal bool AllowNonEmptyDraft { get; }
    internal bool InspectChatButtons { get; }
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

internal enum UiaCapabilityKind { Unavailable, ObserveOnly, BestEffortValuePattern, BestEffortClipboardPaste }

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
    // Whether the text pattern itself said the document is read-only (null/false = the control did not say, so writability is unproven).
    internal bool TextReadOnlyKnown { get; set; }
    internal bool? TextReadOnly { get; set; }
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
    // Supported = paste services exist, the input exposes TextPattern and its current state would admit a paste; Unavailable =
    // services exist but the current state does not (or nothing was observed); NotSupported = no services or no TextPattern.
    internal string ClipboardPaste { get; set; } = "NotSupported";
    // Constants of this slice: stated so no consumer can infer more than exists.
    internal string SyntheticKeys => "NotSupported";
    internal bool AtomicNoOverwrite => false;
    internal bool SendInvoked => false;
}

// Content-free account of the most recent paste: stages, flags and a refusal name only, never clipboard or draft text.
internal sealed class UiaPasteReport
{
    internal static UiaPasteReport None { get; } = new UiaPasteReport();

    internal string Stage { get; set; } = "None";
    internal UiaProviderRefusal Refusal { get; set; }
    internal bool ClipboardSaved { get; set; }
    // The text was typed because the clipboard could not be saved; the clipboard itself was never touched.
    internal bool TypedFallback { get; set; }
    // Content-free timing of the typed fallback: how many characters, how long sending them took, and how long the draft was then polled
    // until it showed the full text.
    internal int TypedCharacters { get; set; }
    internal long TypeMilliseconds { get; set; }
    internal long VerifyMilliseconds { get; set; }
    internal int VerifyReads { get; set; }
    // True once a clipboard write was attempted (it may have changed the clipboard even when it reported failure).
    internal bool ClipboardChanged { get; set; }
    internal bool KeysSent { get; set; }
    internal bool KeysUncertain { get; set; }
    // null = the paste was never issued; true = the draft read back exactly; false = it did not (within the bounded polls).
    internal bool? DraftVerified { get; set; }
    // null = the clipboard was never changed or the outcome is unknown; false = left as is (recovery copy or restore failure).
    internal bool? ClipboardRestored { get; set; }
    // True when text this provider placed on the clipboard may still be there.
    internal bool LeftForRecovery { get; set; }
}

internal sealed class UiaPasteOutcome
{
    internal UiaPasteOutcome(UiaWriteStatus status, UiaProviderRefusal reason, bool? clipboardRestored)
    {
        Status = status;
        Reason = reason;
        ClipboardRestored = clipboardRestored;
    }

    internal UiaWriteStatus Status { get; }
    internal UiaProviderRefusal Reason { get; }
    internal bool? ClipboardRestored { get; }
}

// Result of the smoke-only marker clean-up. Cleared is true only after the draft read back empty.
internal sealed class UiaClearOutcome
{
    internal UiaClearOutcome(UiaWriteStatus status, UiaProviderRefusal reason, bool cleared, bool selectAllSent = false, bool deleteSent = false)
    {
        Status = status;
        Reason = reason;
        Cleared = cleared;
        SelectAllSent = selectAllSent;
        DeleteSent = deleteSent;
    }

    internal UiaWriteStatus Status { get; }
    internal UiaProviderRefusal Reason { get; }
    internal bool Cleared { get; }
    // A select-all without a later delete leaves a selection behind; it is reported, never hidden.
    internal bool SelectAllSent { get; }
    internal bool DeleteSent { get; }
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
        // The single visible Send button when exactly one exists; never a Stop, Cancel or Steer button.
        internal IUiaElement? SendElement;
        internal int BusyButtons;
        internal bool? ValueAndTextAgree;
        internal bool TextReadOnlyKnown;
        internal bool? TextReadOnly;
    }

    private readonly IUiaDesktop desktop;
    private readonly IUiaTree tree;
    private readonly UiaStaWorker worker;
    private readonly bool ownsWorker;
    private readonly UiaProviderOptions options;
    private readonly UiaPasteServices? paste;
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
    private UiaPasteReport lastPaste = UiaPasteReport.None;
    private bool disposed;

    private UiaChatProvider(IUiaDesktop desktop, IUiaTree tree, UiaStaWorker worker, bool ownsWorker, UiaProviderOptions options,
        IntPtr window, int ownerProcessId, long ownerStartTicks, CommitOrigin origin, UiaPasteServices? paste)
    {
        this.paste = paste;
        this.desktop = desktop;
        this.tree = tree;
        this.worker = worker;
        this.ownsWorker = ownsWorker;
        this.options = options;
        this.window = window;
        this.ownerProcessId = ownerProcessId;
        this.ownerStartTicks = ownerStartTicks;
        this.origin = origin;
        if (options.InspectChatButtons)
        {
            var names = new List<string> { options.SendButtonName };
            names.AddRange(options.BusyButtonNames);
            buttonNames = names;
        }
        else buttonNames = Array.Empty<string>();
        using (var md5 = MD5.Create())
        {
            byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("vcv-uia-instance:" + ownerProcessId + ":" + ownerStartTicks));
            instanceId = new Guid(hash);
        }
        Observer = new ChatObserver(this);
        ValueWriter = new ValuePatternWriter(this);
        Writers = new IUiaDraftWriter[]
        {
            ValueWriter, paste == null ? (IUiaDraftWriter)new UnsupportedWriter(this, UiaMechanism.TextPatternClipboard) : new ClipboardPasteWriter(this),
            new UnsupportedWriter(this, UiaMechanism.SyntheticKeys)
        };
    }

    // Attaches to one window by explicit handle and verifies, on the STA worker, that it is a live window owned by the
    // expected process. Reads no element. Throws UiaProviderException with a content-free reason.
    internal static UiaChatProvider Attach(IUiaDesktop desktop, IUiaTree tree, IntPtr window, int ownerProcessId,
        CommitOrigin origin, UiaProviderOptions? options = null, UiaStaWorker? worker = null, UiaPasteServices? paste = null)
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
            return new UiaChatProvider(desktop, tree, effectiveWorker, owns, effective, window, ownerProcessId, ticks, origin, paste);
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
    // ValuePattern first, then clipboard paste (a real best-effort writer only with paste services, else NotSupported), then synthetic keys (always NotSupported).
    internal IReadOnlyList<IUiaDraftWriter> Writers { get; }
    internal CommitOrigin Origin => origin;
    internal IntPtr Window => window;
    internal int OwnerProcessId => ownerProcessId;
    internal Guid InstanceId => instanceId;
    internal UiaStaWorker Worker => worker;
    internal UiaProviderRefusal LastRefusal { get { lock (gate) return lastRefusal; } }
    internal long CurrentRevision => tracker.Current;
    internal Func<bool>? MutationAdmission { get; set; }

    internal UiaProviderRefusal FocusIdentifiedInput(IUiaInputFocuser focuser, ExternalDraftBinding expected,
        System.Threading.CancellationToken cancellation)
    {
        if (focuser == null) throw new ArgumentNullException(nameof(focuser));
        try
        {
            return Unwrap(() => worker.Run(() =>
            {
                cancellation.ThrowIfCancellationRequested();
                Reading reading = ReadOnWorker(false);
                UiaComposerObservation? obs = reading.Observation;
                if (reading.Refusal != UiaProviderRefusal.None) return reading.Refusal;
                if (obs == null || reading.Element == null || expected.InstanceId != obs.InstanceId ||
                    !expected.Origin.Equals(obs.Origin) || expected.Window != obs.Window || expected.PromptId != obs.PromptId)
                    return UiaProviderRefusal.IdentityMismatch;
                if (obs.Revision != expected.Revision) return UiaProviderRefusal.RevisionChanged;
                if (!obs.TextComplete || obs.Text == null) return UiaProviderRefusal.TextIncomplete;
                if (obs.Text.Length != 0 && !options.AllowNonEmptyDraft) return UiaProviderRefusal.DraftNotEmpty;
                if (obs.Trusted != true || (obs.Responding != false && !options.AllowBusyDraft)) return UiaProviderRefusal.ChatBusy;
                return focuser.Focus(reading.Element, boundKey, window, ownerProcessId, ownerStartTicks, cancellation);
            }, options.OperationTimeout));
        }
        catch (UiaProviderException error) { Note(error.Reason); return error.Reason; }
    }

    // Presses the Send button once. Everything is re-verified in the SAME STA operation, immediately before the press: the exact
    // origin identity, a trusted unique composer, an IDLE chat (the busy allowance never applies here), foreground and keyboard
    // focus, the verified post-insertion revision, a non-empty complete draft, and exactly one enabled invokable Send button with
    // no visible Stop/Cancel button. A failure before the press is Rejected and names its (content-free) reason through the
    // provider's last refusal, which the coordinator logs; a fault or timeout after the press began is Uncertain.
    // Deliberately NOT gated by MutationAdmission: the controller's admission is single-use (the paste claims it), and the send
    // belongs to the same already-admitted transaction. Cancellation is checked by the helper (its request token) instead.
    internal SendStatus InvokeSend(UiaMutationGuard guard)
    {
        if (guard == null) throw new ArgumentNullException(nameof(guard));
        bool pressed = false;
        Note(UiaProviderRefusal.None);
        SendStatus Rejected(UiaProviderRefusal reason) { Note(reason); return SendStatus.Rejected; }
        try
        {
            return Unwrap(() => worker.Run(() =>
            {
                Reading reading = ReadOnWorker(false);
                UiaComposerObservation? obs = reading.Observation;
                if (reading.Refusal != UiaProviderRefusal.None || obs == null)
                    return Rejected(reading.Refusal != UiaProviderRefusal.None ? reading.Refusal : UiaProviderRefusal.ReadFailed);
                if (guard.InstanceId != obs.InstanceId || guard.ProcessId != obs.ProcessId || guard.ProcessStartTicks != obs.ProcessStartTicks ||
                    guard.Window != obs.Window || !string.Equals(guard.PromptId, obs.PromptId, StringComparison.Ordinal))
                    return Rejected(UiaProviderRefusal.IdentityMismatch);
                if (obs.PromptUnique != true) return Rejected(UiaProviderRefusal.ElementAmbiguous);
                if (obs.Trusted != true) return Rejected(UiaProviderRefusal.IdentityMismatch);
                if (obs.Responding == null) return Rejected(UiaProviderRefusal.ChatStateUnknown);
                if (obs.Responding == true) return Rejected(UiaProviderRefusal.ChatBusy);
                if (obs.Enabled != true) return Rejected(UiaProviderRefusal.NotEnabled);
                if (obs.ReadOnly != false) return Rejected(UiaProviderRefusal.ReadOnly);
                if (obs.ForegroundWindow != obs.Window) return Rejected(UiaProviderRefusal.ForegroundChanged);
                if (obs.Focused != true) return Rejected(UiaProviderRefusal.NotFocused);
                if (obs.Revision != guard.ExpectedRevision)
                {
                    // Content-free numbers only, so a rejected send (seen after the typing fallback) can be explained from the log.
                    RecordSend("observed=" + obs.Revision + ",expected=" + guard.ExpectedRevision + ",tracker=" + tracker.Current + ",textLength=" + (obs.Text?.Length ?? -1));
                    return Rejected(UiaProviderRefusal.RevisionChanged);
                }
                if (obs.Text == null || !obs.TextComplete || obs.Text.Length == 0) return Rejected(UiaProviderRefusal.TextIncomplete);
                if (reading.SendButtons != 1 || reading.SendEnabled != true || reading.SendInvokable != true || reading.BusyButtons != 0)
                    return Rejected(UiaProviderRefusal.SendButtonUnavailable);
                if (!(reading.SendElement is IUiaSendButton button)) return Rejected(UiaProviderRefusal.SendButtonUnavailable);
                pressed = true;
                try { button.Invoke(); return SendStatus.Accepted; }
                catch (Exception) { return SendStatus.Uncertain; }
            }, options.OperationTimeout));
        }
        catch (UiaProviderException error) { Note(error.Reason); return pressed ? SendStatus.Uncertain : SendStatus.Rejected; }
    }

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
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }
        try
        {
            if (paste?.PasteClipboard is IDisposable disposable)
                Unwrap(() => worker.Run(() => { disposable.Dispose(); return 0; }, options.OperationTimeout));
        }
        finally
        {
            if (ownsWorker) worker.Dispose();
            tracker.Reset();
        }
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

    // Content-free caret/selection state of the last end-of-draft check (booleans only, never text), so a refusal can be attributed.
    private string lastCaretDetail = "";
    private void RecordCaret(string detail) { lock (gate) lastCaretDetail = detail; }
    internal string LastCaretDetail { get { lock (gate) return lastCaretDetail; } }
    private string lastSendDetail = "";
    private void RecordSend(string detail) { lock (gate) lastSendDetail = detail; }
    internal string LastSendDetail { get { lock (gate) return lastSendDetail; } }

    // ---- Observation (runs on the worker) ------------------------------------------------------------------

    private static Reading Refused(UiaProviderRefusal reason) => new Reading { Refusal = reason };

    private Reading ReadOnWorker(bool probe, bool skipSearch = false)
    {
        if (!desktop.TryGetWindowOwner(window, out int pid)) return Refused(UiaProviderRefusal.WindowGone);
        if (pid != ownerProcessId) return Refused(UiaProviderRefusal.OwnerPidMismatch);
        if (!desktop.TryGetProcessStartTicks(pid, out long ticks) || ticks != ownerStartTicks)
            return Refused(UiaProviderRefusal.OwnerProcessChanged);
        if (stale) return Refused(UiaProviderRefusal.ElementStale);

        readCheckpoint[0] = Environment.TickCount;
        // skipSearch (only the read-back right after a write, only once bound): the bound element is read directly, with all its identity checks,
        // but the window is not searched again, so a second input and the button state are not re-examined; the chat state of the last full read is kept.
        bool searched = !(skipSearch && bound != null);
        UiaTreeFind find = null!;
        if (searched)
        {
            // Once the prompt box is bound, re-reads search only its chat panel when the tree supports it; binding always uses a full search.
            try { find = bound != null && tree is IUiaScopedTree scopedTree ? scopedTree.FindScoped(window, options.InputName, buttonNames) : tree.Find(window, options.InputName, buttonNames); }
            catch (Exception) { return Refused(UiaProviderRefusal.ReadFailed); }
        }

        var visible = new List<IUiaElement>();
        if (searched) foreach (IUiaElement candidate in find.Inputs)
        {
            try { if (!candidate.IsOffscreen) visible.Add(candidate); }
            catch (Exception) { /* a vanished candidate is simply not a candidate */ }
        }

        readCheckpoint[1] = Environment.TickCount;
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
            if (element.SupportsValue) obs.ReadOnly = element.ValueIsReadOnly;
            else if (element.SupportsText)
            {
                // A TextPattern-only input (the real chat input) has no ValuePattern read-only flag. Use the document's
                // read-only attribute when it says; when the control stays silent writability is unproven and reported as such,
                // and any paste is still only accepted after an exact read-back.
                bool? textReadOnly = element.TextIsReadOnly;
                reading.TextReadOnlyKnown = textReadOnly != null;
                reading.TextReadOnly = textReadOnly;
                obs.ReadOnly = textReadOnly ?? false;
            }
            else obs.ReadOnly = null;

            readCheckpoint[2] = Environment.TickCount;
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
            readCheckpoint[3] = Environment.TickCount;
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

        readCheckpoint[4] = Environment.TickCount;
        if (searched && options.InspectChatButtons)
        {
            DescribeButtons(find, reading, obs);
            lastResponding = obs.Responding;
        }
        else obs.Responding = options.InspectChatButtons ? lastResponding : null;
        obs.ForegroundWindow = desktop.ForegroundWindow();
        readCheckpoint[5] = Environment.TickCount;
        obs.Trusted = true;
        reading.Observation = obs;
        return reading;
    }

    // Content-free milliseconds of the last full read, split into: search for the input and buttons, the input's properties, reading its text,
    // caret and revision, and describing the buttons. Only for the diagnostic log.
    private readonly int[] readCheckpoint = new int[6];
    private bool? lastResponding;
    internal string LastReadTiming =>
        "readMs[find=" + unchecked(readCheckpoint[1] - readCheckpoint[0]) + " props=" + unchecked(readCheckpoint[2] - readCheckpoint[1]) +
        " text=" + unchecked(readCheckpoint[3] - readCheckpoint[2]) + " caret=" + unchecked(readCheckpoint[4] - readCheckpoint[3]) +
        " buttons=" + unchecked(readCheckpoint[5] - readCheckpoint[4]) + "]";

    // A lighter read for polling the draft right after text was typed: no search of the window, no properties, caret or buttons; only the
    // bound input's identity and its text. The bound element was fully verified immediately before the keys went out, and the full read-back
    // that follows re-verifies everything; this only waits for the typed text to appear. Null when the text cannot be read.
    private (string? Text, bool Complete)? ReadBoundTextLight()
    {
        if (bound == null || stale) return null;
        try
        {
            if (!desktop.TryGetWindowOwner(window, out int pid) || pid != ownerProcessId) return null;
            IUiaElement element = bound;
            if (!string.Equals(element.RuntimeKey, boundKey, StringComparison.Ordinal)) return null;
            if (element.SupportsValue) { string? value = element.ReadValue(); return (value, value != null); }
            if (!element.SupportsText) return null;
            UiaTextRead read = element.ReadText(UiaDraftHelper.MaximumDraftLength + 1);
            return (read.Text, read.Text != null && read.Complete);
        }
        catch (Exception) { return null; }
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
        IUiaElement? sendElement = null;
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
                    sendElement = button;
                }
                else if (ContainsName(options.BusyButtonNames, name)) busy++;
            }
            catch (Exception) { unknown = true; }
        }
        reading.SendButtons = send;
        reading.BusyButtons = busy;
        reading.SendEnabled = send == 1 ? sendEnabled : null;
        reading.SendInvokable = send == 1 ? sendInvokable : null;
        reading.SendElement = send == 1 ? sendElement : null;
        obs.Responding = unknown ? (bool?)null : busy > 0 ? true : send == 1 ? false : (bool?)null;
    }

    private static bool ContainsName(IReadOnlyList<string> names, string name)
    {
        foreach (string candidate in names) if (string.Equals(candidate, name, StringComparison.Ordinal)) return true;
        return false;
    }

    // ---- Observer ------------------------------------------------------------------------------------------

    private sealed class ChatObserver : IUiaComposerObserver, IUiaWriteVerificationObserver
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

        public UiaComposerObservation? ObserveAfterWrite(CommitOrigin requested)
        {
            if (requested == null) throw new ArgumentNullException(nameof(requested));
            if (!owner.origin.Equals(requested))
            {
                owner.Note(UiaProviderRefusal.IdentityMismatch);
                return null;
            }
            Reading reading;
            try { reading = Unwrap(() => owner.worker.Run(() => owner.ReadOnWorker(false, true), owner.options.OperationTimeout)); }
            catch (UiaProviderException ex)
            {
                owner.Note(ex.Reason);
                return null;
            }
            owner.Note(reading.Refusal);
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
        UiaProviderRefusal refusal = Preflight(obs, expectedBaseline, expectedRevision, guard, UiaMechanism.ValuePattern);
        if (refusal != UiaProviderRefusal.None) return new UiaSetOutcome(UiaWriteStatus.Rejected, refusal);
        if (MutationAdmission?.Invoke() == false) return new UiaSetOutcome(UiaWriteStatus.Rejected, UiaProviderRefusal.Cancelled);
        try { reading.Element.SetValue(newValue); }
        catch (Exception) { return new UiaSetOutcome(UiaWriteStatus.Uncertain, UiaProviderRefusal.WriteFailed); }
        return new UiaSetOutcome(UiaWriteStatus.Attempted, UiaProviderRefusal.None);
    }

    private UiaProviderRefusal Preflight(UiaComposerObservation obs, string expectedBaseline, long expectedRevision, UiaMutationGuard? guard,
        UiaMechanism mechanism)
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
        if (!options.AllowBusyDraft)
        {
            if (obs.Responding == null) return UiaProviderRefusal.ChatStateUnknown;
            if (obs.Responding == true) return UiaProviderRefusal.ChatBusy;
        }
        if (obs.Enabled != true) return UiaProviderRefusal.NotEnabled;
        if (mechanism == UiaMechanism.ValuePattern)
        {
            if (!obs.ValuePatternSupported || obs.ReadOnly != false) return UiaProviderRefusal.ReadOnly;
        }
        else
        {
            if (!obs.TextPatternSupported) return UiaProviderRefusal.NoReadablePattern;
            if (obs.ReadOnly != false) return UiaProviderRefusal.ReadOnly;
        }
        if (obs.ForegroundWindow != obs.Window) return UiaProviderRefusal.ForegroundChanged;
        if (obs.Focused != true) return UiaProviderRefusal.NotFocused;
        if (obs.Text == null) return UiaProviderRefusal.ReadFailed;
        if (!obs.TextComplete) return UiaProviderRefusal.TextIncomplete;
        if (obs.Revision != expectedRevision) return UiaProviderRefusal.RevisionChanged;
        if (!string.Equals(obs.Text, expectedBaseline, StringComparison.Ordinal)) return UiaProviderRefusal.BaselineChanged;
        return UiaProviderRefusal.None;
    }

    // ---- Clipboard paste (best-effort, non-atomic) ---------------------------------------------------------------

    internal UiaPasteReport LastPaste { get { lock (gate) return lastPaste; } }

    private void StorePaste(UiaPasteReport report)
    {
        lock (gate) lastPaste = report;
    }

    private sealed class ClipboardPasteWriter : IUiaDraftWriter, IUiaBestEffortGuardWriter
    {
        private readonly UiaChatProvider owner;
        internal ClipboardPasteWriter(UiaChatProvider owner) => this.owner = owner;

        public UiaMechanism Mechanism => UiaMechanism.TextPatternClipboard;
        // Honest: focus-then-paste has no conditional operation; the same-job preflight narrows the race but cannot close it.
        public bool EnforcesMutationBoundaryGuard => false;
        public bool PerformsBoundaryPreflight => true;

        public UiaWriteReceipt? Write(UiaMutationGuard guard, string baseline, string payload)
        {
            if (guard == null) throw new ArgumentNullException(nameof(guard));
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (string.IsNullOrEmpty(payload)) throw new ArgumentException("A payload is required.", nameof(payload));
            if (guard.Mechanism != UiaMechanism.TextPatternClipboard)
            {
                owner.Note(UiaProviderRefusal.NotSupported);
                return new UiaWriteReceipt(UiaWriteStatus.Rejected);
            }
            // Paste is admitted only for an empty draft unless the caller opted in to appending (caret-at-end and exact-result guards).
            if (baseline.Length != 0 && !owner.options.AllowNonEmptyDraft)
            {
                owner.Note(UiaProviderRefusal.DraftNotEmpty);
                return new UiaWriteReceipt(UiaWriteStatus.Rejected);
            }
            if (payload.IndexOf('\0') >= 0 || payload.Length > ExternalDraftRequest.MaximumTextLength)
            {
                owner.Note(UiaProviderRefusal.PayloadInvalid);
                return new UiaWriteReceipt(UiaWriteStatus.Rejected);
            }
            UiaPasteOutcome outcome = owner.PasteGuarded(guard, baseline, payload);
            owner.Note(outcome.Reason);
            return new UiaWriteReceipt(outcome.Status, outcome.ClipboardRestored);
        }
    }

    private UiaPasteOutcome PasteGuarded(UiaMutationGuard guard, string baseline, string payload)
    {
        UiaPasteServices? services = paste;
        if (services == null) return new UiaPasteOutcome(UiaWriteStatus.Rejected, UiaProviderRefusal.NotSupported, null);
        if (!origin.Equals(guard.Origin)) return new UiaPasteOutcome(UiaWriteStatus.Rejected, UiaProviderRefusal.IdentityMismatch, null);
        try
        {
            return Unwrap(() => worker.Run(() => PasteOnWorker(services, baseline, payload, guard.ExpectedRevision, guard), options.OperationTimeout));
        }
        catch (UiaProviderException ex)
        {
            // A queued-but-never-run job cannot touch anything; one that had started may still finish on the hung thread.
            if ((ex.Reason == UiaProviderRefusal.WorkerTimeout && ex.OperationMayHaveRun) || ex.Reason == UiaProviderRefusal.ReadFailed)
            {
                StorePaste(new UiaPasteReport { Stage = "Timeout", Refusal = ex.Reason, LeftForRecovery = true });
                return new UiaPasteOutcome(UiaWriteStatus.Uncertain, ex.Reason, null);
            }
            return new UiaPasteOutcome(UiaWriteStatus.Rejected, ex.Reason, null);
        }
    }

    private UiaPasteOutcome PasteOnWorker(UiaPasteServices services, string baseline, string payload, long expectedRevision, UiaMutationGuard guard)
    {
        var report = new UiaPasteReport();
        try { return PasteCore(services, baseline, payload, expectedRevision, guard, report); }
        catch (Exception)
        {
            // Anything unexpected after a clipboard or key effect is uncertain, never a no-effect refusal.
            report.Stage = "Fault";
            report.Refusal = UiaProviderRefusal.WriteFailed;
            report.LeftForRecovery = report.ClipboardChanged;
            return new UiaPasteOutcome(UiaWriteStatus.Uncertain, UiaProviderRefusal.WriteFailed, null);
        }
        finally { StorePaste(report); }
    }

    private UiaPasteOutcome PasteCore(UiaPasteServices s, string baseline, string payload, long expectedRevision, UiaMutationGuard guard, UiaPasteReport report)
    {
        // For an existing draft the caret must be at the very end with nothing selected, or Ctrl+V would land mid-text.
        bool appending = baseline.Length != 0;
        report.Stage = "Preflight";
        UiaProviderRefusal refusal = PastePreflight(baseline, expectedRevision, guard, false);
        if (refusal != UiaProviderRefusal.None) return PasteRejected(report, refusal, null);
        if (appending)
        {
            report.Stage = "CaretCheck";
            refusal = PastePreflight(baseline, expectedRevision, guard, true);
            if (refusal == UiaProviderRefusal.CaretNotAtEnd)
            {
                // The caret is somewhere else, text is selected, or the editor will not say. Dictation means "append", so move the
                // caret to the end: Ctrl+End changes no text and clears a selection. The end-of-text requirement is then verified
                // again, and anything still not at the end is refused exactly as before (nothing was pasted, the clipboard is untouched).
                report.Stage = "CaretToEnd";
                UiaKeySendResult moved;
                try { moved = s.Keys.Send(UiaKeyChord.CaretToEnd, window); }
                catch (Exception) { moved = UiaKeySendResult.Uncertain; }
                if (moved == UiaKeySendResult.NotSent) return PasteRejected(report, UiaProviderRefusal.CaretNotAtEnd, null);
                for (int attempt = 0; attempt < s.VerifyAttempts; attempt++)
                {
                    if (attempt > 0) s.Sleep(s.VerifyInterval);
                    refusal = PastePreflight(baseline, expectedRevision, guard, true);
                    if (refusal != UiaProviderRefusal.CaretNotAtEnd) break;
                }
            }
            if (refusal != UiaProviderRefusal.None) return PasteRejected(report, refusal, null);
        }

        // Refuse before touching anything when the clipboard cannot be faithfully put back.
        report.Stage = "ClipboardSave";
        UiaClipboardSave save;
        try { save = s.PasteClipboard.Save(); }
        catch (Exception) { return PasteRejected(report, UiaProviderRefusal.ClipboardFailed, null); }
        if (save == null || save.Status == UiaClipboardSaveStatus.Failed || save.Snapshot == null && save.Status == UiaClipboardSaveStatus.Saved)
            return PasteRejected(report, UiaProviderRefusal.ClipboardFailed, null);
        // A clipboard that cannot be saved (or is held by another program) is never touched. If a typer is available the text is typed
        // into the composer instead; otherwise nothing happens and the transcript goes to recovery as before.
        if (save.Status == UiaClipboardSaveStatus.UnsupportedFormats || save.Status == UiaClipboardSaveStatus.Busy)
        {
            UiaProviderRefusal blocked = save.Status == UiaClipboardSaveStatus.Busy ? UiaProviderRefusal.ClipboardBusy : UiaProviderRefusal.ClipboardUnsupportedFormats;
            return s.Typer == null ? PasteRejected(report, blocked, null) : TypeInstead(s, s.Typer, baseline, payload, expectedRevision, guard, report, appending, blocked);
        }
        if (save.Status != UiaClipboardSaveStatus.Saved || save.Snapshot == null) return PasteRejected(report, UiaProviderRefusal.ClipboardFailed, null);
        UiaClipboardSnapshot snapshot = save.Snapshot;
        report.ClipboardSaved = true;
        if (MutationAdmission?.Invoke() == false) return PasteRejected(report, UiaProviderRefusal.Cancelled, null);

        report.Stage = "ClipboardSet";
        report.ClipboardChanged = true;
        bool set;
        try { set = s.PasteClipboard.TrySetText(payload); }
        catch (Exception) { set = false; }
        if (!set) return PasteRejected(report, UiaProviderRefusal.ClipboardFailed, TryRestore(s, snapshot));

        // Focus or the draft can change while the clipboard was being prepared: check again immediately before the keys.
        report.Stage = "Recheck";
        refusal = PastePreflight(baseline, expectedRevision, guard, appending);
        if (refusal != UiaProviderRefusal.None) return PasteRejected(report, refusal, TryRestore(s, snapshot));

        report.Stage = "Keys";
        UiaKeySendResult sent;
        try { sent = s.Keys.Send(UiaKeyChord.Paste, window); }
        catch (Exception) { sent = UiaKeySendResult.Uncertain; }
        if (sent == UiaKeySendResult.NotSent) return PasteRejected(report, UiaProviderRefusal.KeySendFailed, TryRestore(s, snapshot));
        report.KeysSent = sent == UiaKeySendResult.Sent;
        report.KeysUncertain = sent != UiaKeySendResult.Sent;

        // The previous clipboard may only come back after the paste was consumed, which the draft read-back proves.
        report.Stage = "Verify";
        bool verified = VerifyDraft(s, baseline + payload, baseline);
        report.DraftVerified = verified;
        if (!verified)
        {
            report.ClipboardRestored = false;
            report.LeftForRecovery = true;
            report.Refusal = report.KeysUncertain ? UiaProviderRefusal.KeySendFailed : UiaProviderRefusal.None;
            return new UiaPasteOutcome(report.KeysUncertain ? UiaWriteStatus.Uncertain : UiaWriteStatus.Attempted, report.Refusal, false);
        }
        bool restored = false;
        if (!s.PersistentClipboardRecovery) restored = TryRestore(s, snapshot);
        report.ClipboardRestored = restored;
        report.LeftForRecovery = !restored;
        report.Stage = "Done";
        return new UiaPasteOutcome(UiaWriteStatus.Attempted, UiaProviderRefusal.None, restored);
    }

    // Typing fallback. Runs the same checks as the paste (identity, revision, caret at the end, admission, a fresh preflight right
    // before the keys) and then types the text; the clipboard is never read or written, so it is reported as unchanged. Text that
    // cannot be typed safely (controls, line breaks, too long) is refused with the original clipboard reason and nothing is typed.
    private UiaPasteOutcome TypeInstead(UiaPasteServices s, IUiaTextTyper typer, string baseline, string payload, long expectedRevision,
        UiaMutationGuard guard, UiaPasteReport report, bool appending, UiaProviderRefusal blocked)
    {
        report.Stage = "TypeFallback";
        report.TypedFallback = true;
        if (!UiaTextTyping.IsTypeable(payload)) return PasteRejected(report, blocked, null);
        if (MutationAdmission?.Invoke() == false) return PasteRejected(report, UiaProviderRefusal.Cancelled, null);
        UiaProviderRefusal refusal = PastePreflight(baseline, expectedRevision, guard, appending);
        if (refusal != UiaProviderRefusal.None) return PasteRejected(report, refusal, null);

        report.Stage = "Type";
        UiaKeySendResult sent;
        report.TypedCharacters = payload.Length;
        int typingStart = Environment.TickCount;
        try { sent = typer.Type(payload, window); }
        catch (Exception) { sent = UiaKeySendResult.Uncertain; }
        report.TypeMilliseconds = unchecked(Environment.TickCount - typingStart);
        if (sent == UiaKeySendResult.NotSent) return PasteRejected(report, UiaProviderRefusal.KeySendFailed, null);
        report.KeysSent = sent == UiaKeySendResult.Sent;
        report.KeysUncertain = sent != UiaKeySendResult.Sent;

        // Typed characters arrive over time, so a text that is a growing prefix of the expected result is still in progress.
        report.Stage = "Verify";
        string expected = baseline + payload;
        int attempts = Math.Min(200, s.VerifyAttempts + payload.Length / 8);
        bool verified = false;
        int verifyStart = Environment.TickCount;
        for (int attempt = 0; attempt < attempts && !verified; attempt++)
        {
            if (attempt > 0) s.Sleep(s.VerifyInterval);
            report.VerifyReads = attempt + 1;
            (string? Text, bool Complete)? lightRead = ReadBoundTextLight();
            if (lightRead == null || lightRead.Value.Text == null || !lightRead.Value.Complete) continue;
            string current = lightRead.Value.Text;
            if (string.Equals(current, expected, StringComparison.Ordinal)) { verified = true; break; }
            if (!(current.Length < expected.Length && expected.StartsWith(current, StringComparison.Ordinal) && current.StartsWith(baseline, StringComparison.Ordinal))) break;
        }
        report.VerifyMilliseconds = unchecked(Environment.TickCount - verifyStart);
        report.DraftVerified = verified;
        // The clipboard was never touched, so it counts as unchanged either way.
        report.ClipboardRestored = true;
        if (!verified)
        {
            report.LeftForRecovery = true;
            report.Refusal = report.KeysUncertain ? UiaProviderRefusal.KeySendFailed : UiaProviderRefusal.None;
            return new UiaPasteOutcome(report.KeysUncertain ? UiaWriteStatus.Uncertain : UiaWriteStatus.Attempted, report.Refusal, true);
        }
        report.LeftForRecovery = false;
        report.Stage = "Done";
        return new UiaPasteOutcome(UiaWriteStatus.Attempted, UiaProviderRefusal.None, true);
    }

    private static UiaPasteOutcome PasteRejected(UiaPasteReport report, UiaProviderRefusal reason, bool? restored)
    {
        report.Refusal = reason;
        report.ClipboardRestored = restored;
        report.LeftForRecovery = report.ClipboardChanged && restored != true;
        return new UiaPasteOutcome(UiaWriteStatus.Rejected, reason, restored);
    }

    private static bool TryRestore(UiaPasteServices services, UiaClipboardSnapshot snapshot)
    {
        try { return services.PasteClipboard.Restore(snapshot); }
        catch (Exception) { return false; }
    }

    // One fresh observation compared with the frozen guard. Runs on the worker; reads only.
    private UiaProviderRefusal PastePreflight(string expectedBaseline, long expectedRevision, UiaMutationGuard? guard, bool requireCaretAtEnd = false)
    {
        Reading reading;
        try { reading = ReadOnWorker(false); }
        catch (Exception) { return UiaProviderRefusal.ReadFailed; }
        if (reading.Observation == null || reading.Element == null) return reading.Refusal == UiaProviderRefusal.None ? UiaProviderRefusal.ReadFailed : reading.Refusal;
        UiaProviderRefusal refusal = Preflight(reading.Observation, expectedBaseline, expectedRevision, guard, UiaMechanism.TextPatternClipboard);
        if (refusal != UiaProviderRefusal.None || !requireCaretAtEnd) return refusal;
        // Appending to existing text: an unknown caret or any selection is refused (never assumed), checked right before the keys.
        UiaCaretRead caret;
        try { caret = reading.Element.ReadCaret(); }
        catch (Exception) { RecordCaret("read-failed"); return UiaProviderRefusal.CaretNotAtEnd; }
        RecordCaret("atEnd=" + (caret.AtEnd.HasValue ? caret.AtEnd.Value.ToString() : "unknown") + ",selection=" +
            (caret.HasSelection.HasValue ? caret.HasSelection.Value.ToString() : "unknown"));
        return caret.AtEnd == true && caret.HasSelection == false ? UiaProviderRefusal.None : UiaProviderRefusal.CaretNotAtEnd;
    }

    // Bounded polling for the draft to become exactly `expected`. `pending` is the text meaning "nothing happened yet";
    // any other text stops the wait at once (it is never retried or corrected).
    private bool VerifyDraft(UiaPasteServices s, string expected, string pending)
    {
        for (int attempt = 0; attempt < s.VerifyAttempts; attempt++)
        {
            if (attempt > 0) s.Sleep(s.VerifyInterval);
            (string? Text, bool Complete)? lightRead = ReadBoundTextLight();
            if (lightRead == null || lightRead.Value.Text == null || !lightRead.Value.Complete) continue;
            if (string.Equals(lightRead.Value.Text, expected, StringComparison.Ordinal)) return true;
            if (!string.Equals(lightRead.Value.Text, pending, StringComparison.Ordinal)) return false;
        }
        return false;
    }

    // Opt-in smoke clean-up only; the adapter itself never clears a draft. Removes the marker the smoke inserted with
    // select-all and delete, but only while the draft still equals the marker exactly at the last observed revision. Anything
    // else is left alone and reported. The key sender can send nothing but the three fixed chords.
    internal UiaClearOutcome ClearMarkerForSmoke(string marker)
    {
        if (string.IsNullOrEmpty(marker)) throw new ArgumentException("A marker is required.", nameof(marker));
        UiaPasteServices? services = paste;
        if (services == null) return new UiaClearOutcome(UiaWriteStatus.Rejected, UiaProviderRefusal.NotSupported, false);
        long expected = tracker.Current;
        try { return Unwrap(() => worker.Run(() => ClearOnWorker(services, marker, expected), options.OperationTimeout)); }
        catch (UiaProviderException ex)
        {
            if ((ex.Reason == UiaProviderRefusal.WorkerTimeout && ex.OperationMayHaveRun) || ex.Reason == UiaProviderRefusal.ReadFailed)
                return new UiaClearOutcome(UiaWriteStatus.Uncertain, ex.Reason, false);
            return new UiaClearOutcome(UiaWriteStatus.Rejected, ex.Reason, false);
        }
    }

    private UiaClearOutcome ClearOnWorker(UiaPasteServices s, string marker, long expectedRevision)
    {
        UiaProviderRefusal refusal = PastePreflight(marker, expectedRevision, null);
        if (refusal != UiaProviderRefusal.None) return new UiaClearOutcome(UiaWriteStatus.Rejected, refusal, false);

        UiaKeySendResult selected;
        try { selected = s.Keys.Send(UiaKeyChord.SelectAll, window); }
        catch (Exception) { selected = UiaKeySendResult.Uncertain; }
        if (selected == UiaKeySendResult.NotSent) return new UiaClearOutcome(UiaWriteStatus.Rejected, UiaProviderRefusal.KeySendFailed, false);
        // Delete is never sent after an uncertain select-all.
        if (selected != UiaKeySendResult.Sent) return new UiaClearOutcome(UiaWriteStatus.Uncertain, UiaProviderRefusal.KeySendFailed, false, true);

        // The destructive key goes out only if the draft is still exactly the marker and the input still has focus.
        refusal = PastePreflight(marker, expectedRevision, null);
        if (refusal != UiaProviderRefusal.None) return new UiaClearOutcome(UiaWriteStatus.Attempted, refusal, false, true);

        UiaKeySendResult deleted;
        try { deleted = s.Keys.Send(UiaKeyChord.Delete, window); }
        catch (Exception) { deleted = UiaKeySendResult.Uncertain; }
        if (deleted == UiaKeySendResult.NotSent) return new UiaClearOutcome(UiaWriteStatus.Attempted, UiaProviderRefusal.KeySendFailed, false, true);
        bool cleared = VerifyDraft(s, "", marker);
        if (cleared) return new UiaClearOutcome(UiaWriteStatus.Attempted, UiaProviderRefusal.None, true, true, true);
        return new UiaClearOutcome(deleted == UiaKeySendResult.Sent ? UiaWriteStatus.Attempted : UiaWriteStatus.Uncertain,
            UiaProviderRefusal.ReadBackFailed, false, true, true);
    }

    // ---- Capability probe ------------------------------------------------------------------------------------

    // Read-only: one observation plus a second text-pattern read to compare with the value. Never writes or invokes.
    internal UiaCapabilityVerdict Probe()
    {
        var verdict = new UiaCapabilityVerdict { ClipboardPaste = paste == null ? "NotSupported" : "Unavailable" };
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
        verdict.TextReadOnlyKnown = reading.TextReadOnlyKnown;
        verdict.TextReadOnly = reading.TextReadOnly;
        bool pasteReady = paste != null && obs.TextPatternSupported && reading.Refusal == UiaProviderRefusal.None && obs.Enabled == true &&
            obs.ReadOnly == false && obs.Text != null && obs.TextComplete && obs.Responding == false;
        verdict.ClipboardPaste = paste == null || (reading.Element != null && !obs.TextPatternSupported) ? "NotSupported" : pasteReady ? "Supported" : "Unavailable";
        verdict.Kind = writable ? UiaCapabilityKind.BestEffortValuePattern
            : pasteReady ? UiaCapabilityKind.BestEffortClipboardPaste
            : obs.Text != null ? UiaCapabilityKind.ObserveOnly : UiaCapabilityKind.Unavailable;
        return verdict;
    }
}
