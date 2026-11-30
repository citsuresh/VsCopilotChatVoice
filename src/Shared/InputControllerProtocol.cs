#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VsCopilotChatVoice.Input;

internal enum InputMessageKind { Offline, Bind, Bound, Start, Ready, Stop, Stopped, Complete, Cancel, Cancelled, Ignored, CaptureBackend, Failed, CaptureWindowMetadata, CaptureLevels, CaptureWindowLevels, Level, BindLevels, CaptureWindowLevelsStyle, PillStyle }

internal sealed class InputPillStyle
{
    internal string Color { get; }
    internal int Transparency { get; }
    internal InputPillStyle(string color, int transparency)
    {
        if (color == null || color.Length != 7 || color[0] != '#' ||
            !uint.TryParse(color.Substring(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _) ||
            transparency < 0 || transparency > 80)
            throw new ArgumentException("Invalid pill colour or transparency.");
        Color = color.ToUpperInvariant();
        Transparency = transparency;
    }
}

internal readonly struct InputMessage
{
    internal InputMessage(InputMessageKind kind, Guid session, long generation, int peer) : this(kind, session, generation, peer, null) { }

    internal InputMessage(InputMessageKind kind, Guid session, long generation, int peer, long? windowHandle, int? level = null, bool autoSend = false, bool livePreview = false, int recordSeconds = 0, bool computerAudio = false, InputPillStyle? pillStyle = null)
    {
        if (!Enum.IsDefined(typeof(InputMessageKind), kind) || peer <= 0 || generation < 0 ||
            (windowHandle.HasValue && (kind != InputMessageKind.Start || windowHandle.Value <= 0)) ||
            // Send-after-inserting is only ever requested by a Start frame that also carries the origin window.
            (autoSend && (kind != InputMessageKind.Start || !windowHandle.HasValue)) ||
            // So is the live transcript preview: a Start-only option that needs the origin window to place the pill.
            (livePreview && (kind != InputMessageKind.Start || !windowHandle.HasValue)) ||
            // So is the recording source choice (the computer's own audio instead of the microphone).
            (computerAudio && (kind != InputMessageKind.Start || !windowHandle.HasValue)) ||
            // The recording limit (seconds, 0 = the controller's own default) is also Start-only and needs the window; 10..300 otherwise.
            (recordSeconds != 0 && (kind != InputMessageKind.Start || !windowHandle.HasValue || recordSeconds < MinimumRecordSeconds || recordSeconds > MaximumRecordSeconds)) ||
            (kind == InputMessageKind.Level ? !level.HasValue || level.Value < 0 || level.Value > 1000 : level.HasValue) ||
            (kind == InputMessageKind.PillStyle ? pillStyle == null : pillStyle != null) ||
            (kind == InputMessageKind.Offline || kind == InputMessageKind.CaptureBackend || kind == InputMessageKind.CaptureWindowMetadata ||
             kind == InputMessageKind.CaptureLevels || kind == InputMessageKind.CaptureWindowLevels || kind == InputMessageKind.CaptureWindowLevelsStyle ? session != Guid.Empty || generation != 0 :
                session == Guid.Empty || ((kind == InputMessageKind.Bind || kind == InputMessageKind.BindLevels || kind == InputMessageKind.Bound || kind == InputMessageKind.PillStyle) ? generation != 0 : generation == 0)))
            throw new ArgumentException("Invalid input-controller message.");
        Kind = kind; Session = session; Generation = generation; Peer = peer; WindowHandle = windowHandle; Level = level; AutoSend = autoSend; LivePreview = livePreview; RecordSeconds = recordSeconds; ComputerAudio = computerAudio; PillStyle = pillStyle;
    }
    internal const int MinimumRecordSeconds = 10;
    internal const int MaximumRecordSeconds = 300;
    internal InputMessageKind Kind { get; }
    internal Guid Session { get; }
    internal long Generation { get; }
    internal int Peer { get; }
    internal long? WindowHandle { get; }
    internal int? Level { get; }
    internal InputPillStyle? PillStyle { get; }
    // Start only: the user's effective "send after inserting" choice at the moment recording starts. Never part of any other frame.
    internal bool AutoSend { get; }
    // Start only: show an interim transcript on the pill while recording. The flag never carries text; only the final pass is inserted.
    internal bool LivePreview { get; }
    // Start only: the longest recording the user allows, in seconds (10..300), or 0 when the controller should use its own default.
    internal int RecordSeconds { get; }
    // Start only: record the computer's own audio output instead of the microphone (the user's "Recording source" setting).
    internal bool ComputerAudio { get; }
}

// Status/appearance protocol: Level and negotiated PillStyle carry bounded scalars/RGB, never PCM, transcript, paths or draft content.
internal static class InputControllerProtocol
{
    internal const int MaximumFrameBytes = 128;
    internal static string PipeName(int owner)
    {
        if (owner <= 0) throw new ArgumentOutOfRangeException(nameof(owner));
        return "VsCopilotChatVoice.Input.1." + owner.ToString(CultureInfo.InvariantCulture);
    }
    internal static string Format(InputMessage value) => "1|" + value.Kind + "|" + value.Session.ToString("N") + "|" +
        value.Generation.ToString(CultureInfo.InvariantCulture) + "|" + value.Peer.ToString(CultureInfo.InvariantCulture) +
        (value.PillStyle != null ? "|" + value.PillStyle.Color + "|" + value.PillStyle.Transparency.ToString(CultureInfo.InvariantCulture) :
         value.WindowHandle.HasValue ? "|" + value.WindowHandle.Value.ToString(CultureInfo.InvariantCulture) + StartFlags(value) :
         value.Level.HasValue ? "|" + value.Level.Value.ToString(CultureInfo.InvariantCulture) : "");

