#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;
using ReadAlongTrial;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.Monitor;

namespace VsCopilotChatVoice.VisualStudio;

// Watches the Copilot Chat transcript from inside Visual Studio while read aloud is on, and hands each newly finished reply to the Reader
// through the same admission path an explicitly delivered reply takes. It reads the WPF tree directly (no UI Automation client, no
// helper process, no keys or clicks), looks every 300 ms, and offers a reply only after it has been finished and unchanged on three
// consecutive looks. Whatever reply is on screen when watching starts is never read. Replies are offered once; if the chat is still
// responding when the reply is handed over, it is offered again on a later look. UI thread only.
internal sealed class ReplyMonitor : IDisposable
{
    private static readonly TimeSpan LookInterval = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan FastLookInterval = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan RediscoverInterval = TimeSpan.FromSeconds(3);
    private readonly ExplicitReplyDelivery delivery;
    private readonly ReplyStreamRegistry streams;
    private readonly Action<string> log;
    private readonly Action<Exception> report;
    private readonly CancellationToken lifetime;
    // A reply is offered once it has been seen finished and unchanged on three looks about 300 ms apart. One look is not enough: the footer
    // can appear while the reply text is still filling in (a look saw 76 characters and one second later 273), and delivery also checks
    // that the chat is no longer responding.
    private readonly ReplyCompletionTracker tracker = new ReplyCompletionTracker(3);
    private readonly ChatTranscriptBuffer transcript = new ChatTranscriptBuffer();
    private DispatcherTimer? timer;
    private FrameworkElement? chat;
    private DateTime lastDiscovery = DateTime.MinValue;
    private int lastDiscoveryCount = -1;
    private bool needBaseline = true;
    // After the chat first appears, or the person switches to another chat, whatever the transcript shows is baseline (never read). The baseline
    // is retaken until the transcript has stayed the same for SettleLooks looks, so a chat that is still filling in is not mistaken for a new reply.
    private const int SettleLooks = 5;
    private FrameworkElement? observedList;
    private object? observedContext;
    private string? settleKey;
    private int settleCount;
    // A reply is only read if the monitor saw a confirmed new user turn after the baseline. Responding alone is not enough: delayed row
    // virtualization can expose an older reply after baseline, and the next question can otherwise arm that old reply.
    private bool sawResponding;
    private bool sawNewTurn;
    private bool sawNewReplyBodyIdentity;
    private bool fastPolling;
    private DateTime? respondingObservedAtUtc;
    private DateTime? newTurnObservedAtUtc;
    private DateTime? firstReplyTextObservedAtUtc;
    private FrameworkElement? observationRequestedFor;
    private bool observationInFlight;
    private DateTime lastObservationAttempt;
    private string lastSummary = string.Empty;
    private string lastActivity = string.Empty;
    private string lastAdmission = string.Empty;
    private string lastStartupDetail = string.Empty;
    private string lastStartupRows = string.Empty;
    private IReadOnlyList<object?>? previousStartupRows;
    private DateTime lastActivityAtUtc;
    private bool delivering;
    private bool disposed;

    // Streaming: while the chat is still writing a reply, its finished paragraphs are handed to the Reader as one reply that grows. The first
    // paragraphs go through the normal admission path; later ones are appended through the stream registry; the stream is closed when the
    // reply is finished. A reply that could not be streamed is delivered whole when it is finished, as before.
    private static readonly TimeSpan StreamStallLimit = TimeSpan.FromSeconds(20);
    private string? streamId;
    private readonly List<ReplyBlock> streamSent = new List<ReplyBlock>();
    private ReplyBlock[] streamCandidate = Array.Empty<ReplyBlock>();
    private DateTime streamGrewAt;
    private bool streamStalled;
    private bool streamMismatch;
    private bool streamFailed;
    // Only a reply written after a new question is streamed: armed when a newer turn is seen after the last finished reply, or when the reply's
    // first paragraph differs from that reply's (so the reply already on screen is never streamed as a new one).
    private bool streamArmed;
    private string? lastFinishedFirst;

    internal ReplyMonitor(ExplicitReplyDelivery delivery, ReplyStreamRegistry streams, Action<string> log, Action<Exception> report, CancellationToken lifetime)
    {
        this.delivery = delivery ?? throw new ArgumentNullException(nameof(delivery));
        this.streams = streams ?? throw new ArgumentNullException(nameof(streams));
        this.log = log ?? throw new ArgumentNullException(nameof(log));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        this.lifetime = lifetime;
    }

