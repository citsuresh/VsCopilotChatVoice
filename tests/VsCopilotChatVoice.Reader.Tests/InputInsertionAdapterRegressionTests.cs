using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using VsCopilotChatVoice.Gestures;

// Offline probe for the opt-in UIA draft adapter. Every UIA/clipboard/key/send effect is a fake; nothing here touches a
// real window, UIA provider, clipboard, keyboard or microphone, and the adapter is not wired into any production path.
internal static class InputInsertionAdapterRegressionTests
{
    private static int assertions;
    private const string Transcript = "SYNTHETIC-INSERT-TRANSCRIPT-417";
    private const string UserText = "SYNTHETIC-USER-DRAFT-902";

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

    private sealed class Chat : IUiaComposerObserver
    {
        internal CommitOrigin Origin = new CommitOrigin(Guid.NewGuid(), "insertion-chat-a", Guid.NewGuid());
        internal CommitOrigin ObsOrigin;
        internal Guid Instance = Guid.NewGuid();
        internal int ProcessId = 4242;
        internal long Ticks = 1000;
        internal IntPtr Window = new IntPtr(0x1000);
        internal IntPtr Foreground = new IntPtr(0x1000);
        internal string PromptId = "prompt-a";
        internal bool? Unique = true, Focused = true, Enabled = true, ReadOnly = false, Trusted = true, Responding = false;
        internal bool? Caret = true, Selection = false;
        internal long Revision = 5;
        internal string Text = "";
        internal bool Complete = true, Value = true, TextP = true, Missing, Throws;
        internal int Observes, StaleLeft;
        internal Action<int> OnObserve;
        internal UiaComposerObservation Stale;

        internal UiaComposerObservation Snap() => new UiaComposerObservation
        {
            Origin = ObsOrigin ?? Origin, InstanceId = Instance, ProcessId = ProcessId, ProcessStartTicks = Ticks, Window = Window,
            ForegroundWindow = Foreground, PromptId = PromptId, PromptUnique = Unique, Focused = Focused, Enabled = Enabled,
            ReadOnly = ReadOnly, Trusted = Trusted, Responding = Responding, Revision = Revision, Text = Text,
            TextComplete = Complete, ValuePatternSupported = Value, TextPatternSupported = TextP, CaretAtEnd = Caret,
            HasSelection = Selection
        };

        internal void BeginStale(int count) { Stale = Snap(); StaleLeft = count; }

        public UiaComposerObservation Observe(CommitOrigin origin)
        {
            Observes++;
            OnObserve?.Invoke(Observes);
            if (Throws) throw new IOException("Synthetic UIA fault.");
            if (Missing) return null;
            if (StaleLeft > 0) { StaleLeft--; return Stale; }
            return Snap();
        }

        internal void UserEdit(string text) { Text = text; Revision++; }
    }

    private sealed class Writer : IUiaDraftWriter
    {
        private readonly Chat chat;
        internal Writer(Chat chat, UiaMechanism mechanism) { this.chat = chat; Mechanism = mechanism; }
        public UiaMechanism Mechanism { get; }
        public bool EnforcesMutationBoundaryGuard { get; set; } = true;
        internal int Writes, Advance = 1;
        internal bool EnforceRevision = true, NullReceipt;
        internal UiaMutationGuard Guard;
        internal string Baseline, Payload;
        internal Action Before;
        internal Func<string, string> Transform;
        internal Exception Fault;
        internal UiaWriteReceipt Receipt = new UiaWriteReceipt(UiaWriteStatus.Attempted);

        public UiaWriteReceipt Write(UiaMutationGuard guard, string baseline, string payload)
        {
            Writes++; Guard = guard; Baseline = baseline; Payload = payload;
            Before?.Invoke();
            if (Fault != null) throw Fault;
            if (EnforceRevision && chat.Revision != guard.ExpectedRevision) return new UiaWriteReceipt(UiaWriteStatus.Rejected);
            string text = Mechanism == UiaMechanism.ValuePattern ? baseline + payload : chat.Text + payload;
            chat.Text = Transform != null ? Transform(text) : text;
            chat.Revision += Advance;
            return NullReceipt ? null : Receipt;
        }
    }

    private sealed class Sender : IUiaSendInvoker
    {
        public bool EnforcesMutationBoundaryGuard { get; set; } = true;
        internal int Sends;
        internal SendStatus Status = SendStatus.Accepted;
        internal Exception Fault;
        internal UiaMutationGuard Guard;
        public SendStatus Send(UiaMutationGuard guard)
        {
            Sends++; Guard = guard;
            if (Fault != null) throw Fault;
            return Status;
        }
    }

    private sealed class Clip : ICommitClipboard
    {
        internal string Text;
        public bool TrySetText(string text) { Text = text; return true; }
    }

    private sealed class Rig
    {
        internal readonly Chat Chat = new Chat();
        internal readonly Writer Value, Paste, Keys;
        internal readonly Sender Sender;
        internal readonly Clip Clipboard = new Clip();
        internal readonly UiaDraftHelper Helper;
        internal readonly UiaCommitTarget Target;
        internal readonly ChatCommitSession Session;
        internal readonly CancellationTokenSource Cts = new CancellationTokenSource();
        internal readonly Guid Id = Guid.NewGuid();
        internal int Pauses;

        internal Rig(UiaInsertionOptions options = null, bool value = true, bool paste = true, bool keys = true,
            bool guard = true, bool sender = false, bool senderGuard = true)
        {
            Value = value ? new Writer(Chat, UiaMechanism.ValuePattern) { EnforcesMutationBoundaryGuard = guard } : null;
            Paste = paste ? new Writer(Chat, UiaMechanism.TextPatternClipboard) { EnforcesMutationBoundaryGuard = guard } : null;
            Keys = keys ? new Writer(Chat, UiaMechanism.SyntheticKeys) { EnforcesMutationBoundaryGuard = guard } : null;
            if (sender) Sender = new Sender { EnforcesMutationBoundaryGuard = senderGuard };
            Helper = new UiaDraftHelper(Chat, new[] { Value, Paste, Keys }.Where(w => w != null), Sender,
                options ?? new UiaInsertionOptions(enabled: true), d => Pauses++);
            Target = new UiaCommitTarget(Helper);
            Session = new ChatCommitSession(Chat.Origin, Target, Clipboard);
        }

        internal Writer[] All => new[] { Value, Paste, Keys }.Where(w => w != null).ToArray();
        internal int TotalWrites => All.Sum(w => w.Writes);

        internal UiaBeginResult Begin()
        {
            UiaBeginResult result = Helper.Begin(Id, Chat.Origin, Cts.Token);
            Chat.Observes = 0;
            return result;
        }

        internal UiaBeginResult BeginOk()
        {
            UiaBeginResult result = Begin();
            Check(result.Accepted, "Begin refused: " + result.Reason);
            return result;
        }

        internal CommitNotice Commit(string text = Transcript, bool send = false) =>
            Session.Commit(Target.CreateRequest(Id, Chat.Origin, text, TranscriptStatus.Completed, send));
    }

    private static UiaInsertionOptions On(bool nonEmpty = false, bool send = false, int attempts = 3) =>
        new UiaInsertionOptions(enabled: true, allowNonEmptyDraft: nonEmpty, sendAuthorized: send, readBackAttempts: attempts);

    private static void Construction()
    {
        var chat = new Chat();
        var value = new Writer(chat, UiaMechanism.ValuePattern);
        Check(Throws<ArgumentNullException>(() => new UiaDraftHelper(null, new[] { value }, null, On())), "Null observer accepted.");
        Check(Throws<ArgumentNullException>(() => new UiaDraftHelper(chat, null, null, On())), "Null writers accepted.");
        Check(Throws<ArgumentNullException>(() => new UiaDraftHelper(chat, new[] { value }, null, null)), "Null options accepted.");
        Check(Throws<ArgumentException>(() => new UiaDraftHelper(chat, new IUiaDraftWriter[] { value, new Writer(chat, UiaMechanism.ValuePattern) }, null, On())),
            "Duplicate mechanism accepted.");
        Check(Throws<ArgumentException>(() => new UiaDraftHelper(chat, new IUiaDraftWriter[] { new Writer(chat, UiaMechanism.None) }, null, On())),
            "None mechanism accepted.");
        Check(Throws<ArgumentException>(() => new UiaDraftHelper(chat, new IUiaDraftWriter[] { new Writer(chat, (UiaMechanism)9) }, null, On())),
            "Unknown mechanism accepted.");
        Check(Throws<ArgumentException>(() => new UiaDraftHelper(chat, new IUiaDraftWriter[] { null }, null, On())), "Null writer accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaInsertionOptions(readBackAttempts: 0)), "Zero read-back attempts accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaInsertionOptions(readBackAttempts: 11)), "Unbounded read-back attempts accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaInsertionOptions(readBackInterval: TimeSpan.FromSeconds(2))), "Long interval accepted.");
        UiaInsertionOptions defaults = UiaInsertionOptions.Default;
        Check(!defaults.Enabled && !defaults.AllowNonEmptyDraft && !defaults.SendAuthorized, "Defaults are not all off.");
        Check(Throws<ArgumentException>(() => new UiaDraftHelper(chat, new[] { value }, null, On()).Begin(Guid.Empty, chat.Origin)), "Empty request id accepted.");
        Check(Throws<ArgumentNullException>(() => new UiaDraftHelper(chat, new[] { value }, null, On()).Begin(Guid.NewGuid(), null)), "Null origin accepted.");
        Check(Throws<ArgumentNullException>(() => new UiaCommitTarget(null)), "Null helper accepted by target.");
    }

