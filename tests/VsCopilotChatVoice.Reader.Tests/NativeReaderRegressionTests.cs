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
    private const string Concise = "[{\"id\":\"b\",\"kind\":\"step\",\"text\":\"Brief step.\",\"number\":2}," +
        "{\"id\":\"a\",\"kind\":\"paragraph\",\"text\":\"  Brief alpha.\"}]";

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
            ReentrantVersionSelection();
            ReentrantNotifications();
            Gates();
            ExplicitDeliveredContent();
            CopiedReplyContent();
            NativeReplyPlaybackPreferencesAndDuplicates();
            NativeReplyPlaybackColdStartup();
            NativeReplyPlaybackQueuePolicies();
            NativeReplyPlaybackImmediateRetirement();
            NativeReplyPlaybackCompletionBeforeDeferredStop();
            NativeReplyPlaybackRapidSpeakerOffOn();
            NativeReplyPlaybackStoppedVersionPlay();
            NativeReplyPlaybackManualAttachment();
            NativeReplyPlaybackManualSpeakerOffTransport();
            NativeReplyPlaybackPauseResumeAndVersion();
            NativeReplyPlaybackUserStopAndClose();
            NativeReplyPlaybackCaptureHold();
            NativeReplyPlaybackOwnerRetirement();
            NativeReplyPlaybackStoppedDispatcherShutdown();
            NativeReplyPlaybackActiveDispatcherShutdown();
            NativeReplyPlaybackStartingDispatcherShutdown();
            NativeReplyPlaybackStalePresentationAndErrors();
            Preferences();
            PresentationAndNavigation();
            ThemeAndNarrowLayout();
            VersionSwitchAndErrors();
            PendingStatePresentation();
            KeyboardAndFollow();
            FrameAndLifetime();
            DispatcherAndShutdown();
            SettingsPreviewWaitsForSpeech();
            SettingsUsesThemedControls();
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
        File.WriteAllText(path, "Concise");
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
            Check(File.ReadAllText(path) == "Concise" && !(bool)Get(Owner(view), "IsConcise") &&
                Field<TextBlock>(view, "preferenceNotice").Text.Contains("unchanged"),
                "Missing copied Concise content overwrote the remembered choice or lacked a warning.");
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
                    backend.Launches.Count == launches && File.ReadAllText(path) == "Concise",
                    "Reopening copied text lost position/preferences or restarted speech.");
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
            File.WriteAllText(path, "Concise");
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
                Check(Phase(view) == "Stopped" && (bool)Get(Owner(view), "IsConcise"), "Delivered view autoplayed or lost saved Concise.");
                Check(new TextRange(Field<RichTextBox>(view, "reader").Document.ContentStart,
                    Field<RichTextBox>(view, "reader").Document.ContentEnd).Text.Contains("Brief delivered reply"), "Delivered view did not display supplied Concise.");
                Await(Call(view, "ChooseVersionAsync", false));
                Check(Phase(view) == "Paused" && File.ReadAllText(path).Trim() == "Detailed", "Delivered version switching lost paused persistence.");
                Check(new TextRange(Field<RichTextBox>(view, "reader").Document.ContentStart,
                    Field<RichTextBox>(view, "reader").Document.ContentEnd).Text.Contains("Detailed delivered test reply"), "Delivered Detailed text was fabricated or lost.");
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

    private static void NativeReplyPlaybackStoppedVersionPlay()
    {
        foreach (bool complete in new[] { false, true })
        using (var f = new PlaybackFixture())
        {
            f.Preferences(true); object a = f.Deliver("A"); f.Playing(1);
            if (complete) f.Finish(); else Await(Call(f.View, "StopFromUserAsync"));
            PumpUntil(() => f.PolicyPhase == "Stopped");
            object retainedView = f.View;
            Await(Call(retainedView, "ChooseVersionAsync", true)); Settle();
            Check(f.PolicyPhase == "Stopped" && Phase(retainedView) == "Paused" && f.Backend.Launches.Count == 1 &&
                File.ReadAllText(f.PreferencePath).Trim() == "Concise", "Version choice after Stop/completion started speech or changed the stopped policy.");
            f.Presenter = (reply, token) => Task.FromResult(retainedView);
            Await(Call(retainedView, "TogglePlaybackAsync")); f.Playing(2);
            Check(ReferenceEquals(f.View, retainedView) && ReferenceEquals(f.Presented[1], a) &&
                f.Backend.Launches.Count == 2 && f.Backend.Latest.Last.Text == "Brief reply A." && f.Errors.Count == 0,
                "Play after stopped/finished version switching used an inapplicable Resume instead of explicit latest replay.");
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
            Await(Call(manual, "ChooseVersionAsync", true)); Settle();
            Check(Phase(manual) == "Paused" && f.PolicyPhase == "Stopped" && f.Backend.Launches.Count == 1,
                "Manual version choice autoplayed or claimed an active policy reply.");
            f.Presenter = (reply, token) => Task.FromResult(manual);
            Await(Call(manual, "TogglePlaybackAsync")); f.Playing(2);
            Check(ReferenceEquals(f.Presented[1], b) && f.Backend.Latest.Last.Text == "Brief reply B.",
                "Manually attached version could not explicitly play its canonical reply.");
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
            f.Preferences(false); File.WriteAllText(f.PreferencePath, "Concise");
            object a = f.Capture("A"); f.Receive(a, false); object manual = f.CreateView(a);
            f.Invoke("AttachManualView", manual, a);
            Await(Call(manual, "TogglePlaybackAsync"));
            Check(Phase(manual) == "Speaking" && f.PolicyPhase == "Stopped" && f.Backend.Launches.Count == 1 &&
                f.Backend.Latest.Last.Text == "Brief reply A." && f.Errors.Count == 0,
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
                (bool)Get(Owner(manual), "IsConcise") && File.ReadAllText(f.PreferencePath).Trim() == "Concise",
                "Speaker Off manual completion fabricated a policy signal, replayed history or lost the isolated preference.");
        }
    }

    private static void NativeReplyPlaybackPauseResumeAndVersion()
    {
        using (var f = new PlaybackFixture())
        {
            f.Preferences(true); f.Deliver("A"); f.Playing(1); FakeSession session = f.Backend.Latest;
            session.HoldPause = true; Task pause = Call(f.View, "TogglePlaybackAsync"); PumpUntil(() => session.Pauses == 1);
            f.Deliver("B");
            Check(!pause.IsCompleted && f.PolicyPhase == "Pausing" && f.Presented.Count == 1, "Pause was acknowledged before transport.");
            session.PauseReady.SetResult(true); Await(pause); PumpUntil(() => f.PolicyPhase == "Paused");
            session.HoldResume = true; Task resume = Call(f.View, "TogglePlaybackAsync"); PumpUntil(() => session.Resumes == 1);
            Check(!resume.IsCompleted && f.PolicyPhase == "Resuming" && session.Speeches.Count == 1,
                "Resume restarted speech or acknowledged before transport.");
            session.ResumeReady.SetResult(true); Await(resume); f.Playing(1);
            Check(session.PauseGeneration == session.ResumeGeneration && f.Backend.Launches.Count == 1, "Resume lost its existing speech generation.");
            Await(Call(f.View, "ChooseVersionAsync", true)); PumpUntil(() => f.PolicyPhase == "Paused");
            f.Preferences(true); f.Invoke("Tick"); Settle();
            Check(Phase(f.View) == "Paused" && f.Presented.Count == 1 && f.Backend.Launches.Count == 1 &&
                File.ReadAllText(f.PreferencePath).Trim() == "Concise", "Version switch or preference refresh replayed a paused reply.");
            Await(Call(f.View, "TogglePlaybackAsync")); f.Playing(1);
            Check(f.Backend.Launches.Count == 2 && f.Backend.Latest.Last.Text == "Brief reply A.", "Explicit Play did not resume the chosen paused version.");
            f.Finish(); f.Playing(2);
            Check(f.Backend.Latest.Last.Text == "Brief reply B." && f.Errors.Count == 0, "Queued reply lost the isolated saved version.");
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
            f.Seek(1, 8); f.Choose(true);
            long operation = (long)Get(Owner(f.View), "Operation");
            int checks = 0;
            Await(pane.Present(reply, token => { checks++; return Task.FromResult(true); }));
            Check(checks == 1 && ReferenceEquals(pane.Host.Content, f.View), "Retained reopening skipped validation or replaced its view.");
            Check((long)Get(Owner(f.View), "Operation") == operation && Phase(f.View) == "Paused" &&
                (bool)Get(Owner(f.View), "IsConcise") && Segment(f.View) == 0 && File.ReadAllText(f.Path) == "Concise" &&
                f.Backend.Launches.Count == 0, "Retained reopening stopped/autoplayed or lost paused version/section preferences.");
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

        foreach (string action in new[] { "hide", "version", "play", "dispose" })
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
                else if (action == "version") mutation = Call(f.View, "ChooseVersionAsync", true);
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
                Check(Phase(f.View) == (action == "version" ? "Paused" : action == "play" ? "Speaking" : action == "dispose" ? "Disposed" : "Stopped"),
                    "Replacement discarded the newer " + action + " state.");
                if (action == "version") Check(File.ReadAllText(f.Path) == "Concise", "Replacement lost the newer saved version.");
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
        internal Fixture(string choice = null, string concise = Concise, string path = null, FakeBackend backend = null,
            string detailed = Detailed, bool frame = true)
        {
            Backend = backend ?? new FakeBackend();
            Path = path ?? System.IO.Path.Combine(directory, Guid.NewGuid().ToString("N") + ".txt");
            if (choice != null) File.WriteAllText(Path, choice);
            View = Activator.CreateInstance(viewType, Members, null,
                new object[] { Backend.Proxy, Path, detailed, concise, new Action(() => Hides++), new Action<Task>(Observed.Add) }, null);
            Void(View, "SetFrameAvailable", frame, frame ? null : "test frame refusal");
        }
        internal RichTextBox Reader => Field<RichTextBox>(View, "reader");
        internal TextBlock Status => Field<TextBlock>(View, "status");
        internal TextBlock Notice => Field<TextBlock>(View, "preferenceNotice");
        internal Button Play => Field<Button>(View, "play");
        internal FakeSession Session => Backend.Latest;
        internal void Start() => Await(Call(View, "TogglePlaybackAsync"));
        internal void Choose(bool concise) => Await(Call(View, "ChooseVersionAsync", concise));
        internal void Seek(int segment, int offset) => Await(Call(View, "SeekAsync", Position(segment, offset)));
        internal void Click(ButtonBase button)
        {
            if (button is RadioButton choice) NativeRadioClick(choice);
            else button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Settle();
        }
        public void Dispose() { ((IDisposable)View).Dispose(); Settle(); }
    }

    private static AutomationPeer Peer(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element) ??
        throw new InvalidOperationException("The native WPF control did not create an automation peer.");
    private static ISelectionItemProvider Selection(RadioButton choice) =>
        (ISelectionItemProvider)Peer(choice).GetPattern(PatternInterface.SelectionItem);
    private static void NativeRadioClick(RadioButton choice) => choice.GetType().GetMethod("OnClick", Members).Invoke(choice, null);
    private static void AccessibleText(TextBlock element, string id, string description)
    {
        Check(Peer(element).GetName() == element.Text, description + " accessibility Name is not the displayed text.");
        Check(AutomationProperties.GetAutomationId(element) == id, description + " changed its stable automation ID.");
        Check(Peer(element).GetLiveSetting() == AutomationLiveSetting.Polite, description + " lost polite live-region semantics.");
    }

    private static void SelectionRequestsAndControlEscape()
    {
        var retained = new List<bool>();
        foreach (bool originalConcise in new[] { false, true })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : null))
        {
            f.Start(); FakeSession old = f.Session;
            if (File.Exists(f.Path)) File.Delete(f.Path);
            RadioButton original = Field<RadioButton>(f.View, originalConcise ? "conciseChoice" : "detailedChoice"),
                candidate = Field<RadioButton>(f.View, originalConcise ? "detailedChoice" : "conciseChoice");
            bool entered = false;
            candidate.Checked += (s, e) => { if (entered) return; entered = true; Selection(original).Select(); };
            NativeRadioClick(candidate); Settle();
            string saved = File.Exists(f.Path) ? File.ReadAllText(f.Path) : "<none>";
            bool correct = entered && (bool)Get(Owner(f.View), "IsConcise") == originalConcise &&
                (long)Get(Owner(f.View), "Version") == 1 && Phase(f.View) == "Speaking" && old.Cancels == 0 &&
                saved == (originalConcise ? "Concise" : "Detailed");
            retained.Add(correct);
            if (!correct) Console.Error.WriteLine("REPRO: native " + candidate.Content + " Checked -> actual peer " + original.Content +
                ": version=" + Get(Owner(f.View), "Version") + ", model=" + Get(Owner(f.View), "IsConcise") +
                ", phase=" + Phase(f.View) + ", cancels=" + old.Cancels + ", saved=" + saved + ".");
        }
        bool escapeCorrect = true;
        foreach (string field in new[] { "play", "conciseChoice" })
        using (var f = new Fixture())
        {
            f.Seek(1, 8); f.Start(); FakeSession old = f.Session;
            bool handled = HandleKey(f.View, Key.Escape, Field<Control>(f.View, field)); Settle();
            bool correct = handled && f.Hides == 1 && Phase(f.View) == "Stopped" && Segment(f.View) == 1 && Offset(f.View) == 8 &&
                old.Cancels == 1 && old.Disposals == 1;
            escapeCorrect &= correct;
            if (!correct) Console.Error.WriteLine("REPRO: owned " + field + " Esc handled=" + handled + ", hides=" + f.Hides +
                ", phase=" + Phase(f.View) + ", cancels=" + old.Cancels + ".");
        }
        foreach (bool correct in retained) Check(correct, "Older native Click superseded a newer matching-model peer choice/save.");
        Check(escapeCorrect, "Focused owned button/radio Esc did not stop/hide while retaining position.");
        SelectionRequestEdges();
        ControlEscapeScope();
    }

    private static void SelectionRequestEdges()
    {
        foreach (bool originalConcise in new[] { false, true })
        foreach (int thirdClick in new[] { 0, 1, 2 })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : null))
        {
            f.Start(); FakeSession old = f.Session; int observed = f.Observed.Count;
            RadioButton original = Field<RadioButton>(f.View, originalConcise ? "conciseChoice" : "detailedChoice"),
                candidate = Field<RadioButton>(f.View, originalConcise ? "detailedChoice" : "conciseChoice");
            bool entered = false;
            candidate.Checked += (s, e) =>
            {
                if (entered) return; entered = true;
                Selection(original).Select(); Selection(candidate).Select();
                if (thirdClick != 0) NativeRadioClick(thirdClick == 1 ? original : candidate);
            };
            NativeRadioClick(candidate); Settle();
            bool finalConcise = thirdClick == 1 ? originalConcise : !originalConcise;
            Check(entered && (bool)Get(Owner(f.View), "IsConcise") == finalConcise &&
                (long)Get(Owner(f.View), "Version") == (thirdClick == 1 ? 3 : 2),
                "Original OnToggle suppressed its later genuine peer Checked or overwrote a third nested native Click.");
            Check(File.ReadAllText(f.Path) == (finalConcise ? "Concise" : "Detailed") &&
                original.IsChecked == (thirdClick == 1) && candidate.IsChecked == (thirdClick != 1),
                "Two-peer/third-native sequence disagrees between model, radio and newest saved intent: originalConcise=" + originalConcise +
                ", thirdClick=" + thirdClick + ", model=" + Get(Owner(f.View), "IsConcise") + ", originalChecked=" + original.IsChecked +
                ", candidateChecked=" + candidate.IsChecked + ", saved='" + File.ReadAllText(f.Path) + "', notice='" + f.Notice.Text + "'.");
            Check(f.Observed.Count == observed + (thirdClick == 0 ? 2 : 3),
                "Older native Click double-saved after two genuine peers/third nested native Click.");
            Check(Phase(f.View) == "Paused" && old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                "Two-peer/third-native sequence duplicated retirement or started speech.");
        }
        foreach (bool originalConcise in new[] { false, true })
        foreach (bool returnToOriginal in new[] { false, true })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : null))
        {
            f.Start(); FakeSession old = f.Session; int observed = f.Observed.Count;
            RadioButton original = Field<RadioButton>(f.View, originalConcise ? "conciseChoice" : "detailedChoice"),
                candidate = Field<RadioButton>(f.View, originalConcise ? "detailedChoice" : "conciseChoice");
            bool entered = false;
            candidate.Checked += (s, e) =>
            {
                if (entered) return; entered = true;
                Selection(original).Select(); Selection(candidate).Select(); Selection(original).Select();
                if (!returnToOriginal) Selection(candidate).Select();
            };
            NativeRadioClick(candidate); Settle();
            bool finalConcise = returnToOriginal ? originalConcise : !originalConcise;
            Check(entered && (bool)Get(Owner(f.View), "IsConcise") == finalConcise &&
                (long)Get(Owner(f.View), "Version") == (returnToOriginal ? 3 : 4),
                "Native OnToggle swallowed a nested same-radio peer round trip or replayed older Click.");
            Check(File.ReadAllText(f.Path) == (finalConcise ? "Concise" : "Detailed") &&
                original.IsChecked == returnToOriginal && candidate.IsChecked == !returnToOriginal,
                "Nested peer round trip lost its newest checked state/preference.");
            Check(f.Observed.Count == observed + (returnToOriginal ? 3 : 4),
                "Own paired Checked or superseded Click duplicated selection/save work after a round trip.");
            Check(Phase(f.View) == "Paused" && old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                "Peer round trip restarted speech or duplicated worker retirement.");
        }
        foreach (bool originalConcise in new[] { false, true })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : null))
        {
            f.Start(); FakeSession old = f.Session; int observed = f.Observed.Count;
            RadioButton original = Field<RadioButton>(f.View, originalConcise ? "conciseChoice" : "detailedChoice"),
                candidate = Field<RadioButton>(f.View, originalConcise ? "detailedChoice" : "conciseChoice");
            bool entered = false;
            candidate.Checked += (s, e) => { if (entered) return; entered = true; NativeRadioClick(original); };
            NativeRadioClick(candidate); Settle();
            Check(entered && (bool)Get(Owner(f.View), "IsConcise") == originalConcise && (long)Get(Owner(f.View), "Version") == 1,
                "Older Click overwrote a newer native matching-mode Click from Checked.");
            Check(File.ReadAllText(f.Path) == (originalConcise ? "Concise" : "Detailed") && f.Observed.Count == observed + 1,
                "Nested native Click did not save exactly once or its own Checked was duplicated.");
            Check(Phase(f.View) == "Speaking" && old.Cancels == 0 && f.Backend.Launches.Count == 1,
                "Matching-mode nested native Click restarted/retired speech.");
        }
        foreach (bool originalConcise in new[] { false, true })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : null))
        {
            f.Start(); FakeSession old = f.Session; int observed = f.Observed.Count;
            RadioButton original = Field<RadioButton>(f.View, originalConcise ? "conciseChoice" : "detailedChoice"),
                candidate = Field<RadioButton>(f.View, originalConcise ? "detailedChoice" : "conciseChoice");
            candidate.Click += (s, e) => Selection(original).Select();
            NativeRadioClick(candidate); Settle();
            Check((bool)Get(Owner(f.View), "IsConcise") == originalConcise && (long)Get(Owner(f.View), "Version") == 3 &&
                File.ReadAllText(f.Path) == (originalConcise ? "Concise" : "Detailed"),
                "Newer peer request from later native Click was overwritten.");
            Check(f.Observed.Count == observed + 2 && Phase(f.View) == "Paused" && old.Cancels == 1 && old.Disposals == 1 &&
                f.Backend.Launches.Count == 1, "Later Click peer request duplicated operations or restarted speech.");
        }
        foreach (bool originalConcise in new[] { false, true })
        foreach (bool checkedCallback in new[] { false, true })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : null))
        {
            f.Start(); FakeSession old = f.Session; int observed = f.Observed.Count;
            RadioButton original = Field<RadioButton>(f.View, originalConcise ? "conciseChoice" : "detailedChoice"),
                candidate = Field<RadioButton>(f.View, originalConcise ? "detailedChoice" : "conciseChoice");
            bool entered = false;
            (checkedCallback ? candidate : original).AddHandler(checkedCallback ? ToggleButton.CheckedEvent : ToggleButton.UncheckedEvent,
                new RoutedEventHandler((s, e) => { if (entered) return; entered = true; Selection(original).Select(); }));
            Await((Task)ownerType.GetMethod("SwitchVersionAsync", Members).Invoke(Owner(f.View), new object[] { !originalConcise })); Settle();
            Check(entered && (bool)Get(Owner(f.View), "IsConcise") == originalConcise && (long)Get(Owner(f.View), "Version") == 3,
                "Model-write origin suppressed a genuine nested peer from Checked/Unchecked.");
            Check(File.ReadAllText(f.Path) == (originalConcise ? "Concise" : "Detailed") && original.IsChecked == true && candidate.IsChecked == false,
                "Nested peer from model synchronization lost its latest choice/save.");
            Check(f.Observed.Count == observed + 1 && old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                "Model synchronization or its nested peer duplicated operations/worker cleanup.");
        }
        foreach (bool originalConcise in new[] { false, true })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : "Detailed"))
        {
            f.Start(); Void(f.View, "SetFollowing", false);
            RadioButton original = Field<RadioButton>(f.View, originalConcise ? "conciseChoice" : "detailedChoice");
            using (var hook = new BringIntoViewOnce(Field<Run>(f.View, "highlighted"), () =>
            {
                using (var locked = new FileStream(f.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                { original.IsChecked = false; Selection(original).Select(); }
            }))
            {
                f.Choose(originalConcise); Settle();
                Check(hook.Entered && f.Notice.Text.Contains("Could not save") && f.Notice.Visibility == Visibility.Visible &&
                    Peer(f.Notice).GetName() == f.Notice.Text,
                    "Older same-version save retried/cleared a newer matching-mode peer's expected save failure.");
                Check((long)Get(Owner(f.View), "Version") == 1 && Phase(f.View) == "Speaking" &&
                    File.ReadAllText(f.Path) == (originalConcise ? "Concise" : "Detailed") && f.Observed.All(task => !task.IsFaulted),
                    "Matching-mode peer persistence changed playback/version or swallowed an unexpected error.");
            }
        }
        foreach (bool originalConcise in new[] { false, true })
        using (var f = new Fixture(choice: originalConcise ? "Concise" : null))
        {
            f.Start(); FakeSession old = f.Session;
            if (File.Exists(f.Path)) File.Delete(f.Path);
            RadioButton candidate = Field<RadioButton>(f.View, originalConcise ? "detailedChoice" : "conciseChoice");
            bool entered = false;
            candidate.Checked += (s, e) => { if (entered) return; entered = true; f.Dispose(); };
            NativeRadioClick(candidate); Settle();
            Check(entered && Phase(f.View) == "Disposed" && (bool)Get(Owner(f.View), "IsConcise") == originalConcise && !File.Exists(f.Path),
                "Native Click committed its pending choice after Checked synchronously disposed the view.");
            Check(old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1 && f.Observed.All(task => !task.IsFaulted),
                "Disposed pending Click duplicated cleanup, launched speech or faulted observed UI work.");
        }
        using (var f = new Fixture())
        {
            Field<RadioButton>(f.View, "conciseChoice").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Settle();
            Check(!(bool)Get(Owner(f.View), "IsConcise") && !File.Exists(f.Path) && f.Observed.Count == 0,
                "Bare synthetic radio Click bypassed actual native OnClick request tagging.");
        }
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
        bool statusMatches, selectionApplied;
        using (var f = new Fixture())
        {
            string actualName = Peer(f.Status).GetName();
            statusMatches = actualName == f.Status.Text;
            if (!statusMatches) Console.Error.WriteLine("REPRO: status peer Name='" + actualName + "'; displayed='" + f.Status.Text + "'.");
        }
        using (var f = new Fixture())
        {
            RadioButton choice = Field<RadioButton>(f.View, "conciseChoice");
            Selection(choice).Select(); Settle();
            selectionApplied = choice.IsChecked == true && (bool)Get(Owner(f.View), "IsConcise") &&
                File.Exists(f.Path) && File.ReadAllText(f.Path) == "Concise";
            if (!selectionApplied) Console.Error.WriteLine("REPRO: WPF SelectionItem.Select checked=" + choice.IsChecked +
                ", modelConcise=" + Get(Owner(f.View), "IsConcise") + ", preferenceSaved=" + File.Exists(f.Path) + ".");
        }
        Check(statusMatches, "Status AutomationPeer.GetName hides the actual displayed phase/section.");
        Check(selectionApplied, "WPF SelectionItemProvider.Select did not apply/save the chosen reply version.");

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
        using (var f = new Fixture(choice: "invalid preference"))
        {
            Check(f.Notice.Visibility == Visibility.Visible && f.Notice.Text.Contains("Could not load"), "Load warning fixture is not visible.");
            AccessibleText(f.Notice, "NativeReaderPreferenceNotice", "Load warning");
            f.Choose(true);
            Check(f.Notice.Visibility == Visibility.Collapsed && Peer(f.Notice).GetName() == "",
                "Cleared load warning retains stale accessible text: text='" + f.Notice.Text + "', peer='" + Peer(f.Notice).GetName() +
                "', nameProperty='" + AutomationProperties.GetName(f.Notice) + "', visibility=" + f.Notice.Visibility + ".");
        }
        using (var f = new Fixture(path: directory))
        {
            f.Choose(true);
            Check(f.Notice.Visibility == Visibility.Visible && f.Notice.Text.Contains("Could not save"), "Save warning fixture is not visible.");
            AccessibleText(f.Notice, "NativeReaderPreferenceNotice", "Save warning");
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
        using (var f = new Fixture())
        {
            RadioButton concise = Field<RadioButton>(f.View, "conciseChoice"), detailed = Field<RadioButton>(f.View, "detailedChoice");
            Check(Peer(concise).GetAutomationControlType() == AutomationControlType.RadioButton, "Version choice no longer exposes the native radio automation role.");
            int observed = f.Observed.Count;
            Selection(concise).Select(); Settle();
            Check((bool)Get(Owner(f.View), "IsConcise") && File.ReadAllText(f.Path) == "Concise" && Phase(f.View) == "Paused",
                "Accessibility selection did not apply/save Concise while paused.");
            Check(f.Observed.Count == observed + 1 && f.Backend.Launches.Count == 0, "Accessibility selection duplicated operations or started speech.");
            observed = f.Observed.Count;
            NativeRadioClick(detailed); Settle();
            Check(!(bool)Get(Owner(f.View), "IsConcise") && File.ReadAllText(f.Path) == "Detailed", "Native radio OnClick did not apply/save Detailed.");
            Check(f.Observed.Count == observed + 1 && (long)Get(Owner(f.View), "Version") == 3, "Checked/Click double-invoked a native version change.");
            Selection(concise).Select(); Settle();
            Check((bool)Get(Owner(f.View), "IsConcise") && (long)Get(Owner(f.View), "Version") == 4 && f.Backend.Launches.Count == 0,
                "Later accessibility selection was suppressed or automatically spoken after Click.");
        }
        using (var f = new Fixture())
        {
            f.Start(); FakeSession old = f.Session;
            Selection(Field<RadioButton>(f.View, "conciseChoice")).Select(); Settle();
            Check(Phase(f.View) == "Paused" && Segment(f.View) == 1 && Offset(f.View) == 2 && File.ReadAllText(f.Path) == "Concise",
                "Accessibility selection while speaking did not save/pause/map the current section.");
            Check(old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                "Accessibility selection while speaking restarted speech or failed exact worker retirement.");
        }
        using (var f = new Fixture(choice: "Concise", concise: null))
        {
            RadioButton detailed = Field<RadioButton>(f.View, "detailedChoice"); int observed = f.Observed.Count;
            Reject(() => Selection(Field<RadioButton>(f.View, "conciseChoice")).Select(), typeof(ElementNotEnabledException),
                "Unavailable Concise accessibility selection");
            Check(detailed.IsChecked == true && File.ReadAllText(f.Path) == "Concise", "Missing-Concise fallback fixture changed saved intent.");
            NativeRadioClick(detailed); Settle();
            Check(File.ReadAllText(f.Path) == "Detailed" && f.Notice.Visibility == Visibility.Collapsed,
                "Already-selected Detailed native Click did not explicitly save fallback choice: saved=" + File.ReadAllText(f.Path) +
                ", notice=" + f.Notice.Text + ", observed=" + f.Observed.Count + ", faults=" +
                string.Join(";", f.Observed.Where(t => t.IsFaulted).Select(t => t.Exception.ToString())) + ".");
            Check(f.Observed.Count == observed + 1 && f.Backend.Launches.Count == 0, "Already-selected fallback Click was duplicated or spoken.");
        }
    }

    private static void ReentrantVersionSelection()
    {
        foreach (bool click in new[] { false, true })
        using (var f = new Fixture())
        {
            f.Start(); FakeSession old = f.Session;
            RadioButton choice = Field<RadioButton>(f.View, "conciseChoice");
            Action<long, int> lateProgress = old.Progress; Action<long> lateCompletion = old.Completed;
            long generation = old.Last.Generation; bool appliedDuring = false;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () =>
            {
                if (click) NativeRadioClick(choice); else Selection(choice).Select();
                appliedDuring = (bool)Get(Owner(f.View), "IsConcise") && Phase(f.View) == "Paused" &&
                    File.Exists(f.Path) && File.ReadAllText(f.Path) == "Concise";
            }))
            {
                old.ProgressAt(6); Settle();
                Check(hook.Entered, "Version selection did not exercise the actual highlighted Run bring-into-view callback.");
                Check(appliedDuring, "Reentrant " + (click ? "native OnClick" : "WPF SelectionItem.Select") +
                    " was dropped/deferred: checked=" + choice.IsChecked + ", modelConcise=" + Get(Owner(f.View), "IsConcise") +
                    ", phase=" + Phase(f.View) + ", cancels=" + old.Cancels + ".");
                Check(choice.IsChecked == true && (long)Get(Owner(f.View), "Version") == 2,
                    "Reentrant version selection duplicated the change or left the radio out of sync.");
                Check(Segment(f.View) == 1 && Offset(f.View) == 2 && Peer(f.Status).GetName().Contains("Paused — Concise"),
                    "Reentrant selection lost the section mapping or accessible paused state.");
                Check(old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                    "Reentrant version selection did not retire exactly the old worker without autoplay.");
                lateProgress(generation, 11); lateCompletion(generation); Settle();
                Check(Phase(f.View) == "Paused" && Segment(f.View) == 1 && Offset(f.View) == 2 && f.Backend.Launches.Count == 1,
                    "Retired progress/completion revived playback after reentrant accessible selection.");
                Check(f.Observed.All(task => !task.IsFaulted), "Reentrant version selection produced an unexpected observed failure.");
            }
        }

        foreach (bool outerClick in new[] { false, true })
        foreach (bool innerClick in new[] { false, true })
        using (var f = new Fixture())
        {
            f.Start(); FakeSession old = f.Session;
            RadioButton concise = Field<RadioButton>(f.View, "conciseChoice"), detailed = Field<RadioButton>(f.View, "detailedChoice");
            Run brief = Field<FlowDocument>(f.View, "conciseDocument").Blocks.Cast<Paragraph>().Last().Inlines.OfType<Run>().Single(r => r.Text == "Brief");
            using (var inner = new BringIntoViewOnce(brief, () =>
            { if (innerClick) NativeRadioClick(detailed); else Selection(detailed).Select(); }))
            using (var outer = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () =>
            { if (outerClick) NativeRadioClick(concise); else Selection(concise).Select(); }))
            {
                old.ProgressAt(6); Settle();
                Check(outer.Entered && inner.Entered, "Nested actual peer/OnClick choice did not reenter both versions' Follow callbacks.");
                Check(!(bool)Get(Owner(f.View), "IsConcise") && detailed.IsChecked == true && concise.IsChecked == false &&
                    (long)Get(Owner(f.View), "Version") == 3, "Nested genuine choice was dropped or Checked/Click double-invoked it.");
                Check(File.ReadAllText(f.Path) == "Detailed", "Older reentrant choice overwrote the newer accessible preference.");
                Check(Phase(f.View) == "Paused" && Segment(f.View) == 0 && Offset(f.View) == 0 &&
                    old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                    "Nested accessible choice lost paused position/lifetime or restarted speech.");
            }
        }

        foreach (bool innerClick in new[] { false, true })
        using (var f = new Fixture())
        {
            f.Start(); FakeSession old = f.Session;
            RadioButton concise = Field<RadioButton>(f.View, "conciseChoice"), detailed = Field<RadioButton>(f.View, "detailedChoice");
            Run brief = Field<FlowDocument>(f.View, "conciseDocument").Blocks.Cast<Paragraph>().Last().Inlines.OfType<Run>().Single(r => r.Text == "Brief");
            using (var latest = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () => Selection(concise).Select()))
            using (var inner = new BringIntoViewOnce(brief, () =>
            { if (innerClick) NativeRadioClick(detailed); else Selection(detailed).Select(); }))
            using (var outer = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () => NativeRadioClick(concise)))
            {
                old.ProgressAt(6); Settle();
                Check(outer.Entered && inner.Entered && latest.Entered,
                    "Same-radio peer selection did not reenter the outer native Click's presentation.");
                Check((bool)Get(Owner(f.View), "IsConcise") && concise.IsChecked == true && detailed.IsChecked == false &&
                    (long)Get(Owner(f.View), "Version") == 4, "Outer native Click suppression swallowed the latest same-radio peer choice.");
                Check(File.ReadAllText(f.Path) == "Concise", "Older nested native Click/peer choice overwrote the latest preference.");
                Check(Phase(f.View) == "Paused" && Segment(f.View) == 1 && Offset(f.View) == 2 &&
                    old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                    "Same-radio reentrant selection restarted speech or lost exact cleanup/section mapping.");
            }
        }

        foreach (string action in new[] { "close", "stop", "dispose" })
        using (var f = new Fixture())
        {
            f.Start(); FakeSession old = f.Session; Task mutation = Task.CompletedTask;
            Run brief = Field<FlowDocument>(f.View, "conciseDocument").Blocks.Cast<Paragraph>().Last().Inlines.OfType<Run>().Single(r => r.Text == "Brief");
            using (var inner = new BringIntoViewOnce(brief, () => mutation = Mutate(f, action)))
            using (var outer = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () =>
                Selection(Field<RadioButton>(f.View, "conciseChoice")).Select()))
            {
                old.ProgressAt(6); Settle(); Await(mutation);
                Check(outer.Entered && inner.Entered && (bool)Get(Owner(f.View), "IsConcise"),
                    "Accessible choice did not reach nested " + action + " presentation.");
                Check(Phase(f.View) == (action == "dispose" ? "Disposed" : "Stopped"),
                    "Accessible choice overwrote nested " + action + " lifetime.");
                Check(action == "dispose" ? !File.Exists(f.Path) : File.ReadAllText(f.Path) == "Concise",
                    "Accessible choice lost valid stopped intent or wrote preferences after disposal.");
                Check(old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1,
                    "Nested accessible lifetime action duplicated cleanup or launched speech.");
            }
        }

        using (var f = new Fixture(choice: "Concise", concise: null))
        {
            f.Start(); FakeSession old = f.Session; RadioButton detailed = Field<RadioButton>(f.View, "detailedChoice");
            int clicks = 0; detailed.Click += (s, e) => clicks++;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () => NativeRadioClick(detailed)))
            {
                old.ProgressAt(6); Settle();
                Check(hook.Entered && clicks == 1 && File.ReadAllText(f.Path) == "Detailed" && f.Notice.Visibility == Visibility.Collapsed,
                    "Already-selected Detailed native Click during Follow did not explicitly save fallback intent exactly once.");
                Check((long)Get(Owner(f.View), "Version") == 1 && Phase(f.View) == "Speaking" && old.Cancels == 0 &&
                    f.Backend.Launches.Count == 1, "Already-selected fallback Click changed version or restarted/retired current speech.");
            }
        }
        using (var f = new Fixture(path: directory))
        {
            f.Start();
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () =>
                Selection(Field<RadioButton>(f.View, "conciseChoice")).Select()))
            {
                f.Session.ProgressAt(6); Settle();
                Check(hook.Entered && (bool)Get(Owner(f.View), "IsConcise") && Phase(f.View) == "Paused",
                    "Expected preference failure dropped the reentrant accessible choice.");
                Check(f.Notice.Visibility == Visibility.Visible && f.Notice.Text.Contains("Could not save") && Peer(f.Notice).GetName() == f.Notice.Text,
                    "Reentrant selection's expected save failure is not visibly/accessibly reported.");
                Check(f.Observed.All(task => !task.IsFaulted) && f.Backend.Launches.Count == 1,
                    "Expected reentrant save failure faulted UI work or restarted speech.");
            }
        }
        using (var f = new Fixture())
        {
            f.Start(); RadioButton choice = Field<RadioButton>(f.View, "conciseChoice");
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () =>
            {
                Reject(() => Selection(choice).Select(), typeof(ElementNotEnabledException), "Shutdown refresh accessible version selection");
                NativeRadioClick(choice); choice.RaiseEvent(new RoutedEventArgs(ToggleButton.CheckedEvent));
            }))
            {
                f.Dispose();
                Check(hook.Entered && Phase(f.View) == "Disposed" && !(bool)Get(Owner(f.View), "IsConcise"),
                    "Shutdown Follow submitted a choice to the already-retired controller.");
                Check(!File.Exists(f.Path) && f.Backend.Launches.Count == 1,
                    "Shutdown choice wrote preferences or launched speech.");
                Check(f.Observed.All(task => !task.IsFaulted), "Shutdown refresh choice produced an unexpected task failure.");
            }
        }
        using (var f = new Fixture())
        {
            Check(f.Observed.Count == 0 && !File.Exists(f.Path), "Initial model-to-radio synchronization emitted an explicit choice/save.");
            foreach (bool concise in new[] { true, false })
            {
                Await((Task)ownerType.GetMethod("SwitchVersionAsync", Members).Invoke(Owner(f.View), new object[] { concise }));
                Check(Field<RadioButton>(f.View, concise ? "conciseChoice" : "detailedChoice").IsChecked == true &&
                    f.Observed.Count == 0 && !File.Exists(f.Path), "Model-driven Checked synchronization emitted a user operation/preference write.");
            }
            RadioButton choice = Field<RadioButton>(f.View, "conciseChoice"); f.Dispose(); int observed = f.Observed.Count;
            NativeRadioClick(choice); choice.RaiseEvent(new RoutedEventArgs(ToggleButton.CheckedEvent)); Settle();
            Check(Phase(f.View) == "Disposed" && !(bool)Get(Owner(f.View), "IsConcise") && !File.Exists(f.Path) && f.Observed.Count == observed,
                "Late native Click/Checked after disposal submitted work or wrote preferences.");
            Reject(() => Selection(choice).Select(), typeof(ElementNotEnabledException), "Disposed accessible version selection");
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
            case "version": return Call(f.View, "ChooseVersionAsync", true);
            case "seek": return Call(f.View, "SeekAsync", Position(segment, offset));
            default: throw new ArgumentOutOfRangeException(nameof(action));
        }
    }

    private static void ReentrantNotifications()
    {
        // Exact independent repro: the progress highlight synchronously closes the view while completion
        // for that same prompt is already in the mailbox. No fake Changed notification or delayed close.
        foreach (string action in new[] { "close", "stop", "dispose", "version", "seek" })
        using (var f = new Fixture())
        {
            f.Start(); Task mutation = Task.CompletedTask; string during = null;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "beta"), () =>
            { mutation = Mutate(f, action); during = Phase(f.View); }))
            {
                f.Session.ProgressAt(6); f.Session.Finish(); Settle(); Await(mutation); Settle();
                Check(hook.Entered, "Progress/completion did not synchronously raise the highlighted Run bring-into-view event.");
                string expected = action == "dispose" ? "Disposed" : action == "version" ? "Paused" : action == "seek" ? "Speaking" : "Stopped";
                Check(Phase(f.View) == expected, "Reentrant " + action + " during highlight/completion was overwritten: during=" + during +
                    ", after=" + Phase(f.View) + ", launches=" + f.Backend.Launches.Count + ".");
                Check(f.Backend.Launches.Count == (action == "seek" ? 2 : 1), "Retired completion launched speech after reentrant " + action + ".");
                Check(action == "version" ? (bool)Get(Owner(f.View), "IsConcise") && Segment(f.View) == 1 && Offset(f.View) == 2 :
                    action == "seek" ? Segment(f.View) == 1 && Offset(f.View) == 8 : Segment(f.View) == 0 && Offset(f.View) == 6,
                    "Retired completion changed the selected section/word after reentrant " + action + ".");
                Check(f.Backend.Launches[0].Session.Cancels == 1 && f.Backend.Launches[0].Session.Disposals == 1,
                    "Reentrant " + action + " did not retire exactly the old speech session.");
            }
        }

        foreach (string action in new[] { "close", "stop", "dispose", "version", "seek" })
        using (var f = new Fixture())
        {
            f.Start(); Task mutation = Task.CompletedTask;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 1, "First"), () => mutation = Mutate(f, action, 0, 11)))
            {
                Task seek = Call(f.View, "SeekAsync", Position(1, 8)); Await(seek); Await(mutation); Settle();
                Check(hook.Entered, "Automatic seek restart did not exercise synchronous presentation reentry.");
                string expected = action == "dispose" ? "Disposed" : action == "version" ? "Paused" : "Stopped";
                Check(Phase(f.View) == expected && f.Backend.Launches.Count == 1, "Old Seek restarted speech after reentrant " + action + ".");
                Check(action == "version" ? Segment(f.View) == 0 && (bool)Get(Owner(f.View), "IsConcise") :
                    action == "seek" ? Segment(f.View) == 0 && Offset(f.View) == 11 : Segment(f.View) == 1 && Offset(f.View) == 8,
                    "Old Seek overwrote newer reentrant selection for " + action + ".");
            }
        }

        foreach (bool resume in new[] { false, true })
        foreach (string action in new[] { "close", "stop", "dispose", "version", "seek" })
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
                string expected = action == "dispose" ? "Disposed" : action == "version" || action == "seek" && !resume ? "Paused" : "Stopped";
                Check(Phase(f.View) == expected && f.Backend.Launches.Count == 1, "Pending state command overwrote the reentrant " + action + " transition.");
            }
        }

        foreach (string action in new[] { "close", "stop", "dispose", "version", "seek" })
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
                Check(Phase(f.View) == (action == "dispose" ? "Disposed" : action == "version" ? "Paused" : action == "seek" ? "Speaking" : "Stopped"),
                    "Accepted start overwrote reentrant " + action + ".");
            }
        }

        // BackgroundWork is also synchronous. Retiring completion must fence its continuation after observers.
        foreach (string action in new[] { "close", "stop", "dispose", "version", "seek" })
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
                Check(Phase(f.View) == (action == "dispose" ? "Disposed" : action == "version" ? "Paused" : action == "seek" ? "Speaking" : "Stopped"),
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

        foreach (string action in new[] { "close", "stop", "dispose", "version", "seek" })
        using (var f = new Fixture())
        {
            Task mutation = Task.CompletedTask;
            using (var hook = new BringIntoViewOnce(DisplayWord(f, 0, "Alpha"), () => mutation = Mutate(f, action)))
            {
                Await(Call(f.View, "TogglePlaybackAsync")); Await(mutation); Settle();
                Check(hook.Entered && f.Backend.Launches.Count == 0, "Starting notification launched a worker after reentrant " + action + ".");
                Check(Phase(f.View) == (action == "dispose" ? "Disposed" : action == "version" ? "Paused" : "Stopped"),
                    "Starting notification overwrote reentrant " + action + ".");
                if (action == "close" || action == "stop")
                {
                    f.Start();
                    Check(Phase(f.View) == "Speaking" && f.Backend.Launches.Count == 1, "Lifetime fencing suppressed later deliberate Play.");
                }
            }
        }

        // View methods also resume after controller Notify/Follow. Preserve the newer version preference
        // and closed/disposed presentation rather than saving or navigating an older action afterwards.
        using (var f = new Fixture())
        {
            f.Start(); Task nested = Task.CompletedTask;
            Run conciseWord = Field<FlowDocument>(f.View, "conciseDocument").Blocks.Cast<Paragraph>().Last().Inlines.OfType<Run>().Single(r => r.Text == "Brief");
            using (var hook = new BringIntoViewOnce(conciseWord, () => nested = Call(f.View, "ChooseVersionAsync", false)))
            {
                Await(Call(f.View, "ChooseVersionAsync", true)); Await(nested); Settle();
                Check(hook.Entered && !(bool)Get(Owner(f.View), "IsConcise") && Phase(f.View) == "Paused", "Nested explicit version choice was not retained.");
                Check(File.ReadAllText(f.Path) == "Detailed", "Outer version continuation overwrote the newer explicit saved choice.");
            }
        }
        using (var f = new Fixture())
        {
            f.Start();
            Run conciseWord = Field<FlowDocument>(f.View, "conciseDocument").Blocks.Cast<Paragraph>().Last().Inlines.OfType<Run>().Single(r => r.Text == "Brief");
            using (var hook = new BringIntoViewOnce(conciseWord, () => ((IDisposable)f.View).Dispose()))
            {
                Await(Call(f.View, "ChooseVersionAsync", true)); Settle();
                Check(hook.Entered && Phase(f.View) == "Disposed", "Version presentation did not exercise synchronous disposal.");
                Check(!File.Exists(f.Path), "Disposed version continuation wrote preferences after shutdown.");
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
        var path = previewType.GetMethod("PreferencePath", Static);
        string isolated = Path.Combine(directory, "override.txt");
        string normal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ChatVoice", "reader-version.txt");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Exp" }, "1", isolated }) == isolated, "Gated preference override was ignored.");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Main" }, "1", isolated }) == normal, "Main instance honored a preview override.");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Exp" }, "0", isolated }) == normal, "Disabled gate honored a preview override.");
        Check((string)path.Invoke(null, new object[] { new[] { "/RootSuffix", "Exp" }, "1", " " }) == normal, "Empty override changed shared preference location.");
        string preparedDetailed = (string)previewType.GetField("DetailedFixture", Static).GetRawConstantValue();
        string preparedConcise = (string)previewType.GetField("ConciseFixture", Static).GetRawConstantValue();
        using (var f = new Fixture(detailed: preparedDetailed, concise: preparedConcise))
        {
            Check(f.Reader.Document.Blocks.Count >= 5, "Prepared fixture is too short for bounded native acceptance.");
            Check(new TextRange(f.Reader.Document.ContentStart, f.Reader.Document.ContentEnd).Text.Contains("prepared fixture"), "Detailed fixture lost its explicit prepared label.");
            f.Choose(true);
            Check(new TextRange(f.Reader.Document.ContentStart, f.Reader.Document.ContentEnd).Text.Contains("Prepared fixture"), "Concise fixture is not explicitly labelled.");
            Check(f.Backend.Launches.Count == 0, "Fixture/version initialization started speech.");
        }
    }

    private static void Preferences()
    {
        using (var f = new Fixture())
        {
            Check(Phase(f.View) == "Stopped" && !File.Exists(f.Path), "Missing preference was saved or started playback.");
            Check(!((bool)Get(Owner(f.View), "IsConcise")) && f.Backend.Launches.Count == 0, "Default initialization did not stay Detailed/silent.");
            f.Choose(true);
            Check(File.ReadAllText(f.Path) == "Concise", "Explicit choice was not saved immediately.");
            Check(Phase(f.View) == "Paused", "Version selection did not stay paused.");
            f.Choose(false);
            Check(File.ReadAllText(f.Path) == "Detailed", "Detailed choice did not save immediately.");
        }
        using (var f = new Fixture(choice: "Concise"))
        {
            Check((bool)Get(Owner(f.View), "IsConcise"), "Saved Concise was not loaded before playback.");
            Check(f.Backend.Launches.Count == 0 && Phase(f.View) == "Stopped", "Loaded choice launched audio.");
            Check(Field<RadioButton>(f.View, "conciseChoice").IsChecked == true, "Loaded choice UI is inconsistent.");
        }
        using (var f = new Fixture(choice: "Concise", concise: null))
        {
            Check(!(bool)Get(Owner(f.View), "IsConcise"), "Missing Concise did not display Detailed.");
            Check(File.ReadAllText(f.Path) == "Concise", "Missing version overwrote the saved choice.");
            Check(f.Notice.Text.Contains("unchanged") && f.Notice.Visibility == Visibility.Visible, "Missing version notice was not visible.");
            Check(!Field<RadioButton>(f.View, "conciseChoice").IsEnabled, "Missing variant control remained enabled.");
            f.Click(Field<RadioButton>(f.View, "detailedChoice"));
            Check(File.ReadAllText(f.Path) == "Detailed", "Explicit already-checked Detailed did not replace unavailable saved choice: saved='" +
                File.ReadAllText(f.Path) + "', notice='" + f.Notice.Text + "', observed=" + f.Observed.Count + ", faults=" +
                string.Join(";", f.Observed.Where(task => task.IsFaulted).Select(task => task.Exception.ToString())) + ".");
            Check(f.Notice.Visibility == Visibility.Collapsed, "Successful explicit choice retained obsolete warning.");
        }
        using (var f = new Fixture(choice: "invalid preference"))
        {
            Check(f.Notice.Text.Contains("Could not load") && f.Notice.Visibility == Visibility.Visible, "Invalid preference was silently reset.");
            Check(File.ReadAllText(f.Path) == "invalid preference" && !(bool)Get(Owner(f.View), "IsConcise"), "Invalid preference was overwritten or selected Concise.");
        }
        string locked = Path.Combine(directory, "locked.txt");
        File.WriteAllText(locked, "Concise");
        using (File.Open(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        using (var f = new Fixture(path: locked))
            Check(f.Notice.Text.Contains("Could not load"), "Load IO failure was hidden.");
        using (var f = new Fixture(path: directory))
        {
            Check(f.Notice.Text.Contains("Could not load"), "Access-denied/directory preference load was hidden.");
            f.Choose(true);
            Check(f.Notice.Text.Contains("Could not save") && f.Notice.Visibility == Visibility.Visible, "Save failure was hidden.");
            Check((bool)Get(Owner(f.View), "IsConcise") && Phase(f.View) == "Paused", "Save failure discarded current explicit choice or started speech.");
        }
    }

    private static Rect BoundsIn(FrameworkElement root, FrameworkElement element) =>
        element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));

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
        Rect concise = BoundsIn(view, Named<RadioButton>(view, "NativeReaderConcise"));
        Rect detailed = BoundsIn(view, Named<RadioButton>(view, "NativeReaderDetailed"));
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
        Check(concise.Bottom <= reader.Top && detailed.Left > concise.Left && concise.Left < 40, "Version strip is not top-left above the text.");
        Check(follow.Right > 460 && follow.Bottom <= concise.Top + 1, "Follow is not in the header's right corner.");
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

    private static void VersionSwitchAndErrors()
    {
        using (var f = new Fixture())
        {
            f.Seek(1, 8); f.Start();
            FakeSession old = f.Session; Action<long, int> late = old.Progress;
            f.Choose(true);
            Check(Phase(f.View) == "Paused" && Segment(f.View) == 0 && Offset(f.View) == 0, "Reordered version switch did not pause/map section identity.");
            Check(old.Cancels == 1 && old.Disposals == 1 && f.Backend.Launches.Count == 1, "Switch retained old prompt or auto-started Concise.");
            Check(f.Reader.Document == Field<FlowDocument>(f.View, "conciseDocument") && AutomationProperties.GetName(f.Play) == "Resume", "Switched document/control state is inconsistent.");
            late(old.Last.Generation, 12); Settle();
            Check(Offset(f.View) == 0 && Phase(f.View) == "Paused", "Stale progress revived switched version.");
            f.Choose(false);
            Check(Segment(f.View) == 1 && Phase(f.View) == "Paused", "Return version mapping used ordinal instead of identity.");
        }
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
            Check(((TextBlock)Field<RadioButton>(view, "conciseChoice").Content).Foreground == Brushes.DarkBlue,
                "Radio label did not inherit the owning theme text brush: " + ((TextBlock)Field<RadioButton>(view, "conciseChoice").Content).Foreground);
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
            Check(!HandleKey(view, Key.Escape, Field<RadioButton>(view, "conciseChoice"), handled: true), "Handled radio Esc was invoked again.");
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
                    Path.Combine(directory, "shutdown.txt"), Detailed, Concise, new Action(() => { }), new Action<Task>(t => { }) }, null);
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
