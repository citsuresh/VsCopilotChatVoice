#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace VsCopilotChatVoice.Gestures;

// Offline, opt-in, UNWIRED Phase 5 slice 6 adapter for originating-chat draft insertion. It lives on the external
// controller side and is excluded from the controller project (see the Compile Remove item) and never linked into the
// VSIX; only the regression test exe compiles it. It performs no UIA, clipboard, key, focus or send work itself: every
// effect sits behind the small interfaces below, and no production implementation of them exists.
//
// It implements the existing IExternalDraftHelper/ICommitTarget contracts unchanged. It NEVER proves atomic
// no-overwrite: UIA alone offers no compare-revision-and-append primitive. A mechanism is admissible only when its
// injected writer declares a separately verified mutation-boundary guard; the adapter's own before/after reads
// (identity, revision, focus, full read-back) detect some races but cannot close the read/action gap, and an exact
// read-back cannot reveal an intervening edit that was overwritten. Transcript, draft and read-back content stay in
// private memory and never appear in reports, exceptions or reasons.

internal enum UiaMechanism { None = 0, ValuePattern = 1, TextPatternClipboard = 2, SyntheticKeys = 3 }

internal enum UiaRefusal
{
    None, AdapterDisabled, NoActiveRequest, RequestInProgress, AdapterBusy, RepeatAttempt, Cancelled, RequestMismatch,
    ObserverUnavailable, ObserverFault, OriginMismatch, IdentityUnproven, ProcessMismatch, WindowMismatch, PromptMismatch,
    PromptNotUnique, NotTrusted, ChatBusy, PromptReadOnly, ForegroundChanged, FocusLost, DraftUnreadable, DraftIncomplete,
    DraftTooLarge, DraftNotEmpty, DraftChanged, RevisionChanged, CaretNotAtEnd, SelectionActive, PatternUnsupported,
    MutationGuardUnavailable, MechanismChanged, GuardRejected, WriterFault, WriteUncertain, ReadBackUnavailable,
    ReadBackMismatch, SendNotAuthorized, SendUnavailable, SendStateChanged, SendFault
}

// One complete, private observation of the originating composer. Every unknown stays null/false, which refuses.
internal sealed class UiaComposerObservation
{
    internal CommitOrigin? Origin { get; set; }
    internal Guid InstanceId { get; set; }
    // The window handle is only meaningful paired with the owning process lifetime.
    internal int ProcessId { get; set; }
    internal long ProcessStartTicks { get; set; }
    internal IntPtr Window { get; set; }
    internal IntPtr ForegroundWindow { get; set; }
    internal string PromptId { get; set; } = "";
    internal bool? PromptUnique { get; set; }
    internal bool? Focused { get; set; }
    internal bool? Enabled { get; set; }
    internal bool? ReadOnly { get; set; }
    internal bool? Trusted { get; set; }
    internal bool? Responding { get; set; }
    internal long Revision { get; set; }
    internal string? Text { get; set; }
    internal bool TextComplete { get; set; }
    internal bool ValuePatternSupported { get; set; }
    internal bool TextPatternSupported { get; set; }
    internal bool? CaretAtEnd { get; set; }
    internal bool? HasSelection { get; set; }
}

// Read-only. Returns null when the origin cannot be resolved to exactly one composer. Implementations must not
// activate, focus, click or otherwise change the UI.
internal interface IUiaComposerObserver
{
    UiaComposerObservation? Observe(CommitOrigin origin);
}

// Optional: an observer that can re-read the already identified composer right after a write without searching the window again
// (no second-input check, no button state). Used only for the read-back that proves the text arrived; observers without it get a full read.
internal interface IUiaWriteVerificationObserver
{
    UiaComposerObservation? ObserveAfterWrite(CommitOrigin origin);
}

internal sealed class UiaMutationGuard
{
    internal UiaMutationGuard(UiaMechanism mechanism, CommitOrigin origin, Guid instanceId, int processId,
        long processStartTicks, IntPtr window, string promptId, long expectedRevision)
    {
        Mechanism = mechanism;
        Origin = origin;
        InstanceId = instanceId;
        ProcessId = processId;
        ProcessStartTicks = processStartTicks;
        Window = window;
        PromptId = promptId;
        ExpectedRevision = expectedRevision;
    }

    internal UiaMechanism Mechanism { get; }
    internal CommitOrigin Origin { get; }
    internal Guid InstanceId { get; }
    internal int ProcessId { get; }
    internal long ProcessStartTicks { get; }
    internal IntPtr Window { get; }
    internal string PromptId { get; }
    // The frozen Start revision the writer must still observe at the mutation boundary.
    internal long ExpectedRevision { get; }
}

// Rejected = the guard failed and nothing was written. Attempted = a write was issued (it may be partial).
// Uncertain = unknown. Only Rejected asserts no effect.
internal enum UiaWriteStatus { Rejected, Attempted, Uncertain }

