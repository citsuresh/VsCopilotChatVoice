#nullable enable
using System;
using System.Collections.Generic;

namespace VsCopilotChatVoice.VisualStudio;

// The seam between the Reader window and the package for the voice, speed and volume controls on the Reader. Visual Studio creates the
// Reader tool window without a reference to the package, so the package publishes what the Reader needs here (the same way the Reader
// asks the host to open Settings). Everything is used on the UI thread. When Apply is null (tests, or no package) the Reader shows no
// voice controls and behaves exactly as before.
internal static class ReaderVoiceBridge
{
    // The speech worker used to list the installed voices (the same one the Settings page uses).
    internal static string? WorkerPath { get; set; }

    // Saves a change where each setting currently comes from (window, solution or global, like the toolbar speaker toggle) and refreshes
    // the runtime settings, so the next sentence is spoken with it. voice: null = unchanged, "" = the default voice, otherwise a voice name;
    // rate -10..10 and volume 0..100: null = unchanged. Returns false when nothing could be saved.
    internal static Func<string?, int?, int?, bool>? Apply { get; set; }

    // The names of the installed, usable voices once they have been listed; null until then.
    internal static IReadOnlyList<string>? Voices { get; set; }
}
