#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace VsCopilotChatVoice.Monitor
{
    // One row of the chat transcript as the UI shows it: its text (the item's automation name), the identifiers of the parts inside it
    // and how many direct children it has. The WPF reader fills these in; this file only decides what they mean.
    internal sealed class ChatItemInfo
    {
        internal ChatItemInfo(string name, IEnumerable<string> markers, int childCount)
        {
            Name = name ?? string.Empty;
            Markers = new HashSet<string>(markers ?? Array.Empty<string>(), StringComparer.Ordinal);
            ChildCount = childCount;
        }

        internal string Name { get; }
        internal HashSet<string> Markers { get; }
        internal int ChildCount { get; }
    }

    // The last assistant turn of a transcript. Text is every message body of that turn, joined by a line feed. A turn is Finished once
    // its footer is present and no later turn exists; whether the chat is still busy is a separate signal.
    internal sealed class ChatReplySnapshot
    {
        internal int Turn { get; set; }
        internal int BodyCount { get; set; }
        internal int ToolItems { get; set; }
        internal string Text { get; set; } = string.Empty;
        internal bool HasFooter { get; set; }
        internal int LaterTurns { get; set; }
        internal bool Finished => HasFooter && LaterTurns == 0;
    }

    // Classifies transcript rows by structural markers, never by length or position alone (the rules the UI Automation watcher used):
    //   footer: contains PART_LikeButton, or is a cost-only line such as "The response cost 1.0 credits."
    //   body:   contains PART_FlowScrollViewer (a user or assistant message; the role comes from the turn it is in)
    //   tool:   contains toolCallExpander or HeaderSite
    //   header: a short row without those markers; "GitHub Copilot" starts an assistant turn and any other header starts a user turn,
    //           except that inside an open assistant turn only "GitHub Copilot", "Restore Checkpoint" or an author name already seen
    //           counts, so file chips such as "README.md" inside a reply are not mistaken for one.
    internal static class ChatTranscriptAnalyzer
    {
        internal const string LikeButton = "PART_LikeButton";
        internal const string BodyViewer = "PART_FlowScrollViewer";
        internal const string AssistantHeader = "GitHub Copilot";
        private const string RestoreHeader = "Restore Checkpoint";
        private static readonly Regex CostFooter = new Regex(
            @"^The response (used the .+ model\. The response )?cost [\d.]+ credits?\.?$|^The response used the .+ model\.?$", RegexOptions.CultureInvariant);

        private enum Role { Header, Assistant, User, Footer, Tool, Unknown }

        internal static ChatReplySnapshot? LastReply(IReadOnlyList<ChatItemInfo> items)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            var roles = new List<(Role Role, int Turn, string Name)>();
            var userHeaders = new HashSet<string>(StringComparer.Ordinal);
            string? turnRole = null;
            int turn = 0;
            foreach (ChatItemInfo item in items)
            {
                string name = item.Name;
                if (item.Markers.Contains(LikeButton)) { roles.Add((Role.Footer, turn, name)); turnRole = null; }
                else if (item.Markers.Contains(BodyViewer))
                    roles.Add((turnRole == "Assistant" ? Role.Assistant : turnRole == "User" ? Role.User : Role.Unknown, turn, name));
                else if (item.Markers.Contains("toolCallExpander") || item.Markers.Contains("HeaderSite")) roles.Add((Role.Tool, turn, name));
                else if (name.Length <= 200 && CostFooter.IsMatch(name)) { roles.Add((Role.Footer, turn, name)); turnRole = null; }
                else if (item.ChildCount <= 2 && name.Length <= 60 &&
                    (turnRole != "Assistant" || name == AssistantHeader || name == RestoreHeader || userHeaders.Contains(name)))
                {
                    if (turnRole != "Assistant" && name != AssistantHeader && name != RestoreHeader) userHeaders.Add(name);
                    turn++;
                    roles.Add((Role.Header, turn, name));
                    turnRole = name == AssistantHeader ? "Assistant" : "User";
                }
                else roles.Add((Role.Unknown, turn, name));
            }
            int lastTurn = -1;
            foreach (var row in roles) if (row.Role == Role.Header && row.Name == AssistantHeader) lastTurn = row.Turn;
            if (lastTurn < 0) return null;
            var parts = roles.Where(row => row.Turn == lastTurn).ToList();
            var bodies = parts.Where(row => row.Role == Role.Assistant).ToList();
            return new ChatReplySnapshot
            {
                Turn = lastTurn,
                BodyCount = bodies.Count,
                ToolItems = parts.Count(row => row.Role == Role.Tool),
                Text = string.Join("\n", bodies.Select(row => row.Name)),
                HasFooter = parts.Any(row => row.Role == Role.Footer),
                LaterTurns = turn - lastTurn
            };
        }
    }
}
