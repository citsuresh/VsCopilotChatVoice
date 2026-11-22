#nullable enable
using System;
using System.IO;
using VsCopilotChatVoice.Pill;
using VsCopilotChatVoice.Settings;

// Exercises the pill look feed: saved global/solution settings to `style` protocol lines, change detection, failure
// tolerance and the read-only peek of the settings store. Uses fake readers and one isolated temporary settings folder;
// no window, process, Visual Studio, production preferences or microphone is used.
internal static class PillStyleWatcherRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string message)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(message);
    }

    private static VoiceScopeSnapshot Snap(long revision, string? color = null, int? transparency = null) =>
        new VoiceScopeSnapshot(revision, new VoiceOverrides(pillColor: color, pillTransparency: transparency));

    private static void Lines()
    {
        var watcher = new PillStyleWatcher(() => Snap(0), null);
        Check(watcher.TryPoll(out string line) && line == "style default 0.70", "Nothing saved yields the default look once");
        Check(!watcher.TryPoll(out _), "An unchanged revision sends nothing");

        VoiceScopeSnapshot global = Snap(1, "#336699", 50);
        watcher = new PillStyleWatcher(() => global, null);
        Check(watcher.TryPoll(out line) && line == "style #336699 0.50", "A saved colour and transparency become a style line");
        Check(PillHostProtocol.TryParse(line, out PillHostCommand command) && command.Kind == PillHostCommandKind.Style, "The line passes the host parser");
        global = Snap(2, "#336699", 0);
        Check(watcher.TryPoll(out line) && line == "style #336699 1", "A new revision with a new value sends a new line");
        global = Snap(3, "#336699", 0);
        Check(!watcher.TryPoll(out _), "A new revision with the same look sends nothing");
    }

    private static void Solution()
    {
        VoiceScopeSnapshot global = Snap(1, "#112233", 20);
        VoiceScopeSnapshot solution = Snap(0);
        var watcher = new PillStyleWatcher(() => global, () => solution);
        Check(watcher.TryPoll(out string line) && line == "style #112233 0.80", "Without solution values the global look applies");
        solution = Snap(1, null, 60);
        Check(watcher.TryPoll(out line) && line == "style #112233 0.40", "A solution value overrides only what it sets");
        solution = Snap(2, "#AABBCC", 60);
        Check(watcher.TryPoll(out line) && line == "style #AABBCC 0.40", "A solution colour overrides the global one");
    }

    private static void Failures()
    {
        bool fail = false;
        VoiceScopeSnapshot global = Snap(1, "#336699", 50);
        var watcher = new PillStyleWatcher(() => fail ? throw new InvalidDataException("bad") : global, null);
        Check(watcher.TryPoll(out _), "The first read yields the look");
        fail = true;
        Check(!watcher.TryPoll(out _), "A malformed settings file keeps the current look");
        fail = false;
        global = Snap(2, "#336699", 40);
        Check(watcher.TryPoll(out string line) && line == "style #336699 0.60", "The watcher recovers once the file is readable again");

        foreach (Exception ex in new Exception[] { new IOException(), new UnauthorizedAccessException(), new TimeoutException(), new ArgumentException() })
        {
            var failing = new PillStyleWatcher(() => throw ex, null);
            Check(!failing.TryPoll(out _), ex.GetType().Name + " keeps the current look");
        }

        bool refused = false;
        try { _ = new PillStyleWatcher(null!, null); } catch (ArgumentNullException) { refused = true; }
        Check(refused, "A watcher needs a global reader");

        bool unexpected = false;
        try { new PillStyleWatcher(() => throw new InvalidOperationException(), null).TryPoll(out _); } catch (InvalidOperationException) { unexpected = true; }
        Check(unexpected, "Programming errors are not swallowed");
    }

    private static void Store()
    {
        string root = Path.Combine(Path.GetTempPath(), "VsCopilotChatVoice-style-" + Guid.NewGuid().ToString("N"));
        string legacy = Path.Combine(root, "legacy", "reader-version.txt");
        string solution = Path.Combine(root, "Sample.slnx");
        try
        {
            var store = new ScopedSettingsStore(Path.Combine(root, "Settings"), legacy);
            Check(store.PeekGlobal().Revision == 0 && store.PeekSolution(solution).Revision == 0, "Peeking an empty store reports revision 0");
            Check(!Directory.Exists(Path.Combine(root, "Settings")), "Peeking creates no folder, lock or file");

            var watcher = new PillStyleWatcher(store.PeekGlobal, () => store.PeekSolution(solution));
            Check(watcher.TryPoll(out string line) && line == "style default 0.70", "An empty store gives the default look");
            Check(!Directory.Exists(Path.Combine(root, "Settings")), "Following an empty store still writes nothing");

            store.UpdateGlobal(new VoiceSettingsPatch(new VoiceOverrides(pillColor: "#445566", pillTransparency: 10), new[] { VoiceSetting.PillColor, VoiceSetting.PillTransparency }));
            Check(watcher.TryPoll(out line) && line == "style #445566 0.90", "A saved global change is picked up");
            store.UpdateSolution(solution, new VoiceSettingsPatch(new VoiceOverrides(pillTransparency: 70), new[] { VoiceSetting.PillTransparency }));
            Check(watcher.TryPoll(out line) && line == "style #445566 0.30", "A saved solution change is picked up");

            File.WriteAllText(Path.Combine(root, "Settings", "global.xml"), "<voiceSettings version=\"9\"/>");
            Check(!watcher.TryPoll(out _), "A corrupt global file keeps the current look");
        }
        finally
        {
            try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    internal static int Run()
    {
        try
        {
            Lines();
            Solution();
            Failures();
            Store();
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("FAIL: " + error.Message);
            return 1;
        }
        Console.WriteLine("PASS: pill style feed, " + assertions + " assertions; isolated temporary settings only, no window, process or microphone used");
        return 0;
    }
}