internal sealed class UiaWriteReceipt
{
    internal UiaWriteReceipt(UiaWriteStatus status, bool? clipboardRestored = null)
    {
        Status = status;
        ClipboardRestored = clipboardRestored;
    }

    internal UiaWriteStatus Status { get; }
    // Only meaningful for the clipboard mechanism; false/unknown is reported, never silently ignored.
    internal bool? ClipboardRestored { get; }
}

// One writer per mechanism. ValuePattern writes baseline+payload as one value; clipboard and key writers add only the
// payload at a collapsed end caret. Clipboard staging/restoration and key dispatch live entirely behind this interface.
// EnforcesMutationBoundaryGuard may be true only for an independently verified conditional operation that enforces the
// guard (identity, revision, focus) at the mutation boundary. Writers never activate, focus, select-all, clear or retry.
internal interface IUiaDraftWriter
{
    UiaMechanism Mechanism { get; }
    bool EnforcesMutationBoundaryGuard { get; }
    UiaWriteReceipt? Write(UiaMutationGuard guard, string baseline, string payload);
}

// Send stays optional. It must enforce the guard at its own action boundary and is attempted at most once.
// Optional marker for a writer that cannot declare an independently verified conditional operation but does re-check
// identity, focus, baseline and revision in the same operation immediately before it writes. That is a best-effort,
// NON-atomic preflight, never a no-overwrite guarantee. It is admitted only when the caller sets
// UiaInsertionOptions.AcceptBestEffortGuard for an explicitly approved experiment, and every report says so.
internal interface IUiaBestEffortGuardWriter
{
    bool PerformsBoundaryPreflight { get; }
}

internal interface IUiaSendInvoker
{
    bool EnforcesMutationBoundaryGuard { get; }
    SendStatus Send(UiaMutationGuard guard);
}

internal sealed class UiaInsertionOptions
{
    internal UiaInsertionOptions(bool enabled = false, bool allowNonEmptyDraft = false, bool sendAuthorized = false,
        int readBackAttempts = 3, TimeSpan? readBackInterval = null, bool acceptBestEffortGuard = false, bool allowBusyDraft = false)
    {
        if (readBackAttempts < 1 || readBackAttempts > 10) throw new ArgumentOutOfRangeException(nameof(readBackAttempts));
        TimeSpan interval = readBackInterval ?? TimeSpan.FromMilliseconds(50);
        if (interval < TimeSpan.Zero || interval > TimeSpan.FromSeconds(1)) throw new ArgumentOutOfRangeException(nameof(readBackInterval));
        Enabled = enabled;
        AllowNonEmptyDraft = allowNonEmptyDraft;
        SendAuthorized = sendAuthorized;
        ReadBackAttempts = readBackAttempts;
        ReadBackInterval = interval;
        AcceptBestEffortGuard = acceptBestEffortGuard;
        AllowBusyDraft = allowBusyDraft;
    }

    // Everything is off by default, including the adapter itself.
    internal static UiaInsertionOptions Default { get; } = new UiaInsertionOptions();

    internal bool Enabled { get; }
    internal bool AllowNonEmptyDraft { get; }
    internal bool SendAuthorized { get; }
    internal int ReadBackAttempts { get; }
    internal TimeSpan ReadBackInterval { get; }
    // Off by default: admits writers that only re-check before writing (see IUiaBestEffortGuardWriter).
    internal bool AcceptBestEffortGuard { get; }
    // Off by default. When on, appending to the draft is allowed while the chat is responding; Send stays separately gated.
    internal bool AllowBusyDraft { get; }
}

// Content-free account of the most recent operation.
internal sealed class UiaInsertionReport
{
    internal UiaInsertionReport(string stage, UiaRefusal reason, UiaMechanism mechanism, bool mutationAttempted,
        bool? clipboardRestored, bool bestEffortGuard = false)
    {
        BestEffortGuard = bestEffortGuard;
        Stage = stage;
        Reason = reason;
        Mechanism = mechanism;
        MutationAttempted = mutationAttempted;
        ClipboardRestored = clipboardRestored;
    }

    internal static UiaInsertionReport None { get; } = new UiaInsertionReport("None", UiaRefusal.None, UiaMechanism.None, false, null);

    internal string Stage { get; }
    internal UiaRefusal Reason { get; }
    internal UiaMechanism Mechanism { get; }
    internal bool MutationAttempted { get; }
    internal bool? ClipboardRestored { get; }
    // True when the mechanism was admitted only on a non-atomic preflight instead of a verified conditional guard.
    internal bool BestEffortGuard { get; }
    // Constant: UIA offers no atomic compare-and-append, so this adapter never claims it.
    internal bool ClaimsAtomicNoOverwrite => false;
    public override string ToString() => Stage + ":" + Reason;
}

internal sealed class UiaBeginResult
{
    internal UiaBeginResult(UiaRefusal reason, ExternalDraftBinding? binding, UiaMechanism mechanism, bool draftHasText)
    {
        Reason = reason;
        Binding = binding;
        Mechanism = mechanism;
        DraftHasText = draftHasText;
    }

