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

internal sealed class UiaRealTree : IUiaScopedTree
{
    // A full read searches the whole Visual Studio window for the prompt box and the Send/Stop buttons, which takes about half a second when
    // idle and several seconds when the machine is busy; one insertion does about six of them. After a full read finds exactly one prompt box,
    // the chat panel around it (the same panel the button search is limited to) is remembered, and later reads within ScopeLifetime search only
    // that panel (about 2.5 times faster), but only when the provider asks for it after the prompt box is bound; binding itself always reads
    // the whole window, so a second chat elsewhere is still noticed. Any failure, a stale panel or a read that finds no prompt box there falls
    // back to a full read.
    private static readonly TimeSpan ScopeLifetime = TimeSpan.FromMinutes(4);
    private AutomationElement? panelScope;
    private IntPtr panelWindow;
    private DateTime panelFullReadAt = DateTime.MinValue;

    public UiaTreeFind Find(IntPtr window, string inputName, IReadOnlyList<string> buttonNames) => FindCore(window, inputName, buttonNames, false);

    public UiaTreeFind FindScoped(IntPtr window, string inputName, IReadOnlyList<string> buttonNames) => FindCore(window, inputName, buttonNames, true);

    private UiaTreeFind FindCore(IntPtr window, string inputName, IReadOnlyList<string> buttonNames, bool allowScope)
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

        AutomationElementCollection? found = null;
        bool scoped = false;
        if (allowScope && panelScope != null && panelWindow == window && DateTime.UtcNow - panelFullReadAt < ScopeLifetime)
        {
            try
            {
                found = panelScope.FindAll(TreeScope.Descendants, any);
                scoped = HasEdit(found);
            }
            catch (Exception ex) when (ex is ElementNotAvailableException || ex is InvalidOperationException) { found = null; scoped = false; }
            if (!scoped) { panelScope = null; found = null; }
        }
        if (found == null)
        {
            try { found = root.FindAll(TreeScope.Descendants, any); }
            catch (ElementNotAvailableException) { throw new UiaElementStaleException(); }
        }

        var inputs = new List<IUiaElement>();
        var inputElements = new List<AutomationElement>();
        var buttons = new List<IUiaElement>();
        foreach (AutomationElement element in found)
        {
            ControlType type;
            try { type = element.Current.ControlType; }
            catch (ElementNotAvailableException) { continue; }
            if (type == ControlType.Edit) { inputs.Add(new UiaRealElement(element)); inputElements.Add(element); }
            else if (type == ControlType.Button) buttons.Add(new UiaRealElement(element));
        }
        // Busy/Send buttons elsewhere in the Visual Studio window (for example the Reader's own Stop button, or any other
        // Stop/Cancel) are not the chat's. With exactly one prompt box, only buttons in its chat panel are reported.
        if (scoped) return new UiaTreeFind(inputs, buttons);
        if (inputElements.Count == 1 && buttonNames.Count > 0)
        {
            List<IUiaElement>? panelButtons = ButtonsInChatPanel(inputElements[0], buttonConditions, buttonNames[0], out AutomationElement? panel);
            if (panelButtons != null) buttons = panelButtons;
            panelScope = panel; panelWindow = window; panelFullReadAt = DateTime.UtcNow;
        }
        else panelScope = null;
        return new UiaTreeFind(inputs, buttons);
    }

    private static bool HasEdit(AutomationElementCollection found)
    {
        foreach (AutomationElement element in found)
        {
            try { if (element.Current.ControlType == ControlType.Edit) return true; }
            catch (ElementNotAvailableException) { /* a vanished element is not an input */ }
        }
        return false;
    }

    // The chat panel is the smallest ancestor of the prompt box that contains the Send button, widened by one level so a
    // busy (Stop/Cancel) button that sits beside it is still seen. Null (keep the window-wide result) when none is found.
    private static List<IUiaElement>? ButtonsInChatPanel(AutomationElement input, List<Condition> buttonConditions, string sendName, out AutomationElement? panel)
    {
        panel = null;
        try
        {
            Condition send = new AndCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.NameProperty, sendName));
            Condition anyButton = buttonConditions.Count == 1 ? buttonConditions[0] : new OrCondition(buttonConditions.ToArray());
            TreeWalker walker = TreeWalker.ControlViewWalker;
            AutomationElement? ancestor = walker.GetParent(input);
            for (int depth = 0; ancestor != null && depth < 20; depth++, ancestor = walker.GetParent(ancestor))
            {
                if (ancestor.FindFirst(TreeScope.Descendants, send) == null) continue;
                AutomationElement scope = walker.GetParent(ancestor) ?? ancestor;
                var scoped = new List<IUiaElement>();
                foreach (AutomationElement button in scope.FindAll(TreeScope.Descendants, anyButton)) scoped.Add(new UiaRealElement(button));
                panel = scope;
                return scoped;
            }
        }
        catch (Exception ex) when (ex is ElementNotAvailableException || ex is InvalidOperationException) { }
        return null;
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
