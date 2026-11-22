#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace VsCopilotChatVoice.Input;

internal enum InputMessageKind { Offline, Bind, Bound, Start, Ready, Stop, Stopped, Complete, Cancel, Cancelled, Ignored, CaptureBackend, Failed }

internal readonly struct InputMessage
{
    internal InputMessage(InputMessageKind kind, Guid session, long generation, int peer)
    {
        if (!Enum.IsDefined(typeof(InputMessageKind), kind) || peer <= 0 || generation < 0 ||
            (kind == InputMessageKind.Offline || kind == InputMessageKind.CaptureBackend ? session != Guid.Empty || generation != 0 :
                session == Guid.Empty || ((kind == InputMessageKind.Bind || kind == InputMessageKind.Bound) ? generation != 0 : generation == 0)))
            throw new ArgumentException("Invalid input-controller message.");
        Kind = kind; Session = session; Generation = generation; Peer = peer;
    }
    internal InputMessageKind Kind { get; }
    internal Guid Session { get; }
    internal long Generation { get; }
    internal int Peer { get; }
}

// Status-only protocol: no audio, engine paths, transcript or draft content can be represented.
internal static class InputControllerProtocol
{
    internal const int MaximumFrameBytes = 128;
    internal static string PipeName(int owner)
    {
        if (owner <= 0) throw new ArgumentOutOfRangeException(nameof(owner));
        return "VsCopilotChatVoice.Input.1." + owner.ToString(CultureInfo.InvariantCulture);
    }
    internal static string Format(InputMessage value) => "1|" + value.Kind + "|" + value.Session.ToString("N") + "|" +
        value.Generation.ToString(CultureInfo.InvariantCulture) + "|" + value.Peer.ToString(CultureInfo.InvariantCulture);

    internal static InputMessage Parse(string line)
    {
        if (line.Length > MaximumFrameBytes || line.IndexOf('\r') >= 0 || line.IndexOf('\n') >= 0)
            throw new InvalidDataException("Invalid input-controller frame.");
        string[] fields = line.Split('|');
        if (fields.Length != 5 || fields[0] != "1" ||
            !Enum.TryParse(fields[1], false, out InputMessageKind kind) || kind.ToString() != fields[1] ||
            !Guid.TryParseExact(fields[2], "N", out Guid session) ||
            !long.TryParse(fields[3], NumberStyles.None, CultureInfo.InvariantCulture, out long generation) ||
            !int.TryParse(fields[4], NumberStyles.None, CultureInfo.InvariantCulture, out int peer))
            throw new InvalidDataException("Invalid input-controller frame.");
        try { return new InputMessage(kind, session, generation, peer); }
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