    internal bool Accepted => Reason == UiaRefusal.None && Binding != null;
    internal UiaRefusal Reason { get; }
    // The frozen Start binding to place in the ExternalDraftRequest/CommitRequest.
    internal ExternalDraftBinding? Binding { get; }
    internal UiaMechanism Mechanism { get; }
    internal bool DraftHasText { get; }
}

internal sealed class UiaInspection
{
    internal UiaInspection(UiaRefusal reason, ExternalDraftBinding? binding, bool draftHasText)
    {
        Reason = reason;
        Binding = binding;
        DraftHasText = draftHasText;
    }

    internal UiaRefusal Reason { get; }
    internal ExternalDraftBinding? Binding { get; }
    internal bool DraftHasText { get; }
}

// Holds exactly one frozen active request context. Begin freezes it at gesture Start; End releases it.
internal sealed class UiaDraftHelper : IExternalDraftHelper
{
    internal const int MaximumDraftLength = 100000;

    private sealed class Context
    {
        internal Guid RequestId;
        internal CommitOrigin Origin = null!;
        internal ExternalDraftBinding Binding = null!;
        internal Guid InstanceId;
        internal int ProcessId;
        internal long ProcessStartTicks;
        internal IntPtr Window;
        internal string PromptId = "";
        internal long Revision;
        internal string Baseline = "";
        internal UiaMechanism Mechanism;
        internal CancellationToken Token;
        internal bool BestEffort;
        // Fixed at Begin from the options: a draft insert may proceed while the chat is responding (never Send or Steer).
        internal bool AllowBusy;
        internal bool AppendCalled;
        internal bool MutationAttempted;
        internal bool Verified;
        internal string ExpectedFull = "";
        internal string Transcript = "";
        internal long NewRevision;
        internal bool SendAttempted;
    }

    private readonly IUiaComposerObserver observer;
    private readonly Dictionary<UiaMechanism, IUiaDraftWriter> writers = new Dictionary<UiaMechanism, IUiaDraftWriter>();
    private readonly IUiaSendInvoker? sender;
    private readonly UiaInsertionOptions options;
    private readonly Action<TimeSpan> pause;
    private readonly object gate = new object();
    private Context? active;
    private bool busy;
    private UiaInsertionReport report = UiaInsertionReport.None;

    internal UiaDraftHelper(IUiaComposerObserver observer, IEnumerable<IUiaDraftWriter> writers, IUiaSendInvoker? sender,
        UiaInsertionOptions options, Action<TimeSpan>? pause = null)
    {
        this.observer = observer ?? throw new ArgumentNullException(nameof(observer));
        if (writers == null) throw new ArgumentNullException(nameof(writers));
        this.options = options ?? throw new ArgumentNullException(nameof(options));
        this.sender = sender;
        this.pause = pause ?? Thread.Sleep;
        foreach (IUiaDraftWriter writer in writers)
        {
            if (writer == null) throw new ArgumentException("A writer is null.", nameof(writers));
            UiaMechanism mechanism = writer.Mechanism;
            if (mechanism < UiaMechanism.ValuePattern || mechanism > UiaMechanism.SyntheticKeys)
                throw new ArgumentException("A writer declares an unknown mechanism.", nameof(writers));
            if (this.writers.ContainsKey(mechanism)) throw new ArgumentException("Two writers declare one mechanism.", nameof(writers));
            this.writers.Add(mechanism, writer);
        }
    }

    internal UiaInsertionReport LastReport
    {
        get { lock (gate) return report; }
    }

    // Send needs explicit authorization AND a send adapter that declares a boundary guard.
    internal bool SendEnabled => options.Enabled && options.SendAuthorized && sender != null && sender.EnforcesMutationBoundaryGuard;

