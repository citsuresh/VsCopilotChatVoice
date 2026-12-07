#nullable enable
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using VsCopilotChatVoice.Monitor;

namespace VsCopilotChatVoice.VisualStudio;

internal enum ChatTranscriptReadStatus { Complete, Windowed, Unavailable, CharacterLimit, NodeLimit, DepthLimit }

// Reads the transcript of one Copilot Chat session list from inside Visual Studio, through the same WPF automation peers that UI
// Automation clients see, but in this process: no client, no helper process, no keys or clicks. Each row whose peer class name is
// ChatMessageItem becomes a ChatItemInfo (its automation name and the automation ids of the parts inside it) and ChatTranscriptAnalyzer
// decides which rows are the last reply. The row's class name comes from its peer, not from the WPF element's type. UI thread only.
internal static class ChatTranscriptReader
{
    internal const string ItemClassName = "ChatMessageItem";
    private const int MaxRowNodes = 4000;
    private const int MaxDepth = 60;
    private const string PendingLabel = "Pending";

    // Keep the preceding question when exposed. Budgets cover the whole look, not each individual row.
    internal static List<ChatItemInfo> ReadTail(FrameworkElement sessionList, out int totalRows, out ChatTranscriptReadStatus status)
    {
        if (sessionList == null) throw new ArgumentNullException(nameof(sessionList));
        sessionList.Dispatcher.VerifyAccess();
        var items = new List<ChatItemInfo>();
        totalRows = 0;
        status = ChatTranscriptReadStatus.Unavailable;
        AutomationPeer? listPeer = UIElementAutomationPeer.CreatePeerForElement(sessionList);
        List<AutomationPeer>? rows = listPeer?.GetChildren();
        if (rows == null) return items;
        totalRows = rows.Count;
        int floor = Math.Max(0, rows.Count - ChatTranscriptBuffer.MaxRows);
        int budget = MaxRowNodes, characters = 0;
        bool assistant = false;
        status = floor == 0 ? ChatTranscriptReadStatus.Complete : ChatTranscriptReadStatus.Windowed;
        for (int i = rows.Count - 1; i >= floor; i--)
        {
            AutomationPeer row = rows[i];
            if (!string.Equals(row.GetClassName(), ItemClassName, StringComparison.Ordinal)) continue;
            ChatItemInfo? item = Describe(row, ref budget, ref characters, out ChatTranscriptReadStatus read);
            if (item == null) { status = read; return new List<ChatItemInfo>(); }
            bool header = item.Name == ChatTranscriptAnalyzer.AssistantHeader && ChatTranscriptAnalyzer.IsHeaderCandidate(item);
            if (assistant && (header || item.Markers.Contains(ChatTranscriptAnalyzer.LikeButton))) break;
            if (items.Count == 0 && item.Markers.Count == 0 && item.ChildCount <= 2 &&
                item.Name.StartsWith("Microsoft.VisualStudio.", StringComparison.Ordinal)) continue;
            items.Add(item);
            if (assistant && item.Name.Length != 0 && ChatTranscriptAnalyzer.IsHeaderCandidate(item)) break;
            if (header) assistant = true;
        }
        items.Reverse();
        return items;
    }

    internal static IReadOnlyList<object?>? ReadLogicalIdentities(FrameworkElement sessionList)
    {
        if (sessionList == null) throw new ArgumentNullException(nameof(sessionList));
        sessionList.Dispatcher.VerifyAccess();
        if (!(sessionList is ItemsControl control) || control.Items.Count > ChatTranscriptBuffer.MaxRows) return null;
        var identities = new List<object?>();
        foreach (object item in control.Items) identities.Add(ItemIdentity(item));
        return identities;
    }

    private static object? ItemIdentity(object? identity)
    {
        if (identity is FrameworkElement container) identity = container.DataContext;
        return identity is string || identity?.GetType().IsValueType == true ? null : identity;
    }

    private static ChatItemInfo? Describe(AutomationPeer row, ref int budget, ref int characters, out ChatTranscriptReadStatus status)
    {
        status = ChatTranscriptReadStatus.Complete;
        string name = row.GetName() ?? string.Empty;
        if (name.Length > ChatTranscriptBuffer.MaxChars - characters) { status = ChatTranscriptReadStatus.CharacterLimit; return null; }
        characters += name.Length;
        var markers = new HashSet<string>(StringComparer.Ordinal);
        status = CollectIds(row, markers, 0, false, ref budget);
        if (status != ChatTranscriptReadStatus.Complete) return null;
        object? identity = row is ItemAutomationPeer item ? item.Item :
            row is FrameworkElementAutomationPeer element && element.Owner is FrameworkElement owner ? owner.DataContext : null;
        // Containers and peers can be recycled; only the underlying reference-type item can anchor a missing header.
        return new ChatItemInfo(name, markers, row.GetChildren()?.Count ?? 0, ItemIdentity(identity));
    }

    internal static List<ChatItemInfo> ReadItems(FrameworkElement sessionList)
    {
        if (sessionList == null) throw new ArgumentNullException(nameof(sessionList));
        sessionList.Dispatcher.VerifyAccess();
        var items = new List<ChatItemInfo>();
        AutomationPeer? listPeer = UIElementAutomationPeer.CreatePeerForElement(sessionList);
        if (listPeer == null) return items;
        List<AutomationPeer>? rows = listPeer.GetChildren();
        if (rows == null) return items;
        int budget = MaxRowNodes, characters = 0;
        foreach (AutomationPeer row in rows)
        {
            if (!string.Equals(row.GetClassName(), ItemClassName, StringComparison.Ordinal)) continue;
            if (items.Count == ChatTranscriptBuffer.MaxRows) throw new InvalidOperationException("Transcript row budget exceeded.");
            ChatItemInfo? item = Describe(row, ref budget, ref characters, out ChatTranscriptReadStatus status);
            if (item == null) throw new InvalidOperationException("Transcript extraction unavailable: " + status);
            items.Add(item);
        }
        return items;
    }

    private static ChatTranscriptReadStatus CollectIds(AutomationPeer peer, HashSet<string> ids, int depth, bool inTool, ref int budget)
    {
        if (depth > MaxDepth) return ChatTranscriptReadStatus.DepthLimit;
        if (--budget < 0) return ChatTranscriptReadStatus.NodeLimit;
        string id = peer.GetAutomationId();
        inTool |= id == "toolCallExpander" || id == "HeaderSite";
        if (!string.IsNullOrEmpty(id) && (id != ChatTranscriptAnalyzer.BodyViewer || !inTool)) ids.Add(id);
        // Every row holds a hidden "Pending" label; it is on screen only for the moment a prompt typed during a reply is shown as pending.
        if (string.IsNullOrEmpty(id) && string.Equals(peer.GetName(), PendingLabel, StringComparison.Ordinal))
            ids.Add(peer.IsOffscreen() ? ChatTranscriptAnalyzer.PendingHiddenMarker : ChatTranscriptAnalyzer.PendingVisibleMarker);
        List<AutomationPeer>? children = peer.GetChildren();
        if (children != null)
            foreach (AutomationPeer child in children)
            {
                ChatTranscriptReadStatus status = CollectIds(child, ids, depth + 1, inTool, ref budget);
                if (status != ChatTranscriptReadStatus.Complete) return status;
            }
        return ChatTranscriptReadStatus.Complete;
    }
}
