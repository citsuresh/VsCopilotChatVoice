using System;
using System.Linq;
using ReadAlongTrial;

// The conversion of a Copilot reply's text into Reader blocks (the same rules the UI Automation watcher script used).
internal static class ReplyBlockConverterRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    internal static int Run()
    {
        try
        {
            string sample = "# Title\n\nIntro **bold** line\ncontinues here with `code` and [a link](http://x.test/p).\n\n- first bullet\n- second *bullet*\n\n1. step one\n2. step two\n\n```powershell\nRemove-Item C:\\x\n```\n\n| a | b |\n|---|---|\n| 1 | 2 |\n\nDone.";
            ReplyBlock[] b = ReplyBlockConverter.Convert(sample);
            Check(b.Length == 10, "block count was " + b.Length);
            Check(b[0].Kind == "heading" && b[0].Text == "Title", "heading");
            Check(b[1].Kind == "paragraph" && b[1].Text == "Intro bold line continues here with code and a link.", "paragraph join/markup: " + b[1].Text);
            Check(b[2].Kind == "bullet" && b[3].Text == "second bullet", "bullets");
            Check(b[4].Kind == "step" && b[4].Number == 1 && b[5].Number == 2, "steps");
            Check(b[6].Text == "Code block omitted.", "code omitted once");
            Check(!string.Join(" ", b.Select(x => x.Text)).Contains("Remove-Item"), "code text leaked");
            Check(b[7].Kind == "bullet" && b[7].Text == "a, b" && b[8].Text == "1, 2", "table rows");
            Check(b[9].Text == "Done.", "trailing paragraph");
            Check(b.Select(x => x.Id).Distinct().Count() == b.Length, "ids unique");
            Check(b.All(x => x.Kind != "step" ? x.Number == 0 : x.Number >= 1), "numbers only on steps");
            ReplyBlock[] lb = ReplyBlockConverter.Convert(string.Concat(Enumerable.Repeat("Sentence number one is here. ", 120)));
            Check(lb.Length >= 3 && lb.All(x => x.Text.Length <= ReplyBlockConverter.MaxBlockChars), "long text split within limit");
            ReplyBlock[] many = ReplyBlockConverter.Convert(string.Join("\n\n", Enumerable.Range(1, 200).Select(i => "Paragraph " + i + " text.")));
            Check(many.Length == ReplyBlockConverter.MaxBlocks && many[many.Length - 1].Text == ReplyBlockConverter.TruncationNote, "block cap with notice");
            Check(ReplyBlockConverter.Convert("   \n\n").Length == 0 && ReplyBlockConverter.Convert(null).Length == 0, "empty text yields no blocks");
            ReplyBlock[] unclosed = ReplyBlockConverter.Convert("Text before\n```\nnever closed");
            Check(unclosed.Length == 2 && unclosed[1].Text == "Code block omitted.", "an unclosed code block is omitted");
            Check(ReplyBlockConverter.Convert("Use **bold and `code`** here.")[0].Text == "Use bold and code here.", "nested markers flattened");
            Console.WriteLine("PASS: " + assertions + " reply block conversion assertions; text only, no UI.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("Reply block conversion failed: " + error.Message);
            return 1;
        }
    }
}
