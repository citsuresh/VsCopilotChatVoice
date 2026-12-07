using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;
using Microsoft.VisualStudio.PlatformUI;
using ReadAlongTrial;
using VsCopilotChatVoice.History;
using VsCopilotChatVoice.Monitor;
using VsCopilotChatVoice.Speech;

// The owning WPF dispatcher, not a captured SynchronizationContext, governs every model/view continuation.
#pragma warning disable VSTHRD001, VSTHRD003, VSTHRD010, VSTHRD109, VSSDK007

namespace VsCopilotChatVoice.VisualStudio;

// A single prepared paired reply. No chat, metadata, synthesis, automatic opening or playback ownership here.
internal sealed class NativeReaderView : UserControl, IDisposable
{
    private readonly string preferencePath;
    private readonly Action hide;
    private readonly Action<Task> observe;
    private readonly ReaderPlaybackController controller;
    private readonly FlowDocument detailedDocument;
    private readonly List<Segment> detailed;
    private readonly ReaderTextBox reader = new ReaderTextBox
    {
        IsReadOnly = true, IsReadOnlyCaretVisible = false, BorderThickness = new Thickness(0),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        FontFamily = new FontFamily("Segoe UI"), FontSize = 13, Padding = new Thickness(8)
    };
    private readonly Button play = new Button();
    private readonly Button stop = new Button();
    private readonly Button follow = new Button();
    private readonly TextBlock status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 4, 8, 4) };
    private readonly TextBlock sectionProgress = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 0, 8, 4) };
    private readonly TextBlock extensionVersion = new TextBlock { Text = ExtensionVersion.DisplayName, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 0, 8, 4) };
    private readonly TextBlock preferenceNotice = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 0, 8, 6) };
    private readonly TextBlock frameNotice = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(8, 0, 8, 6) };
    private readonly List<Control> controls = new List<Control>();
    // Voice, speed and volume controls (only when the package published ReaderVoiceBridge.Apply). Changes are applied from the next sentence.
    private Expander? voiceStrip;
    private readonly ComboBox voiceBox = new ComboBox { MinWidth = 120 };
    private readonly Slider rateSlider = new Slider { Minimum = -10, Maximum = 10, TickFrequency = 1, SmallChange = 1, LargeChange = 2, IsSnapToTickEnabled = true, MinWidth = 90 };
    private readonly Slider volumeSlider = new Slider { Minimum = 0, Maximum = 100, TickFrequency = 5, SmallChange = 5, LargeChange = 10, IsSnapToTickEnabled = true, MinWidth = 90 };
    private readonly TextBlock rateValue = new TextBlock { MinWidth = 78, TextAlignment = TextAlignment.Right, Margin = new Thickness(8, 0, 0, 0) };
    private readonly TextBlock volumeValue = new TextBlock { MinWidth = 78, TextAlignment = TextAlignment.Right, Margin = new Thickness(8, 0, 0, 0) };
    private readonly List<TextBlock> voiceTexts = new List<TextBlock>();
    private readonly System.Windows.Threading.DispatcherTimer voiceTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
    private bool voiceSyncing;
    private string? pendingVoice;
    private int? pendingRate, pendingVolume;
    private readonly object forcedTextKey = new object();
    private Run? highlighted;
    private bool following = true;
    private bool frameAvailable;
    private bool disposed;
    private bool highContrast;
    private bool forcedTheme;
    private long selectionRequest;
    private string? unexpectedError;

    internal NativeReaderView(IReaderSpeechBackend backend, string preferencePath, string detailedFixture,
        string? conciseFixture, Action hide, Action<Task> observe)
        : this(backend, preferencePath, detailedFixture, conciseFixture, hide, observe, false)
    {
    }

    private NativeReaderView(IReaderSpeechBackend backend, string preferencePath, string detailedFixture,
        string? conciseFixture, Action hide, Action<Task> observe, bool delivered)
        : this(backend, preferencePath, detailedFixture, conciseFixture, hide, observe, delivered, false) { }

    private NativeReaderView(IReaderSpeechBackend backend, string preferencePath, string detailedFixture,
        string? conciseFixture, Action hide, Action<Task> observe, bool delivered, bool plainText)
    {
        Dispatcher.VerifyAccess();
        this.preferencePath = preferencePath ?? throw new ArgumentNullException(nameof(preferencePath));
        this.hide = hide ?? throw new ArgumentNullException(nameof(hide));
        this.observe = observe ?? throw new ArgumentNullException(nameof(observe));
        detailedDocument = NewDocument();
        detailed = Load(detailedDocument, detailedFixture, plainText);
        // There is only one version of a reply to read; a second (Concise) version is not offered or used any more.
        controller = new ReaderPlaybackController(Dispatcher, backend, Guid.NewGuid(), detailed, null, false);
        controller.Changed += OnChanged;
        controller.BackgroundWork += ObserveBackground;

        AutomationProperties.SetAutomationId(this, "NativeVoiceReader");
        AutomationProperties.SetName(this, plainText ? "Manually copied reply voice reader" : delivered ? "Explicitly delivered native voice reader reply" : "Prepared single-reply native voice reader preview");
        Identify(reader, "NativeReaderDocument", delivered ? "Delivered reply text; select a word to seek" : "Prepared reply text; select a word to seek");
        IdentifyText(status, "NativeReaderStatus");
        IdentifyText(sectionProgress, "NativeReaderSectionProgress", AutomationLiveSetting.Off);
        IdentifyText(extensionVersion, "NativeReaderExtensionVersion", AutomationLiveSetting.Off);
        IdentifyText(preferenceNotice, "NativeReaderPreferenceNotice");
        IdentifyText(frameNotice, "NativeReaderFrameNotice");
        // POC arrangement: header (title left, Follow right), version strip top-left, paragraph rail beside the
        // text, sentence transport centered at the bottom with Stop at the right, then status and notices.
        var heading = new TextBlock { Text = plainText ? "Manually copied text - completion and source are not verified" : delivered ? "Explicitly delivered reply — automatic capture is not connected" : "Waiting for a reply", TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold };
        var header = new DockPanel { Margin = new Thickness(8, 6, 8, 4), LastChildFill = true };
        AddButton(header, follow, "Following speech", "NativeReaderFollow", "\uE73E", () => { SetFollowing(!following); return Task.CompletedTask; });
        follow.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(follow, Dock.Right);
        var close = new Button();
        AddButton(header, close, "Close", "NativeReaderClose", "\uE8BB", () => HideAsync(true));
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Remove(follow); header.Children.Add(follow);
        var settingsButton = new Button();
        AddButton(header, settingsButton, "Settings", "NativeReaderSettings", "\uE713", () => { OpenSettings?.Invoke(); return Task.CompletedTask; });
        DockPanel.SetDock(settingsButton, Dock.Right);
        // Right-docked children consume space from the right: visual order is Settings, Follow, Close.
        KeyboardNavigation.SetTabIndex(settingsButton, 0);
        KeyboardNavigation.SetTabIndex(follow, 1);
        KeyboardNavigation.SetTabIndex(close, 2);
        header.Children.Add(heading);
        var transport = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAutomationId(transport, "NativeReaderSentenceTransport");
        var previousSentence = new Button();
        AddButton(transport, previousSentence, "Previous sentence", "NativeReaderPreviousSentence", "\uE76B", () => NavigateAsync(-1, false));
        previousSentence.Margin = new Thickness(0, 0, 10, 0);
        AddButton(transport, play, "Play", "NativeReaderPlay", "\uE768", TogglePlaybackAsync);
        play.Width = 42; play.Height = 42; play.BorderThickness = new Thickness(1);
        var nextSentence = new Button();
        AddButton(transport, nextSentence, "Next sentence", "NativeReaderNextSentence", "\uE76C", () => NavigateAsync(1, false));
        nextSentence.Margin = new Thickness(10, 0, 0, 0);
        var controlRow = new Grid { Margin = new Thickness(8, 6, 8, 4) };
        controlRow.ColumnDefinitions.Add(new ColumnDefinition());
        controlRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        controlRow.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(transport, 1); controlRow.Children.Add(transport);
        AddButton(controlRow, stop, "Stop", "NativeReaderStop", "\uE71A", StopFromUserAsync);
        stop.HorizontalAlignment = HorizontalAlignment.Right; stop.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(stop, 2);
        var bottom = new StackPanel();
        foreach (UIElement item in new UIElement[] { controlRow, status, sectionProgress, preferenceNotice }) bottom.Children.Add(item);
        var paragraphRail = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
        AutomationProperties.SetAutomationId(paragraphRail, "NativeReaderParagraphNavigation");
        var previousParagraph = new Button();
        AddButton(paragraphRail, previousParagraph, "Previous paragraph", "NativeReaderPreviousParagraph", "\uE70E", () => NavigateAsync(-1, true));
        previousParagraph.Margin = new Thickness(1, 0, 1, 8);
        AddButton(paragraphRail, new Button(), "Next paragraph", "NativeReaderNextParagraph", "\uE70D", () => NavigateAsync(1, true));
        var layout = new DockPanel();
        DockPanel.SetDock(header, Dock.Top); layout.Children.Add(header);
        DockPanel.SetDock(extensionVersion, Dock.Top); layout.Children.Add(extensionVersion);
        if (ReaderVoiceBridge.Apply != null)
        {
            voiceStrip = BuildVoiceStrip();
            DockPanel.SetDock(voiceStrip, Dock.Top); layout.Children.Add(voiceStrip);
            SyncVoiceControls();
        }
        DockPanel.SetDock(frameNotice, Dock.Top); layout.Children.Add(frameNotice);
        DockPanel.SetDock(bottom, Dock.Bottom); layout.Children.Add(bottom);
        DockPanel.SetDock(paragraphRail, Dock.Right); layout.Children.Add(paragraphRail);
        layout.Children.Add(reader);
        Content = layout;
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Continue);
        reader.AddHandler(Mouse.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnWheel), true);
        reader.AddHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(OnReaderMouseDown), true);
        reader.AddHandler(ScrollBar.ScrollEvent, new ScrollEventHandler(OnScroll), true);
        PreviewKeyDown += OnKeyDown;
        SystemParameters.StaticPropertyChanged += OnSystemChanged;
        VoiceRuntimeSettings.Changed += OnRuntimeSettingsChanged;
        VSColorTheme.ThemeChanged += OnVsThemeChanged;
        ApplyTheme(SystemParameters.HighContrast);
        Loaded += OnLoaded;
        Refresh();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (disposed) return;
        ApplyTheme(SystemParameters.HighContrast);
        ApplyResolvedDocumentColors();
        Refresh();
    }

    private void ApplyResolvedDocumentColors()
    {
        Brush? foreground = reader.Foreground as Brush;
        Brush? background = reader.Background as Brush;
        if (foreground == null || background == null) return;
        foreach (FlowDocument document in new[] { detailedDocument })
        {
            document.Foreground = foreground;
            document.Background = background;
            foreach (Paragraph paragraph in document.Blocks)
                foreach (Inline inline in paragraph.Inlines)
                    if (inline != highlighted) inline.Foreground = foreground;
        }
    }

    // Set by the hosting tool window; the reader itself owns no settings UI, it only asks the host to open it.
    internal Action? OpenSettings { get; set; }
    internal Func<Task>? PolicyTogglePlayback { get; set; }
    internal Action? PlaybackStopped { get; set; }
    internal bool CanPlay { get { Dispatcher.VerifyAccess(); return !disposed && frameAvailable; } }
    internal static NativeReaderView CreateDelivered(IReaderSpeechBackend backend, string preferencePath,
        CapturedReply reply, Action hide, Action<Task> observe)
    {
        string Json(IReadOnlyList<CapturedReplyBlock> blocks)
        {
            var values = new List<ReplyBlock>();
            foreach (CapturedReplyBlock block in blocks)
                values.Add(new ReplyBlock { Id = block.Id, Kind = block.Kind, Text = block.Text, Number = block.Number });
            using var stream = new MemoryStream();
            new DataContractJsonSerializer(typeof(List<ReplyBlock>)).WriteObject(stream, values);
            return Encoding.UTF8.GetString(stream.ToArray());
        }
        var view = new NativeReaderView(backend, preferencePath, Json(reply.Detailed),
            null, hide, observe, true, reply.Metadata == CopiedReply.SourceMetadata);
        foreach (Segment segment in view.detailed) view.AddReceipt(segment, reply.ReceivedAtUtc);
        view.ApplyResolvedDocumentColors();
        return view;
    }

    private void AddReceipt(Segment segment, DateTimeOffset receivedAtUtc)
    {
        string text = "Received: " + receivedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture);
        var receipt = new Paragraph(new Run(text))
        {
            FontSize = 11, FontWeight = FontWeights.Normal, FontStyle = FontStyles.Italic,
            Margin = new Thickness(segment.Paragraph.Margin.Left, 4, 0, 2),
            ToolTip = "Local time when this section was accepted; receipt does not confirm speech playback."
        };
        AutomationProperties.SetAutomationId(receipt, "NativeReaderSectionReceivedAt-" + segment.Id);
        AutomationProperties.SetName(receipt, text);
        AutomationProperties.SetLiveSetting(receipt, AutomationLiveSetting.Off);
        // A separate paragraph is not a Segment: it adds no speech, word offsets or seek target.
        detailedDocument.Blocks.InsertBefore(segment.Paragraph, receipt);
    }
    internal ReaderPlaybackController Controller { get { Dispatcher.VerifyAccess(); return controller; } }
    internal bool Following { get { Dispatcher.VerifyAccess(); return following; } }
    internal bool IsDisposed { get { Dispatcher.VerifyAccess(); return disposed; } }
    private List<Segment> Segments => detailed;

    // Streaming: a reply handed over before it was finished. Blocks appended later are added to the document and read in turn.
    private bool streamBegun;
    private int streamApplied;
    internal bool StreamBegun { get { Dispatcher.VerifyAccess(); return streamBegun; } }
    internal int StreamApplied { get { Dispatcher.VerifyAccess(); return streamApplied; } }

    internal void BeginStream()
    {
        Dispatcher.VerifyAccess();
        if (disposed || streamBegun) return;
        streamBegun = true;
        controller.BeginStream();
    }

    internal void AppendBlocks(IReadOnlyList<ReceivedReplyBlock> blocks)
    {
        Dispatcher.VerifyAccess();
        if (disposed || !streamBegun || blocks == null || blocks.Count == 0) return;
        var added = new List<Segment>();
        foreach (ReceivedReplyBlock received in blocks)
        {
            ReplyBlock block = received.Block;
            Segment segment = DocumentBuilder.Add(detailedDocument, block.Id, block.Kind, block.Text, block.Number);
            AddReceipt(segment, received.ReceivedAtUtc);
            added.Add(segment);
        }
        detailed.AddRange(added);
        streamApplied += blocks.Count;
        controller.AppendSegments(added);
        ApplyResolvedDocumentColors();
        Refresh();
    }

    internal void EndStream()
    {
        Dispatcher.VerifyAccess();
        if (disposed || !streamBegun) return;
        controller.EndStream();
    }

    private static FlowDocument NewDocument() => new FlowDocument
    { PagePadding = new Thickness(4), FontFamily = new FontFamily("Segoe UI"), FontSize = 13, ColumnWidth = double.PositiveInfinity };
    private static List<Segment> Load(FlowDocument document, string fixture, bool plainText = false)
    {
        using (var input = new MemoryStream(Encoding.UTF8.GetBytes(fixture)))
            return plainText ? DocumentBuilder.LoadPlainReply(document, input) : DocumentBuilder.LoadReply(document, input);
    }
    private static bool PreferenceFailure(Exception ex) => ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException;
    private static void Identify(DependencyObject element, string id, string name)
    { AutomationProperties.SetAutomationId(element, id); AutomationProperties.SetName(element, name); }

    private static void IdentifyText(TextBlock element, string id, AutomationLiveSetting live = AutomationLiveSetting.Polite)
    {
        AutomationProperties.SetAutomationId(element, id);
        element.SetBinding(AutomationProperties.NameProperty, new Binding(nameof(TextBlock.Text)) { Source = element, Mode = BindingMode.OneWay });
        AutomationProperties.SetLiveSetting(element, live);
    }

    private sealed class ReaderTextBox : RichTextBox
    {
        protected override AutomationPeer OnCreateAutomationPeer() => new ReaderTextPeer(this);
        internal void RefreshDocumentAutomation()
        {
            if (UIElementAutomationPeer.FromElement(this) is ReaderTextPeer peer) peer.DocumentChanged();
        }
    }

    private sealed class ReaderTextPeer : RichTextBoxAutomationPeer, ITextProvider
    {
        private readonly FlowDocument initialDocument;
        private readonly Dictionary<FlowDocument, ITextProvider> providers = new Dictionary<FlowDocument, ITextProvider>();
        // WPF recreates a document's TextSelection each time it is attached, and the native adaptor subscribes to the
        // selection only when it is built. Every document change therefore starts a new generation of providers so a
        // revisited document never reuses an adaptor bound to a retired selection.
        private int generation;
        internal ReaderTextPeer(RichTextBox owner) : base(owner) { initialDocument = owner.Document; }
        public override object GetPattern(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.Text ? this : base.GetPattern(patternInterface);

        // WPF binds its native text provider to one TextContainer. Keep a stable facade over the two variant providers.
        private ITextProvider CurrentProvider
        {
            get
            {
                var owner = (RichTextBox)Owner;
                FlowDocument document = owner.Document;
                if (!providers.TryGetValue(document, out ITextProvider provider))
                {
                    object native = generation == 0 && ReferenceEquals(document, initialDocument) ? base.GetPattern(PatternInterface.Text) :
                        new RichTextBoxAutomationPeer(owner) { EventsSource = this }.GetPattern(PatternInterface.Text);
                    provider = native as ITextProvider ?? throw new InvalidOperationException("Reader text automation is unavailable.");
                    providers.Add(document, provider);
                }
                return provider;
            }
        }
        ITextRangeProvider ITextProvider.DocumentRange => CurrentProvider.DocumentRange;
        SupportedTextSelection ITextProvider.SupportedTextSelection => CurrentProvider.SupportedTextSelection;
        ITextRangeProvider[] ITextProvider.GetSelection() => CurrentProvider.GetSelection();
        ITextRangeProvider[] ITextProvider.GetVisibleRanges() => CurrentProvider.GetVisibleRanges();
        ITextRangeProvider ITextProvider.RangeFromChild(IRawElementProviderSimple childElement) => CurrentProvider.RangeFromChild(childElement);
        ITextRangeProvider ITextProvider.RangeFromPoint(Point screenLocation) => CurrentProvider.RangeFromPoint(screenLocation);
        internal void DocumentChanged()
        {
            generation++;
            providers.Clear();
            InvalidatePeer();
            if (ListenerExists(AutomationEvents.TextPatternOnTextChanged))
                RaiseAutomationEvent(AutomationEvents.TextPatternOnTextChanged);
        }
    }

    private void AddButton(Panel panel, Button button, string label, string id, string glyph, Func<Task> action)
    {
        Label(button, label, glyph);
        Identify(button, id, label);
        button.Width = 32;
        button.Height = 32;
        button.MinWidth = 0;
        button.MinHeight = 0;
        button.Background = Brushes.Transparent;
        button.BorderThickness = new Thickness(0);
        button.Margin = new Thickness(1, 0, 1, 0);
        button.Padding = new Thickness(3);
        button.ToolTip = label;
        ToolTipService.SetShowOnDisabled(button, true);
        button.Click += (s, e) => { if (!disposed) Observe(action); };
        controls.Add(button); panel.Children.Add(button);
    }
    private long RegisterSelection() { Dispatcher.VerifyAccess(); return checked(++selectionRequest); }
    private static void Label(Button button, string value, string? glyph = null)
    {
        glyph ??= value == "Play" ? "\uE768" : value == "Pause" ? "\uE769" : value == "Resume" ? "\uE768" : value == "Stop" ? "\uE71A" : value == "Previous sentence" ? "\uE76B" : value == "Next sentence" ? "\uE76C" : value == "Previous paragraph" ? "\uE70E" : value == "Next paragraph" ? "\uE70D" : value == "Following speech" ? "\uE73E" : value == "Follow speech" ? "\uE72A" : "";
        TextBlock content = ControlText(glyph);
        content.FontFamily = new FontFamily("Segoe MDL2 Assets");
        content.FontSize = 14;
        button.Content = content;
        button.ToolTip = value;
        AutomationProperties.SetName(button, value);
    }

    private static TextBlock ControlText(string value)
    {
        var text = new TextBlock
        {
            Text = value,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        text.SetBinding(TextElement.ForegroundProperty, new Binding(nameof(Control.Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
        });
        return text;
    }

    private void Observe(Func<Task> action) => observe(PresentFailuresAsync(action));
    private void ObserveBackground(Task task) => Observe(() => task);
    private async Task PresentFailuresAsync(Func<Task> action)
    {
        Task? work = null;
        try { work = action(); await work.ConfigureAwait(false); }
        catch (OperationCanceledException) when (work != null && work.IsCanceled)
        { /* Aborted dispatcher drains are expected when the owning prompt is retired. */ }
        catch (Exception ex)
        {
            if (!Dispatcher.HasShutdownStarted)
                await Dispatcher.InvokeAsync(() =>
                {
                    if (disposed) return;
                    unexpectedError = "Reader operation failed: " + ex.GetType().Name + ". See the activity log.";
                    Refresh();
                }).Task.ConfigureAwait(false);
            throw; // FileAndForget (or the injected reporter) must observe unexpected failures, not success-shaped tasks.
        }
    }

    internal Task TogglePlaybackAsync()
    {
        Dispatcher.VerifyAccess();
        if (disposed || !frameAvailable)
        {
            ReaderSpeechBackend.Log?.Invoke("view play/pause ignored: disposed=" + disposed + " frameAvailable=" + frameAvailable);
            return Task.CompletedTask;
        }
        unexpectedError = null;
        ReaderSpeechBackend.Log?.Invoke("view play/pause clicked: reader=" + controller.Phase + " policy=" + (PolicyTogglePlayback != null));
        if (PolicyTogglePlayback != null) return PolicyTogglePlayback();
        return controller.Phase == ReaderPlaybackPhase.Speaking ? controller.PauseAsync() : controller.PlayAsync();
    }
    internal Task StopAsync()
    { Dispatcher.VerifyAccess(); return disposed ? Task.CompletedTask : controller.StopAsync(); }
    internal Task RetirePlaybackAsync()
    { Dispatcher.VerifyAccess(); return controller.RetirePlaybackAsync(); }
    private Task StopFromUserAsync()
    {
        ReaderSpeechBackend.Log?.Invoke("view stop clicked: reader=" + controller.Phase + " policy=" + (PlaybackStopped != null));
        Task task = StopAsync();
        PlaybackStopped?.Invoke();
        return task;
    }
    internal Task NavigateAsync(int direction, bool paragraph)
    {
        Dispatcher.VerifyAccess();
        if (disposed) return Task.CompletedTask;
        long navigatingAt = controller.Operation;
        long navigatingVersion = controller.Version;
        SetFollowing(true);
        if (disposed || controller.Operation != navigatingAt || controller.Version != navigatingVersion) return Task.CompletedTask;
        return controller.NavigateAsync(direction, paragraph);
    }
    internal Task SeekAsync(ReadingPosition target)
    {
        Dispatcher.VerifyAccess();
        if (disposed) return Task.CompletedTask;
        Task task = controller.SeekAsync(target);
        SetFollowing(true);
        return task;
    }
    internal Task SeekPointerAsync(TextPointer pointer)
    {
        Dispatcher.VerifyAccess();
        if (disposed) return Task.CompletedTask;
        ReadingPosition? target = ReadingNavigation.FromTextPointer(Segments, pointer);
        return target.HasValue ? SeekAsync(target.Value) : Task.CompletedTask;
    }
    internal Task HideAsync(bool hideFrame)
    {
        Dispatcher.VerifyAccess();
        if (disposed) return Task.CompletedTask;
        long hidingAt = controller.Operation + 1;
        Task task = controller.HideAsync();
        if (hideFrame && !disposed && controller.Operation == hidingAt) hide();
        PlaybackStopped?.Invoke();
        return task;
    }
    internal void FrameClosed() { Dispatcher.VerifyAccess(); if (!disposed) { if (!ReaderWindowState.NotifyFrameClosed()) Observe(() => HideAsync(false)); } }
    internal void SetFrameAvailable(bool available, string? reason = null)
    {
        Dispatcher.VerifyAccess();
        if (disposed) return;
        frameAvailable = available;
        frameNotice.Text = available ? "" : "Native frame close notification unavailable; playback disabled. " + reason;
        if (!available) Observe(StopAsync);
        Refresh();
    }
    internal void SetFollowing(bool value)
    {
        Dispatcher.VerifyAccess();
        if (disposed) return;
        following = value;
        Label(follow, following ? "Following speech" : "Follow speech");
        Refresh();
    }
    // Keeps the word being read in view. Run.BringIntoView does not reliably scroll inside a paragraph taller than the viewport (a long
    // paragraph kept highlighting words below the visible area), so the word's own rectangle is measured and the text scrolled to it,
    // leaving it a little below the top. Scrolling by code does not suspend Follow (only the wheel and scroll bar do).
    private void Follow()
    {
        if (!following || highlighted == null) return;
        try
        {
            Rect word = highlighted.ContentStart.GetCharacterRect(LogicalDirection.Forward);
            double view = reader.ViewportHeight;
            if (word.IsEmpty || double.IsNaN(word.Top) || view <= 0) { highlighted.BringIntoView(); return; }
            double margin = Math.Min(48, view / 4);
            if (word.Top >= margin * 0.5 && word.Bottom <= view - margin * 0.5) return;
            reader.ScrollToVerticalOffset(Math.Max(0, reader.VerticalOffset + word.Top - margin));
        }
        catch (InvalidOperationException) { highlighted.BringIntoView(); }
    }
    private void OnChanged(ReaderPlaybackController owner) { Dispatcher.VerifyAccess(); if (!disposed) Refresh(); }
    private void Refresh()
    {
        Dispatcher.VerifyAccess();
        FlowDocument document = detailedDocument;
        if (reader.Document != document)
        {
            reader.Document = document;
            reader.RefreshDocumentAutomation();
        }
        ReaderPlaybackPhase phase = controller.Phase;
        foreach (Control control in controls) control.IsEnabled = !disposed;
        play.IsEnabled = !disposed && frameAvailable && phase != ReaderPlaybackPhase.Starting &&
            phase != ReaderPlaybackPhase.Pausing && phase != ReaderPlaybackPhase.Resuming;
        stop.IsEnabled = !disposed && phase != ReaderPlaybackPhase.Stopped;
        Label(play, phase == ReaderPlaybackPhase.Speaking || phase == ReaderPlaybackPhase.Pausing ? "Pause" :
            phase == ReaderPlaybackPhase.Paused || phase == ReaderPlaybackPhase.Resuming ? "Resume" : "Play");
        ApplyControlContentTheme();
        // An accent border marks Follow as on, like the POC's tinted check; fills render as light plates in dark themes.
        if (following)
        {
            follow.SetResourceReference(Control.BorderBrushProperty, EnvironmentColors.MainWindowActiveDefaultBorderBrushKey);
            follow.BorderThickness = new Thickness(1);
        }
        else
        {
            follow.SetResourceReference(Control.BorderBrushProperty, EnvironmentColors.ToolWindowBorderBrushKey);
            follow.BorderThickness = new Thickness(0);
        }
        ReadingPosition position = controller.Position;
        sectionProgress.Text = "Section " + (position.Segment + 1) + " of " + Segments.Count + ".";
        status.Text = unexpectedError ?? controller.Error ?? (phase + ". " +
            (following ? "Following speech." : "Follow suspended.") +
            (phase == ReaderPlaybackPhase.Paused ? " Press Resume to continue." : ""));
        status.SetResourceReference(TextBlock.ForegroundProperty, unexpectedError != null || controller.Error != null ?
            ErrorKey : TextKey);
        preferenceNotice.Visibility = preferenceNotice.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        frameNotice.Visibility = frameNotice.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        Run? selected = controller.SelectedWord?.Display;
        if (selected != highlighted)
        {
            if (highlighted != null)
            { highlighted.ClearValue(TextElement.BackgroundProperty); highlighted.SetResourceReference(TextElement.ForegroundProperty, TextKey); }
            highlighted = selected;
            if (highlighted != null)
            { highlighted.SetResourceReference(TextElement.BackgroundProperty, HighlightKey); highlighted.SetResourceReference(TextElement.ForegroundProperty, HighlightTextKey); }
        }
        Follow();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e) { SetFollowing(false); Refresh(); }
    private void OnScroll(object sender, ScrollEventArgs e) { SetFollowing(false); Refresh(); }
    private static DependencyObject? GetParent(DependencyObject node) => node is Visual || node is Visual3D ?
        VisualTreeHelper.GetParent(node) ?? LogicalTreeHelper.GetParent(node) :
        node is FrameworkContentElement content ? content.Parent : LogicalTreeHelper.GetParent(node);
    private void OnReaderMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (disposed || e.ChangedButton != MouseButton.Left) return;
        DependencyObject? node = e.OriginalSource as DependencyObject;
        while (node != null && node != reader)
        {
            if (node is ScrollBar) { SetFollowing(false); Refresh(); return; }
            node = GetParent(node);
        }
        if (e.Handled) return;
        TextPointer pointer = reader.GetPositionFromPoint(e.GetPosition(reader), false);
        if (pointer == null || !ReadingNavigation.FromTextPointer(Segments, pointer).HasValue) return;
        e.Handled = true;
        Observe(() => SeekPointerAsync(pointer));
    }
    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (TryHandleKey(e.Key, Keyboard.FocusedElement as DependencyObject, e.Handled, e.IsRepeat, Keyboard.Modifiers)) e.Handled = true;
    }
    internal bool TryHandleKey(Key key, DependencyObject? focused, bool handled, bool repeat, ModifierKeys modifiers)
    {
        Dispatcher.VerifyAccess();
        if (disposed || handled || repeat || modifiers != ModifierKeys.None || focused == null) return false;
        DependencyObject? node = focused;
        bool ownedButton = false;
        while (node != null && node != this)
        {
            if (node is ComboBox || node is ScrollBar || node is Slider ||
                node is TextBoxBase && node != reader) return false;
            if (node is ButtonBase button)
            {
                if (key != Key.Escape || !controls.Contains(button)) return false;
                ownedButton = true;
            }
            node = GetParent(node);
        }
        if (node != this || (focused != this && focused != reader && !reader.IsAncestorOf(focused) &&
            !(key == Key.Escape && ownedButton))) return false;
        switch (key)
        {
            case Key.Space: Observe(TogglePlaybackAsync); break;
            case Key.Left: Observe(() => NavigateAsync(-1, false)); break;
            case Key.Right: Observe(() => NavigateAsync(1, false)); break;
            case Key.Up: Observe(() => NavigateAsync(-1, true)); break;
            case Key.Down: Observe(() => NavigateAsync(1, true)); break;
            case Key.Home: Observe(() => SeekAsync(new ReadingPosition(0, Segments[0].Words[0].Start))); break;
            case Key.End:
                List<Segment> values = Segments;
                Observe(() => SeekAsync(new ReadingPosition(values.Count - 1, values[values.Count - 1].Words[values[values.Count - 1].Words.Count - 1].Start)));
                break;
            case Key.Escape: Observe(() => HideAsync(true)); break;
            default: return false;
        }
        return true;
    }

    private object TextKey => highContrast ? SystemColors.WindowTextBrushKey : forcedTheme ? forcedTextKey : EnvironmentColors.ToolWindowTextBrushKey;
    private object BackgroundKey => highContrast ? SystemColors.WindowBrushKey : EnvironmentColors.ToolWindowBackgroundBrushKey;
    private object HighlightKey => highContrast ? SystemColors.HighlightBrushKey : EnvironmentColors.MainWindowActiveDefaultBorderBrushKey;
    private object HighlightTextKey => highContrast ? SystemColors.HighlightTextBrushKey : EnvironmentColors.SystemHighlightTextBrushKey;
    private object ErrorKey => TextKey;
    private void OnSystemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SystemParameters.HighContrast)) return;
        ObserveBackground(Dispatcher.InvokeAsync(() => { if (!disposed) { ApplyTheme(SystemParameters.HighContrast); ApplyResolvedDocumentColors(); Refresh(); } }).Task);
    }

    private void OnVsThemeChanged(ThemeChangedEventArgs e)
    {
        if (disposed) return;
        // Run after VS has finished swapping its theme brushes so resolved values are the new theme's.
        ObserveBackground(Dispatcher.InvokeAsync(() => { if (!disposed) { ApplyTheme(SystemParameters.HighContrast); ApplyResolvedDocumentColors(); Refresh(); } },
            System.Windows.Threading.DispatcherPriority.Background).Task);
    }

    private void OnRuntimeSettingsChanged(object? sender, EventArgs e)
    {
        ObserveBackground(Dispatcher.InvokeAsync(() => { if (!disposed) { ApplyTheme(SystemParameters.HighContrast); ApplyResolvedDocumentColors(); SyncVoiceControls(); Refresh(); } }).Task);
    }

    private Expander BuildVoiceStrip()
    {
        var grid = new Grid { Margin = new Thickness(8, 2, 8, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (int i = 0; i < 3; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        TextBlock Label(string text, int row)
        {
            var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 10, 3) };
            Grid.SetRow(label, row); grid.Children.Add(label); voiceTexts.Add(label);
            return label;
        }
        Label("Voice", 0); Label("Speed", 1); Label("Volume", 2);
        Grid.SetRow(voiceBox, 0); Grid.SetColumn(voiceBox, 1); Grid.SetColumnSpan(voiceBox, 2); voiceBox.Margin = new Thickness(0, 2, 0, 2);
        Grid.SetRow(rateSlider, 1); Grid.SetColumn(rateSlider, 1); rateSlider.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(rateValue, 1); Grid.SetColumn(rateValue, 2); rateValue.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(volumeSlider, 2); Grid.SetColumn(volumeSlider, 1); volumeSlider.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetRow(volumeValue, 2); Grid.SetColumn(volumeValue, 2); volumeValue.VerticalAlignment = VerticalAlignment.Center;
        foreach (UIElement element in new UIElement[] { voiceBox, rateSlider, rateValue, volumeSlider, volumeValue }) grid.Children.Add(element);
        voiceTexts.Add(rateValue); voiceTexts.Add(volumeValue);
        Identify(voiceBox, "NativeReaderVoice", "Voice");
        Identify(rateSlider, "NativeReaderSpeed", "Speed");
        Identify(volumeSlider, "NativeReaderVolume", "Volume");
        voiceBox.ToolTip = "The voice used from the next sentence. It is saved with your Voice settings.";
        rateSlider.ToolTip = "Speech speed, slower or faster than normal (0). Applies from the next sentence.";
        volumeSlider.ToolTip = "Speech volume, 0 to 100 percent. Applies from the next sentence.";
        var strip = new Expander { Header = "Voice, speed and volume", IsExpanded = false, Content = grid, Margin = new Thickness(8, 0, 8, 0) };
        AutomationProperties.SetAutomationId(strip, "NativeReaderVoiceStrip");
        // The same themed controls the Settings page uses, so the dropdown and sliders follow the Visual Studio theme.
        strip.Resources[typeof(ComboBox)] = VsThemedStyles.ComboBox();
        strip.Resources[typeof(ComboBoxItem)] = VsThemedStyles.ComboBoxItem();
        strip.Resources[typeof(Slider)] = VsThemedStyles.Slider();
        controls.Add(strip); controls.Add(voiceBox); controls.Add(rateSlider); controls.Add(volumeSlider);
        voiceBox.Items.Add("Default voice");
        voiceBox.SelectedIndex = 0;
        rateSlider.ValueChanged += (s, e) => { rateValue.Text = RateText((int)rateSlider.Value); QueueVoiceChange(rate: (int)rateSlider.Value); };
        volumeSlider.ValueChanged += (s, e) => { volumeValue.Text = (int)volumeSlider.Value + "%"; QueueVoiceChange(volume: (int)volumeSlider.Value); };
        voiceBox.SelectionChanged += (s, e) =>
        {
            if (voiceSyncing || voiceBox.SelectedIndex < 0) return;
            QueueVoiceChange(voice: voiceBox.SelectedIndex == 0 ? "" : voiceBox.SelectedItem as string);
        };
        voiceTimer.Tick += (s, e) => FlushVoiceChange();
        if (ReaderVoiceBridge.Voices == null && !string.IsNullOrEmpty(ReaderVoiceBridge.WorkerPath)) Loaded += (s, e) => { if (!disposed && ReaderVoiceBridge.Voices == null) Observe(LoadVoicesAsync); };
        return strip;
    }

    private static string RateText(int rate) => rate == 0 ? "normal" : rate > 0 ? "+" + rate + " faster" : (-rate) + " slower";

    // Shows the effective speech settings (they can also be changed in Settings or by another Reader).
    internal void SyncVoiceControls()
    {
        if (voiceStrip == null || disposed || voiceTimer.IsEnabled) return;
        voiceSyncing = true;
        try
        {
            SpeechOptionsSnapshot options = VoiceRuntimeSettings.Speech;
            rateSlider.Value = options.Rate; volumeSlider.Value = options.Volume;
            rateValue.Text = RateText(options.Rate); volumeValue.Text = options.Volume + "%";
            FillVoices(options.Voice);
        }
        finally { voiceSyncing = false; }
    }

    private void FillVoices(string current)
    {
        voiceBox.Items.Clear();
        voiceBox.Items.Add("Default voice");
        bool present = string.IsNullOrEmpty(current);
        foreach (string name in ReaderVoiceBridge.Voices ?? (IReadOnlyList<string>)new string[0])
        {
            voiceBox.Items.Add(name);
            if (string.Equals(name, current, StringComparison.Ordinal)) present = true;
        }
        // A saved voice that is not installed (or not listed yet) still shows, so the control never claims a different voice.
        if (!present) voiceBox.Items.Add(current);
        int index = string.IsNullOrEmpty(current) ? 0 : voiceBox.Items.IndexOf(current);
        voiceBox.SelectedIndex = Math.Max(0, index);
    }

    private async Task LoadVoicesAsync()
    {
        string? worker = ReaderVoiceBridge.WorkerPath;
        if (string.IsNullOrEmpty(worker)) return;
        try
        {
            SpeechCapabilityReport report = await SpeechCapabilityQuery.QueryAsync(worker!, TimeSpan.FromSeconds(15)).ConfigureAwait(true);
            var names = new List<string>();
            foreach (SpeechVoiceCapability voice in report.Voices) if (voice.Enabled) names.Add(voice.Name);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            ReaderVoiceBridge.Voices = names;
            if (!disposed) SyncVoiceControls();
        }
        catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is InvalidOperationException || ex is TimeoutException ||
            ex is UnauthorizedAccessException || ex is Win32Exception || ex is AggregateException)
        { if (!disposed) preferenceNotice.Text = "Could not list the installed voices: " + ex.Message; }
    }

    // A slider drag or a quick series of choices is saved once, a moment after the last change.
    private void QueueVoiceChange(string? voice = null, int? rate = null, int? volume = null)
    {
        if (voiceSyncing || disposed) return;
        if (voice != null) pendingVoice = voice;
        if (rate.HasValue) pendingRate = rate;
        if (volume.HasValue) pendingVolume = volume;
        voiceTimer.Stop(); voiceTimer.Start();
    }

    internal void FlushVoiceChange()
    {
        voiceTimer.Stop();
        string? voice = pendingVoice; int? rate = pendingRate, volume = pendingVolume;
        pendingVoice = null; pendingRate = null; pendingVolume = null;
        if (disposed || (voice == null && !rate.HasValue && !volume.HasValue)) return;
        bool saved = false;
        try { saved = ReaderVoiceBridge.Apply?.Invoke(voice, rate, volume) == true; }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is InvalidDataException || ex is InvalidOperationException || ex is TimeoutException)
        { preferenceNotice.Text = "Voice settings were not saved: " + ex.Message; }
        if (!saved && string.IsNullOrEmpty(preferenceNotice.Text)) preferenceNotice.Text = "Voice settings could not be saved.";
        // Show what is really in effect (this also restores the controls if the change was refused).
        SyncVoiceControls();
        // Speech options are taken when each piece of text starts, so while speaking, restart from the current word to make the change
        // audible now instead of at the next paragraph.
        if (saved && controller.Phase == ReaderPlaybackPhase.Speaking) Observe(RestartSpeechWithNewVoiceAsync);
    }
    private Task RestartSpeechWithNewVoiceAsync()
    {
        Dispatcher.VerifyAccess();
        if (disposed || controller.Phase != ReaderPlaybackPhase.Speaking) return Task.CompletedTask;
        try { return controller.SeekAsync(controller.Position); }
        catch (ArgumentOutOfRangeException) { return Task.CompletedTask; }
    }
    private Brush? ResolveBrush(object key)
    {
        if (Resources.Contains(key) && Resources[key] is Brush local) return local;
        return TryFindResource(key) as Brush;
    }
    private void ApplyControlContentTheme()
    {
        foreach (Control control in controls)
        {
            if (!(control is ContentControl contentControl) || !(contentControl.Content is TextBlock content)) continue;
            if (control.IsEnabled)
                content.SetBinding(TextElement.ForegroundProperty, new Binding(nameof(Foreground)) { Source = control is RadioButton ? (object)control : this });
            else
                content.SetResourceReference(TextElement.ForegroundProperty, SystemColors.GrayTextBrushKey);
        }
    }
    internal void ApplyTheme(bool systemHighContrast)
    {
        Dispatcher.VerifyAccess();
        if (disposed) return;
        highContrast = systemHighContrast;
        VoiceAppearanceSettings appearance = VoiceRuntimeSettings.Appearance;
        forcedTheme = !highContrast && (appearance.Theme == 1 || appearance.Theme == 2);
        if (forcedTheme)
            Resources[forcedTextKey] = appearance.Theme == 1 ? Brushes.Black : new SolidColorBrush(Color.FromRgb(240, 240, 240));
        SetResourceReference(BackgroundProperty, BackgroundKey);
        SetResourceReference(ForegroundProperty, TextKey);
        reader.SetResourceReference(Control.BackgroundProperty, BackgroundKey);
        reader.SetResourceReference(Control.ForegroundProperty, TextKey);
        reader.SetResourceReference(TextBoxBase.SelectionBrushProperty, HighlightKey);
        reader.SetResourceReference(TextBoxBase.SelectionTextBrushProperty, HighlightTextKey);
        reader.FontSize = appearance.FontSize;
        foreach (FlowDocument document in new[] { detailedDocument })
        {
            document.FontSize = appearance.FontSize;
            document.SetResourceReference(FlowDocument.BackgroundProperty, BackgroundKey);
            document.SetResourceReference(TextElement.ForegroundProperty, TextKey);
            foreach (Paragraph paragraph in document.Blocks)
                foreach (Inline inline in paragraph.Inlines) inline.SetResourceReference(TextElement.ForegroundProperty, TextKey);
        }
        foreach (TextBlock notice in new[] { preferenceNotice, frameNotice }) notice.SetResourceReference(TextBlock.ForegroundProperty, ErrorKey);
        foreach (TextBlock text in voiceTexts) text.SetResourceReference(TextBlock.ForegroundProperty, TextKey);
        status.SetResourceReference(TextBlock.ForegroundProperty, unexpectedError != null || controller.Error != null ? ErrorKey : TextKey);
        sectionProgress.SetResourceReference(TextBlock.ForegroundProperty, TextKey);
        extensionVersion.SetResourceReference(TextBlock.ForegroundProperty, TextKey);
        var focusShape = new FrameworkElementFactory(typeof(Rectangle));
        focusShape.SetBinding(Shape.StrokeProperty, new Binding(nameof(Foreground)) { Source = this });
        focusShape.SetValue(Shape.StrokeDashArrayProperty, new DoubleCollection { 1, 1 });
        focusShape.SetValue(FrameworkElement.MarginProperty, new Thickness(1));
        var focusStyle = new Style(typeof(Control));
        focusStyle.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = focusShape }));
        if (!highContrast && appearance.Theme == 1)
        {
            Background = Brushes.White; Foreground = Brushes.Black; reader.Background = Brushes.White; reader.Foreground = Brushes.Black;
            foreach (FlowDocument document in new[] { detailedDocument })
            { document.Background = Brushes.White; document.Foreground = Brushes.Black; }
        }
        else if (!highContrast && appearance.Theme == 2)
        {
            Brush dark = new SolidColorBrush(Color.FromRgb(30, 30, 30)); Brush light = new SolidColorBrush(Color.FromRgb(240, 240, 240));
            Background = dark; Foreground = light; reader.Background = dark; reader.Foreground = light;
            foreach (FlowDocument document in new[] { detailedDocument })
            { document.Background = dark; document.Foreground = light; }
        }
        foreach (Control control in controls)
        {
            Type nativeType = control is RadioButton ? typeof(RadioButton) : control.GetType();
            // The voice, speed and volume controls sit below the Expander's own resources, which this per-control style would otherwise
            // replace, so they take the shared themed styles here.
            Style? themed = control is RadioButton ? VsThemedStyles.VersionChoice() : control is Button ? VsThemedStyles.IconButton() :
                control is ComboBox ? VsThemedStyles.ComboBox() : control is Slider ? VsThemedStyles.Slider() : null;
            var style = new Style(nativeType, themed ?? TryFindResource(nativeType) as Style);
            style.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension(TextKey)));
            style.Setters.Add(new Setter(TextElement.ForegroundProperty, new DynamicResourceExtension(TextKey)));
            style.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension(BackgroundKey)));
            style.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension(highContrast ? SystemColors.WindowTextBrushKey : EnvironmentColors.ToolWindowBorderBrushKey)));
            var disabled = new Trigger { Property = IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension(SystemColors.GrayTextBrushKey)));
            disabled.Setters.Add(new Setter(TextElement.ForegroundProperty, new DynamicResourceExtension(SystemColors.GrayTextBrushKey)));
            if (control is RadioButton && !highContrast)
            {
                var selected = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
                selected.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension(EnvironmentColors.SystemHighlightTextBrushKey)));
                selected.Setters.Add(new Setter(TextElement.ForegroundProperty, new DynamicResourceExtension(EnvironmentColors.SystemHighlightTextBrushKey)));
                style.Triggers.Add(selected);
            }
            style.Triggers.Add(disabled);
            control.Style = style; control.FocusVisualStyle = focusStyle;
            if (!highContrast && appearance.Theme == 1)
            {
                control.Foreground = Brushes.Black;
                control.Background = Brushes.White;
            }
            else if (!highContrast && appearance.Theme == 2)
            {
                control.Foreground = (Brush)Resources[forcedTextKey];
                control.Background = new SolidColorBrush(Color.FromRgb(30, 30, 30));
            }
            else
            {
                // Local brushes would freeze the colors of the theme that was active at this moment; let the style's dynamic resources win.
                control.ClearValue(Control.ForegroundProperty);
                if (control is Button) control.Background = Brushes.Transparent; else control.ClearValue(Control.BackgroundProperty);
            }
        }
        ApplyControlContentTheme();
        reader.FocusVisualStyle = focusStyle;
        highlighted = null;
    }
    public void Dispose()
    {
        Dispatcher.VerifyAccess();
        if (disposed) return;
        disposed = true;
        controller.Dispose();
        controller.Changed -= OnChanged;
        controller.BackgroundWork -= ObserveBackground;
        SystemParameters.StaticPropertyChanged -= OnSystemChanged;
        VoiceRuntimeSettings.Changed -= OnRuntimeSettingsChanged;
        voiceTimer.Stop();
        VSColorTheme.ThemeChanged -= OnVsThemeChanged;
        Loaded -= OnLoaded;
        reader.RemoveHandler(Mouse.PreviewMouseWheelEvent, new MouseWheelEventHandler(OnWheel));
        reader.RemoveHandler(Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(OnReaderMouseDown));
        reader.RemoveHandler(ScrollBar.ScrollEvent, new ScrollEventHandler(OnScroll));
        PreviewKeyDown -= OnKeyDown;
        Refresh();
    }
}
