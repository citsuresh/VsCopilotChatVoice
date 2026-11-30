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
                Check(count == 4 && initial.Count == 2, "ReadTail did not keep only the latest assistant tail.");
                Check(ReferenceEquals(initial[0].Identity, header) && ReferenceEquals(initial[1].Identity, body), "WPF row item identities were not captured.");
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
        return ChatTranscriptReader.ReadTail(list, out count);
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
        protected override string GetNameCore() => row.Text;
        protected override string GetClassNameCore() => ChatTranscriptReader.ItemClassName;
        protected override List<AutomationPeer> GetChildrenCore()
        {
            var peers = new List<AutomationPeer>();
            if (row.Marker != null)
            {
                var marker = new FrameworkElement();
                AutomationProperties.SetAutomationId(marker, row.Marker);
                peers.Add(new FrameworkElementAutomationPeer(marker));
            }
            return peers;
        }
    }
}