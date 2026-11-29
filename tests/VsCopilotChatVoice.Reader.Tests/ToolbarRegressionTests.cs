using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

internal static class ToolbarRegressionTests
{
    private const string ToolbarId = "VsCopilotChatVoiceToolbar";
    private static int assertions;

    internal static int Run(string assemblyPath)
    {
        Assembly assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
        Type type = assembly.GetType("VsCopilotChatVoice.VisualStudio.ChatToolbarIntegration", true);
        ConstructorInfo constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            new[] { typeof(Action<FrameworkElement>), typeof(Action<string>), typeof(Action<Exception>) }, null);
        MethodInfo refresh = type.GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic);
        var application = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var statuses = new List<string>();
        var errors = new List<Exception>();
        int themed = 0;
        Action<FrameworkElement> configureTheme = element =>
        {
            if (element is Border group)
            {
                group.BorderBrush = Brushes.Gray;
                return;
            }
            var control = (Control)element;
            themed++;
            var style = new Style(typeof(Control));
            style.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 75.0));
            style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 42.0));
            control.Style = style;
        };
        var integration = (IDisposable)constructor.Invoke(new object[]
        {
            configureTheme, new Action<string>(statuses.Add), new Action<Exception>(errors.Add)
        });
        Action<Window[]> update = windows =>
        {
            refresh.Invoke(integration, new object[] { windows });
            Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
        };
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        var existing = new Button { Content = "Existing tool" };
        var picker = new HarnessToolPicker();
        host.Children.Add(existing);
        host.Children.Add(picker);
        var window = TestWindow(host);
        Window second = null;
        try
        {
            window.Show();
            update(new[] { window });
            Border toolbar = FindToolbar(host);
            Check(toolbar != null, "Toolbar was not inserted");
            var buttons = (StackPanel)toolbar.Child;
            Check(toolbar.BorderThickness == new Thickness(1) && toolbar.CornerRadius.TopLeft > 0 && toolbar.BorderBrush != null,
                "Missing themed border around the button group");
            Check(toolbar.ActualHeight == 24 && toolbar.Padding.Top == 0 && toolbar.Padding.Bottom == 0,
                "Group border height differs from the compact 24-DIP toolbar target: " + toolbar.ActualHeight);
            Check(host.Children.IndexOf(toolbar) + 1 == host.Children.IndexOf(picker), "Toolbar is not immediately before the picker");
            Check(host.Children[0] == existing, "Existing control moved");
            Check(buttons.Children.Count == 3 && themed == 3, "Wrong control or theme-callback count");
            string[] ids = { "VsCopilotChatVoiceMic", "VsCopilotChatVoiceSpeaker", "VsCopilotChatVoiceSettings" };
            for (int i = 0; i < ids.Length; i++)
            {
                var button = buttons.Children[i] as ButtonBase;
                Check(button != null && AutomationProperties.GetAutomationId(button) == ids[i], "Wrong toolbar order");
                Check(i == 2 ? button.IsEnabled : !button.IsEnabled, i == 2 ? "Settings control was not enabled" : "Unconnected backend control was enabled");
                Check(button.ActualWidth == 28 && button.ActualHeight == 22, "Theme minimums expanded an icon-only button");
                Check(i < 2 ? button.Content is Grid icon && icon.Width == 14 && icon.Height == 14 :
                    button.Content is TextBlock glyph && glyph.FontSize == 14 && glyph.ActualHeight <= button.ActualHeight,
                    "Tighter group changed the icon size or clipped its height");
                Check(button.BorderThickness == new Thickness(0) && button.Background == Brushes.Transparent,
                    "Toolbar icon has an individual dialog-style border or background");
                Check(!String.IsNullOrEmpty(AutomationProperties.GetName(button)), "Missing accessible name");
                Check(!String.IsNullOrEmpty(AutomationProperties.GetHelpText(button)), "Missing unavailable-state explanation");
                Check(i == 2 ? button.ToolTip != null : ToolTipService.GetShowOnDisabled(button) && button.ToolTip != null, i == 2 ? "Settings control has no tooltip" : "Disabled control cannot explain its state");
            }
            Check(buttons.Children[1] is ToggleButton && ((ToggleButton)buttons.Children[1]).IsChecked == false,
                "Speaker is not an unchecked preview toggle");
            var microphone = (Grid)((Button)buttons.Children[0]).Content;
            var recording = (Border)microphone.Children[0];
            var canvas = (Canvas)microphone.Children[1];
            var interior = (Grid)canvas.Children[0];
            var fill = (System.Windows.Shapes.Rectangle)interior.Children[0];
            var outline = (System.Windows.Shapes.Path)canvas.Children[1];
            Geometry geometry = outline.Data;
            MethodInfo feedback = type.GetMethod("UpdateMicrophoneFeedback", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(fill.Height == 0 && recording.Visibility == Visibility.Collapsed, "Default mic displayed fabricated amplitude/recording.");
            feedback.Invoke(integration, new object[] { true, 0.0 });
            Check(recording.Visibility == Visibility.Visible && fill.Height == 0, "Silent recording lost its distinct highlight.");
            feedback.Invoke(integration, new object[] { true, 0.6 });
            Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
            System.Threading.Thread.Sleep(120);
            Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
            Check(Math.Abs(fill.Height - 4.2) < 0.01 && ReferenceEquals(outline.Data, geometry) && interior.Clip is RectangleGeometry,
                "Mic amplitude did not fill its clipped interior or changed its fixed outline.");
            feedback.Invoke(integration, new object[] { false, 1.0 });
            Check(fill.Height == 0 && !fill.HasAnimatedProperties && recording.Visibility == Visibility.Collapsed,
                "Mic reset retained an animated amplitude or recording highlight.");
            int reports = statuses.Count;
            update(new[] { window });
            Check(FindToolbar(host) == toolbar && themed == 3, "Repeated refresh duplicated or replaced the toolbar");
            Check(statuses.Count == reports, "Stable placement repeatedly logged the same status");

            Check(picker.IsLoaded && toolbar.IsLoaded, "Orientation test requires a settled attachment");
            feedback.Invoke(integration, new object[] { true, 0.8 });
            host.Orientation = Orientation.Vertical;
            update(new[] { window });
            Check(FindToolbar(host) == null && statuses.Last().Contains("unsupported"),
                "Attached toolbar survived an unsupported orientation change");
            Check(fill.Height == 0 && !fill.HasAnimatedProperties && recording.Visibility == Visibility.Collapsed,
                "Toolbar detach retained microphone amplitude/highlight on the retired visual.");
            host.Orientation = Orientation.Horizontal;
            update(new[] { window });
            Check(FindToolbar(host) != null, "Restored orientation did not recover placement");

            var competingToolbar = new StackPanel();
            AutomationProperties.SetAutomationId(competingToolbar, ToolbarId);
            Check(picker.IsLoaded && FindToolbar(host).IsLoaded, "Duplicate test requires a settled attachment");
            host.Children.Insert(0, competingToolbar);
            update(new[] { window });
            Check(host.Children.OfType<FrameworkElement>().Count(child => AutomationProperties.GetAutomationId(child) == ToolbarId) == 1,
                "A competing toolbar introduced after attachment was not suppressed");
            Check(FindToolbar(host) == null && host.Children.Contains(competingToolbar),
                "Duplicate suppression did not remove only the owned toolbar");
            Check(statuses.Last().Contains("duplicate suppressed"), "New competing toolbar was not reported");
            host.Children.Remove(competingToolbar);
            update(new[] { window });
            Check(FindToolbar(host) != null, "Removing the competing toolbar did not recover placement");

            var inserted = new Button { Content = "New external control" };
            host.Children.Insert(host.Children.IndexOf(picker), inserted);
            update(new[] { window });
            Check(host.Children.IndexOf(FindToolbar(host)) + 1 == host.Children.IndexOf(picker), "Toolbar did not follow reordered anchor");
            Check(host.Children.Contains(inserted), "External control was removed");
            host.Children.Remove(picker);
            update(new[] { window });
            Check(FindToolbar(host) == null && host.Children.Contains(existing), "Chat removal left toolbar or removed an unrelated control");
            picker = new HarnessToolPicker();
            host.Children.Add(picker);
            update(new[] { window });
            Check(FindToolbar(host) != null, "Recreated chat did not receive controls");

            host.Children.Remove(picker);
            var wrapper = new Grid();
            wrapper.Children.Add(picker);
            host.Children.Add(wrapper);
            update(new[] { window });
            Check(FindToolbar(host) != null && host.Children.IndexOf(FindToolbar(host)) + 1 == host.Children.IndexOf(wrapper),
                "Single-child wrapper did not receive adjacent placement");
            Check(picker.IsLoaded && FindToolbar(host).IsLoaded, "Wrapper test requires a settled attachment");
            var wrapperSibling = new Button { Content = "Unrelated wrapper child" };
            wrapper.Children.Add(wrapperSibling);
            update(new[] { window });
            Check(FindToolbar(host) == null && statuses.Last().Contains("unsupported"),
                "Attached toolbar survived its wrapper acquiring an unrelated child");
            Check(wrapper.Children.Contains(wrapperSibling) && wrapper.Children.Contains(picker),
                "Unsupported wrapper handling removed unrelated content");
            wrapper.Children.Remove(wrapperSibling);
            update(new[] { window });
            Check(FindToolbar(host) != null, "Restored single-child wrapper did not recover placement");
            wrapper.Children.Remove(picker);
            host.Children.Remove(wrapper);
            host.Children.Add(picker);
            update(new[] { window });

            integration.Dispose();
            integration.Dispose();
            Check(FindToolbar(host) == null && host.Children.Contains(picker), "Dispose did not remove only owned controls");
            update(new[] { window });
            Check(FindToolbar(host) == null, "Disposed integration reattached");

            integration = (IDisposable)constructor.Invoke(new object[]
            {
                configureTheme, new Action<string>(statuses.Add), new Action<Exception>(errors.Add)
            });
            var foreignToolbar = new StackPanel();
            AutomationProperties.SetAutomationId(foreignToolbar, ToolbarId);
            host.Children.Insert(0, foreignToolbar);
            update(new[] { window });
            Check(host.Children.OfType<FrameworkElement>().Count(child => AutomationProperties.GetAutomationId(child) == ToolbarId) == 1,
                "Existing toolbar was duplicated");
            integration.Dispose();
            Check(host.Children.Contains(foreignToolbar), "Dispose removed another integration's controls");
            host.Children.Remove(foreignToolbar);

            integration = (IDisposable)constructor.Invoke(new object[]
            {
                configureTheme, new Action<string>(statuses.Add), new Action<Exception>(errors.Add)
            });
            var secondHost = new StackPanel { Orientation = Orientation.Horizontal };
            secondHost.Children.Add(new HarnessToolPicker());
            second = TestWindow(secondHost);
            second.Show();
            update(new[] { window, second });
            Check(FindToolbar(host) == null && FindToolbar(secondHost) == null, "Ambiguous pickers received arbitrary placement");
            Check(statuses.Last().Contains("ambiguous"), "Ambiguous layout was not reported");
            second.Close();
            second = null;

            host.Orientation = Orientation.Vertical;
            host.Children.Add(new Button { Content = "Unrelated child" });
            update(new[] { window });
            Check(FindToolbar(host) == null && statuses.Last().Contains("unsupported"), "Unsupported layout was modified or not reported");
            host.Orientation = Orientation.Horizontal;
            update(new[] { window });
            Check(FindToolbar(host) != null, "Supported layout did not recover");
            second = TestWindow(secondHost);
            second.Show();
            update(new[] { window, second });
            Check(FindToolbar(host) == null && FindToolbar(secondHost) == null, "New ambiguity did not detach an existing toolbar");
            second.Close();
            second = null;
            update(new[] { window });
            Check(FindToolbar(host) != null, "Resolved ambiguity did not restore the toolbar");
            window.Hide();
            update(new[] { window });
            Check(FindToolbar(host) == null, "Hidden chat retained attached controls");
            Check(errors.Count == 0, "Normal lifecycle produced an exception notification");
            integration.Dispose();
            VerifySpeaker(type, configureTheme);
            VerifyTabNavigation(type, configureTheme);
            Console.WriteLine("PASS: " + assertions + " toolbar placement/lifecycle assertions; real VSIX assembly; no speech or user preferences.");
            return 0;
        }
        finally
        {
            integration.Dispose();
            if (second != null) second.Close();
            window.Close();
            GC.KeepAlive(application);
        }
    }

    private static void VerifySpeaker(Type type, Action<FrameworkElement> configureTheme)
    {
        Action<FrameworkElement> theme = element =>
        {
            configureTheme(element);
            if (element is Control control) control.Foreground = control.IsEnabled ? Brushes.Black : Brushes.Gray;
        };
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        ConstructorInfo constructor = type.GetConstructor(members, null, new[] {
            typeof(Action<FrameworkElement>), typeof(Action<string>), typeof(Action<Exception>), typeof(Action), typeof(Action<bool>), typeof(Func<bool>) }, null);
        MethodInfo refresh = type.GetMethod("Refresh", members);
        MethodInfo refreshSpeaker = type.GetMethod("RefreshSpeakerState", members);
        PropertyInfo speakerProperty = type.GetProperty("SpeakerButton", members);
        bool state = true, failSave = false, failRead = false;
        int callbacks = 0, settings = 0, reads = 0;
        var errors = new List<Exception>();
        Action<bool> save = value =>
        {
            callbacks++;
            if (failSave) throw new IOException("Injected Speaker save failure.");
            state = value;
        };
        Func<bool> current = () =>
        {
            reads++;
            if (failRead) throw new IOException("Injected Speaker state failure.");
            return state;
        };
        try
        {
            constructor.Invoke(new object[] { theme, new Action<string>(_ => { }), new Action<Exception>(errors.Add), new Action(() => settings++), save, null });
            throw new InvalidOperationException("Enabled Speaker accepted a missing current-state provider.");
        }
        catch (TargetInvocationException error) when (error.InnerException is ArgumentNullException)
        { Check(true, "Speaker state provider is required for opt-in."); }

        var host = new StackPanel { Orientation = Orientation.Horizontal };
        var picker = new HarnessToolPicker();
        host.Children.Add(picker);
        var window = TestWindow(host);
        IDisposable integration = null;
        try
        {
            window.Show();
            void Update()
            {
                refresh.Invoke(integration, new object[] { new[] { window } });
                Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
            }
            integration = (IDisposable)constructor.Invoke(new object[] { theme, new Action<string>(_ => { }), new Action<Exception>(errors.Add), new Action(() => settings++), null, current });
            Update();
            var button = (ToggleButton)speakerProperty.GetValue(integration);
            Check(!button.IsEnabled && button.IsChecked == false && reads == 0, "Provider alone activated Speaker or changed disabled preview state.");
            integration.Dispose();
            integration = (IDisposable)constructor.Invoke(new object[] { theme, new Action<string>(_ => { }), new Action<Exception>(errors.Add), new Action(() => settings++), save, current });
            Update();
            button = (ToggleButton)speakerProperty.GetValue(integration);
            Border toolbar = FindToolbar(host);
            Check(button.IsEnabled && button.IsChecked == true && callbacks == 0 && button.Foreground == Brushes.Black, "Opt-in Speaker did not restore current state/theme silently.");
            Check(button.ActualWidth == 28 && button.ActualHeight == 22 && toolbar.ActualHeight == 24 && button.MinWidth == 0 && button.MinHeight == 0,
                "Opt-in Speaker expanded compact/theme dimensions.");
            Check(AutomationProperties.GetName(button) == "Automatic read-aloud on" && AutomationProperties.GetHelpText(button).Contains("stop playback") && button.ToolTip != null,
                "Enabled Speaker lacks current-state accessibility/help.");
            var ttsIcon = button.Content as Grid;
            Check(ttsIcon != null && ttsIcon.Width == 14 && ttsIcon.Height == 14 && !ttsIcon.IsHitTestVisible &&
                AutomationProperties.GetName(ttsIcon) == "Text-to-speech icon" &&
                ttsIcon.Children.Count == 1 && ttsIcon.Children[0] is System.Windows.Shapes.Path,
                "TTS control lacks its compact text-and-waves vector icon.");
            var ttsPath = (System.Windows.Shapes.Path)ttsIcon.Children[0];
            Check(ttsPath.Stroke == Brushes.Black && ttsPath.Data.Bounds.Left >= 0 && ttsPath.Data.Bounds.Right <= 14 &&
                ttsPath.Data.Bounds.Top >= 0 && ttsPath.Data.Bounds.Bottom <= 14,
                "TTS icon lost its themed foreground or exceeds its footprint.");
            Check(button.Background != Brushes.Transparent && button.BorderThickness == new Thickness(1) && button.BorderBrush != null,
                "Enabled TTS toggle has no visible latched On state.");
            state = false;
            Update();
            Check(ReferenceEquals(button, speakerProperty.GetValue(integration)) && button.IsChecked == false && callbacks == 0 && AutomationProperties.GetName(button) == "Automatic read-aloud off",
                "Stable toolbar failed to synchronize state or saved during refresh.");
            Check(button.Background == Brushes.Transparent && button.BorderThickness == new Thickness(0),
                "TTS Off retained its On highlight.");
            button.IsChecked = true;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            Check(state && callbacks == 1 && button.IsChecked == true, "Speaker click did not pass its desired state exactly once.");
            button.IsChecked = false;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            Check(!state && callbacks == 2 && button.IsChecked == false, "Speaker Off click did not pass its desired state exactly once.");
            state = true;
            refreshSpeaker.Invoke(integration, null);
            Check(button.IsChecked == true && callbacks == 2, "Explicit state refresh saved settings or lost state.");
            var peer = UIElementAutomationPeer.CreatePeerForElement(button);
            var toggle = peer.GetPattern(PatternInterface.Toggle) as IToggleProvider;
            Check(toggle != null && toggle.ToggleState == ToggleState.On, "TTS lacks an authoritative automation toggle state.");
            toggle.Toggle();
            Check(!state && callbacks == 3 && !button.IsChecked.Value && toggle.ToggleState == ToggleState.Off &&
                button.Background == Brushes.Transparent && button.BorderThickness == new Thickness(0),
                "Automation TTS Off did not save once or clear its checked appearance.");
            toggle.Toggle();
            Check(state && callbacks == 4 && button.IsChecked == true && toggle.ToggleState == ToggleState.On &&
                button.Background != Brushes.Transparent && button.BorderThickness == new Thickness(1),
                "Automation TTS On did not save once or latch its checked appearance.");
            failSave = true;
            button.IsChecked = false;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            Check(state && callbacks == 5 && button.IsChecked == true && button.BorderThickness == new Thickness(1) &&
                button.Background != Brushes.Transparent && errors.Count == 1 && errors[0] is IOException,
                "Failed Speaker persistence left a false displayed/visual state or hid the error.");
            failSave = false;
            failRead = true;
            refreshSpeaker.Invoke(integration, null);
            Check(!button.IsEnabled && button.IsChecked == false && button.Foreground == Brushes.Gray && errors.Count == 2 && AutomationProperties.GetName(button) == "Automatic read-aloud unavailable", "Failed state provider did not fail closed with disabled theme and a visible explanation.");
            Check(button.Background == Brushes.Transparent && button.BorderThickness == new Thickness(0) && ttsPath.Stroke == Brushes.Gray,
                "Unavailable TTS retained a latched state or stale enabled icon colour.");
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            Check(callbacks == 5, "Disabled Speaker invoked the save callback.");
            failRead = false;
            refreshSpeaker.Invoke(integration, null);
            Check(button.IsEnabled && button.IsChecked == true && button.Foreground == Brushes.Black && callbacks == 5,
                "Speaker did not recover current state/theme after state-provider failure.");
            ((Button)((StackPanel)toolbar.Child).Children[2]).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Check(settings == 1, "Opt-in Speaker displaced the Settings callback.");

            host.Children.Remove(picker);
            Update();
            Check(speakerProperty.GetValue(integration) == null && FindToolbar(host) == null, "Detach retained Speaker reference or toolbar.");
            button.IsChecked = false;
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, button));
            Check(callbacks == 5 && state, "Detached Speaker invoked a stale callback.");
            picker = new HarnessToolPicker();
            host.Children.Add(picker);
            Update();
            var recreated = (ToggleButton)speakerProperty.GetValue(integration);
            Check(!ReferenceEquals(button, recreated) && recreated.IsEnabled && recreated.IsChecked == true && callbacks == 5,
                "Toolbar recreation did not restore Speaker silently.");
            integration.Dispose();
            recreated.IsChecked = false;
            recreated.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, recreated));
            refreshSpeaker.Invoke(integration, null);
            Check(callbacks == 5 && speakerProperty.GetValue(integration) == null && FindToolbar(host) == null,
                "Disposed Speaker saved state or retained controls.");
        }
        finally
        {
            if (integration != null) integration.Dispose();
            window.Close();
        }
    }

    private static void VerifyTabNavigation(Type type, Action<FrameworkElement> configureTheme)
    {
        const BindingFlags members = BindingFlags.Instance | BindingFlags.NonPublic;
        ConstructorInfo constructor = type.GetConstructor(members, null,
            new[] { typeof(Action<FrameworkElement>), typeof(Action<string>), typeof(Action<Exception>) }, null);
        MethodInfo refresh = type.GetMethod("Refresh", members);
        var errors = new List<Exception>();
        var host = new StackPanel { Orientation = Orientation.Horizontal };
        var before = new Button { Content = "Before" };
        var picker = new HarnessToolPicker();
        var native = (Button)picker.Content;
        var after = new Button { Content = "After" };
        KeyboardNavigation.SetTabIndex(before, 10);
        KeyboardNavigation.SetTabIndex(native, 20);
        KeyboardNavigation.SetTabIndex(after, 30);
        var wrapper = new Grid();
        wrapper.Children.Add(picker);
        host.Children.Add(before);
        host.Children.Add(wrapper);
        host.Children.Add(after);
        var window = TestWindow(host);
        IDisposable integration = null;
        try
        {
            window.Show();
            integration = (IDisposable)constructor.Invoke(new object[] {
                configureTheme, new Action<string>(_ => { }), new Action<Exception>(errors.Add) });
            void Update()
            {
                refresh.Invoke(integration, new object[] { new[] { window } });
                Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
            }
            Update();
            Border toolbar = FindToolbar(host);
            var buttons = ((StackPanel)toolbar.Child).Children.Cast<ButtonBase>().ToArray();
            foreach (ButtonBase button in buttons) button.IsEnabled = true;
            DependencyObject firstTarget = TabTarget(window, before, FocusNavigationDirection.Next);
            Check(firstTarget == buttons[0],
                "Forward Tab skipped the voice group at its native toolbar position: group index=" +
                KeyboardNavigation.GetTabIndex(toolbar) + ", picker index=" + KeyboardNavigation.GetTabIndex(picker) +
                ", picker focusable=" + picker.Focusable + ", target=" + firstTarget + ".");
            Check(TabTarget(window, buttons[0], FocusNavigationDirection.Next) == buttons[1] &&
                TabTarget(window, buttons[1], FocusNavigationDirection.Next) == buttons[2],
                "Forward Tab does not visit Mic, TTS and Settings consecutively.");
            Check(TabTarget(window, buttons[2], FocusNavigationDirection.Next) == native,
                "Tab did not leave Settings for the adjacent native picker.");
            Check(TabTarget(window, native, FocusNavigationDirection.Previous) == buttons[2] &&
                TabTarget(window, buttons[2], FocusNavigationDirection.Previous) == buttons[1] &&
                TabTarget(window, buttons[1], FocusNavigationDirection.Previous) == buttons[0] &&
                TabTarget(window, buttons[0], FocusNavigationDirection.Previous) == before,
                "Reverse Tab does not traverse the voice group and leave it in visual order.");
            Check(!toolbar.Focusable && !KeyboardNavigation.GetIsTabStop(toolbar) &&
                KeyboardNavigation.GetTabNavigation(toolbar) == KeyboardNavigationMode.Local,
                "Toolbar introduces a container stop or does not isolate its local button indices.");
            for (int i = 0; i < buttons.Length; i++)
                Check(KeyboardNavigation.GetTabIndex(buttons[i]) == i && KeyboardNavigation.GetIsTabStop(buttons[i]),
                    "Voice button lacks its explicit local tab index/stop.");
            Check(KeyboardNavigation.GetTabIndex(before) == 10 && KeyboardNavigation.GetTabIndex(native) == 20 &&
                KeyboardNavigation.GetTabIndex(after) == 30 && KeyboardNavigation.GetTabIndex(wrapper) == int.MaxValue,
                "Voice navigation changed a native control or wrapper tab index.");
            buttons[0].IsEnabled = false;
            Check(TabTarget(window, before, FocusNavigationDirection.Next) == buttons[1],
                "Disabled Mic was not skipped.");
            buttons[1].IsEnabled = false;
            Check(TabTarget(window, before, FocusNavigationDirection.Next) == buttons[2],
                "Disabled TTS was not skipped.");
            buttons[2].IsEnabled = false;
            Check(TabTarget(window, before, FocusNavigationDirection.Next) == native,
                "An entirely disabled voice group trapped Tab or introduced a phantom stop.");
            foreach (ButtonBase button in buttons) button.IsEnabled = true;
            KeyboardNavigation.SetTabIndex(native, 25);
            Update();
            Check(ReferenceEquals(FindToolbar(host), toolbar) && KeyboardNavigation.GetTabIndex(toolbar) == 25 &&
                TabTarget(window, before, FocusNavigationDirection.Next) == buttons[0] &&
                TabTarget(window, buttons[2], FocusNavigationDirection.Next) == native,
                "A changed native index replaced the toolbar or left stale voice navigation.");
            host.Children.Remove(wrapper);
            Update();
            KeyboardNavigation.SetTabIndex(native, 15);
            host.Children.Insert(1, wrapper);
            Update();
            Border recreated = FindToolbar(host);
            var recreatedButtons = ((StackPanel)recreated.Child).Children.Cast<ButtonBase>().ToArray();
            foreach (ButtonBase button in recreatedButtons) button.IsEnabled = true;
            Check(!ReferenceEquals(recreated, toolbar) && KeyboardNavigation.GetTabIndex(recreated) == 15 &&
                TabTarget(window, before, FocusNavigationDirection.Next) == recreatedButtons[0],
                "Recreated toolbar did not recover its current native tab slot.");
            KeyboardNavigation.SetTabIndex(native, 16);
            Dispatcher.CurrentDispatcher.Invoke(new Action(delegate { }), DispatcherPriority.ApplicationIdle);
            Check(KeyboardNavigation.GetTabIndex(recreated) == 16,
                "Native index binding did not update without a toolbar refresh.");
            KeyboardNavigation.SetTabNavigation(wrapper, KeyboardNavigationMode.Local);
            KeyboardNavigation.SetTabIndex(wrapper, 18);
            KeyboardNavigation.SetTabIndex(native, 0);
            Update();
            Check(ReferenceEquals(FindToolbar(host), recreated) && KeyboardNavigation.GetTabIndex(recreated) == 18 &&
                KeyboardNavigation.GetTabIndex(wrapper) == 18 && KeyboardNavigation.GetTabIndex(native) == 0 &&
                TabTarget(window, before, FocusNavigationDirection.Next) == recreatedButtons[0] &&
                TabTarget(window, native, FocusNavigationDirection.Previous) == recreatedButtons[2],
                "Native local indices escaped their navigation group or changed its tab slot.");
            KeyboardNavigation.SetTabNavigation(wrapper, KeyboardNavigationMode.Continue);
            KeyboardNavigation.SetTabIndex(wrapper, int.MaxValue);
            KeyboardNavigation.SetTabIndex(native, 15);
            var excluded = new Grid();
            KeyboardNavigation.SetTabNavigation(excluded, KeyboardNavigationMode.None);
            var excludedButton = new Button { Content = "Excluded" };
            KeyboardNavigation.SetTabIndex(excludedButton, 0);
            excluded.Children.Add(excludedButton);
            native.Content = excluded;
            Update();
            Check(ReferenceEquals(FindToolbar(host), recreated) && KeyboardNavigation.GetTabIndex(recreated) == 15 &&
                KeyboardNavigation.GetTabNavigation(excluded) == KeyboardNavigationMode.None &&
                KeyboardNavigation.GetTabIndex(excludedButton) == 0 &&
                TabTarget(window, before, FocusNavigationDirection.Next) == recreatedButtons[0] &&
                TabTarget(window, recreatedButtons[2], FocusNavigationDirection.Next) == native,
                "A native None subtree changed the voice slot or became a tab target.");
            Check(errors.Count == 0, "Tab-order lifecycle reported an unexpected error.");
        }
        finally
        {
            if (integration != null) integration.Dispose();
            window.Close();
        }
    }

    private static DependencyObject TabTarget(Window window, UIElement from, FocusNavigationDirection direction)
    {
        DependencyObject target = null;
        IInputElement previousFocus = Keyboard.FocusedElement;
        KeyboardFocusChangedEventHandler cancelFocus = (sender, args) =>
        {
            if (target == null) target = args.NewFocus as DependencyObject;
            args.Handled = true;
        };
        // Cancel the public focus preview to query WPF navigation without activating the fixture window.
        window.PreviewGotKeyboardFocus += cancelFocus;
        try
        {
            Check(!from.MoveFocus(new TraversalRequest(direction)) && Keyboard.FocusedElement == previousFocus && !window.IsActive,
                "Tab probe transferred focus or activated its off-screen fixture.");
            Check(target != null, "WPF tab navigation did not expose a candidate.");
            return target;
        }
        finally { window.PreviewGotKeyboardFocus -= cancelFocus; }
    }

    private static Border FindToolbar(Panel host)
    {
        return host.Children.OfType<Border>().SingleOrDefault(child => AutomationProperties.GetAutomationId(child) == ToolbarId);
    }

    private static Window TestWindow(UIElement content)
    {
        return new Window
        {
            Content = content, Left = -10000, Top = -10000, Width = 400, Height = 100,
            ShowActivated = false, ShowInTaskbar = false, Title = "Toolbar regression test"
        };
    }

    private static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class HarnessToolPicker : ContentControl
    {
        internal HarnessToolPicker() { Content = new Button { Content = "Customize AI" }; }
    }
}