    // requireFocus=false lets a capture start while the composer lacks keyboard focus (the Mic click or the user's last click may
    // leave it elsewhere). The origin window must still be the foreground window, and every later write path re-checks focus
    // after the guarded focuser has re-focused the identified composer.
    internal UiaBeginResult Begin(Guid requestId, CommitOrigin origin, CancellationToken token = default, bool requireFocus = true)
    {
        if (requestId == Guid.Empty) throw new ArgumentException("A request identity is required.", nameof(requestId));
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        lock (gate)
        {
            if (!options.Enabled) return Refuse("Begin", UiaRefusal.AdapterDisabled);
            if (busy) return Refuse("Begin", UiaRefusal.AdapterBusy);
            if (active != null) return Refuse("Begin", UiaRefusal.RequestInProgress);
            busy = true;
        }
        try
        {
            if (token.IsCancellationRequested) return Refuse("Begin", UiaRefusal.Cancelled);
            UiaComposerObservation? obs;
            UiaRefusal fault = Observe(origin, out obs);
            if (fault != UiaRefusal.None) return Refuse("Begin", fault);
            UiaRefusal reason = Check(obs, origin, null, requireFocus, options.AllowBusyDraft);
            if (reason == UiaRefusal.None && !requireFocus && obs!.ForegroundWindow != obs.Window) reason = UiaRefusal.ForegroundChanged;
            if (reason != UiaRefusal.None) return Refuse("Begin", reason);
            string baseline = obs!.Text!;
            bool hasText = baseline.Length != 0;
            if (hasText && !options.AllowNonEmptyDraft) return Refuse("Begin", UiaRefusal.DraftNotEmpty, hasText: true);
            UiaMechanism mechanism = Select(obs, out UiaRefusal selection);
            if (mechanism == UiaMechanism.None) return Refuse("Begin", selection, hasText: hasText);
            ExternalDraftBinding binding;
            try
            {
                binding = new ExternalDraftBinding(obs.InstanceId, origin, obs.Window, obs.PromptId, obs.Revision,
                    obs.Trusted, obs.Responding, ExternalDraftBackend.RevisionGuardedAppend);
            }
            catch (ArgumentException) { return Refuse("Begin", UiaRefusal.IdentityUnproven); }
            lock (gate)
            {
                active = new Context
                {
                    RequestId = requestId, Origin = origin, Binding = binding, InstanceId = obs.InstanceId,
                    ProcessId = obs.ProcessId, ProcessStartTicks = obs.ProcessStartTicks, Window = obs.Window,
                    PromptId = obs.PromptId, Revision = obs.Revision, Baseline = baseline, Mechanism = mechanism, Token = token,
                    BestEffort = !writers[mechanism].EnforcesMutationBoundaryGuard, AllowBusy = options.AllowBusyDraft
                };
                report = new UiaInsertionReport("Begin", UiaRefusal.None, mechanism, false, null, active.BestEffort);
            }
            return new UiaBeginResult(UiaRefusal.None, binding, mechanism, hasText);
        }
        finally { lock (gate) busy = false; }
    }

    // Releases the frozen context. A mutation that may have happened is never rolled back here.
    internal bool End(Guid requestId)
    {
        lock (gate)
        {
            if (active == null || active.RequestId != requestId) return false;
            active = null;
            return true;
        }
    }

    // True only for draft insertion into a responding chat; it does not authorize Send or Steer.
    internal bool AllowBusyDraft => options.AllowBusyDraft;

    internal Guid ActiveRequestId
    {
        get { lock (gate) return active == null ? Guid.Empty : active.RequestId; }
    }

    internal long? ActiveRevision
    {
        get { lock (gate) return active?.Revision; }
    }

    internal bool ActiveDraftHadText
    {
        get { lock (gate) return active != null && active.Baseline.Length != 0; }
    }

    public ExternalDraftBinding? Inspect(CommitOrigin origin) => InspectDetailed(origin).Binding;

    internal UiaInspection InspectDetailed(CommitOrigin origin)
    {
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        Context? ctx;
        lock (gate)
        {
            ctx = active;
            if (!options.Enabled || ctx == null) return Unobserved(options.Enabled ? UiaRefusal.NoActiveRequest : UiaRefusal.AdapterDisabled);
        }
        if (!origin.Equals(ctx.Origin)) return Unobserved(UiaRefusal.OriginMismatch);
        UiaRefusal fault = Observe(origin, out UiaComposerObservation? obs);
        if (fault != UiaRefusal.None) return Unobserved(fault);
        UiaRefusal reason = Check(obs, origin, ctx, false, ctx.AllowBusy);
        if (IsIdentityRefusal(reason)) return Unobserved(reason);
        bool hasText = obs!.Text == null || obs.Text.Length != 0;
        UiaMechanism selected = Select(obs, out _);
        try
        {
            var binding = new ExternalDraftBinding(ctx.InstanceId, ctx.Origin, ctx.Window, ctx.PromptId, obs.Revision, obs.Trusted,
                obs.Responding, selected == UiaMechanism.None ? ExternalDraftBackend.LegacyUiaUnsupported : ExternalDraftBackend.RevisionGuardedAppend);
            return new UiaInspection(reason, binding, hasText);
        }
        catch (ArgumentException) { return Unobserved(UiaRefusal.IdentityUnproven); }
    }

    public ExternalDraftReply? Append(ExternalDraftRequest request)
    {
        if (request == null) throw new ArgumentNullException(nameof(request));
        Context? ctx;
        lock (gate)
        {
            ctx = active;
            if (!options.Enabled) return Fail(request, UiaRefusal.AdapterDisabled, "Append");
            if (ctx == null) return Fail(request, UiaRefusal.NoActiveRequest, "Append");
            if (busy) return Fail(request, UiaRefusal.AdapterBusy, "Append");
            if (ctx.AppendCalled)
                return Fail(request, UiaRefusal.RepeatAttempt, "Append", ctx.MutationAttempted, ctx.Mechanism);
            busy = true;
        }
        try { return AppendCore(ctx, request); }
        finally { lock (gate) busy = false; }
    }

