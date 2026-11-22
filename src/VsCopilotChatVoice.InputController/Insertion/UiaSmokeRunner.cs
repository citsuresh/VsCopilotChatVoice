#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace VsCopilotChatVoice.Gestures;

// Opt-in live smoke logic. It is inert unless VSCOPILOTCHATVOICE_INSERT_SMOKE=1 AND both --hwnd and --owner-pid are given.
// Then, against that one window only, it checks the draft is empty, inserts the fixed text through the adapter's
// best-effort ValuePattern path (or, for a TextPattern-only input and only when paste services are supplied, the best-effort
// clipboard-paste path), reads it back, reports the result and the capability verdict as one JSON line, and restores the draft to
// empty (read-back verified): the paste path clears only the marker it inserted, and the clipboard is put back. It has no Send
// invoker, never presses Send, never takes focus, can send only the fixed chords Ctrl+V, Ctrl+A and Delete (through the injected
// key sender), and its JSON never contains draft text or clipboard text. The real UI Automation platform is supplied by the
// separate smoke executable; this file is pure and is exercised offline against fakes.

internal sealed class UiaSmokeOptions
{
    internal const string GateVariable = "VSCOPILOTCHATVOICE_INSERT_SMOKE";
    // The only text this route ever inserts.
    internal const string FixedText = "voice insertion smoke test";

    internal UiaSmokeOptions(IntPtr window, int ownerProcessId, int waitSeconds, int timeoutMilliseconds)
    {
        if (window == IntPtr.Zero) throw new ArgumentException("A window handle is required.", nameof(window));
        if (ownerProcessId <= 0) throw new ArgumentOutOfRangeException(nameof(ownerProcessId));
        if (waitSeconds < 0 || waitSeconds > 120) throw new ArgumentOutOfRangeException(nameof(waitSeconds));
        if (timeoutMilliseconds < 100 || timeoutMilliseconds > 30000) throw new ArgumentOutOfRangeException(nameof(timeoutMilliseconds));
        Window = window;
        OwnerProcessId = ownerProcessId;
        WaitSeconds = waitSeconds;
        TimeoutMilliseconds = timeoutMilliseconds;
    }

    internal IntPtr Window { get; }
    internal int OwnerProcessId { get; }
    // Bounded polling for the user to have the originating chat focused; the smoke never focuses it itself.
    internal int WaitSeconds { get; }
    internal int TimeoutMilliseconds { get; }
}

internal sealed class UiaSmokeParse
{
    private UiaSmokeParse(UiaSmokeOptions? options, string? inertReason, string? usageError)
    {
        Options = options;
        InertReason = inertReason;
        UsageError = usageError;
    }

    internal static UiaSmokeParse Run(UiaSmokeOptions options) => new UiaSmokeParse(options, null, null);
    internal static UiaSmokeParse Inert(string reason) => new UiaSmokeParse(null, reason, null);
    internal static UiaSmokeParse Usage(string error) => new UiaSmokeParse(null, null, error);

    internal UiaSmokeOptions? Options { get; }
    // Set when the route must do nothing at all (the gate or a mandatory argument is missing).
    internal string? InertReason { get; }
    internal string? UsageError { get; }

    // gateValue is the raw value of VSCOPILOTCHATVOICE_INSERT_SMOKE (null when unset). Nothing is read from the system.
    internal static UiaSmokeParse Parse(string[] args, string? gateValue)
    {
        if (args == null) throw new ArgumentNullException(nameof(args));
        if (!string.Equals(gateValue, "1", StringComparison.Ordinal)) return Inert("EnvironmentGate");
        IntPtr window = IntPtr.Zero;
        int pid = 0, wait = 0, timeout = 5000;
        bool haveHwnd = false, havePid = false, haveWait = false, haveTimeout = false;
        for (int i = 0; i < args.Length; i++)
        {
            string name = args[i];
            if (i + 1 >= args.Length) return Usage("MissingValue");
            string value = args[++i];
            switch (name)
            {
                case "--hwnd":
                    if (haveHwnd) return Usage("DuplicateArgument");
                    haveHwnd = true;
                    if (!TryParseHandle(value, out window)) return Usage("InvalidHwnd");
                    break;
                case "--owner-pid":
                    if (havePid) return Usage("DuplicateArgument");
                    havePid = true;
                    if (!TryParseInt(value, 1, int.MaxValue, out pid)) return Usage("InvalidOwnerPid");
                    break;
                case "--wait-seconds":
                    if (haveWait) return Usage("DuplicateArgument");
                    haveWait = true;
                    if (!TryParseInt(value, 0, 120, out wait)) return Usage("InvalidWait");
                    break;
                case "--timeout-ms":
                    if (haveTimeout) return Usage("DuplicateArgument");
                    haveTimeout = true;
                    if (!TryParseInt(value, 100, 30000, out timeout)) return Usage("InvalidTimeout");
                    break;
                default:
                    return Usage("UnknownArgument");
            }
        }
        if (!haveHwnd) return Inert("MissingHwnd");
        if (!havePid) return Inert("MissingOwnerPid");
        return Run(new UiaSmokeOptions(window, pid, wait, timeout));
    }

