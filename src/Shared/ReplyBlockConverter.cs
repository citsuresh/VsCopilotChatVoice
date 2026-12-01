#nullable enable
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ReadAlongTrial
{
    // Turns the plain text of a Copilot reply (markdown as the chat shows it) into the Reader's blocks: headings, paragraphs, bullets
    // and numbered steps. Code is never read aloud (one "Code block omitted." note per block), table rows become one bullet each,
    // inline markup is flattened, and long text is split at sentence ends so no block is longer than MaxBlockChars. Pure text: no UI.
    internal static class ReplyBlockConverter
    {
        internal const int MaxBlocks = 60;
        internal const int MaxBlockChars = 1200;
        internal const string TruncationNote = "The rest of this reply is not read aloud.";

        private static readonly Regex Fence = new Regex(@"^\s*(```|~~~)", RegexOptions.CultureInvariant);
        private static readonly Regex TableSeparator = new Regex(@"^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$", RegexOptions.CultureInvariant);
        private static readonly Regex Heading = new Regex(@"^\s{0,3}#{1,6}\s+(.+)$", RegexOptions.CultureInvariant);
        private static readonly Regex Bullet = new Regex(@"^\s*[-*+]\s+(.+)$", RegexOptions.CultureInvariant);
        private static readonly Regex Step = new Regex(@"^\s*(\d{1,3})[.)]\s+(.+)$", RegexOptions.CultureInvariant);
        private static readonly Regex Link = new Regex(@"!?\[([^\]]*)\]\([^)]*\)", RegexOptions.CultureInvariant);
        private static readonly Regex Url = new Regex(@"https?://\S+", RegexOptions.CultureInvariant);
        private static readonly Regex Emphasis = new Regex(@"(?<![\w*])\*(?!\s)([^*]+?)\*(?![\w*])", RegexOptions.CultureInvariant);
        private static readonly Regex Space = new Regex(@"\s+", RegexOptions.CultureInvariant);
        private static readonly Regex SentenceBreak = new Regex(@"(?<=[.!?])\s+", RegexOptions.CultureInvariant);
        private static readonly Regex Word = new Regex(@"\w", RegexOptions.CultureInvariant);
        private static readonly Regex Abbreviation = new Regex(@"^(mr|mrs|ms|dr|prof|sr|jr|st|vs|etc|approx|dept|fig|inc|ltd|corp|vol|ref|sec|est)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static string RemoveInlineMarkup(string text)
        {
            string t = Link.Replace(text, "$1");
            t = Url.Replace(t, "a link");
            t = t.Replace("**", string.Empty).Replace("__", string.Empty).Replace("`", string.Empty);
            t = Emphasis.Replace(t, "$1");
            return Space.Replace(t, " ").Trim();
        }

        internal static List<string> SplitLongText(string text)
        {
            var parts = new List<string>();
            if (text.Length <= MaxBlockChars) { parts.Add(text); return parts; }
            string current = string.Empty;
            foreach (string piece in SentenceBreak.Split(text))
            {
                string sentence = piece;
                while (sentence.Length > MaxBlockChars)
                {
                    if (current.Length != 0) { parts.Add(current); current = string.Empty; }
                    int cut = sentence.LastIndexOf(' ', MaxBlockChars - 1);
                    if (cut < 1) cut = MaxBlockChars;
                    parts.Add(sentence.Substring(0, cut).Trim());
                    sentence = sentence.Substring(cut).Trim();
                }
                if (sentence.Length == 0) continue;
                if (current.Length != 0 && current.Length + 1 + sentence.Length > MaxBlockChars) { parts.Add(current); current = sentence; }
                else current = current.Length != 0 ? current + " " + sentence : sentence;
            }
            if (current.Length != 0) parts.Add(current);
            return parts;
        }

        // Only plain prose is split early. The following word must already exist, and the final fragment stays held by the stream planner.
        private static IEnumerable<string> SentenceChunks(string text)
        {
            int start = 0, words = 0;
            bool inWord = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool letter = char.IsLetter(c);
                if (!letter && !char.IsDigit(c) && !char.IsWhiteSpace(c) && ",;'- .!?".IndexOf(c) < 0) break;
                if (letter && !inWord) words++;
                inWord = letter;
                if ((c != '.' && c != '!' && c != '?') || words < 3 || i - start < 15) continue;
                if (i == 0 || !char.IsLetter(text[i - 1])) continue;
                int wordStart = i - 1;
                while (wordStart > start && char.IsLetter(text[wordStart - 1])) wordStart--;
                string lastWord = text.Substring(wordStart, i - wordStart);
                if (lastWord.Length < 3 || Abbreviation.IsMatch(lastWord)) continue;
                int next = i + 1;
                while (next < text.Length && char.IsWhiteSpace(text[next])) next++;
                if (next == i + 1 || next + 2 >= text.Length || !char.IsUpper(text[next]) ||
                    !char.IsLower(text[next + 1]) || !char.IsLower(text[next + 2])) continue;
                yield return text.Substring(start, i + 1 - start);
                start = i + 1;
                words = 0;
                inWord = false;
            }
            if (start < text.Length) yield return text.Substring(start);
        }

        internal static ReplyBlock[] Convert(string? text, bool sentenceChunks = false)
            => Convert(text, out _, sentenceChunks);

        internal static ReplyBlock[] Convert(string? text, out int completedBlocks, bool sentenceChunks = false)
        {
            var blocks = new List<ReplyBlock>();
            var paragraph = new List<string>();
            bool inFence = false, fenceNoted = false;
            completedBlocks = 0;

            void Add(string kind, string value, int number)
            {
                foreach (string chunk in sentenceChunks && kind == "paragraph" ? SentenceChunks(value) : new[] { value })
                {
                    string clean = RemoveInlineMarkup(chunk);
                    if (clean.Length == 0 || !Word.IsMatch(clean)) continue;
                    foreach (string piece in SplitLongText(clean))
                        blocks.Add(new ReplyBlock { Id = "b" + (blocks.Count + 1), Kind = kind, Text = piece, Number = kind == "step" ? Math.Max(1, number) : 0 });
                }
            }
            void Flush()
            {
                if (paragraph.Count == 0) return;
                Add("paragraph", string.Join(" ", paragraph), 0);
                paragraph.Clear();
            }

            string[] lines = (text ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            for (int lineIndex = 0; lineIndex < lines.Length; lineIndex++)
            {
                string line = lines[lineIndex].TrimEnd();
                if (Fence.IsMatch(line))
                {
                    Flush();
                    if (!inFence && !fenceNoted) { Add("paragraph", "Code block omitted.", 0); fenceNoted = true; }
                    inFence = !inFence;
                    continue;
                }
                if (inFence) continue;
                if (line.Trim().Length == 0)
                {
                    Flush(); fenceNoted = false;
                    // The empty split element after one newline is not a blank line; prose can continue on the next line.
                    if (lineIndex < lines.Length - 1) completedBlocks = blocks.Count;
                    continue;
                }
                if (TableSeparator.IsMatch(line)) continue;
                if (line.TrimStart().StartsWith("|", StringComparison.Ordinal))
                {
                    Flush();
                    var cells = new List<string>();
                    foreach (string cell in line.Trim().Trim('|').Split('|')) cells.Add(cell.Trim());
                    Add("bullet", string.Join(", ", cells), 0);
                    continue;
                }
                Match m;
                if ((m = Heading.Match(line)).Success) { Flush(); Add("heading", m.Groups[1].Value, 0); continue; }
                if ((m = Bullet.Match(line)).Success) { Flush(); Add("bullet", m.Groups[1].Value, 0); continue; }
                if ((m = Step.Match(line)).Success) { Flush(); Add("step", m.Groups[2].Value, int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)); continue; }
                paragraph.Add(line.Trim());
            }
            Flush();
            if (blocks.Count > MaxBlocks)
            {
                blocks.RemoveRange(MaxBlocks - 1, blocks.Count - (MaxBlocks - 1));
                blocks.Add(new ReplyBlock { Id = "b" + MaxBlocks, Kind = "paragraph", Text = TruncationNote });
                completedBlocks = Math.Min(completedBlocks, MaxBlocks - 1);
            }
            return blocks.ToArray();
        }
    }
}