    private static void DisabledByDefault()
    {
        var chat = new Chat();
        var writer = new Writer(chat, UiaMechanism.ValuePattern);
        var helper = new UiaDraftHelper(chat, new[] { writer }, null, UiaInsertionOptions.Default);
        UiaBeginResult begin = helper.Begin(Guid.NewGuid(), chat.Origin);
        Check(!begin.Accepted && begin.Reason == UiaRefusal.AdapterDisabled && begin.Binding == null, "Default adapter began.");
        Check(chat.Observes == 0 && writer.Writes == 0, "Disabled adapter touched the observer or writer.");
        Check(helper.Inspect(chat.Origin) == null && helper.InspectDetailed(chat.Origin).Reason == UiaRefusal.AdapterDisabled,
            "Disabled adapter inspected.");
        Check(helper.LastReport.Reason == UiaRefusal.AdapterDisabled && !helper.LastReport.MutationAttempted, "Disabled report wrong.");
        Check(!helper.SendEnabled && helper.Send(chat.Origin) == SendStatus.Rejected, "Disabled adapter sent.");
        Check(chat.Observes == 0, "Disabled adapter observed.");
    }

    private static void Ranking()
    {
        var all = new Rig();
        UiaBeginResult begin = all.BeginOk();
        Check(begin.Mechanism == UiaMechanism.ValuePattern && begin.Binding.Backend == ExternalDraftBackend.RevisionGuardedAppend &&
            !begin.DraftHasText && begin.Binding.Revision == 5, "ValuePattern was not ranked first.");
        CommitNotice notice = all.Commit();
        Check(notice.Outcome == CommitOutcome.Inserted && notice.Reason == "AutoSendOff", "Value insertion failed: " + notice);
        Check(all.Chat.Text == Transcript && all.Chat.Revision == 6 && all.Value.Writes == 1 && all.Paste.Writes == 0 && all.Keys.Writes == 0,
            "Value insertion text/revision/writer selection wrong.");
        Check(all.Value.Baseline == "" && all.Value.Payload == Transcript, "Value writer did not receive baseline+payload.");
        UiaMutationGuard guard = all.Value.Guard;
        Check(guard.Mechanism == UiaMechanism.ValuePattern && guard.Origin.Equals(all.Chat.Origin) && guard.InstanceId == all.Chat.Instance &&
            guard.ProcessId == 4242 && guard.ProcessStartTicks == 1000 && guard.Window == all.Chat.Window && guard.PromptId == "prompt-a" &&
            guard.ExpectedRevision == 5, "Mutation guard did not freeze exact identity and Start revision.");
        UiaInsertionReport report = all.Helper.LastReport;
        Check(report.Reason == UiaRefusal.None && report.Mechanism == UiaMechanism.ValuePattern && report.MutationAttempted &&
            !report.ClaimsAtomicNoOverwrite, "Success report wrong or claims atomicity.");
        Check(!notice.TextMayBeInDraft && !all.Session.View.Available && all.Clipboard.Text == null, "Success retained text or used clipboard.");

        var paste = new Rig();
        paste.Chat.Value = false;
        Check(paste.BeginOk().Mechanism == UiaMechanism.TextPatternClipboard, "TextPattern paste not ranked second.");
        notice = paste.Commit();
        Check(notice.Outcome == CommitOutcome.Inserted && paste.Chat.Text == Transcript && paste.Paste.Writes == 1 && paste.Value.Writes == 0 &&
            paste.Keys.Writes == 0 && paste.Paste.Baseline == "" && paste.Paste.Payload == Transcript, "Paste insertion wrong.");

        var keys = new Rig(value: false, paste: false);
        Check(keys.BeginOk().Mechanism == UiaMechanism.SyntheticKeys, "Synthetic keys not ranked third.");
        notice = keys.Commit();
        Check(notice.Outcome == CommitOutcome.Inserted && keys.Chat.Text == Transcript && keys.Keys.Writes == 1, "Key insertion wrong.");

        // Selection happens before any effect: an unguarded higher rank is inadmissible, not blindly used.
        var skip = new Rig();
        skip.Value.EnforcesMutationBoundaryGuard = false;
        Check(skip.BeginOk().Mechanism == UiaMechanism.TextPatternClipboard, "Unguarded value writer was not skipped.");
        skip.Paste.EnforcesMutationBoundaryGuard = false;
        var skip2 = new Rig();
        skip2.Value.EnforcesMutationBoundaryGuard = false;
        skip2.Paste.EnforcesMutationBoundaryGuard = false;
        Check(skip2.BeginOk().Mechanism == UiaMechanism.SyntheticKeys, "Guarded keys were not selected.");
        var missing = new Rig(value: false);
        Check(missing.BeginOk().Mechanism == UiaMechanism.TextPatternClipboard, "Absent value writer was not skipped.");
        var valueOnly = new Rig(paste: false, keys: false);
        valueOnly.Chat.Value = false;
        Check(valueOnly.Begin().Reason == UiaRefusal.PatternUnsupported, "Value writer used without its pattern.");

        // Paste/keys need the pattern read to supply a collapsed end caret; value does not.
        var caret = new Rig();
        caret.Chat.Value = false;
        caret.Chat.Caret = false;
        Check(caret.Begin().Reason == UiaRefusal.CaretNotAtEnd && caret.TotalWrites == 0, "Paste/keys admitted without end caret.");
        var caretValue = new Rig();
        caretValue.Chat.Caret = false;
        caretValue.Chat.Selection = true;
        Check(caretValue.BeginOk().Mechanism == UiaMechanism.ValuePattern, "Value pattern wrongly depends on caret/selection.");
    }

