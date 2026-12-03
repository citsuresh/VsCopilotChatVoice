using System;
using System.Collections.Generic;
using System.Linq;
using ReadAlongTrial;
using VsCopilotChatVoice.Monitor;

// Streamed read aloud, pure parts: which blocks of a reply that is still being written may be read now, and the bounded registry the Reader
// takes appended blocks from. Text only; no UI, speech or chat.
internal static class ReplyStreamRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    internal static int Run()
    {
        try
        {
            Planner();
            Sentences();
            DelimitedBodies();
            Registry();
            ReceiptTimes();
            HeaderLoss();
            InsertedRows();
            Console.WriteLine("PASS: reply streaming, " + assertions + " assertions; text only, no UI or speech.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
    }

    private static ReplyStreamStep Next(List<ReplyBlock> sent, string text, bool final, out ReplyBlock[] add) =>
        ReplyStreamPlanner.Next(sent, text, final, out add);

    private static void Planner()
    {
        var sent = new List<ReplyBlock>();
        ReplyBlock[] add;
        // One paragraph still being written: nothing is read yet.
        Check(Next(sent, "Here is the first paragraph that is still being wri", false, out add) == ReplyStreamStep.Nothing && add.Length == 0,
            "A half-written only paragraph was handed over.");
        // The first paragraph is finished once the next one starts.
        Check(Next(sent, "Here is the first paragraph.\n\nSecond one is sta", false, out add) == ReplyStreamStep.Append && add.Length == 1 &&
            add[0].Id == "b1" && add[0].Text == "Here is the first paragraph.", "A finished first paragraph was not handed over.");
        sent.AddRange(add);
        Check(Next(sent, "Here is the first paragraph.\n\nSecond one is starting now", false, out add) == ReplyStreamStep.Nothing,
            "The growing last paragraph was handed over.");
        // A list: each finished item goes out, the last item waits.
        string list = "Here is the first paragraph.\n\nSecond one.\n\n- item one\n- item two\n- item thr";
        Check(Next(sent, list, false, out add) == ReplyStreamStep.Append && add.Select(b => b.Text).SequenceEqual(new[] { "Second one.", "item one", "item two" }) &&
            add.Select(b => b.Id).SequenceEqual(new[] { "b2", "b3", "b4" }), "List items were not handed over in order with the last one held back.");
        sent.AddRange(add);
        // At the end, the held-back block is handed over.
        Check(Next(sent, list + "ee.", true, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Text == "item three." && add[0].Kind == "bullet",
            "The last block was not handed over when the reply finished.");
        sent.AddRange(add);
        Check(Next(sent, list + "ee.", true, out add) == ReplyStreamStep.Nothing, "A finished reply handed blocks over twice.");
        // An earlier block that changes is a mismatch, never a silent re-read.
        Check(Next(sent, "Here is the FIRST paragraph.\n\nSecond one.\n\n- item one\n- item two\n- item three.", true, out add) == ReplyStreamStep.Mismatch,
            "A changed earlier block was not reported.");
        // A reply that shrinks below what was handed over is a mismatch only at the end.
        var two = new List<ReplyBlock>(sent.Take(2));
        Check(Next(two, "Here is the first paragraph.", false, out add) == ReplyStreamStep.Nothing, "A transient shorter view was treated as final.");
        Check(Next(two, "Here is the first paragraph.", true, out add) == ReplyStreamStep.Mismatch, "A finished reply shorter than what was read was accepted.");
        // Code is never read and does not hold up the paragraphs before it.
        var code = new List<ReplyBlock>();
        Check(Next(code, "Intro line.\n\n```csharp\nvar x = 1;\n", false, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Text == "Intro line.",
            "The paragraph before an open code block was not handed over.");
        code.AddRange(add);
        Check(Next(code, "Intro line.\n\n```csharp\nvar x = 1;\n```\n\nAfter code.", true, out add) == ReplyStreamStep.Append &&
            add.Select(b => b.Text).SequenceEqual(new[] { "Code block omitted.", "After code." }), "The code note and the following paragraph were not handed over.");
        // The block limit: the last slot (the truncation note) is only filled when the reply is finished.
        string many = string.Join("\n\n", Enumerable.Range(1, ReplyBlockConverter.MaxBlocks + 5).Select(i => "Paragraph " + i + "."));
        var big = new List<ReplyBlock>();
        Check(Next(big, many, false, out add) == ReplyStreamStep.Append && add.Length == ReplyBlockConverter.MaxBlocks - 1, "Streaming filled the truncation slot early.");
        big.AddRange(add);
        Check(Next(big, many, true, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Text == ReplyBlockConverter.TruncationNote,
            "The truncation note was not added at the end.");
        Check(Next(new List<ReplyBlock>(), "", true, out add) == ReplyStreamStep.Nothing && Next(new List<ReplyBlock>(), "", false, out add) == ReplyStreamStep.Nothing,
            "Empty text produced blocks.");
    }

    private static void Sentences()
    {
        const string first = "The first sentence is ready.";
        const string second = "The second sentence is ready.";
        var sent = new List<ReplyBlock>();
        ReplyStreamStep Plan(string text, bool final, out ReplyBlock[] add) =>
            ReplyStreamPlanner.Next(sent, text, final, out add, sentenceChunks: true);

        Check(Plan(first, false, out ReplyBlock[] add) == ReplyStreamStep.Nothing && add.Length == 0,
            "Sentence-ending punctuation alone released the final fragment.");
        Check(Plan(first + " Ne", false, out add) == ReplyStreamStep.Nothing, "An incomplete following word released a sentence.");
        string growing = first + " The second sentence is growing";
        Check(Plan(growing, false, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Text == first && add[0].Id == "b1",
            "An eligible sentence in the first paragraph did not become available before a second paragraph.");
        ReplyBlock[] candidate = add;
        Check(ReplyStreamPlanner.StablePrefix(Array.Empty<ReplyBlock>(), candidate) == 0,
            "A first observation was treated as stable.");
        Check(Plan(growing + " more", false, out add) == ReplyStreamStep.Append && ReplyStreamPlanner.StablePrefix(candidate, add) == 1,
            "Growth of the uncommitted tail invalidated the stable candidate.");
        sent.AddRange(add);
        Check(Plan(growing + " more", false, out add) == ReplyStreamStep.Nothing, "A committed sentence was offered twice.");
        Check(Plan(first + " " + second + " Another sentence is growing", false, out add) == ReplyStreamStep.Append &&
            add.Length == 1 && add[0].Id == "b2" && add[0].Text == second, "The next stable sentence lost its prefix cursor or identity.");
        sent.AddRange(add);
        string finalText = first + " " + second + " Final unfinished tail";
        Check(Plan(finalText, true, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Id == "b3" && add[0].Text == "Final unfinished tail",
            "Finalization replayed sentences or dropped the final fragment.");
        sent.AddRange(add);
        Check(Plan(finalText, true, out add) == ReplyStreamStep.Nothing, "Sentence finalization appended the same text twice.");
        Check(Plan(finalText.Replace("first", "changed"), true, out add) == ReplyStreamStep.Mismatch && add.Length == 0,
            "A change to committed sentence text did not fail closed.");
        Check(Plan(first, true, out add) == ReplyStreamStep.Mismatch, "A shortened final sentence stream was accepted.");
        Check(ReplyBlockConverter.Convert(growing).Length == 1, "The streaming trial changed ordinary paragraph conversion.");

        foreach (string guarded in new[]
        {
            "Use **the emphasized sentence. Another sentence is growing",
            "Use [the linked sentence. Another sentence is growing",
            "Use `the inline code sentence. Another sentence is growing",
            "Use https://example.test. Another sentence is growing",
            "The answer is (not finalized. Another sentence is growing",
            "The value is 1.2. Another sentence is growing",
            "You should consult Dr. Another sentence is growing",
            "The explanation trails off... Another sentence is growing",
            "- The bullet sentence is ready. Another sentence is growing",
            "1. The step sentence is ready. Another sentence is growing",
            "# The heading sentence is ready. Another sentence is growing",
            "```csharp\nThe code sentence is ready. Another sentence is growing\n"
        })
        {
            Check(ReplyStreamPlanner.Next(Array.Empty<ReplyBlock>(), guarded, false, out add, sentenceChunks: true) == ReplyStreamStep.Nothing && add.Length == 0,
                "Ambiguous or structured text was split early: " + guarded);
        }

        string markedTail = first + " The remaining **formatted text is growing";
        Check(ReplyStreamPlanner.Next(Array.Empty<ReplyBlock>(), markedTail, false, out add, sentenceChunks: true) == ReplyStreamStep.Append &&
            add.Length == 1 && add[0].Text == first, "Later markup changed an already safe plain-prose prefix.");
        var changed = new[] { new ReplyBlock { Id = candidate[0].Id, Kind = candidate[0].Kind, Text = "Changed candidate." } };
        Check(ReplyStreamPlanner.StablePrefix(candidate, changed) == 0, "A changed candidate passed the consecutive-observation guard.");
        Check(ReplyStreamPlanner.StablePrefix(candidate, candidate.Concat(changed).ToArray()) == 1,
            "A growing candidate list lost its already stable prefix.");

        sent.Clear();
        string many = string.Join(" ", Enumerable.Range(1, ReplyBlockConverter.MaxBlocks + 5).Select(i => "Sentence number " + i + " is ready."));
        Check(Plan(many, false, out add) == ReplyStreamStep.Append && add.Length == ReplyBlockConverter.MaxBlocks - 1,
            "Sentence streaming did not reserve the final truncation slot.");
        sent.AddRange(add);
        Check(Plan(many, true, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Text == ReplyBlockConverter.TruncationNote,
            "Sentence capacity overflow lost the visible truncation note.");
        sent.AddRange(add);
        Check(sent.Select(block => block.Id).Distinct().Count() == sent.Count && Plan(many, true, out add) == ReplyStreamStep.Nothing,
            "Sentence truncation produced duplicate identities or replay.");
    }

    private static void DelimitedBodies()
    {
        const string first = "The **formatted** paragraph contains `code` and a [link](https://example.test).";
        string clean = ReplyBlockConverter.Convert(first)[0].Text;
        foreach (string boundary in new[] { "\n\n", "\r\n\r\n", "\n \t\n", "\r\r" })
        {
            Check(ReplyStreamPlanner.Next(Array.Empty<ReplyBlock>(), first + boundary, false, out ReplyBlock[] add, sentenceChunks: true) == ReplyStreamStep.Append &&
                add.Length == 1 && add[0].Text == clean, "A delimited formatted paragraph was held until the next block started.");
            Check(ReplyStreamPlanner.Next(Array.Empty<ReplyBlock>(), first + boundary, false, out add) == ReplyStreamStep.Nothing,
                "Explicit boundary release changed the default paragraph planner.");
        }
        foreach (string unfinished in new[] { "", "\n", "\r\n", "   ", "\n \t" })
            Check(ReplyStreamPlanner.Next(Array.Empty<ReplyBlock>(), first + unfinished, false, out _, sentenceChunks: true) == ReplyStreamStep.Nothing,
                "Whitespace or a single trailing newline released an unfinished paragraph.");

        object header = new object(), body = new object(), tool = new object(), second = new object();
        ChatItemInfo Header() => new ChatItemInfo("GitHub Copilot", Array.Empty<string>(), 1, header);
        ChatItemInfo Body(string text, object identity) => new ChatItemInfo(text, new[] { ChatTranscriptAnalyzer.BodyViewer }, 5, identity);
        ChatItemInfo Tool() => new ChatItemInfo("Tool", new[] { "toolCallExpander" }, 6, tool);
        var buffer = new ChatTranscriptBuffer();
        var sent = new List<ReplyBlock>();
        DateTime now = new DateTime(2026, 12, 1, 10, 6, 28, DateTimeKind.Utc);
        ChatReplySnapshot beforeTool = buffer.Observe(new[] { Header(), Body(first, body) }, now)!;
        Check(ReplyStreamPlanner.Next(sent, beforeTool.StreamText, false, out _, sentenceChunks: true) == ReplyStreamStep.Nothing,
            "An open formatted body was released before the following tool appeared.");
        ChatReplySnapshot atTool = buffer.Observe(new[] { Header(), Body(first, body), Tool() }, now.AddMilliseconds(100))!;
        Check(ReplyStreamPlanner.Next(sent, atTool.StreamText, false, out ReplyBlock[] candidate, sentenceChunks: true) == ReplyStreamStep.Append &&
            candidate.Length == 1 && candidate[0].Text == clean && ReplyStreamPlanner.StablePrefix(Array.Empty<ReplyBlock>(), candidate) == 0,
            "A tool boundary failed to propose exactly one completed body, or bypassed candidate stability.");
        ChatReplySnapshot repeat = buffer.Observe(new[] { Body(first, body), Tool() }, now.AddMilliseconds(200))!;
        ReplyStreamStep repeated = ReplyStreamPlanner.Next(sent, repeat.StreamText, false, out ReplyBlock[] stable, sentenceChunks: true);
        Check(buffer.Status == ChatTranscriptStatus.Recovered && repeated == ReplyStreamStep.Append &&
            ReplyStreamPlanner.StablePrefix(candidate, stable) == 1, "Recovered tool-boundary text did not retain its stable candidate.");
        sent.AddRange(stable);
        Check(ReplyStreamPlanner.Next(sent, repeat.StreamText, false, out _, sentenceChunks: true) == ReplyStreamStep.Nothing,
            "A tool pause replayed the already admitted body.");
        Check(ReplyStreamPlanner.Next(sent, first.Replace("formatted", "changed"), false, out _, sentenceChunks: true) == ReplyStreamStep.Mismatch,
            "A changed committed last block escaped validation when its closing delimiter disappeared.");

        const string tail = "The next paragraph is still growing";
        ChatReplySnapshot growing = buffer.Observe(new[] { Body(first, body), Tool(), Body(tail, second) }, now.AddSeconds(8))!;
        Check(ReplyStreamPlanner.Next(sent, growing.StreamText, false, out _, sentenceChunks: true) == ReplyStreamStep.Nothing,
            "The next body replayed the tool-closed prefix or released its unfinished tail.");
        ChatReplySnapshot final = buffer.Observe(new[] { Body(first, body), Tool(), Body(tail + ".", second) }, now.AddSeconds(9))!;
        Check(ReplyStreamPlanner.Next(sent, final.StreamText, true, out ReplyBlock[] remaining, sentenceChunks: true) == ReplyStreamStep.Append &&
            remaining.Length == 1 && remaining[0].Id == "b2" && remaining[0].Text == tail + ".",
            "Finalization changed canonical body boundaries or dropped the remaining paragraph.");
        sent.AddRange(remaining);
        Check(ReplyStreamPlanner.Next(sent, final.StreamText, true, out _, sentenceChunks: true) == ReplyStreamStep.Nothing,
            "Finalizing a tool-delimited stream replayed paragraphs.");
        Check(ReplyStreamPlanner.Next(Array.Empty<ReplyBlock>(), final.Text, true, out ReplyBlock[] ordinary) == ReplyStreamStep.Append && ordinary.Length == 1,
            "Stream-only body boundaries changed ordinary completed-reply conversion.");

        string many = string.Join("\n\n", Enumerable.Range(1, ReplyBlockConverter.MaxBlocks + 5).Select(i => "Paragraph " + i + ".")) + "\n\n";
        sent.Clear();
        Check(ReplyStreamPlanner.Next(sent, many, false, out ReplyBlock[] bounded, sentenceChunks: true) == ReplyStreamStep.Append &&
            bounded.Length == ReplyBlockConverter.MaxBlocks - 1 && bounded.All(block => block.Text != ReplyBlockConverter.TruncationNote),
            "Completed-body boundaries consumed the reserved truncation slot early.");
        sent.AddRange(bounded);
        Check(ReplyStreamPlanner.Next(sent, many, true, out remaining, sentenceChunks: true) == ReplyStreamStep.Append &&
            remaining.Length == 1 && remaining[0].Text == ReplyBlockConverter.TruncationNote,
            "Completed-body finalization omitted the truncation warning.");
    }

    private static void HeaderLoss()
    {
        var buffer = new ChatTranscriptBuffer();
        var registry = new ReplyStreamRegistry();
        var sent = new List<ReplyBlock>();
        object header = new object(), body = new object(), footer = new object();
        ChatItemInfo Body(string text) => new ChatItemInfo(text, new[] { ChatTranscriptAnalyzer.BodyViewer }, 5, body);
        DateTime now = DateTime.UtcNow;
        ChatReplySnapshot initial = buffer.Observe(new[] { new ChatItemInfo("GitHub Copilot", Array.Empty<string>(), 1, header), Body("First paragraph.\n\nSecond is growing") }, now)!;
        Check(Next(sent, initial.Text, false, out ReplyBlock[] add) == ReplyStreamStep.Append && add.Length == 1, "The initial paragraph was not streamed.");
        sent.AddRange(add);
        registry.Open("recover");
        Check(buffer.Observe(Array.Empty<ChatItemInfo>(), now.AddSeconds(1)) == null, "Missing extraction was replaced by a stale complete reply.");
        ChatReplySnapshot final = buffer.Observe(new[] { Body("First paragraph.\n\nSecond paragraph.\n\nFinal paragraph."),
            new ChatItemInfo("Actions", new[] { ChatTranscriptAnalyzer.LikeButton }, 4, footer) }, now.AddSeconds(2))!;
        var tracker = new ReplyCompletionTracker(3);
        Check(tracker.Observe(final, true) == null && tracker.Observe(final, false) == null && tracker.Observe(final, false) == null &&
            tracker.Observe(final, false) == final, "Recovered completion did not wait for idle and three stable looks.");
        Check(Next(sent, final.Text, true, out add) == ReplyStreamStep.Append && add.Select(block => block.Text).SequenceEqual(new[] { "Second paragraph.", "Final paragraph." }),
            "Header loss dropped the final paragraphs or replayed the already streamed paragraph.");
        Check(registry.Append("recover", add), "Recovered final paragraphs could not be appended.");
        sent.AddRange(add);
        registry.Close("recover");
        Check(registry.TryGet("recover", out IReadOnlyList<ReceivedReplyBlock> appended, out bool closed) && closed && appended.Count == 2 &&
            sent.Select(block => block.Id).SequenceEqual(new[] { "b1", "b2", "b3" }), "The recovered stream was not closed with exactly the remaining blocks.");
        Check(tracker.Observe(final, false) == null && Next(sent, final.Text, true, out add) == ReplyStreamStep.Nothing, "The recovered reply was offered or appended twice.");
        ChatReplySnapshot changed = buffer.Observe(new[] { Body("CHANGED first paragraph.\n\nSecond paragraph.\n\nFinal paragraph."),
            new ChatItemInfo("Actions", new[] { ChatTranscriptAnalyzer.LikeButton }, 4, footer) }, now)!;
        Check(Next(sent, changed.Text, true, out add) == ReplyStreamStep.Mismatch, "Identity recovery hid a changed already-spoken paragraph.");
    }

    private static void InsertedRows()
    {
        var buffer = new ChatTranscriptBuffer();
        var registry = new ReplyStreamRegistry();
        var sent = new List<ReplyBlock>();
        object[] ids = Enumerable.Range(0, 10).Select(_ => new object()).ToArray();
        ChatItemInfo Body(string text, int id) => new ChatItemInfo(text, new[] { ChatTranscriptAnalyzer.BodyViewer }, 5, ids[id]);
        ChatItemInfo Tool(int id) => new ChatItemInfo("Tool", new[] { "toolCallExpander" }, 6, ids[id]);
        var initial = new[] { new ChatItemInfo("GitHub Copilot", Array.Empty<string>(), 1, ids[0]), Tool(1), Body("First paragraph.\n\n", 2),
            Tool(3), Body("Second paragraph.\n\n", 4), Tool(5), Body("Third paragraph.\n\nFourth is growing", 6),
            new ChatItemInfo("Actions", new[] { ChatTranscriptAnalyzer.LikeButton }, 4, ids[7]) };
        DateTime now = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        ChatReplySnapshot first = buffer.Observe(initial, now)!;
        Check(Next(sent, first.Text, false, out ReplyBlock[] add) == ReplyStreamStep.Append && add.Length == 3,
            "The insertion fixture did not stream its first three stable paragraphs.");
        sent.AddRange(add);
        registry.Open("insertions");
        var tail = new[] { initial[4], initial[5], Body("Third paragraph.\n\n", 6), Tool(8),
            Body("Fourth paragraph.\n\nLast paragraph is growing", 9), initial[7] };
        ChatReplySnapshot growing = buffer.Observe(tail, now.AddSeconds(1));
        Check(growing != null && buffer.Status == ChatTranscriptStatus.Recovered, "The measured inserted-row tail was unavailable to streaming.");
        Check(Next(sent, growing.Text, false, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Text == "Fourth paragraph.",
            "An inserted paragraph was delayed until completion, replayed the prefix or exposed the unfinished last paragraph.");
        Check(registry.Append("insertions", add), "The inserted stable paragraph was not admitted to the Reader stream.");
        sent.AddRange(add);
        ChatReplySnapshot repeated = buffer.Observe(tail, now.AddSeconds(2))!;
        Check(Next(sent, repeated.Text, false, out add) == ReplyStreamStep.Nothing && add.Length == 0, "The inserted paragraph was streamed twice.");
        tail[4] = Body("Fourth paragraph.\n\nLast paragraph.", 9);
        ChatReplySnapshot final = buffer.Observe(tail, now.AddSeconds(3))!;
        var tracker = new ReplyCompletionTracker(3);
        Check(tracker.Observe(final, true) == null && tracker.Observe(final, false) == null && tracker.Observe(final, false) == null &&
            tracker.Observe(final, false) == final, "Inserted-row completion bypassed the busy or three-stable-look gate.");
        Check(Next(sent, final.Text, true, out add) == ReplyStreamStep.Append && add.Length == 1 && add[0].Text == "Last paragraph.",
            "Inserted-row completion did not append exactly the held-back paragraph.");
        Check(registry.Append("insertions", add), "The final inserted paragraph was refused by the open stream.");
        sent.AddRange(add);
        registry.Close("insertions");
        Check(registry.TryGet("insertions", out IReadOnlyList<ReceivedReplyBlock> appended, out bool closed) && closed &&
            appended.Select(block => block.Block.Text).SequenceEqual(new[] { "Fourth paragraph.", "Last paragraph." }) &&
            sent.Select(block => block.Id).SequenceEqual(new[] { "b1", "b2", "b3", "b4", "b5" }), "The inserted stream lost, duplicated or reordered paragraphs.");
        Check(tracker.Observe(final, false) == null && Next(sent, final.Text, true, out add) == ReplyStreamStep.Nothing,
            "The recovered finished reply was offered or streamed again.");
        tail[4] = Body("CHANGED fourth paragraph.\n\nLast paragraph.", 9);
        ChatReplySnapshot changed = buffer.Observe(tail, now.AddSeconds(4))!;
        Check(Next(sent, changed.Text, true, out add) == ReplyStreamStep.Mismatch, "Inserted-row recovery hid a change to an already-spoken paragraph.");
    }

    private static void Registry()
    {
        var registry = new ReplyStreamRegistry();
        var changes = new List<string>();
        registry.Changed += id => changes.Add(id);
        ReplyBlock B(string id, string text) => new ReplyBlock { Id = id, Kind = "paragraph", Text = text };
        Check(!registry.TryGet("r1", out _, out _), "An unknown stream was found.");
        Check(!registry.Append("r1", new[] { B("b2", "Two.") }), "Blocks were appended to an unknown stream.");
        registry.Open("r1");
        Check(registry.TryGet("r1", out IReadOnlyList<ReceivedReplyBlock> appended, out bool closed) && appended.Count == 0 && !closed, "An opened stream was not empty and open.");
        Check(registry.Append("r1", new[] { B("b2", "Two."), B("b3", "Three.") }) && changes.SequenceEqual(new[] { "r1" }), "Appending did not signal once.");
        Check(registry.Append("r1", Array.Empty<ReplyBlock>()) && changes.Count == 1, "An empty append signalled.");
        registry.TryGet("r1", out appended, out closed);
        Check(appended.Select(b => b.Block.Id).SequenceEqual(new[] { "b2", "b3" }) && !closed, "Appended blocks were lost or reordered.");
        registry.Close("r1"); registry.Close("r1");
        Check(changes.Count == 2 && registry.TryGet("r1", out appended, out closed) && closed && appended.Count == 2, "Closing did not signal exactly once or lost blocks.");
        Check(!registry.Append("r1", new[] { B("b4", "Four.") }), "Blocks were appended to a closed stream.");
        registry.Open("r1");
        registry.TryGet("r1", out _, out closed);
        Check(closed, "Reopening an existing stream reset it.");
        // Bounded: the oldest stream is dropped.
        for (int i = 2; i <= ReplyStreamRegistry.MaxStreams + 1; i++) registry.Open("r" + i);
        Check(!registry.TryGet("r1", out _, out _) && registry.TryGet("r" + (ReplyStreamRegistry.MaxStreams + 1), out _, out _), "The registry was not bounded.");
        // Bounded blocks per stream.
        registry.Open("big");
        var tooMany = Enumerable.Range(1, ReplyStreamRegistry.MaxAppendedBlocks + 1).Select(i => B("x" + i, "X.")).ToArray();
        Check(!registry.Append("big", tooMany) && registry.TryGet("big", out appended, out _) && appended.Count == 0, "A stream exceeded its block bound.");
    }

    private static void ReceiptTimes()
    {
        var first = new DateTimeOffset(2020, 2, 3, 4, 5, 6, TimeSpan.FromHours(2));
        DateTimeOffset now = first;
        int reads = 0;
        var registry = new ReplyStreamRegistry(() => { reads++; return now; });
        ReplyBlock B(string id) => new ReplyBlock { Id = id, Kind = "paragraph", Text = "Section " + id + "." };
        registry.Open("timed");
        Check(registry.Append("timed", new[] { B("one"), B("two") }), "Timed batch was refused.");
        Check(registry.TryGet("timed", out IReadOnlyList<ReceivedReplyBlock> snapshot, out bool closed) && !closed &&
            snapshot.Count == 2 && snapshot.All(block => block.ReceivedAtUtc == first && block.ReceivedAtUtc.Offset == TimeSpan.Zero) && reads == 1,
            "A received batch did not share one locally captured UTC instant.");
        now = first.AddMinutes(2);
        Check(registry.Append("timed", new[] { B("three") }), "Later timed section was refused.");
        registry.Close("timed");
        Check(registry.TryGet("timed", out IReadOnlyList<ReceivedReplyBlock> final, out closed) && closed && final.Count == 3 &&
            final[0].ReceivedAtUtc == first && final[1].ReceivedAtUtc == first && final[2].ReceivedAtUtc == now && reads == 2,
            "A later section or stream closure replaced an earlier section's receipt time.");
        Check(snapshot.Count == 2 && snapshot[0].ReceivedAtUtc == first, "A retained stream snapshot changed after an append.");
        now = now.AddHours(1);
        Check(!registry.Append("timed", new[] { B("four") }) && !registry.Append("missing", new[] { B("missing") }) && reads == 2,
            "Refused sections captured fresh receipt timestamps.");
        registry.Open("empty");
        Check(registry.Append("empty", Array.Empty<ReplyBlock>()) && reads == 2, "An empty batch invented a receipt instant.");
        Check(typeof(ReceivedReplyBlock).GetProperty(nameof(ReceivedReplyBlock.ReceivedAtUtc),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetMethod == null,
            "A section receipt timestamp is mutable.");
    }
}
