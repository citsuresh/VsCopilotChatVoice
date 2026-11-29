#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using VsCopilotChatVoice.Pill;

namespace VsCopilotChatVoice.PillHost;

// Read-only measurer of the originating Visual Studio chat window: it finds the prompt textbox through UI Automation and
// reads geometry only. It never clicks, types, focuses, scrolls or changes anything, and it keeps no draft text (one
// character is read to learn whether the draft is empty, then discarded). Capture-lifecycle mode skips all text patterns
// and places the pill outside the textbox using geometry only. Call it from one background thread only.
//
// Real layout (Visual Studio Insiders chat, 150% scale): the Edit named "Ask Copilot" (AutomationId WpfTextView) sits inside
// a Custom element with AutomationId WpfTextViewHost. The host is the prompt textbox (full width and text-row height); the
// Edit is only the text view inside it. The controls row (attach, picker, mic, send) is a later sibling below the host.
// Exactly one visible Edit of that name is required; none or several (two chat panes) are treated as not measurable.
internal sealed class PillChatReader
{
    internal const string InputName = "Ask Copilot";
    internal const string TextboxHostId = "WpfTextViewHost";
    private const long FindRetryMilliseconds = 1000;

    private readonly IntPtr window;
    private readonly int ownProcessId;
    private readonly bool captureLifecycle;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private AutomationElement? edit;
    private AutomationElement? host;
    private long nextFindAt;

    internal PillChatReader(IntPtr window, int ownProcessId, bool captureLifecycle = false)
    {
        this.window = window;
        this.ownProcessId = ownProcessId;
        this.captureLifecycle = captureLifecycle;
    }

    // True once the chat window no longer exists; the host exits instead of lingering.
    internal bool WindowGone { get; private set; }

    // Accepts a hexadecimal handle (0x optional) of an existing window owned by a devenv.exe process; anything else is refused.
    internal static bool TryParseDevenvWindow(string? text, out IntPtr window)
    {
        window = IntPtr.Zero;
        if (string.IsNullOrEmpty(text)) return false;
        string digits = text!.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? text.Substring(2) : text;
        if (digits.Length == 0 || digits.Length > 16 || !long.TryParse(digits, System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture, out long value) || value == 0) return false;
        IntPtr candidate = new IntPtr(value);
        if (!IsWindow(candidate)) return false;
        GetWindowThreadProcessId(candidate, out uint processId);
        try
        {
            using (Process process = Process.GetProcessById((int)processId))
                if (!string.Equals(process.ProcessName, "devenv", StringComparison.OrdinalIgnoreCase)) return false;
        }
        catch (Exception)
        {
            return false;
        }
        window = candidate;
        return true;
    }

