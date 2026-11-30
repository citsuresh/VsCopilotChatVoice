#nullable enable
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation.Peers;
using VsCopilotChatVoice.Monitor;

namespace VsCopilotChatVoice.VisualStudio;

// Reads the transcript of one Copilot Chat session list from inside Visual Studio, through the same WPF automation peers that UI
// Automation clients see, but in this process: no client, no helper process, no keys or clicks. Each row whose peer class name is
// ChatMessageItem becomes a ChatItemInfo (its automation name and the automation ids of the parts inside it) and ChatTranscriptAnalyzer
// decides which rows are the last reply. The row's class name comes from its peer, not from the WPF element's type. UI thread only.
internal static class ChatTranscriptReader
{
    internal const string ItemClassName = "ChatMessageItem";
    private const int MaxRowNodes = 4000;
    private const int MaxDepth = 60;

    // Reads only the rows from the last assistant header ("GitHub Copilot") to the end, which is all that deciding the last reply needs.
    // Walking from the end keeps each look cheap however long the chat is. When there is no assistant header, every row is returned.
    internal static List<ChatItemInfo> ReadTail(FrameworkElement sessionList, out int totalRows)
    {
        if (sessionList == null) throw new ArgumentNullException(nameof(sessionList));
        sessionList.Dispatcher.VerifyAccess();
        var items = new List<ChatItemInfo>();
        totalRows = 0;
        AutomationPeer? listPeer = UIElementAutomationPeer.CreatePeerForElement(sessionList);
        List<AutomationPeer>? rows = listPeer?.GetChildren();
        if (rows == null) return items;
        var messageRows = new List<AutomationPeer>();
        foreach (AutomationPeer row in rows)
            if (string.Equals(row.GetClassName(), ItemClassName, StringComparison.Ordinal)) messageRows.Add(row);
        totalRows = messageRows.Count;
        int start = 0;
        for (int i = messageRows.Count - 1; i >= 0; i--)
            if (string.Equals(messageRows[i].GetName(), ChatTranscriptAnalyzer.AssistantHeader, StringComparison.Ordinal)) { start = i; break; }
        for (int i = start; i < messageRows.Count; i++) items.Add(Describe(messageRows[i]));
        return items;
    }

    private static ChatItemInfo Describe(AutomationPeer row)
    {
        var markers = new HashSet<string>(StringComparer.Ordinal);
        int budget = MaxRowNodes;
        CollectIds(row, markers, 0, ref budget);
        object? identity = row is ItemAutomationPeer item ? item.Item :
            row is FrameworkElementAutomationPeer element && element.Owner is FrameworkElement owner ? owner.DataContext : null;
        // Containers and peers can be recycled; only the underlying reference-type item can anchor a missing header.
        if (identity is FrameworkElement container) identity = container.DataContext;
        if (identity is string || identity?.GetType().IsValueType == true) identity = null;
        return new ChatItemInfo(row.GetName() ?? string.Empty, markers, row.GetChildren()?.Count ?? 0, identity);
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
        foreach (AutomationPeer row in rows)
        {
            if (!string.Equals(row.GetClassName(), ItemClassName, StringComparison.Ordinal)) continue;
            items.Add(Describe(row));
        }
        return items;
    }

    private static void CollectIds(AutomationPeer peer, HashSet<string> ids, int depth, ref int budget)
    {
        if (depth > MaxDepth || --budget < 0) return;
        string id = peer.GetAutomationId();
        if (!string.IsNullOrEmpty(id)) ids.Add(id);
        List<AutomationPeer>? children = peer.GetChildren();
        if (children == null) return;
        foreach (AutomationPeer child in children) CollectIds(child, ids, depth + 1, ref budget);
    }
}
