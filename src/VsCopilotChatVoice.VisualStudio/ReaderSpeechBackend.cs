using System;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.Speech;

namespace VsCopilotChatVoice.VisualStudio;

internal interface IReaderSpeechBackend
{
    Task<IReaderSpeechSession> LaunchAsync(CancellationToken cancellation);
}

internal interface IReaderSpeechSession : IDisposable
{
    event Action<long, int> Progress;
    event Action<long> Completed;
    event Action<string> Faulted;
    Task<long> SpeakAsync(string text, CancellationToken cancellation);
    Task<bool> PauseAsync(long generation, CancellationToken cancellation);
    Task<bool> ResumeAsync(long generation, CancellationToken cancellation);
    // Teardown must remain safe off-dispatcher when a cancelled launch returns after UI shutdown.
    Task<bool> CancelAsync();
}

// No executable assembly reference: only the external worker owns System.Speech.
internal sealed class ReaderSpeechBackend : IReaderSpeechBackend
{
    private readonly string workerPath;
    private readonly bool silent;
    private readonly Func<SpeechOptionsSnapshot>? optionsProvider;
    private readonly Func<AudioPolicySettings>? audioPolicyProvider;

    internal ReaderSpeechBackend(string workerPath, bool silent)
        : this(workerPath, silent, null, null)
    {
    }

    internal ReaderSpeechBackend(string workerPath, bool silent, Func<SpeechOptionsSnapshot>? optionsProvider,
        Func<AudioPolicySettings>? audioPolicyProvider)
    {
        this.workerPath = workerPath;
        this.silent = silent;
        this.optionsProvider = optionsProvider;
        this.audioPolicyProvider = audioPolicyProvider;
    }

    // A speech worker is a separate process and takes about a second to start. With the pool on, one idle worker is kept ready, so a reply
    // starts speaking without that wait; each time one is handed out the next is started in the background. A retired or failed spare
    // (for example after a recording paused read-aloud) is discarded and a new worker is launched as before. Off unless the package turns it on.
    private static readonly object PoolLock = new object();
    private static Task<SpeechWorkerHost>? spare;
    private static string? spareKey;
    internal static bool PoolEnabled { get; set; }
    // Content-free diagnostics (timings and whether the ready spare was used) and the speech options used for the silent warm-up utterance.
    internal static Action<string>? Log { get; set; }
    internal static Func<SpeechOptionsSnapshot>? WarmUpOptions { get; set; }