    internal PillChatReading? Read()
    {
        if (!IsWindow(window))
        {
            WindowGone = true;
            return null;
        }

        IntPtr root = GetAncestor(window, GaRoot);
        if (root == IntPtr.Zero) root = window;
        if (IsIconic(root)) return null;
        if (!GetWindowRect(root, out Rect32 ownerRect)) return null;
        PillRect? owner = PillChatMeasure.FromBounds(ownerRect.Left, ownerRect.Top, (double)ownerRect.Right - ownerRect.Left, (double)ownerRect.Bottom - ownerRect.Top);
        if (!owner.HasValue) return null;

        IntPtr monitor = MonitorFromWindow(root, MonitorDefaultToNearest);
        MonitorInfo info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info)) return null;
        PillRect? workArea = PillChatMeasure.FromBounds(info.Work.Left, info.Work.Top, (double)info.Work.Right - info.Work.Left, (double)info.Work.Bottom - info.Work.Top);
        if (!workArea.HasValue) return null;

        PillChatReading reading = new PillChatReading
        {
            Owner = owner.Value,
            WorkArea = workArea.Value,
            DpiScale = PillChatMeasure.ScaleFromDpi(GetDpiForWindow(root)),
        };

        try
        {
            if (!EnsureElements()) return null;
            Rect bounds = host!.Current.BoundingRectangle;
            PillRect? textbox = PillChatMeasure.FromBounds(bounds.X, bounds.Y, bounds.Width, bounds.Height);
            if (!textbox.HasValue || host.Current.IsOffscreen)
            {
                Forget();
                return null;
            }
            reading.Textbox = textbox;
            if (captureLifecycle) reading.OutsideTextbox = true;
            else ReadDraft(reading);
        }
        catch (Exception)
        {
            // A stale element, a busy chat or a UI Automation failure: treat as not measurable and look again next time.
            Forget();
            return null;
        }

        reading.CoveredByAnotherWindow = IsCovered(root, textbox: reading.Textbox.Value);
        return reading;
    }

    private void Forget()
    {
        edit = null;
        host = null;
    }

    private bool EnsureElements()
    {
        if (edit != null && host != null) return true;
        long now = clock.ElapsedMilliseconds;
        if (now < nextFindAt) return false;
        nextFindAt = now + FindRetryMilliseconds;

        AutomationElement rootElement = AutomationElement.FromHandle(window);
        System.Windows.Automation.Condition condition = new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty, InputName),
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit));
        AutomationElement? only = null;
        foreach (AutomationElement candidate in rootElement.FindAll(TreeScope.Descendants, condition))
        {
            if (candidate.Current.IsOffscreen) continue;
            if (only != null) return false;
            only = candidate;
        }
        if (only == null) return false;

        AutomationElement? parent = TreeWalker.RawViewWalker.GetParent(only);
        if (parent == null || parent.Current.AutomationId != TextboxHostId) return false;
        edit = only;
        host = parent;
        return true;
    }

    private void ReadDraft(PillChatReading reading)
    {
        reading.Draft = PillDraftKind.Unknown;
        if (edit == null || !edit.TryGetCurrentPattern(TextPattern.Pattern, out object pattern) || !(pattern is TextPattern text)) return;
        System.Windows.Automation.Text.TextPatternRange document = text.DocumentRange;
        if (document.GetText(1).Length == 0)
        {
            reading.Draft = PillDraftKind.Empty;
            return;
        }

        List<PillRect> lines = new List<PillRect>();
        foreach (Rect line in document.GetBoundingRectangles())
        {
            PillRect? rect = PillChatMeasure.FromBounds(line.X, line.Y, line.Width, line.Height);
            if (rect.HasValue) lines.Add(rect.Value);
        }
        reading.Draft = PillDraftKind.HasText;
        reading.DraftLines = lines;
    }

    // Covered when any sample point of the textbox belongs to a top-level window of another process than ours that is not the
    // chat's own top-level window, or to no window at all. The pill's own window (our process) never counts.
    private bool IsCovered(IntPtr root, PillRect textbox)
    {
        foreach (KeyValuePair<int, int> point in PillChatMeasure.CoverageSamples(textbox))
        {
            IntPtr hit = WindowFromPoint(new Point32 { X = point.Key, Y = point.Value });
            if (hit == IntPtr.Zero) { LastCover = "no window at (" + point.Key + "," + point.Value + ")"; return true; }
            IntPtr hitRoot = GetAncestor(hit, GaRoot);
            if (hitRoot == IntPtr.Zero) hitRoot = hit;
            if (hitRoot == root) continue;
            GetWindowThreadProcessId(hitRoot, out uint processId);
            if (processId == (uint)ownProcessId) continue;
            LastCover = Describe(hitRoot, processId, point.Key, point.Value);
            return true;
        }
        LastCover = "";
        return false;
    }

    // Content-free description of whatever covered the pill the last time a check said covered: the other program's name, its window's
    // class and rectangle, and the sampled point. No window title or text. For the diagnostic log only.
    internal string LastCover { get; private set; } = "";

    private static string Describe(IntPtr window, uint processId, int x, int y)
    {
        string name = "?";
        try { using (Process process = Process.GetProcessById((int)processId)) name = process.ProcessName; }
        catch (Exception) { /* the program ended or cannot be read */ }
        string rect = "";
        if (GetWindowRect(window, out Rect32 bounds)) rect = " rect=(" + bounds.Left + "," + bounds.Top + "," + bounds.Right + "," + bounds.Bottom + ")";
        return "program=" + name + rect + " at (" + x + "," + y + ")";
    }

    // The same hit test for the pill's own rectangle. Reads no UI Automation state, so it is safe on the dispatcher thread;
    // an unreadable window is treated as covered so the pill hides.
    internal bool IsRectCovered(PillRect rect)
    {
        if (!IsWindow(window)) return true;
        IntPtr root = GetAncestor(window, GaRoot);
        if (root == IntPtr.Zero) root = window;
        return IsCovered(root, rect);
    }

    private const uint GaRoot = 2;
    private const uint MonitorDefaultToNearest = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        internal int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32
    {
        internal int X, Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        internal int Size;
        internal Rect32 Monitor;
        internal Rect32 Work;
        internal uint Flags;
    }

    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect32 rect);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point32 point);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
}
