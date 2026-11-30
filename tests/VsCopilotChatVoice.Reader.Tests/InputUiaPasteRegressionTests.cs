using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.InputController;

// Offline probe for the opt-in ClipboardPaste (focus, then Ctrl+V) mechanism of the UIA provider, for the real chat input that
// exposes TextPattern only. The clipboard and the key sender are fakes behind IUiaPasteClipboard / IUiaKeySender and the UIA
// layer is the provider probe's fake desktop/tree/element; nothing here touches a real clipboard, keyboard, window, UIA
// provider, Send or microphone, and nothing here loads UiaRealInput.cs or UiaRealPlatform.cs (they are only source-scanned).
// The mechanism is unwired, opt-in and default-off: it exists only when UiaPasteServices is supplied at Attach.
internal static class InputUiaPasteRegressionTests
{
    private static int assertions;
    private const string Payload = "SYNTHETIC-PASTE-PAYLOAD-902";
    private const string Original = "SYNTHETIC-ORIGINAL-CLIPBOARD-441";
    private const string UserText = "SYNTHETIC-PASTE-USER-DRAFT-613";
    private static readonly IntPtr Win = new IntPtr(0x2000);
    private const int Pid = 777;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private sealed class ImagePort : IRecoveryClipboardPort
    {
        internal ClipboardSnapshot Data = new ClipboardSnapshot(new Dictionary<uint, byte[]>
        {
            { 49152, new byte[] { 137, 80, 78, 71 } },
            { 49153, new byte[] { 0, 0, 0, 0 } },
            { 49154, new byte[] { 1, 0, 0, 0 } }
        }, new ClipboardBitmap(2, 2, 8, 32, new byte[16]));
        internal uint Sequence = 5;
        internal IntPtr Owner = new IntPtr(17);
        internal int Creates, Opens, Closes, Disposes, Publishes;
        internal bool LeaseActive, ClipboardOpen;
        internal Action AfterPublish;
        public IntPtr OwnerWindow => new IntPtr(99);
        public ClipboardStamp Stamp => new ClipboardStamp(Sequence, Owner);
        internal IRecoveryClipboardPort CreateLease()
        {
            Check(!LeaseActive && !ClipboardOpen, "Image clipboard created an overlapping native port.");
            Creates++; LeaseActive = true;
            return this;
        }
        public bool Open()
        {
            Check(LeaseActive && !ClipboardOpen, "Image clipboard opened an invalid or already-open lease.");
            Opens++; ClipboardOpen = true;
            return true;
        }
        public bool Close()
        {
            Check(LeaseActive && ClipboardOpen, "Image clipboard closed an unopened lease.");
            Closes++; ClipboardOpen = false;
            return true;
        }
        public ClipboardSnapshot Read() => Data;
        public void Publish(ClipboardSnapshot snapshot)
        {
            Data = snapshot; Sequence++; Owner = OwnerWindow; Publishes++;
            AfterPublish?.Invoke();
        }
        public void Dispose()
        {
            Check(LeaseActive && !ClipboardOpen, "Image clipboard disposed an open or already-disposed lease.");
            Disposes++; LeaseActive = false;
            if (Owner == OwnerWindow) Owner = IntPtr.Zero;
        }
    }
    private sealed class ImageKeys : IUiaKeySender
    {
        internal ImagePort Port;
        internal InputUiaProviderRegressionTests.FEl Input;
        internal int Calls;
        internal bool Ignore, Compete;
        public UiaKeySendResult Send(UiaKeyChord chord, IntPtr foreground)
        {
            Calls++;
            Check(chord == UiaKeyChord.Paste && foreground == Win, "Image paste emitted an unrelated key chord.");
            Check(Port.Publishes == 1 && Port.Data.Bitmap == null && Port.Data.Copy().Count == 1,
                "Image was restored before paste consumption or remained in the transient paste clipboard.");
            if (!Ignore) Input.Text = Encoding.Unicode.GetString(Port.Data.Copy()[13]).TrimEnd('\0');
            if (Compete)
            {
                Port.Data = ClipboardSnapshot.TextOnly("SYNTHETIC-COMPETITOR");
                Port.Sequence++; Port.Owner = new IntPtr(555);
            }
            return UiaKeySendResult.Sent;
        }
    }

    private static void ImagePasteFlows()
    {
        foreach (string mode in new[] { "verified", "ignored", "competitor", "cancelled", "focus-lost" })
        {
            using var rig = new InputUiaProviderRegressionTests.Rig(attach: false);
            rig.Input.Value = false; rig.Input.ReadOnly = null;
            var port = new ImagePort();
            ClipboardSnapshot image = port.Data;
            // Constructed on the host STA, first used on the provider's different owning STA.
            var clipboard = new RecoveryPasteClipboard(() => port.CreateLease(), () => { });
            var keys = new ImageKeys { Port = port, Input = rig.Input, Ignore = mode == "ignored", Compete = mode == "competitor" };
            var services = new UiaPasteServices(clipboard, keys, false, 2, TimeSpan.Zero, _ => { });
            UiaChatProvider provider = UiaChatProvider.Attach(rig.Desktop, rig.Tree, Win, Pid, rig.Origin,
                new UiaProviderOptions(TimeSpan.FromSeconds(2)), null, services);
            rig.Provider = provider;
            if (mode == "cancelled") provider.MutationAdmission = () => false;
            if (mode == "focus-lost") port.AfterPublish = () => { if (port.Publishes == 1) rig.Input.Focus = false; };
            UiaMutationGuard guard = rig.Guard(rig.Observe(), UiaMechanism.TextPatternClipboard);
            UiaWriteReceipt result = provider.Writers.Single(writer => writer.Mechanism == UiaMechanism.TextPatternClipboard).Write(guard, "", Payload);
            if (mode == "cancelled")
                Check(result.Status == UiaWriteStatus.Rejected && port.Publishes == 0 && keys.Calls == 0 && port.Data.MatchesExact(image),
                    "Cancelled image paste mutated clipboard or sent keys.");
            else if (mode == "focus-lost")
                Check(result.Status == UiaWriteStatus.Rejected && result.ClipboardRestored == true && keys.Calls == 0 &&
                    port.Publishes == 2 && port.Data.MatchesExact(image), "Pre-key focus loss lost image data or sent keys.");
            else
            {
                bool verified = mode == "verified";
                Check(result.Status == UiaWriteStatus.Attempted && result.ClipboardRestored == verified && keys.Calls == 1,
                    "Image paste was repeated or its restore outcome was misreported: " + mode);
                Check(port.Publishes == (verified ? 2 : 1), "Unverified/competitor image clipboard was restored: " + mode);
                if (verified) Check(port.Data.MatchesExact(image) && rig.Input.Text == Payload, "Verified paste lost bitmap/PNG/metadata.");
                else Check(provider.LastPaste.LeftForRecovery && !port.Data.MatchesExact(image), "Unrestored clipboard failure was hidden.");
            }
            Check(port.Opens == port.Closes && port.Disposes == port.Creates && !port.LeaseActive && !port.ClipboardOpen,
                "Image paste retained a created native port or successfully opened clipboard lock: " + mode);
            if (mode == "competitor")
                Check(port.Creates == 3 && port.Opens == 2, "Competitor restore did not dispose its stamp-only refusal port without opening the clipboard.");
            Check(rig.Send.Sets.Count == 0 && rig.Input.Sets.Count == 0, "Image clipboard integration invoked Send or ValuePattern.");
        }
    }

