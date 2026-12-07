using System;
using System.ComponentModel.Design;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Shell.Interop;
using Microsoft.VisualStudio.Shell.ServiceBroker;
using Microsoft.VisualStudio.Threading;
using VsCopilotChatVoice.Gestures;
using VsCopilotChatVoice.History;
using VsCopilotChatVoice.Lifetime;
using VsCopilotChatVoice.Settings;

namespace VsCopilotChatVoice.VisualStudio;

[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[ProvideAutoLoad(UIContextGuids80.NoSolution, PackageAutoLoadFlags.BackgroundLoad)]
[ProvideAutoLoad(UIContextGuids80.SolutionExists, PackageAutoLoadFlags.BackgroundLoad)]
[Guid("048978d7-5859-4691-8e64-d90e00c0462f")]
[ProvideMenuResource("Menus.ctmenu", 1)]
[ProvideToolWindow(typeof(ReaderToolWindow), Style = VsDockStyle.Float)]
[ProvideToolWindow(typeof(SettingsToolWindow), Style = VsDockStyle.Float, Width = 640, Height = 600)]
public sealed class VoicePackage : AsyncPackage, IVsSolutionEvents
{
    internal static readonly Guid CommandSet = new Guid("6f2c4b1a-3d5e-4f7a-9b8c-1e2d3c4b5a69");
    private const int ShowReaderToolWindowCommandId = 0x0100;
    internal const int ShowSettingsToolWindowCommandId = 0x0101;
    private const int ReadCopiedReplyCommandId = 0x0102;

    private ChatToolbarIntegration? toolbar;
    private ChatBridgePoc? bridgePoc;
    private ChatGesturePoc? gesturePoc;
    private ChatInputWiring? inputWiring;
    // Runs the capture controller while the chat toolbar is shown (only with the capture opt-in, and unless a script starts the controller).
    private ControllerSupervisor? controllerSupervisor;
    private ChatMetadataBridge? metadataBridge;
    private ExplicitReplyDelivery? explicitReplies;
    private ReplyMonitor? replyMonitor;
    private bool wasShowReader = true, wasShowReaderKnown;
    private NativeReplyPlayback? nativePlayback;
    // Blocks of replies that are read while they are still being written (filled by the reply monitor, applied by the playback).
    private readonly VsCopilotChatVoice.Monitor.ReplyStreamRegistry replyStreams = new VsCopilotChatVoice.Monitor.ReplyStreamRegistry();
    private ExplicitReplySelection? playbackOrigin;
    private CapturedReply? copiedReply;
    private ReaderToolWindow? copiedReader;
    private readonly SemaphoreSlim playbackTransition = new SemaphoreSlim(1, 1);
    private DispatcherTimer? playbackTimer;
    private bool checkingPlaybackOrigin;
    private bool disposingPlayback;
    private ScopedSettingsStore? settingsStore;
    private VoiceOverrides windowSettings = new VoiceOverrides();
    private IVsSolution? solutionService;
    private uint solutionEventsCookie;
    private bool solutionEventsAdvised;
    private bool runtimeSettingsCurrent;

    public override IVsAsyncToolWindowFactory? GetAsyncToolWindowFactory(Guid toolWindowType) =>
        toolWindowType == typeof(ReaderToolWindow).GUID || toolWindowType == typeof(SettingsToolWindow).GUID ? this : null;

    protected override string GetToolWindowTitle(Type toolWindowType, int id) =>
        toolWindowType == typeof(ReaderToolWindow) ? "Copilot Voice Reader (Preview)"
        : toolWindowType == typeof(SettingsToolWindow) ? "Copilot Voice Settings"
        : base.GetToolWindowTitle(toolWindowType, id);

    protected override Task<object?> InitializeToolWindowAsync(Type toolWindowType, int id, CancellationToken cancellationToken) =>
        Task.FromResult<object?>(toolWindowType == typeof(SettingsToolWindow) ? this : null);

    protected override async Task InitializeAsync(CancellationToken cancellationToken,
        IProgress<ServiceProgressData> progress)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        // Switch the voice features on by itself (no variables or scripts needed), unless the person turned them off. Before any gate is read.
        FeatureGates.SelfEnabled = FeatureGates.ShouldSelfEnable(Environment.GetEnvironmentVariable(FeatureGates.DisableVariable),
            VsCopilotChatVoice.Transcription.TranscriptionSetup.ReadGlobalFlag(VsCopilotChatVoice.Transcription.TranscriptionSetup.SettingsRoot(), "voiceFeatures", true));
        ActivityLog.LogInformation(nameof(VsCopilotChatVoice), "Voice features " + (FeatureGates.SelfEnabled ? "switched on by the extension" : "left off (turned off by the settings file or VSCOPILOTCHATVOICE_VOICE_FEATURES=0)") + ".");
        if (await GetServiceAsync(typeof(IMenuCommandService)) is IMenuCommandService commands)
        {
            commands.AddCommand(new MenuCommand(
                (sender, args) => JoinableTaskFactory.RunAsync(ShowReaderToolWindowAsync).Task.Forget(),
                new CommandID(CommandSet, ShowReaderToolWindowCommandId)));
            commands.AddCommand(new MenuCommand(
                (sender, args) => ShowSettings(),
                new CommandID(CommandSet, ShowSettingsToolWindowCommandId)));
            commands.AddCommand(new MenuCommand(
                (sender, args) => JoinableTaskFactory.RunAsync(ReadCopiedReplyAsync).FileAndForget("vscopilotchatvoice/copied-reply"),
                new CommandID(CommandSet, ReadCopiedReplyCommandId)));
        }
        EnsureSettingsStore();
        try
        {
            solutionService = await GetServiceAsync(typeof(SVsSolution)) as IVsSolution
                ?? throw new InvalidOperationException("The native solution service is unavailable.");
            await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            ErrorHandler.ThrowOnFailure(solutionService.AdviseSolutionEvents(this, out solutionEventsCookie));
            solutionEventsAdvised = true;
        }
        catch (Exception error)
        {
            ReportSolutionSettingsFailure("subscription", error);
            throw;
        }
        try { UpdateRuntimeSettings(); }
        catch (Exception error)
        {
            ReportSolutionSettingsFailure("initial refresh", error);
            throw;
        }
        // The Reader window offers voice, speed and volume; it reaches the settings through this seam.
        ReaderVoiceBridge.WorkerPath = Path.Combine(Path.GetDirectoryName(typeof(VoicePackage).Assembly.Location) ?? "", "Reader", "VsCopilotChatVoice.Reader.exe");
        ReaderVoiceBridge.Apply = ApplyReaderVoice;
        ReaderWindowState.ClosedByUser += OnReaderClosedByUser;
        toolbar = new ChatToolbarIntegration(ConfigureTheme,
            message => ActivityLog.LogInformation(nameof(VsCopilotChatVoice), message),
            error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                "Toolbar integration failed: " + error.GetType().FullName + " (" + error.HResult + ")."),
            ShowSettings, ExplicitReplyDelivery.IsEnabled() ? SetSpeakerEnabled : (Action<bool>?)null,
            ExplicitReplyDelivery.IsEnabled() ? () => runtimeSettingsCurrent && VoiceRuntimeSettings.SpeakerEnabled : (Func<bool>?)null);
        ActivityLog.LogInformation(nameof(VsCopilotChatVoice),
            "Toolbar preview loaded. Reader bundled; voice backends and delivery bridge are not connected yet.");
        bool captureInput = ChatInputWiring.IsCaptureEnabled();
        if (captureInput || ChatInputWiring.IsEnabled())
        {
            HoldGestureKey holdKey = EnsureSettingsStore().Load(GetSolutionPath(), windowSettings)
                .GetHoldKey(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_GESTURE_LEFT"));
            inputWiring = new ChatInputWiring(toolbar,
                holdKey == HoldGestureKey.LeftCtrl ? GestureKey.LeftCtrl : GestureKey.RightCtrl,
                message => ActivityLog.LogInformation(nameof(VsCopilotChatVoice), message),
                error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                    (captureInput ? "Capture input connection failed: " : "Offline input connection failed: ") + error.GetType().FullName + " (" + error.HResult + ")."), captureInput);
            if (captureInput && ControllerSupervisor.IsEnabled())
                controllerSupervisor = new ControllerSupervisor(() => toolbar?.IsAttached == true,
                    message => ActivityLog.LogInformation(nameof(VsCopilotChatVoice), "Controller: " + message),
                    error => ActivityLog.LogError(nameof(VsCopilotChatVoice), "Controller supervisor failed: " + error.GetType().FullName + " (" + error.HResult + ")."),
                    Path.GetDirectoryName(typeof(VoicePackage).Assembly.Location) ?? "");
            ActivityLog.LogInformation(nameof(VsCopilotChatVoice), captureInput ?
                "Exp-only capture input lifecycle opted in; owned speech-worker stop acknowledged before recording; external endpoint required, status only, no delivery." :
                "Exp-only offline input lifecycle enabled; external endpoint required, no microphone or delivery.");
        }
        else if (ChatGesturePoc.IsEnabled())
        {
            HoldGestureKey holdKey = EnsureSettingsStore().Load(GetSolutionPath(), windowSettings)
                .GetHoldKey(Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_GESTURE_LEFT"));
            gesturePoc = new ChatGesturePoc(() => toolbar?.ChatPicker,
                message => ActivityLog.LogInformation(nameof(VsCopilotChatVoice), message),
                error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                    "Gesture PoC failed: " + error.GetType().FullName + " (" + error.HResult + ")."),
                Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_GESTURE_TOGGLE") == "1" ? GestureMode.Toggle : GestureMode.Hold,
                holdKey == HoldGestureKey.LeftCtrl ? GestureKey.LeftCtrl : GestureKey.RightCtrl);
            ActivityLog.LogInformation(nameof(VsCopilotChatVoice), "Exp-only log-only Ctrl gesture PoC enabled; no microphone or delivery.");
        }
        if (ChatMetadataBridge.IsEnabled() || ExplicitReplyDelivery.IsEnabled())
        {
            metadataBridge = new ChatMetadataBridge(
                message => ActivityLog.LogInformation(nameof(VsCopilotChatVoice), message),
                error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                    "Metadata bridge failed: " + error.GetType().FullName + " (" + error.HResult + ")."));
            ActivityLog.LogInformation(nameof(VsCopilotChatVoice), "Exp-only metadata bridge enabled; no contents, edit, send or reply feed.");
            if (PublicReplyConnectionProbe.IsEnabled())
            {
                ChatMetadataBridge probeMetadata = metadataBridge;
                JoinableTaskFactory.RunAsync(async () =>
                {
                    await TaskScheduler.Default;
                    try
                    {
                        var container = await GetServiceAsync(typeof(SVsBrokeredServiceContainer)) as IBrokeredServiceContainer
                            ?? throw new InvalidOperationException("Public brokered service container unavailable.");
                        await PublicReplyConnectionProbe.RunAsync(container.GetFullAccessServiceBroker(), probeMetadata,
                            message => ActivityLog.LogInformation(nameof(VsCopilotChatVoice), message),
                            ReportPublicReplyProbeFailure, DisposalToken);
                    }
                    catch (Exception error) when (!(error is OperationCanceledException && DisposalToken.IsCancellationRequested))
                    { ReportPublicReplyProbeFailure(error); }
                }).FileAndForget("vscopilotchatvoice/public-reply-probe");
            }
            if (ExplicitReplyDelivery.IsEnabled())
            {
                explicitReplies = new ExplicitReplyDelivery(metadataBridge, error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                    "Explicit reply delivery failed: " + error.GetType().FullName + " (" + error.HResult + ")."));
                explicitReplies.Added += OnExplicitReplyAdded;
                // While read aloud is on, finished chat replies are picked up from inside Visual Studio and read (no helper script).
                metadataBridge!.RootCacheLifetime = TimeSpan.FromSeconds(3);
                ReaderSpeechBackend.PoolEnabled = true;
                ReaderSpeechBackend.Log = LogReader;
                ReaderSpeechBackend.WarmUpOptions = () => VoiceRuntimeSettings.Speech;
                replyMonitor = new ReplyMonitor(explicitReplies, replyStreams, LogReader, error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                    "Reply monitor failed: " + error.GetType().FullName + " (" + error.HResult + ")."), DisposalToken);
                // The first settings refresh ran before the monitor existed, so start it now if read aloud is already on.
                replyMonitor.Sync(VoiceRuntimeSettings.SpeakerEnabled);
                playbackTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Background,
                    OnPlaybackTick, Dispatcher.CurrentDispatcher);
                ActivityLog.LogInformation(nameof(VsCopilotChatVoice), "Explicit completed-reply inbox and native Speaker/queue wiring enabled separately; native automatic completion capture remains unconnected.");
            }
        }
        if (ChatBridgePoc.IsEnabled())
        {
            bridgePoc = new ChatBridgePoc(error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                "Diagnostic bridge failed: " + error.GetType().FullName + " (" + error.HResult + ")."));
            ActivityLog.LogInformation(nameof(VsCopilotChatVoice), ChatBridgePoc.IsDraftEnabled()
                ? "Exp-only atomic-insertion capability probe enabled; native edits and send remain unsupported."
                : "Exp-only read-only chat diagnostic bridge enabled.");
        }
    }

    private void ShowSettings() => JoinableTaskFactory.RunAsync(ShowSettingsToolWindowAsync).Task.Forget();

    private static void ReportPublicReplyProbeFailure(Exception error) => ActivityLog.LogError(nameof(VsCopilotChatVoice),
        "Public reply probe failed: " + error.GetType().FullName + " (" + error.HResult + "); no feed.");

    private async Task ShowSettingsToolWindowAsync()
    {
        try
        {
            ToolWindowPane pane = await ShowToolWindowAsync(typeof(SettingsToolWindow), 0, true, DisposalToken);
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            (pane as SettingsToolWindow)?.RefreshContext(GetSolutionPath());
        }
        catch (Exception ex) when (!(ex is OperationCanceledException))
        {
            ActivityLog.LogError(nameof(VsCopilotChatVoice),
                "Settings tool window failed: " + ex.GetType().FullName + " (" + ex.HResult + ").");
        }
    }

    // Called by SettingsToolWindow once the pane has its package; the view reads the window overrides live.
    // VS can restore a persisted Settings window before InitializeAsync finishes, so the store is created on demand.
    private ScopedSettingsStore EnsureSettingsStore() =>
        settingsStore ??= NativeReaderPreview.CreateSettingsStore();

    internal SettingsView CreateSettingsView()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        ScopedSettingsStore store = EnsureSettingsStore();
        string packageFolder = Path.GetDirectoryName(typeof(VoicePackage).Assembly.Location) ?? "";
        string workerPath = Path.Combine(packageFolder, "Reader", "VsCopilotChatVoice.Reader.exe");
        var view = new SettingsView(store, GetSolutionPath(), workerPath, () => windowSettings,
            values => { windowSettings = values; UpdateRuntimeSettings(); }, UpdateRuntimeSettings,
            error => ActivityLog.LogError(nameof(VsCopilotChatVoice),
                "Settings operation failed: " + error.GetType().FullName + " (" + error.HResult + ")."));
        view.SpeakerEnableRequested += () =>
        {
            if (VoiceRuntimeSettings.SpeakerEnabled) ObservePlayback(EnableNativeSpeakerAsync);
        };
        return view;
    }

    private string? GetSolutionPath()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        IVsSolution solution = solutionService ?? GetService(typeof(SVsSolution)) as IVsSolution
            ?? throw new InvalidOperationException("The native solution service is unavailable.");
        ErrorHandler.ThrowOnFailure(solution.GetSolutionInfo(out _, out string file, out _));
        return string.IsNullOrWhiteSpace(file) ? null : file;
    }

    private void UpdateRuntimeSettings()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        string? solution;
        try { solution = GetSolutionPath(); }
        catch { SuspendPlaybackForSettingsFailure(); throw; }
        UpdateRuntimeSettings(solution);
    }

    private void UpdateRuntimeSettings(string? solution)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        runtimeSettingsCurrent = false;
        try
        {
            bool wasSpeakerEnabled = VoiceRuntimeSettings.SpeakerEnabled;
            EffectiveVoiceSettings effective = VoiceRuntimeSettings.Refresh(EnsureSettingsStore(), solution, windowSettings);
            runtimeSettingsCurrent = true;
            nativePlayback?.SetPreferences(effective.SpeakerEnabled.Value, QueuePolicy(effective.QueuePolicy.Value));
            replyMonitor?.Sync(effective.SpeakerEnabled.Value);
            // Keep one speech worker ready while read aloud is on, so a reply starts speaking without the worker's start-up wait.
            if (effective.SpeakerEnabled.Value) EnsureSpareSpeechWorker();
            else ReaderSpeechBackend.DiscardSpare();
            if (effective.ShowReader.Value && !wasShowReader && wasShowReaderKnown && effective.SpeakerEnabled.Value && explicitReplies != null)
                ObservePlayback(ShowReaderAgainAsync);
            if (!effective.ShowReader.Value && wasShowReader && wasShowReaderKnown && explicitReplies != null)
                ObservePlayback(HideReaderKeepReadingAsync);
            wasShowReader = effective.ShowReader.Value; wasShowReaderKnown = true;
            toolbar?.RefreshSpeakerState();
            if (!effective.SpeakerEnabled.Value && (explicitReplies != null || copiedReader != null) &&
                (copiedReply == null || wasSpeakerEnabled))
                ObservePlayback(HideNativeReaderAsync);
        }
        catch { SuspendPlaybackForSettingsFailure(); throw; }
    }

    private void SuspendPlaybackForSettingsFailure()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        runtimeSettingsCurrent = false;
        try { nativePlayback?.SetPreferences(false, QueuePolicy(VoiceRuntimeSettings.QueuePolicy)); }
        catch (Exception error) { ReportPlaybackFailure(error); }
        toolbar?.RefreshSpeakerState();
        if (explicitReplies != null || copiedReader != null) ObservePlayback(HideNativeReaderAsync);
    }

    private int RefreshSolutionSettings(bool hasSolution)
    {
        if (disposingPlayback) return VSConstants.S_OK;
        try
        {
            ThreadHelper.ThrowIfNotOnUIThread();
            if (hasSolution) UpdateRuntimeSettings();
            else UpdateRuntimeSettings(null);
            return VSConstants.S_OK;
        }
        catch (Exception error)
        {
            ReportSolutionSettingsFailure("refresh", error);
            return Marshal.GetHRForException(error);
        }
    }

    private static void ReportSolutionSettingsFailure(string operation, Exception error) =>
        ActivityLog.LogError(nameof(VsCopilotChatVoice), "Native solution settings " + operation + " failed: " +
            error.GetType().FullName + " (" + error.HResult + ").");

    int IVsSolutionEvents.OnAfterOpenSolution(object reserved, int newSolution)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return RefreshSolutionSettings(true);
    }
    int IVsSolutionEvents.OnAfterCloseSolution(object reserved)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        return RefreshSolutionSettings(false);
    }
    int IVsSolutionEvents.OnAfterOpenProject(IVsHierarchy hierarchy, int added) => VSConstants.S_OK;
    int IVsSolutionEvents.OnQueryCloseProject(IVsHierarchy hierarchy, int removing, ref int cancel) => VSConstants.S_OK;
    int IVsSolutionEvents.OnBeforeCloseProject(IVsHierarchy hierarchy, int removed) => VSConstants.S_OK;
    int IVsSolutionEvents.OnAfterLoadProject(IVsHierarchy stub, IVsHierarchy real) => VSConstants.S_OK;
    int IVsSolutionEvents.OnQueryUnloadProject(IVsHierarchy real, ref int cancel) => VSConstants.S_OK;
    int IVsSolutionEvents.OnBeforeUnloadProject(IVsHierarchy real, IVsHierarchy stub) => VSConstants.S_OK;
    int IVsSolutionEvents.OnQueryCloseSolution(object reserved, ref int cancel) => VSConstants.S_OK;
    int IVsSolutionEvents.OnBeforeCloseSolution(object reserved) => VSConstants.S_OK;

    private static ReplyQueuePolicy QueuePolicy(VoiceReplyQueuePolicy value) => value switch
    {
        VoiceReplyQueuePolicy.FinishCurrentThenLatest => ReplyQueuePolicy.FinishCurrentThenLatest,
        VoiceReplyQueuePolicy.SwitchImmediatelyToLatest => ReplyQueuePolicy.SwitchImmediately,
        VoiceReplyQueuePolicy.ReadEveryReplyInOrder => ReplyQueuePolicy.ReadAll,
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    // Saves a Reader voice, speed or volume change where that setting currently comes from (window, solution or global, exactly like the
    // toolbar speaker toggle), so the Reader never overrides a more specific setting with a less specific one, then refreshes the runtime
    // settings so the next sentence uses it. voice: null = unchanged, "" = the default voice.
    private bool ApplyReaderVoice(string? voice, int? rate, int? volume)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        ScopedSettingsStore store = EnsureSettingsStore();
        string? solution = GetSolutionPath();
        EffectiveVoiceSettings effective = store.Load(solution, windowSettings);
        void Write(VoiceSetting field, VoiceOverrides values, SettingOrigin origin)
        {
            var patch = new VoiceSettingsPatch(values, new[] { field });
            switch (origin)
            {
                case SettingOrigin.Window: windowSettings = patch.Apply(windowSettings); break;
                case SettingOrigin.Solution:
                    store.UpdateSolution(solution ?? throw new InvalidOperationException("The solution settings scope is unavailable."), patch);
                    break;
                default: store.UpdateGlobal(patch); break;
            }
        }
        if (voice != null) Write(VoiceSetting.VoiceName, new VoiceOverrides(voiceName: voice.Length == 0 ? null : voice), effective.VoiceName.Origin);
        if (rate.HasValue) Write(VoiceSetting.Rate, new VoiceOverrides(rate: Math.Max(-10, Math.Min(10, rate.Value))), effective.Rate.Origin);
        if (volume.HasValue) Write(VoiceSetting.Volume, new VoiceOverrides(volume: Math.Max(0, Math.Min(100, volume.Value))), effective.Volume.Origin);
        UpdateRuntimeSettings();
        return true;
    }

    // Writes "Show the Reader window while reading" where that setting currently comes from, then refreshes the runtime settings.
    private void SetShowReader(bool show)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        ScopedSettingsStore store = EnsureSettingsStore();
        string? solution = GetSolutionPath();
        EffectiveVoiceSettings effective = store.Load(solution, windowSettings);
        var patch = new VoiceSettingsPatch(new VoiceOverrides(showReader: show), new[] { VoiceSetting.ShowReader });
        switch (effective.ShowReader.Origin)
        {
            case SettingOrigin.Window: windowSettings = patch.Apply(windowSettings); break;
            case SettingOrigin.Solution:
                store.UpdateSolution(solution ?? throw new InvalidOperationException("The Reader solution scope is unavailable."), patch);
                break;
            default: store.UpdateGlobal(patch); break;
        }
        UpdateRuntimeSettings();
    }

    // Closing the Reader window means "hide it": the setting is turned off (and its Settings box unchecks). Reading continues in the
    // background. The menu command or the Settings box brings the window back.
    private void OnReaderClosedByUser()
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (disposingPlayback || !VoiceRuntimeSettings.ShowReader) return;
        try { SetShowReader(false); LogReader("reader closed by the user; Show the Reader window while reading is now off"); }
        catch (Exception error) { ReportPlaybackFailure(error); }
    }

    private void SetSpeakerEnabled(bool enabled)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        ScopedSettingsStore store = EnsureSettingsStore();
        string? solution = GetSolutionPath();
        EffectiveVoiceSettings effective = store.Load(solution, windowSettings);
        var patch = new VoiceSettingsPatch(new VoiceOverrides(speakerEnabled: enabled), new[] { VoiceSetting.SpeakerEnabled });
        switch (effective.SpeakerEnabled.Origin)
        {
            case SettingOrigin.Window: windowSettings = patch.Apply(windowSettings); break;
            case SettingOrigin.Solution:
                store.UpdateSolution(solution ?? throw new InvalidOperationException("The Speaker solution scope is unavailable."), patch);
                break;
            default: store.UpdateGlobal(patch); break;
        }
        UpdateRuntimeSettings();
        if (enabled) ObservePlayback(EnableNativeSpeakerAsync);
    }

    private void OnExplicitReplyAdded(ExplicitReplySelection selection) =>
        ObservePlayback(() => ReceiveNativeReplyAsync(selection));

    private void ObservePlayback(Func<Task> operation) => JoinableTaskFactory.RunAsync(async () =>
    {
        try { await operation(); }
        catch (OperationCanceledException cancelled) { LogReader("playback intent superseded: " + cancelled.Message); /* Origin, settings or owner retirement superseded this intent. */ }
        catch (Exception error) { ReportPlaybackFailure(error); }
    }).Task.Forget();

    // Content-free diagnostics for automatic read-aloud (names and flags only, never reply text). A reply that is dropped for a quiet reason
    // (speaker off, a recording still holding read-aloud, an older reply, a copied reply showing) used to leave no trace at all.
    // Also written to %LOCALAPPDATA%\VsCopilotChatVoice\Logs\reader.log, because the ActivityLog is only kept when Visual Studio runs with /log.
    private static readonly BoundedLogFile readerLog = new BoundedLogFile(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VsCopilotChatVoice", "Logs", "reader.log"));

    private static void WriteReaderLog(string message) =>
        readerLog.Write("[" + System.Diagnostics.Process.GetCurrentProcess().Id + "] " + DateTime.Now.ToString("HH:mm:ss.fff", System.Globalization.CultureInfo.InvariantCulture) + " " + message);

    private static void LogReader(string message)
    {
        ActivityLog.LogInformation(nameof(VsCopilotChatVoice), "Reader: " + message);
        WriteReaderLog(message);
    }

    private static void ReportPlaybackFailure(Exception error)
    {
        ActivityLog.LogError(nameof(VsCopilotChatVoice), "Native reply playback failed: " + error.GetType().FullName + " (" + error.HResult + ").");
        WriteReaderLog("FAILED " + error.GetType().FullName + " (" + error.HResult + "): " + error.Message);
    }

    private async Task ReceiveNativeReplyAsync(ExplicitReplySelection selection)
    {
        await playbackTransition.WaitAsync(DisposalToken);
        try
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            if (copiedReply != null) { LogReader("reply ignored: a copied reply is showing"); return; }
            ExplicitReplyDelivery source = explicitReplies ?? throw new OperationCanceledException("The explicit reply source retired.");
            if (!await source.IsRetainedAsync(selection, DisposalToken)) { LogReader("reply ignored: it is no longer the retained reply"); return; }
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            NativeReplyPlayback runtime = await EnsureNativePlaybackAsync(selection, source);
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            UpdateRuntimeSettings();
            LogReader("reply received: blocks=" + selection.Reply.Detailed.Count + " concise=" + (selection.Reply.Concise != null ? selection.Reply.Concise.Count.ToString() : "none") +
                " speaker=" + VoiceRuntimeSettings.SpeakerEnabled + " captureHeld=" + ReadAloudCaptureStop.IsCaptureHeld + " settingsCurrent=" + runtimeSettingsCurrent);
            runtime.Receive(selection.Reply);
        }
        finally { playbackTransition.Release(); }
    }

    private async Task<NativeReplyPlayback> EnsureNativePlaybackAsync(ExplicitReplySelection selection, ExplicitReplyDelivery source)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        if (playbackOrigin != null && (playbackOrigin.SessionId != selection.SessionId ||
            playbackOrigin.ClientId != selection.ClientId || playbackOrigin.Epoch != selection.Epoch))
            await RetireNativePlaybackAsync();
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        UpdateRuntimeSettings();
        if (nativePlayback == null)
        {
            playbackOrigin = selection;
            nativePlayback = new NativeReplyPlayback(Dispatcher.CurrentDispatcher,
                new CapturedConversationIdentity(source.InstanceId, selection.SessionId, selection.ClientId),
                (reply, cancellation) => PresentNativeReplyAsync(source, selection.WithReply(reply), cancellation),
                ReportPlaybackFailure, DisposalToken);
            nativePlayback.SetPreferences(VoiceRuntimeSettings.SpeakerEnabled, QueuePolicy(VoiceRuntimeSettings.QueuePolicy));
            nativePlayback.Streams = replyStreams;
            nativePlayback.Changed += signal => LogReader("playback " + signal.Kind + (signal.Action != ReplyPlaybackAction.None ? " " + signal.Action : ""));
        }
        return nativePlayback;
    }

    private async Task<NativeReaderView> PresentNativeReplyAsync(ExplicitReplyDelivery source,
        ExplicitReplySelection selection, CancellationToken cancellation)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        UpdateRuntimeSettings();
        if (disposingPlayback || !runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled || ReadAloudCaptureStop.IsCaptureHeld)
            throw new OperationCanceledException("Automatic native presentation is disabled (disposing=" + disposingPlayback + ", settingsCurrent=" + runtimeSettingsCurrent +
                ", speaker=" + VoiceRuntimeSettings.SpeakerEnabled + ", captureHeld=" + ReadAloudCaptureStop.IsCaptureHeld + ").");
        ToolWindowPane pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, true, cancellation);
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        UpdateRuntimeSettings();
        if (!runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled || ReadAloudCaptureStop.IsCaptureHeld || disposingPlayback)
            throw new OperationCanceledException("Automatic native presentation was superseded before the Reader opened (speaker=" + VoiceRuntimeSettings.SpeakerEnabled +
                ", captureHeld=" + ReadAloudCaptureStop.IsCaptureHeld + ").");
        var window = (ReaderToolWindow)pane;
        await window.PresentAsync(selection.Reply, token => source.IsRetainedAsync(selection, token), cancellation);
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        UpdateRuntimeSettings();
        if (!runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled || ReadAloudCaptureStop.IsCaptureHeld || disposingPlayback)
            throw new OperationCanceledException("Automatic native presentation was superseded.");
        if (VoiceRuntimeSettings.ShowReader) { window.ShowWithoutActivation(); LogReader("reader shown without activation"); }
        else LogReader("reader window hidden by the Show the Reader window setting; reading continues in the background");
        return window.NativeView ?? throw new InvalidOperationException("The delivered native reader is unavailable.");
    }

    private async Task EnableNativeSpeakerAsync()
    {
        ExplicitReplyDelivery? source = explicitReplies;
        if (source == null) return;
        // Turning read aloud on does not read the reply that is already on screen again (that re-read its last word); it only shows the
        // Reader with that reply, ready to play. New replies are read as they finish.
        copiedReply = null;
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        UpdateRuntimeSettings();
        nativePlayback?.SetPreferences(VoiceRuntimeSettings.SpeakerEnabled, QueuePolicy(VoiceRuntimeSettings.QueuePolicy));
        if (VoiceRuntimeSettings.ShowReader) await ShowReaderAgainAsync();
    }

    // The Settings box was checked (or the menu command ran): show the Reader again with the latest reply, if there is one. With no reply yet
    // the window appears with the next reply.
    private async Task ShowReaderAgainAsync()
    {
        ExplicitReplyDelivery? source = explicitReplies;
        if (source == null) return;
        ExplicitReplySelection? latest = await source.LatestAsync(DisposalToken);
        if (latest == null) { await ShowWaitingReaderAsync(); return; }
        // Shown without reading it again: this is the manual show path.
        await ShowReaderToolWindowAsync();
    }

    // "Show the Reader window while reading" was turned off: hide the window if it is open and let the reading carry on in the background.
    // No reply is available yet (or the chat changed): show the Reader in its "waiting for the next reply" state instead of nothing.
    private async Task ShowWaitingReaderAsync()
    {
        ToolWindowPane pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, true, DisposalToken);
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        if (pane is not ReaderToolWindow window) return;
        window.ResetToWaiting();
        if (!VoiceRuntimeSettings.ShowReader) return;
        window.ShowWithoutActivation();
        LogReader("reader shown waiting for the next reply");
    }

    private async Task HideReaderKeepReadingAsync()
    {
        ToolWindowPane? pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, false, DisposalToken);
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        if (!VoiceRuntimeSettings.ShowReader && pane is ReaderToolWindow window) window.HideFrameKeepReading();
    }

    private async Task HideNativeReaderAsync()
    {
        ToolWindowPane? pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, false, DisposalToken);
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        if ((!runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled) && pane is ReaderToolWindow window && window.NativeView is NativeReaderView view)
        {
            using (ReaderWindowState.Programmatic()) await view.HideAsync(true);
        }
    }

    // Keeps one speech worker ready while read aloud is on. Starting a recording retires every idle worker (and refuses new ones until it ends),
    // so this runs on a slow beat as well: the first reply after a recording then starts speaking without waiting for a worker to start and
    // warm up (about 2 seconds).
    private int spareTicks;
    private void EnsureSpareSpeechWorker()
    {
        if (!VoiceRuntimeSettings.SpeakerEnabled || ReadAloudCaptureStop.IsCaptureHeld) return;
        ReaderSpeechBackend.Prewarm(ReaderVoiceBridge.WorkerPath ?? "", NativeReaderPreview.IsSpeechSilent());
    }

    private void OnPlaybackTick(object sender, EventArgs args)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        if (++spareTicks >= 8) { spareTicks = 0; EnsureSpareSpeechWorker(); }
        if (nativePlayback == null || disposingPlayback || checkingPlaybackOrigin) return;
        nativePlayback.Tick();
        checkingPlaybackOrigin = true;
        ObservePlayback(async () =>
        {
            try
            {
                ExplicitReplySelection? selected = playbackOrigin;
                ExplicitReplyDelivery? source = explicitReplies;
                if (selected == null || source == null) return;
                bool current = await source.IsOriginCurrentAsync(selected, DisposalToken);
                await playbackTransition.WaitAsync(DisposalToken);
                try
                {
                    await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                    if (!current && ReferenceEquals(selected, playbackOrigin)) await RetireNativePlaybackAsync();
                }
                finally { playbackTransition.Release(); }
            }
            finally
            {
                await JoinableTaskFactory.SwitchToMainThreadAsync();
                checkingPlaybackOrigin = false;
            }
        });
    }

    private async Task RetireNativePlaybackAsync()
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        NativeReplyPlayback? previous = nativePlayback;
        nativePlayback = null; playbackOrigin = null;
        if (previous != null) await previous.RetireAsync();
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
    }

    private async Task ShowReaderToolWindowAsync()
    {
        try
        {
            // Choosing the menu command is a request to see the Reader, so the setting comes back on.
            if (!VoiceRuntimeSettings.ShowReader) { await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken); SetShowReader(true); }
            if (copiedReply is CapturedReply copied)
            {
                await PresentCopiedReplyAsync(copied, false);
                return;
            }
            if (explicitReplies != null)
            {
                await playbackTransition.WaitAsync(DisposalToken);
                try
                {
                    ExplicitReplyDelivery source = explicitReplies;
                    ExplicitReplySelection? selection = await source.LatestAsync(DisposalToken);
                    await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                    bool retained = selection != null && nativePlayback?.IsDisplaying(selection.Reply) == true;
                    if (nativePlayback != null && !retained) await nativePlayback.StopAsync();
                    await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                    if (selection != null)
                    {
                        NativeReplyPlayback runtime = await EnsureNativePlaybackAsync(selection, source);
                        if (!retained) runtime.Receive(selection.Reply, false);
                        ToolWindowPane pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, true, DisposalToken);
                        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                        var window = (ReaderToolWindow)pane;
                        await window.PresentAsync(selection.Reply, token => source.IsCurrentAsync(selection, token), DisposalToken);
                        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                        if (!retained) runtime.AttachManualView(window.NativeView ?? throw new InvalidOperationException("The manual native view is unavailable."), selection.Reply);
                    }
                    else
                    {
                        ToolWindowPane? previous = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, false, DisposalToken);
                        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
                        if (previous is ReaderToolWindow window && window.NativeView is NativeReaderView view)
                        {
                            using (ReaderWindowState.Programmatic()) await view.HideAsync(true);
                        }
                        // Nothing to read yet: the Reader opens in its "waiting for the next reply" state, not a message box.
                        await ShowWaitingReaderAsync();
                        return;
                    }
                }
                finally { playbackTransition.Release(); }
            }
            await ShowToolWindowAsync(typeof(ReaderToolWindow), 0, true, DisposalToken);
        }
        catch (Exception ex) when (!(ex is OperationCanceledException))
        {
            ActivityLog.LogError(nameof(VsCopilotChatVoice),
                "Reader tool window failed: " + ex.GetType().FullName + " (" + ex.HResult + ").");
        }
    }

    private async Task ReadCopiedReplyAsync()
    {
        try
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            if (!NativeReaderPreview.IsEnabled())
                throw new InvalidOperationException("Read copied reply currently requires the isolated Debug/Exp native preview.");
            CapturedReply reply = CopiedReply.Read(() => Clipboard.GetText(TextDataFormat.UnicodeText));
            await PresentCopiedReplyAsync(reply, true);
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested) { }
        catch (Exception error)
        {
            ActivityLog.LogError(nameof(VsCopilotChatVoice), "Read copied reply failed: " + error.GetType().FullName + " (" + error.HResult + ").");
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            VsShellUtilities.ShowMessageBox(this,
                error is ArgumentException || error is InvalidOperationException ? error.Message :
                    "Could not read the copied reply. The clipboard or speech worker may be unavailable. Try again after checking the Reader status.",
                "Read copied reply", OLEMSGICON.OLEMSGICON_WARNING, OLEMSGBUTTON.OLEMSGBUTTON_OK, OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
        }
    }

    private async Task PresentCopiedReplyAsync(CapturedReply reply, bool play)
    {
        await playbackTransition.WaitAsync(DisposalToken);
        try
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            if (disposingPlayback || !runtimeSettingsCurrent || ReadAloudCaptureStop.IsCaptureHeld)
                throw new InvalidOperationException("Reader settings are unavailable or microphone capture is active. Stop capture before reading copied text.");
            await RetireNativePlaybackAsync();
            copiedReply = reply;
            ToolWindowPane pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, true, DisposalToken);
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            var window = (ReaderToolWindow)pane;
            copiedReader = window;
            await window.PresentAsync(reply, token => Task.FromResult(!disposingPlayback && ReferenceEquals(copiedReply, reply)), DisposalToken);
            await ShowToolWindowAsync(typeof(ReaderToolWindow), 0, true, DisposalToken);
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            if (play)
                await (window.NativeView ?? throw new InvalidOperationException("The copied reply Reader is unavailable.")).TogglePlaybackAsync();
        }
        finally { playbackTransition.Release(); }
    }

    private static void ConfigureTheme(FrameworkElement element)
    {
        if (element is Border group)
        {
            // ToolWindowBorder is deliberately subtle and nearly vanished in Dark. The inactive command-bar text brush is a
            // theme-bound neutral that stays visible in Light, Dark and High Contrast without a hard-coded colour.
            group.SetResourceReference(Border.BorderBrushProperty, EnvironmentColors.CommandBarTextInactiveBrushKey);
            return;
        }
        if (!(element is ButtonBase button))
            throw new ArgumentException("Unsupported voice toolbar element.", nameof(element));
        button.SetResourceReference(FrameworkElement.StyleProperty, button is ToggleButton
            ? ToolBar.ToggleButtonStyleKey : ToolBar.ButtonStyleKey);
        // Enabled controls (Settings) use normal text; only the unconnected Mic/Speaker previews look disabled.
        button.SetResourceReference(Control.ForegroundProperty, button.IsEnabled
            ? EnvironmentColors.ToolWindowTextBrushKey : SystemColors.GrayTextBrushKey);
    }

    protected override void Dispose(bool disposing)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
        try
        {
            if (disposing)
            {
                disposingPlayback = true;
                ReaderVoiceBridge.Apply = null;
                ReaderVoiceBridge.WorkerPath = null;
                IVsSolution? solution = solutionService;
                uint cookie = solutionEventsCookie;
                bool advised = solutionEventsAdvised;
                solutionService = null; solutionEventsCookie = 0;
                solutionEventsAdvised = false;
                if (solution != null && advised)
                {
                    try { ErrorHandler.ThrowOnFailure(solution.UnadviseSolutionEvents(cookie)); }
                    catch (Exception error) { ReportSolutionSettingsFailure("unsubscription", error); }
                }
                ReaderWindowState.ClosedByUser -= OnReaderClosedByUser;
                playbackTimer?.Stop();
                replyMonitor?.Dispose();
                ReaderSpeechBackend.DiscardSpare();
                ReaderSpeechBackend.PoolEnabled = false;
                ReaderSpeechBackend.Log = null; ReaderSpeechBackend.WarmUpOptions = null;
                if (explicitReplies != null) explicitReplies.Added -= OnExplicitReplyAdded;
                if (nativePlayback != null)
                {
                    Task retirement = nativePlayback.RetireAsync();
                    _ = retirement.ContinueWith(task => ReportPlaybackFailure(task.Exception!.GetBaseException()),
                        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                }
                if (copiedReader?.NativeView is NativeReaderView copiedView)
                {
                    Task retirement = copiedView.RetirePlaybackAsync();
                    _ = retirement.ContinueWith(task => ReportPlaybackFailure(task.Exception!.GetBaseException()),
                        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                }
                copiedReply = null; copiedReader = null;
                OwnedResourceCleanup.DisposeAll(controllerSupervisor, inputWiring, explicitReplies, metadataBridge, gesturePoc, bridgePoc, toolbar);
            }
        }
        finally { base.Dispose(disposing); }
    }
}