    private static void BeginRefusals()
    {
        var table = new (string name, Action<Rig> mutate, UiaRefusal reason)[]
        {
            ("missing", r => r.Chat.Missing = true, UiaRefusal.ObserverUnavailable),
            ("fault", r => r.Chat.Throws = true, UiaRefusal.ObserverFault),
            ("origin", r => r.Chat.ObsOrigin = new CommitOrigin(r.Chat.Origin.SessionId, "other-chat", r.Chat.Origin.Epoch), UiaRefusal.OriginMismatch),
            ("epoch", r => r.Chat.ObsOrigin = new CommitOrigin(r.Chat.Origin.SessionId, r.Chat.Origin.ClientId, Guid.NewGuid()), UiaRefusal.OriginMismatch),
            ("instance0", r => r.Chat.Instance = Guid.Empty, UiaRefusal.IdentityUnproven),
            ("pid0", r => r.Chat.ProcessId = 0, UiaRefusal.IdentityUnproven),
            ("ticks0", r => r.Chat.Ticks = 0, UiaRefusal.IdentityUnproven),
            ("hwnd0", r => r.Chat.Window = IntPtr.Zero, UiaRefusal.IdentityUnproven),
            ("prompt-empty", r => r.Chat.PromptId = " ", UiaRefusal.IdentityUnproven),
            ("prompt-control", r => r.Chat.PromptId = "p\nq", UiaRefusal.IdentityUnproven),
            ("prompt-long", r => r.Chat.PromptId = new string('p', 257), UiaRefusal.IdentityUnproven),
            ("revision<0", r => r.Chat.Revision = -1, UiaRefusal.IdentityUnproven),
            ("not-unique", r => r.Chat.Unique = false, UiaRefusal.PromptNotUnique),
            ("unique-unknown", r => r.Chat.Unique = null, UiaRefusal.PromptNotUnique),
            ("untrusted", r => r.Chat.Trusted = false, UiaRefusal.NotTrusted),
            ("trust-unknown", r => r.Chat.Trusted = null, UiaRefusal.NotTrusted),
            ("busy", r => r.Chat.Responding = true, UiaRefusal.ChatBusy),
            ("busy-unknown", r => r.Chat.Responding = null, UiaRefusal.ChatBusy),
            ("readonly", r => r.Chat.ReadOnly = true, UiaRefusal.PromptReadOnly),
            ("readonly-unknown", r => r.Chat.ReadOnly = null, UiaRefusal.PromptReadOnly),
            ("disabled", r => r.Chat.Enabled = false, UiaRefusal.PromptReadOnly),
            ("enabled-unknown", r => r.Chat.Enabled = null, UiaRefusal.PromptReadOnly),
            ("foreground", r => r.Chat.Foreground = new IntPtr(0x2000), UiaRefusal.ForegroundChanged),
            ("foreground0", r => r.Chat.Foreground = IntPtr.Zero, UiaRefusal.ForegroundChanged),
            ("unfocused", r => r.Chat.Focused = false, UiaRefusal.FocusLost),
            ("focus-unknown", r => r.Chat.Focused = null, UiaRefusal.FocusLost),
            ("unreadable", r => r.Chat.Text = null, UiaRefusal.DraftUnreadable),
            ("truncated", r => r.Chat.Complete = false, UiaRefusal.DraftIncomplete),
            ("huge", r => r.Chat.Text = new string(' ', UiaDraftHelper.MaximumDraftLength + 1), UiaRefusal.DraftTooLarge),
            ("non-empty", r => r.Chat.Text = UserText, UiaRefusal.DraftNotEmpty),
            ("whitespace-draft", r => r.Chat.Text = " ", UiaRefusal.DraftNotEmpty),
            ("no-patterns", r => { r.Chat.Value = false; r.Chat.TextP = false; }, UiaRefusal.PatternUnsupported),
            ("selection", r => { r.Chat.Value = false; r.Chat.Selection = true; }, UiaRefusal.SelectionActive),
            ("selection-unknown", r => { r.Chat.Value = false; r.Chat.Selection = null; }, UiaRefusal.SelectionActive),
            ("caret-unknown", r => { r.Chat.Value = false; r.Chat.Caret = null; }, UiaRefusal.CaretNotAtEnd)
        };
        foreach (var row in table)
        {
            var rig = new Rig();
            string before = rig.Chat.Text;
            row.mutate(rig);
            UiaBeginResult result = rig.Helper.Begin(rig.Id, rig.Chat.Origin);
            Check(!result.Accepted && result.Reason == row.reason && result.Binding == null && result.Mechanism == UiaMechanism.None,
                "Begin " + row.name + " gave " + result.Reason);
            Check(rig.TotalWrites == 0 && rig.Helper.ActiveRequestId == Guid.Empty && rig.Helper.LastReport.Reason == row.reason &&
                !rig.Helper.LastReport.MutationAttempted, "Refused begin " + row.name + " had effects/report mismatch.");
            Check(result.DraftHasText == (row.reason == UiaRefusal.DraftNotEmpty), "Draft-has-text flag wrong for " + row.name);
        }
        // A capture may start while the composer lacks keyboard focus (focus is re-established at completion by the guarded
        // focuser), but never while the origin window is not the foreground window, and never with any other guard relaxed.
        var unfocusedStart = new Rig();
        unfocusedStart.Chat.Focused = false;
        UiaBeginResult relaxed = unfocusedStart.Helper.Begin(unfocusedStart.Id, unfocusedStart.Chat.Origin, CancellationToken.None, requireFocus: false);
        Check(relaxed.Accepted && relaxed.Binding != null && unfocusedStart.TotalWrites == 0, "An unfocused composer refused a focus-optional begin.");
        foreach (var row in table.Where(r => r.reason != UiaRefusal.FocusLost))
        {
            var rig = new Rig();
            row.mutate(rig);
            Check(rig.Helper.Begin(rig.Id, rig.Chat.Origin, CancellationToken.None, requireFocus: false).Reason == row.reason,
                "Focus-optional begin relaxed another guard: " + row.name);
        }
        // The busy allowance (draft insertion only) admits a responding or unknown-state chat and nothing else.
        foreach (bool? busy in new bool?[] { true, null })
        {
            var allowing = new Rig(new UiaInsertionOptions(enabled: true, allowBusyDraft: true));
            allowing.Chat.Responding = busy;
            UiaBeginResult begin = allowing.Begin();
            Check(begin.Accepted && begin.Binding != null && allowing.TotalWrites == 0, "The busy allowance refused a begin: " + (busy?.ToString() ?? "unknown"));
            var strict = new Rig();
            strict.Chat.Responding = busy;
            Check(strict.Begin().Reason == UiaRefusal.ChatBusy, "Default options admitted a busy chat: " + (busy?.ToString() ?? "unknown"));
        }
        foreach (var row in table.Where(r => r.reason != UiaRefusal.ChatBusy))
        {
            var rig = new Rig(new UiaInsertionOptions(enabled: true, allowBusyDraft: true));
            row.mutate(rig);
            Check(rig.Helper.Begin(rig.Id, rig.Chat.Origin).Reason == row.reason, "The busy allowance relaxed another begin guard: " + row.name);
        }
        var unguarded = new Rig(guard: false);
        UiaBeginResult refused = unguarded.Begin();
        Check(refused.Reason == UiaRefusal.MutationGuardUnavailable && unguarded.TotalWrites == 0 && refused.Binding == null,
            "Writers without a verified guard were admitted (atomic claim).");
        Check(new Rig(value: false, paste: false, keys: false).Begin().Reason == UiaRefusal.PatternUnsupported, "No writers admitted.");
        var cancelled = new Rig();
        cancelled.Cts.Cancel();
        Check(cancelled.Helper.Begin(cancelled.Id, cancelled.Chat.Origin, cancelled.Cts.Token).Reason == UiaRefusal.Cancelled &&
            cancelled.Chat.Observes == 0, "Cancelled token observed or began.");
    }

