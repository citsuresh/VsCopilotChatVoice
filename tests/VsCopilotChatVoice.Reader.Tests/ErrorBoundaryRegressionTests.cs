#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using ReadAlongTrial;
using VsCopilotChatVoice.Lifetime;

internal static class ErrorBoundaryRegressionTests
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int assertions;
    private static void Check(bool condition, string message)
    { assertions++; if (!condition) throw new InvalidOperationException(message); }
    private static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T error) { Check(true, "Expected failure propagated."); return error; }
        throw new InvalidOperationException("Expected failure was hidden.");
    }
    private static object? Invoke(Type type, string name, params object?[] args)
    {
        try { return (type.GetMethod(name, Static) ?? throw new MissingMethodException(type.FullName, name)).Invoke(null, args); }
        catch (TargetInvocationException error) when (error.InnerException != null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }
    private sealed class Resource : IDisposable
    {
        private readonly Action dispose;
        internal Resource(Action dispose) { this.dispose = dispose; }
        public void Dispose() => dispose();
    }
    private static void Cleanup(Action<IDisposable?[]> dispose)
    {
        var order = new List<int>();
        var first = new IOException("Synthetic owned cleanup failure.");
        var last = new InvalidOperationException("Synthetic last cleanup failure.");
        var error = Throws<AggregateException>(() => dispose(new IDisposable?[]
        {
            new Resource(() => { order.Add(1); throw first; }), null,
            new Resource(() => order.Add(2)), new Resource(() => { order.Add(3); throw last; })
        }));
        Check(order.SequenceEqual(new[] { 1, 2, 3 }), "A failed resource skipped remaining cleanup.");
        Check(error.InnerExceptions.SequenceEqual(new Exception[] { first, last }), "Cleanup lost failures or replaced them with success.");
        order.Clear(); dispose(new IDisposable?[] { null, new Resource(() => order.Add(1)) });
        Check(order.SequenceEqual(new[] { 1 }), "Ordinary cleanup changed.");
    }
    internal static int Run(string dll)
    {
        assertions = 0;
        try
        {
            Cleanup(resources => OwnedResourceCleanup.DisposeAll(resources));
            var retired = new List<int>();
            Throws<AggregateException>(() => OwnedResourceCleanup.RunAll(
                () => { retired.Add(1); throw new IOException("Synthetic Reader close failure."); },
                () => retired.Add(2), () => retired.Add(3)));
            Check(retired.SequenceEqual(new[] { 1, 2, 3 }), "An early close failure skipped timer or speech retirement.");
            bool acknowledged = false, finalStatus = false;
            Action failedSpeechDispose = () => throw new IOException("Synthetic unverified speech disposal.");
            Throws<AggregateException>(() => OwnedResourceCleanup.RunAll(
                () => { failedSpeechDispose(); acknowledged = true; }, () => finalStatus = true));
            Check(!acknowledged && finalStatus, "Failed physical disposal acknowledged silence or skipped final status.");
            Assembly extension = Assembly.LoadFrom(Path.GetFullPath(dll));
            Type cleanup = extension.GetType("VsCopilotChatVoice.Lifetime.OwnedResourceCleanup", true)!;
            Cleanup(resources => Invoke(cleanup, "DisposeAll", (object)resources));
            string sentinel = @"synthetic private reply C:\isolated\recording.wav";
            foreach (Exception error in new Exception[] { new IOException(sentinel), new UnauthorizedAccessException(sentinel),
                new AggregateException(sentinel, new IOException(sentinel)) })
            {
                using var output = new StringWriter();
                int exit = (int)Invoke(typeof(Program), "ReportFailure", error, output)!;
                Check(exit == 1 && output.ToString().Contains(error.GetType().Name), "Reader failure was reported as successful or anonymous.");
                Check(!output.ToString().Contains(sentinel) && !output.ToString().Contains("recording.wav") && !output.ToString().Contains("C:\\"),
                    "Reader diagnostics exposed exception content or paths.");
            }
            Type backend = extension.GetType("VsCopilotChatVoice.VisualStudio.ReaderSpeechBackend", true)!;
            var errors = new List<Exception>(); int released = 0;
            Invoke(backend, "ReleaseAfterCompletion", new Action(() => released++), new Action<Exception>(errors.Add));
            Check(released == 1 && errors.Count == 0, "Ordinary deferred audio release changed.");
            var releaseFailure = new IOException(sentinel);
            Invoke(backend, "ReleaseAfterCompletion", new Action(() => throw releaseFailure), new Action<Exception>(errors.Add));
            Check(errors.Count == 1 && ReferenceEquals(errors[0], releaseFailure), "Deferred audio restoration failure was swallowed.");
            Throws<InvalidOperationException>(() => Invoke(backend, "ReleaseAfterCompletion", new Action(() => throw releaseFailure),
                new Action<Exception>(_ => throw new InvalidOperationException("Synthetic reporting failure."))));
            // Pause/resume move other-application audio only after an acknowledged state change.
            int applied = 0; errors.Clear();
            bool Acknowledge(System.Threading.Tasks.Task<bool> ack, Action apply) =>
                ((System.Threading.Tasks.Task<bool>)Invoke(backend, "ApplyAfterAcknowledgementAsync",
                    new Func<System.Threading.Tasks.Task<bool>>(() => ack), apply, new Action<Exception>(errors.Add))!).GetAwaiter().GetResult();
            Check(Acknowledge(System.Threading.Tasks.Task.FromResult(true), () => applied++) && applied == 1 && errors.Count == 0,
                "An acknowledged pause/resume did not change other-application audio exactly once.");
            Check(!Acknowledge(System.Threading.Tasks.Task.FromResult(false), () => applied++) && applied == 1,
                "An unacknowledged pause/resume changed other-application audio.");
            Check(Acknowledge(System.Threading.Tasks.Task.FromResult(true), () => throw releaseFailure) && errors.Count == 1 && ReferenceEquals(errors[0], releaseFailure),
                "A failed pause/resume audio change was hidden or failed the acknowledged state change.");
            Throws<IOException>(() => Acknowledge(System.Threading.Tasks.Task.FromException<bool>(new IOException("Synthetic worker failure.")), () => applied++));
            Throws<OperationCanceledException>(() => Acknowledge(System.Threading.Tasks.Task.FromCanceled<bool>(new System.Threading.CancellationToken(true)), () => applied++));
            Check(applied == 1, "A faulted or cancelled pause/resume acknowledgement changed other-application audio.");
            Console.WriteLine("PASS: " + assertions + " error boundary assertions."); return 0;
        }
        catch (Exception error) { Console.Error.WriteLine("FAIL: error boundaries after " + assertions + " assertions: " + error.GetType().Name); return 1; }
    }
}