    private ExternalDraftReply? AppendCore(Context ctx, ExternalDraftRequest request)
    {
        UiaMechanism mechanism = ctx.Mechanism;
        if (request.RequestId != ctx.RequestId || !ctx.Binding.SameTarget(request.Binding) ||
            request.Binding.Revision != ctx.Revision || request.Binding.Backend != ExternalDraftBackend.RevisionGuardedAppend)
            return Fail(request, UiaRefusal.RequestMismatch, "Append", false, mechanism);
        if (ctx.Token.IsCancellationRequested) return Fail(request, UiaRefusal.Cancelled, "Append", false, mechanism);

        UiaRefusal fault = Observe(ctx.Origin, out UiaComposerObservation? obs);
        if (fault != UiaRefusal.None) return Fail(request, fault, "Append", false, mechanism);
        UiaRefusal reason = Check(obs, ctx.Origin, ctx, true, ctx.AllowBusy);
        if (reason != UiaRefusal.None) return Fail(request, reason, "Append", false, mechanism);
        // No downgrade: the mechanism chosen at Begin must still be admissible and equal to the best one.
        if (Select(obs!, out UiaRefusal selection) != mechanism)
            return Fail(request, selection == UiaRefusal.None ? UiaRefusal.MechanismChanged : selection, "Append", false, mechanism);

        string payload = Payload(ctx.Baseline, request.Text);
        string expectedFull = ctx.Baseline + payload;
        if (expectedFull.Length > MaximumDraftLength) return Fail(request, UiaRefusal.DraftTooLarge, "Append", false, mechanism);
        if (ctx.Token.IsCancellationRequested) return Fail(request, UiaRefusal.Cancelled, "Append", false, mechanism);

        var guard = new UiaMutationGuard(mechanism, ctx.Origin, ctx.InstanceId, ctx.ProcessId, ctx.ProcessStartTicks,
            ctx.Window, ctx.PromptId, ctx.Revision);
        UiaWriteReceipt? receipt;
        // From here a mutation may have happened: never retry, downgrade or report a no-effect status.
        ctx.AppendCalled = true;
        ctx.MutationAttempted = true;
        try { receipt = writers[mechanism].Write(guard, ctx.Baseline, payload); }
        catch (Exception)
        {
            SetReport("Write", UiaRefusal.WriterFault, mechanism, true, null);
            throw new InvalidDataException("The external write faulted; insertion is uncertain.");
        }
        if (receipt != null && receipt.Status == UiaWriteStatus.Rejected)
        {
            ctx.MutationAttempted = false;
            return Fail(request, UiaRefusal.GuardRejected, "Write", false, mechanism);
        }
        bool? restored = receipt?.ClipboardRestored;
        if (receipt == null || receipt.Status != UiaWriteStatus.Attempted)
            return Fail(request, UiaRefusal.WriteUncertain, "Write", true, mechanism, restored);

        UiaRefusal readBack = ReadBack(ctx, expectedFull, out long newRevision);
        if (readBack != UiaRefusal.None) return Fail(request, readBack, "ReadBack", true, mechanism, restored);
        ctx.Verified = true;
        ctx.ExpectedFull = expectedFull;
        ctx.Transcript = request.Text;
        ctx.NewRevision = newRevision;
        SetReport("Append", UiaRefusal.None, mechanism, true, restored);
        return new ExternalDraftReply(request.RequestId, request.Binding, DraftInsertStatus.Inserted, newRevision, true, true, true);
    }

    private UiaRefusal ReadBack(Context ctx, string expectedFull, out long newRevision)
    {
        newRevision = 0;
        UiaRefusal last = UiaRefusal.ReadBackUnavailable;
        for (int attempt = 0; attempt < options.ReadBackAttempts; attempt++)
        {
            if (attempt > 0) pause(options.ReadBackInterval);
            UiaComposerObservation? obs;
            try { obs = observer is IUiaWriteVerificationObserver quick ? quick.ObserveAfterWrite(ctx.Origin) : observer.Observe(ctx.Origin); }
            catch (Exception) { last = UiaRefusal.ReadBackUnavailable; continue; }
            if (obs == null) { last = UiaRefusal.ReadBackUnavailable; continue; }
            UiaRefusal state = IdentityAndState(obs, ctx.Origin, ctx, ctx.AllowBusy);
            if (state == UiaRefusal.DraftUnreadable || state == UiaRefusal.DraftIncomplete)
            {
                last = UiaRefusal.ReadBackUnavailable;
                continue;
            }
            if (state != UiaRefusal.None) return state;
            // The revision has not moved yet: the provider may lag, so keep reading (never rewriting).
            if (string.Equals(obs.Text, ctx.Baseline, StringComparison.Ordinal) && obs.Revision == ctx.Revision)
            {
                last = UiaRefusal.ReadBackMismatch;
                continue;
            }
            if (!string.Equals(obs.Text, expectedFull, StringComparison.Ordinal) || obs.Revision <= ctx.Revision)
                return UiaRefusal.ReadBackMismatch;
            if (obs.ForegroundWindow != ctx.Window) return UiaRefusal.ForegroundChanged;
            if (obs.Focused != true) return UiaRefusal.FocusLost;
            newRevision = obs.Revision;
            return UiaRefusal.None;
        }
        return last;
    }

