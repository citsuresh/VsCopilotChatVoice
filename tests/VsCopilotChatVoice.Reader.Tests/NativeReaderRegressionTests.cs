using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Expression = System.Linq.Expressions.Expression;
using FakeBackend = ReaderPlaybackRegressionTests.FakeBackend;
using FakeSession = ReaderPlaybackRegressionTests.FakeSession;
using static ReaderPlaybackRegressionTests;

// Synthetic WPF/frame checks against the actual VSIX view and audited owner. No native VS behavior is inferred.
internal static class NativeReaderRegressionTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static Assembly assembly;
    private static Type viewType, ownerType, previewType, frameType;
    private static string directory;
    private static int assertions;
    private const string Detailed = "[{\"id\":\"a\",\"kind\":\"paragraph\",\"text\":\"Alpha beta gamma. Next sentence.\"}," +
        "{\"id\":\"b\",\"kind\":\"step\",\"text\":\"First line. Next line.\",\"number\":2}]";
    internal static int Run(string assemblyPath)
    {
        SynchronizationContext original = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        ResolveEventHandler resolve = ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        directory = Path.Combine(Environment.CurrentDirectory, ".native-reader-probe-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
            viewType = assembly.GetType("VsCopilotChatVoice.VisualStudio.NativeReaderView", true);
            ownerType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReaderPlaybackController", true);
            previewType = assembly.GetType("VsCopilotChatVoice.VisualStudio.NativeReaderPreview", true);
            frameType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReaderFrameLifecycle", true);
            InitializeSeam(assembly);
            Check(!viewType.IsPublic && !frameType.IsPublic, "Native presentation widened the public API.");
            Check(!assembly.GetReferencedAssemblies().Any(a => a.Name == "System.Speech" || a.Name == "VsCopilotChatVoice.Reader"), "Native UI references synthesis or Reader executable.");
            SelectionRequestsAndControlEscape();
            Accessibility();
            ReentrantNotifications();
            Gates();
            ExplicitDeliveredContent();
            ReceiptAndVersion();
            NativeReplyPlaybackStreamReceipts();
            CopiedReplyContent();
            NativeReplyPlaybackPreferencesAndDuplicates();
            NativeReplyPlaybackColdStartup();
            NativeReplyPlaybackQueuePolicies();
            NativeReplyPlaybackImmediateRetirement();
            NativeReplyPlaybackCompletionBeforeDeferredStop();
            NativeReplyPlaybackRapidSpeakerOffOn();
            NativeReplyPlaybackStoppedReplay();
            NativeReplyPlaybackManualAttachment();
            NativeReplyPlaybackManualSpeakerOffTransport();
            NativeReplyPlaybackPauseResumeAndQueue();
            NativeReplyPlaybackUserStopAndClose();
            NativeReplyPlaybackCaptureHold();
            NativeReplyPlaybackOwnerRetirement();
            NativeReplyPlaybackStoppedDispatcherShutdown();
            NativeReplyPlaybackActiveDispatcherShutdown();
            NativeReplyPlaybackStartingDispatcherShutdown();
            NativeReplyPlaybackStalePresentationAndErrors();
            PresentationAndNavigation();
            ThemeAndNarrowLayout();
            OperationalErrors();
            PendingStatePresentation();
            KeyboardAndFollow();
            FrameAndLifetime();
            DispatcherAndShutdown();
            SettingsPreviewWaitsForSpeech();
            SettingsUsesThemedControls();
            ReaderVoiceControls();
            Console.WriteLine("PASS: actual-DLL native reader synthetic checks, " + assertions + " assertions (native Exp gates unverified)");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
        finally
        {
            AppDomain.CurrentDomain.AssemblyResolve -= resolve;
            SynchronizationContext.SetSynchronizationContext(original);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    internal static int RunMonitorStream(string assemblyPath)
    {
        ResolveEventHandler resolve = ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        try
        {
            assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
            MonitorStreamIdleCompletion();
            Console.WriteLine("PASS: actual-DLL monitor stream idle completion, " + assertions + " assertions; no chat, speech or preferences.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally { AppDomain.CurrentDomain.AssemblyResolve -= resolve; }
    }

    internal static int RunMonitorStartup(string assemblyPath)
    {
        ResolveEventHandler resolve = ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        try
        {
            assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
            foreach (bool settleBeforeBody in new[] { false, true })
                MonitorStartupReply(settleBeforeBody);
            foreach (string earlyLabel in new[] { string.Empty,
                typeof(Microsoft.VisualStudio.Copilot.UI.HarnessUi.Sessions.HarnessResponseHeaderViewModel).FullName })
                foreach (bool identicalReply in new[] { false, true })
                    MonitorNativeStartupReply(earlyLabel, identicalReply);
            Console.WriteLine("PASS: actual-DLL monitor startup admission, " + assertions + " assertions; no chat, speech or preferences.");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
        finally { AppDomain.CurrentDomain.AssemblyResolve -= resolve; }
    }

    private static void MonitorNativeStartupReply(string earlyLabel, bool identicalReply)
    {
        Type monitorType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReplyMonitor", true);
        Type readerType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ChatTranscriptReader", true);
        Type registryType = assembly.GetType("VsCopilotChatVoice.Monitor.ReplyStreamRegistry", true);
        object registry = Activator.CreateInstance(registryType, Members, null, new object[] { null }, null);
        object delivery = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
            assembly.GetType("VsCopilotChatVoice.VisualStudio.ExplicitReplyDelivery", true));
        var messages = new List<string>();
        object monitor = Activator.CreateInstance(monitorType, Members, null, new object[]
            { delivery, registry, new Action<string>(messages.Add), new Action<Exception>(error => { throw error; }), CancellationToken.None }, null);
        object buffer = monitorType.GetField("transcript", Members).GetValue(monitor);
        object tracker = monitorType.GetField("tracker", Members).GetValue(monitor);
        object[] Ids() => new object[] { new object(), new object(),
            new Microsoft.VisualStudio.Copilot.UI.HarnessUi.Sessions.HarnessResponseHeaderViewModel(), new object(), new object(), new object(), new object() };
        object[] ids = Ids();
        var list = (ItemsControl)ChatTranscriptReaderRegressionTests.CreateNativeStartupList(ids, false, earlyLabel, null);
        monitorType.GetField("observedList", Members).SetValue(monitor, list);
        object context = list.DataContext;
        int tailStart = 0;
        object Read()
        {
            object[] arguments = { list, 0, null };
            object rows = readerType.GetMethod("ReadTail", Static).Invoke(null, arguments);
            Check(arguments[2].ToString() == "Complete", "Native fixture extraction was not complete.");
            object snapshot = buffer.GetType().GetMethod("Observe", Members).Invoke(buffer, new object[] { rows, DateTime.UtcNow });
            Check(snapshot != null && (int)Get(snapshot, "LaterTurns") == 0,
                "The native consecutive-turn fixture unexpectedly relied on an older assistant/later-turn signal.");
            return snapshot;
        }
        bool Startup(object snapshot, bool? responding)
        {
            object logical = readerType.GetMethod("ReadLogicalIdentities", Static).Invoke(null, new object[] { list });
            return (bool)monitorType.GetMethod("ObserveStartup", Members).Invoke(monitor, new object[] { snapshot, logical, responding });
        }
        void Turn(object snapshot, bool initial = false) => monitorType.GetMethod("ObserveReplyTurn", Members)
            .Invoke(monitor, new object[] { snapshot, initial, initial });
        void Retire(object snapshot)
        {
            MethodInfo retire = monitorType.GetMethod("RetireReplyTurn", Members);
            object logical = readerType.GetMethod("ReadLogicalIdentities", Static).Invoke(null, new object[] { list });
            retire.Invoke(monitor, retire.GetParameters().Length == 1 ? new object[] { snapshot } : new object[] { snapshot, logical });
        }
        bool PollTurn(object snapshot, bool? responding)
        {
            object logical = readerType.GetMethod("ReadLogicalIdentities", Static).Invoke(null, new object[] { list });
            buffer.GetType().GetMethod("ValidateReplyHistory", Members)?.Invoke(buffer, new object[] { snapshot, logical });
            bool active = Startup(snapshot, responding);
            bool initial = active;
            if (!initial && !(bool)monitorType.GetField("sawNewTurn", Members).GetValue(monitor) &&
                ((bool)monitorType.GetField("sawResponding", Members).GetValue(monitor) || (bool)Get(snapshot, "HasFooter")))
            {
                MethodInfo appended = buffer.GetType().GetMethod("TryBeginAppendedReplyTurn", Members);
                initial = appended != null
                    ? (bool)appended.Invoke(buffer, new object[] { snapshot, logical, responding })
                    : (bool)buffer.GetType().GetMethod("TryBeginInitialReplyTurn", Members).Invoke(buffer, new object[] { snapshot, logical });
            }
            monitorType.GetMethod("ObserveReplyTurn", Members).Invoke(monitor, new object[] { snapshot, initial, active });
            return initial;
        }
        void Replace(object[] replacementIds, bool body, string label, string text, bool tool = false, string followingBody = null)
        {
            var replacement = (ItemsControl)ChatTranscriptReaderRegressionTests.CreateNativeStartupList(replacementIds, body, label, text, tool, followingBody);
            object[] rows = replacement.Items.Cast<object>().ToArray();
            replacement.Items.Clear();
            while (list.Items.Count > tailStart) list.Items.RemoveAt(list.Items.Count - 1);
            foreach (object row in rows) list.Items.Add(row);
            ChatTranscriptReaderRegressionTests.RefreshNativeStartupList(list);
            Check(ReferenceEquals(list.DataContext, context), "Native recreation changed the session context fixture.");
        }
        object early = Read();
        Check(early != null && (int)Get(early, "BodyCount") == 0 && ((IList)Get(early, "PrecedingUserIdentities")).Count == 2,
            "The actual DLL missed the real native early response header/question shape.");
        Check(!Startup(early, null), "Unknown responding metadata confirmed a native first turn.");
        Check(Startup(early, true), "The native empty first turn was not confirmed before logical-reference recreation.");
        Turn(early, true);
        Check(!(bool)monitorType.GetField("needBaseline", Members).GetValue(monitor) &&
            (bool)monitorType.GetField("sawNewTurn", Members).GetValue(monitor) && !(bool)Get(early, "HasNewBodyIdentity"),
            "The production lifecycle failed to leave settling or treated an empty native turn as a deliverable reply.");
        Check(tracker.GetType().GetMethod("Observe", Members).Invoke(tracker, new object[] { early, true }) == null,
            "An empty native turn reached completion delivery.");
        object[] replacedIds = Ids();
        Replace(replacedIds, false, earlyLabel, null);
        object recreatedEmpty = Read();
        Check(!Startup(recreatedEmpty, true), "Logical recreation confirmed the native first turn twice.");
        Turn(recreatedEmpty);
        Check(!(bool)Get(recreatedEmpty, "HasNewBodyIdentity"), "Recreated empty native rows fabricated a reply body.");
        Replace(replacedIds, true, "GitHub Copilot", new string('p', 76));
        object placeholder = Read();
        Turn(placeholder);
        Check((bool)Get(placeholder, "HasNewBodyIdentity") && (bool)monitorType.GetField("sawNewReplyBodyIdentity", Members).GetValue(monitor),
            "Complete native row recreation blocked the new first body in the actual lifecycle.");
        MethodInfo track = tracker.GetType().GetMethod("Observe", Members);
        Check(track.Invoke(tracker, new object[] { placeholder, true }) == null, "A responding placeholder was delivered as completed.");
        const string first = "A first reply now reaches the native Reader";
        Check(first.Length == 43, "First-reply fixture length drifted from the observed case.");
        Replace(replacedIds, true, "GitHub Copilot", first);
        for (int i = 0; i < 4; i++)
        {
            object completed = Read();
            Turn(completed);
            Check((i == 3 || (bool)Get(completed, "HasNewBodyIdentity")) && (string)Get(completed, "Text") == first,
                "The final first reply lost identity admission or changed content.");
            Check(ReferenceEquals(track.Invoke(tracker, new object[] { completed, false }), i == 2 ? completed : null),
                "The native first reply was missed, offered prematurely, or offered more than once.");
            if (i == 2) Retire(completed);
        }
        Check(!PollTurn(Read(), false) && !(bool)monitorType.GetField("sawNewTurn", Members).GetValue(monitor),
            "Idle reopening armed the already delivered first reply.");
        object[] AppendNativeTurn()
        {
            tailStart = list.Items.Count;
            object[] appendedIds = Ids();
            Replace(appendedIds, false, earlyLabel, null);
            object empty = Read();
            Check(list.Items.Count == tailStart + 4 && PollTurn(empty, true),
                "A consecutive native empty turn with later=0 was never armed from the completed logical fence.");
            Check((bool)monitorType.GetField("sawNewTurn", Members).GetValue(monitor) && !(bool)Get(empty, "HasNewBodyIdentity"),
                "Appended native confirmation lost the new turn or fabricated a fresh body.");
            object[] recreated = Ids();
            Replace(recreated, false, earlyLabel, null);
            Check(!PollTurn(Read(), true), "Replacing only the new native tail armed the same turn twice.");
            return recreated;
        }
        object[] secondIds = AppendNativeTurn();
        string second = identicalReply ? first : "The second native reply is admitted in this same chat now";
        Check(second.Length == (identicalReply ? 43 : 57), "Second-reply fixture length drifted from the observed case.");
        Replace(secondIds, true, "GitHub Copilot", second);
        for (int i = 0; i < 4; i++)
        {
            object completed = Read();
            PollTurn(completed, false);
            Check((i == 3 || (bool)Get(completed, "HasNewBodyIdentity")) && (string)Get(completed, "Text") == second,
                "The later reply lost its existing fresh-body admission.");
            Check(ReferenceEquals(track.Invoke(tracker, new object[] { completed, false }), i == 2 ? completed : null),
                "Second-turn completion regressed or replayed the first reply.");
            if (i == 2) Retire(completed);
        }
        Check(!PollTurn(Read(), false), "Retiring the second turn replayed its idle snapshot.");
        object[] thirdIds = AppendNativeTurn();
        Replace(thirdIds, true, earlyLabel, new string('p', 76));
        object thirdPlaceholder = Read();
        PollTurn(thirdPlaceholder, true);
        Check((bool)Get(thirdPlaceholder, "HasNewBodyIdentity") && track.Invoke(tracker, new object[] { thirdPlaceholder, true }) == null,
            "The third native placeholder was blocked or prematurely completed.");
        string opening = "The third reply has a first paragraph before its tool.".PadRight(96, ' ') + ".";
        Replace(thirdIds, true, earlyLabel, opening, true);
        object withTool = Read();
        PollTurn(withTool, true);
        Check((bool)Get(withTool, "HasNewBodyIdentity") && (int)Get(withTool, "ToolItems") == 1 && (string)Get(withTool, "Text") == opening,
            "The third turn lost its tool-separated first body or included tool text.");
        Replace(thirdIds, true, earlyLabel, opening, true, new string('g', 76));
        object growing = Read();
        PollTurn(growing, true);
        Check(((string)Get(growing, "Text")).Length == 174 && (int)Get(growing, "BodyCount") == 2 &&
            track.Invoke(tracker, new object[] { growing, true }) == null, "The third multipart growth was missed or delivered while responding.");
        string finalBody = "The final multipart body remains separate from the tool.".PadRight(2237, 'x') + ".";
        Replace(thirdIds, true, "GitHub Copilot", opening, true, finalBody);
        for (int i = 0; i < 4; i++)
        {
            object completed = Read();
            PollTurn(completed, false);
            Check((i == 3 || (bool)Get(completed, "HasNewBodyIdentity")) && ((string)Get(completed, "Text")).Length == 2336 &&
                (int)Get(completed, "BodyCount") == 2 && (int)Get(completed, "ToolItems") == 1,
                "The long third reply lost admission, multipart shape or tool exclusion.");
            Check(ReferenceEquals(track.Invoke(tracker, new object[] { completed, false }), i == 2 ? completed : null),
                "The third consecutive long native reply was silent, premature or offered more than once.");
            if (i == 2) Retire(completed);
        }
        Check(!PollTurn(Read(), false), "The retired long third reply replayed on idle observation.");
        Check(messages.Any(message => message.Contains("fully exposed native empty responding turn")) &&
            messages.All(message => !message.Contains(first) && !message.Contains(second) && !message.Contains(earlyLabel == string.Empty ? "fixture question" : earlyLabel)),
            "Native startup lifecycle diagnostics were absent or exposed fixture content.");
    }

    private static void MonitorStartupReply(bool settleBeforeBody)
    {
        Type monitorType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReplyMonitor", true);
        Type registryType = assembly.GetType("VsCopilotChatVoice.Monitor.ReplyStreamRegistry", true);
        Type itemType = assembly.GetType("VsCopilotChatVoice.Monitor.ChatItemInfo", true);
        object registry = Activator.CreateInstance(registryType, Members, null, new object[] { null }, null);
        object delivery = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
            assembly.GetType("VsCopilotChatVoice.VisualStudio.ExplicitReplyDelivery", true));
        var messages = new List<string>();
        object monitor = Activator.CreateInstance(monitorType, Members, null, new object[]
            { delivery, registry, new Action<string>(messages.Add), new Action<Exception>(error => { throw error; }), CancellationToken.None }, null);
        object buffer = monitorType.GetField("transcript", Members).GetValue(monitor);
        MethodInfo startup = monitorType.GetMethod("ObserveStartup", Members);
        object[] ids = Enumerable.Range(0, 5).Select(_ => new object()).ToArray();
        object Item(string text, int id, params string[] markers) => Activator.CreateInstance(itemType, Members, null,
            new object[] { text, markers, markers.Length == 0 ? 1 : 5, ids[id] }, null);
        object user = Item("User", 0), question = Item("A neutral fixture question.", 1, "PART_FlowScrollViewer"),
            header = Item("GitHub Copilot", 2), footer = Item("Actions", 3, "PART_LikeButton");
        object Observe(params object[] rows)
        {
            Array items = Array.CreateInstance(itemType, rows.Length);
            for (int i = 0; i < rows.Length; i++) items.SetValue(rows[i], i);
            return buffer.GetType().GetMethod("Observe", Members).Invoke(buffer, new object[] { items, DateTime.UtcNow });
        }
        bool Startup(object snapshot, object[] logical, bool? responding)
        {
            if (startup != null) return (bool)startup.Invoke(monitor, new object[] { snapshot, logical, responding });
            // Frozen builds discarded the busy baseline and had only the idle, appended-question gate.
            buffer.GetType().GetMethod("BaselineLogicalRows", Members).Invoke(buffer, new object[] { null });
            return snapshot != null && (bool)buffer.GetType().GetMethod("TryBeginInitialReplyTurn", Members)
                .Invoke(buffer, new object[] { snapshot, logical });
        }
        Check(!Startup(Observe(), ids.Take(4).ToArray(), null), "Unknown metadata admitted an unrendered startup turn.");
        object empty = Observe(user, question, header, footer);
        Check(!Startup(empty, ids.Take(4).ToArray(), true), "An empty responding turn delivered a reply.");
        if (settleBeforeBody)
        {
            buffer.GetType().GetMethod("BaselineLogicalRows", Members).Invoke(buffer, new object[] { null });
            monitorType.GetField("needBaseline", Members).SetValue(monitor, false);
        }
        object opening = Observe(user, question, header, Item("The fresh opening paragraph.", 4, "PART_FlowScrollViewer"), footer);
        Check(Startup(opening, new[] { ids[0], ids[1], ids[2], ids[4], ids[3] }, false),
            "A chat switched while responding never admitted its fresh first body after the busy baseline.");
        Check((bool)Get(opening, "HasNewBodyIdentity") && !(bool)monitorType.GetField("needBaseline", Members).GetValue(monitor),
            "Startup confirmation lost body freshness or remained trapped in baseline settling.");
        Check(!Startup(opening, new[] { ids[0], ids[1], ids[2], ids[4], ids[3] }, true), "Startup armed the same reply twice.");
        object tracker = monitorType.GetField("tracker", Members).GetValue(monitor);
        tracker.GetType().GetMethod("BeginNewTurn", Members).Invoke(tracker, null);
        MethodInfo track = tracker.GetType().GetMethod("Observe", Members);
        for (int i = 0; i < 4; i++)
            Check(ReferenceEquals(track.Invoke(tracker, new object[] { opening, false }), i == 2 ? opening : null),
                "Startup completion skipped the three-observation gate or offered the reply twice.");
    }

    private static void MonitorStreamIdleCompletion()
    {
        Type monitorType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReplyMonitor", true);
        Type registryType = assembly.GetType("VsCopilotChatVoice.Monitor.ReplyStreamRegistry", true);
        Type snapshotType = assembly.GetType("VsCopilotChatVoice.Monitor.ChatReplySnapshot", true);
        Type plannerType = assembly.GetType("VsCopilotChatVoice.Monitor.ReplyStreamPlanner", true);
        const string first = "The streamed opening is already spoken.";
        const string tail = "Only this remaining paragraph should follow.";
        foreach (bool? responding in new bool?[] { false, null })
        {
            var messages = new List<string>();
            object registry = Activator.CreateInstance(registryType, Members, null, new object[] { null }, null);
            // Stream-only calls must not start the concrete delivery service's real metadata or ingress pipes.
            object delivery = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(
                assembly.GetType("VsCopilotChatVoice.VisualStudio.ExplicitReplyDelivery", true));
            object monitor = Activator.CreateInstance(monitorType, Members, null, new object[]
                { delivery, registry, new Action<string>(messages.Add), new Action<Exception>(error => { throw error; }), CancellationToken.None }, null);
            void Set(string name, object value) => monitorType.GetField(name, Members).SetValue(monitor, value);
            object Read(string name) => monitorType.GetField(name, Members).GetValue(monitor);
            object Invoke(string name, params object[] args) => monitorType.GetMethod(name, Members).Invoke(monitor, args);
            object Snapshot(string text)
            {
                object snapshot = Activator.CreateInstance(snapshotType, true);
                snapshotType.GetProperty("Text", Members).SetValue(snapshot, text);
                snapshotType.GetProperty("StreamText", Members).SetValue(snapshot, text);
                snapshotType.GetProperty("HasNewBodyIdentity", Members).SetValue(snapshot, true);
                return snapshot;
            }
            IList sent = (IList)Read("streamSent");
            object[] initialPlan = { sent, first + "\n\n", false, null, true };
            plannerType.GetMethod("Next", Static).Invoke(null, initialPlan);
            Array initial = (Array)initialPlan[3];
            Check(initial.Length == 1, "The idle-stream fixture did not seed exactly one committed opening.");
            sent.Add(initial.GetValue(0));
            registryType.GetMethod("Open", Members).Invoke(registry, new object[] { "idle-stream" });
            Set("streamId", "idle-stream");
            Set("sawResponding", true);
            Set("sawNewTurn", true);
            Set("streamGrewAt", DateTime.UtcNow.AddMinutes(-1));
            object idle = Snapshot(first + "\n\n");
            for (int i = 0; i < 3; i++)
            {
                Check(!(bool)Invoke("Streamed", idle, responding), "An existing stream started another delivery during an idle gap.");
                object[] state = { "idle-stream", null, false };
                Check((bool)registryType.GetMethod("TryGet", Members).Invoke(registry, state) && !(bool)state[2] &&
                    (string)Read("streamId") == "idle-stream" && sent.Count == 1,
                    "An expired no-growth interval closed the stream or forgot the already-spoken opening.");
            }
            Check(messages.Count(message => message.Contains("waiting for confirmed completion")) == 1,
                "An idle stream did not report its retained-prefix wait exactly once.");
            if (!responding.HasValue)
            {
                object growth = Snapshot(first + "\n\n" + tail + "\n\n");
                Invoke("Streamed", growth, true);
                Invoke("Streamed", growth, true);
                Check(sent.Count == 2 && !(bool)Read("streamStalled"), "Resumed growth did not append once and clear the idle-wait diagnostic.");
            }
            object final = Snapshot(first + "\n\n" + tail);
            object tracker = Read("tracker");
            MethodInfo observe = tracker.GetType().GetMethod("Observe", Members);
            for (int i = 0; i < 3; i++)
            {
                Invoke("Streamed", final, false);
                object completed = observe.Invoke(tracker, new object[] { final, false });
                Check(i == 2 ? ReferenceEquals(completed, final) : completed == null,
                    "Idle completion bypassed the three matching observation gate.");
                Check((string)Read("streamId") == "idle-stream", "The completion gate lost the original stream before finalization.");
                if (completed != null) Invoke("FinishStream", completed);
            }
            object[] finished = { "idle-stream", null, false };
            Check((bool)registryType.GetMethod("TryGet", Members).Invoke(registry, finished) && (bool)finished[2],
                "Confirmed completion did not close the original stream.");
            object[] appended = ((IEnumerable)finished[1]).Cast<object>().ToArray();
            Check(appended.Length == 1 && (string)Get(appended[0], "Block").GetType().GetField("Text").GetValue(Get(appended[0], "Block")) == tail,
                "Finalization replayed the opening, duplicated resumed growth or dropped the remaining paragraph.");
            Check(Read("streamId") == null && sent.Count == 0 && observe.Invoke(tracker, new object[] { final, false }) == null,
                "Finalization retained an active stream or offered the finished reply twice.");
        }
    }

    private static void ReceiptAndVersion()
    {
        Type blockType = assembly.GetType("VsCopilotChatVoice.History.CapturedReplyBlock", true);
        object block = Activator.CreateInstance(blockType, Members, null, new object[] { "receipt", "paragraph", "Receipt fixture body.", 0 }, null);
        Array blocks = Array.CreateInstance(blockType, 1); blocks.SetValue(block, 0);
        var instant = new DateTimeOffset(2020, 2, 3, 4, 5, 6, TimeSpan.Zero);
        object reply = Activator.CreateInstance(assembly.GetType("VsCopilotChatVoice.History.CapturedReply", true), Members, null,
            new object[] { "receipt-fixture", blocks, null, null, 21, instant }, null);
        string Receipt(DateTimeOffset value) => "Received: " + value.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", System.Globalization.CultureInfo.InvariantCulture);
        string expected = Receipt(instant);
        string expectedVersion = "VS Copilot Chat Voice " + assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>().InformationalVersion.Split('+')[0];
        var observed = new ConcurrentBag<Task>();
        var backend = new FakeBackend();
        object Create() => viewType.GetMethod("CreateDelivered", Static).Invoke(null, new object[]
            { backend.Proxy, Path.Combine(directory, "receipt-version.txt"), reply, new Action(() => { }), new Action<Task>(observed.Add) });
        object view = Create();
        try
        {
            RichTextBox reader = Field<RichTextBox>(view, "reader");
            Paragraph[] Receipts(object value) => Field<RichTextBox>(value, "reader").Document.Blocks.Cast<Paragraph>()
                .Where(p => AutomationProperties.GetAutomationId(p).StartsWith("NativeReaderSectionReceivedAt-", StringComparison.Ordinal)).ToArray();
            string Text(Paragraph value) => new TextRange(value.ContentStart, value.ContentEnd).Text;
            Paragraph receipt = Receipts(view).Single();
            TextBlock version = Field<TextBlock>(view, "extensionVersion");
            Check(Text(receipt) == expected, "Section receipt did not use the original date, seconds and local UTC offset.");
            Check(version.Text == expectedVersion && !version.Text.Contains("+"), "Reader version did not use the loaded extension's informational version without build metadata.");
            Check(AutomationProperties.GetAutomationId(receipt) == "NativeReaderSectionReceivedAt-receipt" &&
                AutomationProperties.GetName(receipt) == expected && AutomationProperties.GetLiveSetting(receipt) == AutomationLiveSetting.Off && !receipt.Focusable,
                "Section receipt lost its accessible text/stable ID or introduced a focus stop/live announcement.");
            Check(AutomationProperties.GetAutomationId(version) == "NativeReaderExtensionVersion" &&
                UIElementAutomationPeer.CreatePeerForElement(version).GetName() == version.Text &&
                AutomationProperties.GetLiveSetting(version) == AutomationLiveSetting.Off && !version.Focusable,
                "Version header accessibility changed.");
            Check(DockPanel.GetDock(version) == Dock.Top && reader.Document.Blocks.FirstBlock == receipt && receipt.NextBlock != null &&
                Text(receipt.NextBlock as Paragraph) == "Receipt fixture body.", "The receipt is not immediately above its received section.");
            Check(viewType.GetField("receivedAt", Members) == null && receipt.FontSize == 11 && receipt.FontStyle == FontStyles.Italic &&
                receipt.FontWeight == FontWeights.Normal, "Receipt stayed in the header or lost its distinct small italic style.");
            object segments = viewType.GetField("detailed", Members).GetValue(view);
            object position = assembly.GetType("ReadAlongTrial.ReadingNavigation", true).GetMethod("FromTextPointer")
                .Invoke(null, new object[] { segments, receipt.ContentStart });
            Check(position == null && (int)Get(Owner(view), "SegmentCount") == 1, "A timestamp became a seek target or spoken section.");
            Void(view, "SetFrameAvailable", true, null);
            Await(Call(view, "TogglePlaybackAsync"));
            Check(Text(receipt) == expected && backend.Latest.Last.Text == "Receipt fixture body.", "Playback changed the section receipt timestamp or spoke metadata.");
            Await(Call(view, "StopAsync"));
            Void(view, "BeginStream");
            Type appendType = assembly.GetType("ReadAlongTrial.ReplyBlock", true);
            object appended = Activator.CreateInstance(appendType);
            appendType.GetField("Id").SetValue(appended, "appended");
            appendType.GetField("Kind").SetValue(appended, "paragraph");
            appendType.GetField("Text").SetValue(appended, "Later streamed text.");
            Type receivedType = assembly.GetType("VsCopilotChatVoice.Monitor.ReceivedReplyBlock", true);
            Array additions = Array.CreateInstance(receivedType, 1);
            additions.SetValue(Activator.CreateInstance(receivedType, Members, null, new[] { appended, (object)instant.AddMinutes(2) }, null), 0);
            Void(view, "AppendBlocks", additions);
            Paragraph[] receipts = Receipts(view);
            Check(receipts.Length == 2 && Text(receipts[0]) == expected && Text(receipts[1]) == Receipt(instant.AddMinutes(2)) &&
                (int)Get(view, "StreamApplied") == 1 && (int)Get(Owner(view), "SegmentCount") == 2,
                "Later sections lost their own receipt time, changed the prefix time or created spoken timestamp sections.");
            object reopened = Create();
            try
            {
                Void(reopened, "BeginStream"); Void(reopened, "AppendBlocks", additions); Void(reopened, "EndStream");
                Check(Receipts(reopened).Select(Text).SequenceEqual(receipts.Select(Text)), "Recreating the view replaced original section receipt times.");
            }
            finally { ((IDisposable)reopened).Dispose(); }
            Void(view, "EndStream");
            Await(Call(view, "TogglePlaybackAsync"));
            Check(backend.Latest.Last.Text == "Receipt fixture body.", "Replay started on receipt metadata.");
            backend.Latest.Finish(); Settle();
            Check(backend.Latest.Last.Text == "Later streamed text.", "Appended section playback read a timestamp or replayed the prefix.");
            Await(Call(view, "StopAsync"));
            foreach (bool highContrast in new[] { true, false })
            {
                Void(view, "ApplyTheme", highContrast);
                var foreground = (SolidColorBrush)reader.Foreground;
                Check(receipts.All(p => p.Inlines.OfType<Run>().All(r => ((SolidColorBrush)r.Foreground).Color == foreground.Color)),
                    "Section receipts lost reader/High Contrast foreground colors.");
            }
            foreach (double width in new[] { 250d, 600d })
            {
                var element = (FrameworkElement)view;
                element.Measure(new Size(width, 600)); element.Arrange(new Rect(0, 0, width, 600)); element.UpdateLayout();
                Check(reader.ExtentWidth <= reader.ViewportWidth + 1 && version.TextWrapping == TextWrapping.Wrap && version.ActualWidth <= width &&
                    receipts.All(p => Text(p).StartsWith("Received: ", StringComparison.Ordinal)), "Section receipt metadata clipped in a narrow reader.");
            }
            reader.SelectAll();
            Check(reader.Selection.Text.Contains(expected) && reader.Selection.Text.Contains(Receipt(instant.AddMinutes(2))) &&
                reader.Selection.Text.Contains("Receipt fixture body.") && reader.Selection.Text.Contains("Later streamed text."),
                "Select All omitted earlier sections or their timestamps from the plain-text selection.");
            using (var richText = new MemoryStream())
            {
                reader.Selection.Save(richText, DataFormats.Rtf);
                richText.Position = 0;
                var copied = new FlowDocument();
                var range = new TextRange(copied.ContentStart, copied.ContentEnd);
                range.Load(richText, DataFormats.Rtf);
                Check(range.Text.Contains(expected) && range.Text.Contains(Receipt(instant.AddMinutes(2))) &&
                    range.Text.Contains("Receipt fixture body.") && range.Text.Contains("Later streamed text."),
                    "Rich-text copying omitted a received section or its timestamp.");
                Check(copied.Blocks.OfType<Paragraph>().Where(p => new TextRange(p.ContentStart, p.ContentEnd).Text.StartsWith("Received:", StringComparison.Ordinal))
                    .All(p => p.FontStyle == FontStyles.Italic || p.Inlines.All(i => i.FontStyle == FontStyles.Italic)),
                    "Rich-text copying lost the distinct timestamp font style.");
            }
        }
        finally { ((IDisposable)view).Dispose(); foreach (Task work in observed) Await(work); }
        using (var prepared = new Fixture())
            Check(!new TextRange(prepared.Reader.Document.ContentStart, prepared.Reader.Document.ContentEnd).Text.Contains("Received:"),
                "The waiting/preview view fabricated section receipt timestamps.");
    }

    private static void NativeReplyPlaybackStreamReceipts()
    {
        using (var f = new PlaybackFixture())
        {
            var instant = new DateTimeOffset(2020, 3, 4, 5, 6, 7, TimeSpan.Zero);
            Type registryType = assembly.GetType("VsCopilotChatVoice.Monitor.ReplyStreamRegistry", true);
            object registry = Activator.CreateInstance(registryType, Members, null, new object[] { new Func<DateTimeOffset>(() => instant) }, null);
            f.Adapter.GetType().GetProperty("Streams", Members).SetValue(f.Adapter, registry);
            f.Preferences(true, "ReadAll"); f.Deliver("before-stream"); f.Playing(1);
            object reply = f.Capture("timed-stream");
            registryType.GetMethod("Open", Members).Invoke(registry, new object[] { "timed-stream" });
            f.Receive(reply);
            Type blockType = assembly.GetType("ReadAlongTrial.ReplyBlock", true);
            object block = Activator.CreateInstance(blockType);
            blockType.GetField("Id").SetValue(block, "tail");
            blockType.GetField("Kind").SetValue(block, "paragraph");
            blockType.GetField("Text").SetValue(block, "Queued streamed section.");
            Array blocks = Array.CreateInstance(blockType, 1); blocks.SetValue(block, 0);
            Check((bool)registryType.GetMethod("Append", Members).Invoke(registry, new object[] { "timed-stream", blocks }), "Queued timed stream append failed.");
            instant = instant.AddHours(1);
            registryType.GetMethod("Close", Members).Invoke(registry, new object[] { "timed-stream" });
            f.Finish(); f.Playing(2);
            Paragraph[] receipts = Field<RichTextBox>(f.View, "reader").Document.Blocks.Cast<Paragraph>()
                .Where(p => AutomationProperties.GetAutomationId(p).StartsWith("NativeReaderSectionReceivedAt-", StringComparison.Ordinal)).ToArray();
            string expected = "Received: " + instant.AddHours(-1).ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", System.Globalization.CultureInfo.InvariantCulture);
            Check(receipts.Length == 2 && new TextRange(receipts[1].ContentStart, receipts[1].ContentEnd).Text == expected &&
                (int)Get(f.View, "StreamApplied") == 1, "Queued presentation replaced a section's original admission time.");
            registryType.GetMethod("Close", Members).Invoke(registry, new object[] { "timed-stream" });
            Check((int)Get(f.View, "StreamApplied") == 1 && Field<RichTextBox>(f.View, "reader").Document.Blocks.Count == 4,
                "Stream resynchronization duplicated receipt metadata or sections.");
            f.Finish();
            Check(f.Backend.Latest.Last.Text == "Queued streamed section.", "Queued streaming read timestamp metadata instead of the appended section.");
            f.Finish();
            Check(f.Errors.Count == 0, "Timed stream playback reported an error.");
        }
    }

    private static void CopiedReplyContent()
    {
        Type type = assembly.GetType("VsCopilotChatVoice.VisualStudio.CopiedReply", true);
        MethodInfo read = type.GetMethod("Read", Static);
        object Read(string value) => read.Invoke(null, new object[] { new Func<string>(() => value) });
        int reads = 0;
        const string text = "Literal ** marker <tag> & code.\r\n\r\n  Second line \uD83D\uDE00.";
        object reply = read.Invoke(null, new object[] { new Func<string>(() => { reads++; return text; }) });
        Check(reads == 1, "Manual action did not read its supplied clipboard exactly once.");
        Check(((IList)Get(reply, "Detailed")).Count == 2 && Get(reply, "Concise") == null &&
            (string)Get(reply, "Metadata") == "ManuallyCopiedPlainText", "Copied text fabricated variants, origin or empty sections.");
        foreach (string invalid in new[] { null, "", " \r\n\t", new string('x', 100001), "bad\0text", "bad\uD800", string.Join("\n", Enumerable.Repeat("line", 129)) })
            Reject(() => Read(invalid), typeof(ArgumentException), "Invalid copied reply");
        Check(((IList)Get(Read(new string('x', 100000)), "Detailed")).Count == 1 &&
            ((IList)Get(Read(string.Join("\n", Enumerable.Repeat("line", 128))), "Detailed")).Count == 128,
            "Copied text limits rejected exact supported boundaries.");
        Check((string)Get(Read("a\rb\nc\r\nd"), "Metadata") == "ManuallyCopiedPlainText" &&
            ((IList)Get(Read("a\rb\nc\r\nd"), "Detailed")).Count == 4, "Copied text line endings were not normalized.");
        Check((string)Get(Read(text), "ReplyId") != (string)Get(reply, "ReplyId"), "Two explicit imports shared a reply identity.");
        string path = Path.Combine(directory, "copied-version.txt");
        var backend = new FakeBackend();
        var observed = new ConcurrentBag<Task>();
        object view = viewType.GetMethod("CreateDelivered", Static).Invoke(null,
            new object[] { backend.Proxy, path, reply, new Action(() => { }), new Action<Task>(observed.Add) });
        try
        {
            Check(AutomationProperties.GetName((DependencyObject)view) == "Manually copied reply voice reader",
                "Copied reply was presented as an automatically captured native reply.");
            RichTextBox reader = Field<RichTextBox>(view, "reader");
            string displayed = new TextRange(reader.Document.ContentStart, reader.Document.ContentEnd).Text;
            Check(displayed.Contains("Literal ** marker <tag> & code.") && displayed.Contains("Second line \uD83D\uDE00."),
                "Copied literal markers, XML-looking text or Unicode were interpreted/lost.");
            Check(!File.Exists(path), "Copied reply wrote a remembered reading-mode preference.");
            Void(view, "SetFrameAvailable", true, null);
            Check(backend.Launches.Count == 0 && Phase(view) == "Stopped", "Importing copied text automatically started speech.");
            Await(Call(view, "TogglePlaybackAsync"));
            Check(Phase(view) == "Speaking" && backend.Latest.Last.Text == "Literal ** marker <tag> & code.",
                "Explicit copied-reply playback did not use the literal text through the existing backend.");
            Await(Call(view, "HideAsync", true));
            Await(Call(view, "NavigateAsync", 1, true));
            using (var prepared = new Fixture())
            using (var pane = new PaneFixture(prepared, reply))
            {
                pane.Host.Content = view;
                int launches = backend.Launches.Count;
                Await(pane.Present(reply, token => Task.FromResult(true)));
                Check(ReferenceEquals(pane.Host.Content, view) && Phase(view) == "Stopped" && Segment(view) == 1 &&
                    backend.Launches.Count == launches,
                    "Reopening copied text lost position or restarted speech.");
            }
            Await(Call(view, "RetirePlaybackAsync"));
            Check(backend.Latest.Disposals == 1, "Copied view retirement lost its owned external session cleanup.");
        }
        finally { ((IDisposable)view).Dispose(); foreach (Task work in observed) Await(work); }
    }

    private static void ExplicitDeliveredContent()
    {
        var request = new VsCopilotChatVoice.Bridge.ExplicitReplyRequest
        {
            ClientPid = System.Diagnostics.Process.GetCurrentProcess().Id, InstanceId = Guid.NewGuid(), SessionId = Guid.NewGuid(),
            ClientId = "actual-native-reply", Epoch = Guid.NewGuid(), ReplyId = "delivered-one", Completed = true,
            Detailed = new[] { new ReadAlongTrial.ReplyBlock { Id = "body", Kind = "paragraph", Text = "Detailed delivered test reply." } },
            Concise = new[] { new ReadAlongTrial.ReplyBlock { Id = "body", Kind = "paragraph", Text = "Brief delivered reply." } }
        };
        string json = System.Text.Encoding.UTF8.GetString(VsCopilotChatVoice.Bridge.BridgeProtocol.Serialize(request));
        object parsed = assembly.GetType("VsCopilotChatVoice.Bridge.ExplicitReplyProtocol", true).GetMethod("ParseRequest", Static).Invoke(null, new object[] { json });
        Type targetType = assembly.GetType("VsCopilotChatVoice.Bridge.BridgeTarget", true);
        var target = new VsCopilotChatVoice.Bridge.BridgeTarget { SessionId = request.SessionId, ClientId = request.ClientId,
            Epoch = request.Epoch, Status = "Observed", Trusted = true, Responding = false };
        object targets;
        using (var stream = new MemoryStream(VsCopilotChatVoice.Bridge.BridgeProtocol.Serialize(new[] { target })))
            targets = new System.Runtime.Serialization.Json.DataContractJsonSerializer(targetType.MakeArrayType()).ReadObject(stream);
        Type inboxType = assembly.GetType("VsCopilotChatVoice.Bridge.ExplicitReplyInbox", true);
        using (var inbox = (IDisposable)Activator.CreateInstance(inboxType, Members, null, new object[] { request.InstanceId }, null))
        {
            Check((string)inboxType.GetMethod("Receive", Members).Invoke(inbox, new[] { parsed, targets }) == "Added", "Actual native inbox refused explicit content.");
            object reply = inboxType.GetMethod("Latest", Members).Invoke(inbox, new[] { targets });
            request.ReplyId = "delivered-two";
            json = System.Text.Encoding.UTF8.GetString(VsCopilotChatVoice.Bridge.BridgeProtocol.Serialize(request));
            parsed = assembly.GetType("VsCopilotChatVoice.Bridge.ExplicitReplyProtocol", true).GetMethod("ParseRequest", Static).Invoke(null, new object[] { json });
            Check((string)inboxType.GetMethod("Receive", Members).Invoke(inbox, new[] { parsed, targets }) == "Added", "Actual native inbox refused the next explicit reply.");
            PresentationOrchestration(reply, inboxType.GetMethod("Latest", Members).Invoke(inbox, new[] { targets }));
            var backend = new FakeBackend();
            string path = Path.Combine(directory, "delivered-version.txt");
            var observed = new ConcurrentBag<Task>();
            object view = viewType.GetMethod("CreateDelivered", Static).Invoke(null,
                new object[] { backend.Proxy, path, reply, new Action(() => { }), new Action<Task>(observed.Add) });
            try
            {
                using (var prepared = new Fixture())
                {
                    Type paneType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReaderToolWindow", true);
                    var host = (ContentControl)paneType.GetMethod("CreateNativeHost", Static).Invoke(null, new[] { prepared.View });
                    var capturedRoot = new Border { Child = host };
                    capturedRoot.Measure(new Size(800, 600));
                    capturedRoot.Arrange(new Rect(0, 0, 800, 600));
                    capturedRoot.UpdateLayout();
                    Check(host.IsAncestorOf((DependencyObject)prepared.View) && !host.Focusable && !host.IsTabStop,
                        "Native host did not display its initial child or added a keyboard stop.");
                    host.Content = view;
                    capturedRoot.Measure(new Size(800, 600));
                    capturedRoot.Arrange(new Rect(0, 0, 800, 600));
                    capturedRoot.UpdateLayout();
                    Check(ReferenceEquals(capturedRoot.Child, host) && host.IsAncestorOf((DependencyObject)view) &&
                        !host.IsAncestorOf((DependencyObject)prepared.View),
                        "The retained frame root still displayed the replaced fixture instead of the supplied view.");
                    host.Content = null;
                    Check(!host.IsAncestorOf((DependencyObject)view), "Host retirement retained the supplied visual.");
                }
                Void(view, "SetFrameAvailable", true, null);
                Check(AutomationProperties.GetName((DependencyObject)view).Contains("Explicitly delivered"), "Delivered view still claims it is a prepared fixture.");
                Check(Phase(view) == "Stopped" && !(bool)Get(Owner(view), "IsConcise"), "Delivered view autoplayed or did not use the Detailed reply.");
                string shown = new TextRange(Field<RichTextBox>(view, "reader").Document.ContentStart,
                    Field<RichTextBox>(view, "reader").Document.ContentEnd).Text;
                Check(shown.Contains("Detailed delivered test reply") && !shown.Contains("Brief delivered reply"),
                    "Delivered view did not display only the supplied Detailed text.");
                Check(!File.Exists(path), "Delivered view wrote a reading-mode preference.");
            }
            finally { ((IDisposable)view).Dispose(); foreach (Task task in observed) Await(task); }
        }
    }

    private static async Task<T> AdaptPlaybackPresentation<T>(Func<object, CancellationToken, Task<object>> present,
        object reply, CancellationToken cancellation) => (T)await present(reply, cancellation);

    private sealed class PlaybackFixture : IDisposable
    {
        private readonly Type adapterType = assembly.GetType("VsCopilotChatVoice.VisualStudio.NativeReplyPlayback", true);
        private readonly Type inboxType = assembly.GetType("VsCopilotChatVoice.Bridge.ExplicitReplyInbox", true);
        private readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
        private readonly object inbox, targets;
        private readonly Guid instance = Guid.NewGuid(), session = Guid.NewGuid(), epoch = Guid.NewGuid();
        private const string Client = "native-playback-test";
        internal readonly object Adapter;
        internal readonly FakeBackend Backend;
        internal readonly List<object> Replies = new List<object>(), Presented = new List<object>(), Views = new List<object>();
        internal readonly List<Exception> Errors = new List<Exception>();
        internal readonly ConcurrentBag<Task> Observed = new ConcurrentBag<Task>();
        internal readonly string PreferencePath = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".txt");
        internal object View;
        internal Func<object, CancellationToken, Task<object>> Presenter;
        internal bool FrameAvailable = true;
        internal int Hides;

        internal PlaybackFixture(FakeBackend backend = null)
        {
            Backend = backend ?? new FakeBackend();
            inbox = Activator.CreateInstance(inboxType, Members, null, new object[] { instance }, null);
            var target = new VsCopilotChatVoice.Bridge.BridgeTarget
            { SessionId = session, ClientId = Client, Epoch = epoch, Status = "Observed", Trusted = true, Responding = false };
            using (var stream = new MemoryStream(VsCopilotChatVoice.Bridge.BridgeProtocol.Serialize(new[] { target })))
                targets = new System.Runtime.Serialization.Json.DataContractJsonSerializer(
                    assembly.GetType("VsCopilotChatVoice.Bridge.BridgeTarget", true).MakeArrayType()).ReadObject(stream);
            Type originType = assembly.GetType("VsCopilotChatVoice.History.CapturedConversationIdentity", true);
            object origin = Activator.CreateInstance(originType, instance, session, Client);
            ConstructorInfo constructor = adapterType.GetConstructors(Members).Single();
            Type callbackType = constructor.GetParameters()[2].ParameterType;
            ParameterExpression reply = Expression.Parameter(callbackType.GetGenericArguments()[0], "reply");
            ParameterExpression cancellation = Expression.Parameter(typeof(CancellationToken), "cancellation");
            MethodInfo convert = typeof(NativeReaderRegressionTests).GetMethod(nameof(AdaptPlaybackPresentation), Static).MakeGenericMethod(viewType);
            Delegate callback = Expression.Lambda(callbackType, Expression.Call(convert,
                Expression.Constant(new Func<object, CancellationToken, Task<object>>(PresentAsync)),
                Expression.Convert(reply, typeof(object)), cancellation), reply, cancellation).Compile();
            Adapter = constructor.Invoke(new object[] { dispatcher, origin, callback, new Action<Exception>(Errors.Add), CancellationToken.None });
            Check(!adapterType.IsPublic, "Native playback widened the public API.");
        }

        internal object Capture(string id)
        {
            var request = new VsCopilotChatVoice.Bridge.ExplicitReplyRequest
            {
                ClientPid = System.Diagnostics.Process.GetCurrentProcess().Id, InstanceId = instance, SessionId = session,
                ClientId = Client, Epoch = epoch, ReplyId = id, Completed = true,
                Detailed = new[] { new ReadAlongTrial.ReplyBlock { Id = "body", Kind = "paragraph", Text = "Detailed reply " + id + "." } },
                Concise = new[] { new ReadAlongTrial.ReplyBlock { Id = "body", Kind = "paragraph", Text = "Brief reply " + id + "." } }
            };
            string json = System.Text.Encoding.UTF8.GetString(VsCopilotChatVoice.Bridge.BridgeProtocol.Serialize(request));
            object parsed = assembly.GetType("VsCopilotChatVoice.Bridge.ExplicitReplyProtocol", true)
                .GetMethod("ParseRequest", Static).Invoke(null, new object[] { json });
            Check((string)inboxType.GetMethod("Receive", Members).Invoke(inbox, new[] { parsed, targets }) == "Added",
                "Playback fixture did not retain an actual inbox reply.");
            object retained = inboxType.GetMethod("Latest", Members).Invoke(inbox, new[] { targets });
            Replies.Add(retained);
            return retained;
        }

        internal bool IsRetained(object reply) => (bool)inboxType.GetMethod("IsRetained", Members)
            .Invoke(inbox, new object[] { targets, session, Client, epoch, reply });
        internal object Deliver(string id) { object reply = Capture(id); Receive(reply); return reply; }
        internal void Receive(object reply, bool allowAutomatic = true) => Invoke("Receive", reply, allowAutomatic);
        internal string PolicyPhase => Get(Adapter, "Phase").ToString();
        internal void Preferences(bool enabled, string policy = "FinishCurrentThenLatest", bool replay = false) =>
            Invoke("SetPreferences", enabled, Enum.Parse(assembly.GetType("VsCopilotChatVoice.History.ReplyQueuePolicy", true), policy), replay);
        internal object Invoke(string method, params object[] args) => adapterType.GetMethod(method, Members).Invoke(Adapter, args);
        internal Task Work => (Task)adapterType.GetField("commandWork", Members).GetValue(Adapter);
        internal void Playing(int presentations) => PumpUntil(() => Presented.Count == presentations &&
            View != null && Phase(View) == "Speaking" && PolicyPhase == "Playing");
        internal void Finish() { Backend.Latest.Finish(); Settle(); }

        private async Task<object> PresentAsync(object reply, CancellationToken cancellation)
        {
            Check(dispatcher.CheckAccess() && Replies.Any(value => ReferenceEquals(value, reply)) && IsRetained(reply),
                "Adapter presentation did not receive the canonical actual-inbox reference on its dispatcher.");
            Presented.Add(reply);
            if (Presenter != null) return await Presenter(reply, cancellation);
            object previous = View;
            if (previous != null) await Call(previous, "StopAsync");
            return await dispatcher.InvokeAsync(() =>
            {
                cancellation.ThrowIfCancellationRequested();
                if (previous != null) ((IDisposable)previous).Dispose();
                return CreateView(reply);
            }).Task;
        }

        internal object CreateView(object reply)
        {
            View = viewType.GetMethod("CreateDelivered", Static).Invoke(null,
                new object[] { Backend.Proxy, PreferencePath, reply, new Action(() => Hides++), new Action<Task>(Observed.Add) });
            Views.Add(View);
            Void(View, "SetFrameAvailable", FrameAvailable, FrameAvailable ? null : "fixture frame unavailable");
            return View;
        }

        public void Dispose() => Dispose(true);

        internal void Dispose(bool settle)
        {
            foreach (Launch launch in Backend.Launches) launch.Session.CancelReady.TrySetResult(true);
            Await((Task)Invoke("RetireAsync"));
            foreach (object view in Views) ((IDisposable)view).Dispose();
            foreach (Task task in Observed) Await(task);
            ((IDisposable)inbox).Dispose();
            if (settle) Settle();
        }
    }

    private static void NativeReplyPlaybackPreferencesAndDuplicates()
    {
        using (var f = new PlaybackFixture())
        {
            f.Deliver("A"); object latest = f.Deliver("B"); Settle();
            Check(f.PolicyPhase == "Stopped" && f.Presented.Count == 0 && f.Backend.Launches.Count == 0,
                "Speaker Off launched or presented captured replies.");
            f.Preferences(true); f.Preferences(true, "ReadAll"); Settle();
            Check(f.Presented.Count == 0 && f.Backend.Launches.Count == 0, "Passive preferences replayed retained history.");
            f.Preferences(true, replay: true); f.Playing(1);
            Check(ReferenceEquals(f.Presented.Single(), latest) && f.Backend.Latest.Last.Text == "Detailed reply B.",
                "Explicit Speaker enable did not play the latest canonical supplied reply.");
            f.Receive(latest); f.Finish(); f.Receive(latest); Settle();
            Check(f.PolicyPhase == "Stopped" && f.Presented.Count == 1 && f.Backend.Launches.Count == 1 && f.Errors.Count == 0,
                "Duplicate delivery replayed playback or failed after completion.");
        }
    }

    private static void NativeReplyPlaybackQueuePolicies()
    {
        foreach (string policy in new[] { "FinishCurrentThenLatest", "ReadAll" })
        using (var f = new PlaybackFixture())
        {
            f.Preferences(true, policy); object a = f.Deliver("A"); f.Playing(1);
            object b = f.Deliver("B"), c = f.Deliver("C"); Settle();
            Check(f.Presented.Count == 1 && f.Backend.Launches.Count == 1 && f.IsRetained(b), "Queued replies interrupted current speech or lost B.");
            f.Finish(); f.Playing(2);
            Check(ReferenceEquals(f.Presented[0], a) && ReferenceEquals(f.Presented[1], policy == "ReadAll" ? b : c),
                policy + " selected the wrong second reply.");
            if (policy == "ReadAll") { f.Finish(); f.Playing(3); Check(ReferenceEquals(f.Presented[2], c), "ReadAll reordered C."); }
            f.Finish();
            Check(f.PolicyPhase == "Stopped" && f.IsRetained(b) && f.Errors.Count == 0 &&
                f.Backend.Launches.Count == (policy == "ReadAll" ? 3 : 2), policy + " replayed or discarded retained history.");
        }
    }

    private static void NativeReplyPlaybackImmediateRetirement()
    {
        using (var f = new PlaybackFixture(new FakeBackend { Configure = s => s.HoldCancel = true }))
        {
            f.Preferences(true, "SwitchImmediately"); f.Deliver("A"); f.Playing(1);
            FakeSession old = f.Backend.Latest; Action<long> lateCompletion = old.Completed; long oldGeneration = old.Last.Generation;
            object b = f.Deliver("B"); PumpUntil(() => old.Cancels == 1);
            object c = f.Deliver("C"); lateCompletion?.Invoke(oldGeneration); Settle();
            Check(f.PolicyPhase == "Stopping" && old.Disposals == 0 && f.Presented.Count == 1 && f.Backend.Launches.Count == 1,
                "SwitchImmediately acknowledged Stop or replaced A before held cancellation retired.");
            old.CancelReady.SetResult(true); f.Playing(2);
            Check(old.Disposals == 1 && ReferenceEquals(f.Presented[1], c) && f.IsRetained(b) && f.Backend.Launches.Count == 2 && f.Errors.Count == 0,
                "SwitchImmediately failed true retirement/latest selection or accepted stale completion.");
        }
    }

    private static void NativeReplyPlaybackCompletionBeforeDeferredStop()
    {
        using (var f = new PlaybackFixture(new FakeBackend { Configure = s => s.HoldCancel = true }))
        {
            f.Preferences(true, "SwitchImmediately"); f.Deliver("A"); f.Playing(1); Settle();
            FakeSession old = f.Backend.Latest;
            // Queue real completion first, then submit Stop without pumping its deferred dispatcher callback.
            old.Finish(); object b = f.Deliver("B");
            Check(f.PolicyPhase == "Stopping" && old.Cancels == 0, "Deferred Stop race was not established.");
            PumpUntil(() => old.Cancels == 1); Settle();
            Check(f.PolicyPhase == "Stopping" && old.Disposals == 0 && f.Presented.Count == 1 && f.Backend.Launches.Count == 1,
                "Completion displaced the pending Stop or acknowledged retirement before held cancellation.");
            old.CancelReady.SetResult(true); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], b) && old.Disposals == 1 && f.Backend.Launches.Count == 2 && f.Errors.Count == 0,
                "Completion before deferred Stop lost its acknowledgement or blocked the queued replacement.");
        }
    }

    private static void NativeReplyPlaybackRapidSpeakerOffOn()
    {
        using (var f = new PlaybackFixture(new FakeBackend { Configure = s => s.HoldCancel = true }))
        {
            f.Preferences(true); f.Deliver("A"); f.Playing(1); object b = f.Deliver("B"); FakeSession old = f.Backend.Latest;
            f.Preferences(false); object latest = f.Deliver("C"); f.Preferences(true, replay: true);
            PumpUntil(() => old.Cancels == 1); Settle();
            Check(f.PolicyPhase == "Stopping" && old.Disposals == 0 && f.Presented.Count == 1 && f.Backend.Launches.Count == 1,
                "Rapid Speaker Off/On bypassed pending cancellation retirement.");
            old.CancelReady.SetResult(true); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], latest) && old.Disposals == 1 && f.IsRetained(b) &&
                f.Backend.Latest.Last.Text == "Detailed reply C." && f.Errors.Count == 0,
                "Explicit enable during Stopping lost the latest replay or revived cleared pending B.");
        }
    }

    private static void NativeReplyPlaybackStoppedReplay()
    {
        foreach (bool complete in new[] { false, true })
        using (var f = new PlaybackFixture())
        {
            f.Preferences(true); object a = f.Deliver("A"); f.Playing(1);
            if (complete) f.Finish(); else Await(Call(f.View, "StopFromUserAsync"));
            PumpUntil(() => f.PolicyPhase == "Stopped");
            object retainedView = f.View;
            Check(f.PolicyPhase == "Stopped" && f.Backend.Launches.Count == 1, "Stop/completion started speech or changed the stopped policy.");
            f.Presenter = (reply, token) => Task.FromResult(retainedView);
            Await(Call(retainedView, "TogglePlaybackAsync")); f.Playing(2);
            Check(ReferenceEquals(f.View, retainedView) && ReferenceEquals(f.Presented[1], a) &&
                f.Backend.Launches.Count == (complete ? 1 : 2) && f.Backend.Latest.Speeches.Count == (complete ? 2 : 1) && f.Backend.Latest.Last.Text == "Detailed reply A." && f.Errors.Count == 0,
                "Play after stopped/finished used an inapplicable Resume instead of explicit latest replay.");
        }
    }

    private static void NativeReplyPlaybackManualAttachment()
    {
        using (var f = new PlaybackFixture(new FakeBackend { Configure = s => s.HoldCancel = true }))
        {
            f.Preferences(true); object a = f.Deliver("A"); f.Playing(1); FakeSession old = f.Backend.Latest;
            Check((bool)f.Invoke("IsDisplaying", a), "Automatic playback did not track its displayed canonical reply.");
            Reject(() => f.Invoke("AttachManualView", f.View, a), typeof(InvalidOperationException), "Manual attachment during playback");
            Task stop = (Task)f.Invoke("StopAsync"); PumpUntil(() => old.Cancels == 1);
            Reject(() => f.Invoke("AttachManualView", f.View, a), typeof(InvalidOperationException), "Manual attachment before true retirement");
            Check(!stop.IsCompleted && old.Disposals == 0 && f.Presented.Count == 1, "Manual replacement Stop acknowledged held cancellation early.");
            old.CancelReady.SetResult(true); Await(stop);
            object b = f.Capture("B"); f.Receive(b, false); object manual = f.CreateView(b);
            using (var foreign = new PlaybackFixture())
            {
                object sameId = foreign.Capture("B");
                Reject(() => f.Invoke("AttachManualView", manual, sameId), typeof(InvalidOperationException), "Noncanonical manual reply attachment");
                Check(!(bool)f.Invoke("IsDisplaying", sameId), "Displayed identity matched a foreign same-ID reply.");
            }
            f.Invoke("AttachManualView", manual, b); Settle();
            Check(f.PolicyPhase == "Stopped" && Phase(manual) == "Stopped" && f.Presented.Count == 1 &&
                f.Backend.Launches.Count == 1 && !(bool)f.Invoke("IsDisplaying", a) && (bool)f.Invoke("IsDisplaying", b),
                "Manual Receive(false)/attachment autoplayed or retained the wrong displayed identity.");
            f.Presenter = (reply, token) => Task.FromResult(manual);
            Await(Call(manual, "TogglePlaybackAsync")); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], b) && f.Backend.Latest.Last.Text == "Detailed reply B.",
                "Manually attached view could not explicitly play its canonical reply.");
            f.Backend.Latest.CancelReady.SetResult(true);
            f.Finish(); f.Presenter = null; object c = f.Deliver("C"); f.Playing(3);
            Check(ReferenceEquals(f.Presented[2], c) && (bool)f.Invoke("IsDisplaying", c) && f.Backend.Launches.Count == 3 && f.Errors.Count == 0,
                "Manual retention/attachment disabled later automatic arrivals or corrupted the displayed reply.");
        }
    }

    private static void NativeReplyPlaybackManualSpeakerOffTransport()
    {
        using (var f = new PlaybackFixture())
        {
            f.Preferences(false);
            object a = f.Capture("A"); f.Receive(a, false); object manual = f.CreateView(a);
            f.Invoke("AttachManualView", manual, a);
            Await(Call(manual, "TogglePlaybackAsync"));
            Check(Phase(manual) == "Speaking" && f.PolicyPhase == "Stopped" && f.Backend.Launches.Count == 1 &&
                f.Backend.Latest.Last.Text == "Detailed reply A." && f.Errors.Count == 0,
                "Speaker Off blocked explicit manual Play or fabricated an automatic policy generation.");
            FakeSession session = f.Backend.Latest;
            Await(Call(manual, "TogglePlaybackAsync"));
            Check(Phase(manual) == "Paused" && session.Pauses == 1 && f.PolicyPhase == "Stopped" && f.Errors.Count == 0,
                "Speaker Off manual Pause changed policy state or reported an uncorrelated signal.");
            Await(Call(manual, "TogglePlaybackAsync"));
            Check(Phase(manual) == "Speaking" && session.Resumes == 1 && session.Speeches.Count == 1 &&
                session.PauseGeneration == session.ResumeGeneration && f.Errors.Count == 0,
                "Speaker Off manual Resume relaunched speech or lost its transport generation.");
            object b = f.Deliver("B"); Settle();
            Check(ReferenceEquals(f.View, manual) && (bool)f.Invoke("IsDisplaying", a) && f.IsRetained(b) &&
                Phase(manual) == "Speaking" && f.Presented.Count == 0 && f.Backend.Launches.Count == 1,
                "A Speaker Off arrival automatically replaced manually playing speech.");
            session.Finish(); PumpUntil(() => Phase(manual) == "Finished"); Settle();
            Check(f.PolicyPhase == "Stopped" && f.Errors.Count == 0 && f.Presented.Count == 0 && f.Backend.Launches.Count == 1 &&
                !(bool)Get(Owner(manual), "IsConcise") && !File.Exists(f.PreferencePath),
                "Speaker Off manual completion fabricated a policy signal, replayed history or wrote a preference.");
        }
    }

    private static void NativeReplyPlaybackPauseResumeAndQueue()
    {
        using (var f = new PlaybackFixture())
        {
            f.Preferences(true); f.Deliver("A"); f.Playing(1); FakeSession session = f.Backend.Latest;
            // B is queued behind the playing reply first: a reply that arrives AFTER a user pause now ends the pause and is read.
            f.Deliver("B");
            session.HoldPause = true; Task pause = Call(f.View, "TogglePlaybackAsync"); PumpUntil(() => session.Pauses == 1);
            Check(!pause.IsCompleted && f.PolicyPhase == "Pausing" && f.Presented.Count == 1, "Pause was acknowledged before transport.");
            session.PauseReady.SetResult(true); Await(pause); PumpUntil(() => f.PolicyPhase == "Paused");
            session.HoldResume = true; Task resume = Call(f.View, "TogglePlaybackAsync"); PumpUntil(() => session.Resumes == 1);
            Check(!resume.IsCompleted && f.PolicyPhase == "Resuming" && session.Speeches.Count == 1,
                "Resume restarted speech or acknowledged before transport.");
            session.ResumeReady.SetResult(true); Await(resume); f.Playing(1);
            Check(session.PauseGeneration == session.ResumeGeneration && f.Backend.Launches.Count == 1, "Resume lost its existing speech generation.");
            session.HoldPause = false; session.HoldResume = false;
            Await(Call(f.View, "TogglePlaybackAsync")); PumpUntil(() => f.PolicyPhase == "Paused");
            f.Preferences(true); f.Invoke("Tick"); Settle();
            Check(Phase(f.View) == "Paused" && f.Presented.Count == 1 && f.Backend.Launches.Count == 1,
                "Preference refresh replayed a paused reply.");
            Await(Call(f.View, "TogglePlaybackAsync")); f.Playing(1);
            Check(f.Backend.Launches.Count == 1 && f.Backend.Latest.Last.Text == "Detailed reply A.", "Explicit Play did not resume the paused reply.");
            f.Finish(); f.Playing(2);
            Check(f.Backend.Latest.Last.Text == "Detailed reply B." && f.Errors.Count == 0, "Queued reply did not play its Detailed text.");
        }
    }

    private static void NativeReplyPlaybackUserStopAndClose()
    {
        foreach (string action in new[] { "stop", "close" })
        using (var f = new PlaybackFixture())
        {
            f.Preferences(true, "ReadAll"); f.Deliver("A"); f.Playing(1); object b = f.Deliver("B");
            if (action == "stop") Await(Call(f.View, "StopFromUserAsync"));
            else Void(f.View, "FrameClosed");
            PumpUntil(() => f.PolicyPhase == "Stopped"); Settle();
            Check(f.Presented.Count == 1 && f.Backend.Launches.Count == 1 && f.IsRetained(b), "User " + action + " replayed pending speech or discarded B.");
            object c = f.Deliver("C"); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], c) && f.Errors.Count == 0, "User " + action + " changed Speaker preference or retained pending B.");
        }
    }

    private static void NativeReplyPlaybackCaptureHold()
    {
        using (var f = new PlaybackFixture(new FakeBackend { Configure = s => s.HoldCancel = true }))
        {
            f.Preferences(true); f.Deliver("A"); f.Playing(1); f.Deliver("B"); FakeSession old = f.Backend.Latest;
            Type capture = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReadAloudCaptureStop", true);
            Task hold = (Task)capture.GetMethod("StopAsync", Static).Invoke(null, new object[] { CancellationToken.None });
            IDisposable lease = null;
            try
            {
                PumpUntil(() => old.Cancels == 1); f.Deliver("C"); f.Preferences(true, replay: true); Settle();
                Check(!hold.IsCompleted && (bool)capture.GetProperty("IsCaptureHeld", Static).GetValue(null) &&
                    f.Presented.Count == 1 && old.Disposals == 0, "Capture acknowledged silence early or allowed speech during its hold.");
                old.CancelReady.SetResult(true); Await(hold); lease = (IDisposable)Get(hold, "Result");
                Check(f.PolicyPhase == "Stopped" && old.Disposals == 1 && f.Presented.Count == 1, "Capture stop did not clear pending speech after true retirement.");
            }
            finally
            {
                old.CancelReady.TrySetResult(true);
                if (lease == null) { Await(hold); lease = (IDisposable)Get(hold, "Result"); }
                lease.Dispose();
            }
            f.Preferences(true); Settle();
            Check(f.Presented.Count == 1, "Capture release replayed pre-capture retained replies.");
            object d = f.Deliver("D"); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], d) && f.Replies.All(f.IsRetained) && f.Errors.Count == 0, "Post-capture reply replayed stale pending speech or lost history.");
        }
    }

    private static void NativeReplyPlaybackOwnerRetirement()
    {
        using (var f = new PlaybackFixture(new FakeBackend { Configure = s => s.HoldCancel = true }))
        {
            f.Preferences(true); f.Deliver("A"); f.Playing(1); object b = f.Deliver("B"); FakeSession old = f.Backend.Latest;
            Task retirement = (Task)f.Invoke("RetireAsync"); PumpUntil(() => old.Cancels == 1); Settle();
            Check(!retirement.IsCompleted && old.Disposals == 0 && f.Presented.Count == 1 &&
                ReferenceEquals(retirement, f.Invoke("RetireAsync")), "Owner retirement completed before cancellation or was not single-flight.");
            Reject(() => f.Receive(b), typeof(ObjectDisposedException), "Retiring adapter reply delivery");
            old.CancelReady.SetResult(true); Await(retirement);
            Check(old.Disposals == 1 && f.Backend.Launches.Count == 1 && Get(f.View, "PolicyTogglePlayback") == null &&
                Get(f.View, "PlaybackStopped") == null && f.Errors.Count == 0, "Retired adapter retained callbacks or replayed its queue.");
        }
    }

    private static void NativeReplyPlaybackStoppedDispatcherShutdown()
    {
        foreach (bool attachStoppedView in new[] { false, true })
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                try
                {
                    var f = new PlaybackFixture();
                    if (attachStoppedView)
                    {
                        object reply = f.Deliver("stopped-shutdown");
                        object view = f.CreateView(reply);
                        f.Invoke("AttachManualView", view, reply);
                    }
                    Task retirement = (Task)f.Invoke("RetireAsync");
                    if (retirement.IsCompleted) f.Dispose(settle: false);
                    dispatcher.InvokeShutdown();
                    Check(retirement.Status == TaskStatus.RanToCompletion && f.Errors.Count == 0,
                        "Stopped native retirement depended on an aborted dispatcher callback or reported a shutdown cancellation.");
                    Check(f.Backend.Launches.Count == 0 && ReferenceEquals(retirement, f.Invoke("RetireAsync")),
                        "Stopped dispatcher shutdown launched speech or lost single-flight retirement.");
                    if (attachStoppedView)
                        Check(Get(f.View, "PolicyTogglePlayback") == null && Get(f.View, "PlaybackStopped") == null,
                            "Stopped dispatcher shutdown retained native view callbacks.");
                }
                catch (Exception error) { failure = error; }
                finally { if (!dispatcher.HasShutdownFinished) dispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Check(thread.Join(5000) && failure == null,
                "Stopped native dispatcher-shutdown fixture failed (view=" + attachStoppedView + "): " + failure);
        }
    }

    private static void NativeReplyPlaybackActiveDispatcherShutdown()
    {
        foreach (string mode in new[] { "manual", "automatic", "speaker-off", "disposed-view" })
        foreach (string outcome in new[] { "success", "failure", "refusal" })
        {
            PlaybackFixture f = null;
            Task retirement = null;
            Exception failure = null;
            var retirementFailure = new IOException("Synthetic worker retirement failure.");
            var thread = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                try
                {
                    f = new PlaybackFixture(new FakeBackend { Configure = s => s.HoldCancel = true });
                    bool automatic = mode != "manual";
                    f.Preferences(automatic);
                    object reply = f.Deliver("active-shutdown");
                    if (automatic) f.Playing(1);
                    else
                    {
                        object view = f.CreateView(reply);
                        f.Invoke("AttachManualView", view, reply);
                        Await(Call(view, "TogglePlaybackAsync"));
                    }
                    Check(Phase(f.View) == "Speaking", "Active shutdown fixture did not establish speech.");
                    if (mode == "speaker-off") f.Preferences(false);
                    if (mode == "disposed-view") ((IDisposable)f.View).Dispose();
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
                    retirement = (Task)f.Invoke("RetireAsync");
                    Check(!retirement.IsCompleted && f.Backend.Latest.Disposals == 0 &&
                        f.Backend.Latest.Cancels == 1 &&
                        ReferenceEquals(retirement, f.Invoke("RetireAsync")),
                        "Active shutdown completed before exact retirement or lost single-flight ownership.");
                }
                catch (Exception error) { failure = error; }
                finally
                {
                    if (f != null) foreach (object view in f.Views) ((IDisposable)view).Dispose();
                    dispatcher.InvokeShutdown();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            bool joined = thread.Join(7000);
            if (f != null) foreach (Launch launch in f.Backend.Launches)
            {
                if (outcome == "failure") launch.Session.CancelReady.TrySetException(retirementFailure);
                else launch.Session.CancelReady.TrySetResult(outcome == "success");
            }
            Check(joined && failure == null, "Active dispatcher-shutdown fixture failed (" + mode + "): " + failure);
            PumpUntil(() => retirement.IsCompleted && f.Work.IsCompleted);
            if (outcome == "failure")
                Check(retirement.IsFaulted && retirement.Exception.Flatten().InnerExceptions.Contains(retirementFailure) &&
                    f.Errors.Count == 1 && ReferenceEquals(f.Errors[0], retirementFailure),
                    "Shutdown swallowed or replaced an unverified worker-retirement failure (" + mode + ").");
            else if (outcome == "refusal")
                Check(retirement.IsFaulted && f.Errors.Count == 1 && f.Errors[0] is IOException &&
                    f.Errors[0].Message == "The speech worker's retirement was not acknowledged." &&
                    retirement.Exception.Flatten().InnerExceptions.Contains(f.Errors[0]),
                    "Shutdown accepted an unacknowledged worker retirement (" + mode + ").");
            else
                Check(retirement.Status == TaskStatus.RanToCompletion && f.Errors.Count == 0,
                    "Active native retirement required a dead dispatcher (" + mode + "): " + retirement.Exception);
            Check(f.Backend.Launches.Count == 1 && f.Backend.Latest.Disposals == 1 && f.Backend.Latest.WrongThreadCommands == 0 &&
                Get(f.View, "PolicyTogglePlayback") == null && Get(f.View, "PlaybackStopped") == null,
                "Active shutdown leaked a session/callback, replayed speech or issued an off-dispatcher command (" + mode + ").");
        }
    }

    private static void NativeReplyPlaybackStartingDispatcherShutdown()
    {
        foreach (bool automatic in new[] { false, true })
        foreach (bool pendingSpeak in new[] { false, true })
        foreach (bool disposeViewFirst in new[] { false, true })
        foreach (string outcome in new[] { "success", "failure", "refusal" })
        {
            PlaybackFixture f = null;
            Task startup = null, retirement = null;
            Exception failure = null;
            var retirementFailure = new IOException("Synthetic late startup retirement failure.");
            string scenario = "automatic=" + automatic + ", pendingSpeak=" + pendingSpeak +
                ", disposed=" + disposeViewFirst + ", outcome=" + outcome;
            var thread = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                try
                {
                    f = new PlaybackFixture(new FakeBackend
                    {
                        HoldLaunch = !pendingSpeak,
                        Configure = s => { s.HoldCancel = true; s.HoldSpeak = pendingSpeak; }
                    });
                    f.Preferences(automatic);
                    object reply = f.Deliver("starting-shutdown");
                    if (automatic) startup = f.Work;
                    else
                    {
                        object view = f.CreateView(reply);
                        f.Invoke("AttachManualView", view, reply);
                        startup = Call(view, "TogglePlaybackAsync");
                    }
                    PumpUntil(() => f.Backend.Launches.Count == 1 && (!pendingSpeak || f.Backend.Latest.Speeches.Count == 1));
                    Check(Phase(f.View) == "Starting" && f.Backend.Latest.Speeches.Count == (pendingSpeak ? 1 : 0),
                        "Startup shutdown fixture did not establish a pending external launch.");
                    if (disposeViewFirst) ((IDisposable)f.View).Dispose();
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(dispatcher));
                    retirement = (Task)f.Invoke("RetireAsync");
                    Check(!retirement.IsCompleted && f.Backend.Launches[0].Token.IsCancellationRequested &&
                        ReferenceEquals(retirement, f.Invoke("RetireAsync")),
                        "Startup retirement lost its pending launch after repeated Stop/disposal or was not single-flight.");
                }
                catch (Exception error) { failure = error; }
                finally
                {
                    if (f != null) foreach (object view in f.Views) ((IDisposable)view).Dispose();
                    dispatcher.InvokeShutdown();
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            bool joined = thread.Join(7000);
            if (f != null)
            {
                if (pendingSpeak) f.Backend.Latest.Last.Ready.TrySetResult(1);
                else f.Backend.Launches[0].Complete();
            }
            try
            {
                Check(joined && failure == null, "Starting dispatcher fixture failed (" + scenario + "): " + failure);
                PumpUntil(() => f.Backend.Latest.Cancels == 1 || retirement.IsCompleted);
                Check(f.Backend.Latest.Cancels == 1 && f.Backend.Latest.Disposals == 0 && !retirement.IsCompleted,
                    "Late startup skipped acknowledged worker retirement or completed before its held exit (" + scenario + ").");
            }
            finally
            {
                if (f != null)
                {
                    if (outcome == "failure") f.Backend.Latest.CancelReady.TrySetException(retirementFailure);
                    else f.Backend.Latest.CancelReady.TrySetResult(outcome == "success");
                }
            }
            PumpUntil(() => startup.IsCompleted && retirement.IsCompleted);
            if (outcome == "success")
                Check(startup.Status == TaskStatus.RanToCompletion && retirement.Status == TaskStatus.RanToCompletion && f.Errors.Count == 0,
                    "Successful late startup cleanup required a dead dispatcher (" + scenario + ").");
            else
                Check(retirement.IsFaulted && (outcome == "failure" ?
                    retirement.Exception.Flatten().InnerExceptions.Contains(retirementFailure) :
                    retirement.Exception.Flatten().InnerExceptions.Any(e => e is IOException &&
                        e.Message == "The speech worker's retirement was not acknowledged.")) && f.Errors.Count > 0,
                    "Late startup cleanup swallowed a retirement failure/refusal (" + scenario + ").");
            Check(f.Backend.Latest.Disposals == 1 && f.Backend.Latest.Speeches.Count == (pendingSpeak ? 1 : 0) &&
                f.Backend.Latest.WrongThreadCommands == 0 && f.Backend.Launches.Count == 1 &&
                Get(f.View, "PolicyTogglePlayback") == null && Get(f.View, "PlaybackStopped") == null,
                "Late startup leaked, spoke again, retained callbacks or violated dispatcher affinity (" + scenario + ").");
        }
    }

    private static void NativeReplyPlaybackColdStartup()
    {
        using (var f = new PlaybackFixture(new FakeBackend { HoldLaunch = true }))
        {
            var elapsed = System.Diagnostics.Stopwatch.StartNew();
            f.Preferences(true); f.Deliver("cold-start");
            PumpUntil(() => f.Backend.Launches.Count == 1);
            PumpUntil(() => elapsed.Elapsed >= TimeSpan.FromMilliseconds(5100), 7000);
            f.Invoke("Tick"); Settle();
            Check(f.PolicyPhase == "Starting" && f.Errors.Count == 0 && !f.Backend.Launches[0].Token.IsCancellationRequested,
                "Cold native worker startup was cancelled at the five-second control deadline.");
            f.Backend.Launches[0].Complete(); f.Playing(1);
            Check(f.Errors.Count == 0 && f.Backend.Latest.Last.Text == "Detailed reply cold-start.",
                "Delayed native startup did not acknowledge the retained reply after the control deadline.");
        }
    }

    private static void NativeReplyPlaybackStalePresentationAndErrors()
    {
        using (var f = new PlaybackFixture())
        {
            var pending = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            f.Presenter = (reply, token) => pending.Task;
            f.Preferences(true); object a = f.Deliver("A"); Task starting = f.Work;
            f.Preferences(false); Await(f.Work); object stale = f.CreateView(a);
            pending.SetResult(stale); Await(starting);
            Check(f.Backend.Launches.Count == 0 && Phase(stale) == "Stopped" && Get(stale, "PolicyTogglePlayback") == null && f.Errors.Count == 0,
                "Superseded async presentation launched or attached a stale view.");
            f.Presenter = null; object b = f.Deliver("B"); f.Preferences(true, replay: true); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], b), "Stale presentation poisoned the next explicit enable.");
        }
        foreach (string failure in new[] { "presentation", "frame", "worker" })
        using (var f = new PlaybackFixture(new FakeBackend { HoldLaunch = failure == "worker" }))
        {
            if (failure == "presentation") f.Presenter = (reply, token) => Task.FromException<object>(new InvalidOperationException("presentation test failure"));
            if (failure == "frame") f.FrameAvailable = false;
            f.Preferences(true); f.Deliver("A");
            if (failure == "worker")
            { PumpUntil(() => f.Backend.Launches.Count == 1); f.Backend.Launches[0].Fail(new IOException("worker test failure")); }
            PumpUntil(() => f.PolicyPhase == "Failed" && f.Errors.Count != 0);
            f.Deliver("B"); f.Invoke("Tick"); Settle();
            Check(f.Presented.Count == 1 && f.Errors.Any(error => error.Message.Contains(failure == "frame" ? "frame" : failure + " test failure")) &&
                f.Backend.Launches.Count == (failure == "worker" ? 1 : 0), "Adapter " + failure + " failure was unreported or replayed pending speech.");
            int reported = f.Errors.Count;
            f.Preferences(false); f.Preferences(true); f.Invoke("Tick"); Settle();
            Check(f.PolicyPhase == "Failed" && f.Presented.Count == 1 && f.Errors.Count == reported,
                "Passive Speaker synchronization cleared a failed playback owner or replayed history.");
            f.Presenter = null; f.FrameAvailable = true; f.Backend.HoldLaunch = false;
            f.Preferences(true, replay: true); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], f.Replies[1]) && f.Backend.Latest.Last.Text == "Detailed reply B." &&
                f.Errors.Count == reported, "Explicit enable did not recover the retained latest reply after acknowledged failure retirement.");
        }
    }

    private sealed class PaneFixture : IDisposable
    {
        internal readonly object Pane;
        internal readonly ContentControl Host;
        private readonly object factory;
        private readonly IDisposable context;
        private readonly MethodInfo present;

        internal PaneFixture(Fixture view, object reply)
        {
            Type paneType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReaderToolWindow", true);
            Type contextType = Assembly.Load(assembly.GetReferencedAssemblies().Single(a => a.Name == "Microsoft.VisualStudio.Threading"))
                .GetType("Microsoft.VisualStudio.Threading.JoinableTaskContext", true);
            context = (IDisposable)Activator.CreateInstance(contextType,
                new object[] { Thread.CurrentThread, new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher) });
            factory = contextType.GetProperty("Factory").GetValue(context);
            // Exercise the production orchestration without constructing a VS-owned pane/frame.
            Pane = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(paneType);
            Host = (ContentControl)paneType.GetMethod("CreateNativeHost", Static).Invoke(null, new[] { view.View });
            paneType.GetField("nativeHost", Members).SetValue(Pane, Host);
            paneType.GetField("displayedReply", Members).SetValue(Pane, reply);
            present = paneType.GetMethod("PresentOnMainThreadAsync", Members);
        }

        internal Task Present(object reply, Func<CancellationToken, Task<bool>> current, CancellationToken cancellation = default(CancellationToken)) =>
            (Task)present.Invoke(Pane, new object[] { reply, current, cancellation, factory });

        public void Dispose() { Host.Content = null; context.Dispose(); }
    }

    private static void PresentationOrchestration(object reply, object nextReply)
    {
        using (var f = new Fixture())
        using (var pane = new PaneFixture(f, reply))
        {
            f.Seek(1, 8); f.Start(); f.Start();
            long operation = (long)Get(Owner(f.View), "Operation");
            int checks = 0;
            Await(pane.Present(reply, token => { checks++; return Task.FromResult(true); }));
            Check(checks == 1 && ReferenceEquals(pane.Host.Content, f.View), "Retained reopening skipped validation or replaced its view.");
            Check((long)Get(Owner(f.View), "Operation") == operation && Phase(f.View) == "Paused" &&
                Segment(f.View) == 1 && f.Backend.Launches.Count == 1, "Retained reopening stopped/autoplayed or lost paused section.");
            Reject(() => Await(pane.Present(reply, token => Task.FromResult(false))), typeof(OperationCanceledException), "Retained stale-origin reopening");
            Check(ReferenceEquals(pane.Host.Content, f.View) && (long)Get(Owner(f.View), "Operation") == operation,
                "Stale-origin retained reopening mutated the current reader.");
            using (var cancellation = new CancellationTokenSource())
            {
                Reject(() => Await(pane.Present(reply, token => { cancellation.Cancel(); return Task.FromResult(true); }, cancellation.Token)),
                    typeof(OperationCanceledException), "Cancellation during retained origin validation");
                Check(ReferenceEquals(pane.Host.Content, f.View) && Phase(f.View) == "Paused",
                    "Cancelled retained reopening replaced or stopped the current reply.");
            }
        }

        foreach (bool holdStop in new[] { true, false })
        using (var f = new Fixture(backend: new FakeBackend { Configure = session => session.HoldCancel = holdStop }))
        using (var pane = new PaneFixture(f, reply))
        {
            f.Start(); FakeSession old = f.Session;
            var current = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Task replacing = pane.Present(nextReply, token => current.Task);
            if (!holdStop) PumpUntil(() => old.Disposals == 1);
            Check(!replacing.IsCompleted, "Replacement did not wait for its pending Stop/origin validation.");
            long retainingAt = (long)Get(Owner(f.View), "Operation");
            Await(pane.Present(reply, token => Task.FromResult(true)));
            old.CancelReady.TrySetResult(true); current.TrySetResult(true);
            Reject(() => Await(replacing), typeof(OperationCanceledException), "Replacement superseded by retained reopening");
            Check(ReferenceEquals(pane.Host.Content, f.View) && (long)Get(Owner(f.View), "Operation") == retainingAt &&
                Phase(f.View) == "Stopped" && old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                "Retained reopening failed to supersede pending replacement or added another Stop/launch.");
        }

        foreach (string action in new[] { "hide", "play", "dispose" })
        using (var f = new Fixture(backend: new FakeBackend { Configure = session => session.HoldCancel = true }))
        using (var pane = new PaneFixture(f, reply))
        {
            f.Start(); FakeSession old = f.Session; object owner = Owner(f.View);
            bool entered = false; Task mutation = Task.CompletedTask;
            Action reenter = () =>
            {
                if (entered || Phase(f.View) != "Stopped") return;
                entered = true;
                if (action == "hide") mutation = Call(f.View, "HideAsync", true);
                else if (action == "play") mutation = Call(f.View, "TogglePlaybackAsync");
                else ((IDisposable)f.View).Dispose();
            };
            EventInfo changed = ownerType.GetEvent("Changed", Members);
            var parameter = System.Linq.Expressions.Expression.Parameter(ownerType);
            Delegate handler = System.Linq.Expressions.Expression.Lambda(changed.EventHandlerType,
                System.Linq.Expressions.Expression.Invoke(System.Linq.Expressions.Expression.Constant(reenter)), parameter).Compile();
            changed.GetAddMethod(true).Invoke(owner, new object[] { handler });
            try
            {
                Task replacing = pane.Present(nextReply, token => Task.FromResult(true));
                Check(entered && !replacing.IsCompleted, "Stop did not synchronously exercise " + action + " reentrancy while retirement was pending.");
                old.CancelReady.TrySetResult(true);
                Reject(() => Await(replacing), typeof(OperationCanceledException), "Replacement after reentrant " + action);
                Await(mutation);
                Check(ReferenceEquals(pane.Host.Content, f.View) && old.Cancels == 1 && old.Disposals == 1,
                    "Replacement overwrote reentrant " + action + " or lost exact old-session cleanup.");
                Check(Phase(f.View) == (action == "play" ? "Speaking" : action == "dispose" ? "Disposed" : "Stopped"),
                    "Replacement discarded the newer " + action + " state.");
                if (action == "hide") Check(f.Hides == 1, "Replacement lost the newer dismissal.");
            }
            finally { changed.GetRemoveMethod(true).Invoke(owner, new object[] { handler }); old.CancelReady.TrySetResult(true); }
        }
    }

    // SDK packages are build prerequisites, not new test dependencies. Resolve only already-provisioned assemblies.
    internal static Assembly ResolveSdk(object sender, ResolveEventArgs args)
    {
        var requested = new AssemblyName(args.Name);
        string name = requested.Name;
        bool transitive = new[] { "System.Memory", "System.Buffers", "System.Runtime.CompilerServices.Unsafe",
            "System.Threading.Tasks.Extensions", "System.Numerics.Vectors" }.Contains(name, StringComparer.Ordinal);
        if (!transitive && !name.StartsWith("Microsoft.VisualStudio", StringComparison.Ordinal) &&
            !name.StartsWith("Microsoft.ServiceHub", StringComparison.Ordinal)) return null;
        string package = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages", name.ToLowerInvariant());
        if (!Directory.Exists(package)) return null;
        foreach (string version in Directory.GetDirectories(package).OrderByDescending(p => p, StringComparer.Ordinal))
            foreach (string target in new[] { "net472", "net48", "net462", "net461", "net46", "net45", "netstandard2.0", "net20" })
            {
                string path = Path.Combine(version, "lib", target, name + ".dll");
                if (!File.Exists(path)) continue;
                if (transitive && !string.Equals(AssemblyName.GetAssemblyName(path).FullName, requested.FullName,
                    StringComparison.OrdinalIgnoreCase)) continue;
                return Assembly.LoadFrom(path);
            }
        return null;
    }
    private static void Check(bool value, string description) { assertions++; if (!value) throw new InvalidOperationException(description); }
    private static object Get(object value, string property) => value.GetType().GetProperty(property, Members).GetValue(value);
    private static T Field<T>(object value, string field) => (T)viewType.GetField(field, Members).GetValue(value);
    private static Task Call(object view, string method, params object[] args) => (Task)viewType.GetMethod(method, Members).Invoke(view, args);
    private static object Owner(object view) => Get(view, "Controller");
    private static string Phase(object view) => Get(Owner(view), "Phase").ToString();
    private static int Segment(object view) { object p = Get(Owner(view), "Position"); return (int)p.GetType().GetField("Segment").GetValue(p); }
    private static int Offset(object view) { object p = Get(Owner(view), "Position"); return (int)p.GetType().GetField("Offset").GetValue(p); }
    private static object Position(int segment, int offset) => Activator.CreateInstance(assembly.GetType("ReadAlongTrial.ReadingPosition", true), segment, offset);
    private static void Void(object view, string method, params object[] args) => viewType.GetMethod(method, Members).Invoke(view, args);
    private static bool HandleKey(object view, Key key, DependencyObject focused, bool handled = false, bool repeat = false, ModifierKeys modifiers = ModifierKeys.None) =>
        (bool)viewType.GetMethod("TryHandleKey", Members).Invoke(view, new object[] { key, focused, handled, repeat, modifiers });
    private static Exception Unwrap(Exception ex) { while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException; return ex; }
    private static void Reject(Action action, Type expected, string description)
    {
        try { action(); } catch (Exception ex) { Check(expected.IsInstanceOfType(Unwrap(ex)), description + ": " + Unwrap(ex)); return; }
        throw new InvalidOperationException(description + " was not refused.");
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly FakeBackend Backend;
        internal readonly object View;
        internal readonly ConcurrentBag<Task> Observed = new ConcurrentBag<Task>();
        internal readonly string Path;
        internal int Hides;
        internal Fixture(string path = null, FakeBackend backend = null,
            string detailed = Detailed, bool frame = true)
        {
            Backend = backend ?? new FakeBackend();
            Path = path ?? System.IO.Path.Combine(directory, Guid.NewGuid().ToString("N") + ".txt");
            View = Activator.CreateInstance(viewType, Members, null,
                new object[] { Backend.Proxy, Path, detailed, null, new Action(() => Hides++), new Action<Task>(Observed.Add) }, null);
            Void(View, "SetFrameAvailable", frame, frame ? null : "test frame refusal");
        }
        internal RichTextBox Reader => Field<RichTextBox>(View, "reader");
        internal TextBlock Status => Field<TextBlock>(View, "status");
        internal TextBlock Notice => Field<TextBlock>(View, "preferenceNotice");
        internal Button Play => Field<Button>(View, "play");
        internal FakeSession Session => Backend.Latest;
        internal void Start() => Await(Call(View, "TogglePlaybackAsync"));
        internal void Seek(int segment, int offset) => Await(Call(View, "SeekAsync", Position(segment, offset)));
        internal void Click(ButtonBase button)
        {
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Settle();
        }
        public void Dispose() { ((IDisposable)View).Dispose(); Settle(); }
    }

    // The Reader's voice, speed and volume controls: absent without the package seam, present with it, merged and debounced, saved through
    // the seam only, restored when a save is refused, and never taking the reader's keyboard shortcuts from a focused slider or dropdown.
    private static void ReaderVoiceControls()
    {
        Type bridge = assembly.GetType("VsCopilotChatVoice.VisualStudio.ReaderVoiceBridge", true);
        PropertyInfo apply = bridge.GetProperty("Apply", Static), voices = bridge.GetProperty("Voices", Static), worker = bridge.GetProperty("WorkerPath", Static);
        Check(apply.GetValue(null) == null && voices.GetValue(null) == null && worker.GetValue(null) == null, "The voice bridge was not empty to begin with.");
        try
        {
            // Without the package seam the Reader is exactly as before.
            using (var plain = new Fixture())
                Check(viewType.GetField("voiceStrip", Members).GetValue(plain.View) == null, "The voice controls appeared without the package seam.");

            var calls = new List<Tuple<string, int?, int?>>();
            Func<string, int?, int?, bool> save = (voice, rate, volume) => { calls.Add(Tuple.Create(voice, rate, volume)); return true; };
            apply.SetValue(null, save);
            voices.SetValue(null, (IReadOnlyList<string>)new[] { "Microsoft David", "Microsoft Zira" });
            using (var fixture = new Fixture())
            {
                var strip = Field<Expander>(fixture.View, "voiceStrip");
                var box = Field<ComboBox>(fixture.View, "voiceBox");
                var rate = Field<Slider>(fixture.View, "rateSlider");
                var volume = Field<Slider>(fixture.View, "volumeSlider");
                Check(strip != null && !strip.IsExpanded && AutomationProperties.GetAutomationId(strip) == "NativeReaderVoiceStrip", "The voice strip is missing or starts expanded (it starts collapsed).");
                Check(AutomationProperties.GetAutomationId(box) == "NativeReaderVoice" && AutomationProperties.GetName(box) == "Voice" &&
                    AutomationProperties.GetAutomationId(rate) == "NativeReaderSpeed" && AutomationProperties.GetName(rate) == "Speed" &&
                    AutomationProperties.GetAutomationId(volume) == "NativeReaderVolume" && AutomationProperties.GetName(volume) == "Volume", "The voice controls lack stable automation ids and names.");
                Check(rate.Minimum == -10 && rate.Maximum == 10 && volume.Minimum == 0 && volume.Maximum == 100, "The slider ranges are not the Settings ranges.");
                // They show the effective settings (default voice, normal speed, full volume) and the listed voices.
                Check(box.Items.Count == 3 && (string)box.Items[0] == "Default voice" && (string)box.Items[1] == "Microsoft David" && box.SelectedIndex == 0, "The voice list is wrong.");
                Check(rate.Value == 0 && volume.Value == 100 && Field<TextBlock>(fixture.View, "rateValue").Text == "normal" && Field<TextBlock>(fixture.View, "volumeValue").Text == "100%", "The controls do not show the effective settings.");
                Check(calls.Count == 0, "Showing the controls saved something.");

                // A quick series is merged into one save, after the debounce, with only what changed.
                rate.Value = 2; volume.Value = 50;
                Check(calls.Count == 0 && Field<TextBlock>(fixture.View, "rateValue").Text == "+2 faster" && Field<TextBlock>(fixture.View, "volumeValue").Text == "50%", "A change saved before the debounce, or the value text is wrong.");
                Void(fixture.View, "FlushVoiceChange");
                Check(calls.Count == 1 && calls[0].Item1 == null && calls[0].Item2 == 2 && calls[0].Item3 == 50, "The merged change was not saved once with only the changed values.");
                // The seam did not change the runtime settings, so the controls show what is really in effect again.
                Check(rate.Value == 0 && volume.Value == 100, "The controls did not return to the effective settings.");
                Void(fixture.View, "FlushVoiceChange");
                Check(calls.Count == 1, "An empty flush saved again.");

                rate.Value = -3;
                Void(fixture.View, "FlushVoiceChange");
                Check(calls.Count == 2 && calls[1].Item1 == null && calls[1].Item2 == -3 && calls[1].Item3 == null && Field<TextBlock>(fixture.View, "rateValue").Text == "normal", "A speed change was not saved alone.");

                // Choosing a voice, and choosing the default voice (an empty name clears the override).
                box.SelectedIndex = 2;
                Void(fixture.View, "FlushVoiceChange");
                Check(calls.Count == 3 && calls[2].Item1 == "Microsoft Zira" && calls[2].Item2 == null && calls[2].Item3 == null, "A voice choice was not saved by name.");
                // (The fake save does not change the effective voice, so the box snapped back to the default: switch away and back before the save.)
                box.SelectedIndex = 1; box.SelectedIndex = 0;
                Void(fixture.View, "FlushVoiceChange");
                Check(calls.Count == 4 && calls[3].Item1 == "", "The default voice was not saved as an empty name.");

                // A refused save is reported, and the controls return to what is in effect.
                apply.SetValue(null, (Func<string, int?, int?, bool>)((v, r, vol) => false));
                rate.Value = 5;
                Void(fixture.View, "FlushVoiceChange");
                Check(Field<TextBlock>(fixture.View, "preferenceNotice").Text.Contains("could not be saved") && rate.Value == 0, "A refused save was not reported or restored.");
                Field<TextBlock>(fixture.View, "preferenceNotice").Text = "";
                apply.SetValue(null, (Func<string, int?, int?, bool>)((v, r, vol) => throw new InvalidOperationException("scope unavailable")));
                volume.Value = 20;
                Void(fixture.View, "FlushVoiceChange");
                Check(Field<TextBlock>(fixture.View, "preferenceNotice").Text.Contains("were not saved: scope unavailable") && volume.Value == 100, "A failing save was not reported or restored.");

                // A focused slider or dropdown keeps its own keys; the reader's sentence and playback shortcuts do not fire from them.
                foreach (Control focused in new Control[] { rate, volume, box })
                    foreach (Key key in new[] { Key.Left, Key.Right, Key.Up, Key.Down, Key.Space, Key.Home, Key.End })
                        Check(!(bool)viewType.GetMethod("TryHandleKey", Members).Invoke(fixture.View, new object[] { key, focused, false, false, ModifierKeys.None }),
                            "A reader shortcut fired from a focused " + focused.GetType().Name + " on " + key + ".");

                // Closing the Reader drops a pending save.
                apply.SetValue(null, save);
                int before = calls.Count;
                rate.Value = 4;
                ((IDisposable)fixture.View).Dispose();
                Void(fixture.View, "FlushVoiceChange");
                Check(calls.Count == before, "A pending change was saved after the Reader closed.");
            }

            // A voice that is saved but not installed still shows, so the control never claims another voice.
            voices.SetValue(null, (IReadOnlyList<string>)new[] { "Microsoft David" });
            using (var fixture = new Fixture())
            {
                var box = Field<ComboBox>(fixture.View, "voiceBox");
                Void(fixture.View, "SyncVoiceControls");
                Check(box.Items.Count == 2 && box.SelectedIndex == 0, "The voice list changed unexpectedly.");
            }
        }
        finally
        {
            apply.SetValue(null, null); voices.SetValue(null, null); worker.SetValue(null, null);
        }
    }

    private static AutomationPeer Peer(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element) ??
        throw new InvalidOperationException("The native WPF control did not create an automation peer.");
    private static void AccessibleText(TextBlock element, string id, string description)
    {
        Check(Peer(element).GetName() == element.Text, description + " accessibility Name is not the displayed text.");
        Check(AutomationProperties.GetAutomationId(element) == id, description + " changed its stable automation ID.");
        Check(Peer(element).GetLiveSetting() == AutomationLiveSetting.Polite, description + " lost polite live-region semantics.");
    }

    private static void SelectionRequestsAndControlEscape()
    {
        using (var f = new Fixture())
        {
            f.Seek(1, 8); f.Start(); FakeSession old = f.Session;
            bool handled = HandleKey(f.View, Key.Escape, f.Play); Settle();
            Check(handled && f.Hides == 1 && Phase(f.View) == "Stopped" && Segment(f.View) == 1 && Offset(f.View) == 8 &&
                old.Cancels == 1 && old.Disposals == 1, "Focused owned button Esc did not stop/hide while retaining position.");
        }
        ControlEscapeScope();
    }

    private static void ControlEscapeScope()
    {
        int count; using (var f = new Fixture()) count = Field<List<Control>>(f.View, "controls").Count;
        foreach (int index in Enumerable.Range(-3, count + 3))
        using (var f = new Fixture())
        {
            f.Seek(1, 8); f.Start(); FakeSession old = f.Session;
            Action<long, int> lateProgress = old.Progress; Action<long> lateCompletion = old.Completed; long generation = old.Last.Generation;
            DependencyObject focused;
            if (index == -3) { var child = new TextBlock { Text = "Button content focus", Focusable = true }; f.Play.Content = child; focused = child; }
            else focused = index == -2 ? (DependencyObject)f.View : index == -1 ? f.Reader : Field<List<Control>>(f.View, "controls")[index];
            Check(HandleKey(f.View, Key.Escape, focused), "Owned reader surface/text/button/radio Escape was refused."); Settle();
            Check(f.Hides == 1 && Phase(f.View) == "Stopped" && Segment(f.View) == 1 && Offset(f.View) == 8,
                "Owned control Esc did not hide once and retain reply/position.");
            Check(old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                "Owned control Esc duplicated cleanup or started speech.");
            lateProgress(generation, 12); lateCompletion(generation); Settle();
            Check(f.Hides == 1 && Phase(f.View) == "Stopped" && Offset(f.View) == 8 && f.Backend.Launches.Count == 1,
                "Late progress/completion revived playback after control Esc.");
        }
        using (var f = new Fixture())
        {
            foreach (Control native in Field<List<Control>>(f.View, "controls"))
            {
                Check(new[] { Key.Space, Key.Enter, Key.Left, Key.Right, Key.Up, Key.Down, Key.Home, Key.End, Key.Tab }
                    .All(key => !HandleKey(f.View, key, native)), "Reader stole a non-Esc native button/radio key or Tab.");
                Check(!HandleKey(f.View, Key.Escape, native, handled: true) && !HandleKey(f.View, Key.Escape, native, repeat: true) &&
                    !HandleKey(f.View, Key.Escape, native, modifiers: ModifierKeys.Shift), "Handled/repeated/modified control Esc was invoked.");
            }
            var layout = (DockPanel)((UserControl)f.View).Content;
            foreach (Control native in new Control[] { new ComboBox(), new TextBox(), new ScrollBar(), new Slider(), new Button() })
            {
                layout.Children.Add(native);
                Check(!HandleKey(f.View, Key.Escape, native), "Reader intercepted dropdown/edit/scrollbar/slider/unowned-button Esc.");
            }
            var nestedEdit = new TextBox(); f.Play.Content = nestedEdit;
            Check(!HandleKey(f.View, Key.Escape, nestedEdit), "Owned button containment stole a nested editor's Esc.");
            Check(new DependencyObject[] { new Button(), new RadioButton(), new RichTextBox(), new UserControl() }
                .All(outside => !HandleKey(f.View, Key.Escape, outside)), "Reader intercepted Esc outside its own view.");
            Check(f.Hides == 0 && f.Backend.Launches.Count == 0, "Refused native/outside keys hid the frame or started speech.");
        }
    }

    private static void Accessibility()
    {
        // Execute both original repros before either assertion can terminate the route. No native UIA action
        // or toolkit selection-container inference: this is the actual WPF peer on the actual DLL's view.
        bool statusMatches;
        using (var f = new Fixture())
        {
            string actualName = Peer(f.Status).GetName();
            statusMatches = actualName == f.Status.Text;
            if (!statusMatches) Console.Error.WriteLine("REPRO: status peer Name='" + actualName + "'; displayed='" + f.Status.Text + "'.");
        }
        Check(statusMatches, "Status AutomationPeer.GetName hides the actual displayed phase/section.");

        using (var f = new Fixture(backend: new FakeBackend { HoldLaunch = true, Configure = s => { s.HoldPause = true; s.HoldResume = true; } }))
        {
            AutomationPeer status = Peer(f.Status);
            AccessibleText(f.Status, "NativeReaderStatus", "Stopped status");
            Task start = Call(f.View, "TogglePlaybackAsync");
            Check(status.GetName().Contains("Starting"), "The existing status peer did not reflect Starting.");
            f.Backend.Launches[0].Complete(); Await(start);
            Check(status.GetName() == f.Status.Text && status.GetName().Contains("Speaking"), "The existing status peer did not reflect Speaking.");
            int announcements = 0;
            DependencyPropertyDescriptor name = DependencyPropertyDescriptor.FromProperty(AutomationProperties.NameProperty, typeof(TextBlock));
            EventHandler changed = (s, e) => announcements++;
            name.AddValueChanged(f.Status, changed);
            try { f.Session.ProgressAt(6); Settle(); f.Session.ProgressAt(11); Settle(); }
            finally { name.RemoveValueChanged(f.Status, changed); }
            Check(announcements == 0, "Word-only progress repeatedly changed the live-region Name.");
            Task pause = Call(f.View, "TogglePlaybackAsync");
            Check(status.GetName().Contains("Pausing"), "Pending Pause is hidden from the status peer.");
            f.Session.PauseReady.SetResult(true); Await(pause);
            Check(status.GetName().Contains("Paused") && status.GetName() == f.Status.Text, "Paused status is hidden from the existing peer.");
            Task resume = Call(f.View, "TogglePlaybackAsync");
            Check(status.GetName().Contains("Resuming"), "Pending Resume is hidden from the status peer.");
            f.Session.ResumeReady.SetResult(true); Await(resume);
            f.Session.Finish(); Settle();
            Check(Peer(Field<TextBlock>(f.View, "sectionProgress")).GetName().Contains("Section 2") && status.GetName() == f.Status.Text,
                "Section advance did not update the separate progress peer.");
            f.Session.Finish(); Settle();
            Check(status.GetName().Contains("Finished"), "Natural completion is hidden from the status peer.");
        }
        using (var f = new Fixture(frame: false))
        {
            TextBlock notice = Field<TextBlock>(f.View, "frameNotice");
            Check(notice.Visibility == Visibility.Visible && notice.Text.Contains("unavailable"), "Frame warning fixture is not visible.");
            AccessibleText(notice, "NativeReaderFrameNotice", "Frame warning");
            Void(f.View, "SetFrameAvailable", true, null);
            Check(notice.Visibility == Visibility.Collapsed && Peer(notice).GetName() == "", "Cleared frame warning retains stale accessible text.");
        }
        using (var f = new Fixture(backend: new FakeBackend { HoldLaunch = true }))
        {
            Task start = Call(f.View, "TogglePlaybackAsync");
            f.Backend.Launches[0].Fail(new IOException("Isolated worker refusal.")); Await(start);
            Check(f.Status.Text.Contains("Speech could not start"), "Operational status error was not produced.");
            AccessibleText(f.Status, "NativeReaderStatus", "Operational error");
        }
        using (var f = new Fixture(backend: new FakeBackend { Configure = s => s.BeforeSpeakReturn = (session, speech) =>
            { throw new NullReferenceException("Isolated accessibility error fixture."); } }))
        {
            f.Click(f.Play); PumpUntil(() => f.Observed.Any(t => t.IsFaulted));
            Check(f.Status.Text.Contains("operation failed"), "Unexpected status error was not produced.");
            AccessibleText(f.Status, "NativeReaderStatus", "Unexpected error");
        }
    }

    private sealed class BringIntoViewOnce : IDisposable
    {
        private readonly Run run;
        private readonly RequestBringIntoViewEventHandler handler;
        internal bool Entered;
        internal BringIntoViewOnce(Run run, Action action)
        {
            this.run = run;
            handler = (s, e) => { if (Entered) return; Entered = true; action(); };
            run.AddHandler(FrameworkElement.RequestBringIntoViewEvent, handler, true);
        }
        public void Dispose() => run.RemoveHandler(FrameworkElement.RequestBringIntoViewEvent, handler);
    }

    private static Run DisplayWord(Fixture f, int segment, string text) =>
        f.Reader.Document.Blocks.Cast<Paragraph>().ElementAt(segment).Inlines.OfType<Run>().Single(r => r.Text == text);
    private static Task Mutate(Fixture f, string action, int segment = 1, int offset = 8)
    {
        switch (action)
        {
            case "close": Void(f.View, "FrameClosed"); return Task.CompletedTask;
            case "stop": return Call(f.View, "StopAsync");
            case "dispose": ((IDisposable)f.View).Dispose(); return Task.CompletedTask;
            case "seek": return Call(f.View, "SeekAsync", Position(segment, offset));
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private static void ReentrantNotifications()
    {
        // Exact independent repro: the progress highlight synchronously closes the view while completion
        // for that same prompt is already in the mailbox. No fake Changed notification or delayed close.
        foreach (string action in new[] { "close", "stop", "dispose", "seek" })
        using (var f = new Fixture())
        {
            f.Start(); Task mutation = Task.CompletedTask; string during = null;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () =>
            { mutation = Mutate(f, action); during = Phase(f.View); }))
            {
                f.Session.ProgressAt(6); f.Session.Finish(); Settle(); Await(mutation); Settle();
                Check(hook.Entered, "Progress/completion did not synchronously raise the highlighted Run bring-into-view event.");
                string expected = action == "dispose" ? "Disposed" : action == "seek" ? "Speaking" : "Stopped";
                Check(Phase(f.View) == expected, "Reentrant " + action + " during highlight/completion was overwritten: during=" + during +
                    ", after=" + Phase(f.View) + ", launches=" + f.Backend.Launches.Count + ".");
                Check(f.Backend.Launches.Count == (action == "seek" ? 2 : 1), "Retired completion launched speech after reentrant " + action + ".");
                Check(action == "seek" ? Segment(f.View) == 1 && Offset(f.View) == 8 : Segment(f.View) == 0 && Offset(f.View) == 6,
                    "Retired completion changed the selected section/word after reentrant " + action + ".");
                Check(f.Backend.Launches[0].Session.Cancels == 1 && f.Backend.Launches[0].Session.Disposals == 1,
                    "Reentrant " + action + " did not retire exactly the old speech session.");
            }
        }

        foreach (string action in new[] { "close", "stop", "dispose", "seek" })
        using (var f = new Fixture())
        {
            f.Start(); Task mutation = Task.CompletedTask;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 1, "First"), () => mutation = Mutate(f, action, 0, 11)))
            {
                Task seek = Call(f.View, "SeekAsync", Position(1, 8)); Await(seek); Await(mutation); Settle();
                Check(hook.Entered, "Automatic seek restart did not exercise synchronous presentation reentry.");
                string expected = action == "dispose" ? "Disposed" : "Stopped";
                Check(Phase(f.View) == expected && f.Backend.Launches.Count == 1, "Old Seek restarted speech after reentrant " + action + ".");
                Check(action == "seek" ? Segment(f.View) == 0 && Offset(f.View) == 11 : Segment(f.View) == 1 && Offset(f.View) == 8,
                    "Old Seek overwrote newer reentrant selection for " + action + ".");
            }
        }

        foreach (bool resume in new[] { false, true })
        foreach (string action in new[] { "close", "stop", "dispose", "seek" })
        using (var f = new Fixture())
        {
            f.Start(); if (resume) Await(Call(f.View, "TogglePlaybackAsync"));
            FakeSession old = f.Session; int commands = resume ? old.Resumes : old.Pauses;
            Task mutation = Task.CompletedTask;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () => mutation = Mutate(f, action)))
            {
                Await(Call(f.View, "TogglePlaybackAsync")); Await(mutation); Settle();
                Check(hook.Entered, "Pending " + (resume ? "Resume" : "Pause") + " did not synchronously reenter presentation.");
                Check((resume ? old.Resumes : old.Pauses) == commands, "State command was sent to a retired prompt after reentrant " + action + ".");
                string expected = action == "dispose" ? "Disposed" : action == "seek" && !resume ? "Paused" : "Stopped";
                Check(Phase(f.View) == expected && f.Backend.Launches.Count == 1, "Pending state command overwrote the reentrant " + action + " transition.");
            }
        }

        foreach (string action in new[] { "close", "stop", "dispose", "seek" })
        using (var f = new Fixture(backend: new FakeBackend { Configure = s => s.HoldSpeak = true }))
        {
            Task start = Call(f.View, "TogglePlaybackAsync"); PumpUntil(() => f.Backend.Launches.Count == 1 && f.Session.Speeches.Count == 1);
            object prompt = ownerType.GetField("active", Members).GetValue(Owner(f.View));
            FakeSession old = f.Session; Task mutation = Task.CompletedTask;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () => mutation = Mutate(f, action)))
            {
                old.Last.Ready.SetResult(old.Last.Generation); Await(start);
                if (action == "seek")
                {
                    PumpUntil(() => f.Backend.Launches.Count == 2 && f.Session.Speeches.Count == 1);
                    f.Session.Last.Ready.SetResult(f.Session.Last.Generation);
                }
                Await(mutation); Settle();
                Check(hook.Entered && (bool)prompt.GetType().GetField("closed", Members).GetValue(prompt), "Accepted start did not exercise prompt retirement during Notify.");
                Check(!(bool)prompt.GetType().GetField("ready", Members).GetValue(prompt), "Accepted stale start called Ready after presentation retired its prompt.");
                Check(Phase(f.View) == (action == "dispose" ? "Disposed" : action == "seek" ? "Speaking" : "Stopped"),
                    "Accepted start overwrote reentrant " + action + ".");
            }
        }

        // BackgroundWork is also synchronous. Retiring completion must fence its continuation after observers.
        foreach (string action in new[] { "close", "stop", "dispose", "seek" })
        using (var f = new Fixture())
        {
            f.Start(); object owner = Owner(f.View); bool entered = false; Task mutation = Task.CompletedTask;
            Action<Task> observer = task =>
            {
                if (entered || !((UserControl)f.View).Dispatcher.CheckAccess() || (long)Get(owner, "SpeechGeneration") != 0) return;
                entered = true; mutation = Mutate(f, action);
            };
            EventInfo background = ownerType.GetEvent("BackgroundWork", Members);
            background.GetAddMethod(true).Invoke(owner, new object[] { observer });
            try
            {
                f.Session.Finish(); Settle(); Await(mutation); Settle();
                Check(entered, "Completion did not exercise synchronous BackgroundWork reentry.");
                Check(Phase(f.View) == (action == "dispose" ? "Disposed" : action == "seek" ? "Speaking" : "Stopped"),
                    "Completion transition ignored reentrant " + action + " from its background-task observer.");
                Check(f.Backend.Launches.Count == (action == "seek" ? 2 : 1), "Background observer retirement leaked or restarted stale speech.");
            }
            finally { background.GetRemoveMethod(true).Invoke(owner, new object[] { observer }); }
        }

        // A same-prompt Pause does not retire the accepted start: legitimate sticky early completion still wins.
        using (var f = new Fixture(backend: new FakeBackend { Configure = s =>
        { s.HoldSpeak = true; s.BeforeSpeakReturn = (session, speech) => session.Finish(speech.Generation); } }))
        {
            Task start = Call(f.View, "TogglePlaybackAsync"); PumpUntil(() => f.Backend.Launches.Count == 1 && f.Session.Speeches.Count == 1);
            Task pause = Task.CompletedTask;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () =>
            { if (Phase(f.View) == "Speaking") pause = Call(f.View, "TogglePlaybackAsync"); }))
            {
                f.Session.Last.Ready.SetResult(f.Session.Last.Generation); Await(start); Await(pause); Settle();
                Check(hook.Entered && Phase(f.View) == "Paused" && Segment(f.View) == 1,
                    "Same-prompt reentrant Pause suppressed legitimate accepted-start/early completion.");
                Check(f.Backend.Launches.Count == 1, "Same-prompt Pause restarted speech automatically.");
            }
        }

        foreach (string action in new[] { "close", "stop", "dispose", "seek" })
        using (var f = new Fixture())
        {
            Task mutation = Task.CompletedTask;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () => mutation = Mutate(f, action)))
            {
                Await(Call(f.View, "TogglePlaybackAsync")); Await(mutation); Settle();
                Check(hook.Entered && f.Backend.Launches.Count == 0, "Starting notification launched a worker after reentrant " + action + ".");
                Check(Phase(f.View) == (action == "dispose" ? "Disposed" : "Stopped"),
                    "Starting notification overwrote reentrant " + action + ".");
                if (action == "close" || action == "stop")
                {
                    f.Start();
                    Check(Phase(f.View) == "Speaking" && f.Backend.Launches.Count == 1, "Lifetime fencing suppressed later deliberate Play.");
                }
            }
        }

        using (var f = new Fixture())
        {
            f.Seek(0, 6); Void(f.View, "SetFollowing", false);
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () => Void(f.View, "FrameClosed")))
            {
                Await(Call(f.View, "NavigateAsync", 1, false)); Settle();
                Check(hook.Entered && Phase(f.View) == "Stopped", "Navigation Follow restore did not exercise synchronous close.");
                Check(Offset(f.View) == 6 && f.Backend.Launches.Count == 0, "Old navigation continued after Follow synchronously closed the view.");
            }
        }
        using (var f = new Fixture())
        {
            f.Start();
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () => ((IDisposable)f.View).Dispose()))
            {
                Await(Call(f.View, "HideAsync", true)); Settle();
                Check(hook.Entered && Phase(f.View) == "Disposed", "Hide notification did not exercise synchronous disposal.");
                Check(f.Hides == 0, "Disposed Hide continuation invoked the retired owning frame action.");
            }
        }
    }

    private static void Gates()
    {
        var enabled = previewType.GetMethod("IsEnabled", Static);
        Func<string[], string, bool> gate = (args, opt) => (bool)enabled.Invoke(null, new object[] { args, opt });
        foreach (string opt in new[] { "", "0", "true", " 1", "1 " })
            Check(!gate(new[] { "devenv.exe", "/RootSuffix", "Exp" }, opt), "Nonexact opt-in enabled the preview.");
        foreach (string[] args in new[] { new string[0], new[] { "devenv.exe" }, new[] { "/RootSuffix" },
            new[] { "/RootSuffix:Exp" }, new[] { "/RootSuffix", "Exp2" }, new[] { "Exp", "/RootSuffix" }, new[] { "/RootSuffix", "Main" } })
            Check(!gate(args, "1"), "Ungated/main/nonexact root enabled the preview.");
        Check(gate(new[] { "devenv.exe", "/RootSuffix", "Exp" }, "1"), "Exact Debug Exp gate was refused.");
        Check(gate(new[] { "/rootsuffix", "exp" }, "1"), "Gate changed established case-insensitive argument handling.");
        // The main Visual Studio instance runs a Debug build's opt-in features only with VSCOPILOTCHATVOICE_MAIN_VS=1 (exact), besides the feature's own opt-in.
        Type instanceGate = previewType.Assembly.GetType("VsCopilotChatVoice.VisualStudio.DebugInstanceGate", true);
        Func<string[], string, bool> allowed = (args, main) => (bool)instanceGate.GetMethod("IsAllowed", Static).Invoke(null, new object[] { args, main });
        Check(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_MAIN_VS") != "1", "The main-instance opt-in is set in the test environment, which would hide gate failures.");
        Check(allowed(new[] { "devenv.exe" }, "1") && allowed(new string[0], "1") && allowed(new[] { "/RootSuffix", "Main" }, "1"), "The main-instance opt-in was refused.");
        foreach (string main in new[] { null, "", "0", "true", " 1", "1 " })
            Check(!allowed(new[] { "devenv.exe" }, main), "A non-exact main-instance opt-in was accepted: " + (main ?? "unset"));
        Check(allowed(new[] { "devenv.exe", "/RootSuffix", "Exp" }, null) && !allowed(new[] { "devenv.exe", "/RootSuffix", "Exp2" }, null), "The experimental-instance rule changed.");
        Check(gate(new[] { "devenv.exe" }, "1") == false, "The preview gate opened for the main instance without the opt-in variable.");
        // The extension can switch its own features on at startup (no variables, no script): FeatureGates.SelfEnabled, false until the package sets it.
        Type featureGates = previewType.Assembly.GetType("VsCopilotChatVoice.VisualStudio.FeatureGates", true);
        PropertyInfo selfEnabled = featureGates.GetProperty("SelfEnabled", Static);
        Func<bool> ambient = () => (bool)enabled.Invoke(null, new object[] { new[] { "devenv.exe" }, null });
        string savedPreview = Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_READER_PREVIEW"), savedMain = Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_MAIN_VS");
        try
        {
            Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_READER_PREVIEW", null); Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_MAIN_VS", null);
            Check(!(bool)selfEnabled.GetValue(null) && !ambient(), "Features were on before the package switched them on.");
            selfEnabled.SetValue(null, true);
            Check(ambient(), "A self-enabled extension did not open the preview gate in an ordinary Visual Studio.");
            Check(!gate(new[] { "devenv.exe" }, "0") && !gate(new[] { "devenv.exe" }, ""), "An explicit opt-in value was overridden by self-enabling.");
            Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_READER_PREVIEW", "0");
            Check(!ambient(), "An environment variable set to 0 did not keep the feature off.");
            Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_READER_PREVIEW", null);
            selfEnabled.SetValue(null, false);
            Check(!ambient(), "Switching self-enabling off did not close the gate.");
            MethodInfo decide = featureGates.GetMethod("ShouldSelfEnable", Static);
            Func<string, bool, bool> should = (disable, flag) => (bool)decide.Invoke(null, new object[] { disable, flag });
            Check(should(null, true) && should("1", true) && should("", true) && !should("0", true) && !should(null, false) && !should("1", false), "The self-enable decision changed.");
        }
        finally
        {
            selfEnabled.SetValue(null, false);
            Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_READER_PREVIEW", savedPreview); Environment.SetEnvironmentVariable("VSCOPILOTCHATVOICE_MAIN_VS", savedMain);
        }
        var path = previewType.GetMethod("PreferencePath", Static);
        string isolated = Path.Combine(directory, "override.txt");
        string normal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatVoice", "reader-version.txt");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Exp" }, "1", isolated }) == isolated, "Gated preference override was ignored.");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Main" }, "1", isolated }) == normal, "Main instance honored a preview override.");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Exp" }, "0", isolated }) == normal, "Disabled gate honored a preview override.");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Exp" }, "1", " " }) == normal, "Empty override changed shared preference location.");
        string preparedDetailed = (string)previewType.GetField("DetailedFixture", Static).GetRawConstantValue();
        using (var f = new Fixture(detailed: preparedDetailed))
        {
            Check(f.Reader.Document.Blocks.Count >= 5, "Prepared fixture is too short for bounded native acceptance.");
            Check(new TextRange(f.Reader.Document.ContentStart, f.Reader.Document.ContentEnd).Text.Contains("prepared fixture"), "Detailed fixture lost its explicit prepared label.");
            Check(f.Backend.Launches.Count == 0, "Fixture initialization started speech.");
        }
    }

    private static Rect BoundsIn(FrameworkElement root, FrameworkElement element) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

    private static bool HasNamed<T>(FrameworkElement root, string id) where T : FrameworkElement
    {
        var stack = new Stack<DependencyObject>(); stack.Push(root);
        while (stack.Count > 0)
        {
            DependencyObject node = stack.Pop();
            if (node is T found && AutomationProperties.GetAutomationId(found) == id) return true;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) stack.Push(VisualTreeHelper.GetChild(node, i));
        }
        return false;
    }

    private static T Named<T>(FrameworkElement root, string id) where T : FrameworkElement
    {
        var stack = new Stack<DependencyObject>(); stack.Push(root);
        while (stack.Count > 0)
        {
            DependencyObject node = stack.Pop();
            if (node is T found && AutomationProperties.GetAutomationId(found) == id) return found;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++) stack.Push(VisualTreeHelper.GetChild(node, i));
        }
        throw new InvalidOperationException("Missing element " + id);
    }

    private static void ReaderPlacementMatchesPoc(Fixture f)
    {
        var view = (FrameworkElement)f.View;
        view.Measure(new Size(520, 400)); view.Arrange(new Rect(0, 0, 520, 400)); view.UpdateLayout();
        Rect reader = BoundsIn(view, f.Reader);
        Check(!HasNamed<RadioButton>(view, "NativeReaderConcise") && !HasNamed<RadioButton>(view, "NativeReaderDetailed"),
            "Removed Concise/Detailed version choices reappeared in the reader.");
        Rect follow = BoundsIn(view, Named<Button>(view, "NativeReaderFollow"));
        Rect previous = BoundsIn(view, Named<Button>(view, "NativeReaderPreviousSentence"));
        Rect play = BoundsIn(view, f.Play);
        Rect next = BoundsIn(view, Named<Button>(view, "NativeReaderNextSentence"));
        Rect stop = BoundsIn(view, Named<Button>(view, "NativeReaderStop"));
        Rect up = BoundsIn(view, Named<Button>(view, "NativeReaderPreviousParagraph"));
        Rect close = BoundsIn(view, Named<Button>(view, "NativeReaderClose"));
        Check(close.Right > follow.Right && close.Right > 480 && Math.Abs(close.Top - follow.Top) < 2, "Close is not the rightmost header button beside Follow.");
        var settingsButton = Named<Button>(view, "NativeReaderSettings");
        Rect settings = BoundsIn(view, settingsButton);
        Check(settings.Right <= follow.Left + 1 && Math.Abs(settings.Top - follow.Top) < 2, "Settings is not in the header immediately left of Follow.");
        int opened = 0;
        view.GetType().GetProperty("OpenSettings", Members).SetValue(view, new Action(() => opened++));
        settingsButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Check(opened == 1, "Reader Settings button did not ask the host to open Settings.");
        Rect down = BoundsIn(view, Named<Button>(view, "NativeReaderNextParagraph"));
        Check(follow.Right > 460 && follow.Bottom <= reader.Top + 1, "Follow is not in the header's right corner.");
        Check(previous.Left < play.Left && play.Left < next.Left && play.Top >= reader.Bottom - 1, "Previous/Play/Next are not below the text in order.");
        Check(Math.Abs((play.Left + play.Right) / 2 - 260) < 6, "Sentence transport is not centered at the bottom.");
        Check(stop.Left > next.Right + 20 && stop.Right > 460 && Math.Abs((stop.Top + stop.Bottom) / 2 - (play.Top + play.Bottom) / 2) < 6, "Stop is not right-aligned on the transport row.");
        Check(up.Left >= reader.Right - 1 && down.Left >= reader.Right - 1 && up.Bottom <= down.Top, "Paragraph up/down rail is not beside the text.");
        var stopButton = Named<Button>(view, "NativeReaderStop");
        Check(!stopButton.IsEnabled, "Fixture Stop expected disabled before playback.");
        var chrome = stopButton.Template.FindName("chrome", stopButton) as Border;
        Check(stopButton.Style.BasedOn != null && stopButton.Style.BasedOn.Setters.OfType<Setter>().Any(s => s.Property == Control.TemplateProperty), "Stop does not derive from the themed button template.");
        var plate = chrome?.Background as SolidColorBrush;
        Check(plate == null || plate.Color != Color.FromRgb(244, 244, 244), "Disabled Stop still paints the stock light plate.");
    }

    private static void PresentationAndNavigation()
    {
        using (var f = new Fixture())
        {
            Check(f.Reader.IsReadOnly && f.Reader.Focusable && f.Reader.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled, "Native document is not accessible/read-only/wrapping.");
            Check(f.Reader.Document.ColumnWidth == double.PositiveInfinity, "Document retained newspaper columns at narrow width.");
            ReaderPlacementMatchesPoc(f);
            foreach (Control control in Field<List<Control>>(f.View, "controls"))
            {
                Check(!string.IsNullOrWhiteSpace(AutomationProperties.GetAutomationId(control)), "Native control lacks automation identity.");
                Check(!string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)) && control.Focusable, "Native control lacks accessible name/keyboard focus.");
                Check(control.FocusVisualStyle != null, "Control lacks resource-based keyboard focus visual.");
            }
            f.Click(f.Play);
            PumpUntil(() => Phase(f.View) == "Speaking");
            Check(AutomationProperties.GetName(f.Play) == "Pause" && f.Status.Text.Contains("Speaking"), "Speaking notification did not update presentation.");
            Task.Run(() => f.Session.ProgressAt(6)).GetAwaiter().GetResult(); Settle();
            Check(Offset(f.View) == 6 && Field<Run>(f.View, "highlighted").Text == "beta", "Worker progress did not select the exact displayed word.");
            Check(f.Session.WrongThreadCommands == 0, "UI operation left its owning dispatcher.");
            f.Click(f.Play);
            PumpUntil(() => Phase(f.View) == "Paused");
            Check(AutomationProperties.GetName(f.Play) == "Resume" && f.Status.Text.Contains("Paused"), "Pause acknowledgement did not update presentation.");
            f.Click(f.Play); PumpUntil(() => Phase(f.View) == "Speaking");
            Check(f.Session.Speeches.Count == 1 && f.Session.Resumes == 1, "Resume restarted the prompt.");
            Await(Call(f.View, "StopAsync"));
            Check(Offset(f.View) == 6 && AutomationProperties.GetName(f.Play) == "Play", "Stop lost selection or presentation state.");
            f.Seek(0, 0); Await(Call(f.View, "NavigateAsync", 1, false));
            Check(Segment(f.View) == 0 && Offset(f.View) == 18, "Sentence navigation skipped its intra-paragraph destination.");
            Await(Call(f.View, "NavigateAsync", 1, true));
            Check(Segment(f.View) == 1 && Offset(f.View) == 0, "Paragraph navigation confused sentence offsets.");
            var paragraphs = f.Reader.Document.Blocks.Cast<Paragraph>().ToArray();
            var marker = (Run)paragraphs[1].Inlines.FirstInline;
            Await(Call(f.View, "SeekPointerAsync", marker.ContentStart));
            Check(Segment(f.View) == 1 && Offset(f.View) == 0 && Field<Run>(f.View, "highlighted").Text == "2. ", "Displayed step marker did not map to spoken prefix.");
            var words = paragraphs[0].Inlines.OfType<Run>().Where(r => !string.IsNullOrWhiteSpace(r.Text)).ToArray();
            Await(Call(f.View, "SeekPointerAsync", words[2].ContentStart));
            Check(Segment(f.View) == 0 && Offset(f.View) == 11, "Selected word pointer mapped to wrong section/offset.");
            f.Start();
            Check(f.Session.Last.Text == "gamma. Next sentence.", "Selected-word Play did not speak only the suffix.");
            f.Session.Finish(); Settle();
            Check(Segment(f.View) == 1 && Field<TextBlock>(f.View, "sectionProgress").Text.Contains("Section 2"), "Sequential completion did not notify the view.");
            f.Session.Finish(); Settle();
            Check(Phase(f.View) == "Finished" && f.Status.Text.Contains("Finished") && AutomationProperties.GetName(f.Play) == "Play", "Natural final completion did not update the view.");
            f.Start(); Check(Segment(f.View) == 0 && Offset(f.View) == 0, "Finished Play did not restart reply bounds.");
        }
    }

    private static void OperationalErrors()
    {
        using (var f = new Fixture(backend: new FakeBackend { HoldLaunch = true }))
        {
            Task play = Call(f.View, "TogglePlaybackAsync");
            Check(Phase(f.View) == "Starting" && !f.Play.IsEnabled, "Starting state was not visible/disabled.");
            f.Backend.Launches[0].Fail(new IOException("Expected isolated worker refusal.")); Await(play);
            Check(Phase(f.View) == "Error" && f.Status.Text.Contains("Speech could not start"), "Operational backend failure was hidden.");
            f.Backend.HoldLaunch = false; f.Start();
            Check(Phase(f.View) == "Speaking" && f.Backend.Launches.Count == 2, "Deliberate retry did not recover operational failure.");
        }
        var broken = new FakeBackend { Configure = s => s.BeforeSpeakReturn = (session, speech) => { throw new NullReferenceException("Isolated unexpected failure."); } };
        using (var f = new Fixture(backend: broken))
        {
            f.Click(f.Play);
            PumpUntil(() => f.Observed.Any(t => t.IsFaulted));
            Check(f.Status.Text.Contains("operation failed") && f.Observed.Any(t => t.IsFaulted && t.Exception.GetBaseException() is NullReferenceException), "Unexpected UI task failure was swallowed or unreported.");
        }
        var brokenAdvance = new FakeBackend { Configure = s => s.BeforeSpeakReturn = (session, speech) =>
        { if (speech.Generation > 1) throw new NullReferenceException("Isolated autonomous advance failure."); } };
        using (var f = new Fixture(backend: brokenAdvance))
        {
            f.Start(); f.Session.Finish();
            PumpUntil(() => f.Observed.Any(t => t.IsFaulted));
            Check(f.Status.Text.Contains("operation failed"), "Autonomous sequential-advance task failure was not visible/observed.");
        }
    }

    private static void ThemeAndNarrowLayout()
    {
        using (var f = new Fixture())
        {
            var view = (UserControl)f.View;
            Void(view, "ApplyTheme", false); Void(view, "Refresh");
            object text = Get(view, "TextKey"), background = Get(view, "BackgroundKey"),
                highlight = Get(view, "HighlightKey"), highlightedText = Get(view, "HighlightTextKey");
            view.Resources[text] = Brushes.DarkBlue; view.Resources[background] = Brushes.Beige;
            view.Resources[highlight] = Brushes.Navy; view.Resources[highlightedText] = Brushes.White;
            view.Resources[SystemColors.GrayTextBrushKey] = Brushes.Gray;
            Void(view, "ApplyTheme", false); Void(view, "Refresh");
            var marker = f.Reader.Document.Blocks.Cast<Paragraph>().Last().Inlines.OfType<Run>().First();
            Check(marker.Foreground == Brushes.DarkBlue && view.Foreground == Brushes.DarkBlue, "Body/marker/header did not inherit dynamic owning-theme text.");
            Check(f.Reader.Background == Brushes.Beige && f.Reader.SelectionBrush == Brushes.Navy, "Content/selection did not use owning dynamic resources.");
            Check(Field<Run>(view, "highlighted").Background == Brushes.Navy && Field<Run>(view, "highlighted").Foreground == Brushes.White, "Highlight/foreground did not use owning resources.");
            Check(Field<Button>(view, "stop").Foreground == Brushes.Gray, "Disabled control did not use dynamic system gray text.");
            Check(((TextBlock)Field<Button>(view, "play").Content).Foreground == Brushes.DarkBlue,
                "Button glyph did not inherit the owning theme text brush: " + ((TextBlock)Field<Button>(view, "play").Content).Foreground);
            view.Resources[text] = Brushes.DarkGreen;
            Void(view, "ApplyTheme", false);
            Check(marker.Foreground == Brushes.DarkGreen, "Live resource change left hard-coded marker colors.");
            var playButton = Field<Button>(view, "play");
            Check(playButton.ReadLocalValue(Control.ForegroundProperty) == DependencyProperty.UnsetValue && playButton.Foreground == Brushes.DarkGreen,
                "Icon button foreground was frozen to a resolved brush instead of following the VS theme resource: " + playButton.ReadLocalValue(Control.ForegroundProperty));
            view.Resources[text] = Brushes.DarkRed; Settle();
            Check(playButton.Foreground == Brushes.DarkRed, "Icon button did not follow a VS theme switch without re-applying the theme.");
            view.Resources[text] = Brushes.DarkGreen;
            view.Measure(new Size(180, 650)); view.Arrange(new Rect(0, 0, 180, 650)); view.UpdateLayout();
            foreach (Control control in Field<List<Control>>(view, "controls"))
            {
                Rect box = control.TransformToAncestor(view).TransformBounds(new Rect(control.RenderSize));
                Check(box.Left >= -0.5 && box.Right <= 180.5, "Narrow-window control is clipped: " + AutomationProperties.GetAutomationId(control));
            }
            Check(f.Reader.ActualWidth <= 180 && f.Reader.HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled, "Narrow-window reply forced horizontal scrolling.");
            Void(view, "ApplyTheme", true); Void(view, "Refresh");
            Check(Get(view, "TextKey") == SystemColors.WindowTextBrushKey && Get(view, "BackgroundKey") == SystemColors.WindowBrushKey,
                "High Contrast did not override owning theme with system content resources.");
            Check(Get(view, "HighlightKey") == SystemColors.HighlightBrushKey && Get(view, "HighlightTextKey") == SystemColors.HighlightTextBrushKey,
                "High Contrast did not override highlight/selection resources.");
            Check(Get(view, "ErrorKey") == SystemColors.WindowTextBrushKey, "High Contrast error text lacks system contrast override.");
            Check(f.Reader.Background == SystemColors.WindowBrush && f.Reader.SelectionBrush == SystemColors.HighlightBrush,
                "High Contrast content/selection was not opaque system rendering.");
            Check(Field<Run>(view, "highlighted").Foreground == SystemColors.HighlightTextBrush, "High Contrast highlight text did not update.");
            Void(view, "ApplyTheme", false); Void(view, "Refresh");
            Check(marker.Foreground == Brushes.DarkGreen && f.Reader.Background == Brushes.Beige, "Returning from High Contrast lost live owning resources.");
        }
    }

    private static void PendingStatePresentation()
    {
        using (var f = new Fixture(backend: new FakeBackend { Configure = s => s.HoldPause = true }))
        {
            f.Start(); Task pause = Call(f.View, "TogglePlaybackAsync");
            Check(Phase(f.View) == "Pausing" && f.Status.Text.Contains("Pausing") && !f.Play.IsEnabled, "Pending Pause was not visibly bounded/disabled.");
            f.Session.ProgressAt(11); Settle();
            Check(Field<Run>(f.View, "highlighted").Text == "gamma.", "Pending state progress did not update exact visible word.");
            FakeSession old = f.Session;
            Await(Call(f.View, "HideAsync", false));
            old.PauseReady.SetResult(true); Await(pause); Settle();
            Check(Phase(f.View) == "Stopped" && f.Status.Text.Contains("Stopped") && Offset(f.View) == 11, "Late Pause after hide revived UI state/position.");
        }
        using (var f = new Fixture(backend: new FakeBackend { Configure = s => s.HoldPause = true }))
        {
            f.Start(); Task pause = Call(f.View, "TogglePlaybackAsync");
            f.Session.PauseReady.SetResult(false); f.Session.Finish(); Await(pause); Settle();
            Check(Phase(f.View) == "Paused" && Segment(f.View) == 1 && Field<TextBlock>(f.View, "sectionProgress").Text.Contains("Section 2") && AutomationProperties.GetName(f.Play) == "Resume",
                "Natural completion before Pause confirmation did not publish the audited next-section state.");
        }
        using (var f = new Fixture(backend: new FakeBackend { Configure = s => s.BeforeSpeakReturn = (session, speech) => session.ProgressAt(6, speech.Generation) }))
        {
            f.Start(); Settle();
            Check(Offset(f.View) == 6 && Field<Run>(f.View, "highlighted").Text == "beta", "Early worker event before Speak return was lost by presentation notifications.");
        }
        using (var f = new Fixture())
        {
            f.Start(); Action<long, int> late = f.Session.Progress;
            f.Session.ProgressAt(6);
            Await(Call(f.View, "HideAsync", false)); Settle();
            Check(Phase(f.View) == "Stopped" && Offset(f.View) == 0 && !f.Status.Text.Contains("operation failed"),
                "Retired queued progress/cancelled dispatcher task revived selection or displayed an unexpected failure.");
            late(f.Session.Last.Generation, 11); Settle();
            Check(Offset(f.View) == 0 && Phase(f.View) == "Stopped", "Early/stale callback after hide changed presentation.");
        }
    }

    private static void KeyboardAndFollow()
    {
        using (var f = new Fixture())
        {
            object view = f.View;
            var control = (UserControl)view;
            Check(!HandleKey(view, Key.Space, new TextBox()), "Keyboard outside reader was intercepted.");
            Check(!HandleKey(view, Key.Space, f.Reader, handled: true), "Handled key was invoked again.");
            Check(!HandleKey(view, Key.Space, f.Reader, repeat: true), "Repeated key toggled transport.");
            Check(!HandleKey(view, Key.Space, f.Reader, modifiers: ModifierKeys.Control), "Modified editor shortcut was intercepted.");
            Check(!HandleKey(view, Key.Tab, f.Reader), "Tab navigation was intercepted.");
            foreach (Control native in Field<List<Control>>(view, "controls"))
                Check(!HandleKey(view, Key.Space, native) && !HandleKey(view, Key.Right, native), "Reader stole a native button/radio key.");
            var combo = new ComboBox(); var edit = new TextBox(); var scroll = new ScrollBar();
            var layout = (DockPanel)control.Content; layout.Children.Add(combo); layout.Children.Add(edit); layout.Children.Add(scroll);
            Check(!HandleKey(view, Key.Down, combo) && !HandleKey(view, Key.Left, edit) && !HandleKey(view, Key.Down, scroll), "Dropdown/edit/scrollbar keys were intercepted.");
            Check(f.Backend.Launches.Count == 0, "Refused keys started speech.");
            Check(HandleKey(view, Key.Space, f.Reader), "Focused reader Space was refused."); PumpUntil(() => Phase(view) == "Speaking");
            Check(f.Backend.Launches.Count == 1, "Focused Space invoked Play more than once.");
            Check(HandleKey(view, Key.Space, f.Reader), "Focused pause Space was refused."); PumpUntil(() => Phase(view) == "Paused");
            Check(f.Session.Pauses == 1, "Focused Space paused more than once.");
            Check(HandleKey(view, Key.Right, f.Reader), "Focused sentence Right was refused."); Settle();
            Check(Segment(view) == 0 && Offset(view) == 18, "Keyboard sentence navigation used wrong offset.");
            Check(HandleKey(view, Key.Down, f.Reader), "Focused paragraph Down was refused."); Settle();
            Check(Segment(view) == 1 && Offset(view) == 0, "Keyboard paragraph navigation used wrong offset.");
            Check(HandleKey(view, Key.Up, f.Reader), "Focused paragraph Up was refused."); Settle();
            Check(Segment(view) == 0, "Keyboard Up did not return paragraph.");
            Check(HandleKey(view, Key.End, f.Reader), "Focused End was refused."); Settle();
            Check(Segment(view) == 1 && Offset(view) == 25, "End did not select the last word of the reply.");
            Check(HandleKey(view, Key.Home, f.Reader), "Focused Home was refused."); Settle();
            Check(Segment(view) == 0 && Offset(view) == 0, "Home did not select reply start.");
            f.Reader.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, 0, 120) { RoutedEvent = Mouse.PreviewMouseWheelEvent });
            Check(!(bool)Get(view, "Following") && f.Status.Text.Contains("suspended"), "Manual wheel did not suspend Follow.");
            f.Start(); f.Session.ProgressAt(6); Settle();
            Check(!(bool)Get(view, "Following") && Offset(view) == 6, "Speech progress restored Follow during manual browsing.");
            f.Click(Field<Button>(view, "follow"));
            Check((bool)Get(view, "Following") && Offset(view) == 6, "Explicit Follow lost selected word or failed to restore follow.");
            f.Reader.RaiseEvent(new ScrollEventArgs(ScrollEventType.ThumbTrack, 2) { RoutedEvent = ScrollBar.ScrollEvent });
            Check(!(bool)Get(view, "Following"), "Scrollbar browsing did not suspend Follow.");
            f.Seek(0, 11); Check((bool)Get(view, "Following"), "Explicit word seek did not restore Follow.");
            Check(HandleKey(view, Key.Escape, f.Reader), "Focused Esc was refused."); Settle();
            Check(f.Hides == 1 && Phase(view) == "Stopped" && Offset(view) == 11, "Esc did not stop/hide exactly once while retaining position.");
            Check(!f.Reader.IsKeyboardFocused && !control.IsKeyboardFocused, "Scrolling or seeking stole keyboard focus.");
        }
    }

    private sealed class FrameProxy : RealProxy
    {
        internal object Sink;
        internal int Advises, Unadvises;
        internal int Result;
        internal FrameProxy(Type contract) : base(contract) { }
        public override IMessage Invoke(IMessage message)
        {
            var call = (IMethodCallMessage)message;
            object[] output = (object[])call.Args.Clone();
            switch (call.MethodName)
            {
                case "Advise": Advises++; Sink = call.Args[0]; output[1] = 71u; break;
                case "Unadvise": Unadvises++; Check((uint)call.Args[0] == 71, "Frame sink released another subscription."); break;
                default: throw new NotSupportedException(call.MethodName);
            }
            return new ReturnMessage(Result, output, output.Length, call.LogicalCallContext, call);
        }
    }
    private static object FrameSink(object view) => Activator.CreateInstance(frameType, Members, null, new[] { view }, null);
    private static void Attach(object sink, object frame) => frameType.GetMethod("Attach", Members).Invoke(sink, new[] { frame });
    private static void Close(object sink)
    {
        object[] options = { 123u };
        Check((int)frameType.GetMethod("OnClose", Members).Invoke(sink, options) == 0 && (uint)options[0] == 123u,
            "Close notification overwrote VS options or refused normal close.");
    }
    private static void FrameAndLifetime()
    {
        Type contract = frameType.GetInterfaces().Single(t => t.Name == "IVsWindowFrameNotify").Assembly.GetType("Microsoft.VisualStudio.Shell.Interop.IVsWindowFrame2", true);
        using (var f = new Fixture(frame: false))
        {
            var proxy = new FrameProxy(contract); object sink = FrameSink(f.View);
            try
            {
                Attach(sink, new object());
                Check(!f.Play.IsEnabled && Field<TextBlock>(f.View, "frameNotice").Text.Contains("unavailable"), "Missing frame contract did not fail closed visibly.");
                f.Start(); Check(f.Backend.Launches.Count == 0, "Missing close registration permitted speech.");
                proxy.Result = unchecked((int)0x80004005); Attach(sink, proxy.GetTransparentProxy());
                Check(!f.Play.IsEnabled, "Failed Advise permitted speech.");
                proxy.Result = 0; Attach(sink, proxy.GetTransparentProxy());
                Check(f.Play.IsEnabled && proxy.Advises == 2 && proxy.Sink == sink, "Frame notification did not register its exact owned sink.");
                f.Seek(0, 6); f.Start();
                foreach (string method in new[] { "OnShow", "OnMove", "OnSize", "OnDockableChange" })
                    foreach (MethodInfo m in frameType.GetMethods(Members).Where(m => m.Name == method))
                        m.Invoke(sink, m.GetParameters().Select(p => (object)0).ToArray());
                var view = (UserControl)f.View;
                view.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
                view.Visibility = Visibility.Hidden; view.Visibility = Visibility.Visible;
                Check(Phase(f.View) == "Speaking" && f.Session.Cancels == 0, "Dock/tab/auto-hide/unload changed playback lifetime.");
                Close(sink); Settle();
                Check(Phase(f.View) == "Stopped" && Offset(f.View) == 6 && !((bool)Get(f.View, "IsDisposed")), "Synthetic X destroyed reply/position or failed to stop.");
                Check(f.Session.Cancels == 1 && f.Session.Disposals == 1 && f.Hides == 0, "Frame X forced manual hide/geometry or leaked worker.");
                view.Visibility = Visibility.Visible; view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent)); Settle();
                Check(Phase(f.View) == "Stopped" && f.Backend.Launches.Count == 1, "Reopen automatically started speech.");
            }
            finally { ((IDisposable)sink).Dispose(); ((IDisposable)sink).Dispose(); }
            Check(proxy.Unadvises == 1, "Frame sink unadvised more than once.");
            Close(sink); Check(Phase(f.View) == "Stopped", "Retired close sink affected state.");
        }
        using (var f = new Fixture(backend: new FakeBackend { HoldLaunch = true }))
        {
            Task startup = Call(f.View, "TogglePlaybackAsync");
            object sink = FrameSink(f.View);
            Close(sink);
            Check(Phase(f.View) == "Stopped" && f.Backend.Launches[0].Token.IsCancellationRequested, "Close during startup did not fence pending launch.");
            f.Backend.Launches[0].Complete(); Await(startup); Settle();
            Check(f.Session.Disposals == 1 && f.Session.Speeches.Count == 0, "Close/start race revived or leaked late worker.");
            ((IDisposable)sink).Dispose();
        }
        using (var f = new Fixture(backend: new FakeBackend { Configure = s => s.HoldCancel = true }))
        {
            f.Start(); Task hidden = Call(f.View, "HideAsync", true);
            Check(!hidden.IsCompleted && f.Hides == 1 && Phase(f.View) == "Stopped", "Hide blocked on cancellation acknowledgement.");
            f.Session.CancelReady.SetResult(true); Await(hidden);
            Check(f.Session.Disposals == 1, "Delayed cancellation did not dispose exact worker.");
        }
    }

    private static object PreviewMember(object target, string name)
    {
        PropertyInfo property = target.GetType().GetProperty(name, Members);
        FieldInfo field = property == null ? target.GetType().GetField(name, Members) : null;
        if (property == null && field == null) throw new MissingMemberException(target.GetType().FullName, name);
        return property != null ? property.GetValue(target) : field.GetValue(target);
    }

    // The worker acknowledges options before it starts speaking, so Preview must keep the worker alive until Completed.
    private static void SettingsPreviewWaitsForSpeech()
    {
        string worker = Path.Combine(AppContext.BaseDirectory, "VsCopilotChatVoice.Reader.exe");
        Check(File.Exists(worker), "Preview worker fixture exists.");
        Type previewHelper = assembly.GetType("VsCopilotChatVoice.VisualStudio.SpeechPreview", true);
        Type hostType = assembly.GetType("VsCopilotChatVoice.Speech.SpeechWorkerHost", true);
        Type snapshotType = assembly.GetType("VsCopilotChatVoice.Speech.SpeechOptionsSnapshot", true);
        Type queryType = assembly.GetType("VsCopilotChatVoice.Speech.SpeechCapabilityQuery", true);
        MethodInfo speak = previewHelper.GetMethod("SpeakAsync", Static);
        Task<object> StartPreview(string voiceName, CancellationToken token, out object host)
        {
            Task launch = (Task)hostType.GetMethod("LaunchAsync", new[] { typeof(string), typeof(bool), typeof(TimeSpan), typeof(CancellationToken) })
                .Invoke(null, new object[] { worker, true, TimeSpan.FromSeconds(15), CancellationToken.None });
            launch.GetAwaiter().GetResult();
            host = launch.GetType().GetProperty("Result").GetValue(launch);
            object options = Activator.CreateInstance(snapshotType, voiceName, 0, 100);
            Task task = (Task)speak.Invoke(null, new[] { host, "This is a preview.", options, TimeSpan.FromSeconds(30), token });
            return task.ContinueWith(t => { t.GetAwaiter().GetResult(); return (object)null; });
        }
        Task capability = (Task)queryType.GetMethod("QueryAsync", Static).Invoke(null, new object[] { worker, TimeSpan.FromSeconds(15), CancellationToken.None });
        capability.GetAwaiter().GetResult();
        object voices = capability.GetType().GetProperty("Result").GetValue(capability);
        string voice = ((IEnumerable)PreviewMember(voices, "Voices")).Cast<object>()
            .Where(v => (bool)PreviewMember(v, "Enabled")).Select(v => (string)PreviewMember(v, "Name")).First();
        object host;
        Task<object> selected = StartPreview(voice, CancellationToken.None, out host);
        try
        {
            selected.GetAwaiter().GetResult();
            Check(true, "Preview with the selected voice runs to the worker's Completed event before teardown.");
        }
        finally { ((IDisposable)host).Dispose(); }
        Task<object> missing = StartPreview("Missing preview voice " + Guid.NewGuid().ToString("N"), CancellationToken.None, out host);
        try { Reject(() => missing.GetAwaiter().GetResult(), typeof(InvalidOperationException), "Missing preview voice is reported, not substituted."); }
        finally { ((IDisposable)host).Dispose(); }
        using (var stop = new CancellationTokenSource())
        {
            stop.Cancel();
            Reject(() => StartPreview(voice, stop.Token, out host).GetAwaiter().GetResult(), typeof(OperationCanceledException), "Cancelled Preview stops without fault.");
            ((IDisposable)host).Dispose();
        }
    }

    private static void SettingsUsesThemedControls()
    {
        Type styles = assembly.GetType("VsCopilotChatVoice.VisualStudio.VsThemedStyles", true);
        Func<string, Style> build = name => (Style)styles.GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
        var button = new Button { Style = build("Button"), Content = "Text" };
        button.Measure(new Size(200, 40)); button.Arrange(new Rect(0, 0, 200, 40)); button.UpdateLayout();
        var buttonChrome = button.Template.FindName("chrome", button) as Border;
        Check(buttonChrome != null && buttonChrome.Opacity == 1, "Themed button template lacks chrome or starts dimmed.");
        button.IsEnabled = false; button.UpdateLayout();
        Check(buttonChrome.Opacity < 1, "Disabled themed button is not dimmed (stock light plate risk).");
        Check(buttonChrome.Background is not SolidColorBrush plate || plate.Color != Color.FromRgb(244, 244, 244), "Themed button paints the stock light plate.");
        foreach (string name in new[] { "RadioButton", "CheckBox", "ComboBox", "ComboBoxItem", "IconButton", "VersionChoice" })
        {
            Style built = build(name);
            Control control = name == "RadioButton" || name == "VersionChoice" ? new RadioButton { Content = "x" } : name == "CheckBox" ? new CheckBox { Content = "x" }
                : name == "IconButton" ? new Button { Content = "x" } : name == "ComboBox" ? new ComboBox { Width = 120 } : (Control)new ComboBoxItem { Content = "x" };
            control.Style = built; control.Measure(new Size(200, 40)); control.Arrange(new Rect(0, 0, 200, 40)); control.UpdateLayout();
            Check(control.Template != null && VisualTreeHelper.GetChildrenCount(control) > 0, "Themed " + name + " template did not build.");
            control.IsEnabled = false; control.UpdateLayout();
            Check(control.Opacity < 1 || (VisualTreeHelper.GetChild(control, 0) as UIElement)?.Opacity < 1, "Disabled themed " + name + " is not dimmed.");
        }
        var slider = new Slider { Style = build("Slider"), Width = 200 };
        slider.Measure(new Size(200, 40)); slider.Arrange(new Rect(0, 0, 200, 40)); slider.ApplyTemplate(); slider.UpdateLayout();
        Check(slider.Template.FindName("PART_Track", slider) is System.Windows.Controls.Primitives.Track track && track.Thumb != null,
            "Themed settings slider template lacks a working track and thumb.");
        slider.IsEnabled = false;
        Check(slider.Opacity < 1, "Disabled themed slider is not dimmed.");
    }

    private static void DispatcherAndShutdown()
    {
        using (var f = new Fixture())
        {
            Exception error = Task.Run(() => { try { Get(f.View, "Following"); return null; } catch (Exception ex) { return Unwrap(ex); } }).GetAwaiter().GetResult();
            Check(error is InvalidOperationException, "View model read outside owning dispatcher succeeded.");
            error = Task.Run(() => { try { Call(f.View, "TogglePlaybackAsync"); return null; } catch (Exception ex) { return Unwrap(ex); } }).GetAwaiter().GetResult();
            Check(error is InvalidOperationException && f.Backend.Launches.Count == 0, "Off-dispatcher transport touched model/backend.");
        }
        FakeBackend backend = new FakeBackend { HoldLaunch = true };
        object view = null; Task startup = null; Exception failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var d = Dispatcher.CurrentDispatcher;
                view = Activator.CreateInstance(viewType, Members, null, new object[] { backend.Proxy,
                    Path.Combine(directory, "shutdown.txt"), Detailed, null, new Action(() => { }), new Action<Task>(t => { }) }, null);
                Void(view, "SetFrameAvailable", true, null);
                startup = Call(view, "TogglePlaybackAsync");
                ((IDisposable)view).Dispose();
                d.InvokeShutdown();
            }
            catch (Exception ex) { failure = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        Check(thread.Join(5000) && failure == null, "Shutdown fixture failed: " + failure);
        backend.Launches[0].Complete();
        PumpUntil(() => startup.IsCompleted && backend.Latest.Disposals == 1);
        Check(backend.Latest.Speeches.Count == 0 && backend.Launches[0].Token.IsCancellationRequested, "Dispatcher shutdown revived late launch.");
    }
}
