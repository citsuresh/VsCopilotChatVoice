using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.VisualStudio.Threading;
using VsCopilotChatVoice.Lifetime;
using VsCopilotChatVoice.Settings;
using VsCopilotChatVoice.Speech;
using VsCopilotChatVoice.Transcription;

namespace VsCopilotChatVoice.VisualStudio;

internal enum SettingsEditScope { Global, Solution, Window }

// Hosted by SettingsToolWindow. The view lives as long as the tool window, so the solution path and the temporary
// window overrides are read live rather than captured at construction.
internal sealed class SettingsView : UserControl, IDisposable
{
    private readonly ScopedSettingsStore store;
    private string? solutionPath;
    private readonly string workerPath;
    private readonly Func<VoiceOverrides> windowOverridesProvider;
    private readonly Action<VoiceOverrides> setWindowOverrides;
    private readonly Action settingsChanged;
    private readonly Action<Exception> reportError;
    private readonly ComboBox scope = new ComboBox();
    private readonly ComboBox voice = new ComboBox();
    private readonly ComboBox holdKey = new ComboBox();
    private readonly ComboBox micMode = new ComboBox();
    private readonly ComboBox recordingSource = new ComboBox();
    // The Whisper engine and model the user chooses for dictation (machine-wide, so always saved to the Global scope). Dictation is off until
    // both name valid files.
    private readonly TextBox transcriptionEngine = new TextBox { MinWidth = 120 };
    private readonly Button transcriptionEngineBrowse = new Button { Content = "Browse..." };
    private readonly TextBox transcriptionModel = new TextBox { MinWidth = 120 };
    private readonly Button transcriptionModelBrowse = new Button { Content = "Browse..." };
    private readonly TextBlock transcriptionStatus = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
    // "Test dictation": runs the chosen engine and model once on one second of silence and shows whether they work. Only on a click.
    private readonly Button transcriptionTest = new Button { Content = "Test dictation", HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 0, 4) };
    private readonly TextBlock transcriptionTestResult = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
    private bool transcriptionTesting;
    // The test itself, a seam so offline tests never start a real engine. Runs on a background thread.
    internal Func<string, string, EngineCheckResult> RunEngineCheck { get; set; } = (engine, model) => TranscriptionEngineCheck.Run(engine, model);
    private bool transcriptionLoading;
    // Shows the file chooser (title, filter) and returns the chosen path or null. A seam so tests never open a real dialog.
    internal Func<string, string, string?> PickFile { get; set; } = (title, filter) =>
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = filter, CheckFileExists = true, CheckPathExists = true, Multiselect = false };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    };
    private readonly ComboBox queuePolicy = new ComboBox();
    private readonly Slider rate = new Slider { Minimum = -10, Maximum = 10, TickFrequency = 1, IsSnapToTickEnabled = true };
    private readonly Slider volume = new Slider { Minimum = 0, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true };
    private readonly TextBlock rateValue = NumericValue("Rate value");
    private readonly TextBlock volumeValue = NumericValue("Volume value");
    private readonly CheckBox speaker = new CheckBox { Content = "Enable automatic read-aloud" };
    private readonly CheckBox autoSend = new CheckBox { Content = "Send after inserting (only when the chat is idle)" };
    private readonly CheckBox livePreview = new CheckBox { Content = "Show live transcript while recording" };
    private readonly CheckBox showReader = new CheckBox { Content = "Show the Reader window while reading" };
    private readonly ComboBox audioPolicy = new ComboBox();
    private readonly Slider duckPercent = new Slider { Minimum = 0, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true, Value = 25 };
    private readonly TextBlock duckPercentValue = NumericValue("Duck percentage value");
    private readonly ComboBox meetingAudio = new ComboBox();
    private readonly Slider meetingDuckPercent = new Slider { Minimum = 0, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true, Value = 25 };
    private readonly TextBlock meetingDuckPercentValue = NumericValue("Meeting duck percentage value");
    private readonly ComboBox theme = new ComboBox();
    private readonly Slider fontSize = new Slider { Minimum = 10, Maximum = 28, TickFrequency = 1, IsSnapToTickEnabled = true, Value = 13 };
    private readonly TextBlock fontSizeValue = NumericValue("Reader font size value");
    private readonly Slider recordLimit = new Slider { Minimum = VoiceOverrides.MinimumRecordLimit, Maximum = VoiceOverrides.MaximumRecordLimit, TickFrequency = 10, IsSnapToTickEnabled = true, Value = VoiceOverrides.DefaultRecordLimit };
    private readonly TextBlock recordLimitValue = NumericValue("Maximum recording length value");
    // The listening pill is drawn by the external pill host; these only store its look (#RRGGBB, blank = default).
    private readonly TextBox pillColor = new TextBox { MaxLength = 7 };
    private readonly Button pillColorChoose = new Button { Content = "Choose colour..." };
    internal Func<string, string?> PickPillColor { get; set; }
    private readonly Slider pillTransparency = new Slider { Minimum = VoiceOverrides.MinimumPillTransparency, Maximum = VoiceOverrides.MaximumPillTransparency, TickFrequency = 5, IsSnapToTickEnabled = true, Value = VoiceOverrides.DefaultPillTransparency };
    private readonly TextBlock pillTransparencyValue = NumericValue("Pill transparency value");
    private static readonly VoiceSetting[] AllFields = { VoiceSetting.SpeakerEnabled, VoiceSetting.VoiceName, VoiceSetting.Rate, VoiceSetting.Volume, VoiceSetting.AudioPolicy, VoiceSetting.DuckPercent, VoiceSetting.Theme, VoiceSetting.FontSize, VoiceSetting.PillColor, VoiceSetting.PillTransparency, VoiceSetting.HoldKey, VoiceSetting.QueuePolicy, VoiceSetting.MeetingAudio, VoiceSetting.MeetingDuckPercent, VoiceSetting.MicMode, VoiceSetting.AutoSend, VoiceSetting.LivePreview, VoiceSetting.RecordLimit, VoiceSetting.RecordingSource, VoiceSetting.ShowReader };
    private readonly HashSet<VoiceSetting> pendingFields = new HashSet<VoiceSetting>();
    private readonly TextBlock status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) };
    private readonly Button preview = new Button { Content = "Preview", IsEnabled = false };
    private readonly Button stop = new Button { Content = "Stop", IsEnabled = false };
    private readonly Button reset = new Button { Content = "Reset" };
    // Sliders save once the value settles, so dragging does not write on every tick.
    private readonly System.Windows.Threading.DispatcherTimer saveTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly List<SpeechVoiceCapability> capabilities = new List<SpeechVoiceCapability>();
    private SpeechWorkerHost? previewHost;
    private AudioPolicyScope? previewAudio;
    private CancellationTokenSource? previewRun;
    private readonly IDisposable captureStopRegistration;
    private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
    private bool disposed;
    private SpeechCapabilityReport? capabilityReport;
    private bool loading;
    private bool capabilitiesRequested;
    private string? unavailableVoiceName;
    private VoiceOverrides loadedOverrides = new VoiceOverrides();
    private EffectiveVoiceSettings inheritedValues = new EffectiveVoiceSettings(new VoiceOverrides(), new VoiceOverrides(), new VoiceOverrides());

    private VoiceOverrides windowOverrides => windowOverridesProvider();

    internal event Action? SpeakerEnableRequested;

    internal SettingsView(ScopedSettingsStore store, string? solutionPath, string workerPath,
        Func<VoiceOverrides> windowOverridesProvider, Action<VoiceOverrides> setWindowOverrides, Action settingsChanged, Action<Exception> reportError)
    {
        this.store = store ?? throw new ArgumentNullException(nameof(store));
        this.solutionPath = solutionPath;
        this.workerPath = workerPath ?? throw new ArgumentNullException(nameof(workerPath));
        this.windowOverridesProvider = windowOverridesProvider ?? throw new ArgumentNullException(nameof(windowOverridesProvider));
        this.setWindowOverrides = setWindowOverrides ?? throw new ArgumentNullException(nameof(setWindowOverrides));
        this.settingsChanged = settingsChanged ?? throw new ArgumentNullException(nameof(settingsChanged));
        this.reportError = reportError ?? throw new ArgumentNullException(nameof(reportError));
        PickPillColor = ShowPillColorDialog;
        captureStopRegistration = ReadAloudCaptureStop.Register(StopPreviewForCaptureAsync);
        MinWidth = 320;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, EnvironmentColors.ToolWindowBackgroundBrushKey);
        SetResourceReference(ForegroundProperty, EnvironmentColors.ToolWindowTextBrushKey);
        AutomationProperties.SetName(this, "Copilot Voice Settings");
        AutomationProperties.SetAutomationId(status, "VoiceSettingsStatus");
        status.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(TextBlock.Text)) { Source = status, Mode = BindingMode.OneWay });
        AutomationProperties.SetLiveSetting(status, AutomationLiveSetting.Polite);
        BuildLayout();
        scope.SelectionChanged += (sender, args) => { if (!loading) LoadScope(); };
        preview.Click += (sender, args) => Observe(PreviewAsync());
        stop.Click += (sender, args) => Observe(StopPreviewAsync());
        reset.Click += (sender, args) => { saveTimer.Stop(); Observe(ResetAsync()); };
        audioPolicy.SelectionChanged += (sender, args) => UpdateAudioVisibility();
        meetingAudio.SelectionChanged += (sender, args) => UpdateMeetingVisibility();
        saveTimer.Tick += (sender, args) => { saveTimer.Stop(); SaveNow(); };
        speaker.Checked += (sender, args) => SaveSpeakerNow();
        speaker.Unchecked += (sender, args) => SaveField(VoiceSetting.SpeakerEnabled);
        speaker.Indeterminate += (sender, args) => SaveField(VoiceSetting.SpeakerEnabled);
        autoSend.Checked += (sender, args) => SaveField(VoiceSetting.AutoSend);
        autoSend.Unchecked += (sender, args) => SaveField(VoiceSetting.AutoSend);
        autoSend.Indeterminate += (sender, args) => SaveField(VoiceSetting.AutoSend);
        livePreview.Checked += (sender, args) => SaveField(VoiceSetting.LivePreview);
        livePreview.Unchecked += (sender, args) => SaveField(VoiceSetting.LivePreview);
        livePreview.Indeterminate += (sender, args) => SaveField(VoiceSetting.LivePreview);
        showReader.Checked += (sender, args) => SaveField(VoiceSetting.ShowReader);
        showReader.Unchecked += (sender, args) => SaveField(VoiceSetting.ShowReader);
        showReader.Indeterminate += (sender, args) => SaveField(VoiceSetting.ShowReader);
        voice.SelectionChanged += (sender, args) => SaveField(VoiceSetting.VoiceName);
        holdKey.SelectionChanged += (sender, args) => SaveHoldKey();
        micMode.SelectionChanged += (sender, args) => SaveMicMode();
        recordingSource.SelectionChanged += (sender, args) => SaveRecordingSource();
        transcriptionTest.Click += (sender, args) => StartTranscriptionTest();
        transcriptionEngineBrowse.Click += (sender, args) => BrowseTranscription(true);
        transcriptionModelBrowse.Click += (sender, args) => BrowseTranscription(false);
        foreach (TextBox box in new[] { transcriptionEngine, transcriptionModel })
        {
            TextBox captured = box;
            captured.LostKeyboardFocus += (sender, args) => SaveTranscription();
            captured.KeyDown += (sender, args) => { if (args.Key == Key.Enter) SaveTranscription(); };
        }
        queuePolicy.SelectionChanged += (sender, args) => SaveQueuePolicy();
        audioPolicy.SelectionChanged += (sender, args) => SaveField(VoiceSetting.AudioPolicy);
        meetingAudio.SelectionChanged += (sender, args) => SaveField(VoiceSetting.MeetingAudio);
        theme.SelectionChanged += (sender, args) => SaveField(VoiceSetting.Theme);
        rate.ValueChanged += (sender, args) => ScheduleSave(VoiceSetting.Rate);
        volume.ValueChanged += (sender, args) => ScheduleSave(VoiceSetting.Volume);
        duckPercent.ValueChanged += (sender, args) => ScheduleSave(VoiceSetting.DuckPercent);
        meetingDuckPercent.ValueChanged += (sender, args) => ScheduleSave(VoiceSetting.MeetingDuckPercent);
        fontSize.ValueChanged += (sender, args) => ScheduleSave(VoiceSetting.FontSize);
        recordLimit.ValueChanged += (sender, args) => ScheduleSave(VoiceSetting.RecordLimit);
        pillTransparency.ValueChanged += (sender, args) => { UpdatePillColorLook(); ScheduleSave(VoiceSetting.PillTransparency); };
        pillColor.TextChanged += (sender, args) => { UpdatePillColorLook(); ScheduleSave(VoiceSetting.PillColor); };
        // Clearing the box means "use the inherited colour": show that colour again once the box is left.
        pillColor.LostKeyboardFocus += (sender, args) => RestorePillColorDisplay();
        pillColorChoose.Click += (sender, args) => ChoosePillColor();
        Loaded += (sender, args) =>
        {
            // Loaded fires again whenever the pane is re-docked; discover voices only once.
            if (disposed || capabilitiesRequested) return;
            capabilitiesRequested = true;
            Observe(LoadCapabilitiesAsync());
        };
        VSColorTheme.ThemeChanged += OnPillPreviewThemeChanged;
        SystemParameters.StaticPropertyChanged += OnPillPreviewSystemChanged;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        VSColorTheme.ThemeChanged -= OnPillPreviewThemeChanged;
        SystemParameters.StaticPropertyChanged -= OnPillPreviewSystemChanged;
        SpeakerEnableRequested = null;
        try { FlushPendingSave(); }
        finally
        {
            saveTimer.Stop();
            SpeechWorkerHost? host = previewHost; previewHost = null;
            AudioPolicyScope? audio = previewAudio; previewAudio = null;
            CancellationTokenSource? run = previewRun; previewRun = null;
            try { lifetime.Cancel(); }
            finally
            {
                try { run?.Cancel(); }
                finally { CleanupOwned(captureStopRegistration, host, audio, run, lifetime); }
            }
        }
    }

    private void CleanupOwned(params IDisposable?[] resources)
    {
        try { OwnedResourceCleanup.DisposeAll(resources); }
        catch (AggregateException error)
        { status.Text = "Preview cleanup failed."; reportError(error); throw; }
    }

    // The pane survives closing; reload external changes even when its solution has not changed.
    internal void UpdateSolutionPath(string? path)
    {
        if (disposed) return;
        FlushPendingSave();
        if (pendingFields.Count != 0) return;
        if (string.Equals(solutionPath, path, StringComparison.OrdinalIgnoreCase))
        {
            LoadScope();
            return;
        }
        solutionPath = path;
        var solutionItem = (ComboBoxItem)scope.Items[1];
        solutionItem.Content = path == null ? "This solution (unavailable)" : "This solution";
        solutionItem.IsEnabled = path != null;
        if (path == null && SelectedScope == SettingsEditScope.Solution) scope.SelectedIndex = 0;
        else LoadScope();
    }

    private void BuildLayout()
    {
        ApplyVisualStudioTheme();
        SetResourceReference(FontFamilyProperty, Microsoft.VisualStudio.Shell.VsFonts.EnvironmentFontFamilyKey);
        SetResourceReference(FontSizeProperty, Microsoft.VisualStudio.Shell.VsFonts.EnvironmentFontSizeKey);
        // Keyboard order follows child order, so the scrolling form is added before the footer (Reset last).
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.SetResourceReference(Panel.BackgroundProperty, EnvironmentColors.ToolWindowBackgroundBrushKey);

        var versionHeader = new TextBlock
        {
            Text = ExtensionVersion.DisplayName,
            FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(16, 12, 16, 0)
        };
        AutomationProperties.SetAutomationId(versionHeader, "VoiceSettingsExtensionVersion");
        AutomationProperties.SetName(versionHeader, versionHeader.Text);
        root.Children.Add(versionHeader);

        // Footer: status on the left, Reset on the right. Changes are saved as they are made, like VS Options.
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(reset);
        foreach (Button button in buttons.Children)
        {
            button.MinWidth = 80; button.Padding = new Thickness(12, 3, 12, 3); button.Margin = new Thickness(8, 0, 0, 0);
            AutomationProperties.SetName(button, button.Content.ToString());
        }
        status.Margin = new Thickness(0, 0, 12, 0); status.VerticalAlignment = VerticalAlignment.Center;
        var footerGrid = new Grid();
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition());
        footerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footerGrid.Children.Add(status); Grid.SetColumn(buttons, 1); footerGrid.Children.Add(buttons);
        var footer = new Border { Padding = new Thickness(16, 10, 16, 10), BorderThickness = new Thickness(0, 1, 0, 0), Child = footerGrid };
        footer.SetResourceReference(Border.BorderBrushProperty, EnvironmentColors.ToolWindowBorderBrushKey);
        footer.SetResourceReference(Border.BackgroundProperty, EnvironmentColors.ToolWindowBackgroundBrushKey);
        Grid.SetRow(footer, 2);

        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        Grid.SetRow(scroll, 1);
        var panel = new StackPanel { Margin = new Thickness(16, 12, 16, 12) };
        scroll.Content = panel;

        scope.Items.Add(new ComboBoxItem { Content = "Global defaults", Tag = SettingsEditScope.Global });
        scope.Items.Add(new ComboBoxItem { Content = solutionPath == null ? "This solution (unavailable)" : "This solution", Tag = SettingsEditScope.Solution, IsEnabled = solutionPath != null });
        scope.Items.Add(new ComboBoxItem { Content = "This VS window (temporary)", Tag = SettingsEditScope.Window });
        scope.SelectedIndex = solutionPath == null ? 0 : 1;
        Grid section = Section(panel, "Settings scope", true);
        AddRow(section, "Changes apply to", scope);

        section = Section(panel, "Speech", false);
        var voiceButtons = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (Button button in new[] { preview, stop })
        {
            button.MinWidth = 70; button.Padding = new Thickness(10, 2, 10, 2); button.Margin = new Thickness(8, 0, 0, 0);
            AutomationProperties.SetName(button, button.Content.ToString());
            voiceButtons.Children.Add(button);
        }
        // Voice is added before Preview/Stop so Tab follows the visual left-to-right order.
        var voiceRow = new Grid();
        voiceRow.ColumnDefinitions.Add(new ColumnDefinition());
        voiceRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(voiceButtons, 1); voiceRow.Children.Add(voice); voiceRow.Children.Add(voiceButtons);
        AddRow(section, "Voice", voiceRow, voice);
        AddRow(section, "Rate", SliderRow(rate, rateValue, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)), rate);
        AddRow(section, "Volume", SliderRow(volume, volumeValue, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%"), volume);
        SubHeading(section, "Read-aloud");
        AddSpanning(section, speaker);
        AddSpanning(section, showReader);
        showReader.ToolTip = "On by default. Turn it off to keep the Reader window hidden: replies are still read aloud in the background.";
        queuePolicy.Items.Add("Use inherited value");
        queuePolicy.Items.Add("Finish current, then latest");
        queuePolicy.Items.Add("Switch immediately to latest");
        queuePolicy.Items.Add("Read every reply in order");
        AddRow(section, "New replies", queuePolicy);
        queuePolicy.ToolTip = "Controls subsequent reply playback when automatic read-aloud is enabled. Skipped replies remain in session history; changing this setting does not start speech.";

        section = Section(panel, "Transcription", false);
        AutomationProperties.SetName(transcriptionEngine, "Whisper engine"); AutomationProperties.SetName(transcriptionModel, "Whisper model");
        AutomationProperties.SetName(transcriptionEngineBrowse, "Browse for the Whisper engine"); AutomationProperties.SetName(transcriptionModelBrowse, "Browse for the Whisper model");
        var transcriptionHelp = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6), Text = TranscriptionHelpText };
        transcriptionHelp.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.CommandBarTextInactiveBrushKey);
        AutomationProperties.SetName(transcriptionHelp, "How to set up dictation");
        AddSpanning(section, transcriptionHelp);
        AddRow(section, "Whisper engine", PathRow(transcriptionEngine, transcriptionEngineBrowse), transcriptionEngine);
        transcriptionEngine.ToolTip = "The path of the whisper.cpp command-line engine (whisper-cli.exe). Nothing is searched for or downloaded.";
        AddRow(section, "Whisper model", PathRow(transcriptionModel, transcriptionModelBrowse), transcriptionModel);
        transcriptionModel.ToolTip = "A whisper.cpp ggml model file (ggml-*.bin), for example ggml-base.en.bin. Larger models are more accurate but slower. Nothing is downloaded.";
        AddSpanning(section, transcriptionStatus);
        transcriptionStatus.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.CommandBarTextInactiveBrushKey);
        AutomationProperties.SetName(transcriptionStatus, "Transcription status");
        AutomationProperties.SetName(transcriptionTest, "Test dictation");
        transcriptionTest.ToolTip = "Runs the chosen engine and model once on one second of silence (no microphone, nothing is recorded or kept) and tells you whether dictation will work.";
        AddSpanning(section, transcriptionTest);
        AddSpanning(section, transcriptionTestResult);
        transcriptionTestResult.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.CommandBarTextInactiveBrushKey);
        AutomationProperties.SetName(transcriptionTestResult, "Dictation test result");
        UpdateTranscriptionStatus();

        section = Section(panel, "Input gestures", false);
        SubHeading(section, "Recording");
        micMode.Items.Add("Use inherited value");
        micMode.Items.Add("Click-to-toggle (default)");
        micMode.Items.Add("Hold-to-talk");
        AddRow(section, "Mic recording mode", micMode);
        micMode.ToolTip = "Saved immediately for Global, Solution or temporary Window scope. Applies to the next recording from Mic or the recording key without restarting; an active gesture keeps its mode. Toggle uses click/tap to start and click/tap again to stop; Hold uses press and release. Recording sends nothing unless 'Send after inserting' is turned on.";
        holdKey.Items.Add("Use inherited value");
        holdKey.Items.Add("Left Ctrl");
        holdKey.Items.Add("Right Ctrl");
        AddRow(section, "Recording key", holdKey);
        holdKey.ToolTip = "Keyboard alternative to Mic, following the selected recording mode: tap to start/stop in Toggle, or hold and release in Hold. Choose Global or Solution scope. The key choice is saved immediately and takes effect after Visual Studio restarts; temporary Window scope cannot change it. VSCOPILOTCHATVOICE_GESTURE_LEFT=1 forces Left Ctrl.";
        ToolTipService.SetShowOnDisabled(holdKey, true);
        recordingSource.Items.Add("Use inherited value");
        recordingSource.Items.Add("Microphone");
        recordingSource.Items.Add("Computer audio (what you hear)");
        AddRow(section, "Recording source", recordingSource);
        recordingSource.ToolTip = "What a recording listens to. Microphone is the default. Computer audio records what the computer is playing through its default playback device, for example a meeting or a video, so only record and share what you are allowed to. Saved immediately for Global, Solution or temporary Window scope and applies to the next recording. While it is on, anything the computer plays during the recording is included, including this extension's own read-aloud voice.";
        Describe(section, "Microphone, or the sound the computer is playing (a meeting, a video). Applies to the next recording.");
        AddRow(section, "Maximum recording length", SliderRow(recordLimit, recordLimitValue, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " s"), recordLimit);
        Describe(section, "Recording stops by itself at this length, with a beep. What was said is still inserted, but never sent.");
        SubHeading(section, "After recording");
        AddSpanning(section, autoSend);
        Describe(section, "Sends the text to Copilot once it is inserted, only into an empty box while the chat is idle. Off by default.", 26);
        SubHeading(section, "While recording");
        AddSpanning(section, livePreview);
        Describe(section, "Shows a rough transcript on the pill as you speak. Only the final transcript is inserted. Off by default.", 26);
        recordLimit.ToolTip = "The longest single recording, from 10 seconds to 5 minutes (default 2 minutes). When it is reached the recording stops by itself with a beep and a pill message, the text is transcribed and inserted, and it is never sent automatically, because the sentence may be cut off. Applies to the next recording. Longer recordings take longer to transcribe.";
        livePreview.ToolTip = "Off by default. When on, the pill shows a rough transcript under the waveform while you speak, refreshed every few seconds. It is only a preview: when you stop, the whole recording is transcribed again and that final text is what gets inserted. The preview uses extra processor time while recording.";
        autoSend.ToolTip = "Off by default. When on, the dictated text is sent to Copilot right after it is inserted, but only if the composer was empty and the chat is idle. If Copilot is working, or you had already typed something, the text is only inserted and you send it yourself. Steer is never used. Speech recognition can be wrong, so review the risk in Agent mode, where a sent message can run commands.";

        section = Section(panel, "Other application audio", false);
        audioPolicy.Items.Add("Off"); audioPolicy.Items.Add("Duck to percentage"); audioPolicy.Items.Add("Suppress while speaking"); audioPolicy.SelectedIndex = 0;
        AddRow(section, "While speaking", audioPolicy);
        AddRow(section, "Duck percentage", SliderRow(duckPercent, duckPercentValue, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%"), duckPercent);

        section = Section(panel, "Online meetings", false);
        meetingAudio.Items.Add("Mute (keep reading silently)"); meetingAudio.Items.Add("Duck to percentage"); meetingAudio.Items.Add("Ignore meetings"); meetingAudio.SelectedIndex = 0;
        meetingAudio.ToolTip = "A meeting is assumed while another application, such as Teams, Zoom or a browser call, is using the microphone. The Reader keeps reading and highlighting, but its own voice is muted or ducked for each paragraph that starts during the meeting.";
        AddRow(section, "During a meeting", meetingAudio);
        AddRow(section, "Meeting duck percentage", SliderRow(meetingDuckPercent, meetingDuckPercentValue, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%"), meetingDuckPercent);

        section = Section(panel, "Reader appearance", false);
        theme.Items.Add("Follow Visual Studio"); theme.Items.Add("Light"); theme.Items.Add("Dark"); theme.Items.Add("High Contrast (system)"); theme.SelectedIndex = 0;
        AddRow(section, "Theme", theme);
        AddRow(section, "Font size", SliderRow(fontSize, fontSizeValue, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " pt"), fontSize);

        section = Section(panel, "Listening pill", false);
        AddRow(section, "Pill colour (#RRGGBB)", PathRow(pillColor, pillColorChoose), pillColor);
        AutomationProperties.SetName(pillColorChoose, "Choose pill colour");
        pillColorChoose.ToolTip = "Opens the Windows colour dialog, including custom RGB colours. Transparency is set separately below.";
        pillColor.SetResourceReference(BackgroundProperty, EnvironmentColors.ComboBoxBackgroundBrushKey);
        pillColor.SetResourceReference(ForegroundProperty, EnvironmentColors.ComboBoxTextBrushKey);
        pillColor.SetResourceReference(BorderBrushProperty, EnvironmentColors.ComboBoxBorderBrushKey);
        pillColor.ToolTip = "The colour the pill uses, as six hex digits such as #006064. The background previews the colour and transparency over this page. Italic text means the inherited or default colour; type another to change it, or clear the box to go back. High Contrast uses system colours instead.";
        AddRow(section, "Pill transparency", SliderRow(pillTransparency, pillTransparencyValue, value => value.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + "%"), pillTransparency);

        var inherited = new TextBlock { Text = "Changes are saved as you make them. Inherited values come from the lower-priority scope. Reset clears overrides for Solution or Window; Global restores built-in defaults.", TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 0) };
        inherited.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.CommandBarTextInactiveBrushKey);
        panel.Children.Add(inherited);
        root.Children.Add(scroll); root.Children.Add(footer); Content = root;
        LoadScope(); UpdateAudioVisibility(); UpdateMeetingVisibility();
    }

    // Multiplies the inherited font size, so headings stay relative to the Visual Studio environment font like the Options page.
    private sealed class ScaleConverter : System.Windows.Data.IValueConverter
    {
        private readonly double factor;
        internal ScaleConverter(double factor) => this.factor = factor;
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) =>
            value is double size ? Math.Round(size * factor, 1) : value;
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }

    private static void ScaleFont(TextBlock text, double factor) =>
        text.SetBinding(TextBlock.FontSizeProperty, new System.Windows.Data.Binding("FontSize")
        {
            RelativeSource = new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.FindAncestor, typeof(SettingsView), 1),
            Converter = new ScaleConverter(factor),
        });

    // A section: a larger heading with a rule, then its settings indented behind an accent bar (the theme's accent, as in Options).
    private static Grid Section(Panel host, string title, bool first)
    {
        var header = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, first ? 0 : 26, 0, 4) };
        ScaleFont(header, 1.45);
        header.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.ToolWindowTextBrushKey);
        var rule = new Border { Height = 1, Margin = new Thickness(0, 0, 0, 10) };
        rule.SetResourceReference(Border.BackgroundProperty, EnvironmentColors.ToolWindowBorderBrushKey);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var group = new Border { BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(14, 2, 0, 2), Margin = new Thickness(4, 0, 0, 0), Child = grid };
        group.SetResourceReference(Border.BorderBrushProperty, EnvironmentColors.MainWindowActiveDefaultBorderBrushKey);
        host.Children.Add(header); host.Children.Add(rule); host.Children.Add(group);
        return grid;
    }

    // A bold label that starts a sub-group inside a section. It is plain text, so it never takes focus and does not change Tab order.
    private static void SubHeading(Grid grid, string title)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var text = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, row == 0 ? 0 : 14, 0, 2) };
        text.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.ToolWindowTextBrushKey);
        Grid.SetRow(text, row); Grid.SetColumnSpan(text, 2);
        grid.Children.Add(text);
    }

    // A dimmed explanation under a setting, like the descriptions on the Options page (the full text stays in the tooltip too).
    private static void Describe(Grid grid, string text, double indent = 0)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(indent, 0, 0, 6) };
        block.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.CommandBarTextInactiveBrushKey);
        Grid.SetRow(block, row); Grid.SetColumnSpan(block, 2);
        grid.Children.Add(block);
    }

    private static void AddRow(Grid grid, string label, FrameworkElement control, FrameworkElement? named = null)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
        text.SetResourceReference(TextBlock.ForegroundProperty, EnvironmentColors.ToolWindowTextBrushKey);
        control.Margin = new Thickness(0, 4, 0, 4); control.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(named ?? control, label);
        Grid.SetRow(text, row); Grid.SetRow(control, row); Grid.SetColumn(control, 1);
        grid.Children.Add(text); grid.Children.Add(control);
    }

    private static void AddSpanning(Grid grid, FrameworkElement control)
    {
        int row = grid.RowDefinitions.Count;
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        control.Margin = new Thickness(0, 4, 0, 4);
        Grid.SetRow(control, row); Grid.SetColumnSpan(control, 2);
        grid.Children.Add(control);
    }

    private void ApplyVisualStudioTheme()
    {
        // Implicit styles for every control type used here; they follow the active VS theme, including disabled state.
        // VS's public control styles look like the classic tool-window controls, not the modern Options page, so the
        // self-contained EnvironmentColors styles (accent from SystemHighlight) are used for every control type here.
        Resources[typeof(Button)] = VsThemedStyles.Button();
        Resources[typeof(ComboBox)] = VsThemedStyles.ComboBox();
        Resources[typeof(ComboBoxItem)] = VsThemedStyles.ComboBoxItem();
        Resources[typeof(CheckBox)] = VsThemedStyles.CheckBox();
        Resources[typeof(Slider)] = VsThemedStyles.Slider();
        Resources[typeof(TextBox)] = VsThemedStyles.TextBox();
    }

    private static TextBlock NumericValue(string name)
    {
        var value = new TextBlock
        {
            Width = 64, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0), FontWeight = FontWeights.SemiBold
        };
        AutomationProperties.SetName(value, name);
        return value;
    }

    private static DockPanel SliderRow(Slider slider, TextBlock value, Func<double, string> format)
    {
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(value, Dock.Right); row.Children.Add(value); row.Children.Add(slider);
        slider.ValueChanged += (sender, args) => value.Text = format(args.NewValue);
        value.Text = format(slider.Value);
        return row;
    }

    private SettingsEditScope SelectedScope => (SettingsEditScope)((ComboBoxItem)scope.SelectedItem).Tag;
    private VoiceOverrides CurrentOverrides(out string? inputNotice)
    {
        string? selectedVoice = voice.SelectedItem is SpeechVoiceCapability item ? item.Name : voice.SelectedItem as string;
        if (unavailableVoiceName != null && string.Equals(selectedVoice, unavailableVoiceName + " (unavailable)", StringComparison.Ordinal)) selectedVoice = unavailableVoiceName;
        if (string.IsNullOrWhiteSpace(selectedVoice) || selectedVoice == "Use inherited value") selectedVoice = null;
        return new VoiceOverrides(speaker.IsThreeState && speaker.IsChecked == null ? null : speaker.IsChecked == true,
            selectedVoice,
            Preserve(loadedOverrides.Rate, (int)rate.Value, inheritedValues.Rate.Value),
            Preserve(loadedOverrides.Volume, (int)volume.Value, inheritedValues.Volume.Value),
            Preserve(loadedOverrides.AudioPolicy, audioPolicy.SelectedIndex, inheritedValues.AudioPolicy.Value),
            Preserve(loadedOverrides.DuckPercent, (int)duckPercent.Value, inheritedValues.DuckPercent.Value),
            Preserve(loadedOverrides.Theme, theme.SelectedIndex, inheritedValues.Theme.Value),
            Preserve(loadedOverrides.FontSize, (int)fontSize.Value, inheritedValues.FontSize.Value),
            CurrentPillColor(out inputNotice),
            Preserve(loadedOverrides.PillTransparency, (int)pillTransparency.Value, inheritedValues.PillTransparency.Value),
            CurrentHoldKey(), CurrentQueuePolicy(),
            Preserve(loadedOverrides.MeetingAudio, meetingAudio.SelectedIndex, inheritedValues.MeetingAudio.Value),
            Preserve(loadedOverrides.MeetingDuckPercent, (int)meetingDuckPercent.Value, inheritedValues.MeetingDuckPercent.Value),
            CurrentMicMode(),
            // (recording source is the last constructor argument, below)
            autoSend.IsThreeState && autoSend.IsChecked == null ? null : autoSend.IsChecked == true,
            livePreview.IsThreeState && livePreview.IsChecked == null ? null : livePreview.IsChecked == true,
            Preserve(loadedOverrides.RecordLimit, (int)recordLimit.Value, inheritedValues.RecordLimit.Value),
            CurrentRecordingSource(),
            showReader: showReader.IsThreeState && showReader.IsChecked == null ? null : showReader.IsChecked == true);
    }

    private RecordingSource? CurrentRecordingSource() => recordingSource.SelectedIndex switch
    {
        1 => RecordingSource.Microphone,
        2 => RecordingSource.ComputerAudio,
        _ => (RecordingSource?)null,
    };

    private static string RecordingSourceLabel(RecordingSource value) => value == RecordingSource.Microphone ? "Microphone (default)" : "Computer audio";

    private MicRecordingMode? CurrentMicMode() => micMode.SelectedIndex switch
    {
        0 => null,
        1 => MicRecordingMode.Toggle,
        2 => MicRecordingMode.Hold,
        _ => throw new InvalidOperationException("Select a Mic recording mode or use the inherited value.")
    };

    private VoiceReplyQueuePolicy? CurrentQueuePolicy() => queuePolicy.SelectedIndex switch
    {
        0 => null,
        1 => VoiceReplyQueuePolicy.FinishCurrentThenLatest,
        2 => VoiceReplyQueuePolicy.SwitchImmediatelyToLatest,
        3 => VoiceReplyQueuePolicy.ReadEveryReplyInOrder,
        _ => throw new InvalidOperationException("Select a reply queue policy or use the inherited value.")
    };

    private HoldGestureKey? CurrentHoldKey() => holdKey.SelectedIndex switch
    {
        0 => null,
        1 => HoldGestureKey.LeftCtrl,
        2 => HoldGestureKey.RightCtrl,
        _ => throw new InvalidOperationException("Select a hold key or use the inherited value.")
    };

    // The colour this scope would use if it set none: what the broader scopes give, or the pill's own default. The box shows it (italic) when this
    // scope sets none, so leaving it unchanged is not a choice and saves nothing.
    private string InheritedPillColor() =>
        inheritedValues.PillColor.Value.Length != 0 ? inheritedValues.PillColor.Value.ToUpperInvariant() : VoiceOverrides.DefaultPillColor;

    internal const string InheritedLook = "inherited";

    private void UpdatePillColorLook()
    {
        if (disposed) return;
        bool inherited = loadedOverrides.PillColor == null && string.Equals(pillColor.Text.Trim(), InheritedPillColor(), StringComparison.OrdinalIgnoreCase);
        pillColor.Tag = inherited ? InheritedLook : null;
        pillColor.FontStyle = inherited ? FontStyles.Italic : FontStyles.Normal;
        ApplyPillColorPreview(SystemParameters.HighContrast);
    }

    private void ApplyPillColorPreview(bool highContrast)
    {
        if (disposed) return;
        if (highContrast)
        {
            pillColor.SetResourceReference(BackgroundProperty, SystemColors.WindowBrushKey);
            pillColor.SetResourceReference(ForegroundProperty, SystemColors.WindowTextBrushKey);
            pillColor.SetResourceReference(TextBox.CaretBrushProperty, SystemColors.WindowTextBrushKey);
            return;
        }

        string text = PillColorForDisplay();
        uint rgb = uint.Parse(text.Substring(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        byte alpha = (byte)Math.Round((1.0 - pillTransparency.Value / 100.0) * 255.0);
        Color color = Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        pillColor.Background = new SolidColorBrush(color);

        // Contrast is measured against the composited preview, not the unblended pill colour.
        Color backdrop = (Background as SolidColorBrush)?.Color ?? SystemColors.WindowColor;
        double opacity = alpha / 255.0;
        double Linear(byte channel, byte behind)
        {
            double value = (channel * opacity + behind * (1.0 - opacity)) / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
        double luminance = 0.2126 * Linear(color.R, backdrop.R) + 0.7152 * Linear(color.G, backdrop.G) + 0.0722 * Linear(color.B, backdrop.B);
        Brush foreground = luminance > 0.179 ? Brushes.Black : Brushes.White;
        pillColor.Foreground = foreground;
        pillColor.CaretBrush = foreground;
    }

    private string PillColorForDisplay()
    {
        string text = pillColor.Text.Trim();
        return VoiceOverrides.IsPillColor(text) ? text :
            text.Length == 0 ? InheritedPillColor() : loadedOverrides.PillColor ?? InheritedPillColor();
    }

    private sealed class ColorDialogOwner : System.Windows.Forms.IWin32Window
    {
        internal ColorDialogOwner(IntPtr handle) => Handle = handle;
        public IntPtr Handle { get; }
    }

    private string? ShowPillColorDialog(string initial)
    {
        if (PresentationSource.FromVisual(this) is not System.Windows.Interop.HwndSource source || source.Handle == IntPtr.Zero)
            throw new InvalidOperationException("The Settings window is unavailable for the colour dialog.");
        using var dialog = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            SolidColorOnly = true,
            Color = System.Drawing.ColorTranslator.FromHtml(initial)
        };
        return dialog.ShowDialog(new ColorDialogOwner(source.Handle)) == System.Windows.Forms.DialogResult.OK
            ? "#" + (dialog.Color.ToArgb() & 0xFFFFFF).ToString("X6", System.Globalization.CultureInfo.InvariantCulture)
            : null;
    }

    private void ChoosePillColor()
    {
        if (disposed || loading) return;
        try
        {
            string? chosen = PickPillColor(PillColorForDisplay());
            if (disposed || chosen == null) return;
            if (!VoiceOverrides.IsPillColor(chosen)) throw new InvalidDataException("The colour dialog returned an invalid colour.");
            pillColor.Text = chosen.ToUpperInvariant();
            SaveField(VoiceSetting.PillColor);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is InvalidDataException || ex is Win32Exception)
        { status.Text = "Pill colour could not be chosen: " + ex.Message; reportError(ex); }
    }

    private void OnPillPreviewThemeChanged(ThemeChangedEventArgs args)
    {
        if (!disposed)
#pragma warning disable VSTHRD001 // Theme brushes must finish updating before contrast is recalculated.
            Observe(Dispatcher.InvokeAsync(UpdatePillColorLook, System.Windows.Threading.DispatcherPriority.Background).Task);
#pragma warning restore VSTHRD001
    }

    private void OnPillPreviewSystemChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (!disposed && args.PropertyName == nameof(SystemParameters.HighContrast))
#pragma warning disable VSTHRD001 // System colour changes may arrive off-dispatcher; this callback only updates WPF controls.
            Observe(Dispatcher.InvokeAsync(UpdatePillColorLook).Task);
#pragma warning restore VSTHRD001
    }

    private void RestorePillColorDisplay()
    {
        if (disposed || loading || pillColor.Text.Trim().Length != 0) return;
        if (loadedOverrides.PillColor != null) SaveField(VoiceSetting.PillColor);
        loading = true;
        try { pillColor.Text = loadedOverrides.PillColor ?? InheritedPillColor(); }
        finally { loading = false; }
        UpdatePillColorLook();
    }

    // Blank means inherit; the inherited colour shown unchanged is also inherit; an invalid entry keeps the last saved colour and tells the user.
    private string? CurrentPillColor(out string? inputNotice)
    {
        inputNotice = null;
        string text = pillColor.Text.Trim();
        if (text.Length == 0) return null;
        if (VoiceOverrides.IsPillColor(text))
        {
            string chosen = text.ToUpperInvariant();
            if (loadedOverrides.PillColor == null && string.Equals(chosen, InheritedPillColor(), StringComparison.OrdinalIgnoreCase)) return null;
            return chosen;
        }
        inputNotice = "Pill colour must be #RRGGBB (for example #006064); the previous colour is kept.";
        status.Text = inputNotice;
        return loadedOverrides.PillColor;
    }

    private static int? Preserve(int? originalOverride, int current, int inherited) =>
        originalOverride.HasValue || current != inherited ? current : (int?)null;

    private bool LoadScope()
    {
        if (scope.SelectedItem == null) return false;
        saveTimer.Stop();
        pendingFields.Clear();
        loading = true;
        try
        {
            VoiceOverrides selected;
            if (SelectedScope == SettingsEditScope.Window)
            {
                selected = windowOverrides;
                VoiceOverrides global = store.ReadGlobal().Values;
                VoiceOverrides solution = solutionPath == null ? new VoiceOverrides() : store.ReadSolution(solutionPath).Values;
                inheritedValues = new EffectiveVoiceSettings(global, solution, new VoiceOverrides());
            }
            else if (SelectedScope == SettingsEditScope.Global)
            {
                selected = store.ReadGlobal().Values;
                inheritedValues = new EffectiveVoiceSettings(new VoiceOverrides(), new VoiceOverrides(), new VoiceOverrides());
            }
            else
            {
                selected = solutionPath == null ? new VoiceOverrides() : store.ReadSolution(solutionPath).Values;
                VoiceOverrides global = store.ReadGlobal().Values;
                inheritedValues = new EffectiveVoiceSettings(global, new VoiceOverrides(), new VoiceOverrides());
            }
            loadedOverrides = selected;
            ApplyOverrideControls(selected);
            EffectiveVoiceSettings effective = store.Load(solutionPath, windowOverrides);
            status.Text = "Effective values: voice " + Origin(effective.VoiceName.Origin) + ", rate " + Origin(effective.Rate.Origin) + ", volume " + Origin(effective.Volume.Origin) + ", Speaker " + (effective.SpeakerEnabled.Value ? "On" : "Off") + " (" + Origin(effective.SpeakerEnabled.Origin) + "), new replies " + QueuePolicyLabel(effective.QueuePolicy.Value) + " (" + Origin(effective.QueuePolicy.Origin) + "), Mic " + MicModeLabel(effective.MicMode.Value) + " (" + Origin(effective.MicMode.Origin) + "), send after inserting " + (effective.AutoSend.Value ? "On" : "Off") + " (" + Origin(effective.AutoSend.Origin) + "), live transcript " + (effective.LivePreview.Value ? "On" : "Off") + " (" + Origin(effective.LivePreview.Origin) + ").";
            return true;
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException)
        { status.Text = "Settings could not be loaded: " + ex.Message; reportError(ex); return false; }
        finally { loading = false; }
    }

    private void ApplyOverrideControls(VoiceOverrides selected)
    {
        speaker.IsThreeState = true; speaker.IsChecked = selected.SpeakerEnabled;
        // Inherited (unset) boxes show the value they inherit, dimmed, instead of an ambiguous mark.
        speaker.Tag = inheritedValues.SpeakerEnabled.Value ? "On" : "Off";
        autoSend.IsThreeState = true; autoSend.IsChecked = selected.AutoSend;
        autoSend.Tag = inheritedValues.AutoSend.Value ? "On" : "Off";
        livePreview.IsThreeState = true; livePreview.IsChecked = selected.LivePreview;
        showReader.IsThreeState = true; showReader.IsChecked = selected.ShowReader;
        showReader.Tag = inheritedValues.ShowReader.Value ? "On" : "Off";
        livePreview.Tag = inheritedValues.LivePreview.Value ? "On" : "Off";
        recordLimit.Value = selected.RecordLimit ?? inheritedValues.RecordLimit.Value;
        speaker.ToolTip = "Dimmed means the value is inherited. Click to override it.";
        holdKey.Items[0] = "Use inherited value (" + (inheritedValues.HoldKey.Value == HoldGestureKey.LeftCtrl ? "Left Ctrl" : "Right Ctrl") + ")";
        holdKey.IsEnabled = SelectedScope != SettingsEditScope.Window;
        holdKey.SelectedIndex = selected.HoldKey.HasValue ? (int)selected.HoldKey.Value + 1 : 0;
        micMode.Items[0] = "Use inherited value (" + MicModeLabel(inheritedValues.MicMode.Value) + ")";
        micMode.SelectedIndex = selected.MicMode.HasValue ? (int)selected.MicMode.Value + 1 : 0;
        LoadTranscriptionFromGlobal();
        recordingSource.Items[0] = "Use inherited value (" + RecordingSourceLabel(inheritedValues.RecordingSource.Value) + ")";
        recordingSource.SelectedIndex = selected.RecordingSource.HasValue ? (int)selected.RecordingSource.Value + 1 : 0;
        queuePolicy.Items[0] = "Use inherited value (" + QueuePolicyLabel(inheritedValues.QueuePolicy.Value) + ")";
        queuePolicy.SelectedIndex = selected.QueuePolicy.HasValue ? (int)selected.QueuePolicy.Value + 1 : 0;
        rate.Value = selected.Rate ?? 0; volume.Value = selected.Volume ?? 100;
        audioPolicy.SelectedIndex = selected.AudioPolicy ?? 0; duckPercent.Value = selected.DuckPercent ?? 25;
        meetingAudio.SelectedIndex = selected.MeetingAudio ?? inheritedValues.MeetingAudio.Value; meetingDuckPercent.Value = selected.MeetingDuckPercent ?? inheritedValues.MeetingDuckPercent.Value;
        theme.SelectedIndex = selected.Theme ?? 0; fontSize.Value = selected.FontSize ?? 13;
        pillTransparency.Value = selected.PillTransparency ?? inheritedValues.PillTransparency.Value;
        pillColor.Text = selected.PillColor ?? InheritedPillColor(); UpdatePillColorLook();
        unavailableVoiceName = null;
        voice.Items.Clear(); voice.Items.Add("Use inherited value");
        foreach (SpeechVoiceCapability item in capabilities.Where(v => v.Enabled).OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase)) voice.Items.Add(item);
        voice.SelectedIndex = selected.VoiceName == null ? 0 : Math.Max(0, voice.Items.Cast<object>().ToList().FindIndex(v => v is SpeechVoiceCapability capability && capability.Name == selected.VoiceName));
        if (selected.VoiceName != null && voice.SelectedIndex == 0) { unavailableVoiceName = selected.VoiceName; voice.Items.Insert(1, selected.VoiceName + " (unavailable)"); voice.SelectedIndex = 1; }
    }

    private static string Origin(SettingOrigin origin) => origin == SettingOrigin.BuiltIn ? "built-in" : origin.ToString().ToLowerInvariant() + " override";

    private static string MicModeLabel(MicRecordingMode value) => value == MicRecordingMode.Toggle ? "Click-to-toggle (default)" : "Hold-to-talk";

    private static string QueuePolicyLabel(VoiceReplyQueuePolicy value) => value switch
    {
        VoiceReplyQueuePolicy.FinishCurrentThenLatest => "finish current, then latest",
        VoiceReplyQueuePolicy.SwitchImmediatelyToLatest => "switch immediately to latest",
        VoiceReplyQueuePolicy.ReadEveryReplyInOrder => "read every reply in order",
        _ => throw new ArgumentOutOfRangeException(nameof(value))
    };

    private async Task LoadCapabilitiesAsync()
    {
        try
        {
            capabilityReport = await SpeechCapabilityQuery.QueryAsync(workerPath, TimeSpan.FromSeconds(15), lifetime.Token).ConfigureAwait(true);
            if (disposed) return;
            capabilities.Clear(); capabilities.AddRange(capabilityReport.Voices);
            bool scopeLoaded = LoadScope(); preview.IsEnabled = capabilityReport.Voices.Any(v => v.Enabled);
            if (scopeLoaded) status.Text = "Loaded " + capabilityReport.Voices.Count(v => v.Enabled) + " available System.Speech voices.";
        }
        catch (OperationCanceledException) when (disposed) { }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is InvalidOperationException || ex is TimeoutException || ex is UnauthorizedAccessException || ex is Win32Exception || ex is AggregateException)
        { status.Text = "Voice discovery failed: " + ex.Message + ". Preview is unavailable; no voice was substituted."; reportError(ex); }
    }

    private void FlushPendingSave()
    {
        if (!saveTimer.IsEnabled) return;
        saveTimer.Stop(); Observe(SaveAsync());
    }

    private void SaveNow()
    {
        if (disposed || loading) return;
        Observe(SaveAsync());
    }

    private void SaveSpeakerNow()
    {
        if (disposed || loading) return;
        pendingFields.Add(VoiceSetting.SpeakerEnabled);
        Observe(SaveSettingsAsync(true));
    }

    private void SaveField(VoiceSetting field)
    {
        if (disposed || loading) return;
        pendingFields.Add(field);
        SaveNow();
    }

    private void ScheduleSave(VoiceSetting field)
    {
        if (disposed || loading) return;
        pendingFields.Add(field);
        saveTimer.Stop();
        saveTimer.Start();
    }

    private void SaveHoldKey()
    {
        if (disposed || loading || SelectedScope == SettingsEditScope.Window) return;
        try
        {
            var patch = new VoiceSettingsPatch(new VoiceOverrides(holdKey: CurrentHoldKey()), new[] { VoiceSetting.HoldKey });
            if (SelectedScope == SettingsEditScope.Global) store.UpdateGlobal(patch);
            else
            {
                if (solutionPath == null) throw new InvalidOperationException("No solution is open; solution settings cannot be saved.");
                store.UpdateSolution(solutionPath, patch);
            }
            loadedOverrides = patch.Apply(loadedOverrides);
            settingsChanged();
            status.Text = "Recording key saved to " + scope.Text + ". Restart Visual Studio to apply it.";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException || ex is InvalidOperationException)
        { status.Text = "Recording key was not saved: " + ex.Message; reportError(ex); }
    }

    private void SaveQueuePolicy()
    {
        if (disposed || loading) return;
        try
        {
            var patch = new VoiceSettingsPatch(new VoiceOverrides(queuePolicy: CurrentQueuePolicy()), new[] { VoiceSetting.QueuePolicy });
            if (SelectedScope == SettingsEditScope.Global) store.UpdateGlobal(patch);
            else if (SelectedScope == SettingsEditScope.Solution)
            {
                if (solutionPath == null) throw new InvalidOperationException("No solution is open; solution settings cannot be saved.");
                store.UpdateSolution(solutionPath, patch);
            }
            else setWindowOverrides(patch.Apply(windowOverrides));
            loadedOverrides = patch.Apply(loadedOverrides);
            settingsChanged();
            status.Text = "Reply queue policy saved to " + scope.Text + ".";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException || ex is InvalidOperationException)
        { status.Text = "Reply queue policy was not saved: " + ex.Message; reportError(ex); }
    }

    // A path box with its Browse button, in tab order: the box first, then the button.
    private static Grid PathRow(TextBox box, Button browse)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        browse.Margin = new Thickness(8, 0, 0, 0); browse.MinWidth = 76; browse.Padding = new Thickness(10, 2, 10, 2);
        Grid.SetColumn(browse, 1);
        row.Children.Add(box); row.Children.Add(browse);
        return row;
    }

    // Shown above the two boxes so a user who has never used whisper.cpp knows which files to pick.
    internal const string TranscriptionHelpText =
        "Dictation uses whisper.cpp, which runs on this computer; nothing is uploaded. You need two files:" + "\n" +
        "\u2022 Engine: whisper-cli.exe, the command-line program in the whisper.cpp download (usually in a Release folder). " +
        "The other programs there, such as whisper-server.exe, bench.exe or quantize.exe, are not the right one." + "\n" +
        "\u2022 Model: a ggml-*.bin file, for example ggml-base.en.bin (English, small and fast) or ggml-small.en.bin (more accurate, slower)." + "\n" +
        "The program is published at github.com/ggml-org/whisper.cpp and the models at huggingface.co/ggerganov/whisper.cpp. " +
        "Dictation stays off until both files are chosen.";
    internal const string EngineFileName = "whisper-cli.exe";

    // The result of the checks plus a plain warning when the chosen program is not named like the Whisper command-line program.
    internal static string TranscriptionStatusText(string engine, string model)
    {
        string message = TranscriptionSetup.Evaluate(engine, model).Message;
        if (engine.Length != 0 && !string.Equals(System.IO.Path.GetFileName(engine), EngineFileName, StringComparison.OrdinalIgnoreCase))
            message += " Note: the engine file is named \"" + System.IO.Path.GetFileName(engine) + "\"; the Whisper command-line program is normally named " + EngineFileName + ".";
        return message;
    }

    private void UpdateTranscriptionStatus()
    {
        string engine = transcriptionEngine.Text.Trim(), model = transcriptionModel.Text.Trim();
        transcriptionStatus.Text = TranscriptionStatusText(engine, model);
        // A new choice has not been tested: the old result no longer applies. The button needs a usable engine and model to run.
        if (!transcriptionTesting && (engine != testedEngine || model != testedModel)) { transcriptionTestResult.Text = ""; testedEngine = null; testedModel = null; }
        transcriptionTest.IsEnabled = TranscriptionSetup.Evaluate(engine, model).Ready;
    }

    private string? testedEngine, testedModel;

    // Runs the engine check on a background thread and shows its plain-sentence result. One test at a time; the result is dropped if the
    // choice changed meanwhile or the page closed.
    internal void StartTranscriptionTest()
    {
        if (disposed || transcriptionTesting) return;
        string engine = transcriptionEngine.Text.Trim(), model = transcriptionModel.Text.Trim();
        if (!TranscriptionSetup.Evaluate(engine, model).Ready) return;
        // The button stays enabled while the test runs (extra clicks are ignored above): disabling a focused control moves the focus away and
        // the page scrolls to the top.
        transcriptionTesting = true;
        transcriptionTestResult.Text = "Testing the engine and model...";
        Func<string, string, EngineCheckResult> check = RunEngineCheck;
        Microsoft.VisualStudio.Shell.ThreadHelper.JoinableTaskFactory.RunAsync(async () =>
        {
            EngineCheckResult result;
            await TaskScheduler.Default;
            try { result = check(engine, model); }
            catch (Exception) { result = new EngineCheckResult(EngineCheckStatus.Failed, "Dictation test failed: the test could not run.", 0, -1); }
            await Microsoft.VisualStudio.Shell.ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            transcriptionTesting = false;
            if (disposed) return;
            if (engine == transcriptionEngine.Text.Trim() && model == transcriptionModel.Text.Trim())
            {
                testedEngine = engine; testedModel = model;
                transcriptionTestResult.Text = result.Message;
            }
            else transcriptionTestResult.Text = "";
            UpdateTranscriptionStatus();
        }).Task.Forget();
    }

    private void BrowseTranscription(bool engine)
    {
        if (disposed) return;
        string? chosen = engine
            ? PickFile("Choose whisper-cli.exe (the Whisper command-line program)", "Whisper command-line program (whisper-cli.exe)|whisper-cli.exe|Other programs (*.exe)|*.exe")
            : PickFile("Choose a Whisper model file (ggml-*.bin, for example ggml-base.en.bin)", "Whisper models (ggml-*.bin)|ggml-*.bin|All files (*.*)|*.*");
        if (string.IsNullOrEmpty(chosen)) return;
        (engine ? transcriptionEngine : transcriptionModel).Text = chosen!;
        SaveTranscription();
    }

    // Saves both chosen files to the Global scope (they belong to the machine, whichever scope is being edited) and refreshes the runtime so the
    // Mic comes on as soon as both are valid. An empty box clears that choice. A text that is not a sane path is refused with a message.
    internal void SaveTranscription()
    {
        if (disposed || loading || transcriptionLoading) return;
        string engineText = transcriptionEngine.Text.Trim(), modelText = transcriptionModel.Text.Trim();
        UpdateTranscriptionStatus();
        foreach (string text in new[] { engineText, modelText })
            if (text.Length != 0 && !VoiceOverrides.IsTranscriptionPath(text))
            { status.Text = "A transcription path must be a plain file path (no quotes or control characters)."; return; }
        try
        {
            VoiceOverrides saved = store.ReadGlobal().Values;
            if ((saved.TranscriptionEngine ?? "") == engineText && (saved.TranscriptionModel ?? "") == modelText) return;
            var patch = new VoiceSettingsPatch(new VoiceOverrides(transcriptionEngine: engineText.Length == 0 ? null : engineText,
                transcriptionModel: modelText.Length == 0 ? null : modelText), new[] { VoiceSetting.TranscriptionEngine, VoiceSetting.TranscriptionModel });
            store.UpdateGlobal(patch);
            settingsChanged();
            status.Text = "Transcription choice saved. " + TranscriptionStatusText(engineText, modelText);
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException || ex is InvalidOperationException)
        { status.Text = "The transcription choice was not saved: " + ex.Message; reportError(ex); }
    }

    private void LoadTranscriptionFromGlobal()
    {
        try
        {
            VoiceOverrides saved = store.PeekGlobal().Values;
            transcriptionLoading = true;
            transcriptionEngine.Text = saved.TranscriptionEngine ?? "";
            transcriptionModel.Text = saved.TranscriptionModel ?? "";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException) { }
        finally { transcriptionLoading = false; }
        UpdateTranscriptionStatus();
    }

    private void SaveRecordingSource()
    {
        if (disposed || loading) return;
        try
        {
            var patch = new VoiceSettingsPatch(new VoiceOverrides(recordingSource: CurrentRecordingSource()), new[] { VoiceSetting.RecordingSource });
            if (SelectedScope == SettingsEditScope.Global) store.UpdateGlobal(patch);
            else if (SelectedScope == SettingsEditScope.Solution)
            {
                if (solutionPath == null) throw new InvalidOperationException("No solution is open; solution settings cannot be saved.");
                store.UpdateSolution(solutionPath, patch);
            }
            else setWindowOverrides(patch.Apply(windowOverrides));
            loadedOverrides = patch.Apply(loadedOverrides);
            settingsChanged();
            status.Text = "Recording source saved to " + scope.Text + ". Applies to the next recording.";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException || ex is InvalidOperationException)
        { status.Text = "Recording source was not saved: " + ex.Message; reportError(ex); }
    }

    private void SaveMicMode()
    {
        if (disposed || loading) return;
        try
        {
            var patch = new VoiceSettingsPatch(new VoiceOverrides(micMode: CurrentMicMode()), new[] { VoiceSetting.MicMode });
            if (SelectedScope == SettingsEditScope.Global) store.UpdateGlobal(patch);
            else if (SelectedScope == SettingsEditScope.Solution)
            {
                if (solutionPath == null) throw new InvalidOperationException("No solution is open; solution settings cannot be saved.");
                store.UpdateSolution(solutionPath, patch);
            }
            else setWindowOverrides(patch.Apply(windowOverrides));
            loadedOverrides = patch.Apply(loadedOverrides);
            settingsChanged();
            status.Text = "Mic recording mode saved to " + scope.Text + ". Applies to the next recording from Mic or the recording key; an active gesture keeps its mode.";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException || ex is InvalidOperationException)
        { status.Text = "Mic recording mode was not saved: " + ex.Message; reportError(ex); }
    }

    private Task SaveAsync() => SaveSettingsAsync(false);

    private async Task SaveSettingsAsync(bool speakerEnableRequested)
    {
        if (pendingFields.Count == 0) return;
        try
        {
            bool wasEnabled = speakerEnableRequested && store.Load(solutionPath, windowOverrides).SpeakerEnabled.Value;
            VoiceOverrides values = CurrentOverrides(out string? inputNotice);
            VoiceSetting[] fields = pendingFields.ToArray();
            VoiceSettingsPatch patch = new VoiceSettingsPatch(values, fields);
            switch (SelectedScope)
            {
                case SettingsEditScope.Global: store.UpdateGlobal(patch); break;
                case SettingsEditScope.Solution:
                    if (solutionPath == null) throw new InvalidOperationException("No solution is open; solution settings cannot be saved.");
                    store.UpdateSolution(solutionPath, patch); break;
                case SettingsEditScope.Window: setWindowOverrides(patch.Apply(windowOverrides)); break;
            }
            loadedOverrides = patch.Apply(loadedOverrides);
            pendingFields.ExceptWith(fields);
            ApplyRuntimePresentationSettings();
            settingsChanged();
            if (speakerEnableRequested && !wasEnabled && store.Load(solutionPath, windowOverrides).SpeakerEnabled.Value)
                SpeakerEnableRequested?.Invoke();
            status.Text = inputNotice ?? "Saved to " + scope.Text + ".";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException || ex is InvalidOperationException)
        { status.Text = "Settings were not saved: " + ex.Message; reportError(ex); }
        await Task.CompletedTask;
    }

    private async Task ResetAsync()
    {
        loading = true;
        try
        {
            if (SelectedScope == SettingsEditScope.Global)
            {
                store.UpdateGlobal(new VoiceSettingsPatch(new VoiceOverrides(), AllFields));
            }
            else if (SelectedScope == SettingsEditScope.Solution)
            {
                if (solutionPath == null) throw new InvalidOperationException("No solution is open; solution settings cannot be cleared.");
                store.UpdateSolution(solutionPath, new VoiceSettingsPatch(new VoiceOverrides(), AllFields));
            }
            else setWindowOverrides(new VoiceOverrides());
            VoiceRuntimeSettings.SetAppearance(new VoiceAppearanceSettings(0, 13));
            ApplyRuntimeAudioSettings(OtherAudioPolicy.Off, 25);
            settingsChanged();
            if (LoadScope()) status.Text = SelectedScope == SettingsEditScope.Global ? "Global defaults restored." : "Override cleared; inherited values are active.";
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is TimeoutException || ex is InvalidOperationException)
        { status.Text = "Reset failed: " + ex.Message; reportError(ex); }
        finally { loading = false; }
        await Task.CompletedTask;
    }

    private async Task PreviewAsync()
    {
        if (disposed || capabilityReport == null) return;
        SpeechWorkerHost? host = null;
        AudioPolicyScope? audio = null;
        CancellationTokenSource? run = null;
        try
        {
            string? selected = ResolvePreviewVoice();
            if (selected == null || !capabilityReport.Voices.Any(v => v.Enabled && v.Name == selected)) throw new InvalidOperationException("No available speech voice is configured.");
            status.Text = "Starting Preview with " + selected + "...";
            CleanupOwned(previewHost, previewAudio);
            previewHost = null; previewAudio = null;
            preview.IsEnabled = false;
            host = await SpeechWorkerHost.LaunchAsync(workerPath, Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_SPEECH_SILENT") == "1", TimeSpan.FromSeconds(15), lifetime.Token).ConfigureAwait(true);
            if (disposed) return;
            previewHost = host;
            audio = AudioPolicyScope.Begin(new AudioPolicySettings(
                audioPolicy.SelectedIndex == 1 ? OtherAudioPolicy.Duck : audioPolicy.SelectedIndex == 2 ? OtherAudioPolicy.Suppress : OtherAudioPolicy.Off,
                (int)duckPercent.Value), host.WorkerProcessId);
            previewAudio = audio;
            run = new CancellationTokenSource(); previewRun = run;
            stop.IsEnabled = true;
            status.Text = "Speaking Preview with " + selected + "...";
            await SpeechPreview.SpeakAsync(host, "This is a preview of the selected Copilot voice settings.", new SpeechOptionsSnapshot(selected, (int)rate.Value, (int)volume.Value), TimeSpan.FromSeconds(60), run.Token).ConfigureAwait(true);
            status.Text = "Preview completed.";
        }
        catch (OperationCanceledException) when ((run != null && run.IsCancellationRequested) || disposed)
        { /* Stop or closing ended the preview deliberately; Stop already reported its status. */ }
        catch (Exception ex) when (ex is IOException || ex is InvalidOperationException || ex is TimeoutException || ex is UnauthorizedAccessException || ex is OperationCanceledException || ex is Win32Exception || ex is AggregateException)
        { status.Text = "Preview failed: " + ex.Message; reportError(ex); }
        finally
        {
            stop.IsEnabled = false; preview.IsEnabled = capabilityReport != null && capabilityReport.Voices.Any(v => v.Enabled);
            if (ReferenceEquals(previewHost, host)) previewHost = null;
            if (ReferenceEquals(previewAudio, audio)) previewAudio = null;
            if (ReferenceEquals(previewRun, run)) previewRun = null;
            CleanupOwned(host, audio, run);
        }
    }

    private string? ResolvePreviewVoice()
    {
        if (voice.SelectedItem is SpeechVoiceCapability selected) return selected.Name;
        EffectiveVoiceSettings effective = store.Load(solutionPath, windowOverrides);
        if (!string.IsNullOrWhiteSpace(effective.VoiceName.Value)) return effective.VoiceName.Value;
        return capabilityReport?.DefaultVoice?.Enabled == true ? capabilityReport.DefaultVoice.Name : null;
    }

    private async Task StopPreviewAsync()
    {
        previewRun?.Cancel();
        SpeechWorkerHost? host = previewHost; previewHost = null;
        AudioPolicyScope? audio = previewAudio; previewAudio = null;
        try { host?.Cancel(); }
        finally { CleanupOwned(host, audio); }
        stop.IsEnabled = false; preview.IsEnabled = capabilityReport != null && capabilityReport.Voices.Any(v => v.Enabled); status.Text = "Preview stopped."; await Task.CompletedTask;
    }

    private Task StopPreviewForCaptureAsync()
    {
#pragma warning disable VSTHRD109 // The capture stop registry invokes this UI callback on the owning dispatcher.
        Dispatcher.VerifyAccess();
#pragma warning restore VSTHRD109
        if (previewRun == null && previewHost == null && previewAudio == null) return Task.CompletedTask;
        previewRun?.Cancel();
        SpeechWorkerHost? host = previewHost; previewHost = null;
        AudioPolicyScope? audio = previewAudio; previewAudio = null;
        CleanupOwned(host, audio);
        stop.IsEnabled = false;
        status.Text = "Preview stopped for voice capture.";
        return Task.CompletedTask;
    }

    private void UpdateAudioVisibility() => duckPercent.IsEnabled = audioPolicy.SelectedIndex == 1;

    private void UpdateMeetingVisibility() => meetingDuckPercent.IsEnabled = meetingAudio.SelectedIndex == 1;

    private void ApplyRuntimePresentationSettings()
    {
        EffectiveVoiceSettings effective = store.Load(solutionPath, windowOverrides);
        VoiceRuntimeSettings.SetAppearance(new VoiceAppearanceSettings(effective.Theme.Value, effective.FontSize.Value));
        ApplyRuntimeAudioSettings((OtherAudioPolicy)effective.AudioPolicy.Value, effective.DuckPercent.Value);
        VoiceRuntimeSettings.SetMeetingAudio(new MeetingAudioSettings((MeetingAudioMode)effective.MeetingAudio.Value, effective.MeetingDuckPercent.Value));
    }

    private static void ApplyRuntimeAudioSettings(OtherAudioPolicy policy, int percent) =>
        VoiceRuntimeSettings.SetAudio(new AudioPolicySettings(policy, percent));

    private void Observe(Task task) => _ = task.ContinueWith(t => { if (t.IsFaulted && t.Exception != null) reportError(t.Exception.InnerException ?? t.Exception); }, TaskScheduler.FromCurrentSynchronizationContext());
}

