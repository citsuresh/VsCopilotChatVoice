#nullable enable
using System;
using System.Security.Cryptography;
using System.Text;

namespace VsCopilotChatVoice.Monitor
{
    // Decides when a finished chat reply should be handed over for reading: nothing newer than the reply may exist, the chat must not be busy,
    // and the same text must be seen on StableObservations consecutive looks. The footer is not required: short replies show none.
    // (The caller also checks that the chat is no longer responding before handing the reply over, and calls Unoffer if it still is.) A reply is offered once; the
    // reply already on screen when watching starts is never offered (Baseline). Pure logic with no clock and no UI.
    internal sealed class ReplyCompletionTracker
    {
        internal const int StableObservations = 2;
        private readonly int looks;

        // looks = how many consecutive looks must see the same finished reply before it is offered (default two).
        internal ReplyCompletionTracker(int looks = StableObservations)
        {
            if (looks < 1) throw new ArgumentOutOfRangeException(nameof(looks));
            this.looks = looks;
        }
        private string? offered;
        private string? beforeOffer;
        private string? candidate;
        private int stable;

        internal static string Identity(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text ?? string.Empty));
                var builder = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) builder.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
                return builder.ToString();
            }
        }

        // Marks whatever reply is on screen now as already seen.
        internal void Baseline(ChatReplySnapshot? current)
        {
            offered = current == null || current.Text.Length == 0 ? null : Identity(current.Text);
            candidate = null;
            stable = 0;
        }

        // Starts a new confirmed turn. This is needed when a complete fast turn is observed in one snapshot,
        // so an identical answer is distinct from the startup baseline even without LaterTurns > 0 being observed.
        internal void BeginNewTurn()
        {
            offered = null;
            beforeOffer = null;
            candidate = null;
            stable = 0;
        }

        // Returns the reply to deliver, or null. busy = the chat is still responding (or its state is unknown).
        internal ChatReplySnapshot? Observe(ChatReplySnapshot? current, bool busy)
        {
            // A newer turn after the reply (the person asked something else) means the next reply is a new one, even if its text is exactly the
            // same as the last one (the same greeting, for instance). Without this an identical repeated answer was treated as already read.
            if (current != null && current.LaterTurns > 0) { offered = null; beforeOffer = null; }
            if (current == null || busy || current.LaterTurns != 0 || current.Text.Trim().Length == 0) { candidate = null; stable = 0; return null; }
            string identity = Identity(current.Text);
            if (identity == offered) { candidate = null; stable = 0; return null; }
            if (identity != candidate) { candidate = identity; stable = 1; }
            else stable++;
            if (stable < looks) return null;
            beforeOffer = offered;
            offered = identity;
            candidate = null;
            stable = 0;
            return current;
        }

        // The reply just returned by Observe could not be handed over (for example the chat was still responding): offer it again later.
        internal void Unoffer(ChatReplySnapshot reply)
        {
            if (reply == null) throw new ArgumentNullException(nameof(reply));
            if (offered == Identity(reply.Text)) offered = beforeOffer;
        }

        internal static string ReplyId(string text) => "uia-" + Identity(text).Substring(0, 32);
    }
}