    // The optional seventh Start field: "1" send after inserting, "2" live preview, "3" both. Absent when neither is on.
    // The eighth field (the recording limit in seconds) forces the seventh to be present, as "0" when neither option is on.
    private static string StartFlags(InputMessage value)
    {
        int flags = (value.AutoSend ? 1 : 0) | (value.LivePreview ? 2 : 0) | (value.ComputerAudio ? 4 : 0);
        string text = flags == 0 && value.RecordSeconds == 0 ? "" : "|" + flags.ToString(CultureInfo.InvariantCulture);
        return value.RecordSeconds == 0 ? text : text + "|" + value.RecordSeconds.ToString(CultureInfo.InvariantCulture);
    }

    internal static InputMessage Parse(string line)
    {
        if (line.Length > MaximumFrameBytes || line.IndexOf('\r') >= 0 || line.IndexOf('\n') >= 0)
            throw new InvalidDataException("Invalid input-controller frame.");
        string[] fields = line.Split('|');
        if ((fields.Length < 5 || fields.Length > 8) || fields[0] != "1" ||
            !Enum.TryParse(fields[1], false, out InputMessageKind kind) || kind.ToString() != fields[1] ||
            !Guid.TryParseExact(fields[2], "N", out Guid session) ||
            !long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out long generation) ||
            !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out int peer))
            throw new InvalidDataException("Invalid input-controller frame.");
        if (kind == InputMessageKind.PillStyle)
        {
            if (fields.Length != 7 || !int.TryParse(fields[6], NumberStyles.None, CultureInfo.InvariantCulture, out int transparency) ||
                fields[6] != transparency.ToString(CultureInfo.InvariantCulture))
                throw new InvalidDataException("Invalid input-controller pill style.");
            try { return new InputMessage(kind, session, generation, peer, null, pillStyle: new InputPillStyle(fields[5], transparency)); }
            catch (ArgumentException error) { throw new InvalidDataException("Invalid input-controller pill style.", error); }
        }
        long? windowHandle = null;
        int? level = null;
        bool autoSend = false, livePreview = false, computerAudio = false;
        int recordSeconds = 0;
        // The optional seventh field is exactly "1", "2" or "3" ("0" only when a recording limit follows) and only a Start frame
        // (which must carry the window) may have it. The optional eighth field is the recording limit in plain decimal seconds.
        if (fields.Length >= 7)
        {
            if ((fields[6].Length != 1 || fields[6][0] < '1' || fields[6][0] > '7') && !(fields[6] == "0" && fields.Length == 8) || kind != InputMessageKind.Start)
                throw new InvalidDataException("Invalid input-controller send metadata.");
            int flags = fields[6][0] - '0';
            autoSend = (flags & 1) != 0;
            livePreview = (flags & 2) != 0;
            computerAudio = (flags & 4) != 0;
        }
        if (fields.Length == 8)
        {
            if (!int.TryParse(fields[7], NumberStyles.None, CultureInfo.InvariantCulture, out recordSeconds) || fields[7] != recordSeconds.ToString(CultureInfo.InvariantCulture) ||
                recordSeconds < InputMessage.MinimumRecordSeconds || recordSeconds > InputMessage.MaximumRecordSeconds)
                throw new InvalidDataException("Invalid input-controller recording limit.");
        }
        if (fields.Length >= 6)
        {
            if (!long.TryParse(fields[5], NumberStyles.None, CultureInfo.InvariantCulture, out long handle) ||
                (kind == InputMessageKind.Level ? handle < 0 || handle > 1000 : handle <= 0) ||
                fields[5] != handle.ToString(CultureInfo.InvariantCulture))
                throw new InvalidDataException("Invalid input-controller window metadata.");
            if (kind == InputMessageKind.Level) level = (int)handle;
            else windowHandle = handle;
        }
        try { return new InputMessage(kind, session, generation, peer, windowHandle, level, autoSend, livePreview, recordSeconds, computerAudio); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid input-controller frame.", error); }
    }

    internal static async Task<InputMessage> ReadAsync(PipeStream pipe, CancellationToken cancel)
    {
        var buffer = new byte[MaximumFrameBytes];
        var single = new byte[1];
        int count = 0;
        // Framework pipe reads are not reliably preempted by their token alone.
        using var abort = cancel.Register(pipe.Dispose);
        try
        {
            while (true)
            {
                if (await pipe.ReadAsync(single, 0, 1, cancel).ConfigureAwait(false) == 0)
                    throw new EndOfStreamException("Input controller disconnected.");
                if (single[0] == 10) return Parse(Encoding.ASCII.GetString(buffer, 0, count));
                if (single[0] < 32 || single[0] > 126 || count == buffer.Length)
                    throw new InvalidDataException("Invalid input-controller frame.");
                buffer[count++] = single[0];
            }
        }
        catch (IOException) when (cancel.IsCancellationRequested) { throw new OperationCanceledException(cancel); }
        catch (ObjectDisposedException) when (cancel.IsCancellationRequested) { throw new OperationCanceledException(cancel); }
    }

    internal static async Task WriteAsync(PipeStream pipe, InputMessage message, CancellationToken cancel)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(Format(message) + "\n");
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        using var abort = deadline.Token.Register(pipe.Dispose);
        await pipe.WriteAsync(bytes, 0, bytes.Length, deadline.Token).ConfigureAwait(false);
        await pipe.FlushAsync(deadline.Token).ConfigureAwait(false);
    }
}