    private static void EndToEndRefusalsAtAppend()
    {
        // Each mutation happens after Begin and is first seen by the append-time observation (observe #3 after Begin).
        var table = new (string name, Action<Chat> mutate, string reason, CommitOutcome outcome, UiaRefusal report)[]
        {
            ("edit", c => c.UserEdit(UserText), "DraftChanged", CommitOutcome.Recovery, UiaRefusal.RevisionChanged),
            ("edit-revert", c => c.Revision += 2, "DraftChanged", CommitOutcome.Recovery, UiaRefusal.RevisionChanged),
            ("text-same-revision", c => c.Text = UserText, "DraftChanged", CommitOutcome.Recovery, UiaRefusal.DraftChanged),
            ("focus", c => c.Focused = false, "InsertFailed", CommitOutcome.Recovery, UiaRefusal.FocusLost),
            ("foreground", c => c.Foreground = new IntPtr(0x2000), "InsertFailed", CommitOutcome.Recovery, UiaRefusal.ForegroundChanged),
            ("busy", c => c.Responding = true, "TargetBusy", CommitOutcome.Recovery, UiaRefusal.ChatBusy),
            ("readonly", c => c.ReadOnly = true, "InsertFailed", CommitOutcome.Recovery, UiaRefusal.PromptReadOnly),
            ("unreadable", c => c.Text = null, "InsertFailed", CommitOutcome.Recovery, UiaRefusal.DraftUnreadable),
            ("untrusted", c => c.Trusted = false, "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.NotTrusted),
            ("instance", c => c.Instance = Guid.NewGuid(), "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.OriginMismatch),
            ("process-recycled", c => c.Ticks = 2000, "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.ProcessMismatch),
            ("process-id", c => c.ProcessId = 4243, "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.ProcessMismatch),
            ("window", c => { c.Window = new IntPtr(0x3000); c.Foreground = new IntPtr(0x3000); }, "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.WindowMismatch),
            ("prompt", c => c.PromptId = "prompt-replaced", "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.PromptMismatch),
            ("not-unique", c => c.Unique = false, "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.PromptNotUnique),
            ("other-chat", c => c.ObsOrigin = new CommitOrigin(c.Origin.SessionId, "other-chat", c.Origin.Epoch), "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.OriginMismatch),
            ("gone", c => c.Missing = true, "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.ObserverUnavailable),
            ("fault", c => c.Throws = true, "OriginUnreachable", CommitOutcome.ClipboardCopied, UiaRefusal.ObserverFault)
        };
        foreach (var row in table)
        {
            var rig = new Rig();
            rig.BeginOk();
            rig.Chat.OnObserve = n => { if (n == 3) row.mutate(rig.Chat); };
            string draftAfter = null;
            CommitNotice notice = rig.Commit();
            draftAfter = rig.Chat.Text;
            Check(notice.Outcome == row.outcome && notice.Reason == row.reason, row.name + " gave " + notice);
            Check(rig.TotalWrites == 0, row.name + " reached a writer.");
            Check(rig.Chat.Observes >= 3, row.name + " hook never ran.");
            if (row.outcome == CommitOutcome.Recovery)
                Check(rig.Session.View.Available && !notice.TextMayBeInDraft && draftAfter != Transcript, row.name + " lost recovery or claimed insertion.");
            else Check(rig.Clipboard.Text == Transcript, row.name + " did not use the recovery clipboard.");
            // Unreachable outcomes can stop at the contract's own inspection and never reach the adapter's append.
            Check(rig.Helper.LastReport.Reason == row.report || row.outcome == CommitOutcome.ClipboardCopied, row.name + " report reason " + rig.Helper.LastReport.Reason);
            Check(!rig.Helper.LastReport.MutationAttempted, row.name + " report claims a mutation.");
        }

        // The very first policy inspection and the contract's inspection also fail closed.
        foreach (int observeIndex in new[] { 1, 2 })
        {
            var rig = new Rig();
            rig.BeginOk();
            rig.Chat.OnObserve = n => { if (n == observeIndex) rig.Chat.UserEdit(UserText); };
            CommitNotice notice = rig.Commit();
            Check(notice.Outcome == CommitOutcome.Recovery && notice.Reason == "DraftChanged" && rig.TotalWrites == 0 && rig.Chat.Text == UserText,
                "Edit at inspection " + observeIndex + " was not refused: " + notice);
        }
    }

    private static void WriteBoundary()
    {
        // The writer's verified guard catches an edit between the adapter's last read and the action.
        var rig = new Rig();
        rig.BeginOk();
        rig.Value.Before = () => rig.Chat.UserEdit(UserText);
        CommitNotice notice = rig.Commit();
        Check(notice.Outcome == CommitOutcome.Recovery && notice.Reason == "DraftChanged" && rig.Chat.Text == UserText &&
            rig.Value.Writes == 1 && rig.Paste.Writes == 0 && rig.Keys.Writes == 0, "Boundary guard rejection mishandled: " + notice);
        Check(rig.Helper.LastReport.Reason == UiaRefusal.GuardRejected && !rig.Helper.LastReport.MutationAttempted && !notice.TextMayBeInDraft &&
            rig.Session.View.Available, "Boundary rejection claimed a mutation or lost recovery.");

        // Documented limit: a writer that falsely claims the guard can overwrite an intervening edit, and an exact
        // read-back then looks clean. The adapter therefore never claims atomic no-overwrite itself.
        var liar = new Rig();
        liar.BeginOk();
        liar.Value.EnforceRevision = false;
        liar.Value.Before = () => liar.Chat.Text = "";
        CommitNotice overwritten = liar.Commit();
        Check(overwritten.Outcome == CommitOutcome.Inserted && !liar.Helper.LastReport.ClaimsAtomicNoOverwrite,
            "Read-back unexpectedly detected an overwrite the adapter cannot see.");
        Check(!UiaInsertionReport.None.ClaimsAtomicNoOverwrite, "Adapter claims atomicity.");

        // Capability withdrawn after Begin: Inspect reports the legacy backend and the contract refuses without a write.
        var withdrawn = new Rig();
        withdrawn.BeginOk();
        withdrawn.Value.EnforcesMutationBoundaryGuard = false;
        withdrawn.Paste.EnforcesMutationBoundaryGuard = false;
        withdrawn.Keys.EnforcesMutationBoundaryGuard = false;
        Check(withdrawn.Helper.Inspect(withdrawn.Chat.Origin).Backend == ExternalDraftBackend.LegacyUiaUnsupported, "Withdrawn guard still advertised.");
        CommitNotice refused = withdrawn.Commit();
        Check(refused.Outcome == CommitOutcome.Recovery && refused.Reason == "InsertFailed" && withdrawn.TotalWrites == 0 && withdrawn.Chat.Text == "",
            "Withdrawn guard still wrote: " + refused);

        // A lower rank never replaces the mechanism chosen at Begin.
        var changed = new Rig();
        changed.BeginOk();
        changed.Chat.Value = false;
        CommitNotice downgrade = changed.Commit();
        Check(downgrade.Outcome == CommitOutcome.Recovery && changed.TotalWrites == 0 && changed.Helper.LastReport.Reason == UiaRefusal.MechanismChanged,
            "Mechanism was silently downgraded: " + downgrade);

        // Revision that does not advance, or a provider that reports no advance, is not a verified append.
        var stuck = new Rig();
        stuck.BeginOk();
        stuck.Value.Advance = 0;
        CommitNotice notAdvanced = stuck.Commit();
        Check(notAdvanced.Reason == "InsertUncertain" && notAdvanced.TextMayBeInDraft && stuck.Value.Writes == 1, "Non-advancing revision accepted.");
    }

    private static void FocusAndOriginAfterWrite()
    {
        foreach (var change in new (string name, Action<Chat> mutate, UiaRefusal reason)[]
        {
            ("focus", c => c.Focused = false, UiaRefusal.FocusLost),
            ("foreground", c => c.Foreground = new IntPtr(0x2000), UiaRefusal.ForegroundChanged),
            ("instance", c => c.Instance = Guid.NewGuid(), UiaRefusal.OriginMismatch),
            ("process", c => c.Ticks = 77, UiaRefusal.ProcessMismatch),
            ("window", c => c.Window = new IntPtr(0x5000), UiaRefusal.WindowMismatch),
            ("prompt", c => c.PromptId = "swapped", UiaRefusal.PromptMismatch),
            ("busy", c => c.Responding = true, UiaRefusal.ChatBusy),
            ("origin", c => c.ObsOrigin = new CommitOrigin(c.Origin.SessionId, "x", c.Origin.Epoch), UiaRefusal.OriginMismatch)
        })
        {
            var rig = new Rig();
            rig.BeginOk();
            rig.Chat.OnObserve = n => { if (n == 4) change.mutate(rig.Chat); };
            CommitNotice notice = rig.Commit();
            Check(notice.Outcome == CommitOutcome.Recovery && notice.Reason == "InsertUncertain" && notice.TextMayBeInDraft &&
                rig.TotalWrites == 1 && rig.Chat.Text == Transcript && rig.Session.View.Available && rig.Session.View.TextMayBeInDraft,
                "Post-write " + change.name + " change was not uncertain: " + notice);
            Check(rig.Helper.LastReport.Reason == change.reason && rig.Helper.LastReport.MutationAttempted, "Post-write " + change.name + " report wrong.");
            // Same request replayed: never a second write, never a downgrade.
            CommitNotice replay = rig.Commit();
            Check(replay.IsDuplicate && rig.TotalWrites == 1, "Replay after uncertainty wrote again.");
        }
    }

    private static void ReadBack()
    {
        var table = new (string name, string transcript, Func<string, string> transform)[]
        {
            ("truncated", Transcript, s => s.Substring(0, s.Length - 2)),
            ("duplicate-suffix", Transcript, s => s + Transcript),
            ("extra-prefix", Transcript, s => "x" + s),
            ("trimmed", Transcript + "  ", s => s.TrimEnd()),
            ("case", Transcript, s => s.ToLowerInvariant()),
            ("crlf-normalized", "line one\r\nline two", s => s.Replace("\r\n", "\n")),
            ("lone-cr-normalized", "line one\rline two", s => s.Replace("\r", "\n")),
            ("unicode-rewrite", "caf\u00E9", s => s.Replace("\u00E9", "e\u0301")),
            ("transcript-only-elsewhere", Transcript, s => "[" + s + "]")
        };
        foreach (var row in table)
        {
            var rig = new Rig();
            rig.BeginOk();
            rig.Value.Transform = row.transform;
            CommitNotice notice = rig.Commit(row.transcript);
            Check(notice.Outcome == CommitOutcome.Recovery && notice.Reason == "InsertUncertain" && notice.TextMayBeInDraft && rig.Value.Writes == 1 &&
                rig.Helper.LastReport.Reason == UiaRefusal.ReadBackMismatch && rig.Helper.LastReport.MutationAttempted, "Read-back " + row.name + " accepted: " + notice);
            Check(rig.Pauses == 0 && rig.Paste.Writes == 0 && rig.Keys.Writes == 0, "Read-back " + row.name + " retried or downgraded.");
        }

        // Pre-existing text lost in front of the baseline (non-empty drafts only).
        var lost = new Rig(On(nonEmpty: true));
        lost.Chat.Text = UserText;
        lost.BeginOk();
        lost.Value.Transform = s => s.Substring(1);
        CommitNotice lostPrefix = lost.Commit();
        Check(lostPrefix.Reason == "InsertUncertain" && lost.Value.Writes == 1, "Lost baseline prefix accepted.");

        foreach (var readBack in new (string name, Action<Chat> mutate)[]
        {
            ("throws", c => c.Throws = true), ("missing", c => c.Missing = true), ("incomplete", c => c.Complete = false),
            ("unreadable", c => c.Text = null)
        })
        {
            var rig = new Rig();
            rig.BeginOk();
            rig.Chat.OnObserve = n => { if (n == 4) readBack.mutate(rig.Chat); };
            CommitNotice notice = rig.Commit();
            Check(notice.Reason == "InsertUncertain" && notice.TextMayBeInDraft && rig.TotalWrites == 1 && rig.Pauses == 2,
                "Unavailable read-back " + readBack.name + " not uncertain/bounded: " + notice + " pauses " + rig.Pauses);
            Check(rig.Helper.LastReport.Reason == UiaRefusal.ReadBackUnavailable && rig.Helper.LastReport.MutationAttempted, "Read-back " + readBack.name + " report wrong.");
        }

        // A lagging provider may be read again, but never written again.
        var lag = new Rig();
        lag.BeginOk();
        lag.Value.Before = () => lag.Chat.BeginStale(2);
        CommitNotice lagged = lag.Commit();
        Check(lagged.Outcome == CommitOutcome.Inserted && lag.Value.Writes == 1 && lag.Pauses == 2, "Lagging provider not tolerated by reads: " + lagged);
        var tooLate = new Rig();
        tooLate.BeginOk();
        tooLate.Value.Before = () => tooLate.Chat.BeginStale(3);
        CommitNotice late = tooLate.Commit();
        Check(late.Reason == "InsertUncertain" && tooLate.Value.Writes == 1 && tooLate.Pauses == 2 && tooLate.Helper.LastReport.Reason == UiaRefusal.ReadBackMismatch,
            "Late provider accepted or retried: " + late);
        var oneAttempt = new Rig(On(attempts: 1));
        oneAttempt.BeginOk();
        oneAttempt.Value.Before = () => oneAttempt.Chat.BeginStale(1);
        Check(oneAttempt.Commit().Reason == "InsertUncertain" && oneAttempt.Pauses == 0, "Single-attempt read-back waited.");
    }

    private static void WriterFaults()
    {
        var thrown = new Rig();
        thrown.BeginOk();
        thrown.Value.Fault = new InvalidOperationException("SYNTHETIC-WRITER-DETAIL " + Transcript);
        CommitNotice notice = thrown.Commit();
        Check(notice.Reason == "InsertUncertain" && notice.TextMayBeInDraft && thrown.TotalWrites == 1 && thrown.Helper.LastReport.Reason == UiaRefusal.WriterFault &&
            thrown.Helper.LastReport.MutationAttempted, "Writer fault not uncertain: " + notice);
        var thrownHelper = new Rig();
        thrownHelper.BeginOk();
        thrownHelper.Value.Fault = new IOException("SYNTHETIC-WRITER-DETAIL " + Transcript);
        InvalidDataException leak = null;
        try { ExternalDraftContract.Append(thrownHelper.Helper.NewRequest(Transcript), thrownHelper.Helper); }
        catch (InvalidDataException ex) { leak = ex; }
        Check(leak != null && leak.Message.IndexOf(Transcript, StringComparison.Ordinal) < 0 && leak.Message.IndexOf("SYNTHETIC-WRITER", StringComparison.Ordinal) < 0,
            "Writer fault detail leaked.");

        foreach (UiaWriteReceipt receipt in new[] { null, new UiaWriteReceipt(UiaWriteStatus.Uncertain), new UiaWriteReceipt((UiaWriteStatus)9) })
        {
            var rig = new Rig();
            rig.BeginOk();
            rig.Value.NullReceipt = receipt == null;
            if (receipt != null) rig.Value.Receipt = receipt;
            CommitNotice result = rig.Commit();
            Check(result.Reason == "InsertUncertain" && rig.TotalWrites == 1 && rig.Helper.LastReport.Reason == UiaRefusal.WriteUncertain &&
                rig.Helper.LastReport.MutationAttempted, "Uncertain receipt accepted or retried: " + result);
        }

        var clipboard = new Rig();
        clipboard.Chat.Value = false;
        clipboard.BeginOk();
        clipboard.Paste.Receipt = new UiaWriteReceipt(UiaWriteStatus.Attempted, clipboardRestored: false);
        CommitNotice dirty = clipboard.Commit();
        Check(dirty.Outcome == CommitOutcome.Inserted && clipboard.Helper.LastReport.ClipboardRestored == false, "Unrestored clipboard not reported.");
        var clean = new Rig();
        clean.Chat.Value = false;
        clean.BeginOk();
        clean.Paste.Receipt = new UiaWriteReceipt(UiaWriteStatus.Attempted, clipboardRestored: true);
        clean.Commit();
        Check(clean.Helper.LastReport.ClipboardRestored == true, "Restored clipboard not reported.");
    }

    private static void NonEmptyDrafts()
    {
        var refused = new Rig();
        refused.Chat.Text = UserText;
        UiaBeginResult begin = refused.Begin();
        Check(begin.Reason == UiaRefusal.DraftNotEmpty && begin.DraftHasText && refused.TotalWrites == 0 && refused.Chat.Text == UserText,
            "Default adapter accepted a non-empty draft.");

        var rig = new Rig(On(nonEmpty: true));
        rig.Chat.Text = UserText;
        begin = rig.BeginOk();
        Check(begin.DraftHasText, "Existing draft not reported.");
        CommitNotice notice = rig.Commit();
        Check(notice.Outcome == CommitOutcome.Inserted && rig.Chat.Text == UserText + " " + Transcript && rig.Value.Baseline == UserText &&
            rig.Value.Payload == " " + Transcript, "Non-empty append did not preserve baseline plus one separator: " + notice);
        var newline = new Rig(On(nonEmpty: true));
        newline.Chat.Text = UserText + "\n";
        newline.BeginOk();
        Check(newline.Commit().Outcome == CommitOutcome.Inserted && newline.Chat.Text == UserText + "\n" + Transcript && newline.Value.Payload == Transcript,
            "Whitespace-ended baseline received a second separator.");
        var paste = new Rig(On(nonEmpty: true));
        paste.Chat.Value = false;
        paste.Chat.Text = UserText;
        paste.BeginOk();
        Check(paste.Commit().Outcome == CommitOutcome.Inserted && paste.Chat.Text == UserText + " " + Transcript && paste.Paste.Payload == " " + Transcript,
            "Paste append of a non-empty draft wrong.");

        // A non-empty draft never auto-sends, even with send fully authorized.
        var send = new Rig(On(nonEmpty: true, send: true), sender: true);
        send.Chat.Text = UserText;
        send.BeginOk();
        CommitNotice existing = send.Commit(send: true);
        Check(send.Helper.SendEnabled && existing.Reason == "ExistingDraft" && send.Sender.Sends == 0, "Existing draft reached send.");
        Check(send.Helper.Send(send.Chat.Origin) == SendStatus.Rejected && send.Sender.Sends == 0 && send.Helper.LastReport.Reason == UiaRefusal.SendUnavailable,
            "Direct send accepted for an existing draft.");

        var tooLarge = new Rig(On(nonEmpty: true));
        tooLarge.Chat.Text = new string('a', UiaDraftHelper.MaximumDraftLength - 5);
        tooLarge.BeginOk();
        CommitNotice big = tooLarge.Commit();
        Check(big.Reason == "InsertFailed" && tooLarge.TotalWrites == 0 && tooLarge.Helper.LastReport.Reason == UiaRefusal.DraftTooLarge, "Oversized result was written.");
    }

    private static void SendGating()
    {
        // Default: send is off even when requested and a sender is present.
        var off = new Rig(sender: true);
        off.BeginOk();
        Check(!off.Helper.SendEnabled && !off.Target.CreateRequest(off.Id, off.Chat.Origin, Transcript, TranscriptStatus.Completed, true).AutoSend,
            "Send enabled by default.");
        Check(off.Helper.Send(off.Chat.Origin) == SendStatus.Rejected && off.Sender.Sends == 0 && off.Helper.LastReport.Reason == UiaRefusal.SendNotAuthorized,
            "Unauthorized send reached the sender.");
        CommitNotice review = off.Commit(send: true);
        Check(review.Outcome == CommitOutcome.Inserted && review.Reason == "AutoSendOff" && off.Sender.Sends == 0, "Default flow sent.");

        // Authorized options without a sender, or with an unguarded sender, are still off.
        var none = new Rig(On(send: true));
        none.BeginOk();
        Check(!none.Helper.SendEnabled, "Send enabled without a sender.");
        var unguarded = new Rig(On(send: true), sender: true, senderGuard: false);
        unguarded.BeginOk();
        Check(!unguarded.Helper.SendEnabled && !unguarded.Target.CreateRequest(unguarded.Id, unguarded.Chat.Origin, Transcript, TranscriptStatus.Completed, true).AutoSend,
            "Send enabled with an unguarded sender.");
        var unrequested = new Rig(On(send: true), sender: true);
        unrequested.BeginOk();
        Check(unrequested.Helper.SendEnabled && !unrequested.Target.CreateRequest(unrequested.Id, unrequested.Chat.Origin, Transcript, TranscriptStatus.Completed).AutoSend,
            "Authorized send is not opt-in per request.");

        // Fully authorized and requested: exactly one guarded send after a verified empty-baseline insertion.
        var on = new Rig(On(send: true), sender: true);
        on.BeginOk();
        CommitNotice sent = on.Commit(send: true);
        Check(sent.Outcome == CommitOutcome.InsertedAndSent && sent.Reason == "Sent" && on.Sender.Sends == 1 && on.Chat.Text == Transcript, "Authorized send failed: " + sent);
        Check(on.Sender.Guard.ExpectedRevision == on.Chat.Revision && on.Sender.Guard.PromptId == "prompt-a" && on.Sender.Guard.Window == on.Chat.Window &&
            on.Sender.Guard.ProcessStartTicks == 1000, "Send guard is not the verified post-append state.");
        CommitNotice duplicate = on.Commit(send: true);
        Check(duplicate.IsDuplicate && on.Sender.Sends == 1 && on.TotalWrites == 1, "Replay sent/wrote again.");
        Check(on.Helper.Send(on.Chat.Origin) == SendStatus.Rejected && on.Sender.Sends == 1 && on.Helper.LastReport.Reason == UiaRefusal.SendUnavailable,
            "Second direct send attempted.");

        // Sender outcomes are passed through once and never retried.
        foreach (var outcome in new[] { (SendStatus.Rejected, "SendRejected"), (SendStatus.Uncertain, "SendUncertain"), ((SendStatus)9, "SendUncertain") })
        {
            var rig = new Rig(On(send: true), sender: true);
            rig.Sender.Status = outcome.Item1;
            rig.BeginOk();
            Check(rig.Commit(send: true).Reason == outcome.Item2 && rig.Sender.Sends == 1, "Send status " + outcome.Item1 + " mishandled.");
        }
        var faulted = new Rig(On(send: true), sender: true);
        faulted.Sender.Fault = new IOException("SYNTHETIC-SEND-DETAIL");
        faulted.BeginOk();
        CommitNotice fault = faulted.Commit(send: true);
        Check(fault.Outcome == CommitOutcome.SendUncertain && faulted.Sender.Sends == 1 && faulted.Helper.LastReport.Reason == UiaRefusal.SendFault, "Send fault mishandled.");

        // State changes between insertion and send.
        var policyStage = new Rig(On(send: true), sender: true);
        policyStage.BeginOk();
        policyStage.Chat.OnObserve = n => { if (n == 6) policyStage.Chat.Revision++; };
        CommitNotice stale = policyStage.Commit(send: true);
        Check(stale.Reason == "StateChangedBeforeSend" && stale.Outcome == CommitOutcome.Inserted && policyStage.Sender.Sends == 0, "Policy pre-send change sent: " + stale);

        foreach (var change in new (string name, Action<Chat> mutate)[]
        {
            ("edit", c => c.UserEdit(c.Text + " edit")), ("revision", c => c.Revision++), ("focus", c => c.Focused = false),
            ("foreground", c => c.Foreground = new IntPtr(0x2000)), ("prompt", c => c.PromptId = "other"), ("instance", c => c.Instance = Guid.NewGuid()),
            ("busy", c => c.Responding = true), ("gone", c => c.Missing = true), ("fault", c => c.Throws = true)
        })
        {
            var rig = new Rig(On(send: true), sender: true);
            rig.BeginOk();
            rig.Chat.OnObserve = n => { if (n == 7) change.mutate(rig.Chat); };
            CommitNotice notice = rig.Commit(send: true);
            Check(notice.Outcome == CommitOutcome.Inserted && notice.Reason == "SendRejected" && rig.Sender.Sends == 0 &&
                rig.Helper.LastReport.Reason == UiaRefusal.SendStateChanged, "Send after " + change.name + " change: " + notice);
        }

        // Review-only and non-completed requests never send.
        var reviewOnly = new Rig(On(send: true), sender: true);
        reviewOnly.BeginOk();
        CommitNotice reviewed = reviewOnly.Session.Commit(new CommitRequest(reviewOnly.Id, reviewOnly.Chat.Origin, 5, Transcript, TranscriptStatus.Completed, true, true));
        Check(reviewed.Reason == "ReviewOnly" && reviewOnly.Sender.Sends == 0, "Review-only request sent.");
        var incomplete = new Rig(On(send: true), sender: true);
        incomplete.BeginOk();
        CommitNotice partialNotice = incomplete.Session.Commit(incomplete.Target.CreateRequest(incomplete.Id, incomplete.Chat.Origin, Transcript, TranscriptStatus.Partial, true));
        Check(partialNotice.Outcome == CommitOutcome.Discarded && incomplete.TotalWrites == 0 && incomplete.Sender.Sends == 0, "Partial transcript inserted or sent.");

        Check(Throws<InvalidOperationException>(() => on.Target.CreateRequest(Guid.NewGuid(), on.Chat.Origin, Transcript, TranscriptStatus.Completed)),
            "Request created for a non-active id.");
    }

    private static void Cancellation()
    {
        var beforeCommit = new Rig();
        beforeCommit.BeginOk();
        beforeCommit.Cts.Cancel();
        CommitNotice notice = beforeCommit.Commit();
        Check(notice.Outcome == CommitOutcome.Recovery && notice.Reason == "InsertFailed" && beforeCommit.TotalWrites == 0 && !notice.TextMayBeInDraft &&
            beforeCommit.Helper.LastReport.Reason == UiaRefusal.Cancelled && !beforeCommit.Helper.LastReport.MutationAttempted, "Cancel before append wrote: " + notice);

        var midObservation = new Rig();
        midObservation.BeginOk();
        midObservation.Chat.OnObserve = n => { if (n == 3) midObservation.Cts.Cancel(); };
        notice = midObservation.Commit();
        Check(notice.Reason == "InsertFailed" && midObservation.TotalWrites == 0 && midObservation.Helper.LastReport.Reason == UiaRefusal.Cancelled,
            "Cancel during the pre-write observation wrote.");

        // After the action boundary, cancellation cannot undo or abandon verification.
        var duringWrite = new Rig();
        duringWrite.BeginOk();
        duringWrite.Value.Before = () => duringWrite.Cts.Cancel();
        notice = duringWrite.Commit();
        Check(notice.Outcome == CommitOutcome.Inserted && duringWrite.Chat.Text == Transcript && duringWrite.Value.Writes == 1, "Cancel during write was treated as rollback: " + notice);

        var policyCancel = new Rig();
        policyCancel.BeginOk();
        CommitNotice cancelled = policyCancel.Session.Cancel(policyCancel.Id);
        Check(cancelled.Outcome == CommitOutcome.Discarded && cancelled.Reason == "CancelledBeforeCommit", "Policy cancel failed.");
        CommitNotice late = policyCancel.Commit();
        Check(late.Outcome == CommitOutcome.Discarded && late.IsDuplicate && policyCancel.TotalWrites == 0 && policyCancel.Chat.Text == "", "Cancelled request still inserted.");
    }

    private static void StateMachine()
    {
        var rig = new Rig();
        Check(rig.Helper.Inspect(rig.Chat.Origin) == null && rig.Helper.InspectDetailed(rig.Chat.Origin).Reason == UiaRefusal.NoActiveRequest &&
            rig.Chat.Observes == 0, "Inspect without a request observed.");
        UiaBeginResult begin = rig.BeginOk();
        Check(rig.Helper.ActiveRequestId == rig.Id && rig.Helper.ActiveRevision == 5, "Active request not frozen.");
        Check(rig.Helper.Begin(Guid.NewGuid(), rig.Chat.Origin).Reason == UiaRefusal.RequestInProgress, "A second request began.");
        Check(!rig.Helper.End(Guid.NewGuid()) && rig.Helper.ActiveRequestId == rig.Id, "Wrong id ended the request.");
        Check(rig.Helper.Inspect(new CommitOrigin(rig.Chat.Origin.SessionId, "other-chat", rig.Chat.Origin.Epoch)) == null &&
            rig.Helper.InspectDetailed(new CommitOrigin(Guid.NewGuid(), "x", Guid.NewGuid())).Reason == UiaRefusal.OriginMismatch, "Other origin inspected.");
        ExternalDraftBinding inspected = rig.Helper.Inspect(rig.Chat.Origin);
        Check(inspected != null && inspected.SameTarget(begin.Binding) && inspected.Revision == 5 && inspected.Trusted == true && inspected.Responding == false,
            "Inspect binding does not match the Start binding.");

        // Request correlation: another id, another binding or another revision never reaches a writer.
        ExternalDraftRequest foreign = new ExternalDraftRequest(Guid.NewGuid(), begin.Binding, Transcript);
        ExternalDraftReply reply = rig.Helper.Append(foreign);
        Check(reply.Status == DraftInsertStatus.Failed && !reply.MutationAttempted && rig.Helper.LastReport.Reason == UiaRefusal.RequestMismatch, "Foreign request id accepted.");
        var staleBinding = new ExternalDraftBinding(rig.Chat.Instance, rig.Chat.Origin, rig.Chat.Window, "prompt-a", 4, true, false, ExternalDraftBackend.RevisionGuardedAppend);
        reply = rig.Helper.Append(new ExternalDraftRequest(rig.Id, staleBinding, Transcript));
        Check(!reply.MutationAttempted && rig.TotalWrites == 0, "Stale-revision binding reached a writer.");
        var legacy = new ExternalDraftBinding(rig.Chat.Instance, rig.Chat.Origin, rig.Chat.Window, "prompt-a", 5, true, false, ExternalDraftBackend.LegacyUiaUnsupported);
        reply = rig.Helper.Append(new ExternalDraftRequest(rig.Id, legacy, Transcript));
        Check(!reply.MutationAttempted && rig.TotalWrites == 0 && rig.Helper.LastReport.Reason == UiaRefusal.RequestMismatch, "Legacy binding reached a writer.");
        Check(rig.Target.AppendText(rig.Chat.Origin, 4, Transcript).Status == DraftInsertStatus.RevisionMismatch && rig.TotalWrites == 0, "Wrong expected revision reached a writer.");
        Check(rig.Target.AppendText(rig.Chat.Origin, 5, "").Status == DraftInsertStatus.Failed && rig.TotalWrites == 0, "Invalid transcript reached a writer.");
        Check(rig.Target.VerifyAppended(rig.Chat.Origin, Transcript) == null, "Verification passed before any append.");

        CommitNotice notice = rig.Commit();
        Check(notice.Outcome == CommitOutcome.Inserted, "Insertion after rejected probes failed: " + notice);

        // A second append for the same context is never a new attempt and reports the earlier possible mutation.
        reply = rig.Helper.Append(rig.Helper.NewRequest(Transcript));
        Check(reply.Status == DraftInsertStatus.Failed && reply.MutationAttempted && rig.TotalWrites == 1 && rig.Helper.LastReport.Reason == UiaRefusal.RepeatAttempt,
            "Second append was allowed or hid the earlier mutation.");
        Check(rig.Target.VerifyAppended(rig.Chat.Origin, "different text") == false, "Verification accepted other text.");
        Check(rig.Target.VerifyAppended(rig.Chat.Origin, Transcript) == true, "Verification of exact full draft failed.");
        rig.Chat.UserEdit(Transcript + "!");
        Check(rig.Target.VerifyAppended(rig.Chat.Origin, Transcript) == false, "Substring match accepted by verification.");
        rig.Chat.Text = Transcript;
        rig.Chat.Revision = 6;
        rig.Chat.Missing = true;
        Check(rig.Target.VerifyAppended(rig.Chat.Origin, Transcript) == null, "Unreadable verification was not null.");
        rig.Chat.Missing = false;
        rig.Chat.Instance = Guid.NewGuid();
        Check(rig.Target.VerifyAppended(rig.Chat.Origin, Transcript) == null, "Other instance verified.");
        rig.Chat.Instance = begin.Binding.InstanceId;

        Check(rig.Helper.End(rig.Id) && rig.Helper.ActiveRequestId == Guid.Empty && rig.Helper.Inspect(rig.Chat.Origin) == null, "End did not release the request.");
        reply = rig.Helper.Append(new ExternalDraftRequest(rig.Id, begin.Binding, Transcript));
        Check(reply.Status == DraftInsertStatus.Failed && !reply.MutationAttempted && rig.Helper.LastReport.Reason == UiaRefusal.NoActiveRequest, "Append without a request wrote.");
        Check(rig.Helper.Begin(Guid.NewGuid(), rig.Chat.Origin).Reason == UiaRefusal.DraftNotEmpty, "Begin after End ignored the new draft.");
        rig.Chat.Text = "";
        Check(rig.Helper.Begin(Guid.NewGuid(), rig.Chat.Origin).Accepted, "Begin after End refused a clean draft.");
        Check(Throws<ArgumentNullException>(() => rig.Helper.Append(null)) && Throws<ArgumentNullException>(() => rig.Helper.Inspect(null)) &&
            Throws<ArgumentNullException>(() => rig.Helper.VerifyAppended(null, Transcript)) && Throws<ArgumentNullException>(() => rig.Helper.Send(null)),
            "Null arguments accepted.");

        // Re-entrancy from inside an effect is refused without corrupting the outer operation.
        var reentrant = new Rig(On(send: true), sender: true);
        reentrant.BeginOk();
        UiaBeginResult innerBegin = null;
        ExternalDraftReply innerAppend = null;
        SendStatus innerSend = SendStatus.Accepted;
        reentrant.Value.Before = () =>
        {
            innerBegin = reentrant.Helper.Begin(Guid.NewGuid(), reentrant.Chat.Origin);
            innerAppend = reentrant.Helper.Append(reentrant.Helper.NewRequest(Transcript));
            innerSend = reentrant.Helper.Send(reentrant.Chat.Origin);
        };
        CommitNotice outer = reentrant.Commit(send: true);
        Check(innerBegin.Reason == UiaRefusal.AdapterBusy && innerAppend.Status == DraftInsertStatus.Failed && !innerAppend.MutationAttempted &&
            innerSend == SendStatus.Rejected && outer.Outcome == CommitOutcome.InsertedAndSent && reentrant.Value.Writes == 1 && reentrant.Sender.Sends == 1,
            "Re-entrant calls corrupted or bypassed the busy guard.");
    }

    private static void Privacy()
    {
        var rig = new Rig();
        rig.Chat.Text = "";
        rig.BeginOk();
        rig.Commit();
        foreach (string text in new[] { rig.Helper.LastReport.ToString(), rig.Helper.LastReport.Stage, rig.Helper.LastReport.Reason.ToString(),
            rig.Helper.LastReport.Mechanism.ToString(), rig.Helper.ToString(), rig.Target.ToString(), rig.Helper.Inspect(rig.Chat.Origin).ToString() })
            Check(text.IndexOf(Transcript, StringComparison.Ordinal) < 0, "Adapter output leaked transcript text.");
        var withDraft = new Rig(On(nonEmpty: true));
        withDraft.Chat.Text = UserText;
        withDraft.BeginOk();
        withDraft.Chat.Throws = false;
        withDraft.Commit();
        Check(withDraft.Helper.LastReport.ToString().IndexOf(UserText, StringComparison.Ordinal) < 0 &&
            withDraft.Session.View.Message.IndexOf(UserText, StringComparison.Ordinal) < 0, "Adapter output leaked draft text.");
        Check(!typeof(UiaInsertionReport).GetProperties(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Any(p => p.Name.IndexOf("Text", StringComparison.Ordinal) >= 0 || p.Name.IndexOf("Draft", StringComparison.Ordinal) >= 0),
            "Report type exposes content fields.");
    }

    private static string FindRoot()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "VsCopilotChatVoice.slnx")))
            directory = Path.GetDirectoryName(directory.TrimEnd('\\'));
        if (directory == null) throw new InvalidOperationException("Repository root was not found.");
        return directory;
    }

    private static void Isolation()
    {
        string root = FindRoot();
        string source = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InputController", "Insertion", "UiaDraftAdapter.cs"));
        foreach (string forbidden in new[]
        {
            "System.Windows", "UIAutomation", "AutomationElement", "Clipboard.", "SendKeys", "SendInput", "keybd_event", "SetForegroundWindow",
            "SetFocus", "DllImport", "user32", "System.Diagnostics", "Process.", "File.", "Console.", "NAudio", "VsCopilotChatVoice.Capture",
            "Insert-ChatDraft", "Environment.GetEnvironmentVariable", "System.Net"
        })
            Check(source.IndexOf(forbidden, StringComparison.Ordinal) < 0, "The adapter reaches an effect API: " + forbidden);

        // No production implementation of any effect interface exists: only nested test fakes implement them.
        Assembly self = typeof(InputInsertionAdapterRegressionTests).Assembly;
        foreach (Type type in self.GetTypes())
        {
            bool effect = typeof(IUiaComposerObserver).IsAssignableFrom(type) || typeof(IUiaDraftWriter).IsAssignableFrom(type) ||
                typeof(IUiaSendInvoker).IsAssignableFrom(type);
            // The real provider (UiaChatProvider and its nested writer/observer) is the one production implementation and
            // sits behind fakes of its own UI Automation layer; it is covered by --input-uia-provider-probe.
            if (effect && !type.IsInterface)
                // The coordinator tests own one test-only sender that routes into the provider's guarded send over fake UIA elements.
                Check(type.DeclaringType == typeof(InputInsertionAdapterRegressionTests) || type.DeclaringType == typeof(UiaChatProvider) ||
                    type.DeclaringType == typeof(InputInsertionCoordinatorRegressionTests),
                    "A non-fake implements an effect interface: " + type.FullName);
        }
        Check(self.GetTypes().Where(t => t.Name.StartsWith("Uia", StringComparison.Ordinal)).All(t => t.Namespace == "VsCopilotChatVoice.Gestures"),
            "Adapter types escaped the gestures namespace.");

        string controller = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InputController", "VsCopilotChatVoice.InputController.csproj"));
        Check(controller.Contains("<Compile Remove=\"Insertion\\**\\*.cs\" />") && controller.Contains("<Compile Include=\"Insertion\\UiaDraftAdapter.cs\" />"),
            "Controller must explicitly include the external adapter while excluding the smoke runner.");
        string vsix = VsixProjectGuard.Text(File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.VisualStudio", "VsCopilotChatVoice.VisualStudio.csproj")));
        foreach (string forbidden in new[] { "Insertion", "UiaDraft", "VsCopilotChatVoice.InputController", "VsCopilotChatVoice.Capture", "NAudio", "VoiceRunner", "PillHost", "VsCopilotChatVoice.Pill" })
            Check(vsix.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) < 0, "The VSIX project references " + forbidden);

        var binaries = new System.Collections.Generic.List<string>
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.VisualStudio.dll"),
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.Reader.exe")
        };
        foreach (string binary in binaries.Where(File.Exists))
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(binary);
            foreach (string name in new[] { "UiaDraftHelper", "UiaCommitTarget", "IUiaDraftWriter", "IUiaComposerObserver", "IUiaSendInvoker", "UiaInsertionOptions" })
                Check(assembly.GetType("VsCopilotChatVoice.Gestures." + name, false) == null, "The opt-in UIA adapter entered " + Path.GetFileName(binary));
        }
        Check(!UiaInsertionOptions.Default.Enabled, "The adapter is enabled by default.");
    }

    private sealed class BestEffortWriter : IUiaDraftWriter, IUiaBestEffortGuardWriter
    {
        private readonly Writer inner;
        internal BestEffortWriter(Writer inner, bool preflight) { this.inner = inner; PerformsBoundaryPreflight = preflight; }
        public UiaMechanism Mechanism => inner.Mechanism;
        public bool EnforcesMutationBoundaryGuard => false;
        public bool PerformsBoundaryPreflight { get; }
        public UiaWriteReceipt Write(UiaMutationGuard guard, string baseline, string payload) => inner.Write(guard, baseline, payload);
    }

    // The opt-in best-effort admission: a writer that only re-checks before writing is never treated as an atomic guard.
    private static void BestEffortAdmission()
    {
        UiaInsertionOptions defaults = UiaInsertionOptions.Default;
        Check(!defaults.AcceptBestEffortGuard && !new UiaInsertionOptions(enabled: true).AcceptBestEffortGuard, "Best-effort admission is on by default.");
        Check(new UiaInsertionOptions(enabled: true, acceptBestEffortGuard: true).AcceptBestEffortGuard, "Best-effort option not stored.");

        Func<bool, bool, bool, UiaBeginResult> begin = (marker, preflight, accept) =>
        {
            var chat = new Chat();
            var inner = new Writer(chat, UiaMechanism.ValuePattern) { EnforcesMutationBoundaryGuard = false };
            IUiaDraftWriter writer = marker ? (IUiaDraftWriter)new BestEffortWriter(inner, preflight) : inner;
            var helper = new UiaDraftHelper(chat, new[] { writer }, null,
                new UiaInsertionOptions(enabled: true, acceptBestEffortGuard: accept), d => { });
            UiaBeginResult result = helper.Begin(Guid.NewGuid(), chat.Origin);
            Check(inner.Writes == 0, "Begin wrote.");
            return result;
        };
        Check(begin(true, true, false).Reason == UiaRefusal.MutationGuardUnavailable, "A best-effort writer was admitted without the option.");
        Check(begin(false, false, true).Reason == UiaRefusal.MutationGuardUnavailable, "An unmarked unguarded writer was admitted by the option.");
        Check(begin(true, false, true).Reason == UiaRefusal.MutationGuardUnavailable, "A writer without a preflight was admitted by the option.");
        Check(begin(true, true, true).Accepted, "A best-effort writer was refused with the option on.");

        var c = new Chat();
        var w = new Writer(c, UiaMechanism.ValuePattern) { EnforcesMutationBoundaryGuard = false };
        var h = new UiaDraftHelper(c, new IUiaDraftWriter[] { new BestEffortWriter(w, true) }, null,
            new UiaInsertionOptions(enabled: true, acceptBestEffortGuard: true), d => { });
        UiaBeginResult b = h.Begin(Guid.NewGuid(), c.Origin);
        Check(b.Accepted && h.LastReport.Reason == UiaRefusal.None, "Best-effort Begin refused.");
        ExternalDraftReply reply = h.Append(h.NewRequest(Transcript));
        Check(reply != null && reply.Status == DraftInsertStatus.Inserted && c.Text == Transcript && w.Writes == 1, "Best-effort append failed.");
        Check(h.LastReport.BestEffortGuard && !h.LastReport.ClaimsAtomicNoOverwrite, "Best-effort report is not honest.");

        // A verified guard never reports best-effort, and every report still denies atomic no-overwrite.
        var rig = new Rig();
        rig.BeginOk();
        Check(!rig.Helper.LastReport.BestEffortGuard && !rig.Helper.LastReport.ClaimsAtomicNoOverwrite, "A guarded writer reported best-effort.");

        // Send never accepts a best-effort sender.
        var chat2 = new Chat();
        var sendOnly = new Sender { EnforcesMutationBoundaryGuard = false };
        var helper2 = new UiaDraftHelper(chat2, new IUiaDraftWriter[] { new BestEffortWriter(new Writer(chat2, UiaMechanism.ValuePattern), true) }, sendOnly,
            new UiaInsertionOptions(enabled: true, sendAuthorized: true, acceptBestEffortGuard: true), d => { });
        Check(!helper2.SendEnabled && helper2.Send(chat2.Origin) == SendStatus.Rejected && sendOnly.Sends == 0, "A best-effort option enabled Send.");
    }

    internal static int Run()
    {
        try
        {
            Construction(); DisabledByDefault(); Ranking(); BeginRefusals(); EndToEndRefusalsAtAppend(); WriteBoundary();
            FocusAndOriginAfterWrite(); ReadBack(); WriterFaults(); NonEmptyDrafts(); SendGating(); Cancellation(); StateMachine();
            Privacy(); BestEffortAdmission(); Isolation();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex);
            return 1;
        }
        Console.WriteLine("PASS: UIA insertion adapter, " + assertions + " assertions (fake observer/writers/sender only; no real UIA, clipboard, keys, send, window or microphone)");
        return 0;
    }
}
