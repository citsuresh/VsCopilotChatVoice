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

    public async Task<IReaderSpeechSession> LaunchAsync(CancellationToken cancellation)
    {
        SpeechWorkerHost host = await Task.Run(() => SpeechWorkerHost.LaunchAsync(
            workerPath, silent, TimeSpan.FromSeconds(15), cancellation)).ConfigureAwait(false);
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
                return options == null ? host.SpeakAsync(text, cancellation) : host.SpeakWithOptionsAsync(text, options, cancellation);
            }
            catch
            {
                try { ReleaseAudio(); }
                finally { host.Dispose(); }
                throw;
            }
        }
        public Task<bool> PauseAsync(long generation, CancellationToken cancellation) => host.PauseAsync(generation, cancellation);
        public Task<bool> ResumeAsync(long generation, CancellationToken cancellation) => host.ResumeAsync(generation, cancellation);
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
}
