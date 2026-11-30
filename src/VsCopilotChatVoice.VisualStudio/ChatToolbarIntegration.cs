using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace VsCopilotChatVoice.VisualStudio;

internal sealed class ChatToolbarIntegration : IDisposable
{
    internal const string ToolbarId = "VsCopilotChatVoiceToolbar";
    private const int DiscoveryLimit = 12000;
    private readonly Action<FrameworkElement> configureTheme;
    private readonly Action<string> reportStatus;
    private readonly Action<Exception> reportError;
    private readonly Action showSettings;
    private readonly Action<bool>? setSpeakerEnabled;
    private readonly Func<bool>? speakerEnabledProvider;
    private readonly DispatcherTimer timer;
    private StackPanel? parent;
    private FrameworkElement? picker;
    private UIElement? anchor;
    private Border? toolbar;
    private string? lastStatus;
    private bool disposed;
    private Rectangle? microphoneFill;
    private Border? microphoneRecording;
    private bool refreshingSpeaker;

    internal FrameworkElement? ChatPicker => picker;
    // True while the voice toolbar is placed in the chat (the chat window is loaded and its tool picker was found).
    internal bool IsAttached => toolbar != null;
    internal Button? MicrophoneButton { get; private set; }
    internal ToggleButton? SpeakerButton { get; private set; }
    internal Dispatcher Dispatcher => timer.Dispatcher;

    internal ChatToolbarIntegration(Action<FrameworkElement> configureTheme, Action<string> reportStatus,
        Action<Exception> reportError)
        : this(configureTheme, reportStatus, reportError, () => { })
    {
    }

    internal ChatToolbarIntegration(Action<FrameworkElement> configureTheme, Action<string> reportStatus,
        Action<Exception> reportError, Action showSettings)
        : this(configureTheme, reportStatus, reportError, showSettings, null, null)
    {
    }

    internal ChatToolbarIntegration(Action<FrameworkElement> configureTheme, Action<string> reportStatus,
        Action<Exception> reportError, Action showSettings, Action<bool>? setSpeakerEnabled, Func<bool>? speakerEnabledProvider)
    {
        this.configureTheme = configureTheme ?? throw new ArgumentNullException(nameof(configureTheme));
        this.reportStatus = reportStatus ?? throw new ArgumentNullException(nameof(reportStatus));
        this.reportError = reportError ?? throw new ArgumentNullException(nameof(reportError));
        this.showSettings = showSettings ?? throw new ArgumentNullException(nameof(showSettings));
        if (setSpeakerEnabled != null && speakerEnabledProvider == null)
            throw new ArgumentNullException(nameof(speakerEnabledProvider));
        this.setSpeakerEnabled = setSpeakerEnabled;
        this.speakerEnabledProvider = speakerEnabledProvider;
        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
        timer.Tick += Tick;
        timer.Start();
    }

    private void Tick(object? sender, EventArgs args)
    {
        try
        {
#pragma warning disable VSTHRD010 // The timer and Refresh share the owning WPF dispatcher, including synthetic hosts.
            Refresh(Application.Current.Windows.Cast<Window>());
#pragma warning restore VSTHRD010
        }
        catch (InvalidOperationException error) { ReportFailure(error); }
        catch (ArgumentException error) { ReportFailure(error); }
    }

    private void ReportFailure(Exception error)
    {
        Detach();
        if (lastStatus == error.GetType().FullName) return;
        lastStatus = error.GetType().FullName;
        reportError(error);
    }

