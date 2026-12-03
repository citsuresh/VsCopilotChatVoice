using System;
using System.Collections.Generic;
using System.Globalization;
using VsCopilotChatVoice.History;

namespace VsCopilotChatVoice.VisualStudio;

internal static class CopiedReply
{
    internal const string SourceMetadata = "ManuallyCopiedPlainText";
    internal const int MaxTextUnits = 100000;

    internal static CapturedReply Read(Func<string> readClipboard)
    {
        if (readClipboard == null) throw new ArgumentNullException(nameof(readClipboard));
        string text = readClipboard();
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Copy a finished reply as text before choosing Read copied reply.");
        if (text.Length > MaxTextUnits) throw new ArgumentException("Copied replies must not exceed 100000 characters.");
        for (int i = 0; i < text.Length; i++)
        {
            char value = text[i];
            if (char.IsHighSurrogate(value) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) { i++; continue; }
            if (char.IsSurrogate(value) || (char.IsControl(value) && value != '\r' && value != '\n' && value != '\t'))
                throw new ArgumentException("Copied text contains unsupported control characters or invalid Unicode.");
        }
        var blocks = new List<CapturedReplyBlock>();
        foreach (string line in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (blocks.Count == CapturedReplyCatalog.MaxBlocksPerVariant)
                throw new ArgumentException("Copied replies must not exceed 128 readable lines. Copy a smaller reply or selection.");
            blocks.Add(new CapturedReplyBlock("copied-" + blocks.Count.ToString(CultureInfo.InvariantCulture), "paragraph", line, 0));
        }
        return new CapturedReply(Guid.NewGuid().ToString("N"), blocks.ToArray(), null, SourceMetadata, text.Length, DateTimeOffset.UtcNow);
    }
}