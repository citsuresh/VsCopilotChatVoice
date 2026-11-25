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
    private ChatMetadataBridge? metadataBridge;
    private ExplicitReplyDelivery? explicitReplies;
    private NativeReplyPlayback? nativePlayback;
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
        catch (OperationCanceledException) { /* Origin, settings or owner retirement superseded this intent. */ }
        catch (Exception error) { ReportPlaybackFailure(error); }
    }).Task.Forget();

    private static void ReportPlaybackFailure(Exception error) => ActivityLog.LogError(nameof(VsCopilotChatVoice),
        "Native reply playback failed: " + error.GetType().FullName + " (" + error.HResult + ").");

    private async Task ReceiveNativeReplyAsync(ExplicitReplySelection selection)
    {
        await playbackTransition.WaitAsync(DisposalToken);
        try
        {
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            if (copiedReply != null) return;
            ExplicitReplyDelivery source = explicitReplies ?? throw new OperationCanceledException("The explicit reply source retired.");
            if (!await source.IsRetainedAsync(selection, DisposalToken)) return;
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            NativeReplyPlayback runtime = await EnsureNativePlaybackAsync(selection, source);
            await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
            UpdateRuntimeSettings();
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
        }
        return nativePlayback;
    }

    private async Task<NativeReaderView> PresentNativeReplyAsync(ExplicitReplyDelivery source,
        ExplicitReplySelection selection, CancellationToken cancellation)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        UpdateRuntimeSettings();
        if (disposingPlayback || !runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled || ReadAloudCaptureStop.IsCaptureHeld)
            throw new OperationCanceledException("Automatic native presentation is disabled.");
        ToolWindowPane pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, true, cancellation);
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        UpdateRuntimeSettings();
        if (!runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled || ReadAloudCaptureStop.IsCaptureHeld || disposingPlayback)
            throw new OperationCanceledException("Automatic native presentation was superseded.");
        var window = (ReaderToolWindow)pane;
        await window.PresentAsync(selection.Reply, token => source.IsRetainedAsync(selection, token), cancellation);
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellation);
        UpdateRuntimeSettings();
        if (!runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled || ReadAloudCaptureStop.IsCaptureHeld || disposingPlayback)
            throw new OperationCanceledException("Automatic native presentation was superseded.");
        window.ShowWithoutActivation();
        return window.NativeView ?? throw new InvalidOperationException("The delivered native reader is unavailable.");
    }

    private async Task EnableNativeSpeakerAsync()
    {
        ExplicitReplyDelivery? source = explicitReplies;
        if (source == null) return;
        ExplicitReplySelection? latest = await source.LatestAsync(DisposalToken);
        if (latest == null) return;
        copiedReply = null;
        await ReceiveNativeReplyAsync(latest);
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        UpdateRuntimeSettings();
        nativePlayback?.SetPreferences(VoiceRuntimeSettings.SpeakerEnabled, QueuePolicy(VoiceRuntimeSettings.QueuePolicy), true);
    }

    private async Task HideNativeReaderAsync()
    {
        ToolWindowPane? pane = await FindToolWindowAsync(typeof(ReaderToolWindow), 0, false, DisposalToken);
        await JoinableTaskFactory.SwitchToMainThreadAsync(DisposalToken);
        if ((!runtimeSettingsCurrent || !VoiceRuntimeSettings.SpeakerEnabled) && pane is ReaderToolWindow window && window.NativeView is NativeReaderView view)
            await view.HideAsync(true);
    }

    private void OnPlaybackTick(object sender, EventArgs args)
    {
        ThreadHelper.ThrowIfNotOnUIThread();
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
                        if (previous is ReaderToolWindow window && window.NativeView is NativeReaderView view) await view.HideAsync(true);
                        VsShellUtilities.ShowMessageBox(this,
                            "No explicitly delivered completed reply is available for one current, trusted, idle conversation. Automatic capture is not connected.",
                            "Copilot Voice Reader", OLEMSGICON.OLEMSGICON_INFO, OLEMSGBUTTON.OLEMSGBUTTON_OK, OLEMSGDEFBUTTON.OLEMSGDEFBUTTON_FIRST);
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
            group.SetResourceReference(Border.BorderBrushProperty, EnvironmentColors.ToolWindowBorderBrushKey);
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
                playbackTimer?.Stop();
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
                OwnedResourceCleanup.DisposeAll(inputWiring, explicitReplies, metadataBridge, gesturePoc, bridgePoc, toolbar);
            }
        }
        finally { base.Dispose(disposing); }
    }
}