    internal void Refresh(IEnumerable<Window> windows)
    {
        timer.Dispatcher.VerifyAccess();
        if (disposed) return;
        var candidates = new List<FrameworkElement>();
        int visited = 0;
        foreach (Window window in windows)
        {
            if (!window.IsVisible) continue;
            var pending = new Stack<DependencyObject>();
            pending.Push(window);
            while (pending.Count != 0)
            {
                if (++visited > DiscoveryLimit)
                {
                    Detach();
                    SetStatus("Toolbar discovery limit reached; no placement performed.");
                    return;
                }
                DependencyObject current = pending.Pop();
                if (current is FrameworkElement element)
                {
                    if (AutomationProperties.GetAutomationId(element) == ToolbarId) continue;
                    if (element.GetType().Name == "HarnessToolPicker" && element.IsVisible)
                    {
                        candidates.Add(element);
                        if (candidates.Count > 1)
                        {
                            Detach();
                            SetStatus("Multiple Copilot tool pickers found; toolbar placement is ambiguous.");
                            return;
                        }
                    }
                }
                for (int child = VisualTreeHelper.GetChildrenCount(current) - 1; child >= 0; child--)
                    pending.Push(VisualTreeHelper.GetChild(current, child));
            }
        }

        if (candidates.Count == 0)
        {
            Detach();
            SetStatus("Waiting for a supported Copilot Chat toolbar.");
            return;
        }
        FrameworkElement candidate = candidates[0];
        if (candidate == picker && parent != null && anchor != null && toolbar != null &&
            TryFindHost(candidate, out StackPanel? currentHost, out UIElement? currentBranch) &&
            currentHost == parent && currentBranch == anchor &&
            !parent.Children.OfType<FrameworkElement>().Any(child =>
                child != toolbar && AutomationProperties.GetAutomationId(child) == ToolbarId) &&
            picker.IsLoaded && toolbar.IsLoaded && parent.Children.Contains(anchor) && parent.Children.Contains(toolbar) &&
            parent.Children.IndexOf(toolbar) + 1 == parent.Children.IndexOf(anchor))
        {
            ConfigureTabNavigation(toolbar, anchor);
            RefreshSpeakerState();
            return;
        }

        Detach();
        if (!TryFindHost(candidate, out StackPanel? host, out UIElement? branch) || host == null || branch == null)
        {
            SetStatus("Copilot tool picker layout is unsupported; toolbar not inserted.");
            return;
        }
        if (host.Children.OfType<FrameworkElement>().Any(child =>
            AutomationProperties.GetAutomationId(child) == ToolbarId))
        {
            SetStatus("A voice toolbar already exists at the insertion point; duplicate suppressed.");
            return;
        }

        Border view = CreateToolbar();
        ConfigureTabNavigation(view, branch);
        host.Children.Insert(host.Children.IndexOf(branch), view);
        parent = host;
        picker = candidate;
        anchor = branch;
        toolbar = view;
        SetStatus(setSpeakerEnabled == null ?
            "Toolbar preview attached before Customize AI; backend-dependent controls are disabled." :
            "Voice toolbar attached before Customize AI; automatic read-aloud control is connected.");
    }

    private static bool TryFindHost(FrameworkElement candidate, out StackPanel? host, out UIElement? branch)
    {
        branch = candidate;
        for (int depth = 0; depth < 8; depth++)
        {
            DependencyObject owner = VisualTreeHelper.GetParent(branch);
            if (owner is StackPanel stack && stack.Orientation == Orientation.Horizontal)
            {
                host = stack;
                return true;
            }
            // Cross only single-child wrappers, never a container shared with unrelated controls.
            if (!(owner is UIElement wrapper) || owner is Window || VisualTreeHelper.GetChildrenCount(owner) != 1)
                break;
            branch = wrapper;
        }
        host = null;
        branch = null;
        return false;
    }

    private static void ConfigureTabNavigation(Border group, UIElement branch)
    {
        DependencyObject tabAnchor = FindTabAnchor(branch);
        if (!ReferenceEquals(BindingOperations.GetBinding(group, KeyboardNavigation.TabIndexProperty)?.Source, tabAnchor))
            group.SetBinding(KeyboardNavigation.TabIndexProperty, new Binding
            {
                Source = tabAnchor, Path = new PropertyPath(KeyboardNavigation.TabIndexProperty), Mode = BindingMode.OneWay
            });
    }

