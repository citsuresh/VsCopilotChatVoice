using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using VsCopilotChatVoice.Monitor;
using VsCopilotChatVoice.VisualStudio;

internal static class ChatTranscriptReaderRegressionTests
{
    internal static int Verify()
    {
        Exception failure = null;
        int assertions = 0;
        var thread = new Thread(() =>
        {
            void Check(bool condition, string message)
            {
                assertions++;
                if (!condition) throw new InvalidOperationException(message);
            }
            try
            {
                object header = new object(), body = new object(), footer = new object();
                var row = new Row("Paragraph one.\n\nParagraph two.", body, ChatTranscriptAnalyzer.BodyViewer);
                var initial = Read(out int count, new Row("User", new object()), new Row("Question", new object(), ChatTranscriptAnalyzer.BodyViewer),
                    new Row("GitHub Copilot", header), row);
                Check(count == 4 && initial.Count == 4, "ReadTail did not retain the exposed question with the latest assistant tail.");
                Check(ReferenceEquals(initial[2].Identity, header) && ReferenceEquals(initial[3].Identity, body), "WPF row item identities were not captured.");
                Check(ChatTranscriptAnalyzer.LastReply(initial).PrecedingUserIdentities.Count == 2,
                    "Peer-backed extraction lost the first reply's question boundary.");
                var buffer = new ChatTranscriptBuffer();
                DateTime now = DateTime.UtcNow;
                buffer.Observe(initial, now);
                var tail = Read(out count, new Row("Paragraph one.\n\nParagraph two.\n\nFinal paragraph.", body, ChatTranscriptAnalyzer.BodyViewer),
                    new Row("Actions", footer, ChatTranscriptAnalyzer.LikeButton));
                ChatReplySnapshot recovered = buffer.Observe(tail, now)!;
                Check(count == 2 && recovered.Text == "Paragraph one.\n\nParagraph two.\n\nFinal paragraph." && recovered.Finished,
                    "Actual peer extraction failed to recover a finished headerless reply.");
                Check(buffer.Status == ChatTranscriptStatus.Recovered, "Peer-backed recovery was not reported.");

                object second = new object(), insertedTool = new object(), insertedBody = new object();
                buffer.Reset();
                buffer.Observe(Read(out _, new Row("GitHub Copilot", header), new Row("First.", body, ChatTranscriptAnalyzer.BodyViewer),
                    new Row("Second.", second, ChatTranscriptAnalyzer.BodyViewer), new Row("Actions", footer, ChatTranscriptAnalyzer.LikeButton)), now);
                var inserted = Read(out count, new Row("Second.", second, ChatTranscriptAnalyzer.BodyViewer),
                    new Row("Tool", insertedTool, "toolCallExpander"), new Row("Third.", insertedBody, ChatTranscriptAnalyzer.BodyViewer),
                    new Row("Actions", footer, ChatTranscriptAnalyzer.LikeButton));
                Check(count == 4 && ReferenceEquals(inserted[1].Identity, insertedTool) && ReferenceEquals(inserted[2].Identity, insertedBody),
                    "Peer extraction did not preserve inserted tool/body identities before a retained footer.");
                ChatReplySnapshot insertedReply = buffer.Observe(inserted, now)!;
                Check(insertedReply != null && insertedReply.Text == "First.\nSecond.\nThird." && insertedReply.BodyCount == 3 &&
                    insertedReply.ToolItems == 1 && insertedReply.Finished && buffer.Status == ChatTranscriptStatus.Recovered,
                    "Actual peer extraction failed to recover inserted rows before a retained footer.");

                object replacement = new object();
                row.DataContext = replacement;
                Check(ReferenceEquals(Read(out _, row)[0].Identity, replacement), "A recycled WPF container retained its previous item identity.");
                Check(Read(out _, new Row("Text identity", "not an identity", ChatTranscriptAnalyzer.BodyViewer))[0].Identity == null,
                    "Message text was used as an identity.");
                Check(Read(out _, new Row("Value identity", 42, ChatTranscriptAnalyzer.BodyViewer))[0].Identity == null,
                    "A boxed value was used as a stable reference identity.");
                Check(Read(out _, new Row("Missing identity", null, ChatTranscriptAnalyzer.BodyViewer))[0].Identity == null,
                    "A container/peer was used as an identity when the item identity was absent.");
                var list = new TranscriptList();
                list.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(row));
                Check(ReferenceEquals(ChatTranscriptReader.ReadItems(list)[0].Identity, replacement), "ReadItems and ReadTail exposed different identity rules.");
                var itemList = new TranscriptList();
                itemList.Rows.Add(new ItemPeer(body));
                itemList.Rows.Add(new ItemPeer(row));
                itemList.Rows.Add(new ItemPeer("not an identity"));
                var itemRows = ChatTranscriptReader.ReadItems(itemList);
                Check(ReferenceEquals(itemRows[0].Identity, body), "An item automation peer lost its underlying item identity.");
                Check(ReferenceEquals(itemRows[1].Identity, replacement), "An item peer used a recyclable container as its identity.");
                Check(itemRows[2].Identity == null, "An item peer used text as its identity.");
                var logical = new ItemsControl();
                logical.Items.Add(header);
                logical.Items.Add(row);
                IReadOnlyList<object> logicalIds = ChatTranscriptReader.ReadLogicalIdentities(logical);
                Check(logicalIds.Count == 2 && ReferenceEquals(logicalIds[0], header) && ReferenceEquals(logicalIds[1], replacement),
                    "Unrealized logical rows or container identities were not captured independently of exposed peers.");
                Check(ChatTranscriptReader.ReadLogicalIdentities(new ItemsControl()).Count == 0,
                    "An empty logical transcript was confused with an unsupported control.");
                Check(ChatTranscriptReader.ReadLogicalIdentities(list) == null, "An unsupported list fabricated a complete logical baseline.");
                logical.Items.Add("not an identity");
                Check(ChatTranscriptReader.ReadLogicalIdentities(logical)[2] == null, "Logical text became a stable item identity.");
                var oversized = new ItemsControl();
                for (int i = 0; i <= ChatTranscriptBuffer.MaxRows; i++) oversized.Items.Add(new object());
                Check(ChatTranscriptReader.ReadLogicalIdentities(oversized) == null, "An oversized logical baseline was silently truncated.");

                var longList = new TranscriptList();
                var ignored = new Row("Outside the bounded tail", new object());
                longList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(ignored));
                for (int i = 0; i < ChatTranscriptBuffer.MaxRows; i++)
                    longList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("Tail body", new object(), ChatTranscriptAnalyzer.BodyViewer)));
                var bounded = ChatTranscriptReader.ReadTail(longList, out count, out ChatTranscriptReadStatus status);
                Check(count == ChatTranscriptBuffer.MaxRows + 1 && bounded.Count == ChatTranscriptBuffer.MaxRows &&
                    status == ChatTranscriptReadStatus.Windowed && ignored.NameReads == 0,
                    "A long headerless transcript traversed rows outside its bounded tail.");
                Check(new ChatTranscriptBuffer().Observe(bounded, now) == null,
                    "Windowing fabricated an assistant turn from headerless bodies.");
                longList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("User", new object())));
                longList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("New question", new object(), ChatTranscriptAnalyzer.BodyViewer)));
                longList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("GitHub Copilot", new object())));
                longList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("New answer", new object(), ChatTranscriptAnalyzer.BodyViewer)));
                bounded = ChatTranscriptReader.ReadTail(longList, out count, out status);
                Check(bounded.Count == 4 && ChatTranscriptAnalyzer.LastReply(bounded).Text == "New answer" && ignored.NameReads == 0,
                    "A long history prevented a bounded new question/answer from being extracted.");

                var oversizedText = new Row(new string('x', ChatTranscriptBuffer.MaxChars + 1), new object(), ChatTranscriptAnalyzer.BodyViewer);
                var textList = new TranscriptList();
                textList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(oversizedText));
                Check(ChatTranscriptReader.ReadTail(textList, out _, out status).Count == 0 &&
                    status == ChatTranscriptReadStatus.CharacterLimit && oversizedText.ChildrenReads == 0,
                    "Oversized row text was walked or delivered before its character budget was checked.");
                var heavy = new Row("Many markers", new object()) { ExtraMarkers = 4000 };
                var heavyList = new TranscriptList();
                heavyList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(heavy));
                Check(ChatTranscriptReader.ReadTail(heavyList, out _, out status).Count == 0 && status == ChatTranscriptReadStatus.NodeLimit,
                    "An exhausted marker budget returned partially classified rows.");
                var deep = new Row("Deep markers", new object()) { MarkerDepth = 61 };
                var deepList = new TranscriptList();
                deepList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(deep));
                Check(ChatTranscriptReader.ReadTail(deepList, out _, out status).Count == 0 && status == ChatTranscriptReadStatus.DepthLimit,
                    "An exhausted depth budget returned partially classified rows.");
                var exactDepth = new TranscriptList();
                exactDepth.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("Exact depth", new object()) { MarkerDepth = 59 }));
                Check(ChatTranscriptReader.ReadTail(exactDepth, out _, out status).Count == 1 && status == ChatTranscriptReadStatus.Complete,
                    "The exact depth limit was rejected.");
                Check(ChatTranscriptReader.ReadTail(new FrameworkElement(), out _, out status).Count == 0 && status == ChatTranscriptReadStatus.Unavailable,
                    "An unavailable peer was reported as a successful empty transcript.");
                var exactList = new TranscriptList();
                exactList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row(new string('x', ChatTranscriptBuffer.MaxChars / 2), new object(), ChatTranscriptAnalyzer.BodyViewer)));
                exactList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row(new string('y', ChatTranscriptBuffer.MaxChars / 2), new object(), ChatTranscriptAnalyzer.BodyViewer)));
                Check(ChatTranscriptReader.ReadTail(exactList, out _, out status).Count == 2 && status == ChatTranscriptReadStatus.Complete,
                    "The exact aggregate character limit was rejected.");
                exactList.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("z", new object(), ChatTranscriptAnalyzer.BodyViewer)));
                Check(ChatTranscriptReader.ReadTail(exactList, out _, out status).Count == 0 && status == ChatTranscriptReadStatus.CharacterLimit,
                    "The aggregate character budget was reset per row.");
                var exactNodes = new TranscriptList();
                exactNodes.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("First markers", new object()) { ExtraMarkers = 1999 }));
                exactNodes.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("Second markers", new object()) { ExtraMarkers = 1999 }));
                Check(ChatTranscriptReader.ReadTail(exactNodes, out _, out status).Count == 2 && status == ChatTranscriptReadStatus.Complete,
                    "The exact aggregate marker-node limit was rejected.");
                exactNodes.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(new Row("One more", new object())));
                Check(ChatTranscriptReader.ReadTail(exactNodes, out _, out status).Count == 0 && status == ChatTranscriptReadStatus.NodeLimit,
                    "The marker-node budget was reset per row.");
                bool peerFailureSurfaced = false;
                try { Read(out _, new Row("Unavailable", new object()) { ThrowOnName = true }); }
                catch (InvalidOperationException error) { peerFailureSurfaced = error.Message == "Synthetic unavailable peer."; }
                Check(peerFailureSurfaced, "A failing peer was silently replaced with a successful empty transcript.");

                var nestedTool = new Row("Tool details must not be spoken", new object(), "toolCallExpander") { NestedBody = true };
                var nestedRows = Read(out _, new Row("GitHub Copilot", new object()), nestedTool,
                    new Row("Actual answer", new object(), ChatTranscriptAnalyzer.BodyViewer));
                ChatReplySnapshot nestedReply = ChatTranscriptAnalyzer.LastReply(nestedRows);
                Check(nestedReply.ToolItems == 1 && nestedReply.BodyCount == 1 && nestedReply.Text == "Actual answer",
                    "A body viewer nested inside a tool became assistant reply text.");
                var mixed = new Row("Actual answer with nested tool", new object(), ChatTranscriptAnalyzer.BodyViewer) { NestedBody = true };
                Check(ChatTranscriptAnalyzer.LastReply(Read(out _, new Row("GitHub Copilot", new object()), mixed)).Text == mixed.Text,
                    "A real body outside a nested tool was discarded.");
                Check(Read(out _, new Row("GitHub Copilot", new object()), new Row("Answer", new object(), ChatTranscriptAnalyzer.BodyViewer),
                    new Row("Microsoft.VisualStudio.Placeholder", new object())).Count == 2,
                    "A trailing view-model placeholder was treated as reply content.");
                Check(ChatTranscriptAnalyzer.LastReply(Read(out _, new Row("GitHub Copilot", new object()),
                    new Row("Microsoft.VisualStudio.RealAnswer", new object(), ChatTranscriptAnalyzer.BodyViewer))).Text == "Microsoft.VisualStudio.RealAnswer",
                    "Placeholder filtering removed a structurally identified body.");
                Check(ChatTranscriptAnalyzer.LastReply(Read(out _, new Row("GitHub Copilot", new object()),
                    new Row("GitHub Copilot", new object(), ChatTranscriptAnalyzer.BodyViewer))).BodyCount == 1,
                    "Body text matching the assistant label was mistaken for a header.");
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure != null) throw new InvalidOperationException("Transcript reader peer regression failed: " + failure.Message, failure);
        return assertions;
    }

    private static List<ChatItemInfo> Read(out int count, params Row[] rows)
    {
        var list = new TranscriptList();
        foreach (Row row in rows) list.Rows.Add(UIElementAutomationPeer.CreatePeerForElement(row));
        return ChatTranscriptReader.ReadTail(list, out count, out _);
    }

    private sealed class TranscriptList : FrameworkElement
    {
        internal readonly List<AutomationPeer> Rows = new List<AutomationPeer>();
        protected override AutomationPeer OnCreateAutomationPeer() => new ListPeer(this);
    }

    private sealed class ListPeer : FrameworkElementAutomationPeer
    {
        private readonly TranscriptList list;
        internal ListPeer(TranscriptList list) : base(list) { this.list = list; }
        protected override List<AutomationPeer> GetChildrenCore() => list.Rows;
    }

    private sealed class Row : FrameworkElement
    {
        internal readonly string Text;
        internal readonly string Marker;
        internal int NameReads;
        internal int ChildrenReads;
        internal int ExtraMarkers;
        internal int MarkerDepth;
        internal bool NestedBody;
        internal bool ThrowOnName;
        internal Row(string text, object identity, string marker = null) { Text = text; DataContext = identity; Marker = marker; }
        protected override AutomationPeer OnCreateAutomationPeer() => new RowPeer(this);
    }

    private sealed class ItemPeer : ItemAutomationPeer
    {
        internal ItemPeer(object item) : base(item, new ListBoxAutomationPeer(new ListBox())) { }
        protected override string GetNameCore() => "Item";
        protected override string GetClassNameCore() => ChatTranscriptReader.ItemClassName;
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
    }

    private sealed class RowPeer : FrameworkElementAutomationPeer
    {
        private readonly Row row;
        internal RowPeer(Row row) : base(row) { this.row = row; }
        protected override string GetNameCore()
        {
            row.NameReads++;
            if (row.ThrowOnName) throw new InvalidOperationException("Synthetic unavailable peer.");
            return row.Text;
        }
        protected override string GetClassNameCore() => ChatTranscriptReader.ItemClassName;
        protected override List<AutomationPeer> GetChildrenCore()
        {
            row.ChildrenReads++;
            var peers = new List<AutomationPeer>();
            if (row.Marker != null)
            {
                var marker = new FrameworkElement();
                AutomationProperties.SetAutomationId(marker, row.Marker);
                peers.Add(new FrameworkElementAutomationPeer(marker));
            }
            for (int i = 0; i < row.ExtraMarkers; i++) peers.Add(new FrameworkElementAutomationPeer(new FrameworkElement()));
            if (row.NestedBody)
            {
                var tool = new StackPanel();
                AutomationProperties.SetAutomationId(tool, "toolCallExpander");
                var body = new FrameworkElement();
                AutomationProperties.SetAutomationId(body, ChatTranscriptAnalyzer.BodyViewer);
                tool.Children.Add(body);
                peers.Add(new MarkerPeer(tool));
            }
            if (row.MarkerDepth > 0) peers.Add(new DepthPeer(new FrameworkElement(), row.MarkerDepth));
            return peers;
        }
    }

    private sealed class MarkerPeer : FrameworkElementAutomationPeer
    {
        private readonly StackPanel panel;
        internal MarkerPeer(StackPanel panel) : base(panel) { this.panel = panel; }
        protected override List<AutomationPeer> GetChildrenCore()
        {
            var peers = new List<AutomationPeer>();
            foreach (UIElement child in panel.Children) peers.Add(new FrameworkElementAutomationPeer((FrameworkElement)child));
            return peers;
        }
    }

    private sealed class DepthPeer : FrameworkElementAutomationPeer
    {
        private readonly int depth;
        internal DepthPeer(FrameworkElement element, int depth) : base(element) { this.depth = depth; }
        protected override List<AutomationPeer> GetChildrenCore() => depth == 0 ? new List<AutomationPeer>() :
            new List<AutomationPeer> { new DepthPeer(new FrameworkElement(), depth - 1) };
    }
}