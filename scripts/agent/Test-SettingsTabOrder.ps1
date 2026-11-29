# Purpose: compare Settings visual order with public WPF tab navigation in an isolated fixture.
# Parameters: built native assembly/test harness paths, ordered control fields and fixture dimensions.
# Creates/disposes isolated test preferences and a non-activating offscreen window; no live UI input or audio.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$NativeAssemblyPath,
    [Parameter(Mandatory = $true)][string]$TestHarnessPath,
    [string[]]$ControlFields = @('scope', 'voice', 'preview', 'stop', 'rate', 'volume', 'speaker', 'showReader', 'queuePolicy', 'transcriptionEngine', 'transcriptionEngineBrowse', 'transcriptionModel', 'transcriptionModelBrowse', 'micMode', 'holdKey', 'recordingSource', 'recordLimit', 'autoSend', 'livePreview', 'audioPolicy', 'duckPercent', 'meetingAudio', 'meetingDuckPercent', 'theme', 'fontSize', 'pillColor', 'pillTransparency', 'reset'),
    [double]$WindowWidth = 900,
    [double]$WindowHeight = 950,
    [switch]$IncludeDisabled
)

$ErrorActionPreference = 'Stop'
$nativePath = (Resolve-Path -LiteralPath $NativeAssemblyPath).Path
$harnessPath = (Resolve-Path -LiteralPath $TestHarnessPath).Path
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml
$references = @(
    [System.Windows.Window].Assembly.Location,
    [System.Windows.UIElement].Assembly.Location,
    [System.Windows.Threading.Dispatcher].Assembly.Location,
    [System.Linq.Expressions.Expression].Assembly.Location,
    [System.Xaml.XamlReader].Assembly.Location
)
if (-not ('SettingsTabInspection' -as [type])) {
    Add-Type -ReferencedAssemblies $references -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Linq;
using Expression = System.Linq.Expressions.Expression;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
public static class SettingsTabInspection
{
    public static string Run(string harnessPath, string nativePath, string[] names, double width, double height, bool includeDisabled)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags constructors = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        if (names == null || names.Length < 2 || names.Distinct().Count() != names.Length || width <= 0 || height <= 0)
            throw new ArgumentException("Provide distinct ordered control fields and positive fixture dimensions.");
        Assembly harness = Assembly.LoadFrom(harnessPath);
        ResolveEventHandler resolve = (ResolveEventHandler)Delegate.CreateDelegate(typeof(ResolveEventHandler), harness.GetType("NativeReaderRegressionTests", true).GetMethod("ResolveSdk", flags));
        AppDomain.CurrentDomain.AssemblyResolve += resolve;
        SynchronizationContext original = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
        object fixture = null, editor = null;
        Window window = null;
        try
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            Type fixtureType = harness.GetType("SettingsRegressionTests+Fixture", true);
            fixture = Activator.CreateInstance(fixtureType, true);
            string root = (string)fixtureType.GetField("Root", flags).GetValue(fixture);
            string legacy = (string)fixtureType.GetProperty("Legacy", flags).GetValue(fixture, null);
            Assembly native = Assembly.LoadFrom(nativePath);
            Type storeType = native.GetType("VsCopilotChatVoice.Settings.ScopedSettingsStore", true);
            object store = storeType.GetConstructors(constructors).Single(c => c.GetParameters().Length == 2).Invoke(new object[] { root, legacy });
            Type valuesType = native.GetType("VsCopilotChatVoice.Settings.VoiceOverrides", true);
            ConstructorInfo valuesConstructor = valuesType.GetConstructors(constructors).Single();
            object values = valuesConstructor.Invoke(new object[valuesConstructor.GetParameters().Length]);
            Delegate provider = Expression.Lambda(typeof(Func<>).MakeGenericType(valuesType), Expression.Constant(values, valuesType)).Compile();
            Delegate setter = Expression.Lambda(typeof(Action<>).MakeGenericType(valuesType), Expression.Empty(), Expression.Parameter(valuesType, "value")).Compile();
            int notifications = 0;
            var errors = new List<Exception>();
            Type editorType = native.GetType("VsCopilotChatVoice.VisualStudio.SettingsView", true);
            editor = editorType.GetConstructors(constructors).Single().Invoke(new object[] { store, null, System.IO.Path.Combine(root, "unused-worker.exe"), provider, setter, new Action(() => notifications++), new Action<Exception>(errors.Add) });
            editorType.GetField("capabilitiesRequested", flags).SetValue(editor, true);
            Control[] controls = names.Select(n => (Control)editorType.GetField(n, flags).GetValue(editor)).ToArray();
            if (includeDisabled) foreach (Control control in controls) control.IsEnabled = true;
            window = new Window { Content = editor, Left = -10000, Top = -10000, Width = width, Height = height, ShowActivated = false, ShowInTaskbar = false, Title = "Isolated Settings tab inspection" };
            window.Show(); window.UpdateLayout();
            MethodInfo probe = harness.GetType("ToolbarRegressionTests", true).GetMethod("TabTarget", flags);
            Func<UIElement, FocusNavigationDirection, object> target = (from, direction) => probe.Invoke(null, new object[] { window, from, direction });
            Func<object, string> label = value => { int index = Array.FindIndex(controls, c => ReferenceEquals(c, value)); return index >= 0 ? names[index] : value == null ? "none" : value.GetType().Name; };
            Control[] enabled = controls.Where(c => c.IsEnabled && c.IsVisible && c.Focusable && KeyboardNavigation.GetIsTabStop(c)).ToArray();
            if (enabled.Length < 2) throw new InvalidOperationException("The fixture exposes fewer than two tab stops.");
            var rows = new List<string>();
            object first = target(window, FocusNavigationDirection.First);
            int mismatches = ReferenceEquals(first, enabled[0]) ? 0 : 1;
            rows.Add("First tab target: " + label(first) + " (expected " + label(enabled[0]) + ")");
            for (int i = 0; i < enabled.Length - 1; i++)
            {
                object actual = target(enabled[i], FocusNavigationDirection.Next);
                if (!ReferenceEquals(actual, enabled[i + 1])) mismatches++;
                rows.Add(label(enabled[i]) + " -> " + label(actual) + " (expected " + label(enabled[i + 1]) + ")");
            }
            for (int i = enabled.Length - 1; i > 0; i--)
            {
                object actual = target(enabled[i], FocusNavigationDirection.Previous);
                if (!ReferenceEquals(actual, enabled[i - 1]))
                {
                    mismatches++;
                    rows.Add("Reverse " + label(enabled[i]) + " -> " + label(actual) + " (expected " + label(enabled[i - 1]) + ")");
                }
            }
            rows.Add("Visual-order mismatches: " + mismatches);
            rows.Add("Settings save notifications: " + notifications + "; errors: " + errors.Count + "; fixture active: " + window.IsActive);
            if (notifications != 0 || errors.Count != 0 || window.IsActive) throw new InvalidOperationException("Inspection side-effect guard failed.");
            return string.Join(Environment.NewLine, rows);
        }
        finally
        {
            if (window != null) window.Close();
            try { if (editor != null) ((IDisposable)editor).Dispose(); }
            finally { try { if (fixture != null) ((IDisposable)fixture).Dispose(); } finally { SynchronizationContext.SetSynchronizationContext(original); AppDomain.CurrentDomain.AssemblyResolve -= resolve; } }
        }
    }
}
'@
}
[SettingsTabInspection]::Run($harnessPath, $nativePath, $ControlFields, $WindowWidth, $WindowHeight, $IncludeDisabled.IsPresent)