    // Hexadecimal, optional 0x prefix, non-zero, at most 16 digits. Decimal is never guessed.
    internal static bool TryParseHandle(string? text, out IntPtr window)
    {
        window = IntPtr.Zero;
        if (string.IsNullOrEmpty(text)) return false;
        string digits = text!.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text.Substring(2) : text;
        if (digits.Length == 0 || digits.Length > 16) return false;
        foreach (char c in digits) if (!Uri.IsHexDigit(c)) return false;
        if (!long.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out long value) || value == 0) return false;
        window = new IntPtr(value);
        return true;
    }

    private static bool TryParseInt(string text, int min, int max, out int value)
    {
        value = 0;
        if (string.IsNullOrEmpty(text) || text.Length > 10) return false;
        foreach (char c in text) if (c < '0' || c > '9') return false;
        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;
    }
}

internal sealed class UiaSmokeResult
{
    internal string Status { get; set; } = "failed";
    internal string Stage { get; set; } = "None";
    internal UiaRefusal Reason { get; set; }
    internal UiaProviderRefusal ProviderReason { get; set; }
    internal UiaMechanism Mechanism { get; set; }
    internal bool MutationAttempted { get; set; }
    internal bool Inserted { get; set; }
    internal bool? ReadBackExact { get; set; }
    internal bool? Restored { get; set; }
    // Paste path only: content-free clipboard facts. null restored = the clipboard was never changed or the outcome is unknown.
    internal string PasteStage { get; set; } = "None";
    internal bool ClipboardChanged { get; set; }
    internal bool? ClipboardRestored { get; set; }
    internal bool ClipboardLeftForRecovery { get; set; }
    internal bool MarkerClearKeysSent { get; set; }
    internal bool BestEffortGuard { get; set; }
    internal long ElapsedMilliseconds { get; set; }
    internal UiaCapabilityVerdict? Capability { get; set; }
    // Constants: this route has no send path and no atomicity proof.
    internal bool SendInvoked => false;
    internal bool AtomicNoOverwrite => false;
    internal bool Success => Status == "ok";
    internal int ExitCode => Success ? 0 : 1;

    // One line, content-free: enum names, booleans and numbers only.
    internal string ToJson()
    {
        var b = new StringBuilder();
        b.Append("{\"smoke\":\"voice-insertion\"");
        Str(b, "status", Status);
        Str(b, "stage", Stage);
        Str(b, "reason", Reason.ToString());
        Str(b, "providerReason", ProviderReason.ToString());
        Str(b, "mechanism", Mechanism.ToString());
        Bool(b, "mutationAttempted", MutationAttempted);
        Bool(b, "inserted", Inserted);
        Bool(b, "readBackExact", ReadBackExact);
        Bool(b, "restored", Restored);
        Str(b, "pasteStage", PasteStage);
        Bool(b, "clipboardChanged", ClipboardChanged);
        Bool(b, "clipboardRestored", ClipboardRestored);
        Bool(b, "clipboardLeftForRecovery", ClipboardLeftForRecovery);
        Bool(b, "markerClearKeysSent", MarkerClearKeysSent);
        Bool(b, "bestEffortGuard", BestEffortGuard);
        Bool(b, "atomicNoOverwrite", AtomicNoOverwrite);
        Bool(b, "sendInvoked", SendInvoked);
        b.Append(",\"elapsedMs\":").Append(ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture));
        if (Capability != null)
        {
            UiaCapabilityVerdict c = Capability;
            b.Append(",\"capability\":{\"verdict\":\"").Append(c.Kind).Append('"');
            Str(b, "refusal", c.Refusal.ToString());
            b.Append(",\"inputCandidates\":").Append(c.InputCandidates.ToString(CultureInfo.InvariantCulture));
            Bool(b, "bound", c.Bound);
            Bool(b, "valuePattern", c.ValuePatternSupported);
            Bool(b, "textPattern", c.TextPatternSupported);
            Bool(b, "valueReadOnly", c.ValueReadOnly);
            Bool(b, "textReadOnlyKnown", c.TextReadOnlyKnown);
            Bool(b, "textReadOnly", c.TextReadOnly);
            Bool(b, "enabled", c.Enabled);
            Bool(b, "focused", c.Focused);
            Bool(b, "foreground", c.Foreground);
            Bool(b, "responding", c.Responding);
            b.Append(",\"draftLength\":").Append(c.DraftLength.ToString(CultureInfo.InvariantCulture));
            Bool(b, "valueAndTextAgree", c.ValueAndTextAgree);
            b.Append(",\"sendButtons\":").Append(c.SendButtons.ToString(CultureInfo.InvariantCulture));
            Bool(b, "sendEnabled", c.SendEnabled);
            Bool(b, "sendInvokable", c.SendInvokable);
            b.Append(",\"busyButtons\":").Append(c.BusyButtons.ToString(CultureInfo.InvariantCulture));
            Str(b, "clipboardPaste", c.ClipboardPaste);
            Str(b, "syntheticKeys", c.SyntheticKeys);
            Bool(b, "atomicNoOverwrite", c.AtomicNoOverwrite);
            Bool(b, "sendInvoked", c.SendInvoked);
            b.Append('}');
        }
        b.Append('}');
        return b.ToString();
    }

    private static void Str(StringBuilder b, string name, string value) =>
        b.Append(",\"").Append(name).Append("\":\"").Append(Escape(value)).Append('"');

    private static void Bool(StringBuilder b, string name, bool? value) =>
        b.Append(",\"").Append(name).Append("\":").Append(value == null ? "null" : value.Value ? "true" : "false");

    private static string Escape(string value)
    {
        var b = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (c == '"' || c == '\\') b.Append('\\').Append(c);
            else if (c < ' ') b.Append(' ');
            else b.Append(c);
        }
        return b.ToString();
    }

    internal static string InertJson(string reason) => "{\"smoke\":\"inert\",\"reason\":\"" + Escape(reason) + "\"}";
    internal static string UsageJson(string error) => "{\"smoke\":\"usage\",\"error\":\"" + Escape(error) + "\"}";
}

