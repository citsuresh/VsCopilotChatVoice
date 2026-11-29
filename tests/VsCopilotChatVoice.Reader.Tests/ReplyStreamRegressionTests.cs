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
            Registry();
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

    private static void Registry()
    {
        var registry = new ReplyStreamRegistry();
        var changes = new List<string>();
        registry.Changed += id => changes.Add(id);
        ReplyBlock B(string id, string text) => new ReplyBlock { Id = id, Kind = "paragraph", Text = text };
        Check(!registry.TryGet("r1", out _, out _), "An unknown stream was found.");
        Check(!registry.Append("r1", new[] { B("b2", "Two.") }), "Blocks were appended to an unknown stream.");
        registry.Open("r1");
        Check(registry.TryGet("r1", out IReadOnlyList<ReplyBlock> appended, out bool closed) && appended.Count == 0 && !closed, "An opened stream was not empty and open.");
        Check(registry.Append("r1", new[] { B("b2", "Two."), B("b3", "Three.") }) && changes.SequenceEqual(new[] { "r1" }), "Appending did not signal once.");
        Check(registry.Append("r1", Array.Empty<ReplyBlock>()) && changes.Count == 1, "An empty append signalled.");
        registry.TryGet("r1", out appended, out closed);
        Check(appended.Select(b => b.Id).SequenceEqual(new[] { "b2", "b3" }) && !closed, "Appended blocks were lost or reordered.");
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
}