    internal bool IsRunning => timer != null;

    // Called whenever the effective read aloud (Speaker) setting is refreshed.
    internal void Sync(bool enabled)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposed) return;
        if (enabled && timer == null)
        {
            needBaseline = true;
            transcript.Reset();
            observedList = null; observedContext = null; settleKey = null; settleCount = 0;
            sawResponding = false; sawNewTurn = false; sawNewReplyBodyIdentity = false; fastPolling = false;
            respondingObservedAtUtc = null; newTurnObservedAtUtc = null; firstReplyTextObservedAtUtc = null; observationRequestedFor = null;
            lastSummary = string.Empty;
            lastActivity = string.Empty; lastAdmission = string.Empty;
            lastStartupDetail = string.Empty; lastStartupRows = string.Empty; previousStartupRows = null;
            lastDiscoveryCount = -1;
            chat = null;
            timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = LookInterval };
            timer.Tick += OnTick;
            timer.Start();
            log("reply monitor started");
        }
        else if (!enabled && timer != null) Stop();
    }

    private void Stop()
    {
        EndStream("monitor stopped");
        transcript.Reset();
        DispatcherTimer? old = timer;
        timer = null; chat = null;
        if (old == null) return;
        old.Stop();
        old.Tick -= OnTick;
        log("reply monitor stopped");
    }

    private FrameworkElement? FindChat()
    {
        if (chat != null && chat.IsVisible) return chat;
        chat = null;
        if (DateTime.UtcNow - lastDiscovery < RediscoverInterval) return null;
        lastDiscovery = DateTime.UtcNow;
        var targets = ChatBridgePoc.Inspect(Application.Current.Windows.Cast<Window>()).NativeTargets;
        if (targets.Count != lastDiscoveryCount)
        {
            lastDiscoveryCount = targets.Count;
            log("reply monitor discovery targets=" + targets.Count);
        }
        chat = targets.Count == 1 ? targets[0] : null;
        return chat;
    }

    private void OnTick(object? sender, EventArgs args)
    {
        if (disposed || timer == null || delivering) return;
        ThreadHelper.ThrowIfNotOnUIThread();
        try
        {
            FrameworkElement? list = FindChat();
            if (list == null)
            {
                Admission("NoChat");
                transcript.Observe(Array.Empty<ChatItemInfo>(), DateTime.UtcNow);
                tracker.Observe(null, true);
                CloseExpiredExtraction();
                return;
            }
            if (!ReferenceEquals(list, observedList) || !ReferenceEquals(list.DataContext, observedContext))
            {
                if (observedList != null) log("reply monitor: the chat was switched; replies already shown in it are not read");
                log("reply monitor context reset listChanged=" + !ReferenceEquals(list, observedList) +
                    " dataContextChanged=" + !ReferenceEquals(list.DataContext, observedContext));
                lastStartupDetail = string.Empty; lastStartupRows = string.Empty; previousStartupRows = null;
                EndStream("chat switched");
                transcript.Reset();
                observedList = list; observedContext = list.DataContext;
                needBaseline = true; settleKey = null; settleCount = 0; sawResponding = false; sawNewTurn = false; sawNewReplyBodyIdentity = false;
                respondingObservedAtUtc = null; newTurnObservedAtUtc = null; firstReplyTextObservedAtUtc = null;
                observationRequestedFor = null; lastObservationAttempt = DateTime.MinValue;
                fastPolling = false; timer.Interval = LookInterval;
            }
            // Metadata observation must not depend on successful transcript extraction.
            bool? responding = delivery.IsResponding(list);
            if (!observationInFlight && (!ReferenceEquals(observationRequestedFor, list) || !responding.HasValue) &&
                DateTime.UtcNow - lastObservationAttempt >= RediscoverInterval)
            {
                observationRequestedFor = list;
                lastObservationAttempt = DateTime.UtcNow;
                observationInFlight = true;
                ThreadHelper.JoinableTaskFactory.RunAsync(ObserveTargetAsync)
                    .FileAndForget("vscopilotchatvoice/reply-monitor-observe");
            }
            string activity = "responding=" + (responding.HasValue ? responding.Value.ToString() : "Unknown") +
                " baseline=" + needBaseline + " newTurn=" + sawNewTurn + " freshBody=" + sawNewReplyBodyIdentity;
            if (activity != lastActivity || DateTime.UtcNow - lastActivityAtUtc >= TimeSpan.FromSeconds(30))
            {
                lastActivity = activity; lastActivityAtUtc = DateTime.UtcNow;
                log("reply monitor activity " + activity);
            }
            if (!needBaseline && responding == true && !sawResponding)
            {
                respondingObservedAtUtc = DateTime.UtcNow;
                sawResponding = true;
                log("reply monitor responding detected");
            }
            var items = ChatTranscriptReader.ReadTail(list, out int totalRows, out ChatTranscriptReadStatus extraction);
            ChatReplySnapshot? snapshot = transcript.Observe(items, DateTime.UtcNow);
            if (snapshot == null || !snapshot.HasNewBodyIdentity || responding != true) streamCandidate = Array.Empty<ReplyBlock>();
            bool useFastPolling = responding == true || sawNewTurn || streamId != null || (snapshot != null && snapshot.LaterTurns > 0);
            if (useFastPolling != fastPolling)
            {
                fastPolling = useFastPolling;
                timer.Interval = fastPolling ? FastLookInterval : LookInterval;
                log("reply monitor polling=" + (fastPolling ? "fast" : "normal") + " intervalMs=" + (fastPolling ? FastLookInterval.TotalMilliseconds : LookInterval.TotalMilliseconds));
            }
            string summary = "rows=" + totalRows + " tail=" + items.Count + " named=" + items.Count(item => item.Name.Length != 0) +
                (snapshot == null ? " no-assistant-turn" : " reply bodies=" + snapshot.BodyCount + " tools=" + snapshot.ToolItems + " footer=" + snapshot.HasFooter +
                    " later=" + snapshot.LaterTurns + " chars=" + snapshot.Text.Length) + " source=" + transcript.Status +
                " logical=" + (list is ItemsControl control ? control.Items.Count : -1) +
                " rawBodies=" + items.Count(item => item.Markers.Contains(ChatTranscriptAnalyzer.BodyViewer)) +
                " rawTools=" + items.Count(item => item.Markers.Contains("toolCallExpander") || item.Markers.Contains("HeaderSite")) +
                " rawFooters=" + items.Count(item => item.Markers.Contains(ChatTranscriptAnalyzer.LikeButton)) +
                " pendingVisible=" + items.Count(item => item.Markers.Contains(ChatTranscriptAnalyzer.PendingVisibleMarker)) +
                " pendingHidden=" + items.Count(item => item.Markers.Contains(ChatTranscriptAnalyzer.PendingHiddenMarker)) + " " + transcript.RecoveryDetail +
                " extraction=" + extraction + " responding=" + (responding.HasValue ? responding.Value.ToString() : "Unknown") + " baseline=" + needBaseline + " saw=" + sawResponding +
                " stream=" + (streamId != null) + " mismatch=" + streamMismatch + " failed=" + streamFailed + " sent=" + streamSent.Count;
            if (summary != lastSummary) { lastSummary = summary; log("reply monitor sees " + summary); }
            CloseExpiredExtraction();
            if (extraction != ChatTranscriptReadStatus.Complete && extraction != ChatTranscriptReadStatus.Windowed)
            {
                Admission("ExtractionUnavailable");
                tracker.Observe(null, true);
                if (extraction == ChatTranscriptReadStatus.Unavailable) ScheduleRediscovery();
                return;
            }
            IReadOnlyList<object?>? logicalRows = needBaseline || !sawNewTurn || transcript.NeedsLogicalHistoryFence
                ? ChatTranscriptReader.ReadLogicalIdentities(list) : null;
            transcript.ValidateReplyHistory(snapshot, logicalRows);
            if (snapshot?.HasNewBodyIdentity != true) streamCandidate = Array.Empty<ReplyBlock>();
            bool activeInitialTurn = ObserveStartup(snapshot, logicalRows, responding);
            if (!sawNewTurn && transcript.ActiveStartupDetail != "AlreadyConfirmed")
                LogStartupRows(list, items, logicalRows);
            if (needBaseline)
            {
                Admission("Baseline");
                tracker.Baseline(snapshot);
                sawResponding = false;
                string key = snapshot == null ? "none" : ReplyCompletionTracker.Identity(snapshot.Text) + "|" + snapshot.LaterTurns;
                if (key == settleKey) settleCount++; else { settleKey = key; settleCount = 1; }
                if (settleCount >= SettleLooks)
                {
                    needBaseline = false;
                    lastFinishedFirst = FirstBlock(snapshot?.Text);
                    streamArmed = false; streamFailed = false;
                    bool logicalBaseline = transcript.BaselineLogicalRows(responding == false ? logicalRows : null);
                    log("reply monitor baseline taken; replies already on screen are not read");
                    log("reply monitor startup logical baseline=" + logicalBaseline);
                }
                return;
            }
            // A very fast first reply can complete between monitor ticks. A fresh completion footer plus
            // the transcript's appended question/body identities is sufficient; responding is only a hint.
            bool initialTurn = activeInitialTurn || (!sawNewTurn && snapshot != null && snapshot.LaterTurns == 0 &&
                (sawResponding || snapshot.HasFooter) &&
                transcript.TryBeginAppendedReplyTurn(snapshot, logicalRows, responding));
            ObserveReplyTurn(snapshot, initialTurn, activeInitialTurn);
            if (!sawNewTurn)
            {
                Admission(snapshot == null ? "NoAssistantTurn" : "NewTurnUnconfirmed");
                // Do not let a delayed older reply become eligible merely because the chat later reports responding=true.
                tracker.Observe(snapshot, true);
                return;
            }
            if (snapshot == null || !snapshot.HasNewBodyIdentity)
            {
                Admission(snapshot == null ? "NoAssistantTurn" : "FreshBodyUnconfirmed");
                // WPF virtualization can temporarily re-expose the previous assistant body after a new question.
                // Do not let that stale text arm streaming or stable-completion delivery.
                tracker.Observe(snapshot, true);
                return;
            }
            if (snapshot != null && snapshot.LaterTurns == 0 && snapshot.Text.Length > 0 && !firstReplyTextObservedAtUtc.HasValue)
            {
                firstReplyTextObservedAtUtc = DateTime.UtcNow;
                long? newTurnToTextMs = newTurnObservedAtUtc.HasValue ? (long?)(firstReplyTextObservedAtUtc.Value - newTurnObservedAtUtc.Value).TotalMilliseconds : null;
                long? respondingToTextMs = respondingObservedAtUtc.HasValue ? (long?)(firstReplyTextObservedAtUtc.Value - respondingObservedAtUtc.Value).TotalMilliseconds : null;
                log("reply monitor first assistant text observed chars=" + snapshot.Text.Length +
                    (newTurnToTextMs.HasValue ? " newTurnToTextMs=" + newTurnToTextMs.Value : " newTurnToTextMs=unknown") +
                    (respondingToTextMs.HasValue ? " respondingToTextMs=" + respondingToTextMs.Value : " respondingToTextMs=unknown"));
            }
            Admission("WaitingForCompletion");
            if (Streamed(snapshot, responding)) { Admission("Streaming"); return; }
            ChatReplySnapshot? reply = tracker.Observe(snapshot, responding == true);
            if (reply == null) return;
            if (!CompletedReplyAdmissionPolicy.CanDeliver(sawResponding, sawNewTurn, reply.HasNewBodyIdentity))
            {
                Admission("RespondingUnconfirmed");
                log("reply monitor skipped a reply without responding or confirmed fresh-turn evidence, chars=" + reply.Text.Length);
                return;
            }
            if (!sawResponding)
                log("reply monitor accepted a completed reply after the responding state ended before observation, chars=" + reply.Text.Length);
            if (streamId != null && responding != false) { tracker.Unoffer(reply); return; }
            RetireReplyTurn(reply, logicalRows ?? ChatTranscriptReader.ReadLogicalIdentities(list));
            if (streamId != null) { FinishStream(reply); return; }
            log("reply monitor offers a finished reply chars=" + reply.Text.Length);
            Admission("Delivering");
            delivering = true;
            ThreadHelper.JoinableTaskFactory.RunAsync(() => DeliverAsync(reply)).FileAndForget("vscopilotchatvoice/reply-monitor");
        }
        catch (Exception error) when (!(error is OperationCanceledException))
        {
            ScheduleRediscovery();
            streamCandidate = Array.Empty<ReplyBlock>();
            transcript.Observe(Array.Empty<ChatItemInfo>(), DateTime.UtcNow);
            tracker.Observe(null, true);
            CloseExpiredExtraction();
            Admission("ProbeFailed");
            report(error);
        }
    }

    private void ObserveReplyTurn(ChatReplySnapshot? snapshot, bool initialTurn, bool activeInitialTurn)
    {
        if (snapshot != null && (snapshot.LaterTurns > 0 || initialTurn))
        {
            EndStream("newer turn");
            if (!sawNewTurn)
            {
                tracker.BeginNewTurn();
                log("reply monitor turn identity baseline " + (initialTurn || transcript.BeginReplyTurn() ? "captured" : "unavailable; reply delivery remains blocked"));
                if (initialTurn) log(activeInitialTurn ? (snapshot.BodyCount == 0
                    ? "reply monitor first turn confirmed by a fully exposed native empty responding turn; fresh body still required"
                    : "reply monitor first turn confirmed by an observed empty responding turn and fresh logical body identities") :
                    (snapshot.BodyCount == 0
                        ? "reply monitor turn confirmed by appended logical question and empty native responding header; fresh body still required"
                        : "reply monitor turn confirmed by appended logical question and answer identities" + (sawResponding ? "" : " without an observed responding state")));
                newTurnObservedAtUtc = DateTime.UtcNow;
                long? respondingToTurnMs = respondingObservedAtUtc.HasValue ? (long?)(newTurnObservedAtUtc.Value - respondingObservedAtUtc.Value).TotalMilliseconds : null;
                log("reply monitor new turn observed later=" + snapshot.LaterTurns + " source=" + transcript.Status +
                    (respondingToTurnMs.HasValue ? " respondingToTurnMs=" + respondingToTurnMs.Value : " respondingToTurnMs=unknown"));
            }
            firstReplyTextObservedAtUtc = null;
            sawNewTurn = true;
            sawNewReplyBodyIdentity = false;
            streamArmed = true; streamFailed = false;
        }
        if (sawNewTurn && snapshot != null && snapshot.LaterTurns == 0 && snapshot.HasNewBodyIdentity && !sawNewReplyBodyIdentity)
        {
            sawNewReplyBodyIdentity = true;
            log("reply monitor new assistant body identity observed");
        }
    }

    private void RetireReplyTurn(ChatReplySnapshot reply, IReadOnlyList<object?>? logicalRows)
    {
        bool logicalBaseline = transcript.CompleteReplyTurn(reply, logicalRows);
        log("reply monitor completed turn logical baseline=" + logicalBaseline);
        sawResponding = false;
        sawNewTurn = false;
        sawNewReplyBodyIdentity = false;
        lastFinishedFirst = FirstBlock(reply.Text);
        streamArmed = false; streamFailed = false;
    }

    private bool ObserveStartup(ChatReplySnapshot? snapshot, IReadOnlyList<object?>? logicalRows, bool? responding)
    {
        if (needBaseline && responding != false && transcript.BaselineActiveLogicalRows(logicalRows))
            log("reply monitor active startup logical baseline captured");
        if (sawNewTurn) return false;
        bool confirmed = transcript.TryBeginActiveReplyTurn(snapshot, logicalRows, responding);
        if (lastStartupDetail != transcript.ActiveStartupDetail)
        {
            lastStartupDetail = transcript.ActiveStartupDetail;
            log("reply monitor startup proof=" + lastStartupDetail);
        }
        if (!confirmed) return false;
        needBaseline = false;
        sawResponding = true;
        log("reply monitor active startup turn confirmed; existing logical history remains excluded");
        return true;
    }

    private void LogStartupRows(FrameworkElement list, IReadOnlyList<ChatItemInfo> items, IReadOnlyList<object?>? logicalRows)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        string detail = ChatTranscriptReader.DescribeStartupRows(list, items, logicalRows, previousStartupRows);
        previousStartupRows = logicalRows;
        if (detail == lastStartupRows) return;
        lastStartupRows = detail;
        log("reply monitor startup rows " + detail);
    }

    private void Admission(string state)
    {
        if (lastAdmission == state) return;
        lastAdmission = state;
        log("reply monitor admission=" + state);
    }

    private async Task ObserveTargetAsync()
    {
        string outcome = "Unavailable";
        try
        {
            BridgeTarget[] targets = await delivery.TargetsAsync(lifetime);
            if (targets.Length == 1 && targets[0].Status == "Observed" && targets[0].Responding.HasValue) outcome = "Refreshed";
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { outcome = "Cancelled"; }
        catch (Exception error) when (!(error is OutOfMemoryException))
        {
            outcome = "Failed";
            report(error);
        }
        finally
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            observationInFlight = false;
            log("reply monitor observation result=" + outcome);
        }
    }

    private void ScheduleRediscovery()
    {
        chat = null; observationRequestedFor = null; lastDiscovery = DateTime.UtcNow;
        log("reply monitor rediscovery scheduled delayMs=" + RediscoverInterval.TotalMilliseconds);
    }

    private void CloseExpiredExtraction()
    {
        if (streamId == null || streamMismatch || !transcript.ExtractionExpired(DateTime.UtcNow)) return;
        streamMismatch = true;
        streams.Close(streamId);
        log("reply monitor stopped streaming: transcript identity was unavailable for " + ChatTranscriptBuffer.ExtractionLossLimit.TotalSeconds +
            " s; the stream is incomplete and unread text is not guessed");
    }

    private async Task DeliverAsync(ChatReplySnapshot reply)
    {
        string outcome = "Failed";
        try
        {
            Stopwatch clock = Stopwatch.StartNew();
            BridgeTarget[] targets = await delivery.TargetsAsync(lifetime);
            long targetsMs = clock.ElapsedMilliseconds;
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(lifetime);
            BridgeTarget? target = targets.Length == 1 ? targets[0] : null;
            if (target == null || target.Status != "Observed" || target.Trusted != true || target.ReadOnly != false)
            { outcome = "NoEligibleTarget"; return; }
            if (target.Responding != false)
            { outcome = "StillResponding"; tracker.Unoffer(reply); sawResponding = true; return; }
            ReplyBlock[] blocks = ReplyBlockConverter.Convert(reply.Text);
            if (blocks.Length == 0) { outcome = "NoReadableText"; return; }
            var request = new ExplicitReplyRequest
            {
                ClientPid = Process.GetCurrentProcess().Id, InstanceId = delivery.InstanceId, SessionId = target.SessionId,
                ClientId = target.ClientId, Epoch = target.Epoch, ReplyId = ReplyCompletionTracker.ReplyId(reply.Text),
                Completed = true, Detailed = blocks, Concise = null
            };
            outcome = await delivery.SubmitAsync(request, lifetime);
            log("reply monitor delivered blocks=" + blocks.Length + " result=" + outcome + " targetsMs=" + targetsMs + " totalMs=" + clock.ElapsedMilliseconds);
            outcome = "logged";
        }
        catch (OperationCanceledException) { outcome = "Cancelled"; }
        catch (Exception error) when (!(error is OutOfMemoryException)) { tracker.Unoffer(reply); sawResponding = true; report(error); }
        finally
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            delivering = false;
            if (outcome != "logged" && outcome != "Failed") log("reply monitor did not deliver: " + outcome);
        }
    }

    private static string? FirstBlock(string? text)
    {
        ReplyBlock[] blocks = ReplyBlockConverter.Convert(text);
        return blocks.Length == 0 ? null : blocks[0].Text;
    }

    private ReplyStreamStep PlanStream(string text, out ReplyBlock[] add)
    {
        ReplyStreamStep step = ReplyStreamPlanner.Next(streamSent, text, false, out ReplyBlock[] next, sentenceChunks: true);
        add = Array.Empty<ReplyBlock>();
        if (step != ReplyStreamStep.Append) { streamCandidate = Array.Empty<ReplyBlock>(); return step; }
        int stable = ReplyStreamPlanner.StablePrefix(streamCandidate, next);
        streamCandidate = next.Skip(stable).ToArray();
        if (stable == 0) return ReplyStreamStep.Nothing;
        add = next.Take(stable).ToArray();
        return ReplyStreamStep.Append;
    }

    // Streams the reply being written. Returns true when this look started a stream (its delivery is in flight).
    private bool Streamed(ChatReplySnapshot? snapshot, bool? responding)
    {
        if (snapshot == null || snapshot.LaterTurns != 0 || !sawResponding || !sawNewTurn) return false;
        if (streamId != null)
        {
            if (streamMismatch) return false;
            ReplyStreamStep step = PlanStream(snapshot.StreamText, out ReplyBlock[] add);
            if (step == ReplyStreamStep.Append)
            {
                if (streams.Append(streamId, add))
                {
                    streamSent.AddRange(add); streamGrewAt = DateTime.UtcNow; streamStalled = false;
                    log("reply monitor streamed blocks=" + add.Length + " total=" + streamSent.Count);
                }
                else { streamMismatch = true; streams.Close(streamId); log("reply monitor stopped streaming: the Reader stream is full or closed"); }
            }
            else if (step == ReplyStreamStep.Mismatch)
            {
                streamMismatch = true; streams.Close(streamId);
                log("reply monitor stopped streaming: earlier paragraphs changed; the rest of this reply is not read");
            }
            else if (!streamStalled && responding != true && DateTime.UtcNow - streamGrewAt > StreamStallLimit)
            {
                // Idle is not confirmed completion: clearing the prefix here lets the full reply replay on the next look.
                streamStalled = true;
                log("reply monitor waiting for confirmed completion after " + StreamStallLimit.TotalSeconds + " s without streaming growth; delivered prefix retained");
            }
            return false;
        }
        if (streamFailed || responding != true) return false;
        if (!streamArmed)
        {
            string? first = FirstBlock(snapshot.Text);
            if (first == null || first == lastFinishedFirst) return false;
            streamArmed = true;
        }
        if (PlanStream(snapshot.StreamText, out ReplyBlock[] head) != ReplyStreamStep.Append) return false;
        delivering = true;
        ThreadHelper.JoinableTaskFactory.RunAsync(() => StartStreamAsync(head)).FileAndForget("vscopilotchatvoice/reply-monitor-stream");
        return true;
    }

    private async Task StartStreamAsync(ReplyBlock[] head)
    {
        string id = "uia-s-" + ReplyCompletionTracker.Identity(Guid.NewGuid().ToString("N")).Substring(0, 26);
        string outcome = "Failed";
        try
        {
            Stopwatch clock = Stopwatch.StartNew();
            BridgeTarget[] targets = await delivery.TargetsAsync(lifetime);
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(lifetime);
            BridgeTarget? target = targets.Length == 1 ? targets[0] : null;
            if (target == null || target.Status != "Observed" || target.Trusted != true || target.ReadOnly != false) { outcome = "NoEligibleTarget"; return; }
            // Open before admission, so the Reader finds the stream even if it starts reading at once.
            streams.Open(id);
            var request = new ExplicitReplyRequest
            {
                ClientPid = Process.GetCurrentProcess().Id, InstanceId = delivery.InstanceId, SessionId = target.SessionId,
                ClientId = target.ClientId, Epoch = target.Epoch, ReplyId = id, Completed = true, Detailed = head, Concise = null
            };
            outcome = await delivery.SubmitStreamingAsync(request, lifetime);
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(lifetime);
            log("reply monitor started streaming blocks=" + head.Length + " result=" + outcome + " totalMs=" + clock.ElapsedMilliseconds);
            if (outcome != "Added") { streams.Close(id); return; }
            streamId = id; streamSent.Clear(); streamSent.AddRange(head); streamGrewAt = DateTime.UtcNow; streamStalled = false; streamMismatch = false;
        }
        catch (OperationCanceledException) { outcome = "Cancelled"; streams.Close(id); }
        catch (Exception error) when (!(error is OutOfMemoryException)) { streams.Close(id); report(error); }
        finally
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            if (streamId != id)
            {
                streamFailed = true;
                log("reply monitor could not stream (" + outcome + "); the reply is read when it is finished");
            }
            delivering = false;
        }
    }

    // The streamed reply is finished: append what is left and close the stream. Nothing is delivered again.
    private void FinishStream(ChatReplySnapshot reply)
    {
        string id = streamId!;
        if (!streamMismatch)
        {
            ReplyStreamStep step = ReplyStreamPlanner.Next(streamSent, reply.StreamText, true, out ReplyBlock[] add, sentenceChunks: true);
            if (step == ReplyStreamStep.Append && streams.Append(id, add)) streamSent.AddRange(add);
            else if (step == ReplyStreamStep.Mismatch) log("reply monitor: the finished reply changed earlier paragraphs; the rest is not read");
        }
        log("reply monitor finished streaming blocks=" + streamSent.Count + " chars=" + reply.Text.Length);
        EndStream(null);
    }

    private void EndStream(string? reason)
    {
        streamCandidate = Array.Empty<ReplyBlock>();
        streamStalled = false;
        if (streamId == null) return;
        streams.Close(streamId);
        if (reason != null) log("reply monitor closed the stream: " + reason);
        streamId = null; streamSent.Clear(); streamMismatch = false;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Stop();
    }
}
