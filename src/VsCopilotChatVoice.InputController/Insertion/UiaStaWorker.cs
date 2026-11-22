#nullable enable
using System;
using System.Collections.Concurrent;
using System.Threading;

namespace VsCopilotChatVoice.Gestures;

// One dedicated STA thread that runs every UI Automation job, one at a time, each under a bounded wait. A job that does
// not finish in time poisons the worker: the thread may be stuck inside the target process, so nothing more is queued
// behind it and no replacement thread is started. The caller learns whether the timed-out job had started (and so may
// still complete and mutate) or was abandoned before it ran (and so never will).
internal sealed class UiaStaWorker : IDisposable
{
    internal static readonly TimeSpan MinimumTimeout = TimeSpan.FromMilliseconds(50);
    internal static readonly TimeSpan MaximumTimeout = TimeSpan.FromSeconds(60);

    private const int Queued = 0, Running = 1, Finished = 2, Abandoned = 3;

    private sealed class Job
    {
        internal int State;
        internal Action Body = null!;
        internal readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
    }

    private readonly BlockingCollection<Job> queue = new BlockingCollection<Job>();
    private readonly object gate = new object();
    private readonly string name;
    private Thread? thread;
    private bool poisoned;
    private bool disposed;

    internal UiaStaWorker(string name = "VsCopilotChatVoice UIA STA")
    {
        this.name = string.IsNullOrWhiteSpace(name) ? throw new ArgumentException("A thread name is required.", nameof(name)) : name;
    }

    // Test and diagnostics access only.
    internal bool Poisoned { get { lock (gate) return poisoned; } }
    internal int WorkerThreadId { get { lock (gate) return thread == null ? 0 : thread.ManagedThreadId; } }
    internal ApartmentState? WorkerApartment { get { lock (gate) return thread?.GetApartmentState(); } }

    internal T Run<T>(Func<T> function, TimeSpan timeout)
    {
        if (function == null) throw new ArgumentNullException(nameof(function));
        if (timeout < MinimumTimeout || timeout > MaximumTimeout) throw new ArgumentOutOfRangeException(nameof(timeout));
        var job = new Job();
        T result = default!;
        Exception? failure = null;
        job.Body = () =>
        {
            try { result = function(); }
            catch (Exception ex) { failure = ex; }
        };
        lock (gate)
        {
            if (disposed) throw new UiaProviderException(UiaProviderRefusal.WorkerDisposed);
            if (poisoned) throw new UiaProviderException(UiaProviderRefusal.WorkerFaulted);
            if (thread != null && Thread.CurrentThread == thread)
                throw new InvalidOperationException("A UI Automation job cannot start another job on the worker thread.");
            if (thread == null)
            {
                thread = new Thread(Loop) { IsBackground = true, Name = name };
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
            }
            queue.Add(job);
        }

        if (!job.Done.Wait(timeout))
        {
            // Queued -> Abandoned: the job will never run. Running: it may still finish and mutate later.
            bool neverRan = Interlocked.CompareExchange(ref job.State, Abandoned, Queued) == Queued;
            if (neverRan || Volatile.Read(ref job.State) != Finished)
            {
                lock (gate) poisoned = true;
                throw new UiaProviderException(UiaProviderRefusal.WorkerTimeout, operationMayHaveRun: !neverRan);
            }
        }
        if (failure != null) throw new UiaWorkerJobException(failure);
        return result;
    }

    private void Loop()
    {
        foreach (Job job in queue.GetConsumingEnumerable())
        {
            if (Interlocked.CompareExchange(ref job.State, Running, Queued) != Queued) continue;
            try { job.Body(); }
            finally
            {
                Volatile.Write(ref job.State, Finished);
                job.Done.Set();
            }
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
        }
        queue.CompleteAdding();
        Thread? current;
        lock (gate) current = thread;
        // A hung thread is a background thread: do not wait for it.
        if (current != null && !poisoned && Thread.CurrentThread != current) current.Join(TimeSpan.FromMilliseconds(500));
    }
}

// Wraps the exception a job threw so callers can tell a job fault from a worker refusal.
internal sealed class UiaWorkerJobException : Exception
{
    internal UiaWorkerJobException(Exception inner) : base("A UI Automation job faulted.", inner) { }
}