    private static bool Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return true; }
        return false;
    }

    // ---- Fakes ---------------------------------------------------------------------------------------------------

    private sealed class FClipboard : IUiaPasteClipboard
    {
        internal string Content = Original;
        internal UiaClipboardSaveStatus SaveStatus = UiaClipboardSaveStatus.Saved;
        internal bool SaveThrows, SetOk = true, SetThrows, RestoreOk = true, RestoreThrows;
        internal int Saves, Sets, Restores;
        internal readonly List<string> SetValues = new List<string>();
        internal Action SetHook;

        public UiaClipboardSave Save()
        {
            Saves++;
            if (SaveThrows) throw new IOException("Synthetic clipboard save fault.");
            if (SaveStatus != UiaClipboardSaveStatus.Saved) return new UiaClipboardSave(SaveStatus, null);
            return new UiaClipboardSave(UiaClipboardSaveStatus.Saved, new UiaClipboardSnapshot(Content));
        }

        public bool TrySetText(string text)
        {
            Sets++;
            SetValues.Add(text);
            if (SetThrows) throw new IOException("Synthetic clipboard set fault.");
            if (!SetOk) return false;
            Content = text;
            SetHook?.Invoke();
            return true;
        }

        public bool Restore(UiaClipboardSnapshot snapshot)
        {
            Restores++;
            if (RestoreThrows) throw new IOException("Synthetic clipboard restore fault.");
            if (!RestoreOk) return false;
            Content = snapshot.Text;
            return true;
        }
    }

    private sealed class FKeys : IUiaKeySender
    {
        internal InputUiaProviderRegressionTests.FEl Input;
        internal FClipboard Clip;
        internal readonly List<UiaKeyChord> Sent = new List<UiaKeyChord>();
        internal readonly List<IntPtr> Foregrounds = new List<IntPtr>();
        internal UiaKeySendResult PasteResult = UiaKeySendResult.Sent, SelectAllResult = UiaKeySendResult.Sent, DeleteResult = UiaKeySendResult.Sent;
        internal bool Throw, IgnorePaste, IgnoreDelete, Defer;
        internal Func<string, string> PasteTransform;
        internal Action<UiaKeyChord> Hook;
        internal ManualResetEventSlim Block;
        private bool selected;
        private string pending;

        public UiaKeySendResult Send(UiaKeyChord chord, IntPtr expectedForeground)
        {
            Sent.Add(chord);
            Foregrounds.Add(expectedForeground);
            Hook?.Invoke(chord);
            Block?.Wait();
            if (Throw) throw new IOException("Synthetic key fault.");
            UiaKeySendResult result = chord == UiaKeyChord.Paste ? PasteResult : chord == UiaKeyChord.SelectAll ? SelectAllResult : DeleteResult;
            if (result == UiaKeySendResult.NotSent) return result;
            switch (chord)
            {
                case UiaKeyChord.Paste:
                    if (IgnorePaste) break;
                    string text = PasteTransform != null ? PasteTransform(Clip.Content ?? "") : Clip.Content ?? "";
                    if (Defer) pending = text; else Input.Text = text;
                    break;
                case UiaKeyChord.SelectAll:
                    selected = true;
                    break;
                case UiaKeyChord.Delete:
                    if (!IgnoreDelete && selected) Input.Text = "";
                    selected = false;
                    break;
            }
            return result;
        }

        internal void ApplyPending()
        {
            if (pending == null) return;
            Input.Text = pending;
            pending = null;
        }
    }

    // Types into the fake composer. Mode: "normal" (all text appears at once), "ignore" (nothing appears), "progress" (a prefix appears,
    // the rest on the next sleep), "diverge" (some other text appears), "notsent", "uncertain" (nothing typed), "throw".
    private sealed class FTyper : IUiaTextTyper
    {
        internal InputUiaProviderRegressionTests.FEl Input;
        internal string Mode = "normal", Baseline = "";
        internal int Calls;
        internal readonly List<string> Typed = new List<string>();
        internal readonly List<IntPtr> Foregrounds = new List<IntPtr>();
        private string rest;
        public UiaKeySendResult Type(string text, IntPtr expectedForeground)
        {
            Calls++; Typed.Add(text); Foregrounds.Add(expectedForeground);
            switch (Mode)
            {
                case "notsent": return UiaKeySendResult.NotSent;
                case "uncertain": return UiaKeySendResult.Uncertain;
                case "throw": throw new IOException("Synthetic typing fault.");
                case "ignore": return UiaKeySendResult.Sent;
                case "diverge": Input.Text = "SYNTHETIC-SOMETHING-ELSE"; return UiaKeySendResult.Sent;
                case "progress":
                    Input.Text = Baseline + text.Substring(0, text.Length / 2);
                    rest = Baseline + text;
                    return UiaKeySendResult.Sent;
                default: Input.Text = Baseline + text; return UiaKeySendResult.Sent;
            }
        }
        internal void Advance() { if (rest != null) { Input.Text = rest; rest = null; } }
    }

    private sealed class World : IDisposable
    {
        internal FTyper Typer;
        internal readonly InputUiaProviderRegressionTests.Rig Rig;
        internal readonly FClipboard Clip = new FClipboard();
        internal readonly FKeys Keys = new FKeys();
        internal readonly UiaPasteServices Services;
        internal UiaChatProvider Provider;
        internal int Sleeps;
        internal int DeferAtSleep;

        internal World(bool persistent = false, int timeoutMs = 2000, bool textOnly = true, int verifyAttempts = 3, string clipboard = Original, bool typer = false)
        {
            Rig = new InputUiaProviderRegressionTests.Rig(attach: false);
            if (textOnly)
            {
                Rig.Input.Value = false;
                Rig.Input.ReadOnly = null;
            }
            Clip.Content = clipboard;
            Keys.Input = Rig.Input;
            Keys.Clip = Clip;
            if (typer) Typer = new FTyper { Input = Rig.Input };
            Services = new UiaPasteServices(Clip, Keys, persistent, verifyAttempts, TimeSpan.Zero, d =>
            {
                Sleeps++;
                if (DeferAtSleep > 0 && Sleeps == DeferAtSleep) Keys.ApplyPending();
                Typer?.Advance();
            }, Typer);
            Provider = UiaChatProvider.Attach(Rig.Desktop, Rig.Tree, Win, Pid, Rig.Origin, new UiaProviderOptions(TimeSpan.FromMilliseconds(timeoutMs)), null, Services);
            Rig.Provider = Provider;
        }

        internal IUiaDraftWriter PasteWriter => Provider.Writers.Single(w => w.Mechanism == UiaMechanism.TextPatternClipboard);

        internal UiaWriteReceipt Write(string payload = Payload, string baseline = "", UiaMechanism mechanism = UiaMechanism.TextPatternClipboard, Action afterObserve = null)
        {
            UiaComposerObservation obs = Rig.Observe();
            UiaMutationGuard guard = Rig.Guard(obs, mechanism);
            afterObserve?.Invoke();
            return PasteWriter.Write(guard, baseline, payload);
        }

        internal bool Untouched => Clip.Saves == 0 && Clip.Sets == 0 && Clip.Restores == 0 && Keys.Sent.Count == 0 && Rig.Input.Sets.Count == 0 && Rig.Send.Sets.Count == 0;

        public void Dispose() => Rig.Dispose();
    }

    private static UiaSmokeResult RunSmoke(World w, int waitSeconds = 0, Action<int> onPause = null, UiaPasteServices services = null, bool noServices = false)
    {
        long[] time = new long[1];
        int pauses = 0;
        return UiaSmokeRunner.Run(new UiaSmokeOptions(Win, Pid, waitSeconds, 2000), w.Rig.Desktop, w.Rig.Tree,
            d => { pauses++; time[0] += (long)d.TotalMilliseconds; onPause?.Invoke(pauses); }, () => time[0], null,
            noServices ? null : services ?? w.Services);
    }

    private static string FindRoot()
    {
        string directory = AppDomain.CurrentDomain.BaseDirectory;
        while (directory != null && !File.Exists(Path.Combine(directory, "VsCopilotChatVoice.slnx")))
            directory = Path.GetDirectoryName(directory.TrimEnd('\\'));
        if (directory == null) throw new InvalidOperationException("Repository root was not found.");
        return directory;
    }

    private static void CheckJson(UiaSmokeResult r, params string[] secrets)
    {
        string json = r.ToJson();
        Check(json.StartsWith("{\"smoke\":\"voice-insertion\"", StringComparison.Ordinal) && json.EndsWith("}", StringComparison.Ordinal), "JSON shape wrong.");
        Check(json.IndexOf('\n') < 0 && json.IndexOf('\r') < 0, "JSON is not one line.");
        Check(json.Contains("\"sendInvoked\":false") && json.Contains("\"atomicNoOverwrite\":false") && !json.Contains("\"sendInvoked\":true") && !json.Contains("\"atomicNoOverwrite\":true"), "JSON claims send or atomicity.");
        Check(!json.Contains(UiaSmokeOptions.FixedText) && !json.Contains(Original) && !json.Contains(Payload) && !json.Contains(UserText), "JSON carries draft or clipboard text.");
        foreach (string secret in secrets) Check(!json.Contains(secret), "JSON carries content: " + secret);
    }

    // ---- Contracts ----------------------------------------------------------------------------------------------

    private static void Contracts()
    {
        var clip = new FClipboard();
        var keys = new FKeys();
        Check(Throws<ArgumentNullException>(() => new UiaPasteServices(null, keys)), "Null clipboard accepted.");
        Check(Throws<ArgumentNullException>(() => new UiaPasteServices(clip, null)), "Null key sender accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaPasteServices(clip, keys, false, 0)), "Zero verify attempts accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaPasteServices(clip, keys, false, 41)), "Unbounded verify attempts accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaPasteServices(clip, keys, false, 3, TimeSpan.FromMilliseconds(-1))), "Negative verify interval accepted.");
        Check(Throws<ArgumentOutOfRangeException>(() => new UiaPasteServices(clip, keys, false, 3, TimeSpan.FromMilliseconds(251))), "Unbounded verify interval accepted.");
        var d = new UiaPasteServices(clip, keys);
        Check(!d.PersistentClipboardRecovery && d.VerifyAttempts == 10 && d.VerifyInterval == TimeSpan.FromMilliseconds(50) && d.Sleep != null, "Paste services defaults wrong.");
        Check(new UiaPasteServices(clip, keys, true).PersistentClipboardRecovery, "Persistent mode not honored.");
        Check(Throws<ArgumentException>(() => new UiaClipboardSave(UiaClipboardSaveStatus.Saved, null)), "A saved clipboard without a snapshot accepted.");
        Check(new UiaClipboardSave(UiaClipboardSaveStatus.UnsupportedFormats, null).Snapshot == null, "Unsupported save has a snapshot.");
        Check(new UiaClipboardSnapshot(null).Text == null && new UiaClipboardSnapshot("x").Text == "x", "Snapshot text wrong.");

        // There is no Enter chord, so Send cannot be pressed through this layer. CaretToEnd (Ctrl+End) only moves the caret to the end of
        // the draft (and clears a selection) so dictation can append; it changes no text.
        Check(Enum.GetNames(typeof(UiaKeyChord)).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { "CaretToEnd", "Delete", "Paste", "SelectAll" }), "The chord set changed.");
        Check(Enum.GetNames(typeof(UiaKeySendResult)).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { "NotSent", "Sent", "Uncertain" }), "The key result set changed.");
        Check(typeof(IUiaKeySender).GetMethods().Select(m => m.Name).SequenceEqual(new[] { "Send" }), "The key sender exposes more than Send.");
        Check(typeof(IUiaPasteClipboard).GetMethods().Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal).SequenceEqual(new[] { "Restore", "Save" }), "The paste clipboard shape changed.");
        Check(typeof(ICommitClipboard).IsAssignableFrom(typeof(IUiaPasteClipboard)), "The paste clipboard no longer reuses ICommitClipboard.");
        Check(typeof(IUiaDraftWriter).IsAssignableFrom(typeof(UiaChatProvider).GetNestedTypes(BindingFlags.NonPublic).Single(t => t.Name == "ClipboardPasteWriter")), "The paste writer is missing.");
        foreach (string name in new[] { "DraftNotEmpty", "PayloadInvalid", "ClipboardUnsupportedFormats", "ClipboardBusy", "ClipboardFailed", "KeySendFailed" })
            Check(Enum.GetNames(typeof(UiaProviderRefusal)).Contains(name), "Missing refusal " + name);
        Check(Enum.GetNames(typeof(UiaCapabilityKind)).Contains("BestEffortClipboardPaste"), "Missing capability kind.");

        // Default-off: no services means the provider's clipboard mechanism refuses and nothing exists to touch.
        using (var rig = new InputUiaProviderRegressionTests.Rig())
        {
            IUiaDraftWriter w = rig.Provider.Writers.Single(x => x.Mechanism == UiaMechanism.TextPatternClipboard);
            Check(w.GetType().Name == "UnsupportedWriter" && !w.EnforcesMutationBoundaryGuard, "Without services the paste writer is not the refusing writer.");
            Check(!(w is IUiaBestEffortGuardWriter), "The refusing writer is admissible as best-effort.");
            UiaComposerObservation obs = rig.Observe();
            UiaWriteReceipt receipt = w.Write(rig.Guard(obs, UiaMechanism.TextPatternClipboard), "", Payload);
            Check(receipt.Status == UiaWriteStatus.Rejected && rig.Provider.LastRefusal == UiaProviderRefusal.NotSupported && rig.Input.Sets.Count == 0, "Default provider did not refuse NotSupported.");
        }
        using (var w = new World())
        {
            IUiaDraftWriter paste = w.PasteWriter;
            Check(paste.GetType().Name == "ClipboardPasteWriter" && !paste.EnforcesMutationBoundaryGuard, "The paste writer claims an enforced guard.");
            Check(paste is IUiaBestEffortGuardWriter b && b.PerformsBoundaryPreflight, "The paste writer is not a best-effort writer.");
            Check(w.Provider.Writers.Count == 3 && w.Provider.Writers.Single(x => x.Mechanism == UiaMechanism.SyntheticKeys).GetType().Name == "UnsupportedWriter", "Synthetic keys are no longer unsupported.");
            Check(Throws<ArgumentNullException>(() => paste.Write(null, "", Payload)), "Null guard accepted.");
            UiaMutationGuard guard = w.Rig.Guard(w.Rig.Observe(), UiaMechanism.TextPatternClipboard);
            Check(Throws<ArgumentNullException>(() => paste.Write(guard, null, Payload)), "Null baseline accepted.");
            Check(Throws<ArgumentException>(() => paste.Write(guard, "", "")), "Empty payload accepted.");
            Check(Throws<ArgumentException>(() => paste.Write(guard, "", null)), "Null payload accepted.");
            Check(w.Untouched, "A contract check touched the clipboard or keys.");
        }
    }

    // ---- Capability ---------------------------------------------------------------------------------------------

    private static void Capability()
    {
        using (var w = new World())
        {
            UiaCapabilityVerdict v = w.Provider.Probe();
            Check(v.Kind == UiaCapabilityKind.BestEffortClipboardPaste && v.ClipboardPaste == "Supported" && v.Refusal == UiaProviderRefusal.None, "A text-only input with services is not paste-capable.");
            Check(!v.ValuePatternSupported && v.TextPatternSupported && !v.TextReadOnlyKnown && v.TextReadOnly == null, "Text-only verdict facts wrong.");
            Check(v.Enabled == true && v.Focused == true && v.Foreground && v.DraftLength == 0 && v.SendButtons == 1, "Verdict state wrong.");
            Check(v.SyntheticKeys == "NotSupported" && !v.AtomicNoOverwrite && !v.SendInvoked, "Verdict constants wrong.");
            Check(w.Untouched, "Probe touched the clipboard, keys or the input.");
        }
        using (var w = new World())
        {
            w.Rig.Input.TextReadOnly = false;
            UiaCapabilityVerdict v = w.Provider.Probe();
            Check(v.TextReadOnlyKnown && v.TextReadOnly == false && v.ClipboardPaste == "Supported", "A control that says writable is not Supported.");
        }
        using (var w = new World())
        {
            w.Rig.Input.TextReadOnly = true;
            UiaCapabilityVerdict v = w.Provider.Probe();
            Check(v.TextReadOnlyKnown && v.TextReadOnly == true && v.ClipboardPaste == "Unavailable" && v.Kind == UiaCapabilityKind.ObserveOnly, "A read-only text input is paste-capable.");
        }
        Func<Action<World>, UiaCapabilityVerdict> probe = arrange => { using (var w = new World()) { arrange(w); UiaCapabilityVerdict v = w.Provider.Probe(); Check(w.Untouched, "A probe touched an effect."); return v; } };
        Check(probe(w => w.Rig.Input.EnabledValue = false).ClipboardPaste == "Unavailable", "A disabled input is paste-capable.");
        Check(probe(w => w.Rig.Tree.Buttons.Add(new InputUiaProviderRegressionTests.FEl { NameValue = "Stop", Key = "s" })).ClipboardPaste == "Unavailable", "A busy chat is paste-capable.");
        Check(probe(w => w.Rig.Tree.Inputs.Clear()).ClipboardPaste == "Unavailable", "A missing input is paste-capable.");
        Check(probe(w => w.Rig.Tree.Inputs.Add(new InputUiaProviderRegressionTests.FEl { Key = "rt-2", Value = false, ReadOnly = null })).ClipboardPaste == "Unavailable", "An ambiguous input is paste-capable.");
        Check(probe(w => w.Rig.Input.Stale = true).ClipboardPaste == "Unavailable", "A stale input is paste-capable.");
        Check(probe(w => w.Rig.Input.Complete = false).ClipboardPaste == "Unavailable", "An incomplete read is paste-capable.");
        Check(probe(w => w.Rig.Input.TextP = false).ClipboardPaste == "NotSupported", "An input without TextPattern is paste-capable.");
        UiaCapabilityVerdict both = probe(w => { w.Rig.Input.Value = true; w.Rig.Input.ReadOnly = false; });
        Check(both.Kind == UiaCapabilityKind.BestEffortValuePattern && both.ClipboardPaste == "Supported", "ValuePattern no longer ranks first.");
        UiaCapabilityVerdict readOnlyValue = probe(w => { w.Rig.Input.Value = true; w.Rig.Input.ReadOnly = true; });
        Check(readOnlyValue.Kind == UiaCapabilityKind.ObserveOnly && readOnlyValue.ClipboardPaste == "Unavailable", "A read-only value input is paste-capable.");

        // Without services the real finding stays visible and is never reported as paste-capable.
        using (var rig = new InputUiaProviderRegressionTests.Rig(attach: false))
        {
            rig.Input.Value = false;
            rig.Input.ReadOnly = null;
            rig.Provider = UiaChatProvider.Attach(rig.Desktop, rig.Tree, Win, Pid, rig.Origin);
            UiaCapabilityVerdict v = rig.Provider.Probe();
            Check(v.ClipboardPaste == "NotSupported" && v.Kind == UiaCapabilityKind.ObserveOnly && v.TextPatternSupported && !v.ValuePatternSupported, "A provider without services reports paste support.");
        }
    }

    // ---- Adapter selection --------------------------------------------------------------------------------------

    private static UiaDraftHelper Helper(World w, bool accept = true) => w.Rig.Helper(accept, 3);

    private static bool TryAppend(UiaDraftHelper helper, string text, out DraftInsertStatus status, out bool uncertain)
    {
        uncertain = false;
        status = DraftInsertStatus.Failed;
        try
        {
            status = ExternalDraftContract.Append(helper.NewRequest(text), helper).Status;
            return true;
        }
        catch (InvalidDataException) { uncertain = true; return false; }
    }

    private static void AdapterSelection()
    {
        // The live finding: a text-only input used to refuse PromptReadOnly. With the paste mechanism the refusal is the honest guard one.
        using (var w = new World())
        {
            UiaDraftHelper strict = Helper(w, accept: false);
            UiaBeginResult begin = strict.Begin(Guid.NewGuid(), w.Rig.Origin);
            Check(!begin.Accepted && begin.Reason == UiaRefusal.MutationGuardUnavailable, "Default adapter options admitted paste or refused PromptReadOnly: " + begin.Reason);
            Check(!strict.LastReport.BestEffortGuard && !strict.LastReport.ClaimsAtomicNoOverwrite && w.Untouched, "The default refusal touched an effect or claimed atomicity.");
        }
        using (var w = new World())
        {
            UiaDraftHelper helper = Helper(w);
            Guid id = Guid.NewGuid();
            UiaBeginResult begin = helper.Begin(id, w.Rig.Origin);
            Check(begin.Accepted && begin.Mechanism == UiaMechanism.TextPatternClipboard && !begin.DraftHasText, "Best-effort Begin did not choose the paste mechanism: " + begin.Reason);
            Check(helper.LastReport.BestEffortGuard && !helper.LastReport.ClaimsAtomicNoOverwrite && w.Untouched, "Begin touched an effect or claimed atomicity.");
            helper.End(id);
        }
        using (var w = new World())
        {
            w.Rig.Input.TextReadOnly = true;
            UiaBeginResult begin = Helper(w).Begin(Guid.NewGuid(), w.Rig.Origin);
            Check(!begin.Accepted && begin.Reason == UiaRefusal.PromptReadOnly && w.Untouched, "A read-only text input was admitted.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UserText;
            UiaBeginResult begin = Helper(w).Begin(Guid.NewGuid(), w.Rig.Origin);
            Check(!begin.Accepted && begin.Reason == UiaRefusal.DraftNotEmpty && w.Untouched && w.Rig.Input.Text == UserText, "A non-empty draft was admitted for paste.");
        }
        using (var rig = new InputUiaProviderRegressionTests.Rig(attach: false))
        {
            rig.Input.Value = false;
            rig.Input.ReadOnly = null;
            rig.Provider = UiaChatProvider.Attach(rig.Desktop, rig.Tree, Win, Pid, rig.Origin);
            UiaBeginResult begin = rig.Helper().Begin(Guid.NewGuid(), rig.Origin);
            Check(!begin.Accepted && begin.Reason != UiaRefusal.PromptReadOnly && rig.Input.Sets.Count == 0, "A provider without services was admitted: " + begin.Reason);
        }
        using (var w = new World())
        {
            w.Rig.Input.CaretEnd = false;
            Check(Helper(w).Begin(Guid.NewGuid(), w.Rig.Origin).Reason == UiaRefusal.CaretNotAtEnd && w.Untouched, "A mid-text caret was admitted.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Selection = true;
            Check(Helper(w).Begin(Guid.NewGuid(), w.Rig.Origin).Reason == UiaRefusal.SelectionActive && w.Untouched, "An active selection was admitted.");
        }
    }

    // ---- End to end success -------------------------------------------------------------------------------------

    private static void Success()
    {
        foreach (string original in new[] { Original, null, "" })
        {
            using (var w = new World(clipboard: original))
            {
                UiaDraftHelper helper = Helper(w);
                Guid id = Guid.NewGuid();
                Check(helper.Begin(id, w.Rig.Origin).Accepted, "Begin refused.");
                bool ok = TryAppend(helper, Payload, out DraftInsertStatus status, out bool uncertain);
                Check(ok && status == DraftInsertStatus.Inserted && !uncertain, "Paste insertion failed: " + helper.LastReport.Reason);
                Check(w.Rig.Input.Text == Payload && w.Rig.Input.Sets.Count == 0, "The draft is not exactly the payload, or ValuePattern wrote.");
                Check(w.Clip.Content == original, "The clipboard was not restored.");
                Check(w.Clip.Saves == 1 && w.Clip.Sets == 1 && w.Clip.Restores == 1 && w.Clip.SetValues.SequenceEqual(new[] { Payload }), "Clipboard call sequence wrong.");
                Check(w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }) && w.Keys.Foregrounds.All(f => f == Win), "Only Ctrl+V to the expected window may be sent.");
                UiaInsertionReport report = helper.LastReport;
                Check(report.BestEffortGuard && !report.ClaimsAtomicNoOverwrite && report.MutationAttempted && report.Mechanism == UiaMechanism.TextPatternClipboard && report.ClipboardRestored == true, "Report is not honest.");
                UiaPasteReport paste = w.Provider.LastPaste;
                Check(paste.Stage == "Done" && paste.ClipboardSaved && paste.ClipboardChanged && paste.KeysSent && !paste.KeysUncertain && paste.DraftVerified == true && paste.ClipboardRestored == true && !paste.LeftForRecovery, "Paste report wrong.");
                Check(helper.VerifyAppended(w.Rig.Origin, Payload) == true, "Independent read-back failed.");
                Check(w.Rig.Send.Sets.Count == 0 && !helper.SendEnabled && helper.Send(w.Rig.Origin) == SendStatus.Rejected, "Send was not refused.");
                Check(w.Sleeps == 0, "A first-read success polled.");
                helper.End(id);
            }
        }
        using (var w = new World(persistent: true))
        {
            UiaDraftHelper helper = Helper(w);
            Check(helper.Begin(Guid.NewGuid(), w.Rig.Origin).Accepted, "Begin refused.");
            Check(TryAppend(helper, Payload, out DraftInsertStatus status, out _) && status == DraftInsertStatus.Inserted, "Persistent paste failed.");
            Check(w.Clip.Content == Payload && w.Clip.Restores == 0, "Persistent mode restored the clipboard.");
            UiaPasteReport paste = w.Provider.LastPaste;
            Check(paste.ClipboardRestored == false && paste.LeftForRecovery && paste.DraftVerified == true && helper.LastReport.ClipboardRestored == false, "Persistent mode report wrong.");
        }
        using (var w = new World())
        {
            string multi = "line one\r\nline two with unicode \u00e9\u4e2d";
            UiaDraftHelper helper = Helper(w);
            Check(helper.Begin(Guid.NewGuid(), w.Rig.Origin).Accepted && TryAppend(helper, multi, out DraftInsertStatus status, out _) && status == DraftInsertStatus.Inserted && w.Rig.Input.Text == multi, "A multi-line unicode payload was not pasted exactly.");
        }
        using (var w = new World(verifyAttempts: 5))
        {
            // The paste lands only after two polls: bounded polling accepts it without sending a second chord.
            w.Keys.Defer = true;
            w.DeferAtSleep = 2;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Attempted && receipt.ClipboardRestored == true && w.Rig.Input.Text == Payload, "A late paste was not verified.");
            Check(w.Sleeps == 2 && w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }) && w.Clip.Content == Original, "Late paste polling wrong: " + w.Sleeps);
        }
    }

    // ---- Writer refusals ----------------------------------------------------------------------------------------

    private static void Refusals()
    {
        // Before any effect: the clipboard and keys are never touched.
        Action<string, Action<World>, UiaProviderRefusal> early = (name, arrange, expected) =>
        {
            using (var w = new World())
            {
                UiaMutationGuard guard = w.Rig.Guard(w.Rig.Observe(), UiaMechanism.TextPatternClipboard);
                arrange(w);
                UiaWriteReceipt receipt = w.PasteWriter.Write(guard, "", Payload);
                Check(receipt.Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == expected, name + " refused with " + w.Provider.LastRefusal + " / " + receipt.Status);
                Check(w.Untouched, name + " touched an effect.");
            }
        };
        // The guard is frozen before the change, so the change must be caught by the same-job preflight.
        Action<string, Action<World>, UiaProviderRefusal> late = (name, arrange, expected) =>
        {
            using (var w = new World())
            {
                UiaWriteReceipt receipt = w.Write(afterObserve: () => arrange(w));
                Check(receipt.Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == expected, name + " refused with " + w.Provider.LastRefusal + " / " + receipt.Status);
                Check(w.Untouched, name + " touched an effect.");
            }
        };
        early("Focus lost", w => w.Rig.Input.Focus = false, UiaProviderRefusal.NotFocused);
        early("Foreground changed", w => w.Rig.Desktop.Foreground = new IntPtr(0x3000), UiaProviderRefusal.ForegroundChanged);
        early("Disabled input", w => w.Rig.Input.EnabledValue = false, UiaProviderRefusal.NotEnabled);
        early("Read-only text", w => w.Rig.Input.TextReadOnly = true, UiaProviderRefusal.ReadOnly);
        early("Busy chat", w => w.Rig.Tree.Buttons.Add(new InputUiaProviderRegressionTests.FEl { NameValue = "Stop", Key = "s" }), UiaProviderRefusal.ChatBusy);
        early("Incomplete read", w => w.Rig.Input.Complete = false, UiaProviderRefusal.TextIncomplete);
        early("Missing text pattern", w => { w.Rig.Input.TextP = false; w.Rig.Input.Value = true; w.Rig.Input.ReadOnly = false; }, UiaProviderRefusal.NoReadablePattern);
        early("Second input", w => w.Rig.Tree.Inputs.Add(new InputUiaProviderRegressionTests.FEl { Key = "rt-2", Value = false, ReadOnly = null }), UiaProviderRefusal.ElementAmbiguous);
        early("Replaced element", w => w.Rig.Tree.Inputs[0] = new InputUiaProviderRegressionTests.FEl { Key = "rt-9", Value = false, ReadOnly = null }, UiaProviderRefusal.ElementAmbiguous);
        early("Wrong owner pid", w => w.Rig.Desktop.Owners[Win] = Pid + 1, UiaProviderRefusal.OwnerPidMismatch);
        early("Process restarted", w => w.Rig.Desktop.Ticks[Pid] = 1, UiaProviderRefusal.OwnerProcessChanged);
        early("Window gone", w => w.Rig.Desktop.Owners.Clear(), UiaProviderRefusal.WindowGone);
        early("Search fault", w => w.Rig.Tree.Throw = true, UiaProviderRefusal.ReadFailed);
        late("Draft changed", w => w.Rig.Input.Text = UserText, UiaProviderRefusal.RevisionChanged);
        late("Focus lost late", w => w.Rig.Input.Focus = false, UiaProviderRefusal.NotFocused);

        using (var w = new World())
        {
            w.Rig.Observe();
            w.Rig.Input.Stale = true;
            UiaWriteReceipt receipt = w.PasteWriter.Write(new UiaMutationGuard(UiaMechanism.TextPatternClipboard, w.Rig.Origin, Guid.NewGuid(), Pid, 5555, Win, "x", 1), "", Payload);
            Check(receipt.Status == UiaWriteStatus.Rejected && w.Untouched, "A stale element or foreign guard pasted.");
        }

        using (var w = new World())
        {
            UiaWriteReceipt receipt = w.Write(mechanism: UiaMechanism.ValuePattern);
            Check(receipt.Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.NotSupported && w.Untouched, "A wrong-mechanism guard pasted.");
        }
        using (var w = new World())
        {
            UiaWriteReceipt receipt = w.Write(baseline: UserText);
            Check(receipt.Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.DraftNotEmpty && w.Untouched, "Paste was admitted for a non-empty baseline.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UserText;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.BaselineChanged && w.Untouched && w.Rig.Input.Text == UserText, "A non-empty live draft was pasted into.");
        }
        using (var w = new World())
        {
            Check(w.Write("a\0b").Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.PayloadInvalid && w.Untouched, "A NUL payload was pasted.");
            Check(w.Write(new string('x', 20001)).Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.PayloadInvalid && w.Untouched, "An oversized payload was pasted.");
        }
        using (var w = new World())
        {
            UiaComposerObservation obs = w.Rig.Observe();
            var other = new CommitOrigin(Guid.NewGuid(), "someone-else", Guid.NewGuid());
            var guard = new UiaMutationGuard(UiaMechanism.TextPatternClipboard, other, obs.InstanceId, obs.ProcessId, obs.ProcessStartTicks, obs.Window, obs.PromptId, obs.Revision);
            Check(w.PasteWriter.Write(guard, "", Payload).Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.IdentityMismatch && w.Untouched, "A foreign origin pasted.");
        }
        using (var w = new World())
        {
            UiaComposerObservation obs = w.Rig.Observe();
            var guard = new UiaMutationGuard(UiaMechanism.TextPatternClipboard, w.Rig.Origin, obs.InstanceId, obs.ProcessId, obs.ProcessStartTicks, new IntPtr(0x9999), obs.PromptId, obs.Revision);
            Check(w.PasteWriter.Write(guard, "", Payload).Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.IdentityMismatch && w.Untouched, "A foreign window guard pasted.");
        }
        using (var w = new World())
        {
            UiaComposerObservation obs = w.Rig.Observe();
            var guard = new UiaMutationGuard(UiaMechanism.TextPatternClipboard, w.Rig.Origin, Guid.NewGuid(), obs.ProcessId, obs.ProcessStartTicks, obs.Window, obs.PromptId, obs.Revision);
            Check(w.PasteWriter.Write(guard, "", Payload).Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.IdentityMismatch && w.Untouched, "A foreign instance guard pasted.");
        }
    }

    // ---- Typing fallback ----------------------------------------------------------------------------------------

    private static void TypingFallback()
    {
        // A clipboard that cannot be saved (or is busy) is never touched: the text is typed, and only into the verified composer.
        foreach (UiaClipboardSaveStatus status in new[] { UiaClipboardSaveStatus.UnsupportedFormats, UiaClipboardSaveStatus.Busy })
            using (var w = new World(typer: true))
            {
                w.Clip.SaveStatus = status;
                UiaWriteReceipt receipt = w.Write();
                Check(receipt.Status == UiaWriteStatus.Attempted && receipt.ClipboardRestored == true && w.Provider.LastRefusal == UiaProviderRefusal.None, status + " was not typed: " + w.Provider.LastRefusal);
                Check(w.Typer.Calls == 1 && w.Typer.Typed[0] == Payload && w.Typer.Foregrounds[0] == Win && w.Rig.Input.Text == Payload, status + " typed the wrong text or into the wrong window.");
                Check(w.Clip.Saves == 1 && w.Clip.Sets == 0 && w.Clip.Restores == 0 && w.Clip.Content == Original && w.Keys.Sent.Count == 0 && w.Rig.Send.Sets.Count == 0 && w.Rig.Input.Sets.Count == 0,
                    status + " touched the clipboard, pressed a chord or used Send/ValuePattern.");
                UiaPasteReport p = w.Provider.LastPaste;
                Check(p.TypedFallback && p.Stage == "Done" && p.DraftVerified == true && p.KeysSent && !p.ClipboardChanged && !p.LeftForRecovery, status + " typing report wrong.");
            }
        // Save failures stay refusals: only the two unusable-clipboard cases fall back to typing.
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.Failed;
            Check(w.Write().Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.ClipboardFailed && w.Typer.Calls == 0 && !w.Provider.LastPaste.TypedFallback, "A failed save fell back to typing.");
        }
        // A supported clipboard keeps using the paste, never typing.
        using (var w = new World(typer: true))
        {
            Check(w.Write().Status == UiaWriteStatus.Attempted && w.Typer.Calls == 0 && w.Keys.Sent.Contains(UiaKeyChord.Paste) && w.Rig.Input.Text == Payload, "A supported clipboard was typed instead of pasted.");
        }
        // Without a typer the old behaviour is unchanged (covered by ClipboardAndKeys); text that cannot be typed safely is refused with
        // the clipboard reason and nothing is typed.
        foreach (string bad in new[] { "line one" + Environment.NewLine + "line two", "tab\there", "bell\u0007", "nul\0", "lone \uD83D surrogate", new string('x', 1001) })
            using (var w = new World(typer: true))
            {
                w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats;
                Check(w.Write(bad).Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == (bad.Contains("\0") ? UiaProviderRefusal.PayloadInvalid : UiaProviderRefusal.ClipboardUnsupportedFormats) &&
                    w.Typer.Calls == 0 && w.Rig.Input.Text == "" && w.Keys.Sent.Count == 0 && w.Clip.Sets == 0, "Untypeable text was typed or the wrong refusal was given.");
            }
        Check(UiaTextTyping.IsTypeable("caf\u00E9 \u6F22\u5B57 \uD83D\uDE00 ok") && !UiaTextTyping.IsTypeable("") && !UiaTextTyping.IsTypeable(null) &&
            UiaTextTyping.IsTypeable(new string('x', 1000)) && !UiaTextTyping.IsTypeable(new string('x', 1001)) && !UiaTextTyping.IsTypeable("a\u0085b") && !UiaTextTyping.IsTypeable("a\u007Fb"),
            "The typeable-text rule changed.");

        // Nothing is typed when the window state changed, the draft changed, or the owner cancelled.
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats;
            w.Provider.MutationAdmission = () => false;
            Check(w.Write().Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.Cancelled && w.Typer.Calls == 0 && w.Rig.Input.Text == "", "A cancelled owner still typed.");
        }
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats;
            Check(w.Write(afterObserve: () => w.Rig.Input.Focus = false).Status == UiaWriteStatus.Rejected && w.Typer.Calls == 0, "Typing happened without composer focus.");
        }
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats;
            Check(w.Write(afterObserve: () => w.Rig.Desktop.Foreground = new IntPtr(0x3000)).Status == UiaWriteStatus.Rejected && w.Typer.Calls == 0, "Typing happened with another foreground window.");
        }
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats;
            Check(w.Write(afterObserve: () => w.Rig.Input.Text = UserText).Status == UiaWriteStatus.Rejected && w.Typer.Calls == 0 && w.Rig.Input.Text == UserText, "Typing happened over a draft that changed.");
        }

        // Typer outcomes.
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats; w.Typer.Mode = "notsent";
            Check(w.Write().Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.KeySendFailed && w.Rig.Input.Text == "" && !w.Provider.LastPaste.LeftForRecovery, "A typing that sent nothing was not a clean refusal.");
        }
        foreach (string mode in new[] { "uncertain", "throw" })
            using (var w = new World(typer: true))
            {
                w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats; w.Typer.Mode = mode;
                Check(w.Write().Status == UiaWriteStatus.Uncertain && w.Provider.LastPaste.LeftForRecovery && w.Provider.LastPaste.DraftVerified != true, "Uncertain typing was not reported uncertain: " + mode);
            }
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats; w.Typer.Mode = "ignore";
            Check(w.Write().Status == UiaWriteStatus.Attempted && w.Typer.Calls == 1 && w.Provider.LastPaste.LeftForRecovery && w.Provider.LastPaste.DraftVerified != true && w.Rig.Input.Text == "", "Typing that never arrived was reported as inserted, or typed again.");
        }
        using (var w = new World(typer: true))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats; w.Typer.Mode = "diverge";
            Check(w.Write().Status == UiaWriteStatus.Attempted && w.Typer.Calls == 1 && w.Provider.LastPaste.LeftForRecovery && w.Provider.LastPaste.DraftVerified != true, "Diverging text was accepted or retried.");
        }
        // Text that arrives gradually (a growing prefix) is waited for, then verified exactly.
        using (var w = new World(typer: true, verifyAttempts: 3))
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats; w.Typer.Mode = "progress";
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Attempted && w.Provider.LastPaste.DraftVerified == true && !w.Provider.LastPaste.LeftForRecovery && w.Rig.Input.Text == Payload && w.Typer.Calls == 1 && w.Sleeps >= 1,
                "Gradually arriving text was not verified: " + w.Provider.LastPaste.Stage);
        }
    }

    // ---- Clipboard and key branches ----------------------------------------------------------------------------

    private static void ClipboardAndKeys()
    {
        // Unsupported formats, busy, failed: refused before anything is changed.
        foreach (var pair in new[]
        {
            Tuple.Create(UiaClipboardSaveStatus.UnsupportedFormats, UiaProviderRefusal.ClipboardUnsupportedFormats),
            Tuple.Create(UiaClipboardSaveStatus.Busy, UiaProviderRefusal.ClipboardBusy),
            Tuple.Create(UiaClipboardSaveStatus.Failed, UiaProviderRefusal.ClipboardFailed),
        })
        {
            using (var w = new World())
            {
                w.Clip.SaveStatus = pair.Item1;
                UiaWriteReceipt receipt = w.Write();
                Check(receipt.Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == pair.Item2, pair.Item1 + " refused with " + w.Provider.LastRefusal);
                Check(w.Clip.Saves == 1 && w.Clip.Sets == 0 && w.Clip.Restores == 0 && w.Keys.Sent.Count == 0 && w.Rig.Input.Text == "" && w.Clip.Content == Original, pair.Item1 + " changed something.");
                UiaPasteReport p = w.Provider.LastPaste;
                Check(p.Stage == "ClipboardSave" && !p.ClipboardSaved && !p.ClipboardChanged && !p.KeysSent && !p.LeftForRecovery && p.Refusal == pair.Item2, pair.Item1 + " report wrong.");
            }
        }
        using (var w = new World())
        {
            w.Clip.SaveThrows = true;
            Check(w.Write().Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.ClipboardFailed && w.Clip.Sets == 0 && w.Keys.Sent.Count == 0, "A save fault pasted.");
        }

        // A set that fails: the clipboard is put back and no key is sent.
        foreach (bool throws in new[] { false, true })
        {
            using (var w = new World())
            {
                if (throws) w.Clip.SetThrows = true; else w.Clip.SetOk = false;
                UiaWriteReceipt receipt = w.Write();
                Check(receipt.Status == UiaWriteStatus.Rejected && receipt.ClipboardRestored == true && w.Provider.LastRefusal == UiaProviderRefusal.ClipboardFailed, "A failed set was not a clean refusal.");
                Check(w.Keys.Sent.Count == 0 && w.Clip.Restores == 1 && w.Clip.Content == Original && w.Rig.Input.Text == "", "A failed set sent keys or kept the clipboard.");
                UiaPasteReport p = w.Provider.LastPaste;
                Check(p.Stage == "ClipboardSet" && p.ClipboardSaved && p.ClipboardChanged && p.ClipboardRestored == true && !p.LeftForRecovery, "A failed set report wrong.");
            }
        }
        using (var w = new World())
        {
            w.Clip.SetOk = false;
            w.Clip.RestoreOk = false;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Rejected && receipt.ClipboardRestored == false && w.Provider.LastPaste.LeftForRecovery, "A failed set with a failed restore was hidden.");
        }

        // Focus or the draft changes while the clipboard is being prepared: the recheck refuses and restores.
        using (var w = new World())
        {
            w.Clip.SetHook = () => w.Rig.Input.Focus = false;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Rejected && receipt.ClipboardRestored == true && w.Provider.LastRefusal == UiaProviderRefusal.NotFocused, "Focus lost during staging pasted.");
            Check(w.Keys.Sent.Count == 0 && w.Clip.Content == Original && w.Provider.LastPaste.Stage == "Recheck", "Focus lost during staging sent keys.");
        }
        using (var w = new World())
        {
            w.Clip.SetHook = () => w.Rig.Desktop.Foreground = new IntPtr(0x3000);
            Check(w.Write().Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.ForegroundChanged && w.Keys.Sent.Count == 0 && w.Clip.Content == Original, "A foreground change during staging pasted.");
        }
        using (var w = new World())
        {
            w.Clip.SetHook = () => w.Rig.Input.Text = UserText;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Rejected && w.Provider.LastRefusal == UiaProviderRefusal.RevisionChanged && w.Keys.Sent.Count == 0 && w.Rig.Input.Text == UserText && w.Clip.Content == Original, "A draft edit during staging was overwritten.");
        }
        using (var w = new World())
        {
            w.Clip.SetHook = () => w.Rig.Input.Focus = false;
            w.Clip.RestoreOk = false;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Rejected && receipt.ClipboardRestored == false && w.Provider.LastPaste.LeftForRecovery, "A refusal with a failed restore was hidden.");
        }

        // Key send failure.
        using (var w = new World())
        {
            w.Keys.PasteResult = UiaKeySendResult.NotSent;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Rejected && receipt.ClipboardRestored == true && w.Provider.LastRefusal == UiaProviderRefusal.KeySendFailed, "A key that was not sent was not a clean refusal.");
            Check(w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }) && w.Rig.Input.Text == "" && w.Clip.Content == Original && w.Clip.Restores == 1, "A key that was not sent left the clipboard or the draft changed.");
        }
        using (var w = new World())
        {
            w.Keys.Throw = true;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Uncertain && receipt.ClipboardRestored == false && w.Provider.LastRefusal == UiaProviderRefusal.KeySendFailed, "A key fault was reported as no-effect.");
            Check(w.Clip.Restores == 0 && w.Clip.Content == Payload && w.Provider.LastPaste.LeftForRecovery && w.Provider.LastPaste.DraftVerified == false, "A key fault restored the clipboard.");
            Check(w.Sleeps == 2, "A key fault was not polled with bounds: " + w.Sleeps);
        }
        using (var w = new World())
        {
            // Some of the chord was delivered and the draft shows the paste: verified, so Attempted and restored; the uncertainty is reported.
            w.Keys.PasteResult = UiaKeySendResult.Uncertain;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Attempted && receipt.ClipboardRestored == true && w.Provider.LastPaste.KeysUncertain && !w.Provider.LastPaste.KeysSent, "An uncertain key with a verified draft is wrong.");
        }
        using (var w = new World())
        {
            w.Keys.PasteResult = UiaKeySendResult.Uncertain;
            w.Keys.IgnorePaste = true;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Uncertain && receipt.ClipboardRestored == false && w.Provider.LastPaste.LeftForRecovery && w.Clip.Restores == 0, "An uncertain key without a visible paste is not Uncertain.");
        }

        // Paste sent but ignored: not verified, so the clipboard is NOT restored (a late paste could still consume it).
        using (var w = new World())
        {
            w.Keys.IgnorePaste = true;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Attempted && receipt.ClipboardRestored == false && w.Clip.Restores == 0 && w.Clip.Content == Payload, "An ignored paste restored the clipboard early.");
            Check(w.Sleeps == 2 && w.Provider.LastPaste.DraftVerified == false && w.Provider.LastPaste.LeftForRecovery && w.Keys.Sent.Count == 1, "Ignored paste polling wrong: " + w.Sleeps);
        }

        // Read-back mismatch: stop at once, never retry or correct, leave the clipboard.
        using (var w = new World())
        {
            w.Keys.PasteTransform = text => text + "!";
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Attempted && receipt.ClipboardRestored == false && w.Sleeps == 0 && w.Keys.Sent.Count == 1, "A mismatched paste was retried or restored.");
            Check(w.Rig.Input.Text == Payload + "!" && w.Provider.LastPaste.DraftVerified == false && w.Provider.LastPaste.LeftForRecovery, "A mismatched paste was corrected.");
        }
        using (var w = new World())
        {
            UiaDraftHelper helper = Helper(w);
            Guid id = Guid.NewGuid();
            Check(helper.Begin(id, w.Rig.Origin).Accepted, "Begin refused.");
            w.Keys.PasteTransform = text => text + "!";
            bool ok = TryAppend(helper, Payload, out DraftInsertStatus status, out bool uncertain);
            Check(!ok || status != DraftInsertStatus.Inserted, "The adapter accepted a mismatched read-back.");
            Check(helper.LastReport.Reason == UiaRefusal.ReadBackMismatch && helper.LastReport.MutationAttempted && helper.LastReport.ClipboardRestored == false && !helper.LastReport.ClaimsAtomicNoOverwrite, "The adapter report for a mismatch is wrong: " + helper.LastReport.Reason);
        }

        // Restore failures are reported, never hidden.
        foreach (bool throws in new[] { false, true })
        {
            using (var w = new World())
            {
                if (throws) w.Clip.RestoreThrows = true; else w.Clip.RestoreOk = false;
                UiaWriteReceipt receipt = w.Write();
                Check(receipt.Status == UiaWriteStatus.Attempted && receipt.ClipboardRestored == false && w.Rig.Input.Text == Payload, "A restore failure changed the insertion outcome.");
                Check(w.Provider.LastPaste.ClipboardRestored == false && w.Provider.LastPaste.LeftForRecovery && w.Provider.LastPaste.DraftVerified == true, "A restore failure was hidden.");
            }
        }
        using (var w = new World())
        {
            w.Clip.RestoreOk = false;
            UiaDraftHelper helper = Helper(w);
            Check(helper.Begin(Guid.NewGuid(), w.Rig.Origin).Accepted && TryAppend(helper, Payload, out DraftInsertStatus status, out _) && status == DraftInsertStatus.Inserted && helper.LastReport.ClipboardRestored == false, "The adapter hid a clipboard restore failure.");
        }

        // A mid-flight edit between the preflight and the verification is a mismatch, never an overwrite claim.
        using (var w = new World())
        {
            w.Keys.Hook = chord => w.Rig.Input.Text = UserText;
            w.Keys.IgnorePaste = true;
            UiaWriteReceipt receipt = w.Write();
            Check(receipt.Status == UiaWriteStatus.Attempted && receipt.ClipboardRestored == false && w.Provider.LastPaste.DraftVerified == false && w.Sleeps == 0, "A mid-flight edit was verified or polled.");
        }

        // Everything the layer ever sends is a fixed chord to the expected window, and ValuePattern is never used.
        using (var w = new World())
        {
            w.Write();
            Check(w.Keys.Sent.All(c => c == UiaKeyChord.Paste) && w.Keys.Foregrounds.All(f => f == Win) && w.Rig.Input.Sets.Count == 0 && w.Rig.Send.Sets.Count == 0, "An unexpected key or write was issued.");
        }
    }

    // ---- Worker timeout, cancellation, origin -------------------------------------------------------------------

    private static void TimeoutAndCancellation()
    {
        using (var gate = new ManualResetEventSlim(false))
        {
            var w = new World(timeoutMs: 150);
            try
            {
                w.Keys.Block = gate;
                UiaWriteReceipt receipt = w.Write();
                Check(receipt.Status == UiaWriteStatus.Uncertain && w.Provider.LastRefusal == UiaProviderRefusal.WorkerTimeout, "A hung key sender was not Uncertain WorkerTimeout.");
                Check(w.Provider.LastPaste.LeftForRecovery && w.Clip.Restores == 0, "A timeout restored the clipboard while the paste may still land.");
                Check(w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste }), "A timeout re-sent a key.");
            }
            finally
            {
                gate.Set();
                w.Dispose();
            }
        }
        using (var w = new World())
        {
            using (var cts = new CancellationTokenSource())
            {
                UiaDraftHelper helper = Helper(w);
                Guid id = Guid.NewGuid();
                Check(helper.Begin(id, w.Rig.Origin, cts.Token).Accepted, "Begin refused.");
                cts.Cancel();
                bool ok = TryAppend(helper, Payload, out DraftInsertStatus status, out bool uncertain);
                Check(helper.LastReport.Reason == UiaRefusal.Cancelled && (!ok || status != DraftInsertStatus.Inserted) && !uncertain, "Cancellation did not refuse: " + helper.LastReport.Reason);
                Check(w.Untouched && w.Rig.Input.Text == "", "A cancelled insertion touched the clipboard or keys.");
            }
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                Check(Helper(w).Begin(Guid.NewGuid(), w.Rig.Origin, cts.Token).Reason == UiaRefusal.Cancelled && w.Untouched, "A cancelled Begin was admitted.");
            }
        }
        using (var w = new World())
        {
            // A second provider-level call after a refusal still works: refusals leave the provider usable.
            w.Rig.Input.Focus = false;
            Check(w.Write().Status == UiaWriteStatus.Rejected, "Focus-lost paste not refused.");
            w.Rig.Input.Focus = true;
            Check(w.Write().Status == UiaWriteStatus.Attempted && w.Rig.Input.Text == Payload && w.Clip.Content == Original, "The provider did not recover after a clean refusal.");
        }
    }

    // ---- Marker clean-up (smoke only) --------------------------------------------------------------------------

    private static void ClearMarker()
    {
        Check(Throws<ArgumentException>(() => { using (var w = new World()) w.Provider.ClearMarkerForSmoke(""); }), "An empty marker accepted.");
        Check(Throws<ArgumentException>(() => { using (var w = new World()) w.Provider.ClearMarkerForSmoke(null); }), "A null marker accepted.");
        using (var rig = new InputUiaProviderRegressionTests.Rig())
        {
            rig.Input.Text = UiaSmokeOptions.FixedText;
            rig.Observe();
            UiaClearOutcome none = rig.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(none.Status == UiaWriteStatus.Rejected && none.Reason == UiaProviderRefusal.NotSupported && !none.Cleared && rig.Input.Text == UiaSmokeOptions.FixedText, "A provider without services cleared a draft.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            UiaClearOutcome ok = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(ok.Status == UiaWriteStatus.Attempted && ok.Cleared && ok.SelectAllSent && ok.DeleteSent && w.Rig.Input.Text == "", "The exact marker was not cleared.");
            Check(w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.SelectAll, UiaKeyChord.Delete }) && w.Clip.Saves == 0 && w.Clip.Sets == 0, "Clearing used the clipboard or other keys.");
        }
        Action<string, Action<World>, UiaProviderRefusal> refused = (name, arrange, expected) =>
        {
            using (var w = new World())
            {
                w.Rig.Input.Text = UiaSmokeOptions.FixedText;
                w.Rig.Observe();
                arrange(w);
                UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
                Check(outcome.Status == UiaWriteStatus.Rejected && outcome.Reason == expected && !outcome.Cleared && !outcome.SelectAllSent, name + " cleared or refused with " + outcome.Reason);
                Check(w.Keys.Sent.Count == 0 && w.Rig.Input.Text != "", name + " sent keys or cleared.");
            }
        };
        refused("User appended", w => w.Rig.Input.Text = UiaSmokeOptions.FixedText + " and more", UiaProviderRefusal.RevisionChanged);
        refused("User replaced", w => w.Rig.Input.Text = UserText, UiaProviderRefusal.RevisionChanged);
        refused("Focus lost", w => w.Rig.Input.Focus = false, UiaProviderRefusal.NotFocused);
        refused("Foreground changed", w => w.Rig.Desktop.Foreground = new IntPtr(0x3000), UiaProviderRefusal.ForegroundChanged);
        refused("Disabled", w => w.Rig.Input.EnabledValue = false, UiaProviderRefusal.NotEnabled);
        refused("Wrong pid", w => w.Rig.Desktop.Owners[Win] = Pid + 1, UiaProviderRefusal.OwnerPidMismatch);
        refused("Busy", w => w.Rig.Tree.Buttons.Add(new InputUiaProviderRegressionTests.FEl { NameValue = "Stop", Key = "s" }), UiaProviderRefusal.ChatBusy);

        using (var w = new World())
        {
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            w.Keys.SelectAllResult = UiaKeySendResult.NotSent;
            UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(outcome.Status == UiaWriteStatus.Rejected && outcome.Reason == UiaProviderRefusal.KeySendFailed && !outcome.SelectAllSent && w.Keys.Sent.Count == 1, "A select-all that was not sent was not a clean refusal.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            w.Keys.SelectAllResult = UiaKeySendResult.Uncertain;
            UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(outcome.Status == UiaWriteStatus.Uncertain && outcome.SelectAllSent && !outcome.DeleteSent && !outcome.Cleared && w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.SelectAll }), "Delete followed an uncertain select-all.");
        }
        using (var w = new World())
        {
            // The draft changes right after select-all: the destructive key is not sent.
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            w.Keys.Hook = chord => { if (chord == UiaKeyChord.SelectAll) w.Rig.Input.Text = UiaSmokeOptions.FixedText + " user"; };
            UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(outcome.Status == UiaWriteStatus.Attempted && outcome.SelectAllSent && !outcome.DeleteSent && !outcome.Cleared && outcome.Reason == UiaProviderRefusal.RevisionChanged, "Delete followed a changed draft: " + outcome.Reason);
            Check(w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.SelectAll }) && w.Rig.Input.Text == UiaSmokeOptions.FixedText + " user", "A changed draft was deleted.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            w.Keys.Hook = chord => { if (chord == UiaKeyChord.SelectAll) w.Rig.Input.Focus = false; };
            UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(!outcome.DeleteSent && !outcome.Cleared && outcome.Reason == UiaProviderRefusal.NotFocused && w.Keys.Sent.Count == 1, "Delete followed lost focus.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            w.Keys.DeleteResult = UiaKeySendResult.NotSent;
            UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(outcome.Status == UiaWriteStatus.Attempted && outcome.Reason == UiaProviderRefusal.KeySendFailed && outcome.SelectAllSent && !outcome.DeleteSent && !outcome.Cleared && w.Rig.Input.Text == UiaSmokeOptions.FixedText, "A delete that was not sent is wrong.");
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            w.Keys.IgnoreDelete = true;
            UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(!outcome.Cleared && outcome.Reason == UiaProviderRefusal.ReadBackFailed && outcome.DeleteSent && w.Sleeps == 2, "An ignored delete reported success or polled unboundedly: " + w.Sleeps);
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UiaSmokeOptions.FixedText;
            w.Rig.Observe();
            w.Keys.Throw = true;
            UiaClearOutcome outcome = w.Provider.ClearMarkerForSmoke(UiaSmokeOptions.FixedText);
            Check(outcome.Status == UiaWriteStatus.Uncertain && !outcome.Cleared && !outcome.DeleteSent && w.Keys.Sent.Count == 1, "A key fault while clearing was not uncertain.");
        }
    }

    // ---- Smoke runner paste flows -------------------------------------------------------------------------------

    private static void SmokeFlows()
    {
        using (var w = new World())
        {
            UiaSmokeResult r = RunSmoke(w);
            Check(r.Success && r.ExitCode == 0 && r.Status == "ok" && r.Stage == "Restore", "Paste smoke did not succeed: " + r.ToJson());
            Check(r.Inserted && r.ReadBackExact == true && r.Restored == true && r.MutationAttempted && r.BestEffortGuard && r.Mechanism == UiaMechanism.TextPatternClipboard, "Paste smoke flags wrong: " + r.ToJson());
            Check(r.ClipboardRestored == true && !r.ClipboardLeftForRecovery && r.ClipboardChanged && r.PasteStage == "Done" && r.MarkerClearKeysSent, "Paste smoke clipboard facts wrong.");
            Check(!r.SendInvoked && !r.AtomicNoOverwrite && r.Capability != null && r.Capability.ClipboardPaste == "Supported" && r.Capability.Kind == UiaCapabilityKind.BestEffortClipboardPaste, "Paste smoke verdict wrong.");
            Check(w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste, UiaKeyChord.SelectAll, UiaKeyChord.Delete }) && w.Keys.Foregrounds.All(f => f == Win), "Paste smoke key sequence wrong.");
            Check(w.Rig.Input.Text == "" && w.Clip.Content == Original && w.Rig.Input.Sets.Count == 0 && w.Rig.Send.Sets.Count == 0, "Paste smoke left the draft, clipboard or Send changed.");
            CheckJson(r);
            string json = r.ToJson();
            Check(json.Contains("\"status\":\"ok\"") && json.Contains("\"mechanism\":\"TextPatternClipboard\"") && json.Contains("\"clipboardRestored\":true") && json.Contains("\"clipboardLeftForRecovery\":false") &&
                json.Contains("\"capability\":{\"verdict\":\"BestEffortClipboardPaste\"") && json.Contains("\"clipboardPaste\":\"Supported\"") && json.Contains("\"textReadOnlyKnown\":false") && json.Contains("\"valuePattern\":false") && json.Contains("\"textPattern\":true"), "Paste smoke JSON wrong: " + json);
        }
        using (var w = new World(persistent: true))
        {
            UiaSmokeResult r = RunSmoke(w);
            Check(r.Success && r.ClipboardRestored == false && r.ClipboardLeftForRecovery && w.Clip.Content == UiaSmokeOptions.FixedText, "A persistent recovery smoke is wrong.");
        }
        using (var w = new World(clipboard: null))
        {
            UiaSmokeResult r = RunSmoke(w);
            Check(r.Success && w.Clip.Content == null && r.ClipboardRestored == true, "An empty clipboard was not restored to empty.");
        }
        using (var w = new World())
        {
            w.Clip.RestoreOk = false;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.ExitCode == 1 && r.Status == "clipboard-not-restored" && r.Restored == true && r.Inserted && r.ReadBackExact == true && r.ClipboardRestored == false && r.ClipboardLeftForRecovery, "A clipboard restore failure was not loud: " + r.ToJson());
            CheckJson(r);
            Check(r.ToJson().Contains("\"clipboardRestored\":false") && r.ToJson().Contains("\"clipboardLeftForRecovery\":true"), "Restore failure JSON wrong.");
        }
        using (var w = new World())
        {
            w.Clip.SaveStatus = UiaClipboardSaveStatus.UnsupportedFormats;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "insert-failed" && r.Reason == UiaRefusal.GuardRejected && r.ProviderReason == UiaProviderRefusal.ClipboardUnsupportedFormats && !r.Inserted, "Unsupported clipboard formats were not refused: " + r.ToJson());
            Check(w.Keys.Sent.Count == 0 && w.Clip.Sets == 0 && w.Rig.Input.Text == "" && w.Clip.Content == Original && r.PasteStage == "ClipboardSave" && !r.ClipboardChanged, "Unsupported formats changed something.");
            CheckJson(r);
        }
        using (var w = new World())
        {
            w.Keys.PasteResult = UiaKeySendResult.NotSent;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "insert-failed" && r.ProviderReason == UiaProviderRefusal.KeySendFailed && w.Clip.Content == Original && w.Rig.Input.Text == "" && r.ClipboardRestored == true, "A key send failure smoke is wrong: " + r.ToJson());
        }
        using (var w = new World())
        {
            w.Keys.PasteTransform = text => text + "!";
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.ExitCode == 1 && r.Status != "ok" && r.MutationAttempted && r.ClipboardRestored == false && r.ClipboardLeftForRecovery, "A mismatched paste smoke succeeded: " + r.ToJson());
            Check(w.Keys.Sent.Count(c => c == UiaKeyChord.Delete) == 0, "A marker that is not exact was deleted.");
            CheckJson(r);
        }
        using (var w = new World())
        {
            // A user edit lands right after select-all: the delete is never sent and the draft is reported not restored.
            w.Keys.Hook = chord => { if (chord == UiaKeyChord.SelectAll) w.Rig.Input.Text = UiaSmokeOptions.FixedText + " user"; };
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "restore-failed" && r.Inserted && r.ReadBackExact == true && r.Restored == false && r.MarkerClearKeysSent, "A user edit was not left alone: " + r.ToJson());
            Check(w.Keys.Sent.SequenceEqual(new[] { UiaKeyChord.Paste, UiaKeyChord.SelectAll }) && w.Rig.Input.Text == UiaSmokeOptions.FixedText + " user", "A user edit was deleted.");
            CheckJson(r);
        }
        using (var w = new World())
        {
            w.Keys.SelectAllResult = UiaKeySendResult.NotSent;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "restore-failed" && r.Restored == false && !r.MarkerClearKeysSent && w.Rig.Input.Text == UiaSmokeOptions.FixedText, "A select-all failure is wrong: " + r.ToJson());
        }
        using (var w = new World())
        {
            w.Keys.DeleteResult = UiaKeySendResult.NotSent;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "restore-failed" && r.Restored == false && r.MarkerClearKeysSent && w.Rig.Input.Text == UiaSmokeOptions.FixedText, "A delete failure is wrong: " + r.ToJson());
            Check(r.ToJson().Contains("\"markerClearKeysSent\":true") && r.ToJson().Contains("\"restored\":false"), "A delete failure JSON is wrong.");
        }
        using (var w = new World())
        {
            w.Keys.IgnoreDelete = true;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "restore-failed" && r.Restored == false && w.Rig.Input.Text == UiaSmokeOptions.FixedText, "An ignored delete reported success: " + r.ToJson());
        }
        using (var w = new World())
        {
            w.Rig.Input.Text = UserText;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "refused" && r.Reason == UiaRefusal.DraftNotEmpty && w.Untouched && w.Rig.Input.Text == UserText, "A non-empty draft was touched by the paste smoke: " + r.ToJson());
            CheckJson(r, UserText);
        }
        using (var w = new World())
        {
            w.Rig.Input.TextReadOnly = true;
            UiaSmokeResult r = RunSmoke(w);
            Check(!r.Success && r.Status == "refused" && r.Reason == UiaRefusal.PromptReadOnly && w.Untouched, "A read-only text input was written: " + r.ToJson());
            Check(r.ToJson().Contains("\"textReadOnlyKnown\":true") && r.ToJson().Contains("\"textReadOnly\":true") && r.ToJson().Contains("\"clipboardPaste\":\"Unavailable\""), "Read-only JSON wrong.");
        }
        using (var w = new World())
        {
            UiaSmokeResult r = RunSmoke(w, noServices: true);
            Check(!r.Success && r.Status == "refused" && r.Reason != UiaRefusal.PromptReadOnly && w.Untouched, "A smoke without services wrote or refused PromptReadOnly: " + r.ToJson());
            Check(r.ToJson().Contains("\"clipboardPaste\":\"NotSupported\"") && r.Capability.Kind == UiaCapabilityKind.ObserveOnly, "No-services JSON wrong.");
        }
        using (var w = new World())
        {
            // Focus has to be on the chat: bounded polling for the user, and nothing is touched while waiting.
            w.Rig.Input.Focus = false;
            UiaSmokeResult r = RunSmoke(w, 2);
            Check(!r.Success && r.Reason == UiaRefusal.FocusLost && w.Untouched && w.Sleeps == 0, "A smoke without focus touched effects: " + r.ToJson());
        }
        using (var w = new World())
        {
            w.Rig.Input.Focus = false;
            UiaSmokeResult r = RunSmoke(w, 5, n => { if (n == 2) w.Rig.Input.Focus = true; });
            Check(r.Success && w.Clip.Content == Original && w.Rig.Input.Text == "", "The paste smoke did not wait for focus: " + r.ToJson());
        }
        using (var w = new World())
        {
            w.Rig.Desktop.Foreground = new IntPtr(0x3000);
            UiaSmokeResult r = RunSmoke(w, 0);
            Check(!r.Success && r.Reason == UiaRefusal.ForegroundChanged && w.Untouched, "A background chat was pasted into.");
        }
        using (var w = new World())
        {
            w.Rig.Desktop.Owners[Win] = Pid + 1;
            UiaSmokeResult r = RunSmoke(w);
            Check(r.Status == "attach-refused" && r.ProviderReason == UiaProviderRefusal.OwnerPidMismatch && w.Untouched, "A wrong pid pasted.");
        }
        using (var w = new World())
        {
            w.Rig.Tree.Buttons.Add(new InputUiaProviderRegressionTests.FEl { NameValue = "Stop", Key = "s" });
            UiaSmokeResult r = RunSmoke(w);
            Check(r.Reason == UiaRefusal.ChatBusy && w.Untouched, "A busy chat was pasted into.");
        }

        // A ValuePattern input keeps its existing path even when paste services are supplied: the clipboard and keys stay untouched.
        using (var w = new World(textOnly: false))
        {
            UiaSmokeResult r = RunSmoke(w);
            Check(r.Success && r.Mechanism == UiaMechanism.ValuePattern && r.Capability.Kind == UiaCapabilityKind.BestEffortValuePattern, "A ValuePattern input did not keep its path: " + r.ToJson());
            Check(w.Clip.Saves == 0 && w.Clip.Sets == 0 && w.Keys.Sent.Count == 0 && w.Rig.Input.Sets.SequenceEqual(new[] { UiaSmokeOptions.FixedText, "" }) && r.ClipboardRestored == null && r.PasteStage == "None", "The ValuePattern path touched the clipboard or keys.");
            CheckJson(r);
        }
    }

    // ---- Static guarantees --------------------------------------------------------------------------------------

    private static int Count(string text, string part) => text.Split(new[] { part }, StringSplitOptions.None).Length - 1;

    private static void Isolation()
    {
        Assembly self = typeof(InputUiaPasteRegressionTests).Assembly;
        foreach (string absent in new[] { "UiaRealClipboard", "UiaRealKeySender", "UiaRealDesktop", "UiaRealTree", "UiaRealElement" })
            Check(self.GetType("VsCopilotChatVoice.Gestures." + absent, false) == null, "A real binding is compiled into the test executable: " + absent);
        foreach (Type type in self.GetTypes())
        {
            if (type.IsInterface) continue;
            if (typeof(IUiaPasteClipboard).IsAssignableFrom(type) || typeof(IUiaKeySender).IsAssignableFrom(type))
                Check(type.DeclaringType == typeof(InputUiaPasteRegressionTests) || type.DeclaringType == typeof(InputInsertionCoordinatorRegressionTests) ||
                    type == typeof(RecoveryPasteClipboard),
                    "A non-fake implements the paste clipboard or key sender: " + type.FullName);
        }

        string root = FindRoot();
        string dir = Path.Combine(root, "src", "VsCopilotChatVoice.InputController", "Insertion");
        string input = File.ReadAllText(Path.Combine(dir, "UiaRealInput.cs"));
        foreach (string forbidden in new[]
        {
            "SetFocus", "SetForegroundWindow", "AllowSetForegroundWindow", "SwitchToThisWindow", "BringWindowToTop", "keybd_event", "SendKeys", "mouse_event", "SetCursorPos",
            "PostMessage", "SendMessage", "AttachThreadInput", "ShowWindow", "Invoke(", "InvokePattern", "ValuePattern", "SetValue(", "VK_RETURN", "VkReturn", "0x0D", "0x0d",
            "File.", "Console.", "Environment.GetEnvironmentVariable", "Registry", "NAudio", "Capture", "Pill", "Process.", "System.Net", "Enter"
        })
            Check(input.IndexOf(forbidden, StringComparison.Ordinal) < 0, "UiaRealInput.cs reaches a forbidden API: " + forbidden);
        // The declaration, the chord send, the Ctrl release after a partial chord and the Unicode typing fallback.
        Check(Count(input, "static extern uint SendInput(") == 1 && Count(input, "SendInput(") == 4, "UiaRealInput.cs sends input in an unexpected number of places.");
        // The typing fallback sends Unicode characters only (key code 0 plus the Unicode flag), never a virtual key, and refuses control characters first.
        Check(input.Contains("KeyUnicode = 0x0004") && input.Contains("Key = 0, Scan = unit, Flags = KeyUnicode") && Count(input, "UnicodeKey(") == 3 && input.Contains("UiaTextTyping.IsTypeable(text)") &&
            input.Contains("GetForegroundWindow() != expectedForeground") && Count(input, "GetAsyncKeyState(modifier)") == 2, "The typing fallback is not limited to checked Unicode text.");
        string[] imports = input.Split(new[] { "[DllImport" }, StringSplitOptions.None).Skip(1).Select(s => s.Substring(0, s.IndexOf(';'))).ToArray();
        Check(imports.Length == 3 && imports.All(s => s.Contains("GetForegroundWindow") || s.Contains("GetAsyncKeyState") || s.Contains("SendInput")), "UiaRealInput.cs imports an unexpected Win32 function.");
        // Five virtual keys: Control, V, A, Delete and End (Ctrl+End only moves the caret to the end of the draft and changes no text).
        Check(Count(input, "const ushort Vk") == 5 && input.Contains("VkControl = 0x11") && input.Contains("VkV = 0x56") && input.Contains("VkA = 0x41") &&
            input.Contains("VkDelete = 0x2E") && input.Contains("VkEnd = 0x23"), "UiaRealInput.cs key codes changed.");
        Check(Count(input, "case UiaKeyChord.") == 4 && input.Contains("case UiaKeyChord.CaretToEnd: sequence = new[] { Key(VkControl, false), Key(VkEnd, false, true), Key(VkEnd, true, true), Key(VkControl, true) }"),
            "The real key sender maps an unexpected number of chords or the Ctrl+End chord changed.");
        Check(input.Contains("expectedForeground == IntPtr.Zero || GetForegroundWindow() != expectedForeground"), "The real key sender does not re-check the foreground window.");
        Check(input.Contains("new RecoveryPasteClipboard(port ??= new NativeRecoveryClipboard())") && input.Contains("port?.Dispose()") &&
            !input.Contains("Clipboard.Clear") &&
            !input.Contains("Clipboard.SetDataObject"), "The real clipboard bypasses bounded native preservation.");
        string backend = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InputController", "RecoveryPasteClipboard.cs"));
        Check(backend.Contains("RequireStamp(port, originalStamp)") && backend.Contains("RequireStamp(port, expected)") &&
            backend.Contains("MatchesExact(port.Read())"), "Native clipboard lost save/write/restore protection.");

        string provider = File.ReadAllText(Path.Combine(dir, "UiaChatProvider.cs"));
        Check(Count(provider, "Keys.Send(") == 4 && provider.Contains("Keys.Send(UiaKeyChord.Paste") && provider.Contains("Keys.Send(UiaKeyChord.SelectAll") && provider.Contains("Keys.Send(UiaKeyChord.Delete") &&
            provider.Contains("Keys.Send(UiaKeyChord.CaretToEnd"), "The provider sends something other than the four fixed chords.");
        Check(provider.IndexOf("Enter", StringComparison.Ordinal) < 0 && provider.IndexOf("IUiaSendInvoker", StringComparison.Ordinal) < 0, "The provider has a send path.");
        Check(provider.IndexOf("EnforcesMutationBoundaryGuard => true", StringComparison.Ordinal) < 0 && provider.Contains("EnforcesMutationBoundaryGuard => false"), "A provider writer claims an enforced guard.");
        string runner = File.ReadAllText(Path.Combine(dir, "UiaSmokeRunner.cs"));
        Check(runner.Contains("sendAuthorized: false") && !runner.Contains("sendAuthorized: true") && !runner.Contains(".Send(") && !runner.Contains("Keys."), "The smoke runner has a send or key path.");

        string program = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InsertSmoke", "Program.cs"));
        Check(program.Contains("new UiaPasteServices(new UiaRealClipboard(message => Console.Error.WriteLine(message)), new UiaRealKeySender())") &&
            !program.Contains("persistentClipboardRecovery"), "The smoke entry point lost restoring clipboard/key bindings or content-free diagnostics.");
        string smokeProject = File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.InsertSmoke", "VsCopilotChatVoice.InsertSmoke.csproj"));
        Check(smokeProject.Contains("Insertion\\UiaRealInput.cs") && smokeProject.Contains("System.Windows.Forms") && smokeProject.IndexOf("ProjectReference", StringComparison.Ordinal) < 0, "The smoke project wiring changed.");
        string tests = File.ReadAllText(Path.Combine(root, "tests", "VsCopilotChatVoice.Reader.Tests", "VsCopilotChatVoice.Reader.Tests.csproj"));
        Check(tests.IndexOf("UiaRealInput", StringComparison.Ordinal) < 0 && tests.IndexOf("UiaRealPlatform", StringComparison.Ordinal) < 0, "The test executable links a real binding.");
        string slnx = File.ReadAllText(Path.Combine(root, "VsCopilotChatVoice.slnx"));
        Check(slnx.IndexOf("InsertSmoke", StringComparison.OrdinalIgnoreCase) < 0, "The smoke project is part of the default solution build.");
        string vsix = VsixProjectGuard.Text(File.ReadAllText(Path.Combine(root, "src", "VsCopilotChatVoice.VisualStudio", "VsCopilotChatVoice.VisualStudio.csproj")));
        foreach (string forbidden in new[] { "UiaReal", "UiaPaste", "UiaChat", "Insertion", "InsertSmoke" })
            Check(vsix.IndexOf(forbidden, StringComparison.OrdinalIgnoreCase) < 0, "The VSIX project references " + forbidden);
        foreach (string binary in new[] { Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.VisualStudio.dll"), Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "VsCopilotChatVoice.Reader.exe") }.Where(File.Exists))
        {
            Assembly assembly = Assembly.ReflectionOnlyLoadFrom(binary);
            foreach (string name in new[] { "UiaPasteServices", "IUiaPasteClipboard", "IUiaKeySender", "UiaRealClipboard", "UiaRealKeySender", "UiaKeyChord" })
                Check(assembly.GetType("VsCopilotChatVoice.Gestures." + name, false) == null, "The paste layer entered " + Path.GetFileName(binary));
        }
        Check(!UiaInsertionOptions.Default.Enabled && !UiaInsertionOptions.Default.AcceptBestEffortGuard && !UiaInsertionOptions.Default.SendAuthorized, "Adapter defaults are not all off.");
    }

    internal static int Run()
    {
        try
        {
            Contracts(); Capability(); AdapterSelection(); Success(); Refusals(); ClipboardAndKeys(); TypingFallback(); ImagePasteFlows(); TimeoutAndCancellation(); ClearMarker(); SmokeFlows(); Isolation();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FAIL: " + ex);
            return 1;
        }
        Console.WriteLine("PASS: UIA clipboard-paste mechanism, " + assertions + " assertions (fake clipboard/keys/desktop/tree/elements only; no real UIA, window, clipboard, keys, send or microphone)");
        return 0;
    }
}
