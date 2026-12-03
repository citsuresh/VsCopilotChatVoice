#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Expression = System.Linq.Expressions.Expression;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using VsCopilotChatVoice.Settings;

internal static class SettingsRegressionTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static int assertions;

    private static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void VerifyMicModeEditor(Context c)
    {
        if (c.Dll == null) return;
        using var f = new Fixture();
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        object? editor = null;
        try
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            object store = c.Store(f.Root, f.Legacy), window = c.Values(volume: 35);
            string solution = @"C:\Examples\MicEditor\Workspace.slnx";
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(rate: 5, holdKey: 1, micMode: 1), "Rate", "HoldKey", "MicMode"));
            string globalBefore = File.ReadAllText(f.Global);
            int notifications = 0, windowWrites = 0;
            var errors = new List<Exception>();
            Type valuesType = window.GetType();
            Func<object> getWindow = () => window;
            Delegate provider = Expression.Lambda(typeof(Func<>).MakeGenericType(valuesType),
                Expression.Convert(Expression.Invoke(Expression.Constant(getWindow)), valuesType)).Compile();
            Action<object> setWindow = value => { window = value; windowWrites++; };
            Delegate setter = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(valuesType), setWindow.Target, setWindow.Method);
            Type editorType = Assembly.LoadFrom(c.Dll).GetType("VsCopilotChatVoice.VisualStudio.SettingsView", true)!;
            editor = Invoke(editorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(), null,
                store, solution, Path.Combine(f.Root, "unused-worker.exe"), provider, setter,
                new Action(() => notifications++), new Action<Exception>(errors.Add))!;
            var scope = EditorField<ComboBox>(editor, "scope");
            var mode = EditorField<ComboBox>(editor, "micMode");
            var rate = EditorField<Slider>(editor, "rate");
            var timer = EditorField<DispatcherTimer>(editor, "saveTimer");
            Check(scope.SelectedIndex == 1 && mode.SelectedIndex == 0 && mode.Items.Count == 3 && mode.IsEnabled &&
                mode.Items[0].ToString()!.Contains("Hold-to-talk") && AutomationProperties.GetName(mode) == "Mic recording mode",
                "Mic editor lost initial scope, inherited mode or accessibility.");
            Check(notifications == 0 && !timer.IsEnabled && errors.Count == 0, "Loading Mic editor saved or notified.");
            mode.SelectedIndex = 1;
            object saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<object>(saved, "MicMode").ToString() == "Toggle" && notifications == 1, "Explicit default Mic mode did not save immediately.");
            foreach (string name in Enum.GetNames(typeof(VoiceSetting)).Where(name => name != "MicMode"))
                Check(Context.Value<object?>(saved, name) == null, "Mic selection wrote unrelated inherited field: " + name);
            Check(File.ReadAllText(f.Global) == globalBefore && EditorField<object?>(editor, "previewHost") == null && !timer.IsEnabled,
                "Mic save changed Global, started speech or scheduled sliders.");
            rate.Value = 7;
            mode.SelectedIndex = 2;
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<object>(saved, "MicMode").ToString() == "Hold" && Context.Value<int?>(saved, "Rate") == null && timer.IsEnabled && rate.Value == 7,
                "Immediate Mic save consumed pending sliders.");
            mode.SelectedIndex = 0;
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<int?>(saved, "Rate") == 7 && Context.Value<object?>(saved, "MicMode") == null && !timer.IsEnabled,
                "Debounced save resurrected the cleared Mic override.");
            mode.SelectedIndex = 1;
            ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
            Check(Context.Value<object?>(c.Call(store, "ReadSolution", solution), "MicMode") == null && mode.SelectedIndex == 0,
                "Solution Reset failed to clear Mic mode.");
            scope.SelectedIndex = 2;
            string solutionBefore = File.ReadAllText(Path.Combine(f.Root, "solution-" + c.Key(solution) + ".xml"));
            Check(mode.IsEnabled && mode.SelectedIndex == 0 && mode.Items[0].ToString()!.Contains("Hold-to-talk"), "Temporary Window Mic selector did not inherit.");
            mode.SelectedIndex = 1;
            Check(windowWrites == 1 && Property<object>(window, "MicMode").ToString() == "Toggle" && Property<int?>(window, "Volume") == 35,
                "Window Mic save lost unrelated window overrides.");
            Check(File.ReadAllText(f.Global) == globalBefore && File.ReadAllText(Path.Combine(f.Root, "solution-" + c.Key(solution) + ".xml")) == solutionBefore,
                "Window Mic save wrote durable settings.");
            mode.SelectedIndex = 0;
            Check(windowWrites == 2 && Property<object?>(window, "MicMode") == null && Property<int?>(window, "Volume") == 35, "Window Mic inheritance reset lost volume.");
            mode.SelectedIndex = 1;
            ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
            Check(Property<object?>(window, "MicMode") == null && mode.SelectedIndex == 0, "Window Reset retained Mic override.");
            scope.SelectedIndex = 0;
            Check(mode.SelectedIndex == 2 && mode.Items[0].ToString()!.Contains("Click-to-toggle (default)"), "Global editor lost default/selected Mic mode.");
            mode.SelectedIndex = 1;
            string beforeFailure = File.ReadAllText(f.Global);
            int before = notifications;
            using (var held = new FileStream(f.Global + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None)) mode.SelectedIndex = 2;
            Check(errors.Count == 1 && errors[0] is TimeoutException && notifications == before && File.ReadAllText(f.Global) == beforeFailure &&
                EditorField<TextBlock>(editor, "status").Text.StartsWith("Mic recording mode was not saved:", StringComparison.Ordinal),
                "Failed Mic save changed data, notified or hid the failure.");
            Check(Property<object>(EditorField<object>(editor, "loadedOverrides"), "MicMode").ToString() == "Toggle", "Failed Mic save changed loaded snapshot.");
            mode.SelectedIndex = 0;
            Check(Context.Value<object?>(c.Call(store, "ReadGlobal"), "MicMode") == null && Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 5 &&
                Context.Value<object>(c.Call(store, "ReadGlobal"), "HoldKey").ToString() == "RightCtrl", "Global Mic inheritance reset discarded speech/Ctrl settings.");
            mode.SelectedIndex = 2;
            ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
            Check(Context.Value<object?>(c.Call(store, "ReadGlobal"), "MicMode") == null && mode.SelectedIndex == 0 &&
                mode.Items[0].ToString()!.Contains("Click-to-toggle (default)"), "Global Reset failed to restore Toggle inheritance.");
            ((IDisposable)editor).Dispose();
            string afterClose = File.ReadAllText(f.Global);
            before = notifications;
            mode.SelectedIndex = 2;
            Check(notifications == before && File.ReadAllText(f.Global) == afterClose && File.ReadAllText(f.Legacy) == "Concise",
                "Disposed Mic editor saved or altered remembered reading mode.");
        }
        finally
        {
            try { if (editor is IDisposable disposable) disposable.Dispose(); }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolve;
                SynchronizationContext.SetSynchronizationContext(originalContext);
            }
        }
    }

    // Tab/Shift+Tab must follow the visual layout: scope, Voice -> Preview -> Stop, the sections in order, Reset last.
    private static void VerifyTabOrderEditor(Context c)
    {
        if (c.Dll == null) return;
        using var f = new Fixture();
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        object? editor = null;
        Window? window = null;
        try
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            object store = c.Store(f.Root, f.Legacy), values = c.Values(volume: 35);
            Type valuesType = values.GetType();
            Func<object> getWindow = () => values;
            Delegate provider = Expression.Lambda(typeof(Func<>).MakeGenericType(valuesType),
                Expression.Convert(Expression.Invoke(Expression.Constant(getWindow)), valuesType)).Compile();
            Action<object> setWindow = value => values = value;
            Delegate setter = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(valuesType), setWindow.Target, setWindow.Method);
            Type editorType = Assembly.LoadFrom(c.Dll).GetType("VsCopilotChatVoice.VisualStudio.SettingsView", true)!;
            editor = Invoke(editorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(), null,
                store, @"C:\Examples\TabOrder\Workspace.slnx", Path.Combine(f.Root, "unused-worker.exe"), provider, setter,
                new Action(() => { }), new Action<Exception>(error => throw error))!;
            var root = (Grid)((UserControl)editor).Content;
            var versionHeader = root.Children.OfType<TextBlock>().Single();
            string expectedVersion = Version.Parse(FileVersionInfo.GetVersionInfo(c.Dll).FileVersion!).ToString(3);
            Check(versionHeader.Text == "VS Copilot Chat Voice " + expectedVersion &&
                AutomationProperties.GetName(versionHeader) == versionHeader.Text &&
                AutomationProperties.GetAutomationId(versionHeader) == "VoiceSettingsExtensionVersion",
                "Settings must expose the actual extension version, not CLR version or build hash, as accessible text.");
            Check(Grid.GetRow(versionHeader) == 0 && root.RowDefinitions[0].Height.IsAuto &&
                Grid.GetRow(root.Children.OfType<ScrollViewer>().Single()) == 1 &&
                Grid.GetRow(root.Children.OfType<Border>().Single()) == 2 && !versionHeader.Focusable &&
                versionHeader.TextWrapping == TextWrapping.Wrap,
                "Version header must stay above the scrolling Settings form, wrap and preserve keyboard order.");
            // Every focusable Settings control type must draw its own keyboard-focus cue (the styles disable WPF's default
            // focus rectangle), otherwise a keyboard user cannot see which control has focus.
            var resources = ((FrameworkElement)editor).Resources;
            foreach (Type controlType in new[] { typeof(Button), typeof(ComboBox), typeof(CheckBox), typeof(Slider), typeof(TextBox) })
            {
                Style? style = resources[controlType] as Style;
                Check(style != null, "Settings has no themed style for " + controlType.Name + ", so its focus cue is the unthemed default.");
                var template = style!.Setters.OfType<Setter>().Where(s => s.Property == Control.TemplateProperty).Select(s => s.Value).OfType<ControlTemplate>().SingleOrDefault();
                Check(template != null && template.Triggers.OfType<Trigger>().Any(t => t.Property == UIElement.IsKeyboardFocusedProperty && t.Value is bool b && b && t.Setters.Count > 0),
                    controlType.Name + " template draws no visible keyboard-focus cue.");
            }
            string[] visualOrder =
            {
                "scope", "voice", "preview", "stop", "rate", "volume", "speaker", "showReader", "queuePolicy", "transcriptionEngine", "transcriptionEngineBrowse", "transcriptionModel", "transcriptionModelBrowse", "micMode", "holdKey", "recordingSource", "recordLimit", "autoSend", "livePreview",
                "audioPolicy", "duckPercent", "meetingAudio", "meetingDuckPercent", "theme", "fontSize", "pillColor", "pillColorChoose", "pillTransparency", "reset"
            };
            var controls = visualOrder.ToDictionary(name => name, name => EditorField<UIElement>(editor, name));
            // Preview/Stop start disabled without a worker; enable them so the full visual sequence is probed.
            controls["preview"].IsEnabled = true; controls["stop"].IsEnabled = true;
            window = new Window
            {
                Content = (UIElement)editor, Left = -10000, Top = -10000, Width = 420, Height = 2400,
                ShowActivated = false, ShowInTaskbar = false, Title = "Settings tab order regression test"
            };
            window.Show();
            window.UpdateLayout();
            UIElement[] expected = visualOrder.Select(name => controls[name]).Where(control => control.IsVisible && control.IsEnabled).ToArray();
            Check(expected.Length >= 18 && expected[0] == controls["scope"] && expected[expected.Length - 1] == controls["reset"], "Settings tab-order fixture lost its controls.");
            for (int i = 0; i + 1 < expected.Length; i++)
            {
                Check(TabTarget(window, expected[i], System.Windows.Input.FocusNavigationDirection.Next) == expected[i + 1],
                    "Tab from " + visualOrder[Array.IndexOf(visualOrder.Select(n => controls[n]).ToArray(), expected[i])] + " did not follow the visual order.");
                Check(TabTarget(window, expected[i + 1], System.Windows.Input.FocusNavigationDirection.Previous) == expected[i],
                    "Shift+Tab did not reverse the visual order after " + i + ".");
            }
            controls["stop"].IsEnabled = false;
            Check(TabTarget(window, controls["preview"], System.Windows.Input.FocusNavigationDirection.Next) == controls["rate"] &&
                TabTarget(window, controls["rate"], System.Windows.Input.FocusNavigationDirection.Previous) == controls["preview"],
                "Disabled Stop was not skipped in both directions.");

            // "Send after inserting" is opt-in: inherited Off at first, saved immediately to the selected scope only, and clearable.
            var autoSendBox = EditorField<CheckBox>(editor, "autoSend");
            string solutionFile = Path.Combine(f.Root, "solution-" + c.Key(@"C:\Examples\TabOrder\Workspace.slnx") + ".xml");
            Check(autoSendBox.IsThreeState && autoSendBox.IsChecked == null && (string)autoSendBox.Tag == "Off" && !File.Exists(solutionFile),
                "Send-after-inserting did not start as inherited Off without writing.");
            string tip = autoSendBox.ToolTip as string ?? "";
            Check(tip.Contains("Off by default") && tip.Contains("empty") && tip.Contains("idle") && tip.Contains("Steer is never used"),
                "The send-after-inserting tooltip does not state its limits.");
            autoSendBox.IsChecked = true;
            Check(File.Exists(solutionFile) && File.ReadAllText(solutionFile).Contains("autoSend=\"true\"") &&
                (!File.Exists(f.Global) || !File.ReadAllText(f.Global).Contains("autoSend")), "Send-after-inserting was not saved to the selected scope only.");
            autoSendBox.IsChecked = null;
            Check(!File.ReadAllText(solutionFile).Contains("autoSend"), "Clearing send-after-inserting did not restore inheritance.");

            // "Show live transcript" is opt-in in the same way, and its tooltip says the preview is not what gets inserted.
            var previewBox = EditorField<CheckBox>(editor, "livePreview");
            Check(previewBox.IsThreeState && previewBox.IsChecked == null && (string)previewBox.Tag == "Off", "Live transcript did not start as inherited Off.");
            string previewTip = previewBox.ToolTip as string ?? "";
            Check(previewTip.Contains("Off by default") && previewTip.Contains("only a preview") && previewTip.Contains("final text"),
                "The live transcript tooltip does not state that only the final pass is inserted.");
            previewBox.IsChecked = true;
            Check(File.ReadAllText(solutionFile).Contains("livePreview=\"true\"") &&
                (!File.Exists(f.Global) || !File.ReadAllText(f.Global).Contains("livePreview")), "Live transcript was not saved to the selected scope only.");
            previewBox.IsChecked = null;
            Check(!File.ReadAllText(solutionFile).Contains("livePreview"), "Clearing live transcript did not restore inheritance.");
        }
        finally
        {
            try { window?.Close(); }
            finally
            {
                try { if (editor is IDisposable disposable) disposable.Dispose(); }
                finally
                {
                    AppDomain.CurrentDomain.AssemblyResolve -= resolve;
                    SynchronizationContext.SetSynchronizationContext(originalContext);
                }
            }
        }
    }

    private static UIElement TabTarget(Window window, UIElement from, System.Windows.Input.FocusNavigationDirection direction)
    {
        UIElement? target = null;
        IInputElement? previousFocus = System.Windows.Input.Keyboard.FocusedElement;
        System.Windows.Input.KeyboardFocusChangedEventHandler cancelFocus = (sender, args) =>
        {
            // Climb to the settings control that owns an inner focus target such as a combo box text part.
            target ??= args.NewFocus as UIElement;
            args.Handled = true;
        };
        // Cancel the public focus preview so WPF only reports its candidate and the fixture never activates.
        window.PreviewGotKeyboardFocus += cancelFocus;
        try
        {
            Check(!from.MoveFocus(new System.Windows.Input.TraversalRequest(direction)) &&
                System.Windows.Input.Keyboard.FocusedElement == previousFocus && !window.IsActive,
                "Settings tab probe transferred focus or activated its off-screen fixture.");
            Check(target != null, "WPF tab navigation did not expose a Settings candidate.");
            return target!;
        }
        finally { window.PreviewGotKeyboardFocus -= cancelFocus; }
    }

    private static void Refused<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { assertions++; return; }
        throw new InvalidOperationException(message);
    }

    private static object? Invoke(MethodBase method, object? target, params object?[] args)
    {
        try { return method is ConstructorInfo ctor ? ctor.Invoke(args) : ((MethodInfo)method).Invoke(target, args); }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    private static T Property<T>(object target, string name) =>
        (T)(target.GetType().GetProperty(name, Members) ?? throw new MissingMemberException(target.GetType().FullName, name)).GetValue(target)!;

    private sealed class Fixture : IDisposable
    {
        internal readonly string Root = Path.Combine(Path.GetTempPath(), "VsCopilotSettings-" + Guid.NewGuid().ToString("N"));
        internal string Legacy => Path.Combine(Root, "legacy-reader.txt");
        internal string Global => Path.Combine(Root, "global.xml");
        internal Fixture() { Directory.CreateDirectory(Root); File.WriteAllText(Legacy, "Concise", new UTF8Encoding(false)); }
        public void Dispose() { ValidateRoot(Root); Directory.Delete(Root, true); }
    }

    private sealed class Context
    {
        private readonly Assembly assembly;
        private readonly Type identity, values, effective, patch, field, store;
        internal readonly string? Dll;
        internal Context(string? dll)
        {
            Dll = dll;
            assembly = dll == null ? typeof(ScopedSettingsStore).Assembly : Assembly.LoadFrom(Path.GetFullPath(dll));
            identity = Type("SettingsIdentity"); values = Type("VoiceOverrides"); effective = Type("EffectiveVoiceSettings");
            patch = Type("VoiceSettingsPatch"); field = Type("VoiceSetting"); store = Type("ScopedSettingsStore");
        }
        internal Type Type(string name) => assembly.GetType("VsCopilotChatVoice.Settings." + name, true)!;
        private static object Construct(Type type, params object?[] args) =>
            Invoke(type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .Single(constructor => constructor.GetParameters().Length == args.Length), null, args) ?? throw new InvalidOperationException("Missing settings instance.");
        internal string Key(string path) => (string)Invoke(identity.GetMethod("SolutionKey", Members)!, null, path)!;
        internal object Values(bool? speaker = null, string? voice = null, int? rate = null, int? volume = null,
            int? audioPolicy = null, int? duckPercent = null, int? theme = null, int? fontSize = null, string? pillColor = null, int? pillTransparency = null, int? holdKey = null, int? queuePolicy = null,
            int? meetingAudio = null, int? meetingDuckPercent = null, int? micMode = null, bool? autoSend = null, bool? livePreview = null, int? recordLimit = null, int? recordingSource = null, string? transcriptionEngine = null, string? transcriptionModel = null, bool? showReader = null, bool? fastTranscription = null, bool? bringForward = null, bool? voiceFeatures = null) =>
            Construct(values, speaker, voice, rate, volume, audioPolicy, duckPercent, theme, fontSize, pillColor, pillTransparency,
                holdKey.HasValue ? Enum.ToObject(Type("HoldGestureKey"), holdKey.Value) : null,
                queuePolicy.HasValue ? Enum.ToObject(Type("VoiceReplyQueuePolicy"), queuePolicy.Value) : null,
                meetingAudio, meetingDuckPercent,
                micMode.HasValue ? Enum.ToObject(Type("MicRecordingMode"), micMode.Value) : null, autoSend, livePreview, recordLimit,
                recordingSource.HasValue ? Enum.ToObject(Type("RecordingSource"), recordingSource.Value) : null, transcriptionEngine, transcriptionModel, showReader, fastTranscription, bringForward, voiceFeatures);
        internal object Effective(object global, object solution, object window) => Construct(effective, global, solution, window);
        internal object Patch(object desired, params string[] names)
        {
            Array fields = Array.CreateInstance(field, names.Length);
            for (int i = 0; i < names.Length; i++) fields.SetValue(Enum.Parse(field, names[i]), i);
            return Construct(patch, desired, fields);
        }

    internal static void VerifyMicMode(Context c)
    {
        object empty = c.Values(), toggle = c.Values(micMode: 0), hold = c.Values(micMode: 1);
        Check(Context.EffectiveValue<object>(c.Effective(empty, empty, empty), "MicMode").ToString() == "Toggle" &&
            Context.Origin(c.Effective(empty, empty, empty), "MicMode") == "BuiltIn", "Mic default must be Toggle.");
        foreach (var test in new[] {
            (Settings: c.Effective(hold, empty, empty), Mode: "Hold", Origin: "Global"),
            (Settings: c.Effective(hold, toggle, empty), Mode: "Toggle", Origin: "Solution"),
            (Settings: c.Effective(hold, toggle, hold), Mode: "Hold", Origin: "Window") })
            Check(Context.EffectiveValue<object>(test.Settings, "MicMode").ToString() == test.Mode && Context.Origin(test.Settings, "MicMode") == test.Origin,
                "Mic explicit default/inheritance precedence was lost.");
        foreach (int invalid in new[] { -1, 2, int.MaxValue }) Refused<ArgumentException>(() => c.Values(micMode: invalid), "Invalid Mic mode accepted.");
        object current = c.Values(rate: 5, holdKey: 1, queuePolicy: 2, micMode: 1);
        object patched = c.Call(c.Patch(toggle, "MicMode"), "Apply", current);
        Check(Property<object>(patched, "MicMode").ToString() == "Toggle" &&
            Property<int?>(patched, "Rate") == 5 && Property<object>(patched, "HoldKey").ToString() == "RightCtrl" &&
            Property<object>(patched, "QueuePolicy").ToString() == "ReadEveryReplyInOrder", "Mic patch changed unrelated settings.");
        Check(Property<object>(c.Call(c.Patch(c.Values(volume: 40), "Volume"), "Apply", current), "MicMode").ToString() == "Hold", "Unrelated patch discarded Mic mode.");
        Check(Property<object?>(c.Call(c.Patch(empty, "MicMode"), "Apply", current), "MicMode") == null, "Mic patch reset did not inherit.");

        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        string legacyXml = "<voiceSettings version=\"1\" revision=\"1\" concise=\"true\" holdKey=\"RightCtrl\" />";
        File.WriteAllText(f.Global, legacyXml);
        Check(Context.EffectiveValue<object>(c.Call(store, "Load", null, empty), "MicMode").ToString() == "Toggle" && File.ReadAllText(f.Global) == legacyXml,
            "Missing Mic attribute did not default to Toggle read-only.");
        string solution = @"C:\Examples\MicMode\Workspace.slnx", other = @"C:\Examples\OtherMicMode\Workspace.slnx";
        foreach (int value in new[] { 0, 1 })
        {
            string name = value == 0 ? "Toggle" : "Hold";
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(micMode: value), "MicMode"));
            Check(File.ReadAllText(f.Global).Contains("micMode=\"" + name + "\"") &&
                Context.EffectiveValue<object>(c.Call(c.Store(f.Root, f.Legacy), "Load", null, empty), "MicMode").ToString() == name, "Mic mode failed named persistence/reopen.");
        }
        c.Call(store, "UpdateSolution", solution, c.Patch(toggle, "MicMode"));
        Check(Context.EffectiveValue<object>(c.Call(store, "Load", solution, hold), "MicMode").ToString() == "Hold" &&
            Context.Origin(c.Call(store, "Load", solution, hold), "MicMode") == "Window", "Window Mic override did not win.");
        Check(Context.EffectiveValue<object>(c.Call(c.Store(f.Root, f.Legacy), "Load", solution, empty), "MicMode").ToString() == "Toggle", "Temporary Window mode persisted.");
        Check(Context.EffectiveValue<object>(c.Call(store, "Load", other, empty), "MicMode").ToString() == "Hold", "Different solution inherited another Mic mode.");
        c.Call(store, "UpdateSolution", solution, c.Patch(empty, "MicMode"));
        Check(Context.EffectiveValue<object>(c.Call(store, "Load", solution, empty), "MicMode").ToString() == "Hold", "Solution Mic reset failed inheritance.");
        string good = File.ReadAllText(f.Global);
        foreach (string invalid in new[] { "", "0", "1", "2", "toggle", "Hold ", " Toggle", "Hold,Toggle", "FutureMode" })
        {
            string bad = good.Replace("micMode=\"Hold\"", "micMode=\"" + invalid + "\"");
            File.WriteAllText(f.Global, bad);
            Refused<InvalidDataException>(() => c.Call(store, "ReadGlobal"), "Invalid XML Mic mode silently defaulted.");
            Refused<InvalidDataException>(() => c.Call(store, "UpdateGlobal", c.Patch(toggle, "MicMode")), "Mic update overwrote corrupt XML.");
            Check(File.ReadAllText(f.Global) == bad, "Invalid Mic XML was rewritten.");
        }
        File.WriteAllText(f.Global, good);
        c.Call(store, "UpdateGlobal", c.Patch(empty, "MicMode"));
        Check(!File.ReadAllText(f.Global).Contains("micMode=") && Context.EffectiveValue<object>(c.Call(store, "Load", solution, empty), "MicMode").ToString() == "Toggle",
            "Global Mic reset did not restore Toggle.");
        Check(Context.Value<object>(c.Call(store, "ReadGlobal"), "HoldKey").ToString() == "RightCtrl" &&
            File.ReadAllText(f.Legacy) == "Concise", "Mic persistence changed Ctrl or remembered reading mode.");
    }

    // "Recording source" is a scoped choice (Microphone by default, or Computer audio), narrowly patched and strictly stored.
    internal static void VerifyRecordingSource(Context c)
    {
        object empty = c.Values(), mic = c.Values(recordingSource: 0), computer = c.Values(recordingSource: 1);
        Check(Context.EffectiveValue<object>(c.Effective(empty, empty, empty), "RecordingSource").ToString() == "Microphone" &&
            Context.Origin(c.Effective(empty, empty, empty), "RecordingSource") == "BuiltIn", "The recording source must default to the microphone.");
        foreach (var test in new[] {
            (Settings: c.Effective(computer, empty, empty), Value: "ComputerAudio", Origin: "Global"),
            (Settings: c.Effective(computer, mic, empty), Value: "Microphone", Origin: "Solution"),
            (Settings: c.Effective(mic, mic, computer), Value: "ComputerAudio", Origin: "Window") })
            Check(Context.EffectiveValue<object>(test.Settings, "RecordingSource").ToString() == test.Value && Context.Origin(test.Settings, "RecordingSource") == test.Origin, "Recording source precedence was lost.");
        foreach (int invalid in new[] { -1, 2, 99 }) Refused<ArgumentException>(() => c.Values(recordingSource: invalid), "An invalid recording source was accepted: " + invalid);
        object current = c.Values(livePreview: true, recordLimit: 60, recordingSource: 1);
        object patched = c.Call(c.Patch(mic, "RecordingSource"), "Apply", current);
        Check(Property<object>(patched, "RecordingSource").ToString() == "Microphone" && Property<bool?>(patched, "LivePreview") == true && Property<int?>(patched, "RecordLimit") == 60, "Recording source patch changed unrelated settings.");
        Check(Property<object>(c.Call(c.Patch(c.Values(recordLimit: 90), "RecordLimit"), "Apply", current), "RecordingSource").ToString() == "ComputerAudio", "An unrelated patch discarded the recording source.");
        Check(Property<object>(c.Call(c.Patch(empty, "RecordingSource"), "Apply", current), "RecordingSource") == null, "Recording source reset did not inherit.");
        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        c.Call(store, "UpdateGlobal", c.Patch(computer, "RecordingSource"));
        Check(File.ReadAllText(f.Global).Contains("recordingSource=\"ComputerAudio\"") &&
            Context.EffectiveValue<object>(c.Call(c.Store(f.Root, f.Legacy), "Load", null, empty), "RecordingSource").ToString() == "ComputerAudio", "Recording source failed persistence/reopen.");
        string good = File.ReadAllText(f.Global);
        foreach (string invalid in new[] { "", "0", "1", "microphone", "Computer audio", "Speaker", "ComputerAudio " })
        {
            File.WriteAllText(f.Global, good.Replace("recordingSource=\"ComputerAudio\"", "recordingSource=\"" + invalid + "\""));
            Refused<Exception>(() => c.Call(store, "ReadGlobal"), "An invalid stored recording source silently defaulted: " + invalid);
        }
        File.WriteAllText(f.Global, good);
        c.Call(store, "UpdateGlobal", c.Patch(empty, "RecordingSource"));
        Check(!File.ReadAllText(f.Global).Contains("recordingSource="), "Recording source reset was not narrow.");
    }

    // "Maximum recording length" is a scoped number of seconds (10..300), default 120, narrowly patched like the other settings.
    internal static void VerifyRecordLimit(Context c)
    {
        object empty = c.Values(), a = c.Values(recordLimit: 60), b = c.Values(recordLimit: 200), w = c.Values(recordLimit: 30);
        Check(Context.EffectiveValue<int>(c.Effective(empty, empty, empty), "RecordLimit") == 120 &&
            Context.Origin(c.Effective(empty, empty, empty), "RecordLimit") == "BuiltIn", "The recording limit must default to 120 seconds.");
        foreach (var test in new[] {
            (Settings: c.Effective(a, empty, empty), Value: 60, Origin: "Global"),
            (Settings: c.Effective(a, b, empty), Value: 200, Origin: "Solution"),
            (Settings: c.Effective(a, b, w), Value: 30, Origin: "Window") })
            Check(Context.EffectiveValue<int>(test.Settings, "RecordLimit") == test.Value && Context.Origin(test.Settings, "RecordLimit") == test.Origin, "Recording limit precedence was lost.");
        foreach (int invalid in new[] { 0, 9, 301, -5, int.MaxValue }) Refused<ArgumentOutOfRangeException>(() => c.Values(recordLimit: invalid), "An invalid recording limit was accepted: " + invalid);
        foreach (int valid in new[] { 10, 300 }) c.Values(recordLimit: valid);
        object current = c.Values(livePreview: true, recordLimit: 60);
        object patched = c.Call(c.Patch(b, "RecordLimit"), "Apply", current);
        Check(Property<int?>(patched, "RecordLimit") == 200 && Property<bool?>(patched, "LivePreview") == true, "Recording limit patch changed unrelated settings.");
        Check(Property<int?>(c.Call(c.Patch(c.Values(livePreview: false), "LivePreview"), "Apply", current), "RecordLimit") == 60, "A live transcript patch discarded the recording limit.");
        Check(Property<int?>(c.Call(c.Patch(empty, "RecordLimit"), "Apply", current), "RecordLimit") == null, "Recording limit reset did not inherit.");
        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        c.Call(store, "UpdateGlobal", c.Patch(a, "RecordLimit"));
        Check(File.ReadAllText(f.Global).Contains("recordLimit=\"60\"") && Context.EffectiveValue<int>(c.Call(c.Store(f.Root, f.Legacy), "Load", null, empty), "RecordLimit") == 60, "Recording limit failed persistence/reopen.");
        string good = File.ReadAllText(f.Global);
        foreach (string invalid in new[] { "", "9", "301", "abc", "60.5" })
        {
            File.WriteAllText(f.Global, good.Replace("recordLimit=\"60\"", "recordLimit=\"" + invalid + "\""));
            Refused<Exception>(() => c.Call(store, "ReadGlobal"), "An invalid stored recording limit silently defaulted: " + invalid);
        }
        File.WriteAllText(f.Global, good);
        c.Call(store, "UpdateGlobal", c.Patch(empty, "RecordLimit"));
        Check(!File.ReadAllText(f.Global).Contains("recordLimit="), "Recording limit reset was not narrow.");
    }

    // "Show live transcript while recording" is an opt-in scoped boolean like auto-send, and independent of it.
    internal static void VerifyLivePreview(Context c)
    {
        object empty = c.Values(), on = c.Values(livePreview: true), off = c.Values(livePreview: false);
        Check(Context.EffectiveValue<bool>(c.Effective(empty, empty, empty), "LivePreview") == false &&
            Context.Origin(c.Effective(empty, empty, empty), "LivePreview") == "BuiltIn", "Live transcript must default Off.");
        foreach (var test in new[] {
            (Settings: c.Effective(on, empty, empty), Value: true, Origin: "Global"),
            (Settings: c.Effective(on, off, empty), Value: false, Origin: "Solution"),
            (Settings: c.Effective(off, off, on), Value: true, Origin: "Window") })
            Check(Context.EffectiveValue<bool>(test.Settings, "LivePreview") == test.Value && Context.Origin(test.Settings, "LivePreview") == test.Origin,
                "Live transcript precedence was lost.");
        object current = c.Values(autoSend: true, livePreview: true);
        object patched = c.Call(c.Patch(off, "LivePreview"), "Apply", current);
        Check(Property<bool?>(patched, "LivePreview") == false && Property<bool?>(patched, "AutoSend") == true,
            "Live transcript patch changed unrelated settings.");
        Check(Property<bool?>(c.Call(c.Patch(c.Values(autoSend: false), "AutoSend"), "Apply", current), "LivePreview") == true, "Auto-send patch discarded live transcript.");
        Check(Property<bool?>(c.Call(c.Patch(empty, "LivePreview"), "Apply", current), "LivePreview") == null, "Live transcript reset did not inherit.");

        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        string legacyXml = "<voiceSettings version=\"1\" revision=\"1\" autoSend=\"true\" />";
        File.WriteAllText(f.Global, legacyXml);
        Check(Context.EffectiveValue<bool>(c.Call(store, "Load", null, empty), "LivePreview") == false && File.ReadAllText(f.Global) == legacyXml,
            "A missing live transcript attribute did not default Off read-only.");
        c.Call(store, "UpdateGlobal", c.Patch(on, "LivePreview"));
        Check(File.ReadAllText(f.Global).Contains("livePreview=\"true\"") && File.ReadAllText(f.Global).Contains("autoSend=\"true\"") &&
            Context.EffectiveValue<bool>(c.Call(c.Store(f.Root, f.Legacy), "Load", null, empty), "LivePreview") == true, "Live transcript failed persistence/reopen.");
        string good = File.ReadAllText(f.Global);
        foreach (string invalid in new[] { "", "yes", "On", "2" })
        {
            File.WriteAllText(f.Global, good.Replace("livePreview=\"true\"", "livePreview=\"" + invalid + "\""));
            Refused<Exception>(() => c.Call(store, "ReadGlobal"), "Invalid live transcript XML silently defaulted.");
        }
        File.WriteAllText(f.Global, good);
        c.Call(store, "UpdateGlobal", c.Patch(empty, "LivePreview"));
        Check(!File.ReadAllText(f.Global).Contains("livePreview=") && File.ReadAllText(f.Global).Contains("autoSend=\"true\""), "Live transcript reset was not narrow.");
    }

    // "Send after inserting" is an opt-in scoped boolean: Off built in, Global < Solution < temporary Window, narrow patches, Reset.
    internal static void VerifyAutoSend(Context c)
    {
        object empty = c.Values(), on = c.Values(autoSend: true), off = c.Values(autoSend: false);
        Check(Context.EffectiveValue<bool>(c.Effective(empty, empty, empty), "AutoSend") == false &&
            Context.Origin(c.Effective(empty, empty, empty), "AutoSend") == "BuiltIn", "Auto-send must default Off.");
        foreach (var test in new[] {
            (Settings: c.Effective(on, empty, empty), Value: true, Origin: "Global"),
            (Settings: c.Effective(on, off, empty), Value: false, Origin: "Solution"),
            (Settings: c.Effective(off, off, on), Value: true, Origin: "Window") })
            Check(Context.EffectiveValue<bool>(test.Settings, "AutoSend") == test.Value && Context.Origin(test.Settings, "AutoSend") == test.Origin,
                "Auto-send precedence was lost.");
        object current = c.Values(rate: 5, micMode: 1, autoSend: true);
        object patched = c.Call(c.Patch(off, "AutoSend"), "Apply", current);
        Check(Property<bool?>(patched, "AutoSend") == false && Property<int?>(patched, "Rate") == 5 &&
            Property<object>(patched, "MicMode").ToString() == "Hold", "Auto-send patch changed unrelated settings.");
        Check(Property<bool?>(c.Call(c.Patch(c.Values(volume: 40), "Volume"), "Apply", current), "AutoSend") == true, "Unrelated patch discarded auto-send.");
        Check(Property<bool?>(c.Call(c.Patch(empty, "AutoSend"), "Apply", current), "AutoSend") == null, "Auto-send patch reset did not inherit.");

        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        string legacyXml = "<voiceSettings version=\"1\" revision=\"1\" concise=\"true\" micMode=\"Hold\" />";
        File.WriteAllText(f.Global, legacyXml);
        Check(Context.EffectiveValue<bool>(c.Call(store, "Load", null, empty), "AutoSend") == false && File.ReadAllText(f.Global) == legacyXml,
            "A missing auto-send attribute did not default Off read-only.");
        string solution = @"C:\Examples\AutoSend\Workspace.slnx", other = @"C:\Examples\OtherAutoSend\Workspace.slnx";
        c.Call(store, "UpdateGlobal", c.Patch(on, "AutoSend"));
        Check(File.ReadAllText(f.Global).Contains("autoSend=\"true\"") && File.ReadAllText(f.Global).Contains("micMode=\"Hold\"") &&
            Context.EffectiveValue<bool>(c.Call(c.Store(f.Root, f.Legacy), "Load", null, empty), "AutoSend") == true, "Auto-send failed named persistence/reopen.");
        c.Call(store, "UpdateSolution", solution, c.Patch(off, "AutoSend"));
        Check(Context.EffectiveValue<bool>(c.Call(store, "Load", solution, empty), "AutoSend") == false &&
            Context.Origin(c.Call(store, "Load", solution, empty), "AutoSend") == "Solution" &&
            Context.EffectiveValue<bool>(c.Call(store, "Load", other, empty), "AutoSend") == true, "Solution auto-send leaked or lost precedence.");
        Check(Context.EffectiveValue<bool>(c.Call(store, "Load", solution, on), "AutoSend") == true &&
            Context.EffectiveValue<bool>(c.Call(c.Store(f.Root, f.Legacy), "Load", solution, empty), "AutoSend") == false, "Temporary Window auto-send won wrongly or persisted.");
        c.Call(store, "UpdateSolution", solution, c.Patch(empty, "AutoSend"));
        Check(Context.EffectiveValue<bool>(c.Call(store, "Load", solution, empty), "AutoSend") == true, "Solution auto-send reset failed inheritance.");
        string good = File.ReadAllText(f.Global);
        foreach (string invalid in new[] { "", "yes", "TRUE", "on", "2", "True" })
        {
            string bad = good.Replace("autoSend=\"true\"", "autoSend=\"" + invalid + "\"");
            File.WriteAllText(f.Global, bad);
            Refused<InvalidDataException>(() => c.Call(store, "ReadGlobal"), "Invalid XML auto-send silently defaulted: " + invalid);
            Check(File.ReadAllText(f.Global) == bad, "Invalid auto-send XML was rewritten.");
        }
        File.WriteAllText(f.Global, good);
        c.Call(store, "UpdateGlobal", c.Patch(empty, "AutoSend"));
        Check(!File.ReadAllText(f.Global).Contains("autoSend=") && Context.EffectiveValue<bool>(c.Call(store, "Load", null, empty), "AutoSend") == false &&
            File.ReadAllText(f.Global).Contains("micMode=\"Hold\""), "Global auto-send reset did not restore Off or damaged other settings.");
    }
        internal object Store(string root, string legacy) => Construct(store, root, legacy);
        internal object PreviewStore(string[] args, string optIn, string? root) =>
            Invoke(assembly.GetType("VsCopilotChatVoice.VisualStudio.NativeReaderPreview", true)!.GetMethod("CreateSettingsStore", Members)!, null, args, optIn, root)!;
        internal string DefaultRoot => (string)store.GetProperty("DefaultRoot", Members)!.GetValue(null)!;
        internal static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Members)!.GetValue(target)!;
        internal object Call(object target, string name, params object?[] args) =>
            Invoke(target.GetType().GetMethod(name, Members) ?? throw new MissingMethodException(name), target, args) ??
            throw new InvalidOperationException("Missing settings result.");
        internal static T Value<T>(object snapshot, string name) => Property<T>(Property<object>(snapshot, "Values"), name);
        internal static T EffectiveValue<T>(object settings, string name) => Property<T>(Property<object>(settings, name), "Value");
        internal static string Origin(object settings, string name) => Property<object>(Property<object>(settings, name), "Origin").ToString()!;
        internal void Dependencies()
        {
            if (Dll != null) Check(!assembly.GetReferencedAssemblies().Any(a => a.Name == "System.Speech" || a.Name == "VsCopilotChatVoice.Reader"), "Settings pulled speech/Reader into VSIX.");
        }
    }

    private static void VerifyPreviewSettings(Context c)
    {
        if (c.Dll == null) return;
        using var f = new Fixture();
        string[] exp = { "devenv.exe", "/RootSuffix", "Exp" }, main = { "devenv.exe" };
        foreach (object inactive in new[] {
            c.PreviewStore(main, "1", f.Root), c.PreviewStore(main, "1", "relative"),
            c.PreviewStore(exp, "0", f.Root), c.PreviewStore(exp, "", f.Root), c.PreviewStore(exp, "1", "") })
            Check(Context.Field<string>(inactive, "root") == c.DefaultRoot && Context.Field<bool>(inactive, "importLegacy"), "Inactive preview changed default settings storage or migration.");
        foreach (string invalid in new[] { "   ", "relative", @"C:relative", @"\relative", "C:\\invalid\0root" })
            Refused<ArgumentException>(() => c.PreviewStore(exp, "1", invalid), "Invalid isolated settings root silently fell back to shared preferences.");
        object store = c.PreviewStore(exp, "1", f.Root);
        string legacy = Path.Combine(f.Root, "reader-version.txt");
        Check(Context.Field<string>(store, "root") == f.Root && Context.Field<string>(store, "legacyPath") == legacy && !Context.Field<bool>(store, "importLegacy"), "Active preview escaped its pinned settings root or enabled legacy import.");
        File.WriteAllText(legacy, "Concise", new UTF8Encoding(false));
        object initial = c.Call(store, "ReadGlobal");
        Check(Property<long>(initial, "Revision") == 0 && !File.Exists(f.Global), "Isolated missing settings read imported or wrote preferences.");
        const string variable = "VSCOPILOTCHATVOICE_SETTINGS_ROOT";
        string? previous = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, f.Root);
            Check(Context.Field<string>(c.PreviewStore(exp, "1", null), "root") == f.Root, "Actual launch environment did not select isolated settings storage.");
        }
        finally { Environment.SetEnvironmentVariable(variable, previous); }
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(volume: 20), "Volume"));
        object reopened = c.PreviewStore(exp, "1", f.Root), global = c.Call(reopened, "ReadGlobal");
        Check(File.Exists(f.Global) && Property<long>(global, "Revision") == 1 && Context.Value<int?>(global, "Volume") == 20, "Isolated global settings did not persist within the selected root.");
        string solution = @"C:\Examples\Preview\Workspace.slnx";
        c.Call(reopened, "UpdateSolution", solution, c.Patch(c.Values(volume: 47), "Volume"));
        object effective = c.Call(reopened, "Load", solution, c.Values());
        Check(Context.EffectiveValue<int>(effective, "Volume") == 47 && Context.Origin(effective, "Volume") == "Solution" && Directory.GetFiles(f.Root, "solution-*.xml").Length == 1, "Isolated solution settings escaped their scope or lost inheritance.");
        Check(File.ReadAllText(legacy) == "Concise", "Isolated settings overwrote the separate reader preference.");
    }

    private static void VerifyIdentity(Context c)
    {
        string key = c.Key(@"C:\Examples\Agent\Workspace.slnx");
        Check(key.Length == 64 && key.All(ch => (ch >= '0' && ch <= '9') || (ch >= 'A' && ch <= 'F')), "Invalid solution key shape.");
        foreach (string alias in new[] { @"c:\examples\agent\WORKSPACE.SLNX", @"C:\Examples\Agent\Child\..\Workspace.slnx", @"C:\Examples\Agent\.\Workspace.slnx", @"\\?\C:\Examples\Agent\Workspace.slnx" })
            Check(c.Key(alias) == key, "Solution alias changed its scope.");
        Check(c.Key(@"C:\Examples\Other\Workspace.slnx") != key, "Different solutions share settings.");
        Check(c.Key(@"C:\Examples\Agent\Workspace.sln") != key, "Distinct solution files share settings.");
        string unc = c.Key(@"\\Server\Share\Agent\Workspace.slnx");
        Check(unc == c.Key(@"\\server\share\agent\WORKSPACE.SLNX"), "UNC case alias changed scope.");
        Check(unc == c.Key(@"\\?\UNC\Server\Share\Agent\Workspace.slnx"), "Extended UNC alias changed scope.");
        Check(unc != key, "UNC and drive paths share scope.");
        foreach (string invalid in new[] { "", "   ", @"Workspace.slnx", @"C:Workspace.slnx", @"\Examples\Workspace.slnx", @"C:\Examples\settings.json", @"\\.\pipe\Workspace.slnx", @"\\Server\Workspace.slnx", @"\\?\UNC\Server\Workspace.slnx", "C:\\Examples\\bad\0Workspace.slnx" })
            Refused<ArgumentException>(() => c.Key(invalid), "Invalid solution identity accepted.");
    }

    private static void VerifyValues(Context c)
    {
        object empty = c.Values(), global = c.Values(true, "Voice-A", 10, 90), solution = c.Values(false, "Voice-B", -10, 0);
        object baseline = c.Effective(empty, empty, empty);
        Check(!Context.EffectiveValue<bool>(baseline, "SpeakerEnabled"), "Defaults activate Speaker.");
        Check(Context.EffectiveValue<string>(baseline, "VoiceName") == "", "Default voice is not engine-selected.");
        Check(Context.EffectiveValue<int>(baseline, "Rate") == 0 && Context.EffectiveValue<int>(baseline, "Volume") == 100, "Speech defaults changed.");
        object first = c.Effective(global, solution, c.Values(true, "Voice-C", 0, 100));
        object second = c.Effective(global, solution, empty);
        foreach (string name in new[] { "SpeakerEnabled", "VoiceName", "Rate", "Volume" }) Check(Context.Origin(first, name) == "Window", "Window inheritance origin lost.");
        Check(Context.EffectiveValue<int>(first, "Rate") == 0 && Context.EffectiveValue<int>(second, "Volume") == 0, "Explicit zero treated as inheritance.");
        Check(!Context.EffectiveValue<bool>(second, "SpeakerEnabled"), "Explicit false treated as inheritance.");
        Check(Context.EffectiveValue<string>(first, "VoiceName") == "Voice-C" && Context.EffectiveValue<string>(second, "VoiceName") == "Voice-B", "Same-solution window voices are not isolated.");
        object reset = c.Effective(global, solution, c.Values(voice: ""));
        Check(Context.EffectiveValue<string>(reset, "VoiceName") == "" && Context.Origin(reset, "VoiceName") == "Window", "Engine-default reset lost its origin.");
        object inherited = c.Effective(global, empty, empty);
        Check(Context.EffectiveValue<string>(inherited, "VoiceName") == "Voice-A" && Context.Origin(inherited, "VoiceName") == "Global", "Global voice did not inherit.");
        object partial = c.Effective(global, c.Values(volume: 50), empty);
        Check(Context.EffectiveValue<int>(partial, "Volume") == 50 && Context.EffectiveValue<int>(partial, "Rate") == 10, "Partial overrides discard inherited values.");
        object extendedGlobal = c.Values(audioPolicy: 2, duckPercent: 40, theme: 2, fontSize: 20);
        object extendedSolution = c.Values(duckPercent: 60);
        object extended = c.Effective(extendedGlobal, extendedSolution, empty);
        Check(Context.EffectiveValue<int>(extended, "AudioPolicy") == 2 && Context.Origin(extended, "AudioPolicy") == "Global", "Audio policy did not inherit from global scope.");
        Check(Context.EffectiveValue<int>(extended, "DuckPercent") == 60 && Context.Origin(extended, "DuckPercent") == "Solution", "Duck percentage did not override its inherited value.");
        Check(Context.EffectiveValue<int>(extended, "Theme") == 2 && Context.EffectiveValue<int>(extended, "FontSize") == 20, "Appearance values did not inherit.");
        foreach (int invalid in new[] { -11, 11 }) Refused<ArgumentException>(() => c.Values(rate: invalid), "Invalid rate accepted.");
        foreach (int invalid in new[] { -1, 101 }) Refused<ArgumentException>(() => c.Values(duckPercent: invalid), "Invalid duck percentage accepted.");
        foreach (int invalid in new[] { -1, 4 }) Refused<ArgumentException>(() => c.Values(theme: invalid), "Invalid theme accepted.");
        foreach (int invalid in new[] { 9, 29 }) Refused<ArgumentException>(() => c.Values(fontSize: invalid), "Invalid font size accepted.");
        foreach (int invalid in new[] { -1, 101 }) Refused<ArgumentException>(() => c.Values(volume: invalid), "Invalid volume accepted.");
        // The default shown in Settings is the pill's own default colour (without the alpha byte).
        Check((string)c.Type("VoiceOverrides").GetField("DefaultPillColor", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)!.GetRawConstantValue()! ==
            "#" + (VsCopilotChatVoice.Pill.PillAppearance.DefaultArgb & 0xFFFFFFu & 0x00FFFFFFu).ToString("X6", System.Globalization.CultureInfo.InvariantCulture), "The default pill colour shown in Settings drifted from the pill's own default.");
        Check(Context.EffectiveValue<int>(baseline, "PillTransparency") == 30 && Context.Origin(baseline, "PillTransparency") == "BuiltIn" && Context.EffectiveValue<string>(baseline, "PillColor") == "", "Pill defaults changed (30 percent transparent, default colour).");
        object pillGlobal = c.Values(pillColor: "#006064", pillTransparency: 50), pillSolution = c.Values(pillTransparency: 0);
        object pills = c.Effective(pillGlobal, pillSolution, empty);
        Check(Context.EffectiveValue<string>(pills, "PillColor") == "#006064" && Context.Origin(pills, "PillColor") == "Global", "Pill colour did not inherit from global scope.");
        Check(Context.EffectiveValue<int>(pills, "PillTransparency") == 0 && Context.Origin(pills, "PillTransparency") == "Solution", "An explicit zero pill transparency was treated as inheritance.");
        object pillWindow = c.Effective(pillGlobal, pillSolution, c.Values(pillColor: "#AABBCC", pillTransparency: 80));
        Check(Context.EffectiveValue<string>(pillWindow, "PillColor") == "#AABBCC" && Context.Origin(pillWindow, "PillColor") == "Window" && Context.EffectiveValue<int>(pillWindow, "PillTransparency") == 80, "A window pill look did not override.");
        foreach (int invalid in new[] { -1, 81 }) Refused<ArgumentException>(() => c.Values(pillTransparency: invalid), "Invalid pill transparency accepted.");
        foreach (string invalid in new[] { "", "006064", "#00606", "#0060644", "#00606G", "blue", "#80006064", " #006064" }) Refused<ArgumentException>(() => c.Values(pillColor: invalid), "Invalid pill colour accepted: " + invalid);
        object pillPatched = c.Call(c.Patch(c.Values(pillColor: "#112233"), "PillColor"), "Apply", pillGlobal);
        Check(Property<string?>(pillPatched, "PillColor") == "#112233" && Property<int?>(pillPatched, "PillTransparency") == 50, "A pill colour patch changed another field.");
        Check(Property<string?>(c.Call(c.Patch(empty, "PillColor", "PillTransparency"), "Apply", pillGlobal), "PillColor") == null, "Clearing the pill look did not restore inheritance.");
        foreach (string invalid in new[] { " Voice-A", "Voice-A ", "Voice\nA", new string('X', 257) }) Refused<ArgumentException>(() => c.Values(voice: invalid), "Invalid voice name accepted.");
        Refused<ArgumentException>(() => c.Patch(empty, "Rate", "Rate"), "Duplicate patch field accepted.");
        Refused<ArgumentException>(() => c.Patch(empty, "999"), "Unknown patch field accepted.");
        object updated = c.Call(c.Patch(c.Values(volume: 30), "Volume"), "Apply", global);
        Check(Property<int?>(updated, "Volume") == 30 && Property<string>(updated, "VoiceName") == "Voice-A", "Patch overwrites another field.");
        Check(Property<int?>(global, "Volume") == 90, "Patch mutates previous snapshot.");
        object cleared = c.Call(c.Patch(empty, "VoiceName"), "Apply", updated);
        Check(Property<string?>(cleared, "VoiceName") == null && Property<int?>(cleared, "Volume") == 30, "Use inherited value clears other fields.");
        c.Dependencies();
    }

    private static void VerifyHoldKey(Context c)
    {
        object empty = c.Values(), left = c.Values(holdKey: 0), right = c.Values(holdKey: 1);
        object baseline = c.Effective(empty, empty, empty);
        Check(Context.EffectiveValue<object>(baseline, "HoldKey").ToString() == "LeftCtrl" && Context.Origin(baseline, "HoldKey") == "BuiltIn", "Unconfigured hold key must default to Left Ctrl.");
        object global = c.Effective(right, empty, empty), solution = c.Effective(right, left, empty), window = c.Effective(right, left, right);
        Check(Context.EffectiveValue<object>(global, "HoldKey").ToString() == "RightCtrl" && Context.Origin(global, "HoldKey") == "Global", "Global hold key did not inherit.");
        Check(Context.EffectiveValue<object>(solution, "HoldKey").ToString() == "LeftCtrl" && Context.Origin(solution, "HoldKey") == "Solution", "Explicit Left Ctrl was treated as inheritance.");
        Check(Context.EffectiveValue<object>(window, "HoldKey").ToString() == "RightCtrl" && Context.Origin(window, "HoldKey") == "Window", "Window hold key did not override.");
        foreach (string? value in new string?[] { null, "", "0", "true", " 1" })
            Check(c.Call(global, "GetHoldKey", value).ToString() == "RightCtrl", "A non-opt-in environment value ignored the saved key.");
        Check(c.Call(window, "GetHoldKey", "1").ToString() == "LeftCtrl", "Environment override did not force Left Ctrl.");
        Check(Context.EffectiveValue<object>(window, "HoldKey").ToString() == "RightCtrl", "Environment override mutated saved settings.");
        foreach (int invalid in new[] { -1, 2, int.MaxValue })
            Refused<ArgumentException>(() => c.Values(holdKey: invalid), "Invalid hold key accepted.");
        object patched = c.Call(c.Patch(right, "HoldKey"), "Apply", c.Values(rate: 5, pillColor: "#006064"));
        Check(Property<object>(patched, "HoldKey").ToString() == "RightCtrl" && Property<int?>(patched, "Rate") == 5 && Property<string>(patched, "PillColor") == "#006064", "Hold key patch discarded unrelated settings.");
        object preserved = c.Call(c.Patch(c.Values(volume: 40), "Volume"), "Apply", patched);
        Check(Property<object>(preserved, "HoldKey").ToString() == "RightCtrl", "An unrelated patch discarded the hold key.");
        Check(Property<object?>(c.Call(c.Patch(empty, "HoldKey"), "Apply", preserved), "HoldKey") == null, "Clearing hold key did not restore inheritance.");

        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        File.WriteAllText(f.Global, "<voiceSettings version=\"1\" revision=\"1\" />");
        Check(!File.ReadAllText(f.Global).Contains("holdKey=") && c.Call(c.Call(store, "Load", null, empty), "GetHoldKey", (object?)null).ToString() == "LeftCtrl", "Existing schema-1 profiles without holdKey did not load with the new default.");
        c.Call(store, "UpdateGlobal", c.Patch(right, "HoldKey"));
        string solutionPath = @"C:\Examples\HoldKey\Workspace.slnx";
        c.Call(store, "UpdateSolution", solutionPath, c.Patch(left, "HoldKey"));
        object reopened = c.Store(f.Root, f.Legacy);
        Check(c.Call(c.Call(reopened, "Load", null, empty), "GetHoldKey", (object?)null).ToString() == "RightCtrl", "Global hold key did not persist across reopening.");
        Check(c.Call(c.Call(reopened, "Load", solutionPath, empty), "GetHoldKey", (object?)null).ToString() == "LeftCtrl", "Solution hold key did not persist across reopening.");
        Check(c.Call(c.Call(reopened, "Load", solutionPath, right), "GetHoldKey", (object?)null).ToString() == "RightCtrl", "Temporary window override did not apply.");
        Check(c.Call(c.Call(c.Store(f.Root, f.Legacy), "Load", solutionPath, empty), "GetHoldKey", (object?)null).ToString() == "LeftCtrl", "Temporary window hold key was persisted.");
        string good = File.ReadAllText(f.Global);
        Check(good.Contains("holdKey=\"RightCtrl\"") && File.ReadAllText(f.Legacy) == "Concise", "Saved hold key schema or isolated legacy preference changed.");
        foreach (string invalid in new[] { "", "0", "1", "leftctrl", "Escape", "RightCtrl " })
        {
            string bad = good.Replace("holdKey=\"RightCtrl\"", "holdKey=\"" + invalid + "\"");
            File.WriteAllText(f.Global, bad);
            Refused<InvalidDataException>(() => c.Call(reopened, "ReadGlobal"), "Invalid stored hold key silently defaulted.");
            Refused<InvalidDataException>(() => c.Call(reopened, "UpdateGlobal", c.Patch(empty, "HoldKey")), "Update overwrote an invalid stored hold key.");
            Check(File.ReadAllText(f.Global) == bad, "Rejected hold-key profile was changed.");
        }
        File.WriteAllText(f.Global, good);
        c.Call(reopened, "UpdateSolution", solutionPath, c.Patch(empty, "HoldKey"));
        Check(c.Call(c.Call(reopened, "Load", solutionPath, empty), "GetHoldKey", (object?)null).ToString() == "RightCtrl", "Solution reset did not inherit the global hold key.");
        c.Call(reopened, "UpdateGlobal", c.Patch(empty, "HoldKey"));
        Check(!File.ReadAllText(f.Global).Contains("holdKey=") && c.Call(c.Call(reopened, "Load", null, empty), "GetHoldKey", (object?)null).ToString() == "LeftCtrl", "Global reset did not restore the Left Ctrl default.");
    }

    private static void VerifyQueuePolicy(Context c)
    {
        object empty = c.Values(), finish = c.Values(queuePolicy: 0), immediate = c.Values(queuePolicy: 1), every = c.Values(queuePolicy: 2);
        object baseline = c.Effective(empty, empty, empty);
        Check(Context.EffectiveValue<object>(baseline, "QueuePolicy").ToString() == "FinishCurrentThenLatest" && Context.Origin(baseline, "QueuePolicy") == "BuiltIn", "Queue default must finish current then latest.");
        foreach (var test in new[] {
            (Settings: c.Effective(every, empty, empty), Name: "ReadEveryReplyInOrder", Origin: "Global"),
            (Settings: c.Effective(every, finish, empty), Name: "FinishCurrentThenLatest", Origin: "Solution"),
            (Settings: c.Effective(every, finish, immediate), Name: "SwitchImmediatelyToLatest", Origin: "Window") })
            Check(Context.EffectiveValue<object>(test.Settings, "QueuePolicy").ToString() == test.Name && Context.Origin(test.Settings, "QueuePolicy") == test.Origin, "Queue precedence or explicit default origin was lost.");
        foreach (int invalid in new[] { -1, 3, int.MaxValue })
            Refused<ArgumentException>(() => c.Values(queuePolicy: invalid), "Invalid queue enum accepted.");
        object current = c.Values(speaker: true, rate: 5, holdKey: 1, queuePolicy: 2);
        object patched = c.Call(c.Patch(finish, "QueuePolicy"), "Apply", current);
        Check(Property<object>(patched, "QueuePolicy").ToString() == "FinishCurrentThenLatest" && Property<bool?>(patched, "SpeakerEnabled") == true && Property<int?>(patched, "Rate") == 5 && Property<object>(patched, "HoldKey").ToString() == "RightCtrl", "Queue patch changed an unrelated setting.");
        Check(Property<object>(c.Call(c.Patch(c.Values(volume: 40), "Volume"), "Apply", current), "QueuePolicy").ToString() == "ReadEveryReplyInOrder", "An unrelated patch discarded queue policy.");
        Check(Property<object?>(c.Call(c.Patch(empty, "QueuePolicy"), "Apply", current), "QueuePolicy") == null && Property<object>(current, "QueuePolicy").ToString() == "ReadEveryReplyInOrder", "Clearing queue policy mutated the previous snapshot or failed to inherit.");

        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        object migrated = c.Call(store, "ReadGlobal");
        Check(Context.Value<object?>(migrated, "QueuePolicy") == null && !File.Exists(f.Global), "Reading missing settings changed queue defaults.");
        string solution = @"C:\Examples\Queue\Workspace.slnx", other = @"C:\Examples\OtherQueue\Workspace.slnx";
        string[] names = { "FinishCurrentThenLatest", "SwitchImmediatelyToLatest", "ReadEveryReplyInOrder" };
        for (int value = 0; value < names.Length; value++)
        {
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(queuePolicy: value), "QueuePolicy"));
            Check(File.ReadAllText(f.Global).Contains("queuePolicy=\"" + names[value] + "\""), "Queue policy was not saved as an exact name.");
            Check(Context.EffectiveValue<object>(c.Call(c.Store(f.Root, f.Legacy), "Load", null, empty), "QueuePolicy").ToString() == names[value], "Queue policy did not survive reopening the store.");
        }
        c.Call(store, "UpdateSolution", solution, c.Patch(finish, "QueuePolicy"));
        object effective = c.Call(store, "Load", solution, immediate);
        Check(Context.EffectiveValue<object>(effective, "QueuePolicy").ToString() == names[1] && Context.Origin(effective, "QueuePolicy") == "Window", "Temporary queue override did not win.");
        Check(Context.EffectiveValue<object>(c.Call(c.Store(f.Root, f.Legacy), "Load", solution, empty), "QueuePolicy").ToString() == names[0], "Window override persisted or solution override disappeared.");
        Check(Context.EffectiveValue<object>(c.Call(store, "Load", other, empty), "QueuePolicy").ToString() == names[2], "A different solution inherited another queue override.");
        c.Call(store, "UpdateSolution", solution, c.Patch(empty, "QueuePolicy"));
        Check(Context.EffectiveValue<object>(c.Call(store, "Load", solution, empty), "QueuePolicy").ToString() == names[2], "Clearing solution queue did not restore global policy.");
        string good = File.ReadAllText(f.Global);
        foreach (string invalid in new[] { "", "0", "2", "3", "-1", "finishcurrentthenlatest", " FinishCurrentThenLatest", "FinishCurrentThenLatest ", "FinishCurrentThenLatest,ReadEveryReplyInOrder", "FuturePolicy" })
        {
            string bad = good.Replace("queuePolicy=\"ReadEveryReplyInOrder\"", "queuePolicy=\"" + invalid + "\"");
            File.WriteAllText(f.Global, bad);
            Refused<InvalidDataException>(() => c.Call(store, "ReadGlobal"), "Malformed named queue policy was accepted: " + invalid);
            Refused<InvalidDataException>(() => c.Call(store, "UpdateGlobal", c.Patch(finish, "QueuePolicy")), "Queue save overwrote corrupted policy.");
            Check(File.ReadAllText(f.Global) == bad, "Invalid queue data was silently reset.");
        }
        File.WriteAllText(f.Global, good);
        c.Call(store, "UpdateGlobal", c.Patch(empty, "QueuePolicy"));
        Check(!File.ReadAllText(f.Global).Contains("queuePolicy=") && Context.EffectiveValue<object>(c.Call(store, "Load", solution, empty), "QueuePolicy").ToString() == names[0], "Clearing global queue failed to restore built-in policy.");
        Check(File.ReadAllText(f.Legacy) == "Concise", "Queue updates changed the separate reading preference file.");
    }

    private static void VerifyQueueRuntime(Context c)
    {
        if (c.Dll == null) return;
        Type runtime = Assembly.LoadFrom(c.Dll).GetType("VsCopilotChatVoice.VisualStudio.VoiceRuntimeSettings", true)!;
        string[] fields = { "speech", "audio", "speakerEnabled", "queuePolicy", "micMode", "pillStyle" };
        object?[] original = fields.Select(name => runtime.GetField(name, Members)!.GetValue(null)).ToArray();
        int notifications = 0;
        EventHandler changed = (sender, args) => notifications++;
        EventInfo changedEvent = runtime.GetEvent("Changed", Members)!;
        Invoke(changedEvent.GetAddMethod(true)!, null, changed);
        try
        {
            object audio = original[1]!;
            void Set(object settings) => Invoke(runtime.GetMethod("Set", Members)!, null, settings, audio);
            object Value(string name) => runtime.GetProperty(name, Members)!.GetValue(null)!;
            Set(c.Effective(c.Values(speaker: true, queuePolicy: 2, micMode: 1), c.Values(queuePolicy: 0), c.Values(speaker: false, queuePolicy: 1, micMode: 0)));
            Check(Value("MicMode").ToString() == "Toggle", "Runtime did not publish the Window Mic mode.");
            Check(!(bool)Value("SpeakerEnabled") && Value("QueuePolicy").ToString() == "SwitchImmediatelyToLatest" && notifications == 1, "Runtime did not publish effective Speaker/queue together with one notification.");
            Set(c.Effective(c.Values(speaker: true, queuePolicy: 2, micMode: 1), c.Values(), c.Values()));
            Check(Value("MicMode").ToString() == "Hold", "Runtime lost inherited Mic mode.");
            Check((bool)Value("SpeakerEnabled") && Value("QueuePolicy").ToString() == "ReadEveryReplyInOrder" && notifications == 2, "Runtime lost inherited Speaker/queue.");
            Invoke(runtime.GetMethod("SetAudio", Members)!, null, audio);
            Check(Value("MicMode").ToString() == "Hold", "Audio update changed Mic mode.");
            Check((bool)Value("SpeakerEnabled") && Value("QueuePolicy").ToString() == "ReadEveryReplyInOrder", "Audio update reset Speaker/queue.");
            Refused<ArgumentNullException>(() => Invoke(runtime.GetMethod("Set", Members)!, null, null, audio), "Runtime accepted null effective settings.");
            Check((bool)Value("SpeakerEnabled") && Value("QueuePolicy").ToString() == "ReadEveryReplyInOrder" && notifications == 3, "Rejected runtime update changed state or notified.");
            Set(c.Effective(c.Values(), c.Values(), c.Values()));
            Check(Value("MicMode").ToString() == "Toggle", "Runtime failed the built-in Mic default.");
            Check(!(bool)Value("SpeakerEnabled") && Value("QueuePolicy").ToString() == "FinishCurrentThenLatest" && notifications == 4, "Runtime built-in defaults activate Speaker or change queue default.");
            foreach (var sample in new[] {
                (Global: c.Values(pillColor: "#112233", pillTransparency: 10), Solution: c.Values(pillColor: "#FF8040", pillTransparency: 30), Window: c.Values(pillColor: "#0080FF", pillTransparency: 80), Color: "#0080FF", Transparency: 80),
                (Global: c.Values(pillColor: "#112233", pillTransparency: 10), Solution: c.Values(pillColor: "#FF8040", pillTransparency: 30), Window: c.Values(), Color: "#FF8040", Transparency: 30),
                (Global: c.Values(pillColor: "#112233", pillTransparency: 10), Solution: c.Values(), Window: c.Values(), Color: "#112233", Transparency: 10),
                (Global: c.Values(), Solution: c.Values(), Window: c.Values(), Color: "#283593", Transparency: 30) })
            {
                Set(c.Effective(sample.Global, sample.Solution, sample.Window));
                object style = Value("PillStyle");
                Check(Property<string>(style, "Color") == sample.Color && Property<int>(style, "Transparency") == sample.Transparency,
                    "Runtime pill appearance did not follow scoped precedence/reset/defaults.");
            }
        }
        finally
        {
            Invoke(changedEvent.GetRemoveMethod(true)!, null, changed);
            for (int i = 0; i < fields.Length; i++) runtime.GetField(fields[i], Members)!.SetValue(null, original[i]);
        }
    }

    private static void VerifyNativeSolutionRuntime(Context c)
    {
        if (c.Dll == null) return;
        string root = Path.Combine(Environment.CurrentDirectory, ".settings-solution-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        Type? runtime = null;
        object? adapter = null;
        EventInfo? changedEvent = null;
        string[] fields = { "speech", "audio", "appearance", "speakerEnabled", "queuePolicy" };
        object?[]? original = null;
        int notifications = 0, presentations = 0;
        EventHandler changed = (sender, args) => notifications++;
        var errors = new List<Exception>();
        var registrations = new List<CancellationTokenRegistration>();
        void Await(Task task)
        {
            var watch = Stopwatch.StartNew();
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(10), DispatcherPriority.Background,
                (sender, args) => { if (task.IsCompleted || watch.Elapsed > TimeSpan.FromSeconds(5)) frame.Continue = false; }, Dispatcher.CurrentDispatcher);
            try { if (!task.IsCompleted) Dispatcher.PushFrame(frame); }
            finally { timer.Stop(); }
            if (!task.IsCompleted) throw new TimeoutException("Isolated scope playback did not retire.");
            task.GetAwaiter().GetResult();
        }
        try
        {
            Assembly assembly = Assembly.LoadFrom(c.Dll);
            runtime = assembly.GetType("VsCopilotChatVoice.VisualStudio.VoiceRuntimeSettings", true)!;
            original = fields.Select(name => runtime.GetField(name, Members)!.GetValue(null)).ToArray();
            changedEvent = runtime.GetEvent("Changed", Members)!;
            Invoke(changedEvent.GetAddMethod(true)!, null, changed);
            object Value(string name) => runtime.GetProperty(name, Members)!.GetValue(null)!;
            MethodInfo refresh = runtime.GetMethod("Refresh", Members)!;
            string legacy = Path.Combine(root, "reader-version.txt"), global = Path.Combine(root, "global.xml");
            File.WriteAllText(legacy, "Concise", new UTF8Encoding(false));
            object store = c.PreviewStore(new[] { "devenv.exe", "/RootSuffix", "Exp" }, "1", root);
            object empty = c.Values();
            const string a = @"C:\Examples\SolutionRuntimeA\Workspace.slnx", b = @"C:\Examples\SolutionRuntimeB\Workspace.slnx";
            string[] names = { "SpeakerEnabled", "VoiceName", "Rate", "Volume", "AudioPolicy", "DuckPercent", "Theme", "FontSize", "QueuePolicy" };
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(speaker: false, voice: "Global", rate: 1, volume: 90,
                audioPolicy: 1, duckPercent: 25, theme: 1, fontSize: 12, queuePolicy: 0), names));
            c.Call(store, "UpdateSolution", a, c.Patch(c.Values(speaker: true, voice: "Solution-A", rate: 3, volume: 71,
                audioPolicy: 2, duckPercent: 30, theme: 2, fontSize: 20, queuePolicy: 2), names));
            c.Call(store, "UpdateSolution", b, c.Patch(c.Values(speaker: false, voice: "Solution-B", rate: -4, volume: 41,
                audioPolicy: 0, duckPercent: 40, theme: 3, fontSize: 17, queuePolicy: 1), names));
            var persisted = Directory.GetFiles(root, "*.xml").ToDictionary(path => path, File.ReadAllText);
            object Refresh(string? solution, object window)
            {
                int before = notifications;
                object effective = Invoke(refresh, null, store, solution, window)!;
                Check(notifications == before + 1, "Scoped runtime refresh did not publish one complete snapshot.");
                return effective;
            }
            void Snapshot(bool enabled, string queue, string voice, int rate, int volume, int audio, int duck, int theme, double font)
            {
                Check((bool)Value("SpeakerEnabled") == enabled && Value("QueuePolicy").ToString() == queue,
                    "Solution transition retained stale Speaker/queue settings.");
                object speech = Value("Speech"), policy = Value("Audio"), appearance = Value("Appearance");
                Check(Property<string>(speech, "Voice") == voice && Property<int>(speech, "Rate") == rate && Property<int>(speech, "Volume") == volume,
                    "Solution transition retained another owner's speech preferences.");
                Check(Convert.ToInt32(Property<object>(policy, "Policy")) == audio && Property<int>(policy, "DuckPercent") == duck &&
                    Property<int>(appearance, "Theme") == theme && Property<double>(appearance, "FontSize") == font,
                    "Solution transition lost scoped audio or appearance.");
            }
            Refresh(a, empty);
            Snapshot(true, "ReadEveryReplyInOrder", "Solution-A", 3, 71, 2, 30, 2, 20);

            Type adapterType = assembly.GetType("VsCopilotChatVoice.VisualStudio.NativeReplyPlayback", true)!;
            Type originType = assembly.GetType("VsCopilotChatVoice.History.CapturedConversationIdentity", true)!;
            Type viewType = assembly.GetType("VsCopilotChatVoice.VisualStudio.NativeReaderView", true)!;
            Type pendingType = typeof(TaskCompletionSource<>).MakeGenericType(viewType);
            object pending = Activator.CreateInstance(pendingType)!;
            object pendingTask = pendingType.GetProperty("Task")!.GetValue(pending)!;
            ConstructorInfo constructor = adapterType.GetConstructors(Members).Single();
            Type callbackType = constructor.GetParameters()[2].ParameterType;
            var replyParameter = Expression.Parameter(callbackType.GetGenericArguments()[0], "reply");
            var tokenParameter = Expression.Parameter(typeof(CancellationToken), "cancellation");
            Action<object, CancellationToken> present = (reply, token) =>
            {
                presentations++;
                registrations.Add(token.Register(() => Invoke(pendingType.GetMethod("TrySetCanceled", Type.EmptyTypes)!, pending)));
            };
            Delegate callback = Expression.Lambda(callbackType, Expression.Block(
                Expression.Invoke(Expression.Constant(present), Expression.Convert(replyParameter, typeof(object)), tokenParameter),
                Expression.Constant(pendingTask, typeof(Task<>).MakeGenericType(viewType))), replyParameter, tokenParameter).Compile();
            adapter = Invoke(constructor, null, Dispatcher.CurrentDispatcher,
                Activator.CreateInstance(originType, Guid.NewGuid(), Guid.NewGuid(), "scope-runtime-test"), callback,
                new Action<Exception>(errors.Add), CancellationToken.None)!;
            Type queueType = assembly.GetType("VsCopilotChatVoice.History.ReplyQueuePolicy", true)!;
            void Preferences() => Invoke(adapterType.GetMethod("SetPreferences", Members)!, adapter,
                (bool)Value("SpeakerEnabled"), Enum.ToObject(queueType, Convert.ToInt32(Value("QueuePolicy"))), false);
            void Receive(string id)
            {
                Type blockType = assembly.GetType("VsCopilotChatVoice.History.CapturedReplyBlock", true)!;
                Array blocks = Array.CreateInstance(blockType, 1);
                const string text = "Synthetic scope reply.";
                blocks.SetValue(Invoke(blockType.GetConstructors(Members).Single(), null, "body", "paragraph", text, 0), 0);
                object reply = Invoke(assembly.GetType("VsCopilotChatVoice.History.CapturedReply", true)!.GetConstructors(Members).Single(),
                    null, id, blocks, null, null, text.Length, DateTimeOffset.UtcNow)!;
                Invoke(adapterType.GetMethod("Receive", Members)!, adapter, reply, true);
            }
            Preferences(); Receive("A-current"); Receive("A-queued");
            object driver = EditorField<object>(adapter, "driver"), playbackPolicy = EditorField<object>(driver, "policy");
            Check(presentations == 1 && Property<IReadOnlyCollection<string>>(playbackPolicy, "PendingReplyIds").Count == 1,
                "Scope fixture did not exercise an active owner with a real queued reply.");
            Task starting = EditorField<Task>(adapter, "commandWork");
            Refresh(b, empty); Preferences();
            Snapshot(false, "SwitchImmediatelyToLatest", "Solution-B", -4, 41, 0, 40, 3, 17);
            Check(Property<IReadOnlyCollection<string>>(playbackPolicy, "PendingReplyIds").Count == 0 &&
                registrations.Count == 1 && ((Task)pendingTask).IsCanceled,
                "Passive solution Off did not immediately cancel old presentation and flush its queue.");
            Await(EditorField<Task>(adapter, "commandWork")); Await(starting);
            Receive("B-off");
            Refresh(a, empty); Preferences();
            Refresh(null, empty); Preferences();
            Snapshot(false, "FinishCurrentThenLatest", "Global", 1, 90, 1, 25, 1, 12);
            object window = c.Values(speaker: true, voice: "Window", rate: 0, volume: 57,
                audioPolicy: 2, duckPercent: 60, theme: 0, fontSize: 15, queuePolicy: 0);
            foreach (string? solution in new string?[] { a, b, null })
            {
                object effective = Refresh(solution, window); Preferences();
                Snapshot(true, "FinishCurrentThenLatest", "Window", 0, 57, 2, 60, 0, 15);
                Check(Context.Origin(effective, "SpeakerEnabled") == "Window", "Solution switch discarded live window precedence.");
            }
            Refresh(a, c.Values(speaker: false)); Preferences();
            Check(!(bool)Value("SpeakerEnabled") && Context.Origin(c.Call(store, "Load", a, c.Values(speaker: false)), "SpeakerEnabled") == "Window",
                "Persisted solution On bypassed Window Off.");
            Check(presentations == 1 && Property<object>(adapter, "Phase").ToString() == "Stopped" && errors.Count == 0 &&
                Property<IReadOnlyCollection<string>>(playbackPolicy, "PendingReplyIds").Count == 0,
                "Passive A/B/no-solution/window refresh enabled replay or resumed retired queued history.");
            Check(persisted.All(pair => File.ReadAllText(pair.Key) == pair.Value) && File.ReadAllText(legacy) == "Concise",
                "Passive scope refresh wrote preferences or changed the separate remembered version.");
            int beforeFailure = notifications;
            object speechBeforeFailure = Value("Speech");
            string validGlobal = File.ReadAllText(global);
            File.WriteAllText(global, "<invalid-settings/>");
            Refused<InvalidDataException>(() => Invoke(refresh, null, store, b, empty), "Corrupt scope refresh silently defaulted runtime settings.");
            Check(notifications == beforeFailure && ReferenceEquals(Value("Speech"), speechBeforeFailure), "Failed scope read published a partial/default snapshot.");
            File.WriteAllText(global, validGlobal);
            Refused<ArgumentException>(() => Invoke(refresh, null, store, "relative.slnx", empty), "Invalid runtime solution silently became no-solution.");
            Refused<ArgumentNullException>(() => Invoke(refresh, null, null, b, empty), "Runtime refresh accepted an absent store.");

            // Verify the compiled package's supported wiring without hosting VS or using its real solution/preferences.
            IEnumerable<MethodBase> Calls(MethodInfo method)
            {
                var async = method.GetCustomAttribute<System.Runtime.CompilerServices.AsyncStateMachineAttribute>();
                if (async != null) method = async.StateMachineType.GetMethod("MoveNext", Members)!;
                byte[] il = method.GetMethodBody()!.GetILAsByteArray()!;
                var codes = typeof(System.Reflection.Emit.OpCodes).GetFields(BindingFlags.Static | BindingFlags.Public)
                    .Where(field => field.FieldType == typeof(System.Reflection.Emit.OpCode))
                    .Select(field => (System.Reflection.Emit.OpCode)field.GetValue(null)!).ToDictionary(code => unchecked((ushort)code.Value));
                for (int p = 0; p < il.Length;)
                {
                    ushort code = il[p++];
                    if (code == 0xfe) code = (ushort)(0xfe00 | il[p++]);
                    var operand = codes[code].OperandType;
                    if (operand == System.Reflection.Emit.OperandType.InlineMethod)
                        yield return method.Module.ResolveMethod(BitConverter.ToInt32(il, p));
                    switch (operand)
                    {
                        case System.Reflection.Emit.OperandType.InlineNone: break;
                        case System.Reflection.Emit.OperandType.ShortInlineBrTarget:
                        case System.Reflection.Emit.OperandType.ShortInlineI:
                        case System.Reflection.Emit.OperandType.ShortInlineVar: p++; break;
                        case System.Reflection.Emit.OperandType.InlineVar: p += 2; break;
                        case System.Reflection.Emit.OperandType.InlineI8:
                        case System.Reflection.Emit.OperandType.InlineR: p += 8; break;
                        case System.Reflection.Emit.OperandType.InlineSwitch: p += 4 + 4 * BitConverter.ToInt32(il, p); break;
                        default: p += 4; break;
                    }
                }
            }
            Type package = assembly.GetType("VsCopilotChatVoice.VisualStudio.VoicePackage", true)!;
            Type solutionEvents = package.GetInterfaces().Single(type => type.FullName == "Microsoft.VisualStudio.Shell.Interop.IVsSolutionEvents");
            InterfaceMapping events = package.GetInterfaceMap(solutionEvents);
            foreach (string callbackName in new[] { "OnAfterOpenSolution", "OnAfterCloseSolution" })
            {
                MethodInfo target = events.TargetMethods[Array.FindIndex(events.InterfaceMethods, method => method.Name == callbackName)];
                Check(Calls(target).Any(method => method.Name == "RefreshSolutionSettings"), "Compiled solution lifecycle callback omitted passive scope refresh.");
            }
            Check(Calls(package.GetMethod("InitializeAsync", Members)!).Any(method => method.Name == "AdviseSolutionEvents") &&
                Calls(package.GetMethod("Dispose", Members, null, new[] { typeof(bool) }, null)!).Any(method => method.Name == "UnadviseSolutionEvents"),
                "Compiled package did not subscribe/unsubscribe supported native solution events.");
            MethodBase[] admission = Calls(package.GetMethod("ReceiveNativeReplyAsync", Members)!).ToArray();
            int receive = Array.FindIndex(admission, method => method.DeclaringType == adapterType && method.Name == "Receive");
            Check(receive >= 0 && admission.Take(receive).Any(method => method.Name == "UpdateRuntimeSettings"),
                "Compiled native reply admission did not refresh current scoped preferences first.");
            var passive = Calls(package.GetMethod("RefreshSolutionSettings", Members)!).Concat(
                package.GetMethods(Members).Where(method => method.Name == "UpdateRuntimeSettings").SelectMany(Calls)).ToArray();
            Check(passive.Any(method => method.DeclaringType == runtime && method.Name == "Refresh") &&
                passive.Any(method => method.Name == "SuspendPlaybackForSettingsFailure") &&
                !passive.Any(method => method.Name == "EnableNativeSpeakerAsync" || method.Name == "LatestAsync" || method.Name == "PlayLatest"),
                "Passive scope wiring omitted refresh/failure suspension or requested enable/history replay.");
            Await((Task)Invoke(adapterType.GetMethod("RetireAsync", Members)!, adapter)!);
        }
        finally
        {
            try
            {
                if (adapter != null) Await((Task)Invoke(adapter.GetType().GetMethod("RetireAsync", Members)!, adapter)!);
            }
            finally
            {
                foreach (CancellationTokenRegistration registration in registrations) registration.Dispose();
                if (changedEvent != null) Invoke(changedEvent.GetRemoveMethod(true)!, null, changed);
                if (runtime != null && original != null)
                    for (int i = 0; i < fields.Length; i++) runtime.GetField(fields[i], Members)!.SetValue(null, original[i]);
                AppDomain.CurrentDomain.AssemblyResolve -= resolve;
                SynchronizationContext.SetSynchronizationContext(originalContext);
                Directory.Delete(root, true);
            }
        }
    }

    private static T EditorField<T>(object editor, string name) =>
        (T)(editor.GetType().GetField(name, Members) ?? throw new MissingFieldException(name)).GetValue(editor)!;

    private static void VerifyPillColorPreview(object editor)
    {
        var view = (FrameworkElement)editor;
        var color = EditorField<TextBox>(editor, "pillColor");
        var transparency = EditorField<Slider>(editor, "pillTransparency");
        var timer = EditorField<DispatcherTimer>(editor, "saveTimer");
        string originalText = color.Text;
        double originalTransparency = transparency.Value;
        object originalBackground = view.ReadLocalValue(Control.BackgroundProperty);
        MethodInfo apply = editor.GetType().GetMethod("ApplyPillColorPreview", Members)!;
        Color Fill() => ((SolidColorBrush)color.Background).Color;
        Color Ink() => ((SolidColorBrush)color.Foreground).Color;
        try
        {
            bool pending = timer.IsEnabled;
            Invoke(apply, editor, false);
            Check(Fill() == Color.FromArgb(128, 0, 96, 100), "Loaded pill colour/transparency was not previewed in the textbox.");
            Check(timer.IsEnabled == pending, "Refreshing the pill preview queued a settings write.");
            foreach (var sample in new[] {
                (Text: "#000000", Transparency: 0, Backdrop: Colors.White, Ink: Colors.White),
                (Text: "#FFFFFF", Transparency: 0, Backdrop: Colors.Black, Ink: Colors.Black),
                (Text: "#00FF00", Transparency: 0, Backdrop: Colors.Black, Ink: Colors.Black),
                (Text: "#FF0000", Transparency: 0, Backdrop: Colors.White, Ink: Colors.Black),
                (Text: "#000000", Transparency: 80, Backdrop: Colors.White, Ink: Colors.Black),
                (Text: "#FFFFFF", Transparency: 80, Backdrop: Colors.Black, Ink: Colors.White) })
            {
                view.SetValue(Control.BackgroundProperty, new SolidColorBrush(sample.Backdrop));
                color.Text = sample.Text;
                transparency.Value = sample.Transparency;
                Invoke(apply, editor, false);
                Check(Ink() == sample.Ink, "Pill preview text contrast ignored the composited background: " + sample.Text + "/" + sample.Transparency);
                Check(color.Opacity == 1 && Ink().A == 255 && ((SolidColorBrush)color.CaretBrush).Color == Ink(),
                    "Pill transparency faded the text/caret or made the caret unreadable.");
            }
            color.Text = "#123456";
            transparency.Value = 30;
            Invoke(apply, editor, false);
            Check(Fill() == Color.FromArgb(178, 18, 52, 86), "Pill colour preview did not use 30-percent transparency.");
            transparency.Value = 80;
            if (!SystemParameters.HighContrast)
                Check(Fill() == Color.FromArgb(51, 18, 52, 86), "Moving the transparency slider did not immediately update the preview alpha.");
            color.Text = "#ABCDEF";
            if (!SystemParameters.HighContrast)
                Check(Fill() == Color.FromArgb(51, 171, 205, 239), "Typing a valid hex colour did not immediately update the preview RGB.");
            color.Text = "#ZZZZZZ";
            Invoke(apply, editor, false);
            Check(Fill() == Color.FromArgb(51, 0, 96, 100), "An invalid colour did not keep the previously saved colour in the preview.");
            color.Text = "";
            Invoke(apply, editor, false);
            Check(Fill() == Color.FromArgb(51, 40, 53, 147), "Clearing the colour did not preview the inherited/default colour.");
            color.Text = originalText;
            Invoke(apply, editor, true);
            Check(Fill() == SystemColors.WindowColor && Ink() == SystemColors.WindowTextColor &&
                ((SolidColorBrush)color.CaretBrush).Color == SystemColors.WindowTextColor,
                "High Contrast did not replace the alpha preview with opaque system colours.");
            Invoke(apply, editor, false);
            Check(Fill() == Color.FromArgb(51, 0, 96, 100) && color.Text == originalText && transparency.Value == 80,
                "Leaving High Contrast lost the selected colour/transparency or kept the system fill.");
        }
        finally
        {
            if (originalBackground == DependencyProperty.UnsetValue) view.ClearValue(Control.BackgroundProperty);
            else view.SetValue(Control.BackgroundProperty, originalBackground);
            color.Text = originalText;
            transparency.Value = originalTransparency;
            Invoke(editor.GetType().GetMethod("UpdatePillColorLook", Members)!, editor);
        }
    }

    private static void VerifyPillColorPicker(Context c)
    {
        if (c.Dll == null) return;
        using var f = new Fixture();
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        object? editor = null;
        try
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            object store = c.Store(f.Root, f.Legacy), window = c.Values();
            string solution = @"C:\Examples\ColourPicker\Workspace.slnx";
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(pillColor: "#006064", pillTransparency: 50, rate: 3), "PillColor", "PillTransparency", "Rate"));
            string globalBefore = File.ReadAllText(f.Global);
            Type valuesType = window.GetType();
            Func<object> getWindow = () => window;
            Delegate provider = Expression.Lambda(typeof(Func<>).MakeGenericType(valuesType),
                Expression.Convert(Expression.Invoke(Expression.Constant(getWindow)), valuesType)).Compile();
            Action<object> setWindow = value => window = value;
            Delegate setter = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(valuesType), setWindow.Target, setWindow.Method);
            int notifications = 0, calls = 0;
            var errors = new List<Exception>();
            Type editorType = Assembly.LoadFrom(c.Dll).GetType("VsCopilotChatVoice.VisualStudio.SettingsView", true)!;
            editor = Invoke(editorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(), null,
                store, solution, Path.Combine(f.Root, "unused-worker.exe"), provider, setter,
                new Action(() => notifications++), new Action<Exception>(errors.Add))!;
            var color = EditorField<TextBox>(editor, "pillColor");
            var button = EditorField<Button>(editor, "pillColorChoose");
            var scope = EditorField<ComboBox>(editor, "scope");
            var transparency = EditorField<Slider>(editor, "pillTransparency");
            PropertyInfo picker = editorType.GetProperty("PickPillColor", Members)!;
            Check(AutomationProperties.GetName(button) == "Choose pill colour" && button.IsEnabled &&
                ((string)button.ToolTip).Contains("custom RGB"), "Pill colour picker lacks an enabled, accessible custom-colour action.");
            picker.SetValue(editor, new Func<string, string?>(initial => { calls++; Check(initial == "#006064", "Picker did not start with the inherited colour."); return null; }));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(calls == 1 && notifications == 0 && color.Text == "#006064" && transparency.Value == 50 && File.ReadAllText(f.Global) == globalBefore,
                "Cancelling the colour picker changed settings or the preview controls.");
            picker.SetValue(editor, new Func<string, string?>(_ => "#abcdef"));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            object saved = c.Call(store, "ReadSolution", solution);
            Check(color.Text == "#ABCDEF" && Context.Value<string?>(saved, "PillColor") == "#ABCDEF" && notifications == 1,
                "Choosing a custom colour did not update and save the selected Solution scope once.");
            Check(Context.Value<int?>(saved, "PillTransparency") == null && transparency.Value == 50 && File.ReadAllText(f.Global) == globalBefore,
                "Choosing a colour overrode inherited transparency or wrote Global settings.");
            var timer = EditorField<DispatcherTimer>(editor, "saveTimer");
            color.Text = "";
            Check(timer.IsEnabled, "Clearing a saved override did not queue the debounced edit.");
            Invoke(editorType.GetMethod("RestorePillColorDisplay", Members)!, editor);
            Check(Context.Value<string?>(c.Call(store, "ReadSolution", solution), "PillColor") == null &&
                color.Text == "#006064" && (color.Tag as string) == "inherited" && notifications == 2,
                "Focus loss before debounce restored the saved override instead of persisting its explicit clear.");
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            Invoke(editorType.GetMethod("RestorePillColorDisplay", Members)!, editor);
            Check(Context.Value<string?>(c.Call(store, "ReadSolution", solution), "PillColor") == null && notifications == 2 &&
                File.ReadAllText(f.Global) == globalBefore && Context.Value<int?>(c.Call(store, "ReadSolution", solution), "PillTransparency") == null,
                "The inherited display became an override or focus restoration saved unrelated settings.");
            scope.SelectedIndex = 0;
            picker.SetValue(editor, new Func<string, string?>(_ => "#112233"));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Context.Value<string?>(c.Call(store, "ReadGlobal"), "PillColor") == "#112233" &&
                Context.Value<int?>(c.Call(store, "ReadGlobal"), "PillTransparency") == 50 && Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 3,
                "Global colour selection lost transparency or an unrelated setting.");
            scope.SelectedIndex = 2;
            picker.SetValue(editor, new Func<string, string?>(_ => "#123456"));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Property<string?>(window, "PillColor") == "#123456" && Property<int?>(window, "PillTransparency") == null,
                "Temporary Window colour selection was not a narrow override.");
            int beforeFailure = notifications;
            picker.SetValue(editor, new Func<string, string?>(_ => throw new System.ComponentModel.Win32Exception("Synthetic colour dialog failure.")));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(errors.Count == 1 && notifications == beforeFailure && color.Text == "#123456" &&
                EditorField<TextBlock>(editor, "status").Text.StartsWith("Pill colour could not be chosen:", StringComparison.Ordinal),
                "Colour dialog failure was hidden or changed the existing colour.");
            picker.SetValue(editor, new Func<string, string?>(_ => "invalid"));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(errors.Count == 2 && errors[1] is InvalidDataException && notifications == beforeFailure && color.Text == "#123456",
                "An invalid picker result was accepted or silently ignored.");
            picker.SetValue(editor, new Func<string, string?>(_ => { calls++; return "#FFFFFF"; }));
            ((IDisposable)editor).Dispose();
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(calls == 1 && notifications == beforeFailure && File.ReadAllText(f.Legacy) == "Concise",
                "Disposed picker opened a dialog, saved settings or changed the isolated reading preference.");
        }
        finally
        {
            try { if (editor is IDisposable disposable) disposable.Dispose(); }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolve;
                SynchronizationContext.SetSynchronizationContext(originalContext);
            }
        }
    }

    private static void VerifyHoldKeyEditor(Context c)
    {
        if (c.Dll == null) return;
        using var f = new Fixture();
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        object? editor = null;
        try
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            object store = c.Store(f.Root, f.Legacy), window = c.Values();
            string solution = @"C:\Examples\Editor\Workspace.slnx";
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(speaker: false, voice: "Voice-A", rate: 5,
                volume: 70, audioPolicy: 1, duckPercent: 40, theme: 2, fontSize: 20, pillColor: "#006064",
                pillTransparency: 50, holdKey: 1), Enum.GetNames(typeof(VoiceSetting))));
            string globalBefore = File.ReadAllText(f.Global);
            int notifications = 0, windowWrites = 0;
            var errors = new List<Exception>();
            Type valuesType = window.GetType();
            Delegate provider = Expression.Lambda(typeof(Func<>).MakeGenericType(valuesType), Expression.Constant(window, valuesType)).Compile();
            Action<object> setWindow = value => windowWrites++;
            Delegate setter = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(valuesType), setWindow.Target, setWindow.Method);
            Type editorType = Assembly.LoadFrom(c.Dll).GetType("VsCopilotChatVoice.VisualStudio.SettingsView", true)!;
            editor = Invoke(editorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(), null,
                store, solution, Path.Combine(f.Root, "unused-worker.exe"), provider, setter,
                new Action(() => notifications++), new Action<Exception>(errors.Add))!;
            var scope = EditorField<ComboBox>(editor, "scope");
            var key = EditorField<ComboBox>(editor, "holdKey");
            Check(AutomationProperties.GetName(key) == "Recording key" && UIElementAutomationPeer.CreatePeerForElement(key).GetName() == "Recording key",
                "The visible recording-key selector kept its Hold-only accessible label.");
            Check(((string)key.ToolTip).Contains("following the selected recording mode") && ((string)key.ToolTip).Contains("tap to start/stop") &&
                ((string)key.ToolTip).Contains("hold and release"), "The recording-key tooltip did not explain both modes.");
            var rate = EditorField<Slider>(editor, "rate");
            var volume = EditorField<Slider>(editor, "volume");
            var timer = EditorField<DispatcherTimer>(editor, "saveTimer");
            var status = EditorField<TextBlock>(editor, "status");
            var statusPeer = UIElementAutomationPeer.CreatePeerForElement(status);
            Check(AutomationProperties.GetAutomationId(status) == "VoiceSettingsStatus", "Settings status has no stable automation identity.");
            Check(statusPeer.GetLiveSetting() == AutomationLiveSetting.Polite, "Settings status is not a polite live region.");
            Check(statusPeer.GetName() == status.Text, "Settings status accessible Name differs from displayed text.");
            Check(scope.SelectedIndex == 1 && key.SelectedIndex == 0 && key.IsEnabled && !timer.IsEnabled, "Editor initialization changed hold-key scope or queued a save.");
            Check(notifications == 0 && errors.Count == 0, "Loading the editor saved settings or reported an error.");
            key.SelectedIndex = 1;
            Check(statusPeer.GetName() == status.Text && status.Text.StartsWith("Recording key saved", StringComparison.Ordinal), "Successful settings save is absent from the live status peer.");
            object saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<object>(saved, "HoldKey").ToString() == "LeftCtrl", "The actual selector did not save explicit Left Ctrl.");
            foreach (string name in Enum.GetNames(typeof(VoiceSetting)).Where(name => name != "HoldKey"))
                Check(Context.Value<object?>(saved, name) == null, "Hold-key selection wrote an unrelated inherited field: " + name);
            object effective = c.Call(store, "Load", solution, c.Values());
            Check(Context.EffectiveValue<int>(effective, "Rate") == 5 && Context.EffectiveValue<int>(effective, "Volume") == 70, "Hold-key selection changed inherited speech settings.");
            Check(Context.EffectiveValue<int>(effective, "AudioPolicy") == 1 && Context.EffectiveValue<int>(effective, "DuckPercent") == 40 && Context.EffectiveValue<int>(effective, "Theme") == 2 && Context.EffectiveValue<int>(effective, "FontSize") == 20, "Hold-key selection changed inherited audio/appearance settings.");
            Check(File.ReadAllText(f.Global) == globalBefore && notifications == 1 && errors.Count == 0, "Solution hold-key save changed global settings or did not notify once.");
            Check(Property<object?>(EditorField<object>(editor, "loadedOverrides"), "Rate") == null && !timer.IsEnabled, "Hold-key save replaced loaded inheritance or queued an all-fields save.");

            rate.Value = 7; volume.Value = 45;
            Check(timer.IsEnabled, "Slider edits did not queue their existing delayed save.");
            key.SelectedIndex = 2;
            Check(timer.IsEnabled && rate.Value == 7 && volume.Value == 45, "Hold-key save flushed, cancelled or reloaded pending slider edits.");
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<int?>(saved, "Rate") == null && Context.Value<int?>(saved, "Volume") == null && Context.Value<object>(saved, "HoldKey").ToString() == "RightCtrl", "Hold-key save prematurely persisted pending sliders.");
            Check(Property<object?>(EditorField<object>(editor, "loadedOverrides"), "Rate") == null, "Hold-key merge consumed a pending slider override.");
            key.SelectedIndex = 0;
            Check(Context.Value<object?>(c.Call(store, "ReadSolution", solution), "HoldKey") == null && timer.IsEnabled && rate.Value == 7 && volume.Value == 45, "Use inherited value lost pending edits or failed to clear HoldKey.");
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            saved = c.Call(store, "ReadSolution", solution);
            Check(!timer.IsEnabled && Context.Value<int?>(saved, "Rate") == 7 && Context.Value<int?>(saved, "Volume") == 45, "Pending sliders did not save through their original flush path.");
            Check(Context.Value<object?>(saved, "HoldKey") == null && File.ReadAllText(f.Global) == globalBefore, "Delayed slider save restored a cleared key or changed global values.");
            ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<int?>(saved, "Rate") == null && Context.Value<object?>(saved, "HoldKey") == null && key.SelectedIndex == 0, "Solution Reset did not preserve its all-fields inheritance behavior.");

            scope.SelectedIndex = 2;
            Check(!key.IsEnabled, "Window-scope selector is not read-only.");
            // The colour box shows the colour in use (here the global one) when this scope sets none, dimmed, and leaving it unchanged saves nothing.
            var shownColor = EditorField<TextBox>(editor, "pillColor");
            Check(shownColor.Text == "#006064" && (shownColor.Tag as string) == "inherited", "The pill colour box did not show the inherited colour: '" + shownColor.Text + "'.");
            Check(shownColor.FontStyle == FontStyles.Italic, "Inherited pill colour is not distinguishable without dimming the preview text.");
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            Check(windowWrites == 0 && !timer.IsEnabled, "Showing the inherited colour saved something.");
            shownColor.Text = "#112233";
            Check((shownColor.Tag as string) == null && timer.IsEnabled, "Typing a colour did not clear the inherited look or queue a save.");
            shownColor.Text = "#006064";
            Check((shownColor.Tag as string) == "inherited", "Typing the inherited colour back did not restore the inherited look.");
            timer.Stop();
            shownColor.Text = "";
            Invoke(editorType.GetMethod("RestorePillColorDisplay", Members)!, editor);
            Check(shownColor.Text == "#006064" && (shownColor.Tag as string) == "inherited", "A cleared colour box did not go back to showing the inherited colour.");
            timer.Stop();
            long revision = Property<long>(c.Call(store, "ReadSolution", solution), "Revision");
            int before = notifications;
            key.SelectedIndex = 1;
            Check(windowWrites == 0 && notifications == before && Property<long>(c.Call(store, "ReadSolution", solution), "Revision") == revision, "A synthetic Window-scope selection bypassed the save guard.");
            scope.SelectedIndex = 0;
            Check(key.IsEnabled && key.SelectedIndex == 2 && File.ReadAllText(f.Global) == globalBefore, "Loading Global scope caused a hold-key write.");
            key.SelectedIndex = 1;
            Check(Context.Value<object>(c.Call(store, "ReadGlobal"), "HoldKey").ToString() == "LeftCtrl" && Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 5, "Global selector changed unrelated saved values.");
            key.SelectedIndex = 0;
            Check(Context.Value<object?>(c.Call(store, "ReadGlobal"), "HoldKey") == null && Context.Value<string>(c.Call(store, "ReadGlobal"), "VoiceName") == "Voice-A", "Global inheritance reset discarded another saved field.");
            string beforeFailure = File.ReadAllText(f.Global);
            before = notifications;
            using (var held = new FileStream(f.Global + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                key.SelectedIndex = 2;
            Check(errors.Count == 1 && errors[0] is TimeoutException && notifications == before && File.ReadAllText(f.Global) == beforeFailure, "Failed selector save was not reported or modified settings.");
            Check(EditorField<TextBlock>(editor, "status").Text.StartsWith("Recording key was not saved:", StringComparison.Ordinal) && Property<object?>(EditorField<object>(editor, "loadedOverrides"), "HoldKey") == null, "Failed selector save changed the loaded snapshot or hid the error.");
            Check(statusPeer.GetName() == status.Text && statusPeer.GetName().StartsWith("Recording key was not saved:", StringComparison.Ordinal), "Settings save failure is absent from the live status peer.");
            key.SelectedIndex = 1;
            Check(Context.Value<object>(c.Call(store, "ReadGlobal"), "HoldKey").ToString() == "LeftCtrl" && notifications == before + 1, "Explicit selection did not recover after the settings lock was released.");
            Check(File.ReadAllText(f.Legacy) == "Concise" && windowWrites == 0 && !timer.IsEnabled, "Editor changed the isolated legacy preference, Window scope or pending-save state.");
            var color = EditorField<TextBox>(editor, "pillColor");
            string? oldColor = Context.Value<string?>(c.Call(store, "ReadGlobal"), "PillColor");
            color.Text = "#ZZZZZZ";
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            Check(EditorField<TextBlock>(editor, "status").Text.StartsWith("Pill colour must be", StringComparison.Ordinal) &&
                Context.Value<string?>(c.Call(store, "ReadGlobal"), "PillColor") == oldColor,
                "A successful unrelated save hid invalid-colour fallback or replaced the previous colour.");
            color.Text = oldColor ?? "";
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            VerifyPillColorPreview(editor);
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            Check(Context.Value<string?>(c.Call(store, "ReadGlobal"), "PillColor") == oldColor &&
                Context.Value<int?>(c.Call(store, "ReadGlobal"), "PillTransparency") == 50,
                "Preview refresh or restoring its controls changed the saved pill appearance.");
            string validGlobal = File.ReadAllText(f.Global);
            File.WriteAllText(f.Global, "<broken-settings>");
            int errorsBeforeLoad = errors.Count;
            Check(!(bool)Invoke(editorType.GetMethod("LoadScope", Members)!, editor)! && errors.Count == errorsBeforeLoad + 1 &&
                EditorField<TextBlock>(editor, "status").Text.StartsWith("Settings could not be loaded:", StringComparison.Ordinal),
                "Failed scope refresh returned success or hid its load failure notice.");
            File.WriteAllText(f.Global, validGlobal);
            Check((bool)Invoke(editorType.GetMethod("LoadScope", Members)!, editor)!, "Restored isolated settings could not reload.");
            rate.Value = 6;
            Check(timer.IsEnabled, "Cleanup regression did not queue a pending isolated save.");
            ((IDisposable)editor).Dispose();
            Check(!timer.IsEnabled && EditorField<bool>(editor, "disposed") && EditorField<CancellationTokenSource>(editor, "lifetime").IsCancellationRequested,
                "Settings disposal retained the timer or pending discovery/preview lifetime.");
            string afterClose = File.ReadAllText(f.Global);
            int afterNotifications = notifications;
            rate.Value = 8; key.SelectedIndex = 2;
            Invoke(editorType.GetMethod("UpdateSolutionPath", Members)!, editor, new object[] { null! });
            ((IDisposable)editor).Dispose();
            Check(!timer.IsEnabled && notifications == afterNotifications && File.ReadAllText(f.Global) == afterClose,
                "Disposed settings callbacks wrote preferences, restarted the timer or repeated teardown.");
            Check(Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 6 && File.ReadAllText(f.Legacy) == "Concise",
                "Disposal lost the pending save or changed the isolated legacy preference.");
        }
        finally
        {
            try { if (editor is IDisposable disposable) disposable.Dispose(); }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolve;
                SynchronizationContext.SetSynchronizationContext(originalContext);
            }
        }
    }

    private static void VerifyQueuePolicyEditor(Context c)
    {
        if (c.Dll == null) return;
        using var f = new Fixture();
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        object? editor = null;
        try
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            object store = c.Store(f.Root, f.Legacy), window = c.Values(speaker: false, volume: 35);
            string solution = @"C:\Examples\QueueEditor\Workspace.slnx";
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(speaker: true, rate: 5, volume: 70, holdKey: 1, queuePolicy: 2),
                "SpeakerEnabled", "Rate", "Volume", "HoldKey", "QueuePolicy"));
            string globalBefore = File.ReadAllText(f.Global);
            int notifications = 0, windowWrites = 0;
            var errors = new List<Exception>();
            Type valuesType = window.GetType();
            Func<object> getWindow = () => window;
            Delegate provider = Expression.Lambda(typeof(Func<>).MakeGenericType(valuesType),
                Expression.Convert(Expression.Invoke(Expression.Constant(getWindow)), valuesType)).Compile();
            Action<object> setWindow = value => { window = value; windowWrites++; };
            Delegate setter = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(valuesType), setWindow.Target, setWindow.Method);
            Type editorType = Assembly.LoadFrom(c.Dll).GetType("VsCopilotChatVoice.VisualStudio.SettingsView", true)!;
            editor = Invoke(editorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(), null, store, solution, Path.Combine(f.Root, "unused-worker.exe"),
                provider, setter, new Action(() => notifications++), new Action<Exception>(errors.Add))!;
            var scope = EditorField<ComboBox>(editor, "scope");
            var queue = EditorField<ComboBox>(editor, "queuePolicy");
            var rate = EditorField<Slider>(editor, "rate");
            var timer = EditorField<DispatcherTimer>(editor, "saveTimer");
            var speaker = EditorField<CheckBox>(editor, "speaker");
            Check(scope.SelectedIndex == 1 && queue.SelectedIndex == 0 && queue.IsEnabled && queue.Items.Count == 4, "Queue editor did not start in inherited solution scope with all three policies.");
            Check(queue.Items[0].ToString()!.Contains("read every reply in order") && AutomationProperties.GetName(queue) == "New replies", "Queue inheritance label or accessible name was missing.");
            Check(notifications == 0 && !timer.IsEnabled && errors.Count == 0, "Loading queue editor saved or notified.");
            queue.SelectedIndex = 1;
            object saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<object>(saved, "QueuePolicy").ToString() == "FinishCurrentThenLatest" && notifications == 1, "Explicit default queue selection did not save once.");
            foreach (string name in Enum.GetNames(typeof(VoiceSetting)).Where(name => name != "QueuePolicy"))
                Check(Context.Value<object?>(saved, name) == null, "Queue selection wrote unrelated inherited field: " + name);
            Check(File.ReadAllText(f.Global) == globalBefore && EditorField<object?>(editor, "previewHost") == null && !timer.IsEnabled, "Queue selection changed Global, started Preview or queued a slider save.");
            rate.Value = 7;
            Check(timer.IsEnabled, "Queue editor did not retain existing slider debounce.");
            queue.SelectedIndex = 2;
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<object>(saved, "QueuePolicy").ToString() == "SwitchImmediatelyToLatest" && Context.Value<int?>(saved, "Rate") == null && rate.Value == 7 && timer.IsEnabled, "Queue selection consumed pending sliders or failed immediate save.");
            queue.SelectedIndex = 0;
            Check(Context.Value<object?>(c.Call(store, "ReadSolution", solution), "QueuePolicy") == null && timer.IsEnabled && rate.Value == 7, "Queue inheritance reset lost pending slider edits.");
            Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<int?>(saved, "Rate") == 7 && Context.Value<object?>(saved, "QueuePolicy") == null && !timer.IsEnabled, "Debounced save restored a cleared queue override.");
            queue.SelectedIndex = 3;
            speaker.IsChecked = true;
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<object>(saved, "QueuePolicy").ToString() == "ReadEveryReplyInOrder" && Context.Value<bool?>(saved, "SpeakerEnabled") == true, "Speaker all-fields save discarded queue policy.");
            ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
            saved = c.Call(store, "ReadSolution", solution);
            Check(Context.Value<object?>(saved, "QueuePolicy") == null && Context.Value<bool?>(saved, "SpeakerEnabled") == null && queue.SelectedIndex == 0, "Solution reset did not clear Speaker and queue overrides.");

            scope.SelectedIndex = 2;
            Check(queue.IsEnabled && queue.SelectedIndex == 0 && queue.Items[0].ToString()!.Contains("read every reply in order"), "Window queue selector is unavailable or does not label inheritance.");
            string solutionBefore = File.ReadAllText(Path.Combine(f.Root, "solution-" + c.Key(solution) + ".xml"));
            queue.SelectedIndex = 2;
            Check(windowWrites == 1 && Property<object>(window, "QueuePolicy").ToString() == "SwitchImmediatelyToLatest" && Property<bool?>(window, "SpeakerEnabled") == false && Property<int?>(window, "Volume") == 35, "Window queue save discarded distinct window Speaker/volume overrides.");
            Check(File.ReadAllText(f.Global) == globalBefore && File.ReadAllText(Path.Combine(f.Root, "solution-" + c.Key(solution) + ".xml")) == solutionBefore, "Temporary Window queue policy wrote durable settings.");
            queue.SelectedIndex = 0;
            Check(windowWrites == 2 && Property<object?>(window, "QueuePolicy") == null && Property<int?>(window, "Volume") == 35, "Window queue inheritance reset discarded an unrelated override.");
            queue.SelectedIndex = 3;
            ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
            Check(Property<object?>(window, "QueuePolicy") == null && queue.SelectedIndex == 0 && Context.Origin(c.Call(store, "Load", solution, window), "QueuePolicy") == "Global", "Window Reset failed to inherit durable queue policy.");

            scope.SelectedIndex = 0;
            Check(queue.SelectedIndex == 3 && queue.Items[0].ToString()!.Contains("finish current, then latest"), "Global queue selector did not restore its override or built-in inheritance label.");
            queue.SelectedIndex = 1;
            Check(Context.Value<object>(c.Call(store, "ReadGlobal"), "QueuePolicy").ToString() == "FinishCurrentThenLatest" && Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 5, "Global queue save discarded saved speech settings.");
            string beforeFailure = File.ReadAllText(f.Global);
            int before = notifications;
            using (var held = new FileStream(f.Global + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                queue.SelectedIndex = 2;
            Check(errors.Count == 1 && errors[0] is TimeoutException && notifications == before && File.ReadAllText(f.Global) == beforeFailure, "Failed queue save was not surfaced or modified persisted data.");
            Check(EditorField<TextBlock>(editor, "status").Text.StartsWith("Reply queue policy was not saved:", StringComparison.Ordinal) && Property<object>(EditorField<object>(editor, "loadedOverrides"), "QueuePolicy").ToString() == "FinishCurrentThenLatest", "Failed queue save changed loaded snapshot or hid failure.");
            queue.SelectedIndex = 3;
            Check(Context.Value<object>(c.Call(store, "ReadGlobal"), "QueuePolicy").ToString() == "ReadEveryReplyInOrder" && notifications == before + 1, "Explicit queue retry failed after lock release.");
            ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
            Check(Context.Value<object?>(c.Call(store, "ReadGlobal"), "QueuePolicy") == null && queue.SelectedIndex == 0 && Context.EffectiveValue<object>(c.Call(store, "Load", solution, window), "QueuePolicy").ToString() == "FinishCurrentThenLatest", "Global Reset failed to restore built-in queue policy.");
            ((IDisposable)editor).Dispose();
            string afterClose = File.ReadAllText(f.Global);
            before = notifications;
            queue.SelectedIndex = 2;
            Check(notifications == before && File.ReadAllText(f.Global) == afterClose && EditorField<object?>(editor, "previewHost") == null, "Disposed queue editor saved or started speech.");
            Check(File.ReadAllText(f.Legacy) == "Concise", "Queue UI changed the separate remembered reading preference.");
        }
        finally
        {
            try { if (editor is IDisposable disposable) disposable.Dispose(); }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolve;
                SynchronizationContext.SetSynchronizationContext(originalContext);
            }
        }
    }

    private static void VerifySpeakerEnableEditor(Context c)
    {
        if (c.Dll == null) return;
        SynchronizationContext? originalContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        ResolveEventHandler resolve = NativeReaderRegressionTests.ResolveSdk;
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        try
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            for (int selectedScope = 0; selectedScope < 3; selectedScope++)
            {
                using var f = new Fixture();
                object store = c.Store(f.Root, f.Legacy), window = c.Values();
                string solution = @"C:\Examples\SpeakerEditor\Workspace.slnx";
                c.Call(store, "UpdateGlobal", c.Patch(c.Values(speaker: false), "SpeakerEnabled"));
                int notifications = 0, requests = 0;
                var errors = new List<Exception>();
                Type valuesType = window.GetType();
                Func<object> getWindow = () => window;
                Delegate provider = Expression.Lambda(typeof(Func<>).MakeGenericType(valuesType),
                    Expression.Convert(Expression.Invoke(Expression.Constant(getWindow)), valuesType)).Compile();
                Action<object> setWindow = value => window = value;
                Delegate setter = Delegate.CreateDelegate(typeof(Action<>).MakeGenericType(valuesType), setWindow.Target, setWindow.Method);
                Type editorType = Assembly.LoadFrom(c.Dll).GetType("VsCopilotChatVoice.VisualStudio.SettingsView", true)!;
                object editor = Invoke(editorType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single(), null,
                    store, solution, Path.Combine(f.Root, "unused-worker.exe"), provider, setter,
                    new Action(() => notifications++), new Action<Exception>(errors.Add))!;
                try
                {
                    Action requested = () =>
                    {
                        Check(notifications > 0 && Context.EffectiveValue<bool>(c.Call(store, "Load", solution, window), "SpeakerEnabled"),
                            "Settings requested replay before successfully saving/publishing effective On.");
                        requests++;
                    };
                    editorType.GetEvent("SpeakerEnableRequested", Members)!.GetAddMethod(true)!.Invoke(editor, new object[] { requested });
                    var scope = EditorField<ComboBox>(editor, "scope");
                    var speaker = EditorField<CheckBox>(editor, "speaker");
                    scope.SelectedIndex = selectedScope;
                    Check(requests == 0 && notifications == 0, "Loading Settings requested latest-reply replay.");
                    speaker.IsChecked = true;
                    Check(requests == 1 && Context.Origin(c.Call(store, "Load", solution, window), "SpeakerEnabled") ==
                        new[] { "Global", "Solution", "Window" }[selectedScope], "Explicit scoped Settings enable did not request replay once.");
                    scope.SelectedIndex = (selectedScope + 1) % 3;
                    scope.SelectedIndex = selectedScope;
                    EditorField<ComboBox>(editor, "queuePolicy").SelectedIndex = 2;
                    EditorField<Slider>(editor, "rate").Value = 1;
                    Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
                    Check(requests == 1 && EditorField<object?>(editor, "previewHost") == null,
                        "Scope/queue/rate synchronization replayed history or started speech.");
                    object externalPatch = c.Patch(c.Values(speaker: false, queuePolicy: 2), "SpeakerEnabled", "QueuePolicy");
                    if (selectedScope == 0) c.Call(store, "UpdateGlobal", externalPatch);
                    else if (selectedScope == 1) c.Call(store, "UpdateSolution", solution, externalPatch);
                    else window = c.Call(externalPatch, "Apply", window);
                    EditorField<Slider>(editor, "volume").Value = 79;
                    Invoke(editorType.GetMethod("FlushPendingSave", Members)!, editor);
                    object afterExternalEdit = c.Call(store, "Load", solution, window);
                    Check(!Context.EffectiveValue<bool>(afterExternalEdit, "SpeakerEnabled") && requests == 1,
                        "An unrelated Settings save restored stale Speaker On after an external Off action.");
                    Check(Context.EffectiveValue<object>(afterExternalEdit, "QueuePolicy").ToString() == "ReadEveryReplyInOrder" &&
                        Context.EffectiveValue<int>(afterExternalEdit, "Volume") == 79,
                        "An unrelated Settings save discarded an external queue policy or lost the edited volume.");
                    Check(speaker.IsChecked == true, "The reopen regression did not retain the stale pre-toggle checkbox.");
                    var rate = EditorField<Slider>(editor, "rate");
                    var timer = EditorField<DispatcherTimer>(editor, "saveTimer");
                    var refresh = editorType.GetMethod("UpdateSolutionPath", Members)!;
                    rate.Value = 2;
                    int beforeRefresh = notifications;
                    Invoke(refresh, editor, solution.ToUpperInvariant());
                    Check(scope.SelectedIndex == selectedScope && speaker.IsChecked == false &&
                        EditorField<ComboBox>(editor, "queuePolicy").SelectedIndex == 3,
                        "Reopening Settings for the same solution retained stale Speaker/queue controls or changed scope.");
                    Check(!timer.IsEnabled && rate.Value == 2 && notifications == beforeRefresh + 1 && requests == 1 &&
                        Context.EffectiveValue<int>(c.Call(store, "Load", solution, window), "Rate") == 2,
                        "Same-solution reopening lost pending sliders, saved more than once or replayed history.");
                    string globalAfterRefresh = File.ReadAllText(f.Global);
                    long solutionRevision = Property<long>(c.Call(store, "ReadSolution", solution), "Revision");
                    object windowAfterRefresh = window;
                    beforeRefresh = notifications;
                    Invoke(refresh, editor, solution);
                    Check(notifications == beforeRefresh && requests == 1 && File.ReadAllText(f.Global) == globalAfterRefresh &&
                        Property<long>(c.Call(store, "ReadSolution", solution), "Revision") == solutionRevision &&
                        ReferenceEquals(window, windowAfterRefresh) && EditorField<object?>(editor, "previewHost") == null,
                        "Passive reopening wrote a scope, replayed history or started speech.");
                    speaker.IsChecked = false;
                    Check(requests == 1 && !Context.EffectiveValue<bool>(c.Call(store, "Load", solution, window), "SpeakerEnabled"),
                        "Explicit Off requested replay or failed to persist.");
                    speaker.IsChecked = true;
                    Check(requests == 2, "A later explicit Off-to-On action lost replay intent.");
                    if (selectedScope == 0)
                    {
                        speaker.IsChecked = false;
                        string before = File.ReadAllText(f.Global);
                        int beforeNotifications = notifications;
                        using (var held = new FileStream(f.Global + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                            speaker.IsChecked = true;
                        Check(errors.Count == 1 && errors[0] is TimeoutException && requests == 2 && notifications == beforeNotifications &&
                            File.ReadAllText(f.Global) == before, "Failed Settings enable replayed, published or changed persisted state.");
                        Check(EditorField<TextBlock>(editor, "status").Text.StartsWith("Settings were not saved:", StringComparison.Ordinal),
                            "Failed explicit enable hid its save error.");
                        Invoke(refresh, editor, solution);
                        Check(speaker.IsChecked == true && Property<int>(EditorField<object>(editor, "pendingFields"), "Count") == 1 &&
                            EditorField<TextBlock>(editor, "status").Text.StartsWith("Settings were not saved:", StringComparison.Ordinal) &&
                            errors.Count == 1 && notifications == beforeNotifications && requests == 2 && File.ReadAllText(f.Global) == before,
                            "Reopening discarded a failed pending edit, hid its error or retried the failed save.");
                        window = c.Values(speaker: false);
                        Invoke(editorType.GetMethod("LoadScope", Members)!, editor);
                        speaker.IsChecked = true;
                        Check(requests == 2 && !Context.EffectiveValue<bool>(c.Call(store, "Load", solution, window), "SpeakerEnabled"),
                            "A lower-precedence enable replayed despite effective Window Off.");
                    }
                    else
                    {
                        c.Call(store, "UpdateGlobal", c.Patch(c.Values(speaker: true), "SpeakerEnabled"));
                        ((Task)Invoke(editorType.GetMethod("ResetAsync", Members)!, editor)!).GetAwaiter().GetResult();
                        beforeRefresh = notifications;
                        Invoke(refresh, editor, solution);
                        Check(speaker.IsChecked == null && speaker.Tag as string == "On" && notifications == beforeRefresh && requests == 2,
                            "Reopening replaced inherited Speaker with an explicit value or emitted enable intent.");
                        speaker.IsChecked = true;
                        Check(requests == 2, "Inherited/already-effective On was mistaken for a new enable action.");
                    }
                    ((IDisposable)editor).Dispose();
                    speaker.IsChecked = false;
                    speaker.IsChecked = true;
                    Check(requests == 2 && EditorField<object?>(editor, "previewHost") == null,
                        "Disposed Settings emitted enable intent or started speech.");
                    Check(File.ReadAllText(f.Legacy) == "Concise", "Settings enable changed the separate version preference.");
                }
                finally { ((IDisposable)editor).Dispose(); }
            }
        }
        finally
        {
            AppDomain.CurrentDomain.AssemblyResolve -= resolve;
            SynchronizationContext.SetSynchronizationContext(originalContext);
        }
    }

    private static void VerifyMeetingAudio(Context c)
    {
        object empty = c.Values();
        object baseline = c.Effective(empty, empty, empty);
        Check(Context.EffectiveValue<int>(baseline, "MeetingAudio") == 0 && Context.Origin(baseline, "MeetingAudio") == "BuiltIn" &&
            Context.EffectiveValue<int>(baseline, "MeetingDuckPercent") == 25 && Context.Origin(baseline, "MeetingDuckPercent") == "BuiltIn",
            "Meeting audio defaults changed (mute, 25 percent).");
        object inheritedGlobal = c.Values(meetingAudio: 1, meetingDuckPercent: 40), inheritedSolution = c.Values(meetingDuckPercent: 10);
        object inherited = c.Effective(inheritedGlobal, inheritedSolution, empty);
        Check(Context.EffectiveValue<int>(inherited, "MeetingAudio") == 1 && Context.Origin(inherited, "MeetingAudio") == "Global",
            "Meeting audio mode did not inherit from global scope.");
        Check(Context.EffectiveValue<int>(inherited, "MeetingDuckPercent") == 10 && Context.Origin(inherited, "MeetingDuckPercent") == "Solution",
            "Meeting duck percentage did not override its inherited value.");
        foreach (int invalid in new[] { -1, 3 }) Refused<ArgumentException>(() => c.Values(meetingAudio: invalid), "Invalid meeting audio mode accepted.");
        foreach (int invalid in new[] { -1, 101 }) Refused<ArgumentException>(() => c.Values(meetingDuckPercent: invalid), "Invalid meeting duck percentage accepted.");

        using (var f = new Fixture())
        {
            object store = c.Store(f.Root, f.Legacy);
            object saved = c.Call(store, "UpdateGlobal", c.Patch(c.Values(meetingAudio: 2, meetingDuckPercent: 55), "MeetingAudio", "MeetingDuckPercent"));
            Check(Context.Value<int?>(saved, "MeetingAudio") == 2 && Context.Value<int?>(saved, "MeetingDuckPercent") == 55, "Meeting audio patch was not applied.");
            Check(File.ReadAllText(f.Global).Contains("meetingAudio=\"2\"") && File.ReadAllText(f.Global).Contains("meetingDuckPercent=\"55\""),
                "Meeting audio was not written to the settings file.");
            object reread = c.Call(c.Store(f.Root, f.Legacy), "ReadGlobal");
            Check(Context.Value<int?>(reread, "MeetingAudio") == 2 && Context.Value<int?>(reread, "MeetingDuckPercent") == 55,
                "Meeting audio did not round-trip through a fresh store.");
            object cleared = c.Call(store, "UpdateGlobal", c.Patch(c.Values(), "MeetingAudio"));
            Check(Context.Value<int?>(cleared, "MeetingAudio") == null && Context.Value<int?>(cleared, "MeetingDuckPercent") == 55,
                "Clearing the meeting mode discarded the duck percentage.");
            Check(Context.Value<int?>(cleared, "Rate") == null && Context.Value<int?>(cleared, "Volume") == null,
                "Meeting audio patch changed unrelated settings.");
        }

        if (c.Dll == null) return;
        Assembly vs = Assembly.LoadFrom(Path.GetFullPath(c.Dll));
        Type policy = vs.GetType("VsCopilotChatVoice.VisualStudio.MeetingAudioPolicy", true)!;
        Type mode = vs.GetType("VsCopilotChatVoice.VisualStudio.MeetingAudioMode", true)!;
        Type meetingSettings = vs.GetType("VsCopilotChatVoice.VisualStudio.MeetingAudioSettings", true)!;
        Type detector = vs.GetType("VsCopilotChatVoice.VisualStudio.MicrophoneMeetingDetector", true)!;
        Type options = vs.GetType("VsCopilotChatVoice.Speech.SpeechOptionsSnapshot", true)!;
        object Options(int volume) => options.GetConstructors().Single().Invoke(new object[] { "Voice-A", 2, volume });
        object Settings(int modeValue, int percent) =>
            Invoke(meetingSettings.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single(), null,
                Enum.ToObject(mode, modeValue), percent)!;
        MethodInfo adjust = policy.GetMethod("Adjust", Members)!;
        int Volume(object result) => Property<int>(result, "Volume");
        Check(Volume(Invoke(adjust, null, Options(80), Settings(0, 25), true)!) == 0, "Mute did not silence the Reader during a meeting.");
        Check(Volume(Invoke(adjust, null, Options(80), Settings(1, 25), true)!) == 20, "Duck did not keep the configured percentage of the volume.");
        Check(Volume(Invoke(adjust, null, Options(80), Settings(1, 0), true)!) == 0 && Volume(Invoke(adjust, null, Options(80), Settings(1, 100), true)!) == 80,
            "Duck percentage bounds were not honoured.");
        Check(Volume(Invoke(adjust, null, Options(80), Settings(2, 25), true)!) == 80, "Ignore-meetings mode changed the volume.");
        Check(Volume(Invoke(adjust, null, Options(80), Settings(0, 25), false)!) == 80 && Volume(Invoke(adjust, null, Options(80), Settings(1, 25), false)!) == 80,
            "Volume changed while no meeting was active.");
        object muted = Invoke(adjust, null, Options(80), Settings(0, 25), true)!;
        Check(Property<string>(muted, "Voice") == "Voice-A" && Property<int>(muted, "Rate") == 2, "Meeting policy changed the voice or rate.");
        Refused<ArgumentException>(() => Settings(0, 101), "Invalid meeting duck percentage accepted by the runtime settings.");

        MethodInfo evaluate = detector.GetMethod("Evaluate", Members)!;
        bool Meeting(params KeyValuePair<string, bool>[] users) => (bool)Invoke(evaluate, null, users, null)!;
        var teams = new KeyValuePair<string, bool>("MSTeams_8wekyb3d8bbwe", true);
        Check(!Meeting(), "No microphone users reported a meeting.");
        Check(Meeting(teams), "An active conferencing app was not treated as a meeting.");
        Check(!Meeting(new KeyValuePair<string, bool>("MSTeams_8wekyb3d8bbwe", false)), "An idle conferencing app was treated as a meeting.");
        Check(!Meeting(new KeyValuePair<string, bool>(@"C:#Program Files#Microsoft Visual Studio#18#Insiders#Common7#IDE#devenv.exe", true),
            new KeyValuePair<string, bool>(@"C:#Tools#VoiceType.exe", true),
            new KeyValuePair<string, bool>(@"C:#Repo#VsCopilotChatVoice.InputController.exe", true)),
            "Visual Studio, VoiceType or this extension counted as a meeting.");
        Check(Meeting(new KeyValuePair<string, bool>(@"C:#Tools#VoiceType.exe", true), teams), "An excluded app hid a real meeting.");
    }

    private static void VerifyStore(Context c)
    {
        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        object global = c.Call(store, "ReadGlobal");
        Check(Property<long>(global, "Revision") == 0 && !File.Exists(f.Global), "The old reading-mode file was imported into settings.");
        Check(File.ReadAllText(f.Legacy) == "Concise", "Migration changed legacy preference.");
        File.WriteAllText(f.Legacy, "Detailed");
        Check(Property<long>(c.Call(store, "ReadGlobal"), "Revision") == 0, "Legacy file produced a settings revision.");
        global = c.Call(store, "UpdateGlobal", c.Patch(c.Values(voice: "Voice-A", rate: 5), "VoiceName", "Rate"));
        Check(Context.Value<int?>(global, "Rate") == 5, "Global patch lost a value.");
        string solution = @"C:\Examples\Agent\Workspace.slnx", other = @"C:\Examples\Other\Workspace.slnx";
        object missing = c.Call(store, "ReadSolution", solution);
        Check(Property<long>(missing, "Revision") == 0 && Context.Value<string?>(missing, "VoiceName") == null, "Missing solution is not inherited.");
        c.Call(store, "UpdateSolution", solution, c.Patch(c.Values(voice: "Voice-B", volume: 40), "VoiceName", "Volume"));
        object loaded = c.Call(store, "Load", @"c:\examples\agent\WORKSPACE.SLNX", c.Values(rate: 0));
        Check(Context.EffectiveValue<string>(loaded, "VoiceName") == "Voice-B" && Context.Origin(loaded, "VoiceName") == "Solution", "Solution scope not restored.");
        Check(Context.EffectiveValue<int>(loaded, "Rate") == 0 && Context.Origin(loaded, "Rate") == "Window", "Window override not applied.");
        Check(Context.EffectiveValue<string>(c.Call(store, "Load", other, c.Values()), "VoiceName") == "Voice-A", "Different solution inherited another override.");
        c.Call(store, "UpdateSolution", solution, c.Patch(c.Values(), "VoiceName"));
        Check(Context.EffectiveValue<string>(c.Call(store, "Load", solution, c.Values()), "VoiceName") == "Voice-A", "Removing override did not restore inheritance.");
        Check(Context.Value<int?>(c.Call(store, "ReadSolution", solution), "Volume") == 40, "Clearing voice discarded solution volume.");
        Check(Context.EffectiveValue<int>(c.Call(c.Store(f.Root, f.Legacy), "Load", solution, c.Values()), "Rate") == 5, "Window override persisted after reopening.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(pillColor: "#006064", pillTransparency: 40), "PillColor", "PillTransparency"));
        object pillLoaded = c.Call(c.Store(f.Root, f.Legacy), "Load", solution, c.Values());
        Check(Context.EffectiveValue<string>(pillLoaded, "PillColor") == "#006064" && Context.EffectiveValue<int>(pillLoaded, "PillTransparency") == 40 && Context.EffectiveValue<int>(pillLoaded, "Rate") == 5, "The pill look did not persist alongside other settings.");
        string pillXml = File.ReadAllText(f.Global);
        Check(pillXml.Contains("pillColor=\"#006064\"") && pillXml.Contains("pillTransparency=\"40\""), "The pill look was not written under its attribute names.");
        string beforePill = File.ReadAllText(f.Global);
        File.WriteAllText(f.Global, beforePill.Replace("pillTransparency=\"40\"", "pillTransparency=\"90\""));
        Refused<InvalidDataException>(() => c.Call(store, "ReadGlobal"), "An out-of-range stored pill transparency was accepted.");
        File.WriteAllText(f.Global, beforePill.Replace("#006064", "teal"));
        Refused<InvalidDataException>(() => c.Call(store, "ReadGlobal"), "An invalid stored pill colour was accepted.");
        File.WriteAllText(f.Global, beforePill);
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(), "PillColor", "PillTransparency"));
        string good = File.ReadAllText(f.Global);
        string[] bad = { "", "<other/>", "<voiceSettings version='2' revision='1'/>", "<voiceSettings version='1'/>", "<voiceSettings version='1' revision='0'/>", "<voiceSettings version='1' revision='1' unknown='x'/>", "<voiceSettings version='1' revision='1' rate='11'/>", "<voiceSettings version='1' revision='1' fastTranscription='maybe'/>", "<voiceSettings version='1' revision='1' volume='101'/>", "<voiceSettings version='1' revision='1'><extra/></voiceSettings>", "<voiceSettings version='1' revision='1'/><extra/>", "<!DOCTYPE voiceSettings [<!ENTITY external SYSTEM 'file:///nonexistent'>]><voiceSettings version='1' revision='1' voice='&external;'/>", new string('X', 16385) };
        foreach (string invalid in bad)
        {
            File.WriteAllText(f.Global, invalid);
            Refused<InvalidDataException>(() => c.Call(store, "ReadGlobal"), "Invalid settings silently reset.");
            Refused<InvalidDataException>(() => c.Call(store, "UpdateGlobal", c.Patch(c.Values(rate: 1), "Rate")), "Update overwrote corrupt settings.");
            Check(File.ReadAllText(f.Global) == invalid, "Rejected settings were changed.");
        }
        // Older builds also saved a "fastMargin" value for Faster transcription: it loads, is ignored, and is dropped on the next save.
        File.WriteAllText(f.Global, "<voiceSettings version='1' revision='1' fastTranscription='true' fastMargin='3' rate='4'/>");
        Check(Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 4, "A profile with the removed fastMargin attribute did not load.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(volume: 30), "Volume"));
        Check(!File.ReadAllText(f.Global).Contains("fastMargin") && File.ReadAllText(f.Global).Contains("fastTranscription=\"true\""), "The removed fastMargin attribute was kept or the faster-transcription choice was lost.");
        // "Bring Visual Studio to the front before inserting": a global-only choice, on unless the file says false (no Settings entry), saved and read back by name.
        File.WriteAllText(f.Global, "<voiceSettings version='1' revision='1' rate='5'/>");
        Check(Context.Value<bool?>(c.Call(store, "ReadGlobal"), "BringForward") == null, "Bring-forward was set in a profile that never chose it.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(bringForward: false), "BringForward"));
        Check(File.ReadAllText(f.Global).Contains("bringForward=\"false\"") && Context.Value<bool?>(c.Call(store, "ReadGlobal"), "BringForward") == false &&
            Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 5, "The bring-forward off switch was not saved and read back beside the other values.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(volume: 40), "Volume"));
        Check(File.ReadAllText(f.Global).Contains("bringForward=\"false\""), "Saving another value dropped the bring-forward off switch.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(), "BringForward"));
        Check(!File.ReadAllText(f.Global).Contains("bringForward"), "Clearing the bring-forward choice left the attribute behind.");
        // The extension switches its voice features on by itself; only voiceFeatures="false" in the global file turns that off (no Settings entry).
        File.WriteAllText(f.Global, "<voiceSettings version='1' revision='1' rate='5'/>");
        Check(Context.Value<bool?>(c.Call(store, "ReadGlobal"), "VoiceFeatures") == null, "Voice features were set in a profile that never chose it.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(voiceFeatures: false), "VoiceFeatures"));
        Check(File.ReadAllText(f.Global).Contains("voiceFeatures=\"false\"") && Context.Value<bool?>(c.Call(store, "ReadGlobal"), "VoiceFeatures") == false &&
            Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 5, "The voice-features off switch was not saved and read back beside the other values.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(volume: 45), "Volume"));
        Check(File.ReadAllText(f.Global).Contains("voiceFeatures=\"false\""), "Saving another value dropped the voice-features off switch.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(), "VoiceFeatures"));
        Check(!File.ReadAllText(f.Global).Contains("voiceFeatures"), "Clearing the voice-features choice left the attribute behind.");
        // A profile saved by an older build may still carry the removed reading-mode attribute: it loads, is ignored, and is dropped on the next save.
        File.WriteAllText(f.Global, "<voiceSettings version='1' revision='1' concise='true' rate='3'/>");
        Check(Context.Value<int?>(c.Call(store, "ReadGlobal"), "Rate") == 3, "A profile with the removed reading-mode attribute did not load.");
        c.Call(store, "UpdateGlobal", c.Patch(c.Values(volume: 20), "Volume"));
        Check(!File.ReadAllText(f.Global).Contains("concise") && File.ReadAllText(f.Global).Contains("rate=\"3\""), "The removed reading-mode attribute was kept or other settings were lost.");
        File.WriteAllText(f.Global, good);
        using (var blocked = new FileStream(f.Global, FileMode.Open, FileAccess.Read, FileShare.Read))
            Refused<IOException>(() => c.Call(store, "UpdateGlobal", c.Patch(c.Values(rate: 6), "Rate")), "Uncooperative delete lock not surfaced.");
        Check(File.ReadAllText(f.Global) == good && Directory.GetFiles(f.Root, "*.tmp").Length == 0, "Failed atomic save changed file or left pending data.");
        using (var blocked = new FileStream(f.Global, FileMode.Open, FileAccess.Read, FileShare.None))
            Refused<IOException>(() => c.Call(store, "ReadGlobal"), "Read access failure silently reset settings.");
        using (var held = new FileStream(f.Global + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            var elapsed = Stopwatch.StartNew();
            Refused<TimeoutException>(() => c.Call(store, "UpdateGlobal", c.Patch(c.Values(rate: 6), "Rate")), "Competing lock did not time out.");
            Check(elapsed.Elapsed >= TimeSpan.FromSeconds(5) && elapsed.Elapsed < TimeSpan.FromSeconds(8), "Settings lock deadline outside five/eight-second bounds.");
        }
        Check(File.ReadAllText(f.Global) == good, "Timed-out update modified settings.");
        File.Delete(f.Global);
        File.WriteAllText(f.Legacy, "invalid");
        Check(Property<long>(c.Call(store, "ReadGlobal"), "Revision") == 0, "An old reading-mode file was read into settings.");
        Check(!File.Exists(f.Global) && File.ReadAllText(f.Legacy) == "invalid", "Reading settings persisted or changed the old reading-mode file.");
        File.Delete(f.Legacy);
    }

    private static void VerifyWatch(Context c)
    {
        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        File.WriteAllText(f.Global, "<voiceSettings version=\"1\" revision=\"1\" />");
        using var global = new ManualResetEvent(false);
        using var solution = new ManualResetEvent(false);
        var errors = new ConcurrentQueue<Exception>();
        object monitor = c.Call(store, "Watch", @"C:\Examples\Workspace.slnx", new Action<bool>(isGlobal => { if (isGlobal) global.Set(); else solution.Set(); }), new Action<Exception>(errors.Enqueue));
        using ((IDisposable)monitor)
        {
            c.Call(store, "UpdateGlobal", c.Patch(c.Values(volume: 45), "Volume"));
            Check(global.WaitOne(5000), "Atomic global rename produced no invalidation.");
            c.Call(store, "UpdateSolution", @"C:\Examples\Workspace.slnx", c.Patch(c.Values(rate: 3), "Rate"));
            Check(solution.WaitOne(5000), "Atomic solution rename produced no invalidation.");
            var error = new IOException("Injected watcher failure.");
            Invoke(monitor.GetType().GetMethod("OnError", Members)!, monitor, monitor, new ErrorEventArgs(error));
            Check(errors.Count == 1 && errors.TryPeek(out Exception? received) && ReferenceEquals(received, error), "Watcher error was not surfaced.");
        }
        int count = errors.Count;
        Invoke(monitor.GetType().GetMethod("OnError", Members)!, monitor, monitor, new ErrorEventArgs(new IOException("Late watcher failure.")));
        Check(errors.Count == count, "Disposed monitor published late error.");
        Refused<ArgumentException>(() => c.Call(store, "Watch", null, null, new Action<Exception>(_ => { })), "Missing change observer accepted.");
    }

    private static string Quote(string value)
    {
        if (value.IndexOf('"') >= 0 || value.IndexOf('\n') >= 0 || value.IndexOf('\r') >= 0) throw new ArgumentException("Invalid child argument.");
        return "\"" + value + "\"";
    }

    private static Process StartChild(Context c, Fixture f, string kind, string id)
    {
        var start = new ProcessStartInfo(typeof(SettingsRegressionTests).Assembly.Location,
            "--settings-child " + string.Join(" ", new[] { f.Root, f.Legacy, c.Dll ?? "linked", kind, id }.Select(Quote)))
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        return Process.Start(start) ?? throw new InvalidOperationException("Settings child did not start.");
    }

    private static void WaitReady(Fixture f, string id)
    {
        var elapsed = Stopwatch.StartNew();
        while (!File.Exists(Path.Combine(f.Root, ".ready-" + id)))
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(10)) throw new TimeoutException("Settings child readiness timed out.");
            Thread.Sleep(10);
        }
    }

    private static void Finished(Process child)
    {
        Check(child.WaitForExit(15000), "Settings child did not exit.");
        string output = child.StandardOutput.ReadToEnd(), error = child.StandardError.ReadToEnd();
        Check(child.ExitCode == 0 && output.Contains("PASS"), "Settings child failed: " + output + error);
    }

    private static void StopOwned(Process child)
    {
        if (!child.HasExited)
        {
            child.Kill();
            if (!child.WaitForExit(5000)) throw new TimeoutException("Owned settings child did not retire.");
        }
    }

    private static void VerifyProcesses(Context c)
    {
        using var f = new Fixture();
        object store = c.Store(f.Root, f.Legacy);
        long revision = Property<long>(c.Call(store, "ReadGlobal"), "Revision");
        string a = Guid.NewGuid().ToString("N"), b = Guid.NewGuid().ToString("N");
        using (Process first = StartChild(c, f, "rate", a))
        using (Process second = StartChild(c, f, "volume", b))
        {
            try { WaitReady(f, a); WaitReady(f, b); File.WriteAllText(Path.Combine(f.Root, ".start"), "start"); Finished(first); Finished(second); }
            finally { StopOwned(first); StopOwned(second); }
        }
        object merged = c.Call(store, "ReadGlobal");
        Check(Context.Value<int?>(merged, "Rate") == 7 && Context.Value<int?>(merged, "Volume") == 37, "Real-process updates lost another field.");
        Check(Property<long>(merged, "Revision") == revision + 40, "Real-process serialized revisions lost an update.");
        string owner = Guid.NewGuid().ToString("N");
        using (Process child = StartChild(c, f, "lock", owner))
        {
            try
            {
                WaitReady(f, owner);
                Task<object> pending = Task.Run(() => c.Call(store, "UpdateGlobal", c.Patch(c.Values(rate: 2), "Rate")));
                Check(!pending.Wait(100), "Live settings owner was taken over.");
                File.WriteAllText(Path.Combine(f.Root, ".release-" + owner), "release");
                Finished(child);
                Check(pending.Wait(5000) && Context.Value<int?>(pending.Result, "Rate") == 2, "Update did not proceed after lock release.");
            }
            finally { StopOwned(child); }
        }
        owner = Guid.NewGuid().ToString("N");
        using (Process child = StartChild(c, f, "lock", owner))
        {
            try { WaitReady(f, owner); child.Kill(); Check(child.WaitForExit(5000), "Owned crash fixture did not exit."); }
            finally { StopOwned(child); }
        }
        Check(Context.Value<int?>(c.Call(store, "UpdateGlobal", c.Patch(c.Values(volume: 38), "Volume")), "Volume") == 38, "Crashed file owner left stale ownership.");
        Check(new FileInfo(f.Global + ".lock").Length == 0, "Settings lock persisted owner metadata.");
    }

    private static void ValidateRoot(string root)
    {
        string full = Path.GetFullPath(root), parent = Path.GetDirectoryName(full) ?? "", name = Path.GetFileName(full);
        if (!string.Equals(parent.TrimEnd('\\'), Path.GetTempPath().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ||
            !name.StartsWith("VsCopilotSettings-", StringComparison.Ordinal) || !Guid.TryParseExact(name.Substring("VsCopilotSettings-".Length), "N", out _))
            throw new ArgumentException("Settings child requires an isolated test directory.");
    }

    internal static int Child(string[] args)
    {
        try
        {
            if (args.Length != 6 || !Guid.TryParseExact(args[5], "N", out _)) throw new ArgumentException("Invalid settings child request.");
            ValidateRoot(args[1]);
            if (!string.Equals(Path.GetFullPath(args[2]), Path.Combine(Path.GetFullPath(args[1]), "legacy-reader.txt"), StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Legacy path escaped test directory.");
            var c = new Context(args[3] == "linked" ? null : args[3]);
            object store = c.Store(args[1], args[2]);
            if (args[4] == "lock")
            {
                using var held = new FileStream(Path.Combine(args[1], "global.xml.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                File.WriteAllText(Path.Combine(args[1], ".ready-" + args[5]), "ready");
                var elapsed = Stopwatch.StartNew();
                while (!File.Exists(Path.Combine(args[1], ".release-" + args[5])))
                {
                    if (elapsed.Elapsed > TimeSpan.FromSeconds(20)) throw new TimeoutException("Child lock was not released.");
                    Thread.Sleep(10);
                }
            }
            else
            {
                if (args[4] != "rate" && args[4] != "volume") throw new ArgumentException("Unknown settings child mode.");
                File.WriteAllText(Path.Combine(args[1], ".ready-" + args[5]), "ready");
                var elapsed = Stopwatch.StartNew();
                while (!File.Exists(Path.Combine(args[1], ".start")))
                {
                    if (elapsed.Elapsed > TimeSpan.FromSeconds(20)) throw new TimeoutException("Settings start barrier timed out.");
                    Thread.Sleep(10);
                }
                for (int i = 0; i < 20; i++) c.Call(store, "UpdateGlobal", args[4] == "rate" ? c.Patch(c.Values(rate: 7), "Rate") : c.Patch(c.Values(volume: 37), "Volume"));
            }
            Console.WriteLine("PASS: settings child completed.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
    }

    internal static int Run(string[] args)
    {
        try
        {
            if (args.Length < 1 || args.Length > 2) throw new ArgumentException("Use --settings-probe [VSIX-DLL].");
            assertions = 0;
            foreach (string? dll in args.Length == 2 ? new string?[] { null, args[1] } : new string?[] { null })
            {
                var c = new Context(dll);
                VerifyPreviewSettings(c); VerifyIdentity(c); VerifyValues(c); VerifyMeetingAudio(c); VerifyHoldKey(c); Context.VerifyMicMode(c); Context.VerifyAutoSend(c); Context.VerifyLivePreview(c); Context.VerifyRecordLimit(c); Context.VerifyRecordingSource(c); VerifyQueuePolicy(c); VerifyQueueRuntime(c); VerifyNativeSolutionRuntime(c); VerifyHoldKeyEditor(c); VerifyPillColorPicker(c); VerifyMicModeEditor(c); VerifyTabOrderEditor(c); VerifyQueuePolicyEditor(c); VerifySpeakerEnableEditor(c); VerifyStore(c); VerifyWatch(c); VerifyProcesses(c);
            }
            Console.WriteLine("PASS: " + assertions + " scoped-settings assertions; isolated files/processes, no VS/audio or production preferences.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
    }
}