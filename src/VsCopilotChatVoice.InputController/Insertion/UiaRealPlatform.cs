#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace VsCopilotChatVoice.Gestures;

// The one real System.Windows.Automation binding behind UiaChatProvider. Compiled ONLY into the opt-in smoke executable
// (src\VsCopilotChatVoice.InsertSmoke); never referenced by the controller, the VSIX or the regression test executable,
// and never run by the offline probes (the probe only source-scans this file).
//
// Read-only apart from ValuePattern.SetValue. It never invokes a control, takes focus, activates or moves a window,
// touches the clipboard or sends keys (those live in UiaRealInput.cs); the Send button can only be found and described.

internal sealed class UiaRealDesktop : IUiaDesktop
{
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();

    public bool TryGetWindowOwner(IntPtr window, out int processId)
    {
        processId = 0;
        if (window == IntPtr.Zero || !IsWindow(window)) return false;
        if (GetWindowThreadProcessId(window, out uint pid) == 0 || pid == 0) return false;
        processId = unchecked((int)pid);
        return true;
    }

    public bool TryGetProcessStartTicks(int processId, out long startTicks)
    {
        startTicks = 0;
        try
        {
            using Process process = Process.GetProcessById(processId);
            if (process.HasExited) return false;
            startTicks = process.StartTime.ToUniversalTime().Ticks;
            return startTicks > 0;
        }
        catch (Exception) { return false; }
    }

    public IntPtr ForegroundWindow() => GetForegroundWindow();
}

internal sealed class UiaRealTree : IUiaTree
{
    public UiaTreeFind Find(IntPtr window, string inputName, IReadOnlyList<string> buttonNames)
    {
        if (window == IntPtr.Zero) throw new ArgumentException("A window handle is required.", nameof(window));
        if (string.IsNullOrEmpty(inputName)) throw new ArgumentException("An input name is required.", nameof(inputName));
        if (buttonNames == null) throw new ArgumentNullException(nameof(buttonNames));

        AutomationElement root;
        try { root = AutomationElement.FromHandle(window); }
        catch (Exception ex) when (ex is ElementNotAvailableException || ex is ArgumentException) { throw new UiaElementStaleException(); }

        var buttonConditions = new List<Condition>();
        foreach (string name in buttonNames)
            buttonConditions.Add(new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.NameProperty, name)));
        Condition inputCondition = new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit),
            new PropertyCondition(AutomationElement.NameProperty, inputName));
        Condition any = inputCondition;
        if (buttonConditions.Count == 1) any = new OrCondition(inputCondition, buttonConditions[0]);
        else if (buttonConditions.Count > 1)
        {
            var all = new List<Condition> { inputCondition };
            all.AddRange(buttonConditions);
            any = new OrCondition(all.ToArray());
        }

        AutomationElementCollection found;
        try { found = root.FindAll(TreeScope.Descendants, any); }
        catch (ElementNotAvailableException) { throw new UiaElementStaleException(); }

        var inputs = new List<IUiaElement>();
        var buttons = new List<IUiaElement>();
        foreach (AutomationElement element in found)
        {
            ControlType type;
            try { type = element.Current.ControlType; }
            catch (ElementNotAvailableException) { continue; }
            if (type == ControlType.Edit) inputs.Add(new UiaRealElement(element));
            else if (type == ControlType.Button) buttons.Add(new UiaRealElement(element));
        }
        return new UiaTreeFind(inputs, buttons);
    }
}

internal sealed partial class UiaRealElement : IUiaElement
{
    private readonly AutomationElement element;

    internal UiaRealElement(AutomationElement element) => this.element = element ?? throw new ArgumentNullException(nameof(element));

    public string RuntimeKey => Guard(() => string.Join(".", element.GetRuntimeId()));
    public string Name => Guard(() => element.Current.Name ?? "");
    public string AutomationId => Guard(() => element.Current.AutomationId ?? "");
    public string ClassName => Guard(() => element.Current.ClassName ?? "");
    public string? ParentAutomationId => Guard(() =>
    {
        AutomationElement? parent = TreeWalker.RawViewWalker.GetParent(element);
        return parent == null ? null : parent.Current.AutomationId ?? "";
    });
    public bool IsOffscreen => Guard(() => element.Current.IsOffscreen);
    public bool IsEnabled => Guard(() => element.Current.IsEnabled);
    public bool HasKeyboardFocus => Guard(() => element.Current.HasKeyboardFocus);
    public bool IsPassword => Guard(() => element.Current.IsPassword);
    public bool SupportsValue => Guard(() => (bool)element.GetCurrentPropertyValue(AutomationElement.IsValuePatternAvailableProperty));
    public bool SupportsText => Guard(() => (bool)element.GetCurrentPropertyValue(AutomationElement.IsTextPatternAvailableProperty));
    public bool SupportsInvoke => Guard(() => (bool)element.GetCurrentPropertyValue(AutomationElement.IsInvokePatternAvailableProperty));

    public bool? ValueIsReadOnly => Guard<bool?>(() =>
    {
        if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out object? pattern)) return null;
        return ((ValuePattern)pattern).Current.IsReadOnly;
    });

    // The document's read-only attribute when the control states one; null when it is absent, mixed or unsupported.
    public bool? TextIsReadOnly => Guard<bool?>(() =>
    {
        if (!element.TryGetCurrentPattern(TextPattern.Pattern, out object? pattern)) return null;
        object value = ((TextPattern)pattern).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
        return value is bool flag ? flag : (bool?)null;
    });

    public string? ReadValue() => Guard<string?>(() =>
    {
        if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out object? pattern)) return null;
        return ((ValuePattern)pattern).Current.Value;
    });

    public UiaTextRead ReadText(int maxCharacters)
    {
        if (maxCharacters < 1) throw new ArgumentOutOfRangeException(nameof(maxCharacters));
        return Guard(() =>
        {
            if (!element.TryGetCurrentPattern(TextPattern.Pattern, out object? pattern)) return new UiaTextRead(null, false);
            string text = ((TextPattern)pattern).DocumentRange.GetText(maxCharacters) ?? "";
            return new UiaTextRead(text, text.Length < maxCharacters);
        });
    }

    public UiaCaretRead ReadCaret() => Guard(() =>
    {
        if (!element.TryGetCurrentPattern(TextPattern.Pattern, out object? pattern)) return new UiaCaretRead(null, null);
        var text = (TextPattern)pattern;
        TextPatternRange[] selection = text.GetSelection();
        if (selection.Length != 1) return new UiaCaretRead(null, null);
        TextPatternRange range = selection[0];
        bool hasSelection = range.GetText(1).Length > 0;
        bool atEnd = range.CompareEndpoints(TextPatternRangeEndpoint.End, text.DocumentRange, TextPatternRangeEndpoint.End) == 0;
        return new UiaCaretRead(atEnd, hasSelection);
    });

    public void SetValue(string value)
    {
        if (value == null) throw new ArgumentNullException(nameof(value));
        Guard(() =>
        {
            if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out object? pattern)) throw new UiaElementStaleException();
            ((ValuePattern)pattern).SetValue(value);
            return true;
        });
    }

    private static T Guard<T>(Func<T> read)
    {
        try { return read(); }
        catch (ElementNotAvailableException) { throw new UiaElementStaleException(); }
    }
}