    // true = the full draft equals the transaction's verified expected draft at the verified revision;
    // false = it differs; null = it could not be verified.
    internal bool? VerifyAppended(CommitOrigin origin, string text)
    {
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        Context? ctx;
        lock (gate)
        {
            ctx = active;
            if (!options.Enabled || ctx == null || !ctx.Verified || !origin.Equals(ctx.Origin)) return null;
        }
        if (!string.Equals(text, ctx.Transcript, StringComparison.Ordinal)) return false;
        UiaRefusal fault = Observe(origin, out UiaComposerObservation? obs);
        if (fault != UiaRefusal.None) return null;
        if (IdentityAndState(obs!, origin, ctx, ctx.AllowBusy) != UiaRefusal.None) return null;
        return string.Equals(obs!.Text, ctx.ExpectedFull, StringComparison.Ordinal) && obs.Revision == ctx.NewRevision;
    }

    // Default-off. Even when authorized it needs a guard-declaring sender, an empty verified baseline, and a fresh
    // observation equal to the verified post-append state with the same prompt and focus. Attempted once, never retried.
    internal SendStatus Send(CommitOrigin origin)
    {
        if (origin == null) throw new ArgumentNullException(nameof(origin));
        Context? ctx;
        lock (gate)
        {
            ctx = active;
            if (!SendEnabled || sender == null)
            {
                report = new UiaInsertionReport("Send", UiaRefusal.SendNotAuthorized, UiaMechanism.None, false, null);
                return SendStatus.Rejected;
            }
            if (busy || ctx == null || !ctx.Verified || ctx.SendAttempted || ctx.Baseline.Length != 0 || !origin.Equals(ctx.Origin))
            {
                report = new UiaInsertionReport("Send", UiaRefusal.SendUnavailable, UiaMechanism.None, false, null);
                return SendStatus.Rejected;
            }
            busy = true;
            ctx.SendAttempted = true;
        }
        try
        {
            // The owner leaving or the request being cancelled before the press means nothing is sent (the text stays inserted).
            if (ctx.Token.IsCancellationRequested)
            {
                SetReport("Send", UiaRefusal.Cancelled, ctx.Mechanism, false, null);
                return SendStatus.Rejected;
            }
            UiaRefusal fault = Observe(origin, out UiaComposerObservation? obs);
            // A send is never covered by the busy allowance: the chat must be idle (Responding == false) at this exact moment.
            if (fault != UiaRefusal.None || IdentityAndState(obs, origin, ctx, false) != UiaRefusal.None || obs!.ForegroundWindow != ctx.Window ||
                obs.Focused != true || obs.Revision != ctx.NewRevision || !string.Equals(obs.Text, ctx.ExpectedFull, StringComparison.Ordinal))
            {
                SetReport("Send", UiaRefusal.SendStateChanged, ctx.Mechanism, false, null);
                return SendStatus.Rejected;
            }
            var guard = new UiaMutationGuard(ctx.Mechanism, ctx.Origin, ctx.InstanceId, ctx.ProcessId, ctx.ProcessStartTicks,
                ctx.Window, ctx.PromptId, ctx.NewRevision);
            try
            {
                SendStatus status = sender!.Send(guard);
                SetReport("Send", UiaRefusal.None, ctx.Mechanism, false, null);
                return Enum.IsDefined(typeof(SendStatus), status) ? status : SendStatus.Uncertain;
            }
            catch (Exception)
            {
                SetReport("Send", UiaRefusal.SendFault, ctx.Mechanism, false, null);
                return SendStatus.Uncertain;
            }
        }
        finally { lock (gate) busy = false; }
    }

    // The request for the single active transaction; its id is the commit id, never a new delivery attempt.
    internal ExternalDraftRequest NewRequest(string text)
    {
        Context? ctx;
        lock (gate) ctx = active;
        if (ctx == null) throw new InvalidOperationException("No active insertion request.");
        return new ExternalDraftRequest(ctx.RequestId, ctx.Binding, text);
    }

    private static string Payload(string baseline, string text)
    {
        if (baseline.Length == 0) return text;
        char last = baseline[baseline.Length - 1];
        return char.IsWhiteSpace(last) ? text : " " + text;
    }

    private UiaRefusal Observe(CommitOrigin origin, out UiaComposerObservation? obs)
    {
        obs = null;
        try { obs = observer.Observe(origin); }
        catch (Exception) { return UiaRefusal.ObserverFault; }
        return obs == null ? UiaRefusal.ObserverUnavailable : UiaRefusal.None;
    }