    private static DependencyObject FindTabAnchor(UIElement branch)
    {
        DependencyObject result = branch;
        bool found = false;
        int lowestIndex = int.MaxValue;
        int visited = 0;
        var pending = new Stack<DependencyObject>();
        pending.Push(branch);
        while (pending.Count != 0)
        {
            if (++visited > DiscoveryLimit)
                throw new InvalidOperationException("Toolbar tab-order discovery limit reached.");
            DependencyObject current = pending.Pop();
            KeyboardNavigationMode mode = KeyboardNavigation.GetTabNavigation(current);
            if (mode == KeyboardNavigationMode.None) continue;
            if (mode != KeyboardNavigationMode.Continue ||
                current is UIElement element && element.Focusable && KeyboardNavigation.GetIsTabStop(element))
            {
                int index = KeyboardNavigation.GetTabIndex(current);
                if (!found || index < lowestIndex)
                {
                    result = current;
                    lowestIndex = index;
                    found = true;
                }
            }
            if (mode != KeyboardNavigationMode.Continue) continue;
            for (int child = VisualTreeHelper.GetChildrenCount(current) - 1; child >= 0; child--)
                pending.Push(VisualTreeHelper.GetChild(current, child));
        }
        return result;
    }

    private Border CreateToolbar()
    {
        var view = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var group = new Border
        {
            Child = view, Height = 24, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3),
            Padding = new Thickness(2, 0, 2, 0), Margin = new Thickness(0, 0, 4, 0), Background = Brushes.Transparent,
            VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true, UseLayoutRounding = true
        };
        KeyboardNavigation.SetTabNavigation(group, KeyboardNavigationMode.Local);
        KeyboardNavigation.SetIsTabStop(group, false);
        AutomationProperties.SetAutomationId(group, ToolbarId);
        AutomationProperties.SetName(group, setSpeakerEnabled == null ? "Copilot Chat Voice preview" : "Copilot Chat Voice");
        configureTheme(group);
        MicrophoneButton = new Button();
        AddButton(view, MicrophoneButton, "VsCopilotChatVoiceMic", "Microphone unavailable", "\uE720",
            "Voice dictation is not connected in this preview. VoiceType integration is planned.");
        MicrophoneButton.Content = CreateMicrophoneVisual(MicrophoneButton);
        SpeakerButton = new ToggleButton { IsChecked = false };
        AddButton(view, SpeakerButton, "VsCopilotChatVoiceSpeaker", "Automatic read-aloud unavailable", string.Empty,
            "The reader bridge and saved Speaker state are not connected in this preview.");
        SpeakerButton.Content = CreateTextToSpeechVisual(SpeakerButton);
        if (setSpeakerEnabled != null)
        {
            SpeakerButton.Checked += SpeakerToggled;
            SpeakerButton.Unchecked += SpeakerToggled;
        }
#pragma warning disable VSTHRD010 // RefreshSpeakerState verifies the owning timer dispatcher, including synthetic WPF hosts.
        RefreshSpeakerState();
#pragma warning restore VSTHRD010
        AddSettingsButton(view);
        return group;
    }

    internal void RefreshSpeakerState()
    {
        timer.Dispatcher.VerifyAccess();
        ToggleButton? button = SpeakerButton;
        if (disposed || refreshingSpeaker || button == null || setSpeakerEnabled == null) return;
        refreshingSpeaker = true;
        try
        {
            button.IsChecked = speakerEnabledProvider!();
            bool wasEnabled = button.IsEnabled;
            button.IsEnabled = true;
            if (!wasEnabled) configureTheme(button);
            SetActiveAppearance(button, button.IsChecked == true);
            string explanation = button.IsChecked == true ?
                "Automatic read-aloud is on. Turn off to stop playback and hide the reader." :
                "Automatic read-aloud is off. Turn on to restore the reader and read captured replies.";
            button.ToolTip = explanation;
            AutomationProperties.SetName(button, "Automatic read-aloud " + (button.IsChecked == true ? "on" : "off"));
            AutomationProperties.SetHelpText(button, explanation);
        }
        catch (Exception error)
        {
            button.IsChecked = false;
            bool wasEnabled = button.IsEnabled;
            button.IsEnabled = false;
            if (wasEnabled) configureTheme(button);
            SetActiveAppearance(button, false);
            button.ToolTip = "Automatic read-aloud state could not be loaded. See the voice settings status.";
            AutomationProperties.SetName(button, "Automatic read-aloud unavailable");
            AutomationProperties.SetHelpText(button, (string)button.ToolTip);
            reportError(error);
        }
        finally { refreshingSpeaker = false; }
    }

    private void SpeakerToggled(object sender, RoutedEventArgs args)
    {
        if (disposed || refreshingSpeaker || !ReferenceEquals(sender, SpeakerButton) ||
            SpeakerButton?.IsEnabled != true || setSpeakerEnabled == null) return;
        try { setSpeakerEnabled(SpeakerButton.IsChecked == true); }
        catch (Exception error) { reportError(error); }
#pragma warning disable VSTHRD010 // The event and refresh use the same owning WPF dispatcher, not global VS test state.
        finally { RefreshSpeakerState(); }
#pragma warning restore VSTHRD010
    }

    private static FrameworkElement CreateTextToSpeechVisual(ToggleButton button)
    {
        var icon = new Grid { Width = 14, Height = 14, IsHitTestVisible = false, SnapsToDevicePixels = true, UseLayoutRounding = true };
        AutomationProperties.SetName(icon, "Text-to-speech icon");
        var textAndWaves = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 1,3 L 7,3 M 4,3 L 4,11 M 8,5 C 10,6 10,8 8,9 M 10,3 C 13,5 13,9 10,11"),
            StrokeThickness = 1.25, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        };
        textAndWaves.SetBinding(Shape.StrokeProperty, new Binding(nameof(Control.Foreground)) { Source = button });
        icon.Children.Add(textAndWaves);
        return icon;
    }

    private FrameworkElement CreateMicrophoneVisual(Button button)
    {
        // Same 14 DIP footprint as the TTS and Settings icons (pinned by the toolbar regression); a heavier
        // stroke and pixel snapping keep the drawn outline from looking thin and blurry at fractional DPI.
        var icon = new Grid { Width = 14, Height = 14, IsHitTestVisible = false, SnapsToDevicePixels = true, UseLayoutRounding = true };
        microphoneRecording = new Border { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Visibility = Visibility.Collapsed };
        microphoneRecording.SetResourceReference(Border.BorderBrushProperty, SystemColors.HighlightBrushKey);
        icon.Children.Add(microphoneRecording);
        var canvas = new Canvas { Width = 14, Height = 14 };
        var interior = new Grid { Width = 4, Height = 7, Clip = new RectangleGeometry(new Rect(0, 0, 4, 7), 2, 2) };
        Canvas.SetLeft(interior, 5); Canvas.SetTop(interior, 1);
        microphoneFill = new Rectangle { Height = 0, VerticalAlignment = VerticalAlignment.Bottom };
        microphoneFill.SetResourceReference(Shape.FillProperty, SystemColors.HighlightBrushKey);
        interior.Children.Add(microphoneFill);
        canvas.Children.Add(interior);
        var outline = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M 7,0.5 C 3.7,0.5 3.7,8.5 7,8.5 C 10.3,8.5 10.3,0.5 7,0.5 M 2.5,6.5 C 2.5,12 11.5,12 11.5,6.5 M 7,10.5 L 7,13 M 4.5,13 L 9.5,13"),
            StrokeThickness = 1.25, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
        };
        outline.SetBinding(Shape.StrokeProperty, new Binding(nameof(Control.Foreground)) { Source = button });
        canvas.Children.Add(outline);
        icon.Children.Add(canvas);
        return icon;
    }

    internal void UpdateMicrophoneFeedback(bool recording, double level)
    {
        if (!timer.Dispatcher.CheckAccess()) throw new InvalidOperationException("Microphone feedback requires its owning dispatcher.");
        if (microphoneFill == null || microphoneRecording == null) return;
        double height = recording && !double.IsNaN(level) && !double.IsInfinity(level) ? Math.Max(0, Math.Min(1, level)) * 7 : 0;
        double previous = microphoneFill.ActualHeight;
        microphoneFill.BeginAnimation(FrameworkElement.HeightProperty, null);
        microphoneFill.Height = height;
        if (height > 0) microphoneFill.BeginAnimation(FrameworkElement.HeightProperty,
            new DoubleAnimation(previous, height, TimeSpan.FromMilliseconds(80)) { FillBehavior = FillBehavior.Stop });
        microphoneRecording.Visibility = recording ? Visibility.Visible : Visibility.Collapsed;
        if (MicrophoneButton != null) SetActiveAppearance(MicrophoneButton, recording);
    }

    private static void SetActiveAppearance(Control button, bool active)
    {
        button.BorderThickness = new Thickness(active ? 1 : 0);
        if (active)
        {
            button.SetResourceReference(Control.BackgroundProperty, SystemColors.ControlDarkBrushKey);
            button.SetResourceReference(Control.BorderBrushProperty, SystemColors.HighlightBrushKey);
        }
        else button.Background = Brushes.Transparent;
    }

    private void AddSettingsButton(Panel view)
    {
        var button = new Button();
        button.Width = 28;
        button.Height = 22;
        button.MinWidth = 0;
        button.MinHeight = 0;
        button.Background = Brushes.Transparent;
        button.BorderThickness = new Thickness(0);
        button.Padding = new Thickness(3);
        button.Margin = new Thickness(1, 0, 1, 0);
        KeyboardNavigation.SetTabIndex(button, view.Children.Count);
        KeyboardNavigation.SetIsTabStop(button, true);
        button.Content = new TextBlock
        {
            Text = "\uE713", FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetAutomationId(button, "VsCopilotChatVoiceSettings");
        AutomationProperties.SetName(button, "Voice settings");
        AutomationProperties.SetHelpText(button, "Open scoped voice, audio and reader appearance settings.");
        button.ToolTip = "Open scoped voice, audio and reader appearance settings.";
        button.Click += (sender, args) => showSettings();
        configureTheme(button);
        view.Children.Add(button);
    }

    private void AddButton(Panel view, ButtonBase button, string id, string name, string glyph, string explanation)
    {
        button.Width = 28;
        button.Height = 22;
        button.MinWidth = 0;
        button.MinHeight = 0;
        button.Background = Brushes.Transparent;
        button.BorderThickness = new Thickness(0);
        button.Padding = new Thickness(3);
        button.Margin = new Thickness(1, 0, 1, 0);
        KeyboardNavigation.SetTabIndex(button, view.Children.Count);
        KeyboardNavigation.SetIsTabStop(button, true);
        button.IsEnabled = false;
        button.ToolTip = explanation;
        button.Content = new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 14,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetAutomationId(button, id);
        AutomationProperties.SetName(button, name);
        AutomationProperties.SetHelpText(button, explanation);
        ToolTipService.SetShowOnDisabled(button, true);
        configureTheme(button);
        view.Children.Add(button);
    }

    private void SetStatus(string message)
    {
        if (lastStatus == message) return;
        lastStatus = message;
        reportStatus(message);
    }

    private void Detach()
    {
        UpdateMicrophoneFeedback(false, 0);
        if (SpeakerButton != null)
        {
            SpeakerButton.Checked -= SpeakerToggled;
            SpeakerButton.Unchecked -= SpeakerToggled;
        }
        if (parent != null && toolbar != null) parent.Children.Remove(toolbar);
        parent = null;
        picker = null;
        anchor = null;
        toolbar = null;
        MicrophoneButton = null;
        SpeakerButton = null;
        microphoneFill = null;
        microphoneRecording = null;
    }

    public void Dispose()
    {
        timer.Dispatcher.VerifyAccess();
        if (disposed) return;
        disposed = true;
        timer.Stop();
        timer.Tick -= Tick;
        Detach();
    }
}