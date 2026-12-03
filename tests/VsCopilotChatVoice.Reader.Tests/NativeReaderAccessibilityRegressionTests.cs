using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Rectangle = System.Windows.Shapes.Rectangle;
using FakeBackend = ReaderPlaybackRegressionTests.FakeBackend;
using static ReaderPlaybackRegressionTests;

// Actual-DLL properties and dispatcher behavior only: no window, speech worker, VS, or personal preferences.
internal static class NativeReaderAccessibilityRegressionTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string Detailed = "[{\"id\":\"a\",\"kind\":\"paragraph\",\"text\":\"Alpha beta gamma. Next sentence.\"}," +
        "{\"id\":\"b\",\"kind\":\"step\",\"text\":\"First line. Next line.\",\"number\":2}]";
    private static Assembly assembly;
    private static Type viewType, runtimeType;
    private static string directory;
    private static int assertions;

    internal static int Run(string assemblyPath)
    {
        SynchronizationContext original = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        AppDomain.CurrentDomain.AssemblyResolve += NativeReaderRegressionTests.ResolveSdk;
        object oldAppearance = null;
        directory = Path.Combine(Environment.CurrentDirectory, ".native-reader-accessibility-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            assembly = Assembly.LoadFrom(Path.GetFullPath(assemblyPath));
            viewType = assembly.GetType("VsCopilotChatVoice.VisualStudio.NativeReaderView", true);
            runtimeType = assembly.GetType("VsCopilotChatVoice.VisualStudio.VoiceRuntimeSettings", true);
            oldAppearance = runtimeType.GetProperty("Appearance", Static).GetValue(null);
            InitializeSeam(assembly);
            int failures = 0;
            foreach (Action test in new Action[] { ThemeContrast, HeaderTabOrder, ProgressAnnouncements })
            {
                try { test(); }
                catch (Exception ex) { failures++; Console.Error.WriteLine("FAIL " + test.Method.Name + ": " + ex); }
            }
            if (failures != 0) return 1;
            Console.WriteLine("PASS: actual-DLL native reader accessibility checks, " + assertions +
                " assertions (offline WPF; live screen-reader/VS acceptance unverified)");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
        finally
        {
            if (oldAppearance != null) runtimeType.GetMethod("SetAppearance", Static).Invoke(null, new[] { oldAppearance });
            Settle();
            AppDomain.CurrentDomain.AssemblyResolve -= NativeReaderRegressionTests.ResolveSdk;
            SynchronizationContext.SetSynchronizationContext(original);
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    private static void Check(bool value, string description)
    { assertions++; if (!value) throw new InvalidOperationException(description); }
    private static object Get(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);
    private static T Field<T>(object target, string name) => (T)viewType.GetField(name, Members).GetValue(target);
    private static object Call(object target, string name, params object[] args) => viewType.GetMethod(name, Members).Invoke(target, args);
    private static void Appearance(int theme)
    {
        object value = Activator.CreateInstance(assembly.GetType("VsCopilotChatVoice.VisualStudio.VoiceAppearanceSettings", true),
            Members, null, new object[] { theme, 13d }, null);
        runtimeType.GetMethod("SetAppearance", Static).Invoke(null, new[] { value });
        Settle();
    }
    private static AutomationPeer Peer(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element);
    private static void AccessibleText(TextBlock element, string id, AutomationLiveSetting live)
    {
        Check(Peer(element).GetName() == element.Text, id + " accessible Name differs from displayed text.");
        Check(AutomationProperties.GetAutomationId(element) == id, id + " automation ID changed.");
        Check(Peer(element).GetLiveSetting() == live, id + " live setting is incorrect.");
    }
    private static bool SameColor(Brush left, Brush right) => left is SolidColorBrush a && right is SolidColorBrush b && a.Color == b.Color;

    private sealed class Fixture : IDisposable
    {
        internal readonly FakeBackend Backend;
        internal readonly UserControl View;
        internal readonly string Path;
        internal readonly System.Collections.Generic.List<Task> Observed = new System.Collections.Generic.List<Task>();
        internal Fixture(string preference = null, string path = null, FakeBackend backend = null, bool withReceipts = false)
        {
            Path = path ?? System.IO.Path.Combine(directory, Guid.NewGuid().ToString("N") + ".txt");
            if (preference != null) File.WriteAllText(Path, preference);
            Backend = backend ?? new FakeBackend();
            View = (UserControl)Activator.CreateInstance(viewType, Members, null,
                new object[] { Backend.Proxy, Path, Detailed, null, new Action(() => { }), new Action<Task>(Observed.Add) }, null);
            if (withReceipts)
                foreach (object segment in Field<System.Collections.IEnumerable>(View, "detailed"))
                    Call(View, "AddReceipt", segment, new DateTimeOffset(2020, 2, 3, 4, 5, 6, TimeSpan.Zero));
            Call(View, "SetFrameAvailable", true, null);
        }
        internal RichTextBox Reader => Field<RichTextBox>(View, "reader");
        internal TextBlock Status => Field<TextBlock>(View, "status");
        internal TextBlock Progress => Field<TextBlock>(View, "sectionProgress");
        internal void Theme(bool highContrast) { Call(View, "ApplyTheme", highContrast); Call(View, "Refresh"); }
        internal void Start() => Await((Task)Call(View, "TogglePlaybackAsync"));
        public void Dispose() { ((IDisposable)View).Dispose(); Settle(); }
    }

    private static Rectangle FocusRectangle(Fixture f)
    {
        var probe = new Control { Style = f.Reader.FocusVisualStyle, Width = 30, Height = 20 };
        var bottom = (StackPanel)f.Status.Parent;
        bottom.Children.Add(probe);
        try
        {
            probe.ApplyTemplate();
            f.View.Measure(new Size(650, 650)); f.View.Arrange(new Rect(0, 0, 650, 650)); f.View.UpdateLayout();
            return (Rectangle)VisualTreeHelper.GetChild(probe, 0);
        }
        finally { bottom.Children.Remove(probe); }
    }

    private static void ThemeContrast()
    {
        Appearance(0);
        using (var f = new Fixture(withReceipts: true))
        {
            Field<TextBlock>(f.View, "preferenceNotice").Text = "Isolated voice settings warning.";
            object vsText = Get(f.View, "TextKey");
            object vsBackground = Get(f.View, "BackgroundKey");
            f.View.Resources[vsText] = Brushes.White;
            f.View.Resources[vsBackground] = Brushes.Black;
            Call(f.View, "SetFrameAvailable", false, "Isolated frame warning.");
            foreach (int theme in new[] { 1, 2 })
            {
                // Deliberately choose VS brushes that conflict with the forced reader palette.
                f.View.Resources[vsText] = theme == 1 ? Brushes.White : Brushes.Black;
                Appearance(theme); f.Theme(false);
                Brush expected = theme == 1 ? Brushes.Black : new SolidColorBrush(Color.FromRgb(240, 240, 240));
                Check(SameColor(f.View.Foreground, expected) && SameColor(f.Reader.Foreground, expected), "Forced reader foreground is inconsistent.");
                Check(SameColor(f.Status.Foreground, expected), "Forced theme status still uses contrasting VS foreground.");
                Check(SameColor(Field<TextBlock>(f.View, "extensionVersion").Foreground, expected), "Reader version does not follow the forced reader theme.");
                Paragraph[] receipts = f.Reader.Document.Blocks.OfType<Paragraph>()
                    .Where(p => AutomationProperties.GetAutomationId(p).StartsWith("NativeReaderSectionReceivedAt-", StringComparison.Ordinal)).ToArray();
                Check(receipts.Length == 2 && receipts.All(p => p.FontStyle == FontStyles.Italic && p.FontSize == 11 && !p.Focusable &&
                    AutomationProperties.GetLiveSetting(p) == AutomationLiveSetting.Off &&
                    p.Inlines.OfType<Run>().All(r => SameColor(r.Foreground, expected))),
                    "Section receipts lost their distinct style, forced-theme contrast or passive accessibility.");
                foreach (string field in new[] { "preferenceNotice", "frameNotice" })
                {
                    TextBlock notice = Field<TextBlock>(f.View, field);
                    Check(notice.Visibility == Visibility.Visible && SameColor(notice.Foreground, expected), "Forced theme warning contrast is wrong: " + field);
                }
                Rectangle focus = FocusRectangle(f);
                Check(SameColor(focus.Stroke, expected), "Forced theme focus stroke still uses VS foreground.");
                AccessibleText(f.Status, "NativeReaderStatus", AutomationLiveSetting.Polite);
                AccessibleText(Field<TextBlock>(f.View, "preferenceNotice"), "NativeReaderPreferenceNotice", AutomationLiveSetting.Polite);
                AccessibleText(Field<TextBlock>(f.View, "frameNotice"), "NativeReaderFrameNotice", AutomationLiveSetting.Polite);
                f.Theme(true);
                Check(SameColor(f.View.Foreground, SystemColors.WindowTextBrush) && SameColor(f.Status.Foreground, SystemColors.WindowTextBrush),
                    "High Contrast must override a forced theme.");
                Check(SameColor(Field<TextBlock>(f.View, "extensionVersion").Foreground, SystemColors.WindowTextBrush), "Reader version ignores High Contrast.");
                Check(receipts.All(p => p.Inlines.OfType<Run>().All(r => SameColor(r.Foreground, SystemColors.WindowTextBrush))),
                    "Section receipt text ignores High Contrast.");
                Check(SameColor(Field<TextBlock>(f.View, "preferenceNotice").Foreground, SystemColors.WindowTextBrush) &&
                    SameColor(FocusRectangle(f).Stroke, SystemColors.WindowTextBrush), "High Contrast warning/focus resources changed.");
                f.Theme(false);
                Check(SameColor(f.Status.Foreground, expected), "Leaving High Contrast lost forced status contrast.");
            }
            foreach (int theme in new[] { 0, 3 })
            {
                Appearance(theme); f.Theme(false);
                f.View.Resources[vsText] = Brushes.DarkGreen; Settle();
                Check(SameColor(f.Status.Foreground, Brushes.DarkGreen) && SameColor(Field<TextBlock>(f.View, "preferenceNotice").Foreground, Brushes.DarkGreen),
                    "VS/system-theme dynamic text resources stopped updating.");
                Check(SameColor(FocusRectangle(f).Stroke, Brushes.DarkGreen), "VS/system-theme focus foreground stopped updating.");
                f.View.Resources[vsText] = Brushes.DarkRed; Settle();
                Check(SameColor(f.Status.Foreground, Brushes.DarkRed), "VS theme change froze status foreground.");
            }
        }
        foreach (int theme in new[] { 1, 2 })
        {
            Appearance(theme);
            using (var f = new Fixture(backend: new FakeBackend { HoldLaunch = true }))
            {
                f.Theme(false);
                Task start = (Task)Call(f.View, "TogglePlaybackAsync");
                f.Backend.Launches[0].Fail(new IOException("Isolated speech failure.")); Await(start);
                Check(f.Status.Text.Contains("Speech could not start") && SameColor(f.Status.Foreground, f.View.Foreground),
                    "Operational-error status bypasses forced theme contrast.");
            }
        }
        Appearance(0);
    }

    private static void HeaderTabOrder()
    {
        using (var f = new Fixture())
        {
            Button follow = Field<Button>(f.View, "follow");
            var header = (DockPanel)follow.Parent;
            Button close = header.Children.OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "NativeReaderClose");
            Button settings = header.Children.OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "NativeReaderSettings");
            f.View.Measure(new Size(650, 650)); f.View.Arrange(new Rect(0, 0, 650, 650)); f.View.UpdateLayout();
            double X(Button button) => button.TransformToAncestor(header).Transform(new Point()).X;
            Check(header.LastChildFill && DockPanel.GetDock(settings) == Dock.Right && DockPanel.GetDock(follow) == Dock.Right &&
                DockPanel.GetDock(close) == Dock.Right, "Header no longer uses the verified right-docked layout.");
            Check(X(settings) < X(follow) && X(follow) < X(close), "Actual DockPanel visual order must remain Settings, Follow, Close.");
            Check(KeyboardNavigation.GetTabIndex(settings) < KeyboardNavigation.GetTabIndex(follow) &&
                KeyboardNavigation.GetTabIndex(follow) < KeyboardNavigation.GetTabIndex(close), "Header tab order disagrees with actual right-docked visual order.");
            Check(new[] { settings, follow, close }.All(button => button.Focusable && KeyboardNavigation.GetIsTabStop(button)),
                "A header control was removed from keyboard navigation.");
            Check(KeyboardNavigation.GetTabNavigation(f.View) == KeyboardNavigationMode.Continue,
                "Reader tab scope no longer permits navigation to continue outside the reader.");
            AccessibleText(Field<TextBlock>(f.View, "extensionVersion"), "NativeReaderExtensionVersion", AutomationLiveSetting.Off);
        }
    }

    private static void ProgressAnnouncements()
    {
        using (var f = new Fixture())
        {
            AccessibleText(f.Status, "NativeReaderStatus", AutomationLiveSetting.Polite);
            AccessibleText(f.Progress, "NativeReaderSectionProgress", AutomationLiveSetting.Off);
            Check(f.Progress.Text == "Section 1 of 2." && !f.Status.Text.Contains("section"), "Section progress remains part of live status.");
            f.Start();
            string speaking = Peer(f.Status).GetName();
            Check(speaking.Contains("Speaking"), "Speaking state is not announced.");
            int changes = 0;
            DependencyPropertyDescriptor name = DependencyPropertyDescriptor.FromProperty(AutomationProperties.NameProperty, typeof(TextBlock));
            var announcements = new System.Collections.Generic.List<string>();
            EventHandler changed = (s, e) => { changes++; announcements.Add(Peer(f.Status).GetName()); };
            name.AddValueChanged(f.Status, changed);
            try
            {
                f.Backend.Latest.ProgressAt(6); Settle(); f.Backend.Latest.ProgressAt(11); Settle();
                Check(changes == 0, "Word-only progress changes the polite status announcement.");
                f.Backend.Latest.Finish(); Settle();
                Check(f.Progress.Text == "Section 2 of 2.", "Section advance is no longer visually accurate.");
                Check(Peer(f.Status).GetName() == speaking && announcements.All(value => !value.Contains("section")),
                    "Section counters leak into live status; existing Starting/Speaking transitions must remain intact.");
                AccessibleText(f.Progress, "NativeReaderSectionProgress", AutomationLiveSetting.Off);
                Call(f.View, "SetFollowing", false); Settle();
                Check(changes > 0 && Peer(f.Status).GetName().Contains("suspended"), "Meaningful Follow changes are not announced.");
                f.Backend.Latest.Finish(); Settle();
                Check(Peer(f.Status).GetName().Contains("Finished"), "Meaningful completion is not announced.");
            }
            finally { name.RemoveValueChanged(f.Status, changed); }
            Call(f.View, "SetFollowing", true); Settle();
            f.Start(); f.Start();
            int launches = f.Backend.Launches.Count;
            Check(Get(Get(f.View, "Controller"), "Phase").ToString() == "Paused" && f.Status.Text.Contains("Paused") &&
                f.Progress.Text == "Section 1 of 2.", "Restart then pause no longer leaves the reader paused at section 1.");
            changes = 0;
            name.AddValueChanged(f.Status, changed);
            try
            {
                foreach (Key key in new[] { Key.End, Key.Home, Key.Right, Key.Left, Key.Down, Key.Up })
                {
                    Check((bool)Call(f.View, "TryHandleKey", key, f.Reader, false, false, ModifierKeys.None), "Reader navigation key stopped being handled: " + key);
                    Settle();
                    if (key == Key.End || key == Key.Down)
                        Check(f.Progress.Text == "Section 2 of 2.", "Paused keyboard section progress did not advance.");
                }
                Check(changes == 0, "Counter-only paused navigation changes the polite status announcement. " + string.Join(" / ", announcements));
            }
            finally { name.RemoveValueChanged(f.Status, changed); }
            Check(f.Progress.Text == "Section 1 of 2." && f.Backend.Launches.Count == launches, "Paused keyboard navigation lost progress or started speech.");
            AccessibleText(Field<TextBlock>(f.View, "preferenceNotice"), "NativeReaderPreferenceNotice", AutomationLiveSetting.Polite);
        }
    }
}