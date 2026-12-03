#nullable enable
using System;
using System.Collections.Generic;
using ReadAlongTrial;

namespace VsCopilotChatVoice.Monitor
{
    internal enum ReplyStreamStep { Nothing, Append, Mismatch }

    // Decides which blocks of a reply that is still being written can be read aloud now. The last block of an unfinished reply may still be
    // growing (half a sentence, an unfinished list item), so it is held back until the next block starts or the reply is finished. The opt-in
    // mode also accepts an explicit blank-line boundary, including the transcript's identified body/tool boundaries. Its
    // sentence mode uses the converter's same canonical chunks during growth and finalization; the caller checks consecutive candidates. Blocks already
    // handed over must stay exactly the same as the text grows; if they ever change (a code fence closing late, the block limit reached), the
    // stream is reported as a mismatch and nothing more is appended. Pure logic: no clock and no UI.
    internal static class ReplyStreamPlanner
    {
        internal static ReplyStreamStep Next(IReadOnlyList<ReplyBlock> sent, string text, bool final, out ReplyBlock[] add, bool sentenceChunks = false)
        {
            if (sent == null) throw new ArgumentNullException(nameof(sent));
            add = Array.Empty<ReplyBlock>();
            ReplyBlock[] blocks = ReplyBlockConverter.Convert(text, out int completedBlocks, sentenceChunks);
            // While the reply grows, the truncation note can replace the last allowed block, so the last slot is only filled at the end.
            int available = Math.Max(blocks.Length - 1, sentenceChunks ? completedBlocks : 0);
            int usable = final ? blocks.Length : Math.Min(available, ReplyBlockConverter.MaxBlocks - 1);
            int shared = Math.Min(sent.Count, blocks.Length);
            for (int i = 0; i < shared; i++)
                if (!Same(sent[i], blocks[i])) return ReplyStreamStep.Mismatch;
            if (usable < sent.Count) return final ? ReplyStreamStep.Mismatch : ReplyStreamStep.Nothing;
            if (usable == sent.Count) return ReplyStreamStep.Nothing;
            add = new ReplyBlock[usable - sent.Count];
            Array.Copy(blocks, sent.Count, add, 0, add.Length);
            return ReplyStreamStep.Append;
        }

        internal static bool Same(ReplyBlock a, ReplyBlock b) => string.Equals(a.Id, b.Id, StringComparison.Ordinal) &&
            string.Equals(a.Kind, b.Kind, StringComparison.Ordinal) && string.Equals(a.Text, b.Text, StringComparison.Ordinal) && a.Number == b.Number;

        internal static int StablePrefix(IReadOnlyList<ReplyBlock> previous, IReadOnlyList<ReplyBlock> current)
        {
            int count = 0;
            while (count < previous.Count && count < current.Count && Same(previous[count], current[count])) count++;
            return count;
        }
    }

    internal sealed class ReceivedReplyBlock
    {
        internal ReplyBlock Block { get; }
        internal DateTimeOffset ReceivedAtUtc { get; }

        internal ReceivedReplyBlock(ReplyBlock block, DateTimeOffset receivedAtUtc)
        {
            Block = block ?? throw new ArgumentNullException(nameof(block));
            ReceivedAtUtc = receivedAtUtc.ToUniversalTime();
        }
    }

    // Blocks appended to replies that were handed to the Reader before they were finished, by reply ID. The monitor opens a stream when it
    // delivers the first part of a reply, appends later blocks, and closes it when the reply is finished (or abandoned). The Reader applies the
    // appended blocks to the reply it is showing, now or when that reply starts. Bounded: only the most recent streams are kept. UI thread only.
    internal sealed class ReplyStreamRegistry
    {
        internal const int MaxStreams = 4;
        internal const int MaxAppendedBlocks = ReplyBlockConverter.MaxBlocks;

        private sealed class Stream
        {
            internal readonly List<ReceivedReplyBlock> Appended = new List<ReceivedReplyBlock>();
            internal bool Closed;
        }

        private readonly Dictionary<string, Stream> streams = new Dictionary<string, Stream>(StringComparer.Ordinal);
        private readonly List<string> order = new List<string>();
        private readonly Func<DateTimeOffset> utcNow;

        internal ReplyStreamRegistry(Func<DateTimeOffset>? utcNow = null)
        {
            this.utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        }

        // Raised with the reply ID whenever a stream gains blocks or is closed.
        internal event Action<string>? Changed;

        internal void Open(string replyId)
        {
            if (string.IsNullOrEmpty(replyId)) throw new ArgumentException("A reply ID is required.", nameof(replyId));
            if (streams.ContainsKey(replyId)) return;
            if (order.Count == MaxStreams) { streams.Remove(order[0]); order.RemoveAt(0); }
            streams.Add(replyId, new Stream());
            order.Add(replyId);
        }

        internal bool Append(string replyId, IReadOnlyList<ReplyBlock> blocks)
        {
            if (blocks == null) throw new ArgumentNullException(nameof(blocks));
            if (!streams.TryGetValue(replyId, out Stream? stream) || stream.Closed) return false;
            if (blocks.Count == 0) return true;
            if (stream.Appended.Count + blocks.Count > MaxAppendedBlocks) return false;
            DateTimeOffset receivedAt = utcNow();
            var received = new ReceivedReplyBlock[blocks.Count];
            for (int i = 0; i < blocks.Count; i++) received[i] = new ReceivedReplyBlock(blocks[i], receivedAt);
            stream.Appended.AddRange(received);
            Changed?.Invoke(replyId);
            return true;
        }

        internal void Close(string replyId)
        {
            if (!streams.TryGetValue(replyId, out Stream? stream) || stream.Closed) return;
            stream.Closed = true;
            Changed?.Invoke(replyId);
        }

        internal bool TryGet(string replyId, out IReadOnlyList<ReceivedReplyBlock> appended, out bool closed)
        {
            appended = Array.Empty<ReceivedReplyBlock>();
            closed = true;
            if (replyId == null || !streams.TryGetValue(replyId, out Stream? stream)) return false;
            appended = stream.Appended.ToArray();
            closed = stream.Closed;
            return true;
        }
    }
}
