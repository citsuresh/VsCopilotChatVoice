#nullable enable
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using VsCopilotChatVoice.Gestures;

namespace VsCopilotChatVoice.Gestures
{
    internal sealed partial class UiaRealElement
    {
        internal bool TryClickPoint(out Point point)
        {
            point = default;
            try { return element.TryGetClickablePoint(out point); }
            catch (ElementNotAvailableException) { throw new UiaElementStaleException(); }
        }

        internal bool OwnsClickPoint(Point point)
        {
            try
            {
                AutomationElement? hit = AutomationElement.FromPoint(point);
                int[] expected = element.GetRuntimeId();
                for (int depth = 0; hit != null && depth < 8; depth++, hit = TreeWalker.RawViewWalker.GetParent(hit))
                    if (hit.GetRuntimeId().SequenceEqual(expected)) return true;
                return false;
            }
            catch (ElementNotAvailableException) { throw new UiaElementStaleException(); }
        }
    }
}

namespace VsCopilotChatVoice.InputController
{
    internal sealed class UiaRealInputClicker : IUiaInputClicker
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(NativePoint point);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern uint SendInput(uint count, Input[] inputs, int size);
        [StructLayout(LayoutKind.Sequential)] private struct NativePoint { internal int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct Mouse
        { internal int X, Y; internal uint Data, Flags, Time; internal IntPtr Extra; }
        [StructLayout(LayoutKind.Explicit)] private struct Data { [FieldOffset(0)] internal Mouse Mouse; }
        [StructLayout(LayoutKind.Sequential)] private struct Input { internal uint Type; internal Data Data; }

        public bool Click(IUiaElement input, IntPtr window, int owner)
        {
            if (!(input is UiaRealElement real) || !real.TryClickPoint(out Point point) ||
                double.IsNaN(point.X) || double.IsNaN(point.Y) || double.IsInfinity(point.X) || double.IsInfinity(point.Y) ||
                point.X < int.MinValue || point.X > int.MaxValue || point.Y < int.MinValue || point.Y > int.MaxValue) return false;
            var location = new NativePoint { X = checked((int)point.X), Y = checked((int)point.Y) };
            bool Valid()
            {
                IntPtr hit = WindowFromPoint(location);
                IntPtr root = GetAncestor(hit, 2);
                return root == window && GetForegroundWindow() == window && real.OwnsClickPoint(point) &&
                    GetWindowThreadProcessId(root, out uint pid) != 0 && pid == owner;
            }
            if (!Valid()) return false;
            foreach (int key in new[] { 0x01, 0x02, 0x10, 0x11, 0x12, 0x5B, 0x5C })
                if ((GetAsyncKeyState(key) & 0x8000) != 0) return false;
            int left = GetSystemMetrics(76), top = GetSystemMetrics(77), width = GetSystemMetrics(78), height = GetSystemMetrics(79);
            if (width <= 1 || height <= 1 || location.X < left || location.X >= left + width || location.Y < top || location.Y >= top + height)
                return false;
            Input Move(uint flags) => new Input { Data = new Data { Mouse = new Mouse
            { X = (int)((long)(location.X - left) * 65535 / (width - 1)), Y = (int)((long)(location.Y - top) * 65535 / (height - 1)), Flags = flags } } };
            int size = Marshal.SizeOf(typeof(Input));
            if (SendInput(1, new[] { Move(0x8001 | 0x4000) }, size) != 1 || !Valid()) return false;
            uint sent = SendInput(2, new[] { Move(0x0002), Move(0x0004) }, size);
            if (sent == 1) SendInput(1, new[] { Move(0x0004) }, size);
            return sent == 2 && Valid();
        }
    }
}