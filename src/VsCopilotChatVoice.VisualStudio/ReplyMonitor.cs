#nullable enable
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;
using ReadAlongTrial;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.Monitor;

namespace VsCopilotChatVoice.VisualStudio;

// Watches the Copilot Chat transcript from inside Visual Studio while read aloud is on, and hands each newly finished reply to the Reader
// through the same admission path an explicitly delivered reply takes. It reads the WPF tree directly (no UI Automation client, no
// helper process, no keys or clicks), looks once a second, and offers a reply only after it has been finished and unchanged on two
// consecutive looks. Whatever reply is on screen when watching starts is never read. Replies are offered once; if the chat is still
// responding when the reply is handed over, it is offered again on a later look. UI thread only.
internal sealed class ReplyMonitor : IDisposable
{
    private static readonly TimeSpan LookInterval = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan RediscoverInterval = TimeSpan.FromSeconds(3);
    private readonly ExplicitReplyDelivery delivery;
    private readonly Action<string> log;
    private readonly Action<Exception> report;
    private readonly CancellationToken lifetime;
    // A reply is offered once it has been seen finished and unchanged on three looks about 300 ms apart. One look is not enough: the footer
    // can appear while the reply text is still filling in (a look saw 76 characters and one second later 273), and delivery also checks
    // that the chat is no longer responding.
    private readonly ReplyCompletionTracker tracker = new ReplyCompletionTracker(3);
    private DispatcherTimer? timer;
    private FrameworkElement? chat;
    private DateTime lastDiscovery = DateTime.MinValue;
    private bool needBaseline = true;
    // After the chat first appears, or the person switches to another chat, whatever the transcript shows is baseline (never read). The baseline
    // is retaken until the transcript has stayed the same for SettleLooks looks, so a chat that is still filling in is not mistaken for a new reply.
    private const int SettleLooks = 5;
    private FrameworkElement? observedList;
    private object? observedContext;
    private string? settleKey;
    private int settleCount;
    // A reply is only read if the monitor saw the chat respond after the baseline. A chat that merely shows an older reply (opened, switched
    // to or reloaded, where rows appear in stages) never responds, so its replies are never mistaken for new ones.
    private bool sawResponding;
    private FrameworkElement? observationRequestedFor;
    private string lastSummary = string.Empty;
    private bool delivering;
    private bool disposed;

    internal ReplyMonitor(ExplicitReplyDelivery delivery, Action<string> log, Action<Exception> report, CancellationToken lifetime)
    {
        this.delivery = delivery ?? throw new ArgumentNullException(nameof(delivery));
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
            observedList = null; observedContext = null; settleKey = null; settleCount = 0; sawResponding = false; observationRequestedFor = null;
            lastSummary = string.Empty;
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
        chat = targets.Count == 1 ? targets[0] : null;
        return chat;
    }

    private void OnTick(object? sender, EventArgs args)
    {
        if (disposed || timer == null || delivering) return;
        try
        {
            FrameworkElement? list = FindChat();
            if (list == null) return;
            var items = ChatTranscriptReader.ReadTail(list, out int totalRows);
            ChatReplySnapshot? snapshot = ChatTranscriptAnalyzer.LastReply(items);
            string summary = "rows=" + totalRows + " tail=" + items.Count + " named=" + items.Count(item => item.Name.Length != 0) +
                (snapshot == null ? " no-assistant-turn" : " reply bodies=" + snapshot.BodyCount + " tools=" + snapshot.ToolItems + " footer=" + snapshot.HasFooter +
                    " later=" + snapshot.LaterTurns + " chars=" + snapshot.Text.Length);
            if (summary != lastSummary) { lastSummary = summary; log("reply monitor sees " + summary); }
            if (!ReferenceEquals(list, observedList) || !ReferenceEquals(list.DataContext, observedContext))
            {
                if (observedList != null) log("reply monitor: the chat was switched; replies already shown in it are not read");
                observedList = list; observedContext = list.DataContext;
                needBaseline = true; settleKey = null; settleCount = 0; sawResponding = false;
            }
            // Attach the chat's responding observation once per chat; it is read synchronously on every look afterwards.
            if (!ReferenceEquals(observationRequestedFor, list))
            {
                observationRequestedFor = list;
                ThreadHelper.JoinableTaskFactory.RunAsync(async () => { try { await delivery.TargetsAsync(lifetime); } catch (Exception) { /* retried with the next chat */ } })
                    .FileAndForget("vscopilotchatvoice/reply-monitor-observe");
            }
            bool? responding = delivery.IsResponding(list);
            if (needBaseline)
            {
                tracker.Baseline(snapshot);
                sawResponding = false;
                string key = snapshot == null ? "none" : ReplyCompletionTracker.Identity(snapshot.Text) + "|" + snapshot.LaterTurns;
                if (key == settleKey) settleCount++; else { settleKey = key; settleCount = 1; }
                if (settleCount >= SettleLooks) { needBaseline = false; log("reply monitor baseline taken; replies already on screen are not read"); }
                return;
            }
            if (responding == true) sawResponding = true;
            ChatReplySnapshot? reply = tracker.Observe(snapshot, responding == true);
            if (reply == null) return;
            if (!sawResponding)
            {
                log("reply monitor skipped a reply that appeared without the chat responding (an older chat or a reload), chars=" + reply.Text.Length);
                return;
            }
            sawResponding = false;
            log("reply monitor offers a finished reply chars=" + reply.Text.Length);
            delivering = true;
            ThreadHelper.JoinableTaskFactory.RunAsync(() => DeliverAsync(reply)).FileAndForget("vscopilotchatvoice/reply-monitor");
        }
        catch (Exception error) when (!(error is OperationCanceledException))
        {
            report(error);
        }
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

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Stop();
    }
}
