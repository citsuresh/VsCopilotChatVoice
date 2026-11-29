using System;
using System.Collections.Generic;
using System.Linq;
using VsCopilotChatVoice.Monitor;

// The chat monitor's pure parts: which transcript rows make up the last assistant reply, and when a finished reply is offered for
// reading. No WPF, no chat and no speech are used.
internal static class ChatMonitorRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static ChatItemInfo Header(string name) => new ChatItemInfo(name, new string[0], 1);
    private static ChatItemInfo Body(string text) => new ChatItemInfo(text, new[] { ChatTranscriptAnalyzer.BodyViewer }, 5);
    private static ChatItemInfo Footer() => new ChatItemInfo("Copilot actions", new[] { ChatTranscriptAnalyzer.LikeButton }, 4);
    private static ChatItemInfo Tool() => new ChatItemInfo("Ran a tool", new[] { "toolCallExpander" }, 6);

    internal static int Run()
    {
        try
        {
            Analyzer();
            Tracker();
            Console.WriteLine("PASS: " + assertions + " chat monitor assertions; pure logic, no UI, chat or speech.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Chat monitor regression failed: " + error.Message);
            return 1;
        }
    }

    private static void Analyzer()
    {
        Check(ChatTranscriptAnalyzer.LastReply(new List<ChatItemInfo>()) == null, "An empty transcript had a reply.");
        Check(ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Hello?") }) == null, "A transcript with only a user turn had a reply.");

        var done = new[] { Header("Suresh"), Body("Question"), Header("GitHub Copilot"), Body("First paragraph."), Tool(), Body("Second paragraph."), Footer() };
        ChatReplySnapshot reply = ChatTranscriptAnalyzer.LastReply(done)!;
        Check(reply.Text == "First paragraph.\nSecond paragraph." && reply.BodyCount == 2 && reply.ToolItems == 1 && reply.HasFooter && reply.Finished,
            "A finished reply was not read whole: " + reply.Text);
        Check(!reply.Text.Contains("Question"), "The user's question was part of the reply.");

        ChatReplySnapshot streaming = ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Partial text so far") })!;
        Check(streaming.Text == "Partial text so far" && !streaming.HasFooter && !streaming.Finished, "A streaming reply counted as finished.");

        ChatReplySnapshot noBody = ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Tool() })!;
        Check(noBody.BodyCount == 0 && noBody.Text.Length == 0 && noBody.ToolItems == 1, "A reply that only ran tools had text.");

        // A newer user turn after the reply means the reply is no longer the latest finished one.
        ChatReplySnapshot later = ChatTranscriptAnalyzer.LastReply(done.Concat(new[] { Header("Suresh"), Body("Next question") }).ToList())!;
        Check(later.LaterTurns == 1 && !later.Finished, "A reply followed by a new question counted as finished.");

        // A file chip inside an open assistant turn is not a header; an author name already seen still ends the reply.
        ChatReplySnapshot chip = ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("See the file"), Header("README.md"), Body("after chip"), Footer() })!;
        Check(chip.Text == "See the file\nafter chip" && chip.LaterTurns == 0, "A file chip split the reply: " + chip.Text);
        ChatReplySnapshot author = ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Answer"), Header("Suresh"), Body("Q2") })!;
        Check(author.LaterTurns == 1, "A known author name did not end the open reply.");

        // A cost-only footer without the like button also finishes the reply.
        var costOnly = new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Answer"), new ChatItemInfo("The response cost 1.0 credits.", new string[0], 1) };
        Check(ChatTranscriptAnalyzer.LastReply(costOnly)!.Finished, "A cost-only footer did not finish the reply.");
        Check(ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("The response cost 1.0 credits. is what the text says in a body") })!.HasFooter == false,
            "A body quoting a cost line counted as a footer.");

        // The last of several assistant turns is the one reported.
        var two = new[] { Header("Suresh"), Body("Q1"), Header("GitHub Copilot"), Body("A1"), Footer(), Header("Suresh"), Body("Q2"), Header("GitHub Copilot"), Body("A2"), Footer() };
        ChatReplySnapshot last = ChatTranscriptAnalyzer.LastReply(two)!;
        Check(last.Text == "A2" && last.Finished, "The last of two replies was not selected.");
    }

    private static ChatReplySnapshot Reply(string text, bool footer = true, int later = 0) =>
        new ChatReplySnapshot { Text = text, HasFooter = footer, LaterTurns = later, BodyCount = 1 };

    private static void Tracker()
    {
        var tracker = new ReplyCompletionTracker();
        ChatReplySnapshot existing = Reply("Already on screen.");
        tracker.Baseline(existing);
        for (int i = 0; i < 5; i++) Check(tracker.Observe(existing, false) == null, "The reply on screen at the start was offered.");

        ChatReplySnapshot fresh = Reply("A new answer.");
        Check(tracker.Observe(fresh, false) == null, "A reply was offered on its first look.");
        Check(tracker.Observe(fresh, false) == fresh, "A stable finished reply was not offered on its second look.");
        for (int i = 0; i < 5; i++) Check(tracker.Observe(fresh, false) == null, "A reply was offered twice.");

        // Busy, unfinished or changing text restarts the count.
        ChatReplySnapshot next = Reply("Another answer.");
        Check(tracker.Observe(next, false) == null && tracker.Observe(next, true) == null && tracker.Observe(next, false) == null, "A busy chat did not restart the count.");
        Check(tracker.Observe(next, false) == next, "The reply was not offered after being stable again.");
        ChatReplySnapshot growing = Reply("Text so far");
        Check(tracker.Observe(growing, false) == null && tracker.Observe(Reply("Text so far and more"), false) == null, "Changing text was offered.");
        // Short replies show no footer: a reply without one is offered once its text has stopped changing (the caller then checks that the chat is idle).
        ChatReplySnapshot footerless = Reply("A short reply with no footer", footer: false);
        Check(tracker.Observe(footerless, false) == null && tracker.Observe(footerless, false) == footerless, "A stable reply without a footer was not offered.");
        ChatReplySnapshot typing = Reply("Typing", footer: false);
        Check(tracker.Observe(typing, false) == null && tracker.Observe(Reply("Typing more", footer: false), false) == null &&
            tracker.Observe(Reply("Typing more still", footer: false), false) == null, "A reply that kept changing was offered.");
        Check(tracker.Observe(Reply("Done now", later: 1), false) == null && tracker.Observe(Reply("Done now", later: 1), false) == null, "A reply with a newer turn was offered.");
        Check(tracker.Observe(null, false) == null && tracker.Observe(Reply("   "), false) == null && tracker.Observe(Reply("   "), false) == null, "A blank or missing reply was offered.");

        // With a single look required, a finished reply is offered at once and only once.
        var quick = new ReplyCompletionTracker(1);
        quick.Baseline(Reply("Old."));
        ChatReplySnapshot first = Reply("Fresh reply.");
        Check(quick.Observe(first, false) == first && quick.Observe(first, false) == null, "A one-look tracker did not offer exactly once.");
        Check(quick.Observe(Reply("Streaming"), true) == null, "A one-look tracker offered a reply while the chat was busy.");
        bool rejected = false;
        try { new ReplyCompletionTracker(0); } catch (ArgumentOutOfRangeException) { rejected = true; }
        Check(rejected, "A tracker accepted zero looks.");

        // The same answer twice in a row: the reply on screen at the start is not read, but after a new question the identical answer is a new reply.
        var repeat = new ReplyCompletionTracker();
        ChatReplySnapshot greeting = Reply("Hello! How can I help?");
        repeat.Baseline(greeting);
        for (int i = 0; i < 4; i++) Check(repeat.Observe(greeting, false) == null, "The reply on screen at the start was offered.");
        Check(repeat.Observe(Reply("Hello! How can I help?", later: 1), false) == null, "A reply followed by a new question was offered.");
        ChatReplySnapshot again = Reply("Hello! How can I help?");
        Check(repeat.Observe(again, false) == null && repeat.Observe(again, false) == again, "An identical repeated answer after a new question was not offered.");
        for (int i = 0; i < 4; i++) Check(repeat.Observe(again, false) == null, "The repeated answer was offered twice.");

        // A reply that could not be handed over (the chat was still responding) is offered again; the baseline reply stays unoffered.
        var retry = new ReplyCompletionTracker();
        ChatReplySnapshot old = Reply("Old reply.");
        retry.Baseline(old);
        ChatReplySnapshot wanted = Reply("Wanted reply.");
        retry.Observe(wanted, false);
        ChatReplySnapshot offeredReply = retry.Observe(wanted, false)!;
        Check(offeredReply == wanted, "The reply was not offered.");
        retry.Unoffer(offeredReply);
        for (int i = 0; i < 3; i++) Check(retry.Observe(old, false) == null, "The baseline reply was offered after an un-offer.");
        Check(retry.Observe(wanted, false) == null && retry.Observe(wanted, false) == wanted, "An un-offered reply was not offered again after two looks.");

        Check(ReplyCompletionTracker.Identity("a") == ReplyCompletionTracker.Identity("a") && ReplyCompletionTracker.Identity("a") != ReplyCompletionTracker.Identity("b"), "Reply identity is not stable.");
        string id = ReplyCompletionTracker.ReplyId("x");
        Check(id.StartsWith("uia-", StringComparison.Ordinal) && id.Length == 36 && id.Skip(4).All(Uri.IsHexDigit), "Reply id shape.");
    }
}
