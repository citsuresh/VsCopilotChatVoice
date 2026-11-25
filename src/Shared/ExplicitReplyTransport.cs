#nullable enable
using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Ipc;
using VsCopilotChatVoice.Speech;

namespace VsCopilotChatVoice.Bridge;

internal sealed class ExplicitReplyServer : IDisposable
{
    private readonly object sync = new object();
    private readonly string name;
    private readonly Guid instance;
    private readonly TimeSpan timeout;
    private readonly Func<ExplicitReplyRequest, CancellationToken, Task<string>> receive;
    private readonly Action<Exception> report;
    private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    private NamedPipeServerStream? active;
    private bool disposed;
    internal Task Completion { get; }

    internal ExplicitReplyServer(string name, Guid instance,
        Func<ExplicitReplyRequest, CancellationToken, Task<string>> receive, Action<Exception> report, TimeSpan? timeout = null)
    {
        if (string.IsNullOrWhiteSpace(name) || !name.StartsWith("VsCopilotChatVoice.Replies.", StringComparison.Ordinal) ||
            name.Length > 200 || name.IndexOf('\\') >= 0) throw new ArgumentException("Invalid reply endpoint.", nameof(name));
        if (instance == Guid.Empty) throw new ArgumentException("An instance lifetime is required.", nameof(instance));
        this.name = name; this.instance = instance;
        this.receive = receive ?? throw new ArgumentNullException(nameof(receive));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        this.timeout = timeout ?? TimeSpan.FromSeconds(15);
        if (this.timeout <= TimeSpan.Zero || this.timeout > TimeSpan.FromMinutes(1)) throw new ArgumentOutOfRangeException(nameof(timeout));
        active = CreatePipe();
        Completion = Task.Run(RunAsync);
    }

    private NamedPipeServerStream CreatePipe() => new NamedPipeServerStream(name, PipeDirection.InOut, 1,
        PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, BridgeProtocol.MaxBytes, PipePeerIdentity.UserOnlySecurity());

    private async Task RunAsync()
    {
        while (!lifetime.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            lock (sync) { if (disposed) return; pipe = active ?? (active = CreatePipe()); }
            using (pipe)
            {
                try
                {
                    // Closing the owned pipe cancels I/O without net48 callbacks outliving its handle.
                    await pipe.WaitForConnectionAsync().ConfigureAwait(false);
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
                    deadline.CancelAfter(timeout);
                    using (deadline.Token.Register(pipe.Dispose))
                    {
                        deadline.Token.ThrowIfCancellationRequested();
                        uint peer = PipePeerIdentity.Client(pipe);
                        byte[] greeting = BridgeProtocol.Serialize(new ExplicitReplyResponse { InstanceId = instance, Code = "Ready" });
                        await pipe.WriteAsync(greeting, 0, greeting.Length, CancellationToken.None).ConfigureAwait(false);
                        var reader = new BoundedLineReader(pipe, BridgeProtocol.MaxBytes, true);
                        ExplicitReplyRequest? request = null;
                        string code;
                        try { request = ExplicitReplyProtocol.ParseRequest(await reader.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) ?? throw new EndOfStreamException()); }
                        catch (InvalidDataException error) { report(error); }
                        deadline.Token.ThrowIfCancellationRequested();
                        if (request == null) code = "Malformed";
                        else if (request.ClientPid != peer) code = "PeerMismatch";
                        else if (request.InstanceId != instance) code = "WrongInstance";
                        else code = await ReceiveAsync(request, deadline.Token).ConfigureAwait(false);
                        deadline.Token.ThrowIfCancellationRequested();
                        if (code != "Added" && code != "Duplicate") report(new InvalidDataException("Explicit reply refused: " + code));
                        byte[] bytes = BridgeProtocol.Serialize(new ExplicitReplyResponse { InstanceId = instance, RequestId = request?.RequestId ?? Guid.Empty, Code = code });
                        await pipe.WriteAsync(bytes, 0, bytes.Length, CancellationToken.None).ConfigureAwait(false);
                    }
                }
                catch (Exception error) when (error is IOException || error is ObjectDisposedException ||
                    error is OperationCanceledException || error is System.ComponentModel.Win32Exception || error is System.Text.DecoderFallbackException)
                { if (!lifetime.IsCancellationRequested) report(error); }
                finally { lock (sync) { if (ReferenceEquals(active, pipe)) active = null; } }
            }
        }
    }

    private async Task<string> ReceiveAsync(ExplicitReplyRequest request, CancellationToken cancellation)
    {
        Task<string> pending = receive(request, cancellation);
        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        using (cancellation.Register(() => cancelled.TrySetResult(true)))
        {
            if (await Task.WhenAny(pending, cancelled.Task).ConfigureAwait(false) != pending)
            {
                _ = pending.ContinueWith(task => report(task.Exception!.GetBaseException()), CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                cancellation.ThrowIfCancellationRequested();
            }
            string result = await pending.ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            return result;
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            if (disposed) return;
            disposed = true; lifetime.Cancel(); active?.Dispose();
        }
    }
}

internal static class ExplicitReplyClient
{
    internal static async Task<ExplicitReplyResponse> DeliverAsync(string name, int serverPid, ExplicitReplyRequest request,
        CancellationToken cancellation)
    {
        byte[] bytes = BridgeProtocol.Serialize(request);
        ExplicitReplyProtocol.ParseRequest(System.Text.Encoding.UTF8.GetString(bytes));
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);
        using var close = deadline.Token.Register(pipe.Dispose);
        await pipe.ConnectAsync(deadline.Token).ConfigureAwait(false);
        if (PipePeerIdentity.Server(pipe) != serverPid) throw new UnauthorizedAccessException("Unexpected reply server process.");
        var reader = new BoundedLineReader(pipe, BridgeProtocol.MaxBytes, true);
        ExplicitReplyResponse greeting = ExplicitReplyProtocol.ParseResponse(await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false) ??
            throw new EndOfStreamException("The reply endpoint disconnected before its handshake."));
        if (greeting.Code != "Ready" || greeting.RequestId != Guid.Empty || greeting.InstanceId != request.InstanceId)
            throw new InvalidDataException("The explicit reply instance handshake was refused before content transfer.");
        await pipe.WriteAsync(bytes, 0, bytes.Length, deadline.Token).ConfigureAwait(false);
        ExplicitReplyResponse reply = ExplicitReplyProtocol.ParseResponse(await reader.ReadLineAsync(deadline.Token).ConfigureAwait(false) ??
            throw new EndOfStreamException("The reply endpoint disconnected."));
        if (reply.RequestId != request.RequestId || reply.InstanceId != request.InstanceId)
            throw new InvalidDataException("Uncorrelated explicit reply acknowledgement.");
        return reply;
    }
}