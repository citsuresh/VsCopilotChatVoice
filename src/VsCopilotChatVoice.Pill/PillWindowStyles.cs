#nullable enable
using System;
using System.Runtime.InteropServices;

namespace VsCopilotChatVoice.Pill;

// Win32 window-style handling for the pill. The pill is a click-through, never-activated tool window: it must not take
// focus from Visual Studio, appear in Alt+Tab or the taskbar, or intercept clicks meant for the chat underneath. Recovery
// actions are therefore never placed on the pill (see docs\IMPLEMENTATION_PLAN.md).
internal static class PillWindowStyles
{
    internal const int GwlExStyle = -20;
    internal const int WsExTransparent = 0x00000020;
    internal const int WsExToolWindow = 0x00000080;
    internal const int WsExNoActivate = 0x08000000;
    internal const int WsExLayered = 0x00080000;
    internal const int WsExAppWindow = 0x00040000;

    internal const int RequiredExStyles = WsExTransparent | WsExToolWindow | WsExNoActivate | WsExLayered;

    internal static int ComputeExStyle(int existing) => (existing | RequiredExStyles) & ~WsExAppWindow;

    internal static bool HasRequiredStyles(int exStyle) => (exStyle & RequiredExStyles) == RequiredExStyles && (exStyle & WsExAppWindow) == 0;

    internal const uint SwpNoSize = 0x0001;
    internal const uint SwpNoMove = 0x0002;
    internal const uint SwpNoActivate = 0x0010;
    internal const uint SwpShowWindow = 0x0040;
    internal static readonly IntPtr HwndTopmost = new IntPtr(-1);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    internal static int GetExStyle(IntPtr hwnd) => unchecked((int)(long)GetWindowLongPtr(hwnd, GwlExStyle));

    internal static void ApplyRequiredStyles(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) throw new ArgumentException("A window handle is required.", nameof(hwnd));
        int style = ComputeExStyle(GetExStyle(hwnd));
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(style));
        if (!HasRequiredStyles(GetExStyle(hwnd))) throw new InvalidOperationException("The pill window styles could not be applied.");
    }

    // Moves and sizes in device pixels without activating the window or changing its z-order beyond topmost.
    internal static void Place(IntPtr hwnd, PillRect bounds, bool show)
    {
        if (!bounds.IsValid || bounds.Width > int.MaxValue || bounds.Height > int.MaxValue) throw new ArgumentException("Invalid bounds.", nameof(bounds));
        uint flags = SwpNoActivate | (show ? SwpShowWindow : 0);
        if (!SetWindowPos(hwnd, HwndTopmost, bounds.Left, bounds.Top, (int)bounds.Width, (int)bounds.Height, flags))
            throw new InvalidOperationException("The pill window could not be positioned.");
    }

    internal static bool IsVisible(IntPtr hwnd) => IsWindowVisible(hwnd);

    internal static IntPtr Foreground() => GetForegroundWindow();
}
