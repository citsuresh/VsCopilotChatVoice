using System;
using System.Collections.Generic;
using System.Linq;
using VsCopilotChatVoice.Monitor;

// The chat monitor's pure parts: which transcript rows make up the last assistant reply, and when a finished reply is offered for
// reading, plus offscreen WPF peer extraction. No live chat, settings or speech are used.
internal static class ChatMonitorRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static ChatItemInfo Header(string name, object identity = null) => new ChatItemInfo(name, new string[0], 1, identity);
    private static ChatItemInfo Body(string text, object identity = null) => new ChatItemInfo(text, new[] { ChatTranscriptAnalyzer.BodyViewer }, 5, identity);
    private static ChatItemInfo Footer(object identity = null) => new ChatItemInfo("Copilot actions", new[] { ChatTranscriptAnalyzer.LikeButton }, 4, identity);
    private static ChatItemInfo Tool(object identity = null) => new ChatItemInfo("Ran a tool", new[] { "toolCallExpander" }, 6, identity);

    internal static int Run()
    {
        try
        {
            Analyzer();
            TranscriptBuffer();
            InitialReplyTurn();
            TranscriptInsertions();
            TranscriptDiagnostics();
            Tracker();
            CompletedReplyAdmission();
            assertions += ChatTranscriptReaderRegressionTests.Verify();
            Console.WriteLine("PASS: " + assertions + " chat monitor assertions; pure logic and offscreen WPF peers, no live chat or speech.");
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
        Check(reply.BodyIdentities.Count == 2 && reply.BodyIdentities[0] == done[3].Identity && reply.BodyIdentities[1] == done[5].Identity,
            "Assistant body identities were not retained with the selected reply.");
        Check(!reply.Text.Contains("Question"), "The user's question was part of the reply.");
        Check(reply.StreamText == "First paragraph.\n\nSecond paragraph.", "Streaming merged separate assistant bodies into a growing paragraph.");

        object assistant = new object(), bodyIdentity = new object(), toolIdentity = new object();
        ChatReplySnapshot toolBoundary = ChatTranscriptAnalyzer.LastReply(new[] { Header("GitHub Copilot", assistant),
            Body("The complete body.", bodyIdentity), Tool(toolIdentity), Footer() })!;
        Check(toolBoundary.StreamText == "The complete body.\n\n" && toolBoundary.Text == "The complete body." && !toolBoundary.HasNewBodyIdentity,
            "An identified following tool did not delimit streaming text independently of completion/freshness admission.");
        foreach (ChatItemInfo[] rows in new[]
        {
            new[] { Header("GitHub Copilot", assistant), Body("Still growing.", bodyIdentity), Footer() },
            new[] { Header("GitHub Copilot", assistant), Tool(toolIdentity), Body("Still growing.", bodyIdentity) },
            new[] { Header("GitHub Copilot", assistant), Body("Still growing.", bodyIdentity), Tool() },
            new[] { Header("GitHub Copilot", assistant), Body("Still growing."), Tool(toolIdentity) },
            new[] { Header("GitHub Copilot", assistant), Body("Still growing.", bodyIdentity),
                new ChatItemInfo("", Array.Empty<string>(), 5, new object()), Tool(toolIdentity) }
        })
            Check(ChatTranscriptAnalyzer.LastReply(rows)!.StreamText == "Still growing.",
                "A footer, preceding/unidentified tool or unrealized intervening row closed a growing assistant body.");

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

        // A prompt typed during a reply has no author header. Its row shows the hidden Pending label on screen only for a moment (the reader adds
        // the PendingVisible marker then); after that it looks like reply text, so its identity must be remembered.
        object promptIdentity = new object();
        ChatItemInfo PendingBody(string text, object identity) => new ChatItemInfo(text, new[] { ChatTranscriptAnalyzer.BodyViewer, ChatTranscriptAnalyzer.PendingVisibleMarker }, 5, identity);
        ChatReplySnapshot queued = ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Working on it"), Tool(),
            PendingBody("queued user prompt", promptIdentity) })!;
        Check(queued.Text == "Working on it" && queued.BodyCount == 1 && !queued.StreamText.Contains("queued"),
            "A pending prompt was counted as reply text: " + queued.Text);
        var remembered = new PendingPromptMemory();
        ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Working on it"), PendingBody("queued user prompt", promptIdentity) }, remembered);
        var afterPending = new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Working on it"), Body("queued user prompt", promptIdentity), Tool(), Body("Reply after") };
        Check(ChatTranscriptAnalyzer.LastReply(afterPending, remembered)!.Text == "Working on it\nReply after",
            "A prompt was read as reply text once its Pending label was gone.");
        // The chat replaces the row with a new item when it accepts the prompt (live log: five of six identities changed), so the text must match too.
        var replaced = new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Working on it"), Body("queued user prompt", new object()), Tool(), Body("Reply after") };
        Check(ChatTranscriptAnalyzer.LastReply(replaced, remembered)!.Text == "Working on it\nReply after",
            "A prompt whose row was replaced by a new item was read as reply text.");
        Check(ChatTranscriptAnalyzer.LastReply(afterPending)!.Text.Contains("queued user prompt"),
            "Control: without the remembered identity the prompt is indistinguishable from reply text.");
        var buffer = new ChatTranscriptBuffer();
        object user = new object(), header = new object(), body1 = new object(), body2 = new object();
        ChatItemInfo Row(string name, object identity, params string[] markers) => new ChatItemInfo(name, markers, markers.Length == 0 ? 1 : 5, identity);
        buffer.Observe(new[] { Row("Suresh", user), Row("Q", new object(), ChatTranscriptAnalyzer.BodyViewer), Row("GitHub Copilot", header), Row("Working on it", body1, ChatTranscriptAnalyzer.BodyViewer),
            Row("queued user prompt", promptIdentity, ChatTranscriptAnalyzer.BodyViewer, ChatTranscriptAnalyzer.PendingVisibleMarker) }, DateTime.UtcNow);
        ChatReplySnapshot bufferedLater = buffer.Observe(new[] { Row("Suresh", user), Row("Q", new object(), ChatTranscriptAnalyzer.BodyViewer), Row("GitHub Copilot", header), Row("Working on it", body1, ChatTranscriptAnalyzer.BodyViewer),
            Row("queued user prompt", promptIdentity, ChatTranscriptAnalyzer.BodyViewer), Row("Reply after", body2, ChatTranscriptAnalyzer.BodyViewer) }, DateTime.UtcNow)!;
        Check(bufferedLater.Text == "Working on it\nReply after" && bufferedLater.BodyCount == 2, "The transcript buffer forgot a pending prompt: " + bufferedLater.Text);
        Check(ChatTranscriptAnalyzer.LastReply(new[] { Header("Suresh"), Body("Q"), Header("GitHub Copilot"), Body("Pending"), Footer() })!.Text == "Pending",
            "A reply body saying Pending was dropped.");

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

    private static void TranscriptBuffer()
    {
        var buffer = new ChatTranscriptBuffer();
        DateTime now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        object header = new object(), first = new object(), second = new object(), third = new object(), footer = new object();
        Check(buffer.Observe(new[] { Body("Unidentified answer.", first) }, now) == null, "A headerless reply was guessed without a known turn.");
        Check(!buffer.ExtractionExpired(now.AddSeconds(19.999)) && buffer.ExtractionExpired(now.AddSeconds(20)), "Extraction loss did not expire at exactly twenty seconds.");
        ChatReplySnapshot initial = buffer.Observe(new[] { Header("GitHub Copilot", header), Body("First.", first), Body("Second part", second) }, now)!;
        Check(initial.Text == "First.\nSecond part" && buffer.Status == ChatTranscriptStatus.Current, "The initial known turn was not retained.");
        Check(!buffer.ExtractionExpired(now.AddHours(1)), "A valid extraction retained an old loss deadline.");
        ChatReplySnapshot recovered = buffer.Observe(new[] { Body("Second paragraph.", second), Body("Third paragraph.", third), Footer(footer) }, now.AddSeconds(1))!;
        Check(recovered.Text == "First.\nSecond paragraph.\nThird paragraph." && recovered.BodyCount == 3 && recovered.Finished,
            "A disappearing header/early body lost, duplicated or reordered reply paragraphs.");
        Check(buffer.Status == ChatTranscriptStatus.Recovered, "Recovery was not reported explicitly.");
        Check(buffer.Observe(new[] { Body("Third paragraph.", third), Footer(footer) }, now.AddSeconds(2))!.Text == recovered.Text,
            "Repeated prefix virtualization lost retained paragraphs.");

        Check(buffer.Observe(Array.Empty<ChatItemInfo>(), now.AddSeconds(3)) == null, "An empty extraction returned a stale cached reply.");
        Check(!buffer.ExtractionExpired(now.AddSeconds(22.999)) && buffer.ExtractionExpired(now.AddSeconds(23)), "The loss timer did not start at the first missing extraction.");
        Check(buffer.Observe(new[] { Body("Third paragraph.", third), Footer(footer) }, now.AddSeconds(24))!.Finished && !buffer.ExtractionExpired(now.AddHours(1)),
            "Identity-anchored recovery did not clear the extraction-loss timer.");
        Check(buffer.Observe(new[] { Body("First.", new object()), Body("Third paragraph.", new object()) }, now.AddSeconds(25)) == null,
            "Matching text on different item identities was stitched into the old turn.");
        Check(buffer.Observe(new[] { Body("Second paragraph.", second) }, now.AddSeconds(26)) == null, "A shorter earlier viewport was treated as the latest complete reply.");
        Check(buffer.Observe(new[] { Footer(footer), Body("Third paragraph.", third) }, now.AddSeconds(27)) == null, "Reordered rows were accepted as a known suffix.");
        buffer.Observe(new[] { Header("GitHub Copilot", header), Body("Third paragraph.", third), Footer(footer) }, now);
        Check(buffer.Observe(new[] { Body("Third paragraph.", third), Footer(footer), Footer(footer) }, now.AddSeconds(28)) == null &&
            buffer.Status == ChatTranscriptStatus.Untracked, "Duplicate item identities were accepted as a reliable anchor.");

        buffer.Observe(new[] { Header("GitHub Copilot", header), Body("First.", first) }, now);
        buffer.Reset();
        Check(!buffer.ExtractionExpired(now.AddHours(1)) && buffer.Observe(new[] { Body("First.", first) }, now) == null,
            "A reset/chat switch retained the previous turn or its extraction-loss timer.");
        buffer.Observe(new[] { Header("GitHub Copilot", header), Body("Old answer.", first) }, now);
        ChatReplySnapshot newer = buffer.Observe(new[] { Header("GitHub Copilot", new object()), Body("New answer.", second), Footer(footer) }, now)!;
        Check(newer.Text == "New answer." && buffer.Status == ChatTranscriptStatus.Current, "A new explicit assistant turn inherited the old prefix.");
        ChatReplySnapshot user = buffer.Observe(new[] { Body("New answer.", second), Footer(footer), Header("User", new object()), Body("Next question.", third) }, now)!;
        Check(user.Text == "New answer." && user.LaterTurns == 1 && !user.Finished, "A later user turn was read as an assistant continuation.");

        buffer.Reset();
        object oldHeader = new object(), oldBody = new object(), oldFooter = new object(), nextUser = new object(), nextQuestion = new object(), newHeader = new object(), newBody = new object(), newFooter = new object();
        buffer.Observe(new[] { Header("GitHub Copilot", oldHeader), Body("Old answer.", oldBody), Footer(oldFooter) }, now);
        ChatReplySnapshot stale = buffer.Observe(new[] { Body("Old answer.", oldBody), Footer(oldFooter), Header("User", nextUser), Body("Next question.", nextQuestion) }, now.AddSeconds(1))!;
        Check(stale.LaterTurns == 1 && !stale.HasNewBodyIdentity, "A retained pre-turn assistant body was treated as fresh after a new question.");
        Check(buffer.BeginReplyTurn(), "An identified user-turn boundary did not capture its row baseline.");
        var placeholder = new[] { Header("GitHub Copilot", newHeader), new ChatItemInfo("", Array.Empty<string>(), 5, newBody), Footer(newFooter) };
        Check(buffer.Observe(placeholder, now.AddSeconds(1.5))!.BodyCount == 0, "An unrealized body row was classified as assistant text.");
        ChatReplySnapshot fresh = buffer.Observe(new[] { Body("Old answer.", oldBody), Footer(oldFooter), Header("User", nextUser), Body("Next question.", nextQuestion),
            Header("GitHub Copilot", newHeader), Body("New answer.", newBody), Footer(newFooter) }, now.AddSeconds(2))!;
        Check(fresh.Text == "New answer." && fresh.HasNewBodyIdentity, "A newly identified assistant body was not admitted after the new question.");
        var finished = new[] { Header("GitHub Copilot", newHeader), Body("New answer.", newBody), Footer(newFooter) };
        var completion = new ReplyCompletionTracker();
        completion.Baseline(stale);
        for (int i = 0; i < 3; i++)
        {
            ChatReplySnapshot stable = buffer.Observe(finished, now.AddSeconds(3 + i))!;
            Check(stable.HasNewBodyIdentity, "A stable post-turn body became stale on a later poll.");
            Check(completion.Observe(stable, !stable.HasNewBodyIdentity) == (i == 1 ? stable : null), "The freshness gate did not permit exactly one stable delivery.");
        }
        ChatReplySnapshot reverted = buffer.Observe(new[] { Header("GitHub Copilot", oldHeader), Body("Old answer.", oldBody), Footer(oldFooter) }, now)!;
        Check(!reverted.HasNewBodyIdentity, "A previously admitted fresh body allowed an old body to pass the next snapshot.");
        Check(!buffer.Observe(new[] { Header("GitHub Copilot", newHeader), Body("Old answer.", oldBody), Body("New answer.", newBody) }, now)!.HasNewBodyIdentity,
            "A mixture of pre-turn and new bodies was admitted.");
        Check(!buffer.Observe(new[] { Header("GitHub Copilot", newHeader), Body("Unidentified."), Footer(newFooter) }, now)!.HasNewBodyIdentity,
            "A body with unknown identity was admitted.");
        Check(buffer.Observe(new[] { Header("GitHub Copilot", newHeader), Body("Old answer.", newBody), Footer(newFooter) }, now)!.HasNewBodyIdentity,
            "Fresh body admission incorrectly depended on different reply text.");
        buffer.Reset();
        Check(!buffer.BeginReplyTurn() && !buffer.Observe(finished, now)!.HasNewBodyIdentity, "A reset retained or fabricated a turn baseline.");

        buffer.Reset();
        Check(buffer.Observe(new[] { Header("GitHub Copilot"), Body("No stable identity.") }, now)!.Text == "No stable identity." &&
            buffer.Status == ChatTranscriptStatus.Untracked, "Ordinary extraction without identities stopped working or silently enabled recovery.");
        Check(buffer.Observe(new[] { Body("No stable identity.") }, now) == null, "Missing identities enabled headerless recovery.");
        buffer.Observe(new[] { Header("GitHub Copilot"), Body("Identified body.", first) }, now);
        Check(buffer.Observe(new[] { Body("Identified body grew.", first) }, now)!.Text == "Identified body grew.",
            "A known header without an identity prevented recovery anchored by an identified body.");

        var exactChars = new[] { Header("GitHub Copilot", header), Body(new string('x', ChatTranscriptBuffer.MaxChars - "GitHub Copilot".Length), first) };
        Check(buffer.Observe(exactChars, now) != null && buffer.Status == ChatTranscriptStatus.Current, "The exact character limit was rejected.");
        Check(buffer.Observe(new[] { exactChars[1] }, now) != null && buffer.Status == ChatTranscriptStatus.Recovered, "Recovery at the exact character limit failed.");
        var overChars = new[] { exactChars[0], Body(exactChars[1].Name + "x", first) };
        Check(buffer.Observe(overChars, now) != null && buffer.Status == ChatTranscriptStatus.LimitExceeded, "Oversize current text was lost or retained beyond the bound.");
        Check(buffer.Observe(new[] { overChars[1] }, now) == null, "An oversized turn remained cached.");
        var exactRows = new List<ChatItemInfo> { Header("GitHub Copilot", header) };
        exactRows.AddRange(Enumerable.Range(1, ChatTranscriptBuffer.MaxRows - 1).Select(i => Body("Row " + i, new object())));
        Check(buffer.Observe(exactRows, now) != null && buffer.Status == ChatTranscriptStatus.Current, "The exact row limit was rejected.");
        Check(buffer.Observe(new[] { exactRows.Last() }, now) != null && buffer.Status == ChatTranscriptStatus.Recovered, "Recovery at the exact row limit failed.");
        Check(buffer.Observe(new[] { exactRows.Last(), Body("Extra row", new object()) }, now) == null && buffer.Status == ChatTranscriptStatus.LimitExceeded,
            "Headerless recovery exceeded the row bound or returned stale text.");
    }

    private static void InitialReplyTurn()
    {
        DateTime now = new DateTime(2026, 12, 2, 14, 30, 0, DateTimeKind.Utc);
        object[] ids = Enumerable.Range(0, 8).Select(_ => new object()).ToArray();
        object[] baseline = ids.Take(3).ToArray();
        var firstReply = new[] { Header("User", ids[3]), Body("First question.", ids[4]),
            Header("GitHub Copilot", ids[5]), Body("First answer.", ids[6]), Footer(ids[7]) };
        var buffer = new ChatTranscriptBuffer();
        Check(buffer.Observe(new[] { Body("Old headerless answer.", ids[1]), Footer(ids[2]) }, now) == null,
            "The startup fixture unexpectedly had a recognized assistant turn.");
        Check(buffer.BaselineLogicalRows(baseline), "A complete logical baseline was unavailable for headerless startup.");
        ChatReplySnapshot reply = buffer.Observe(firstReply, now)!;
        Check(!reply.HasNewBodyIdentity && reply.PrecedingUserIdentities.SequenceEqual(new[] { ids[3], ids[4] }) && ReferenceEquals(reply.HeaderIdentity, ids[5]),
            "The first reply fabricated freshness or lost its preceding question/header identities.");
        Check(buffer.TryBeginInitialReplyTurn(reply, ids) && reply.HasNewBodyIdentity,
            "A newly appended question/answer after a headerless startup baseline could not begin the first turn.");
        Check(reply.HasFooter && CompletedReplyAdmissionPolicy.CanDeliver(false, true, reply.HasNewBodyIdentity),
            "A completed first reply with fresh identities was not eligible when responding was missed.");
        Check(!buffer.TryBeginInitialReplyTurn(reply, ids), "The initial-turn path armed the same turn twice.");
        var tracker = new ReplyCompletionTracker(3);
        tracker.Baseline(null);
        for (int i = 0; i < 4; i++)
        {
            ChatReplySnapshot current = buffer.Observe(firstReply, now.AddSeconds(i + 1))!;
            Check(current.HasNewBodyIdentity && tracker.Observe(current, false) == (i == 2 ? current : null),
                "First-reply completion lost freshness, skipped stable completion or offered twice.");
        }

        foreach (object[] invalid in new[]
        {
            ids.Skip(1).ToArray(),
            new[] { ids[1], ids[0] }.Concat(ids.Skip(2)).ToArray(),
            new[] { new object() }.Concat(ids.Skip(1)).ToArray(),
            ids.Concat(new[] { ids[0] }).ToArray(),
            ids.Concat(new object[] { null }).ToArray(),
            ids.Concat(new object[] { "text" }).ToArray(),
            ids.Concat(new object[] { 42 }).ToArray(),
            ids.Take(4).Concat(new[] { ids[5], ids[4] }).Concat(ids.Skip(6)).ToArray()
        })
        {
            buffer.Reset();
            buffer.BaselineLogicalRows(baseline);
            ChatReplySnapshot candidate = buffer.Observe(firstReply, now)!;
            Check(!buffer.TryBeginInitialReplyTurn(candidate, invalid) && !candidate.HasNewBodyIdentity,
                "Removed/reordered/replaced baseline rows, invalid identities or reordered question/answer rows armed a first reply.");
            Check(buffer.TryBeginInitialReplyTurn(candidate, ids), "A rejected observation destroyed a valid startup baseline.");
        }
        foreach (ChatItemInfo[] stale in new[]
        {
            new[] { Header("GitHub Copilot", ids[5]), Body("No question.", ids[6]), Footer(ids[7]) },
            new[] { Header("User", ids[0]), Body("Old question.", ids[1]), Header("GitHub Copilot", ids[5]), Body("Answer.", ids[6]) },
            new[] { Header("User", ids[3]), Body("Question.", ids[4]), Header("GitHub Copilot", ids[5]), Body("Old body.", ids[1]) },
            new[] { Header("User", ids[3]), Body("Question.", ids[4]), Header("GitHub Copilot"), Body("Answer.", ids[6]) },
            new[] { Header("User", ids[3]), Body("Question.", ids[4]), Header("GitHub Copilot", ids[5]), Body("Unknown body.") },
            new[] { Header("User", ids[3]), Body("Question.", ids[4]), Header("GitHub Copilot", ids[5]) }
        })
        {
            buffer.Reset();
            buffer.BaselineLogicalRows(baseline);
            ChatReplySnapshot candidate = buffer.Observe(stale, now)!;
            Check(!buffer.TryBeginInitialReplyTurn(candidate, ids) && !candidate.HasNewBodyIdentity,
                "An absent/old question, old body, missing header/body identity or empty answer armed startup delivery.");
        }
        buffer.Reset();
        buffer.BaselineLogicalRows(ids.Take(5).ToArray());
        Check(!buffer.TryBeginInitialReplyTurn(buffer.Observe(firstReply, now)!, ids), "A question already present at baseline armed delivery.");
        buffer.Reset();
        buffer.BaselineLogicalRows(baseline);
        ChatReplySnapshot oversized = buffer.Observe(new[] { firstReply[0], firstReply[1], firstReply[2],
            Body(new string('x', ChatTranscriptBuffer.MaxChars + 1), ids[6]), firstReply[4] }, now)!;
        Check(buffer.Status == ChatTranscriptStatus.LimitExceeded && !buffer.TryBeginInitialReplyTurn(oversized, ids) && !oversized.HasNewBodyIdentity,
            "Initial-turn admission bypassed the transcript character limit.");
        buffer.Reset();
        Check(!buffer.TryBeginInitialReplyTurn(buffer.Observe(firstReply, now)!, ids), "Chat reset retained a startup baseline.");
        Check(buffer.BaselineLogicalRows(Array.Empty<object>()) && buffer.TryBeginInitialReplyTurn(buffer.Observe(firstReply, now)!, ids),
            "The first question in a genuinely empty logical transcript was blocked.");
        foreach (object[] invalid in new[] { null, new object[] { null }, new object[] { "text" }, new object[] { 1 },
            new[] { ids[0], ids[0] }, Enumerable.Range(0, ChatTranscriptBuffer.MaxRows + 1).Select(_ => new object()).ToArray() })
            Check(!buffer.BaselineLogicalRows(invalid), "An unsupported or oversized logical baseline was accepted.");
        Check(buffer.BaselineLogicalRows(Enumerable.Range(0, ChatTranscriptBuffer.MaxRows).Select(_ => new object()).ToArray()),
            "The exact logical baseline row limit was rejected.");
    }

    private static void TranscriptInsertions()
    {
        var buffer = new ChatTranscriptBuffer();
        DateTime now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        object[] ids = Enumerable.Range(0, 11).Select(_ => new object()).ToArray();
        var initial = new[] { Header("GitHub Copilot", ids[0]), Tool(ids[1]), Body("First.", ids[2]), Tool(ids[3]),
            Body("Second.", ids[4]), Tool(ids[5]), Body("Third.", ids[6]), Footer(ids[7]) };
        var inserted = new[] { initial[4], initial[5], initial[6], Tool(ids[8]), Body("Fourth.", ids[9]), initial[7] };
        buffer.Observe(initial, now);
        ChatReplySnapshot reply = buffer.Observe(inserted, now.AddSeconds(1));
        Check(reply != null && reply.Text == "First.\nSecond.\nThird.\nFourth." && reply.BodyCount == 4 && reply.ToolItems == 4 && reply.Finished,
            "New tool/body rows before the retained footer interrupted recovery.");
        Check(buffer.Status == ChatTranscriptStatus.Recovered && buffer.RecoveryDetail.Contains("overlap=4 matched=4") &&
            buffer.RecoveryDetail.EndsWith("anchors=4,5,6,-1,-1,7", StringComparison.Ordinal), "Ordered recovery lost the measured insertion/overlap diagnostics.");
        Check(buffer.Observe(inserted, now.AddSeconds(2))!.Text == reply.Text, "Repeated inserted rows duplicated or lost the known prefix.");
        ChatReplySnapshot grown = buffer.Observe(new[] { inserted[3], inserted[4], Body("Fifth.", ids[10]), initial[7] }, now.AddSeconds(3))!;
        Check(grown.Text == "First.\nSecond.\nThird.\nFourth.\nFifth." && grown.BodyCount == 5 && grown.Finished,
            "Further insertion plus prefix virtualization dropped or reordered a paragraph.");
        Check(!buffer.ExtractionExpired(now.AddHours(1)), "Successful inserted-row recovery retained an extraction-loss deadline.");

        var refused = new[]
        {
            new[] { initial[4], initial[5], inserted[3], inserted[4], initial[7] },
            new[] { initial[4], initial[6], initial[5], inserted[3], initial[7] },
            new[] { initial[4], initial[2], initial[5], initial[6], initial[7] },
            new[] { inserted[3], initial[4], initial[5], initial[6], initial[7] },
            new[] { initial[4], initial[5], initial[6], Tool(), initial[7] },
            new[] { initial[4], inserted[3], initial[5], inserted[3], initial[6], initial[7] }
        };
        for (int i = 0; i < refused.Length; i++)
        {
            buffer.Reset();
            buffer.Observe(initial, now);
            Check(buffer.Observe(refused[i], now.AddSeconds(1)) == null, "Unsafe inserted-row recovery was accepted, case " + i + ".");
            Check(buffer.ExtractionExpired(now.AddSeconds(21)), "Rejected inserted rows did not retain the extraction-loss deadline, case " + i + ".");
        }

        buffer.Observe(initial, now);
        ChatReplySnapshot user = buffer.Observe(new[] { initial[4], initial[5], initial[6], Header("Restore Checkpoint", new object()),
            Body("Next question must not be read.", new object()), initial[7] }, now)!;
        Check(user.Text == "First.\nSecond.\nThird." && user.LaterTurns == 1 && !user.Finished,
            "An inserted user-turn boundary was merged into assistant speech.");

        var exactRows = new List<ChatItemInfo> { initial[0] };
        exactRows.AddRange(Enumerable.Range(1, ChatTranscriptBuffer.MaxRows - 2).Select(i => Body("Row " + i, new object())));
        exactRows.Add(initial[7]);
        buffer.Observe(exactRows, now);
        Check(buffer.Observe(new[] { exactRows[exactRows.Count - 2], inserted[4], initial[7] }, now) == null &&
            buffer.Status == ChatTranscriptStatus.LimitExceeded, "Inserted rows bypassed the retained-row bound.");
        Check(buffer.Observe(new[] { initial[7] }, now) == null, "An over-limit inserted transcript remained cached.");
        buffer.Observe(new[] { initial[0], Body(new string('x', ChatTranscriptBuffer.MaxChars - initial[0].Name.Length - initial[7].Name.Length), ids[2]), initial[7] }, now);
        Check(buffer.Observe(new[] { Body(new string('x', ChatTranscriptBuffer.MaxChars - initial[0].Name.Length - initial[7].Name.Length), ids[2]),
            Body("x", ids[9]), initial[7] }, now) == null && buffer.Status == ChatTranscriptStatus.LimitExceeded,
            "Inserted rows bypassed the retained-character bound.");
    }

    private static void TranscriptDiagnostics()
    {
        var buffer = new ChatTranscriptBuffer();
        DateTime now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        object header = new object(), first = new object(), second = new object(), unknown = new object();
        var initial = new[] { Header("GitHub Copilot", header), Body("Private first.", first), Body("Private second.", second) };
        void Seed() => buffer.Observe(initial, now);
        void Reason(string expected) => Check(buffer.RecoveryDetail.StartsWith("reason=" + expected + " ", StringComparison.Ordinal), "Wrong recovery diagnostic: " + buffer.RecoveryDetail);

        Check(buffer.RecoveryDetail.Length == 0, "A new buffer exposed stale diagnostics.");
        buffer.Observe(Array.Empty<ChatItemInfo>(), now);
        Reason("Empty");
        Check(buffer.RecoveryDetail == "reason=Empty cache=0 anchor=-1 overlap=0 matched=0 sample=0 ids=0 known=0 anchors=none", "Empty diagnostic shape changed.");
        buffer.Observe(new[] { Body("Private.", unknown) }, now);
        Reason("NoRetainedRows");
        Seed();
        Reason("Current");
        buffer.Observe(new[] { Body("Private.", unknown), Body("Private second.", second) }, now);
        Reason("NoOverlap");
        Check(buffer.RecoveryDetail.EndsWith("sample=2 ids=2 known=1 anchors=-1,2", StringComparison.Ordinal), "A later known anchor was not distinguished from a new first row.");
        buffer.Observe(new[] { Body("Private."), Body("Private second.", second) }, now);
        Reason("MissingFirstIdentity");
        Check(buffer.RecoveryDetail.EndsWith("sample=2 ids=1 known=1 anchors=-2,2", StringComparison.Ordinal), "A missing identity was conflated with a new identity.");
        buffer.Observe(new[] { Body("Private first.", first) }, now);
        Reason("IncompleteSuffix");
        Check(buffer.RecoveryDetail.Contains("cache=3 anchor=1 overlap=2 matched=0"), "Incomplete suffix counts were incorrect.");
        buffer.Observe(new[] { Body("Private first.", first), Body("Private second.") }, now);
        Reason("MissingOverlapIdentity");
        Check(buffer.RecoveryDetail.Contains("overlap=2 matched=1"), "The missing overlap identity offset was not recorded.");
        buffer.Observe(new[] { Body("Private first.", first), Body("Replacement.", unknown) }, now);
        Reason("OverlapMismatch");
        Check(buffer.RecoveryDetail.Contains("overlap=2 matched=1"), "The first changed overlap offset was not recorded.");
        buffer.Observe(new[] { Body("Private second grew.", second) }, now);
        Reason("Recovered");
        Check(buffer.RecoveryDetail.Contains("cache=3 anchor=2 overlap=1 matched=1"), "Recovery lost its pre-observation cache counts.");
        Check(!buffer.RecoveryDetail.Contains("Private") && !buffer.RecoveryDetail.Contains("Replacement"), "Diagnostics leaked reply text.");
        Seed();
        buffer.Observe(new[] { Body("Private first.", first), Body("Private second.", second), Body("Duplicate.", second) }, now);
        Reason("DuplicateIdentity");
        Check(buffer.Status == ChatTranscriptStatus.Untracked, "Diagnostics changed duplicate-identity rejection.");
        buffer.Observe(new[] { Header("GitHub Copilot"), Body("No identity.") }, now);
        Reason("NoIdentities");
        buffer.Observe(new[] { initial[0], Body(new string('x', ChatTranscriptBuffer.MaxChars), first) }, now);
        Reason("LimitExceeded");
        Seed();
        Check(buffer.Observe(new[] { Body("Repurposed header.", header), initial[1], initial[2] }, now) == null,
            "Diagnostic code guessed a role after a cached header changed classification.");
        Reason("UnclassifiedRecovery");
        buffer.Reset();
        var many = Enumerable.Range(0, 20).Select(i => Body("Private.", new object())).ToList();
        buffer.Observe(many, now);
        Check(buffer.RecoveryDetail.EndsWith("sample=8 ids=8 known=0 anchors=-1,-1,-1,-1,-1,-1,-1,-1", StringComparison.Ordinal), "Identity diagnostics exceeded eight sampled rows.");
        buffer.Reset();
        Check(buffer.RecoveryDetail.Length == 0 && !buffer.ExtractionExpired(now.AddHours(1)), "Reset retained diagnostics or changed the extraction-loss timer.");
    }

    private static ChatReplySnapshot Reply(string text, bool footer = true, int later = 0) =>
        new ChatReplySnapshot { Text = text, HasFooter = footer, LaterTurns = later, BodyCount = 1 };

    private static void CompletedReplyAdmission()
    {
        Check(CompletedReplyAdmissionPolicy.CanDeliver(true, false, false), "An observed responding state did not permit completion delivery.");
        Check(CompletedReplyAdmissionPolicy.CanDeliver(false, true, true), "A confirmed fresh turn did not permit a fast completed reply.");
        Check(!CompletedReplyAdmissionPolicy.CanDeliver(false, true, false), "A turn without a fresh assistant body was delivered.");
        Check(!CompletedReplyAdmissionPolicy.CanDeliver(false, false, true), "A fresh body without a confirmed new turn was delivered.");
    }

    private static void Tracker()
    {
        var tracker = new ReplyCompletionTracker();
        ChatReplySnapshot existing = Reply("Already on screen.");
        tracker.Baseline(existing);
        for (int i = 0; i < 5; i++) Check(tracker.Observe(existing, false) == null, "The reply on screen at the start was offered.");

        ChatReplySnapshot fresh = Reply("A new answer.");
        Check(tracker.Observe(fresh, false) == null, "A reply was offered on its first look.");
        Check(tracker.Observe(fresh, false) == fresh, "A stable finished reply was not offered on its second look.");
        tracker.Baseline(existing);
        tracker.BeginNewTurn();
        ChatReplySnapshot identicalFastReply = Reply(existing.Text);
        Check(tracker.Observe(identicalFastReply, false) == null && tracker.Observe(identicalFastReply, false) == identicalFastReply,
            "An identical completed reply from a confirmed fast new turn was suppressed as the startup baseline.");
        for (int i = 0; i < 5; i++) Check(tracker.Observe(identicalFastReply, false) == null, "A reply was offered twice.");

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
