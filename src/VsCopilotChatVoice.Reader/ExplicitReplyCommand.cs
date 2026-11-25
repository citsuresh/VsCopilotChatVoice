#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Bridge;
using VsCopilotChatVoice.Speech;

namespace ReadAlongTrial;

internal static class ExplicitReplyCommand
{
    internal static async Task<int> RunAsync(string[] args)
    {
        if (args.Length != 2 || !int.TryParse(args[1], out int pid) || pid <= 0)
        { Console.Error.WriteLine("Use --deliver-native-reply <VS-pid> with one explicit-reply JSON frame on standard input."); return 2; }
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            using Stream input = Console.OpenStandardInput();
            using var close = timeout.Token.Register(input.Dispose);
            var reader = new BoundedLineReader(input, BridgeProtocol.MaxBytes, true);
            ExplicitReplyRequest request = ExplicitReplyProtocol.ParseRequest(await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false) ??
                throw new EndOfStreamException("No explicit reply frame supplied."));
            request.ClientPid = Process.GetCurrentProcess().Id;
            ExplicitReplyResponse response = await ExplicitReplyClient.DeliverAsync(ExplicitReplyProtocol.PipeName(pid), pid,
                request, timeout.Token).ConfigureAwait(false);
            Console.WriteLine("Explicit reply: " + response.Code + ". No automatic playback or Send requested.");
            return response.Code == "Added" || response.Code == "Duplicate" ? 0 : 1;
        }
        catch (Exception error) when (error is IOException || error is InvalidDataException || error is UnauthorizedAccessException || error is OperationCanceledException ||
            error is ObjectDisposedException || error is System.ComponentModel.Win32Exception || error is System.Text.DecoderFallbackException ||
            error is System.Text.EncoderFallbackException)
        {
            Console.Error.WriteLine("Explicit reply delivery failed: " + error.GetType().Name + ". No automatic retry; retain the reply ID for reconciliation.");
            return 1;
        }
    }
}