internal static class UiaSmokeRunner
{
    private const int ReadBackAttempts = 5;
    private static readonly TimeSpan ReadBackInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    // Never throws for a refusal or a UI fault: every outcome becomes the result. Injected sleep and clock make the
    // wait deterministic offline.
    internal static UiaSmokeResult Run(UiaSmokeOptions options, IUiaDesktop desktop, IUiaTree tree,
        Action<TimeSpan>? sleep = null, Func<long>? clockMilliseconds = null, UiaStaWorker? worker = null, UiaPasteServices? paste = null)
    {
        if (options == null) throw new ArgumentNullException(nameof(options));
        if (desktop == null) throw new ArgumentNullException(nameof(desktop));
        if (tree == null) throw new ArgumentNullException(nameof(tree));
        Action<TimeSpan> pause = sleep ?? System.Threading.Thread.Sleep;
        Func<long> clock = clockMilliseconds ?? (() => Environment.TickCount);
        long started = clock();
        var result = new UiaSmokeResult();
        try { Execute(options, desktop, tree, pause, clock, worker, paste, result); }
        catch (UiaProviderException ex)
        {
            result.Status = "failed";
            result.Stage = "Provider";
            result.ProviderReason = ex.Reason;
        }
        catch (Exception)
        {
            // Content-free by design: the exception text is never reported.
            result.Status = "failed";
            result.Stage = "Unexpected";
        }
        result.ElapsedMilliseconds = Math.Max(0, clock() - started);
        return result;
    }