    // Common guards. With a context, also compares to the frozen identity, Start revision and Start baseline.
    private static UiaRefusal Check(UiaComposerObservation? obs, CommitOrigin origin, Context? ctx, bool requireFocus, bool allowBusy)
    {
        UiaRefusal state = IdentityAndState(obs, origin, ctx, allowBusy);
        if (state != UiaRefusal.None) return state;
        if (requireFocus)
        {
            if (obs!.ForegroundWindow != obs.Window) return UiaRefusal.ForegroundChanged;
            if (obs.Focused != true) return UiaRefusal.FocusLost;
        }
        if (ctx != null)
        {
            if (obs!.Revision != ctx.Revision) return UiaRefusal.RevisionChanged;
            if (!string.Equals(obs.Text, ctx.Baseline, StringComparison.Ordinal)) return UiaRefusal.DraftChanged;
        }
        return UiaRefusal.None;
    }

    private static UiaRefusal IdentityAndState(UiaComposerObservation? obs, CommitOrigin origin, Context? ctx, bool allowBusy)
    {
        if (obs == null) return UiaRefusal.ObserverUnavailable;
        if (obs.Origin == null || !origin.Equals(obs.Origin)) return UiaRefusal.OriginMismatch;
        if (obs.InstanceId == Guid.Empty || obs.ProcessId <= 0 || obs.ProcessStartTicks <= 0 || obs.Window == IntPtr.Zero ||
            obs.Revision < 0 || !ValidPrompt(obs.PromptId))
            return UiaRefusal.IdentityUnproven;
        if (ctx != null)
        {
            if (obs.InstanceId != ctx.InstanceId) return UiaRefusal.OriginMismatch;
            if (obs.ProcessId != ctx.ProcessId || obs.ProcessStartTicks != ctx.ProcessStartTicks) return UiaRefusal.ProcessMismatch;
            if (obs.Window != ctx.Window) return UiaRefusal.WindowMismatch;
            if (!string.Equals(obs.PromptId, ctx.PromptId, StringComparison.Ordinal)) return UiaRefusal.PromptMismatch;
        }
        if (obs.PromptUnique != true) return UiaRefusal.PromptNotUnique;
        if (obs.Trusted != true) return UiaRefusal.NotTrusted;
        // A responding (or unknown-state) chat still has an editable composer; only a draft append may ignore this, never a send.
        if (obs.Responding != false && !allowBusy) return UiaRefusal.ChatBusy;
        if (obs.Enabled != true || obs.ReadOnly != false) return UiaRefusal.PromptReadOnly;
        if (obs.Text == null) return UiaRefusal.DraftUnreadable;
        if (!obs.TextComplete) return UiaRefusal.DraftIncomplete;
        if (obs.Text.Length > MaximumDraftLength) return UiaRefusal.DraftTooLarge;
        return UiaRefusal.None;
    }

    private static bool IsIdentityRefusal(UiaRefusal reason)
    {
        switch (reason)
        {
            case UiaRefusal.ObserverUnavailable:
            case UiaRefusal.ObserverFault:
            case UiaRefusal.OriginMismatch:
            case UiaRefusal.IdentityUnproven:
            case UiaRefusal.ProcessMismatch:
            case UiaRefusal.WindowMismatch:
            case UiaRefusal.PromptMismatch:
            case UiaRefusal.PromptNotUnique:
                return true;
            default:
                return false;
        }
    }

    private static bool ValidPrompt(string promptId)
    {
        if (string.IsNullOrWhiteSpace(promptId) || promptId.Length > 256) return false;
        foreach (char c in promptId) if (char.IsControl(c)) return false;
        return true;
    }

    // Best admissible mechanism by rank. Admission needs a supported pattern, a writer declaring the boundary guard
    // and, for paste/keys, a collapsed caret at the draft end. Chosen before any effect; never changed afterwards.
    private UiaMechanism Select(UiaComposerObservation obs, out UiaRefusal refusal)
    {
        refusal = UiaRefusal.None;
        UiaRefusal first = UiaRefusal.None;
        for (UiaMechanism rank = UiaMechanism.ValuePattern; rank <= UiaMechanism.SyntheticKeys; rank++)
        {
            bool supported = rank == UiaMechanism.ValuePattern ? obs.ValuePatternSupported
                : rank == UiaMechanism.TextPatternClipboard ? obs.TextPatternSupported
                : obs.ValuePatternSupported || obs.TextPatternSupported;
            if (!supported || !writers.TryGetValue(rank, out IUiaDraftWriter? writer)) continue;
            if (!writer.EnforcesMutationBoundaryGuard && !BestEffortAdmitted(writer)) { if (first == UiaRefusal.None) first = UiaRefusal.MutationGuardUnavailable; continue; }
            // The clipboard-paste writer (opt-in non-empty drafts) moves the caret to the end itself, immediately before the keys, and
            // verifies it there, so a selection or a caret elsewhere at THIS earlier moment is not a reason to refuse the whole recording.
            bool normalizedAtPaste = rank == UiaMechanism.TextPatternClipboard && options.AllowNonEmptyDraft;
            if (rank != UiaMechanism.ValuePattern && !normalizedAtPaste)
            {
                if (obs.HasSelection != false) { if (first == UiaRefusal.None) first = UiaRefusal.SelectionActive; continue; }
                if (obs.CaretAtEnd != true) { if (first == UiaRefusal.None) first = UiaRefusal.CaretNotAtEnd; continue; }
            }
            return rank;
        }
        refusal = first == UiaRefusal.None ? UiaRefusal.PatternUnsupported : first;
        return UiaMechanism.None;
    }

