#nullable enable
using System;

namespace VsCopilotChatVoice.VisualStudio;

// Tells the package when the person closes the Reader window (as opposed to the extension hiding it itself), so that closing it can
// turn "Show the Reader window while reading" off. Code that hides the window on purpose brackets the call with Programmatic().
// Everything runs on the UI thread.
internal static class ReaderWindowState
{
    private static int programmatic;
    private static DateTime expectedCloseUntil = DateTime.MinValue;

    // Raised when the person closes the Reader window.
    internal static event Action? ClosedByUser;

    internal static bool IsProgrammatic => programmatic > 0;

    internal static IDisposable Programmatic()
    {
        programmatic++;
        return new Scope();
    }

    // The extension is about to hide the window itself: the close notification that follows (which may arrive a moment later, not inside
    // the hide call) is not the person closing it.
    internal static void ExpectClose() => expectedCloseUntil = DateTime.UtcNow.AddSeconds(3);

    // Returns true when the close was the extension's own doing, false when the person closed the window.
    internal static bool NotifyFrameClosed()
    {
        if (programmatic > 0) return true;
        if (DateTime.UtcNow < expectedCloseUntil) { expectedCloseUntil = DateTime.MinValue; return true; }
        ClosedByUser?.Invoke();
        return false;
    }

    private sealed class Scope : IDisposable
    {
        private bool done;
        public void Dispose() { if (done) return; done = true; programmatic--; }
    }
}