    private static void Execute(UiaSmokeOptions options, IUiaDesktop desktop, IUiaTree tree, Action<TimeSpan> pause,
        Func<long> clock, UiaStaWorker? worker, UiaPasteServices? paste, UiaSmokeResult result)
    {
        var origin = new CommitOrigin(Guid.NewGuid(), "insert-smoke", Guid.NewGuid());
        var providerOptions = new UiaProviderOptions(TimeSpan.FromMilliseconds(options.TimeoutMilliseconds));
        UiaChatProvider provider;
        try { provider = UiaChatProvider.Attach(desktop, tree, options.Window, options.OwnerProcessId, origin, providerOptions, worker, paste); }
        catch (UiaProviderException ex)
        {
            result.Status = "attach-refused";
            result.Stage = "Attach";
            result.ProviderReason = ex.Reason;
            return;
        }

        using (provider)
        {
            var helper = new UiaDraftHelper(provider.Observer, provider.Writers, null,
                new UiaInsertionOptions(enabled: true, allowNonEmptyDraft: false, sendAuthorized: false,
                    readBackAttempts: ReadBackAttempts, readBackInterval: ReadBackInterval, acceptBestEffortGuard: true), pause);
            Guid requestId = Guid.NewGuid();
            long deadline = clock() + options.WaitSeconds * 1000L;
            UiaBeginResult begin;
            while (true)
            {
                begin = helper.Begin(requestId, origin);
                if (begin.Accepted) break;
                bool waitable = begin.Reason == UiaRefusal.ForegroundChanged || begin.Reason == UiaRefusal.FocusLost;
                if (!waitable || clock() >= deadline) break;
                pause(PollInterval);
            }
            result.Capability = provider.Probe();
            result.ProviderReason = provider.LastRefusal;
            if (!begin.Accepted)
            {
                result.Status = "refused";
                result.Stage = "Begin";
                result.Reason = begin.Reason;
                return;
            }

            result.Mechanism = begin.Mechanism;
            result.BestEffortGuard = helper.LastReport.BestEffortGuard;
            try
            {
                ExternalDraftRequest request = helper.NewRequest(UiaSmokeOptions.FixedText);
                DraftInsertResult insert;
                try { insert = ExternalDraftContract.Append(request, helper); }
                catch (InvalidDataException)
                {
                    result.Status = "insert-uncertain";
                    result.Stage = helper.LastReport.Stage;
                    result.Reason = helper.LastReport.Reason;
                    result.MutationAttempted = helper.LastReport.MutationAttempted;
                    result.ProviderReason = provider.LastRefusal;
                    RestoreIfOurs(provider, origin, result, options, pause, clock);
                    return;
                }

                result.MutationAttempted = helper.LastReport.MutationAttempted;
                if (insert.Status != DraftInsertStatus.Inserted)
                {
                    result.Status = "insert-failed";
                    result.Stage = helper.LastReport.Stage;
                    result.Reason = helper.LastReport.Reason;
                    result.ProviderReason = provider.LastRefusal;
                    return;
                }
                result.Inserted = true;
                result.ReadBackExact = helper.VerifyAppended(origin, UiaSmokeOptions.FixedText);
                RestoreIfOurs(provider, origin, result, options, pause, clock);
                result.Stage = "Restore";
                CapturePaste(provider, result);
                if (result.ReadBackExact != true)
                {
                    result.Status = "readback-failed";
                    return;
                }
                if (result.Restored != true) result.Status = "restore-failed";
                else if (result.Mechanism == UiaMechanism.TextPatternClipboard && paste != null && !paste.PersistentClipboardRecovery &&
                    result.ClipboardRestored != true) result.Status = "clipboard-not-restored";
                else result.Status = "ok";
            }
            finally
            {
                CapturePaste(provider, result);
                helper.End(requestId);
            }
        }
    }

    // Removes what this route wrote. ValuePattern: the draft is replaced back to empty only while it still equals exactly the
    // fixed text. Clipboard paste: select-all and delete are sent only while the draft still equals exactly the fixed text
    // (checked again between the two keys). Anything else is left alone and reported, and the draft counts as not restored.
    private static void RestoreIfOurs(UiaChatProvider provider, CommitOrigin origin, UiaSmokeResult result,
        UiaSmokeOptions options, Action<TimeSpan> pause, Func<long> clock)
    {
        long deadline = clock() + options.WaitSeconds * 1000L;
        UiaWriteStatus status;
        UiaProviderRefusal reason;
        bool pasteClear = result.Mechanism == UiaMechanism.TextPatternClipboard;
        UiaClearOutcome? clear = null;
        UiaSetOutcome? replace = null;
        while (true)
        {
            if (pasteClear)
            {
                clear = provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
                status = clear.Status;
                reason = clear.Reason;
            }
            else
            {
                replace = provider.ReplaceDraftForSmoke(UiaSmokeOptions.FixedText, "");
                status = replace.Status;
                reason = replace.Reason;
            }
            bool waitable = reason == UiaProviderRefusal.NotFocused || reason == UiaProviderRefusal.ForegroundChanged;
            if (status != UiaWriteStatus.Rejected || !waitable || clock() >= deadline) break;
            pause(PollInterval);
        }
        result.ProviderReason = reason;
        if (status == UiaWriteStatus.Rejected)
        {
            result.Restored = false;
            return;
        }
        result.MutationAttempted = true;
        if (clear != null) result.MarkerClearKeysSent = clear.SelectAllSent;
        if (clear != null && !clear.SelectAllSent)
        {
            result.Restored = false;
            return;
        }
        for (int attempt = 0; attempt < ReadBackAttempts; attempt++)
        {
            if (attempt > 0) pause(ReadBackInterval);
            UiaComposerObservation? obs = provider.Observer.Observe(origin);
            if (obs != null && obs.Text != null && obs.Text.Length == 0)
            {
                result.Restored = true;
                return;
            }
        }
        result.Restored = false;
    }

    // Content-free clipboard facts of the last paste, copied from the provider.
    private static void CapturePaste(UiaChatProvider provider, UiaSmokeResult result)
    {
        UiaPasteReport report = provider.LastPaste;
        result.PasteStage = report.Stage;
        result.ClipboardRestored = report.ClipboardRestored;
        result.ClipboardLeftForRecovery = report.LeftForRecovery;
        result.ClipboardChanged = report.ClipboardChanged;
    }
}