    // The first utterance in a new worker pays for starting the speech engine. A spare speaks one silent (volume 0) full stop right after it
    // starts, so that cost is paid in the background and the first real reply starts promptly. Failure or a slow engine only skips the benefit.
    private static async Task<SpeechWorkerHost> LaunchSpareAsync(string workerPath, bool silent)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SpeechWorkerHost host = await SpeechWorkerHost.LaunchAsync(workerPath, silent, TimeSpan.FromSeconds(15), CancellationToken.None).ConfigureAwait(false);
        long launched = clock.ElapsedMilliseconds;
        var done = new TaskCompletionSource<bool>();
        Action<long> completed = generation => done.TrySetResult(true);
        Action<string> faulted = reason => done.TrySetResult(false);
        host.Completed += completed; host.Faulted += faulted;
        try
        {
            SpeechOptionsSnapshot? chosen = WarmUpOptions?.Invoke();
            var quiet = new SpeechOptionsSnapshot(chosen?.Voice ?? string.Empty, chosen?.Rate ?? 0, 0);
            await host.SpeakWithOptionsAsync(".", quiet, CancellationToken.None).ConfigureAwait(false);
            await Task.WhenAny(done.Task, Task.Delay(3000)).ConfigureAwait(false);
        }
        catch (Exception) { /* the warm-up is only an optimisation */ }
        finally { host.Completed -= completed; host.Faulted -= faulted; }
        Log?.Invoke("speech worker spare ready: launchMs=" + launched + " warmedUpMs=" + clock.ElapsedMilliseconds);
        return host;
    }

    internal static void Prewarm(string workerPath, bool silent)
    {
        if (!PoolEnabled || string.IsNullOrEmpty(workerPath)) return;
        string key = workerPath + "|" + silent;
        lock (PoolLock)
        {
            if (spare != null && spareKey == key && !spare.IsFaulted && !spare.IsCanceled && (!spare.IsCompleted || spare.Result.IsUsable)) return;
            DiscardSpareLocked();
            spareKey = key;
            spare = Task.Run(() => LaunchSpareAsync(workerPath, silent));
            _ = spare.ContinueWith(task => { var ignored = task.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
        }
    }

    internal static void DiscardSpare()
    {
        lock (PoolLock) DiscardSpareLocked();
    }

    private static void DiscardSpareLocked()
    {
        Task<SpeechWorkerHost>? old = spare;
        spare = null; spareKey = null;
        if (old == null) return;
        _ = old.ContinueWith(task => { try { task.Result.Dispose(); } catch (Exception) { /* nothing left to release */ } },
            CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
    }

    private static Task<SpeechWorkerHost>? TakeSpare(string key)
    {
        lock (PoolLock)
        {
            if (spare == null || spareKey != key) return null;
            Task<SpeechWorkerHost> taken = spare;
            spare = null; spareKey = null;
            return taken;
        }
    }

    public async Task<IReaderSpeechSession> LaunchAsync(CancellationToken cancellation)
    {
        SpeechWorkerHost? host = null;
        if (PoolEnabled)
        {
            var wait = System.Diagnostics.Stopwatch.StartNew();
            Task<SpeechWorkerHost>? taken = TakeSpare(workerPath + "|" + silent);
            if (taken != null)
            {
                try
                {
                    SpeechWorkerHost candidate = await taken.ConfigureAwait(false);
                    if (candidate.IsUsable) { host = candidate; Log?.Invoke("speech worker: used the ready spare (waited " + wait.ElapsedMilliseconds + " ms)"); }
                    else { candidate.Dispose(); Log?.Invoke("speech worker: the spare was no longer usable"); }
                }
                catch (Exception) { Log?.Invoke("speech worker: the spare could not start"); }
            }
            else Log?.Invoke("speech worker: no spare was ready");
        }
        if (host == null)
        {
            var launch = System.Diagnostics.Stopwatch.StartNew();
            host = await Task.Run(() => SpeechWorkerHost.LaunchAsync(workerPath, silent, TimeSpan.FromSeconds(15), cancellation)).ConfigureAwait(false);
            if (PoolEnabled) Log?.Invoke("speech worker: launched a new one in " + launch.ElapsedMilliseconds + " ms");
        }
        if (cancellation.IsCancellationRequested) { host.Dispose(); cancellation.ThrowIfCancellationRequested(); }
        if (PoolEnabled) Prewarm(workerPath, silent);
        return new Session(host, optionsProvider, audioPolicyProvider);
    }

    private sealed class Session : IReaderSpeechSession
    {
        private readonly SpeechWorkerHost host;
        private readonly Func<SpeechOptionsSnapshot>? optionsProvider;
        private readonly Func<AudioPolicySettings>? audioPolicyProvider;
        // Keeps other audio ducked across the short gap between consecutive paragraphs.
        private static readonly TimeSpan CompletionReleaseGrace = TimeSpan.FromMilliseconds(2000);
        private readonly object audioLock = new object();
        private AudioPolicyScope? audioScope;
        private long audioTicket;
        internal Session(SpeechWorkerHost host, Func<SpeechOptionsSnapshot>? optionsProvider,
            Func<AudioPolicySettings>? audioPolicyProvider)
        {
            this.host = host;
            this.optionsProvider = optionsProvider;
            this.audioPolicyProvider = audioPolicyProvider;
            host.Completed += generation => ScheduleRelease();
            host.Faulted += error => ReleaseAudio();
        }
        public event Action<long, int> Progress { add { host.Progress += value; } remove { host.Progress -= value; } }
        public event Action<long> Completed { add { host.Completed += value; } remove { host.Completed -= value; } }
        public event Action<string> Faulted { add { host.Faulted += value; } remove { host.Faulted -= value; } }
        public Task<long> SpeakAsync(string text, CancellationToken cancellation)
        {
            try
            {
                BeginOrKeepAudio();
                SpeechOptionsSnapshot? options = optionsProvider == null ? null : optionsProvider();
                // During an online meeting the Reader keeps reading but mutes or ducks its own voice (per-utterance).
                if (options != null) options = MeetingAudioPolicy.ForPlayback(options);
                return options == null ? host.SpeakAsync(text, cancellation) : host.SpeakWithOptionsAsync(text, options, cancellation);
            }
            catch
            {
                try { ReleaseAudio(); }
                finally { host.Dispose(); }
                throw;
            }
        }
        // Other applications get their audio back while the Reader is paused and are ducked or muted again on resume. Only an acknowledged
        // state change moves the audio; an unacknowledged pause or resume leaves it as it was.
        public Task<bool> PauseAsync(long generation, CancellationToken cancellation) =>
            ApplyAfterAcknowledgementAsync(() => host.PauseAsync(generation, cancellation), () => ReleaseAudio(), ReportPauseAudioError);
        public Task<bool> ResumeAsync(long generation, CancellationToken cancellation) =>
            ApplyAfterAcknowledgementAsync(() => host.ResumeAsync(generation, cancellation), BeginOrKeepAudio, ReportPauseAudioError);
        private static void ReportPauseAudioError(Exception error) => Microsoft.VisualStudio.Shell.ActivityLog.LogError(
            nameof(VsCopilotChatVoice), "Reader audio change on pause or resume failed: " + error.GetType().FullName + " (" + error.HResult + ").");
        public async Task<bool> CancelAsync()
        {
            try
            {
                await host.RetireAsync().ConfigureAwait(false);
                return true;
            }
            finally { ReleaseAudio(); }
        }
        private void BeginOrKeepAudio()
        {
            if (audioPolicyProvider == null) return;
            lock (audioLock)
            {
                audioTicket++;
                if (audioScope == null) audioScope = AudioPolicyScope.Begin(audioPolicyProvider(), host.WorkerProcessId);
            }
        }
        private void ScheduleRelease()
        {
            long ticket;
            lock (audioLock)
            {
                if (audioScope == null) return;
                ticket = ++audioTicket;
            }
            _ = Task.Delay(CompletionReleaseGrace).ContinueWith(_ =>
            {
                ReleaseAfterCompletion(() => ReleaseAudio(ticket), error => Microsoft.VisualStudio.Shell.ActivityLog.LogError(
                    nameof(VsCopilotChatVoice), "Reader audio restoration failed: " + error.GetType().FullName + " (" + error.HResult + ")."));
            }, TaskScheduler.Default);
        }
        private void ReleaseAudio(long? onlyIfTicket = null)
        {
            AudioPolicyScope? scope;
            lock (audioLock)
            {
                if (onlyIfTicket.HasValue && onlyIfTicket.Value != audioTicket) return;
                audioTicket++;
                scope = audioScope;
                audioScope = null;
            }
            if (scope != null) scope.Dispose();
        }
        public void Dispose()
        {
            try { host.Dispose(); }
            finally { ReleaseAudio(); }
        }
    }

    internal static void ReleaseAfterCompletion(Action release, Action<Exception> reportError)
    {
        try { release(); }
        catch (Exception error) { reportError(error); }
    }

    // Runs the audio change only after the worker acknowledged the pause or resume. A failed audio change is reported and never turns an
    // acknowledged pause/resume into a failure; a cancelled or faulted acknowledgement propagates and changes no audio.
    internal static async Task<bool> ApplyAfterAcknowledgementAsync(Func<Task<bool>> acknowledge, Action apply, Action<Exception> reportError)
    {
        bool acknowledged = await acknowledge().ConfigureAwait(false);
        if (acknowledged) ReleaseAfterCompletion(apply, reportError);
        return acknowledged;
    }
}
