#nullable enable
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace VsCopilotChatVoice.InputController
{
    // "Bring Visual Studio to the front when inserting" (on by default; a quiet bringForward="false" in the global settings file turns it off). When the transcript is ready and another window is in front,
    // the chat window is restored (if it was minimized) and brought forward, and insertion then runs under its usual guards (foreground, keyboard
    // focus, draft unchanged, chat state), which still refuse if anything is off. It never takes the front while the user is working in another
    // window (any keyboard or mouse input within MinimumIdleMilliseconds): then the controller keeps waiting for them to come back, as it does
    // when the option is off. It never sends a key, so no menu can be triggered in the window that was in front.
    internal enum BringResult { NotNeeded, UserActive, Failed, Brought }

    internal static class ForegroundAccess
    {
        // How many times a failed attempt (Windows refused to bring the window forward) is repeated while waiting for the user.
        internal const int MaximumFailedAttempts = 3;
        // The chat window is not taken while a key was pressed within this long (typing in another window). The mouse is not considered: it cannot
        // send characters into the window that is brought forward.
        internal const int MinimumIdleMilliseconds = 1500;
        internal const int ForegroundPollMilliseconds = 50;
        internal const int ForegroundSettleLimitMilliseconds = 1500;
        // After a window was restored from minimized, its content needs a moment to be laid out and painted before the chat input is on screen.
        internal const int RestoredPaintMilliseconds = 700;
        internal const int PaintMilliseconds = 250;

        // Pure decision plus the wait, with every native effect injected so it is tested offline. The caller repeats it while it waits for the
        // user, so a user who was busy a moment ago gets the window as soon as they have been idle long enough. UserActive and Failed never mean
        // the insertion failed: the caller keeps waiting for the user to come back.
        internal static async Task<BringResult> BringForwardAsync(Func<bool> enabled, Func<bool> isForeground, Func<bool> isMinimized, Func<int> idleMilliseconds,
            Func<bool> tryBring, Func<int, Task> delay, Action<string>? trace, CancellationToken cancel, bool traceSkip = true)
        {
            if (!enabled() || isForeground()) return BringResult.NotNeeded;
            int idle = idleMilliseconds();
            if (idle < MinimumIdleMilliseconds)
            {
                if (traceSkip) trace?.Invoke("capture-bring-forward-skipped reason=Typing quietMs=" + idle);
                return BringResult.UserActive;
            }
            bool minimized = isMinimized();
            tryBring();
            int waited = 0;
            while (!isForeground() && waited < ForegroundSettleLimitMilliseconds)
            {
                await delay(ForegroundPollMilliseconds).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
                waited += ForegroundPollMilliseconds;
            }
            if (!isForeground())
            {
                trace?.Invoke("capture-bring-forward-failed reason=NotForeground minimized=" + minimized + " waitedMs=" + waited);
                return BringResult.Failed;
            }
            await delay(minimized ? RestoredPaintMilliseconds : PaintMilliseconds).ConfigureAwait(false);
            trace?.Invoke("capture-brought-window-forward minimized=" + minimized + " ms=" + waited);
            return BringResult.Brought;
        }

        // ---- Windows effects ----

        // Remembers when a key was last seen pressed. It looks only at whether any key is down or was pressed since the last look (never which key),
        // only between the end of a recording and the insertion, and keeps nothing but one time stamp.
        internal sealed class KeyboardQuiet : IDisposable
        {
            private int lastActivity = Environment.TickCount;
            private CancellationTokenSource? sampling;

            // Starts watching (the end of the recording). Until then, and right after starting, the keyboard counts as busy.
            internal void Begin()
            {
                if (sampling != null) return;
                lastActivity = Environment.TickCount;
                sampling = new CancellationTokenSource();
                CancellationToken token = sampling.Token;
                Task.Run(async () =>
                {
                    try { while (!token.IsCancellationRequested) { Sample(); await Task.Delay(SampleMilliseconds, token).ConfigureAwait(false); } }
                    catch (OperationCanceledException) { }
                });
            }

            internal void End() { CancellationTokenSource? old = sampling; sampling = null; if (old != null) { old.Cancel(); old.Dispose(); } }
            public void Dispose() => End();

            internal int QuietMilliseconds
            {
                get
                {
                    if (sampling == null) return 0;
                    Sample();
                    return unchecked(Environment.TickCount - lastActivity);
                }
            }

            private void Sample() { if (AnyKeyActivity()) lastActivity = Environment.TickCount; }
        }

        internal const int SampleMilliseconds = 100;
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);

        // Any keyboard key down, or pressed since the last look. The mouse buttons (codes 1 to 6) are skipped.
        private static bool AnyKeyActivity()
        {
            for (int key = 0x07; key <= 0xFE; key++)
                if ((GetAsyncKeyState(key) & 0x8001) != 0) return true;
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo { internal uint Size; internal uint Time; }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr window);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint thread, uint attachTo, bool attach);
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo info);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        private const int ShowRestore = 9;

        internal static bool IsMinimized(long window) => window > 0 && IsWindow((IntPtr)window) && IsIconic((IntPtr)window);

        // Milliseconds since the last keyboard or mouse input anywhere on the desktop.
        internal static int IdleMilliseconds()
        {
            var info = new LastInputInfo { Size = (uint)Marshal.SizeOf(typeof(LastInputInfo)) };
            if (!GetLastInputInfo(ref info)) return 0;
            return (int)Math.Min(int.MaxValue, unchecked((uint)Environment.TickCount - info.Time));
        }

        // Restores the window if it is minimized (to its previous size or maximized state) and asks Windows to bring it forward. Windows lets a
        // background program take the front only when it shares the input queue of the window that has it, so this attaches to that thread for the
        // moment of the call. No keys are sent. Returns true when the window is in front straight away.
        internal static bool TryBringForward(long window)
        {
            var target = (IntPtr)window;
            if (window <= 0 || !IsWindow(target)) return false;
            if (IsIconic(target)) ShowWindow(target, ShowRestore);
            IntPtr front = GetForegroundWindow();
            uint frontThread = front == IntPtr.Zero ? 0 : GetWindowThreadProcessId(front, out _);
            uint ours = GetCurrentThreadId();
            bool attached = frontThread != 0 && frontThread != ours && AttachThreadInput(ours, frontThread, true);
            try
            {
                BringWindowToTop(target);
                SetForegroundWindow(target);
            }
            finally { if (attached) AttachThreadInput(ours, frontThread, false); }
            return GetForegroundWindow() == target;
        }

        // The controller's use. first = the first attempt for this insertion (it reads the setting, resets the failure count and logs a skip); later
        // calls come from the wait for the user, about every 250 ms, and stay quiet unless something happens.
        internal sealed class Session
        {
            private readonly Func<bool> enabled;
            private readonly Action<string>? trace;
            private readonly CancellationToken cancel;
            private readonly Func<int> quietMilliseconds;
            private bool enabledNow;
            private int failures;
            internal Session(Func<bool> enabled, Action<string>? trace, CancellationToken cancel, Func<int>? quietMilliseconds = null)
            { this.enabled = enabled; this.trace = trace; this.cancel = cancel; this.quietMilliseconds = quietMilliseconds ?? IdleMilliseconds; }

            internal async Task<bool> TryAsync(long window, bool first)
            {
                if (first) { enabledNow = enabled(); failures = 0; }
                if (!enabledNow || failures >= MaximumFailedAttempts) return false;
                BringResult result = await BringForwardAsync(() => enabledNow, () => GetForegroundWindow().ToInt64() == window, () => IsMinimized(window),
                    quietMilliseconds, () => TryBringForward(window), ms => Task.Delay(ms, cancel), trace, cancel, first).ConfigureAwait(false);
                if (result == BringResult.Failed) failures++;
                return result == BringResult.Brought;
            }
        }
    }
}
