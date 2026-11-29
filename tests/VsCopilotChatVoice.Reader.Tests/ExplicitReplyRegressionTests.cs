#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ReadAlongTrial;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.History;
using VsCopilotChatVoice.Speech;

internal static class ExplicitReplyRegressionTests
{
    private static int assertions;
    private static void Check(bool value, string message)
    { assertions++; if (!value) throw new InvalidOperationException(message); }
    private static void Reject(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { assertions++; return; }
        throw new InvalidOperationException("Malformed explicit reply was accepted.");
    }
    private static ExplicitReplyRequest Request() => new ExplicitReplyRequest
    {
        ClientPid = Process.GetCurrentProcess().Id, InstanceId = Guid.NewGuid(), SessionId = Guid.NewGuid(),
        ClientId = "explicit-reply-test", Epoch = Guid.NewGuid(), ReplyId = "reply-one", Completed = true,
        Detailed = new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = "Synthetic detailed reply." } },
        Concise = new[] { new ReplyBlock { Id = "body", Kind = "paragraph", Text = "Synthetic concise reply." } }
    };
    private static BridgeTarget Target(ExplicitReplyRequest request) => new BridgeTarget
    { SessionId = request.SessionId, ClientId = request.ClientId, Epoch = request.Epoch, Status = "Observed", Trusted = true, Responding = false };
    private static string Json<T>(T value) => Encoding.UTF8.GetString(BridgeProtocol.Serialize(value));

    private static void Contracts()
    {
        ExplicitReplyRequest request = Request();
        string json = Json(request);
        ExplicitReplyRequest copy = ExplicitReplyProtocol.ParseRequest(json);
        Check(copy.InstanceId == request.InstanceId && copy.Epoch == request.Epoch && copy.RequestId == request.RequestId &&
            copy.Detailed[0].Text == request.Detailed[0].Text && copy.Concise![0].Id == "body", "Request roundtrip changed identity/content.");
        foreach (string invalid in new[] { "", "{}", "[]", json + "{}", json.Replace("\"version\":1", "\"version\":2"),
            json.Replace("\"version\":1", "\"version\":1,\"version\":1"), json.Replace("\"version\":1", "\"extra\":true,\"version\":1"),
            json.Replace("\"completed\":true,", ""), new string('x', BridgeProtocol.MaxBytes + 1) })
            Reject(() => ExplicitReplyProtocol.ParseRequest(invalid));
        var response = new ExplicitReplyResponse { InstanceId = request.InstanceId, RequestId = request.RequestId, Code = "Added" };
        Check(ExplicitReplyProtocol.ParseResponse(Json(response)).RequestId == request.RequestId, "Response correlation was lost.");
        response.Code = "Ok"; Reject(() => ExplicitReplyProtocol.ParseResponse(Json(response)));
        using var inbox = new ExplicitReplyInbox(request.InstanceId);
        BridgeTarget target = Target(request);
        Check(inbox.Receive(request, new[] { target }) == "Added", "Valid supplied reply refused.");
        request.Detailed[0].Text = "Changed after admission.";
        Check(inbox.Latest(new[] { target })!.Detailed[0].Text == "Synthetic detailed reply.", "Inbox retained mutable caller blocks.");
        request.Detailed[0].Text = "Synthetic detailed reply.";
        Check(inbox.Receive(request, new[] { target }) == "Duplicate", "Stable reply ID was not deduplicated.");
        request.Concise![0].Text = "Conflicting concise.";
        Check(inbox.Receive(request, new[] { target }) == "ConflictingReplyId", "Conflicting reply ID changed accepted content.");
        request.ReplyId = "incomplete"; request.Completed = false;
        Check(inbox.Receive(request, new[] { target }) == "InvalidReply", "Partial reply was admitted.");
        request.Completed = true; request.InstanceId = Guid.NewGuid();
        Check(inbox.Receive(request, new[] { target }) == "WrongInstance", "Another instance's reply was admitted.");
        request.InstanceId = copy.InstanceId;
        foreach (Action<BridgeTarget> mutate in new Action<BridgeTarget>[] { t => t.Epoch = Guid.NewGuid(), t => t.Trusted = null,
            t => t.Trusted = false, t => t.Responding = true, t => t.Responding = null, t => t.Status = "Invalidated",
            t => t.ReadOnly = true, t => t.Transcript = true, t => t.ClientId = "another-client" })
        {
            target = Target(request); mutate(target);
            Check(inbox.Receive(request, new[] { target }) == "TargetUnavailable", "Unverified or stale target admitted delivery.");
        }
        target = Target(request);
        Check(inbox.Receive(request, new[] { target, target }) == "TargetUnavailable", "Ambiguous exact target admitted delivery.");
        Check(inbox.Latest(new[] { target, target }) == null, "Single native pane guessed among multiple targets.");
        Check(inbox.Receive(request, new[] { target }) == "Added", "New current-epoch reply could not be retained after retirement.");
        Check(inbox.Latest(Array.Empty<BridgeTarget>()) == null, "Missing origin retained readable content.");
        Check(inbox.Latest(new[] { target }) == null, "Retired origin replayed old content.");
        using var bounded = new ExplicitReplyInbox(request.InstanceId);
        CapturedReply? firstBounded = null;
        for (int i = 0; i < CapturedReplyCatalog.MaxReplies; i++)
        {
            request.ReplyId = "bounded-" + i;
            Check(bounded.Receive(request, new[] { target }) == "Added", "Bounded history refused early.");
            if (i == 0) firstBounded = bounded.Latest(new[] { target });
        }
        request.ReplyId = "overflow";
        Check(bounded.Receive(request, new[] { target }) == "CapacityExceeded", "History evicted data or exceeded its cap.");
        Check(bounded.IsRetained(new[] { target }, target.SessionId, target.ClientId, target.Epoch, firstBounded!),
            "Capacity refusal evicted a queued older reply.");
    }

    private static void RetainedReplies()
    {
        ExplicitReplyRequest request = Request();
        BridgeTarget target = Target(request);
        BridgeTarget[] targets = { target };
        using var inbox = new ExplicitReplyInbox(request.InstanceId);
        Check(inbox.Receive(request, targets) == "Added", "First retained reply refused.");
        CapturedReply first = inbox.Latest(targets)!;
        request.ReplyId = "reply-two";
        Check(inbox.Receive(request, targets) == "Added", "Second retained reply refused.");
        CapturedReply latest = inbox.Latest(targets)!;
        bool Retained(CapturedReply reply) => inbox.IsRetained(targets, target.SessionId, target.ClientId, target.Epoch, reply);
        Check(!ReferenceEquals(first, latest) && Retained(first) && Retained(latest), "Older retained reply was required to be latest.");
        Check(ReferenceEquals(inbox.Latest(targets), latest), "Retained membership changed latest selection.");
        Check(inbox.Receive(request, targets) == "Duplicate" && ReferenceEquals(inbox.Latest(targets), latest),
            "Duplicate admission replaced the exact retained reference.");
        Check(!inbox.IsRetained(targets, Guid.NewGuid(), target.ClientId, target.Epoch, first), "Wrong session retained a reply.");
        Check(!inbox.IsRetained(targets, target.SessionId, "wrong-client", target.Epoch, first), "Wrong client retained a reply.");
        Check(!inbox.IsRetained(targets, target.SessionId, target.ClientId, Guid.NewGuid(), first), "Wrong epoch retained a reply.");
        bool OriginCurrent(CapturedReply reply) => inbox.IsOriginCurrent(targets, target.SessionId, target.ClientId, target.Epoch, reply);
        Check(OriginCurrent(first), "Current idle origin failed active-lifetime validation.");
        Check(!inbox.IsOriginCurrent(targets, target.SessionId, target.ClientId, Guid.NewGuid(), first),
            "Active-lifetime validation accepted a wrong epoch while idle.");
        using (var foreign = new ExplicitReplyInbox(request.InstanceId))
        {
            request.ReplyId = first.ReplyId;
            Check(foreign.Receive(request, targets) == "Added", "Equivalent foreign fixture refused.");
            Check(!Retained(foreign.Latest(targets)!), "Equal content/ID from another catalog passed exact-reference membership.");
        }
        target.Responding = true;
        Check(!Retained(first), "Busy origin allowed a queued reply to start.");
        Check(OriginCurrent(first), "A subsequent Copilot response retired active FinishCurrent playback.");
        Check(!inbox.IsOriginCurrent(targets, target.SessionId, target.ClientId, Guid.NewGuid(), first),
            "Active-lifetime validation accepted a wrong epoch while busy.");
        request.ReplyId = "busy-admission";
        Check(inbox.Receive(request, targets) == "TargetUnavailable", "Active-lifetime validation relaxed busy admission.");
        target.Responding = null;
        Check(!Retained(first), "Unknown responding state allowed a queued reply to start.");
        Check(OriginCurrent(first), "Unknown responding state alone retired an otherwise usable active origin.");
        Check(!inbox.IsOriginCurrent(targets, target.SessionId, target.ClientId, Guid.NewGuid(), first),
            "Active-lifetime validation accepted a wrong epoch with unknown responding state.");
        Check(inbox.Receive(request, targets) == "TargetUnavailable", "Active-lifetime validation relaxed unknown-state admission.");
        // Streamed read aloud: only reply IDs the in-process owner registered as streamed may be admitted, looked up and kept while busy.
        target.Responding = true;
        inbox.StreamedReply = id => id == "streamed-head";
        Check(inbox.Receive(request, targets) == "TargetUnavailable", "An unregistered reply was admitted while busy.");
        request.ReplyId = "streamed-head";
        Check(inbox.Receive(request, targets) == "Added", "A registered streamed reply was refused while busy.");
        CapturedReply streamedHead = inbox.Latest(targets)!;
        Check(streamedHead != null && streamedHead.ReplyId == "streamed-head" && Retained(streamedHead), "A streamed reply was not found or kept while busy.");
        Check(!Retained(first), "Registering a streamed reply relaxed the idle rule for other replies.");
        inbox.StreamedReply = null;
        Check(inbox.Latest(targets) == null && !Retained(streamedHead), "The busy relaxation outlived the streamed registration.");
        target.Responding = false;
        Check(Retained(first), "Temporary busy state discarded retained replies.");
        BridgeTarget other = Target(Request());
        foreach (BridgeTarget[] ambiguous in new[] { new[] { target, target }, new[] { target, other } })
            Check(!inbox.IsRetained(ambiguous, target.SessionId, target.ClientId, target.Epoch, first), "Multiple targets allowed queued playback.");
        Check(Retained(first), "Ambiguity mutated a still-observed catalog.");
        Check(!inbox.IsRetained(Array.Empty<BridgeTarget>(), target.SessionId, target.ClientId, target.Epoch, first), "Missing origin was retained.");
        Check(!Retained(first) && inbox.Latest(targets) == null, "Pruned catalog was resurrected.");
        request.ReplyId = first.ReplyId;
        Check(inbox.Receive(request, targets) == "Added" && !Retained(first), "Re-added ID resurrected a retired reference.");
        CapturedReply beforeEpoch = inbox.Latest(targets)!;
        BridgeTarget oldTarget = Target(request);
        request.Epoch = Guid.NewGuid(); target.Epoch = request.Epoch;
        Check(inbox.Receive(request, new[] { oldTarget, target }) == "Added", "Replacement epoch could not admit its own reply.");
        Check(!Retained(beforeEpoch) && !ReferenceEquals(inbox.Latest(targets), beforeEpoch), "Overlapping epochs reused a prior catalog.");
        CapturedReply beforeClient = inbox.Latest(targets)!;
        oldTarget = Target(request);
        request.ClientId = "replacement-client"; target.ClientId = request.ClientId;
        Check(inbox.Receive(request, new[] { oldTarget, target }) == "Added" && !Retained(beforeClient),
            "Overlapping clients reused a prior catalog.");
        foreach (Action<BridgeTarget> mutate in new Action<BridgeTarget>[] { t => t.Trusted = null, t => t.Trusted = false,
            t => t.Status = "Invalidated", t => t.ReadOnly = true, t => t.Transcript = true })
        {
            using var isolated = new ExplicitReplyInbox(request.InstanceId);
            BridgeTarget current = Target(request);
            Check(isolated.Receive(request, new[] { current }) == "Added", "Unusable-origin fixture refused.");
            CapturedReply retained = isolated.Latest(new[] { current })!;
            mutate(current);
            Check(!isolated.IsRetained(new[] { current }, request.SessionId, request.ClientId, request.Epoch, retained),
                "Unusable origin retained a playable reply.");
            current = Target(request);
            Check(isolated.Latest(new[] { current }) == null, "Restored metadata resurrected an unusable origin's catalog.");
        }
    }

    // Optional actual-DLL event seam: no package construction or Visual Studio global initialization.
    private static void AddedObservers()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "VsCopilotChatVoice.VisualStudio.dll");
        if (!File.Exists(path))
        {
            Console.WriteLine("SKIP: Added/WithReply actual-DLL checks (VSIX DLL absent beside the test executable).");
            return;
        }
        const BindingFlags members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        Assembly assembly = Assembly.LoadFrom(path);
        Type inboxType = assembly.GetType("VsCopilotChatVoice.Bridge.ExplicitReplyInbox", true)!;
        Type targetType = assembly.GetType("VsCopilotChatVoice.Bridge.BridgeTarget", true)!;
        Type selectionType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ExplicitReplySelection", true)!;
        Type deliveryType = assembly.GetType("VsCopilotChatVoice.VisualStudio.ExplicitReplyDelivery", true)!;
        MethodInfo notify = deliveryType.GetMethod("NotifyAdded", BindingFlags.NonPublic | BindingFlags.Static)!;
        var observed = new List<object>();
        var errors = new List<Exception>();
        Action<object> observe = observed.Add;
        Type observerType = typeof(Action<>).MakeGenericType(selectionType);
        Delegate observer = Delegate.CreateDelegate(observerType, observe.Target, observe.Method);
        ExplicitReplyRequest request = Request();
        object Parse(ExplicitReplyRequest value) => assembly.GetType("VsCopilotChatVoice.Bridge.ExplicitReplyProtocol", true)!
            .GetMethod("ParseRequest", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, new object[] { Json(value) })!;
        object Targets(params BridgeTarget[] values)
        {
            using var stream = new MemoryStream(BridgeProtocol.Serialize(values));
            return new System.Runtime.Serialization.Json.DataContractJsonSerializer(targetType.MakeArrayType()).ReadObject(stream)!;
        }
        object Reply(object selection) => selectionType.GetProperty("Reply", members)!.GetValue(selection)!;
        using var inbox = (IDisposable)Activator.CreateInstance(inboxType, members, null, new object[] { request.InstanceId }, null)!;
        object targets = Targets(Target(request));
        string Admit(object parsed, object currentTargets, Delegate callback, Action<Exception>? reportFailure = null)
        {
            string result = (string)inboxType.GetMethod("Receive", members)!.Invoke(inbox, new[] { parsed, currentTargets })!;
            notify.Invoke(null, new object[] { inbox, parsed, currentTargets, result, callback, reportFailure ?? errors.Add });
            return result;
        }
        object parsed = Parse(request);
        Check(Admit(parsed, targets, observer) == "Added" && observed.Count == 1, "New admission did not notify once.");
        object firstSelection = observed[0], first = Reply(firstSelection);
        Check(ReferenceEquals(first, inboxType.GetMethod("Latest", members)!.Invoke(inbox, new[] { targets })),
            "Added did not deliver the exact newly retained reference.");
        Check(Admit(parsed, targets, observer) == "Duplicate" && observed.Count == 1, "Duplicate admission emitted Added.");
        request.ReplyId = "next";
        Check(Admit(Parse(request), targets, observer) == "Added" && observed.Count == 2, "Next admission did not notify once.");
        object latestSelection = observed[1], latest = Reply(latestSelection);
        object olderSelection = selectionType.GetMethod("WithReply", members)!.Invoke(latestSelection, new[] { first })!;
        Check(!ReferenceEquals(olderSelection, latestSelection) && ReferenceEquals(Reply(olderSelection), first) &&
            ReferenceEquals(Reply(latestSelection), latest),
            "WithReply copied a retained reply or mutated the original selection.");
        foreach (string identity in new[] { "SessionId", "ClientId", "Epoch" })
            Check(Equals(selectionType.GetProperty(identity, members)!.GetValue(olderSelection),
                selectionType.GetProperty(identity, members)!.GetValue(latestSelection)), "WithReply synthesized another origin identity.");
        Check((bool)inboxType.GetMethod("IsRetained", members)!.Invoke(inbox,
            new object[] { targets, request.SessionId, request.ClientId, request.Epoch, first })!, "Queue selection lost old retained membership.");
        request.ReplyId = "off-target"; request.ClientId = "wrong-client";
        Check(Admit(Parse(request), targets, observer) == "TargetUnavailable" && observed.Count == 2, "Off-target admission emitted Added.");
        request.ClientId = "explicit-reply-test";
        object multiple = Targets(Target(request), Target(Request()));
        Check(Admit(Parse(request), multiple, observer) == "Added" && observed.Count == 2, "Multiple targets emitted Added.");
        request.ReplyId = "ambiguous";
        Check(Admit(Parse(request), Targets(Target(request), Target(request)), observer) == "TargetUnavailable" && observed.Count == 2,
            "Duplicate exact targets emitted Added.");
        var failure = new InvalidOperationException("Synthetic observer failure.");
        Action<object> throwing = _ => throw failure;
        Delegate failingObserver = Delegate.CreateDelegate(observerType, throwing.Target, throwing.Method);
        Delegate callbacks = Delegate.Combine(failingObserver, observer);
        Check(Admit(Parse(request), targets, callbacks) == "Added" && observed.Count == 3 && errors.Count == 1 && ReferenceEquals(errors[0], failure),
            "Observer exception corrupted admission, hid failure or prevented another observer.");
        request.ReplyId = "report-failure";
        Check(Admit(Parse(request), targets, callbacks, _ => throw new InvalidOperationException("Synthetic report failure.")) == "Added" && observed.Count == 4,
            "Reporting failure corrupted successful admission or prevented another observer.");
    }

    private static async Task<ExplicitReplyResponse> RawAsync(string name, string frame)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        using var close = deadline.Token.Register(pipe.Dispose);
        await pipe.ConnectAsync(deadline.Token);
        var reader = new BoundedLineReader(pipe, BridgeProtocol.MaxBytes, true);
        ExplicitReplyResponse greeting = ExplicitReplyProtocol.ParseResponse(await reader.ReadLineAsync(deadline.Token) ?? throw new EndOfStreamException());
        Check(greeting.Code == "Ready" && greeting.RequestId == Guid.Empty, "Endpoint did not supply a content-free instance handshake.");
        byte[] bytes = Encoding.UTF8.GetBytes(frame.EndsWith("\n", StringComparison.Ordinal) ? frame : frame + "\n");
        await pipe.WriteAsync(bytes, 0, bytes.Length, deadline.Token);
        return ExplicitReplyProtocol.ParseResponse(await reader.ReadLineAsync(deadline.Token) ?? throw new EndOfStreamException());
    }

    private static async Task TransportAsync()
    {
        ExplicitReplyRequest request = Request();
        string name = ExplicitReplyProtocol.PipeName(Process.GetCurrentProcess().Id) + ".test." + Guid.NewGuid().ToString("N");
        int received = 0;
        var errors = new List<Exception>();
        using var inbox = new ExplicitReplyInbox(request.InstanceId);
        using var server = new ExplicitReplyServer(name, request.InstanceId, (value, token) =>
        {
            token.ThrowIfCancellationRequested(); received++;
            return Task.FromResult(inbox.Receive(value, new[] { Target(request) }));
        }, error => { lock (errors) errors.Add(error); }, TimeSpan.FromSeconds(2));
        int pid = Process.GetCurrentProcess().Id;
        Check((await ExplicitReplyClient.DeliverAsync(name, pid, request, CancellationToken.None)).Code == "Added", "Real pipe did not admit delivery.");
        Check((await ExplicitReplyClient.DeliverAsync(name, pid, request, CancellationToken.None)).Code == "Duplicate", "Real pipe retried/duplicated content.");
        request.ClientPid++;
        Check((await RawAsync(name, Json(request))).Code == "PeerMismatch" && received == 2, "Kernel client PID fence failed.");
        request.ClientPid--;
        Guid instance = request.InstanceId; request.InstanceId = Guid.NewGuid();
        Check((await RawAsync(name, Json(request))).Code == "WrongInstance" && received == 2, "Instance fence reached consumer.");
        request.InstanceId = instance;
        Guid pinned = request.InstanceId; request.InstanceId = Guid.NewGuid();
        bool wrongLifetime = false;
        try { await ExplicitReplyClient.DeliverAsync(name, pid, request, CancellationToken.None); }
        catch (InvalidDataException) { wrongLifetime = true; }
        Check(wrongLifetime && received == 2, "Content was transferred before native instance lifetime verification.");
        request.InstanceId = pinned;
        Check((await RawAsync(name, "{} ")).Code == "Malformed" && received == 2, "Malformed payload reached consumer.");
        request.ReplyId = "after-malformed";
        Check((await ExplicitReplyClient.DeliverAsync(name, pid, request, CancellationToken.None)).Code == "Added", "Endpoint did not recover after refusal.");
        bool wrongServer = false;
        try { await ExplicitReplyClient.DeliverAsync(name, pid + 1, request, CancellationToken.None); }
        catch (UnauthorizedAccessException) { wrongServer = true; }
        Check(wrongServer && received == 3, "Client accepted the wrong server PID.");
        server.Dispose();
        Check(await Task.WhenAny(server.Completion, Task.Delay(5000)) == server.Completion, "Reply server did not retire.");
        await server.Completion;
        lock (errors) Check(errors.Count >= 3 && errors.All(error => !error.Message.Contains("Synthetic detailed")), "Refusal diagnostics leaked content or disappeared.");

        int incompleteReceived = 0;
        using (var incomplete = new ExplicitReplyServer(name, instance, (value, token) =>
        {
            Interlocked.Increment(ref incompleteReceived);
            return Task.FromResult("Added");
        }, _ => { }, TimeSpan.FromMilliseconds(500)))
        using (var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous))
        using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
        using (deadline.Token.Register(pipe.Dispose))
        {
            await pipe.ConnectAsync(5000);
            var reader = new BoundedLineReader(pipe, BridgeProtocol.MaxBytes, true);
            Check(ExplicitReplyProtocol.ParseResponse(await reader.ReadLineAsync(CancellationToken.None) ??
                throw new EndOfStreamException()).Code == "Ready", "Incomplete-frame fixture missed its handshake.");
            byte[] partial = Encoding.UTF8.GetBytes("{");
            await pipe.WriteAsync(partial, 0, partial.Length, CancellationToken.None);
            Check(await reader.ReadLineAsync(CancellationToken.None) == null && !deadline.IsCancellationRequested && incompleteReceived == 0,
                "Incomplete frame was admitted or outlived its server deadline.");
            incomplete.Dispose();
            Check(await Task.WhenAny(incomplete.Completion, Task.Delay(5000)) == incomplete.Completion, "Timed-out frame server did not retire.");
            await incomplete.Completion;
        }

        var blocked = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var stalled = new ExplicitReplyServer(name, instance, (value, token) => blocked.Task, _ => { }, TimeSpan.FromMilliseconds(100));
        bool timedOut = false;
        try { await ExplicitReplyClient.DeliverAsync(name, pid, request, CancellationToken.None); }
        catch (IOException) { timedOut = true; }
        Check(timedOut, "Stalled consumer outlived its connection deadline.");
        stalled.Dispose(); blocked.SetResult("Added");
        await stalled.Completion;
    }

    private static async Task ShutdownAsync()
    {
        foreach (string phase in new[] { "listening", "reading", "receiving", "replied" })
        for (int attempt = 0; attempt < 16; attempt++)
        {
            ExplicitReplyRequest request = Request();
            string name = ExplicitReplyProtocol.PipeName(Process.GetCurrentProcess().Id) + ".shutdown." + Guid.NewGuid().ToString("N");
            var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var errors = new List<Exception>();
            int received = 0;
            using var server = new ExplicitReplyServer(name, request.InstanceId, (value, token) =>
            {
                Interlocked.Increment(ref received); entered.TrySetResult(true);
                return phase == "receiving" ? release.Task : Task.FromResult("Added");
            }, error => { lock (errors) errors.Add(error); });
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
            using var close = deadline.Token.Register(pipe.Dispose);
            if (phase != "listening")
            {
                await pipe.ConnectAsync(5000);
                var reader = new BoundedLineReader(pipe, BridgeProtocol.MaxBytes, true);
                Check(ExplicitReplyProtocol.ParseResponse(await reader.ReadLineAsync(CancellationToken.None) ??
                    throw new EndOfStreamException()).Code == "Ready", "Shutdown fixture missed its handshake.");
                if (phase != "reading")
                {
                    byte[] frame = BridgeProtocol.Serialize(request);
                    await pipe.WriteAsync(frame, 0, frame.Length, CancellationToken.None);
                    Check(await Task.WhenAny(entered.Task, Task.Delay(5000)) == entered.Task, "Shutdown fixture never reached its consumer.");
                    if (phase == "replied")
                        Check(ExplicitReplyProtocol.ParseResponse(await reader.ReadLineAsync(CancellationToken.None) ??
                            throw new EndOfStreamException()).Code == "Added", "Shutdown fixture missed its acknowledgement.");
                }
            }
            server.Dispose(); server.Dispose();
            try
            {
                Check(await Task.WhenAny(server.Completion, Task.Delay(5000)) == server.Completion, "Reply shutdown did not finish in " + phase + ".");
                await server.Completion;
                Check(received == (phase == "receiving" || phase == "replied" ? 1 : 0), "Reply shutdown admitted unexpected content in " + phase + ".");
                lock (errors) Check(errors.Count == 0, "Owned reply shutdown reported an operational failure in " + phase + ".");
            }
            finally { release.TrySetResult("Added"); }
        }
    }

    private static async Task SenderAsync()
    {
        ExplicitReplyRequest request = Request();
        int pid = Process.GetCurrentProcess().Id, senderPid = 0;
        string reader = Path.Combine(AppContext.BaseDirectory, "VsCopilotChatVoice.Reader.exe");
        using var server = new ExplicitReplyServer(ExplicitReplyProtocol.PipeName(pid), request.InstanceId, (value, token) =>
        {
            token.ThrowIfCancellationRequested(); senderPid = value.ClientPid;
            Check(value.ReplyId == request.ReplyId && value.Epoch == request.Epoch && value.Detailed[0].Text == request.Detailed[0].Text,
                "Real sender changed the supplied identity or content.");
            return Task.FromResult("Added");
        }, error => { throw new InvalidOperationException("Real sender transport failed.", error); });
        async Task<(int Pid, int ExitCode, string Output, string Diagnostics)> SendAsync(string frame)
        {
            var start = new ProcessStartInfo(reader, "--deliver-native-reply " + pid)
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var child = Process.Start(start) ?? throw new InvalidOperationException("Sender did not start.");
            try
            {
                Task<string> output = child.StandardOutput.ReadToEndAsync(), error = child.StandardError.ReadToEndAsync();
                if (frame.Length != 0 && !frame.EndsWith("\n", StringComparison.Ordinal)) frame += "\n";
                await child.StandardInput.WriteAsync(frame); child.StandardInput.Close();
                Check(await Task.Run(() => child.WaitForExit(20000)), "Real sender did not exit within its deadline.");
                return (child.Id, child.ExitCode, await output, await error);
            }
            finally { if (!child.HasExited) { child.Kill(); child.WaitForExit(); } }
        }
        string json = Json(request), missingKind = json.Replace("\"kind\":\"paragraph\",", "");
        Check(missingKind != json, "Malformed sender fixture did not remove the required block kind.");
        foreach (var invalid in new[] { (Frame: "{}", Error: "InvalidDataException"),
            (Frame: missingKind, Error: "InvalidDataException"),
            (Frame: json.Replace("\"version\":1", "\"version\":2"), Error: "InvalidDataException"),
            (Frame: "", Error: "EndOfStreamException") })
        {
            var refused = await SendAsync(invalid.Frame);
            Check(refused.ExitCode == 1 && refused.Output.Length == 0 && refused.Diagnostics ==
                "Explicit reply delivery failed: " + invalid.Error + ". No automatic retry; retain the reply ID for reconciliation." + Environment.NewLine,
                "Malformed sender input did not produce the bounded refusal diagnostic and exit code.");
            Check(senderPid == 0, "Malformed sender input reached the reply consumer.");
        }
        var accepted = await SendAsync(json);
        Check(accepted.ExitCode == 0 && accepted.Output.Contains("Explicit reply: Added") && accepted.Diagnostics.Length == 0,
            "Real sender did not report the correlated admission after local refusals.");
        Check(senderPid == accepted.Pid && senderPid != pid, "Sender did not replace the envelope PID with its actual process identity.");
        Check(!accepted.Output.Contains(request.Detailed[0].Text) && !accepted.Diagnostics.Contains(request.Detailed[0].Text),
            "Real sender printed reply content.");
        server.Dispose(); await server.Completion;
    }

    internal static int Run()
    {
        try
        {
            Contracts(); RetainedReplies(); AddedObservers(); TransportAsync().GetAwaiter().GetResult(); ShutdownAsync().GetAwaiter().GetResult(); SenderAsync().GetAwaiter().GetResult();
            Console.WriteLine("PASS: explicit reply contract/inbox/real-pipe checks, " + assertions + " assertions (no native/live chat proof)");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: " + error); return 1; }
    }
}