    private bool BestEffortAdmitted(IUiaDraftWriter writer) =>
        options.AcceptBestEffortGuard && writer is IUiaBestEffortGuardWriter best && best.PerformsBoundaryPreflight;

    private static UiaInspection Unobserved(UiaRefusal reason) => new UiaInspection(reason, null, true);

    private UiaBeginResult Refuse(string stage, UiaRefusal reason, bool hasText = false)
    {
        SetReport(stage, reason, UiaMechanism.None, false, null);
        return new UiaBeginResult(reason, null, UiaMechanism.None, hasText);
    }

    private void SetReport(string stage, UiaRefusal reason, UiaMechanism mechanism, bool attempted, bool? restored)
    {
        lock (gate) report = new UiaInsertionReport(stage, reason, mechanism, attempted, restored, active != null && active.BestEffort);
    }

    private static DraftInsertStatus StatusFor(UiaRefusal reason)
    {
        switch (reason)
        {
            case UiaRefusal.DraftChanged:
            case UiaRefusal.RevisionChanged:
            case UiaRefusal.GuardRejected:
                return DraftInsertStatus.RevisionMismatch;
            case UiaRefusal.ChatBusy:
                return DraftInsertStatus.Busy;
            default:
                return IsIdentityRefusal(reason) || reason == UiaRefusal.NotTrusted ? DraftInsertStatus.Unreachable : DraftInsertStatus.Failed;
        }
    }

    private ExternalDraftReply Fail(ExternalDraftRequest request, UiaRefusal reason, string stage, bool attempted = false,
        UiaMechanism mechanism = UiaMechanism.None, bool? restored = null)
    {
        SetReport(stage, reason, mechanism, attempted, restored);
        return new ExternalDraftReply(request.RequestId, request.Binding, attempted ? DraftInsertStatus.Failed : StatusFor(reason),
            0, attempted, false, attempted ? (bool?)false : null);
    }
}

// Maps the per-chat ChatCommitSession's ICommitTarget onto the helper through ExternalDraftContract, unchanged.
internal sealed class UiaCommitTarget : ICommitTarget
{
    private readonly UiaDraftHelper helper;

    internal UiaCommitTarget(UiaDraftHelper helper) => this.helper = helper ?? throw new ArgumentNullException(nameof(helper));

    // Auto-send is requested only when the caller asks AND send is separately authorized with a guarded sender.
    internal CommitRequest CreateRequest(Guid requestId, CommitOrigin origin, string? text, TranscriptStatus status,
        bool requestSend = false)
    {
        if (helper.ActiveRequestId != requestId || helper.ActiveRevision == null)
            throw new InvalidOperationException("The commit id must equal the active insertion request id.");
        return new CommitRequest(requestId, origin, helper.ActiveRevision.Value, text, status, requestSend && helper.SendEnabled, false);
    }

    public CommitTargetState Inspect(CommitOrigin origin)
    {
        UiaInspection inspection = helper.InspectDetailed(origin);
        ExternalDraftBinding? binding = inspection.Binding;
        if (binding == null) return new CommitTargetState(false, null, false, true, 0, true);
        return new CommitTargetState(true, origin, binding.Trusted == true, binding.Responding != false, binding.Revision,
            inspection.DraftHasText);
    }

    public DraftInsertResult AppendText(CommitOrigin origin, long expectedRevision, string text)
    {
        if (helper.ActiveRequestId == Guid.Empty || helper.ActiveRevision == null) return new DraftInsertResult(DraftInsertStatus.Failed);
        if (expectedRevision != helper.ActiveRevision) return new DraftInsertResult(DraftInsertStatus.RevisionMismatch);
        ExternalDraftRequest request;
        try { request = helper.NewRequest(text); }
        catch (ArgumentException) { return new DraftInsertResult(DraftInsertStatus.Failed); }
        return ExternalDraftContract.Append(request, helper, helper.AllowBusyDraft);
    }

    public bool? VerifyAppended(CommitOrigin origin, string text) => helper.VerifyAppended(origin, text);

    public SendStatus Send(CommitOrigin origin) => helper.Send(origin);
}
