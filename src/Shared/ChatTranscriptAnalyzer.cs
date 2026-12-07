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
        internal ChatItemInfo(string name, IEnumerable<string> markers, int childCount, object? identity = null)
        {
            Name = name ?? string.Empty;
            Markers = new HashSet<string>(markers ?? Array.Empty<string>(), StringComparer.Ordinal);
            ChildCount = childCount;
            Identity = identity;
        }

        internal string Name { get; }
        internal HashSet<string> Markers { get; }
        internal int ChildCount { get; }
        internal object? Identity { get; }
    }

    internal enum ChatTranscriptStatus { Current, Recovered, Unavailable, Untracked, LimitExceeded }

    internal enum ChatTranscriptRecovery
    {
        Current, Recovered, Empty, MissingFirstIdentity, NoRetainedRows, NoOverlap, IncompleteSuffix,
        MissingOverlapIdentity, OverlapMismatch, DuplicateIdentity, NoIdentities, LimitExceeded, UnclassifiedRecovery
    }

    // Remembers prompts the user typed during a reply. Such a row shows the Pending label for about a second and has no author header; when
    // the chat accepts it, the row is replaced by a new item, so the item identity alone does not survive. The exact text is kept too and is
    // matched only against headerless rows inside an open assistant turn.
    internal sealed class PendingPromptMemory
    {
        private const int MaxEntries = 512;
        private readonly HashSet<object> identities = new HashSet<object>(new ReferenceComparer());
        private readonly HashSet<string> texts = new HashSet<string>(StringComparer.Ordinal);

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            bool IEqualityComparer<object>.Equals(object? x, object? y) => ReferenceEquals(x, y);
            int IEqualityComparer<object>.GetHashCode(object value) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value);
        }

        internal int Count => identities.Count + texts.Count;
        internal void Clear() { identities.Clear(); texts.Clear(); }

        internal void Remember(ChatItemInfo item)
        {
            if (identities.Count >= MaxEntries || texts.Count >= MaxEntries) Clear();
            if (item.Identity != null) identities.Add(item.Identity);
            if (item.Name.Length != 0 && item.Name.Length <= ChatTranscriptBuffer.MaxChars) texts.Add(item.Name);
        }

        internal bool Knows(ChatItemInfo item, bool inAssistantTurn) =>
            (item.Identity != null && identities.Contains(item.Identity)) || (inAssistantTurn && texts.Contains(item.Name));
    }

    // Retains a known turn's disappearing prefix only when the exposed rows overlap by item identity, never by reply text.
    internal sealed class ChatTranscriptBuffer
    {
        internal const int MaxRows = 512;
        internal const int MaxChars = 262144;
        internal static readonly TimeSpan ExtractionLossLimit = TimeSpan.FromSeconds(20);
        private List<ChatItemInfo> retained = new List<ChatItemInfo>();
        private object[]? turnBaseline;
        private object[]? startupBaseline;
        private object[]? activeStartupBaseline;
        private object? activeStartupHeader;
        private object?[] activeStartupQuestion = Array.Empty<object?>();
        private DateTime? unavailableSince;
        // Rows seen pending (the user's own prompts typed during a reply), kept by reference for the life of the transcript.
        private readonly PendingPromptMemory userRows = new PendingPromptMemory();

        internal ChatTranscriptStatus Status { get; private set; } = ChatTranscriptStatus.Unavailable;
        internal string RecoveryDetail { get; private set; } = string.Empty;
        internal string ActiveStartupDetail { get; private set; } = string.Empty;
        internal bool NeedsLogicalHistoryFence => turnBaseline != null && startupBaseline != null;

        internal void Reset()
        {
            retained.Clear();
            userRows.Clear();
            turnBaseline = null;
            startupBaseline = null;
            ClearActiveStartup();
            unavailableSince = null;
            Status = ChatTranscriptStatus.Unavailable;
            RecoveryDetail = string.Empty;
            ActiveStartupDetail = string.Empty;
        }

        internal bool ExtractionExpired(DateTime utcNow) => unavailableSince.HasValue && utcNow - unavailableSince.Value >= ExtractionLossLimit;

        internal bool BaselineLogicalRows(IReadOnlyList<object?>? identities)
        {
            startupBaseline = IdentifiedRows(identities) ? identities!.Select(identity => identity!).ToArray() : null;
            if (startupBaseline != null && activeStartupHeader == null) ClearActiveStartup();
            return startupBaseline != null;
        }

        internal bool BaselineActiveLogicalRows(IReadOnlyList<object?>? identities)
        {
            if (activeStartupBaseline != null || !IdentifiedRows(identities)) return false;
            activeStartupBaseline = identities!.Select(identity => identity!).ToArray();
            return true;
        }

        internal bool TryBeginActiveReplyTurn(ChatReplySnapshot? snapshot, IReadOnlyList<object?>? identities, bool? responding)
        {
            if (snapshot == null) return RejectActiveStartup("NoAssistantTurn");
            if (turnBaseline != null) return RejectActiveStartup("AlreadyConfirmed");
            if (activeStartupBaseline == null) return RejectActiveStartup("NoEarlyBaseline");
            if (!IdentifiedRows(identities)) return RejectActiveStartup("InvalidLogicalRows");
            if (Status != ChatTranscriptStatus.Current && Status != ChatTranscriptStatus.Recovered) return RejectActiveStartup("UntrackedTranscript");
            if (snapshot.LaterTurns != 0) return RejectActiveStartup("LaterTurn");
            if (snapshot.PrecedingUserIdentities.Count < 2) return RejectActiveStartup("QuestionIdentitiesMissing");
            int previous = -1;
            foreach (object identity in activeStartupBaseline)
            {
                int index = IdentityIndex(identities!, identity);
                if (index <= previous) return RejectActiveStartup("HistoryChanged baselineRows=" + activeStartupBaseline.Length +
                    " logicalRows=" + identities!.Count + " anchors=" + string.Join(",", activeStartupBaseline.Take(8).Select(old => IdentityIndex(identities!, old))));
                previous = index;
            }
            if (activeStartupHeader == null)
            {
                if (responding != true) return RejectActiveStartup("RespondingUnconfirmed");
                if (snapshot.BodyCount != 0) return RejectActiveStartup("EmptyTurnNotObserved");
                if (snapshot.HeaderIdentity == null) return RejectActiveStartup("AssistantHeaderMissing");
                previous = -1;
                foreach (object? identity in snapshot.PrecedingUserIdentities.Concat(new[] { snapshot.HeaderIdentity }))
                {
                    int index = IdentityIndex(activeStartupBaseline, identity);
                    if (index <= previous) return RejectActiveStartup("QuestionOrHeaderChanged baselineRows=" + activeStartupBaseline.Length +
                        " questionAnchors=" + string.Join(",", snapshot.PrecedingUserIdentities.Take(8).Select(row => IdentityIndex(activeStartupBaseline, row))) +
                        " headerAnchor=" + IdentityIndex(activeStartupBaseline, snapshot.HeaderIdentity));
                    previous = index;
                }
                // Every old row after this header must be a known non-body row, not an unrealized old answer.
                foreach (object identity in activeStartupBaseline.Skip(previous + 1))
                {
                    ChatItemInfo? row = retained.FirstOrDefault(item => ReferenceEquals(item.Identity, identity));
                    if (row == null || !IsKnownNonBodyTail(row))
                        return RejectActiveStartup("UnprovenOldTail row=" + IdentityIndex(activeStartupBaseline, identity) +
                            " realized=" + (row != null) + " body=" + (row?.Markers.Contains(ChatTranscriptAnalyzer.BodyViewer) == true));
                }
                activeStartupHeader = snapshot.HeaderIdentity;
                activeStartupQuestion = snapshot.PrecedingUserIdentities.ToArray();
                // A fully exposed first question has no previous answer to replay. Arm it while its
                // native response header is still empty, before Copilot recreates the row objects.
                if (IsExposedNativeFirstTurn(snapshot))
                {
                    turnBaseline = activeStartupBaseline;
                    startupBaseline = null;
                    ClearActiveStartup();
                    ActiveStartupDetail = "ConfirmedEmptyNativeTurn";
                    return true;
                }
            }
            if (!ReferenceEquals(snapshot.HeaderIdentity, activeStartupHeader) ||
                snapshot.PrecedingUserIdentities.Count != activeStartupQuestion.Length ||
                snapshot.PrecedingUserIdentities.Where((identity, index) => !ReferenceEquals(identity, activeStartupQuestion[index])).Any())
                return RejectActiveStartup("AnchoredTurnChanged");
            if (snapshot.BodyIdentities.Count == 0) return RejectActiveStartup("FreshBodyPending");
            previous = IdentityIndex(identities!, activeStartupHeader);
            foreach (object? identity in snapshot.BodyIdentities)
            {
                int index = IdentityIndex(identities!, identity);
                if (index <= previous || IdentityIndex(activeStartupBaseline, identity) >= 0) return RejectActiveStartup("BodyNotFreshOrOrdered");
                previous = index;
            }
            turnBaseline = activeStartupBaseline;
            startupBaseline = null;
            ClearActiveStartup();
            snapshot.HasNewBodyIdentity = HasFreshBodies(snapshot);
            ActiveStartupDetail = "Confirmed";
            return snapshot.HasNewBodyIdentity;
        }

        private bool RejectActiveStartup(string detail)
        {
            ActiveStartupDetail = detail;
            return false;
        }

        private bool IsExposedNativeFirstTurn(ChatReplySnapshot snapshot)
        {
            if (activeStartupBaseline == null || retained.Count != activeStartupBaseline.Length ||
                IdentityIndex(activeStartupBaseline, snapshot.HeaderIdentity) != snapshot.PrecedingUserIdentities.Count)
                return false;
            for (int i = 0; i < activeStartupBaseline.Length; i++)
                if (!ReferenceEquals(retained[i].Identity, activeStartupBaseline[i])) return false;
            for (int i = 0; i < snapshot.PrecedingUserIdentities.Count; i++)
                if (!ReferenceEquals(snapshot.PrecedingUserIdentities[i], activeStartupBaseline[i])) return false;
            ChatItemInfo header = retained[snapshot.PrecedingUserIdentities.Count];
            return header.Markers.Contains(ChatTranscriptAnalyzer.NativeAssistantHeaderMarker) &&
                ChatTranscriptAnalyzer.IsAssistantHeader(header);
        }

        private void ClearActiveStartup()
        {
            activeStartupBaseline = null;
            activeStartupHeader = null;
            activeStartupQuestion = Array.Empty<object?>();
        }

        private static int IdentityIndex(IReadOnlyList<object?> identities, object? identity)
        {
            if (identity != null)
                for (int i = 0; i < identities.Count; i++)
                    if (ReferenceEquals(identity, identities[i])) return i;
            return -1;
        }

        internal bool TryBeginInitialReplyTurn(ChatReplySnapshot snapshot, IReadOnlyList<object?>? identities)
            => TryBeginAppendedReplyTurn(snapshot, identities, null);

        internal bool TryBeginAppendedReplyTurn(ChatReplySnapshot snapshot, IReadOnlyList<object?>? identities, bool? responding)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if ((Status != ChatTranscriptStatus.Current && Status != ChatTranscriptStatus.Recovered) ||
                turnBaseline != null || startupBaseline == null || !IdentifiedRows(identities) ||
                identities!.Count < startupBaseline.Length || snapshot.PrecedingUserIdentities.Count < 2 || snapshot.LaterTurns != 0)
                return false;
            for (int i = 0; i < startupBaseline.Length; i++)
                if (!ReferenceEquals(startupBaseline[i], identities[i])) return false;

            // Only a new question and answer appended after the complete idle baseline qualify, not newly realized old rows.
            int previous = startupBaseline.Length - 1;
            foreach (object? identity in snapshot.PrecedingUserIdentities.Concat(new[] { snapshot.HeaderIdentity }).Concat(snapshot.BodyIdentities))
            {
                if (identity == null) return false;
                int index = -1;
                for (int i = previous + 1; i < identities.Count; i++)
                    if (ReferenceEquals(identity, identities[i])) { index = i; break; }
                if (index < 0) return false;
                previous = index;
            }
            if (snapshot.BodyCount == 0)
            {
                if (responding != true || !IsExposedAppendedNativeTurn(snapshot, identities)) return false;
                turnBaseline = identities.Select(identity => identity!).ToArray();
                return true;
            }
            if (snapshot.BodyIdentities.Count == 0) return false;
            turnBaseline = startupBaseline;
            snapshot.HasNewBodyIdentity = HasFreshBodies(snapshot);
            return snapshot.HasNewBodyIdentity;
        }

        private bool IsExposedAppendedNativeTurn(ChatReplySnapshot snapshot, IReadOnlyList<object?> identities)
        {
            int start = startupBaseline!.Length;
            if (identities.Count != start + retained.Count ||
                IdentityIndex(identities, snapshot.HeaderIdentity) != start + snapshot.PrecedingUserIdentities.Count)
                return false;
            for (int i = 0; i < retained.Count; i++)
                if (!ReferenceEquals(retained[i].Identity, identities[start + i])) return false;
            for (int i = 0; i < snapshot.PrecedingUserIdentities.Count; i++)
                if (!ReferenceEquals(snapshot.PrecedingUserIdentities[i], identities[start + i])) return false;
            ChatItemInfo header = retained[snapshot.PrecedingUserIdentities.Count];
            return header.Markers.Contains(ChatTranscriptAnalyzer.NativeAssistantHeaderMarker) &&
                ChatTranscriptAnalyzer.IsAssistantHeader(header) &&
                retained.Skip(snapshot.PrecedingUserIdentities.Count + 1).All(IsKnownNonBodyTail);
        }

        private static bool IsKnownNonBodyTail(ChatItemInfo row) => !row.Markers.Contains(ChatTranscriptAnalyzer.BodyViewer) &&
            (row.Markers.Contains(ChatTranscriptAnalyzer.LikeButton) || row.Markers.Contains("toolCallExpander") || row.Markers.Contains("HeaderSite"));

        private bool MatchesLogicalTurn(ChatReplySnapshot snapshot, IReadOnlyList<object?>? identities)
        {
            if (!IdentifiedRows(identities) || snapshot.PrecedingUserIdentities.Count < 2) return false;
            if (startupBaseline != null && (identities!.Count < startupBaseline.Length ||
                startupBaseline.Where((identity, index) => !ReferenceEquals(identity, identities[index])).Any())) return false;
            int previous = startupBaseline?.Length - 1 ?? -1;
            foreach (object? identity in snapshot.PrecedingUserIdentities.Concat(new[] { snapshot.HeaderIdentity }).Concat(snapshot.BodyIdentities))
            {
                int index = IdentityIndex(identities!, identity);
                if (index <= previous) return false;
                previous = index;
            }
            return true;
        }

        internal void ValidateReplyHistory(ChatReplySnapshot? snapshot, IReadOnlyList<object?>? identities)
        {
            if (snapshot != null && NeedsLogicalHistoryFence)
                snapshot.HasNewBodyIdentity = HasFreshBodies(snapshot) && MatchesLogicalTurn(snapshot, identities);
        }

        internal bool CompleteReplyTurn(ChatReplySnapshot snapshot, IReadOnlyList<object?>? identities)
        {
            bool complete = (Status == ChatTranscriptStatus.Current || Status == ChatTranscriptStatus.Recovered) &&
                snapshot.Finished && HasFreshBodies(snapshot) && MatchesLogicalTurn(snapshot, identities);
            // Only a confirmed completion renews the fence; invalid logical history cannot be rebased.
            turnBaseline = null;
            ClearActiveStartup();
            return BaselineLogicalRows(complete ? identities : null);
        }

        private static bool IdentifiedRows(IReadOnlyList<object?>? identities)
        {
            if (identities == null || identities.Count > MaxRows) return false;
            for (int i = 0; i < identities.Count; i++)
            {
                object? identity = identities[i];
                if (identity == null || identity is string || identity.GetType().IsValueType) return false;
                for (int j = 0; j < i; j++)
                    if (ReferenceEquals(identity, identities[j])) return false;
            }
            return true;
        }

        private bool HasFreshBodies(ChatReplySnapshot snapshot) => turnBaseline != null && snapshot.BodyIdentities.Count != 0 &&
            snapshot.BodyIdentities.All(identity => identity != null && !turnBaseline.Any(old => ReferenceEquals(old, identity)));

        internal bool BeginReplyTurn()
        {
            turnBaseline = (Status == ChatTranscriptStatus.Current || Status == ChatTranscriptStatus.Recovered) &&
                retained.Count != 0 && retained.All(row => row.Identity != null)
                ? retained.Select(row => row.Identity!).ToArray() : null;
            return turnBaseline != null;
        }

        internal ChatReplySnapshot? Observe(IReadOnlyList<ChatItemInfo> items, DateTime utcNow)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            int cached = retained.Count, anchor = -1, overlap = 0, matched = 0;
            string identities = IdentitySummary(items);
            
            ChatReplySnapshot? snapshot = ChatTranscriptAnalyzer.LastReply(items, userRows);
            var combined = new List<ChatItemInfo>();
            Status = snapshot == null ? ChatTranscriptStatus.Unavailable : ChatTranscriptStatus.Current;
            ChatTranscriptRecovery reason = ChatTranscriptRecovery.Current;
            if (snapshot != null) combined.AddRange(items);
            else if (items.Count == 0) reason = ChatTranscriptRecovery.Empty;
            else if (items[0].Identity == null) reason = ChatTranscriptRecovery.MissingFirstIdentity;
            else
            {
                int start = retained.FindIndex(row => ReferenceEquals(row.Identity, items[0].Identity));
                anchor = start;
                overlap = start < 0 ? 0 : retained.Count - start;
                reason = cached == 0 ? ChatTranscriptRecovery.NoRetainedRows : start < 0 ? ChatTranscriptRecovery.NoOverlap : ChatTranscriptRecovery.IncompleteSuffix;
                if (start >= 0 && items.Count >= overlap)
                {
                    reason = ChatTranscriptRecovery.OverlapMismatch;
                    for (int i = 0; i < items.Count && matched < overlap; i++)
                    {
                        object? identity = items[i].Identity;
                        if (identity == null)
                        {
                            reason = ChatTranscriptRecovery.MissingOverlapIdentity;
                            break;
                        }
                        if (ReferenceEquals(retained[start + matched].Identity, identity)) matched++;
                        // Newly inserted rows may separate old rows; old identities must still all appear in order.
                        else if (retained.Any(row => ReferenceEquals(row.Identity, identity))) break;
                    }
                    if (matched == overlap)
                    {
                        combined.AddRange(retained.Take(start));
                        combined.AddRange(items);
                        Status = ChatTranscriptStatus.Recovered;
                        reason = ChatTranscriptRecovery.Recovered;
                    }
                }
            }
            if (combined.Count != 0)
            {
                long chars = combined.Sum(row => (long)row.Name.Length);
                bool bounded = combined.Count <= MaxRows && chars <= MaxChars;
                bool identified = combined.Any(row => row.Identity != null);
                bool anyIdentity = identified;
                for (int i = 0; bounded && identified && i < combined.Count; i++)
                {
                    if (combined[i].Identity == null) continue;
                    for (int j = 0; j < i; j++)
                        if (ReferenceEquals(combined[i].Identity, combined[j].Identity)) { identified = false; break; }
                }
                if (!bounded || !identified)
                {
                    retained.Clear();
                    Status = bounded ? ChatTranscriptStatus.Untracked : ChatTranscriptStatus.LimitExceeded;
                    reason = !bounded ? ChatTranscriptRecovery.LimitExceeded : anyIdentity ? ChatTranscriptRecovery.DuplicateIdentity : ChatTranscriptRecovery.NoIdentities;
                }
                else
                {
                    retained = combined;
                    if (snapshot == null) snapshot = ChatTranscriptAnalyzer.LastReply(combined, userRows);
                    if (snapshot == null) reason = ChatTranscriptRecovery.UnclassifiedRecovery;
                    // A row can be cached before its body marker is realized. Compare with the frozen turn baseline, not the previous poll.
                    else snapshot.HasNewBodyIdentity = HasFreshBodies(snapshot);
                }
            }
            if (snapshot == null) unavailableSince ??= utcNow;
            else unavailableSince = null;
            RecoveryDetail = "reason=" + reason + " cache=" + cached + " anchor=" + anchor + " overlap=" + overlap + " matched=" + matched + " " + identities;
            return snapshot;
        }

        private string IdentitySummary(IReadOnlyList<ChatItemInfo> items)
        {
            int count = Math.Min(items.Count, 8), identified = 0, known = 0;
            var anchors = new int[count];
            for (int i = 0; i < count; i++)
            {
                object? identity = items[i].Identity;
                anchors[i] = identity == null ? -2 : retained.FindIndex(row => ReferenceEquals(row.Identity, identity));
                if (identity != null) identified++;
                if (anchors[i] >= 0) known++;
            }
            return "sample=" + count + " ids=" + identified + " known=" + known + " anchors=" + (count == 0 ? "none" : string.Join(",", anchors));
        }
    }

    // The last assistant turn of a transcript. Text is every message body of that turn, joined by a line feed. A turn is Finished once
    // its footer is present and no later turn exists; whether the chat is still busy is a separate signal.
    internal sealed class ChatReplySnapshot
    {
        internal int Turn { get; set; }
        internal int BodyCount { get; set; }
        internal int ToolItems { get; set; }
        internal string Text { get; set; } = string.Empty;
        internal string StreamText { get; set; } = string.Empty;
        internal IReadOnlyList<object?> BodyIdentities { get; set; } = Array.Empty<object?>();
        internal object? HeaderIdentity { get; set; }
        internal IReadOnlyList<object?> PrecedingUserIdentities { get; set; } = Array.Empty<object?>();
        internal bool HasNewBodyIdentity { get; set; }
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
        internal const string NativeAssistantHeaderMarker = "NativeAssistantHeader";
        private const string RestoreHeader = "Restore Checkpoint";
        // Every message row carries a hidden "Pending" label. The reader adds this marker only while that label is on screen, which is
        // the short moment (about a second) a prompt typed during a reply is shown as pending. That row is the user's prompt: it has no
        // author header and, once the label is gone, nothing else tells it apart from reply text, so its identity is remembered.
        internal const string PendingVisibleMarker = "PendingVisible";
        // The same label found but not on screen (every row normally). Only counted in the diagnostic log line; it changes no decision.
        internal const string PendingHiddenMarker = "PendingHidden";
        private static readonly Regex CostFooter = new Regex(
            @"^The response (used the .+ model\. The response )?cost [\d.]+ credits?\.?$|^The response used the .+ model\.?$", RegexOptions.CultureInvariant);

        private enum Role { Header, Assistant, User, Footer, Tool, Unknown }

        internal static bool IsHeaderCandidate(ChatItemInfo item) => item.ChildCount <= 2 &&
            (item.Name.Length <= 60 || item.Markers.Contains(NativeAssistantHeaderMarker)) &&
            !item.Markers.Contains(LikeButton) && !item.Markers.Contains(BodyViewer) &&
            !item.Markers.Contains("toolCallExpander") && !item.Markers.Contains("HeaderSite") && !CostFooter.IsMatch(item.Name);

        internal static bool IsAssistantHeader(ChatItemInfo item) => IsHeaderCandidate(item) &&
            (item.Name == AssistantHeader || item.Markers.Contains(NativeAssistantHeaderMarker));

        // userRows: prompts already seen pending (identity and text). Rows seen pending now are added to it, so the caller keeps it between looks.
        internal static ChatReplySnapshot? LastReply(IReadOnlyList<ChatItemInfo> items, PendingPromptMemory? userRows = null)
        {
            if (items == null) throw new ArgumentNullException(nameof(items));
            if (userRows != null)
                foreach (ChatItemInfo pending in items)
                    if (pending.Markers.Contains(PendingVisibleMarker)) userRows.Remember(pending);
            var roles = new List<(Role Role, int Turn, string Name, object? Identity)>();
            var userHeaders = new HashSet<string>(StringComparer.Ordinal);
            string? turnRole = null;
            int turn = 0;
            foreach (ChatItemInfo item in items)
            {
                string name = IsAssistantHeader(item) ? AssistantHeader : item.Name;
                if (item.Markers.Contains(LikeButton)) { roles.Add((Role.Footer, turn, name, item.Identity)); turnRole = null; }
                else if (item.Markers.Contains(BodyViewer))
                {
                    bool prompt = item.Markers.Contains(PendingVisibleMarker) || (userRows != null && userRows.Knows(item, turnRole == "Assistant"));
                    roles.Add((prompt ? Role.User : turnRole == "Assistant" ? Role.Assistant : turnRole == "User" ? Role.User : Role.Unknown, turn, name, item.Identity));
                }
                else if (item.Markers.Contains("toolCallExpander") || item.Markers.Contains("HeaderSite")) roles.Add((Role.Tool, turn, name, item.Identity));
                else if (name.Length <= 200 && CostFooter.IsMatch(name)) { roles.Add((Role.Footer, turn, name, item.Identity)); turnRole = null; }
                else if (IsHeaderCandidate(item) &&
                    (turnRole != "Assistant" || name == AssistantHeader || name == RestoreHeader || userHeaders.Contains(name)))
                {
                    if (turnRole != "Assistant" && name != AssistantHeader && name != RestoreHeader) userHeaders.Add(name);
                    turn++;
                    roles.Add((Role.Header, turn, name, item.Identity));
                    turnRole = name == AssistantHeader ? "Assistant" : "User";
                }
                else roles.Add((Role.Unknown, turn, name, item.Identity));
            }
            int lastTurn = -1;
            foreach (var row in roles) if (row.Role == Role.Header && row.Name == AssistantHeader) lastTurn = row.Turn;
            if (lastTurn < 0) return null;
            var parts = roles.Where(row => row.Turn == lastTurn).ToList();
            var bodies = parts.Where(row => row.Role == Role.Assistant).ToList();
            var question = roles.Where(row => row.Turn == lastTurn - 1).ToList();
            bool hasQuestion = question.Any(row => row.Role == Role.Header && row.Name.Length != 0 && row.Name != AssistantHeader) &&
                question.Any(row => row.Role == Role.User);
            string streamText = string.Join("\n\n", bodies.Select(row => row.Name));
            int lastBody = parts.FindLastIndex(row => row.Role == Role.Assistant);
            // A following identified tool closes this body, not the reply. A footer alone can appear before text finishes.
            if (lastBody >= 0 && lastBody + 1 < parts.Count && parts[lastBody].Identity != null &&
                parts[lastBody + 1].Role == Role.Tool && parts[lastBody + 1].Identity != null)
                streamText += "\n\n";
            return new ChatReplySnapshot
            {
                Turn = lastTurn,
                BodyCount = bodies.Count,
                ToolItems = parts.Count(row => row.Role == Role.Tool),
                Text = string.Join("\n", bodies.Select(row => row.Name)),
                StreamText = streamText,
                BodyIdentities = bodies.Select(row => row.Identity).ToArray(),
                HeaderIdentity = parts.First(row => row.Role == Role.Header).Identity,
                PrecedingUserIdentities = hasQuestion
                    ? question.Where(row => row.Role == Role.Header || row.Role == Role.User).Select(row => row.Identity).ToArray()
                    : Array.Empty<object?>(),
                HasFooter = parts.Any(row => row.Role == Role.Footer),
                LaterTurns = turn - lastTurn
            };
        }
    }
}
