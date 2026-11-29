using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VsCopilotChatVoice.InputController;
using VsCopilotChatVoice.Transcription;

// "Bring Visual Studio to the front before inserting": the decision and the wait, with every Windows effect replaced by a fake (no window is
// touched), plus the settings-file flag the controller reads. Nothing here moves a real window or sends input.
internal static class ForegroundAccessRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    private sealed class Fake
    {
        internal bool Enabled = true, Minimized, Foreground;
        internal int Idle = 10000, BringCalls, BecomesForegroundAfterPolls = 2, Polls;
        internal bool BringWorks = true;
        internal readonly List<int> Delays = new List<int>();
        internal readonly List<string> Trace = new List<string>();
        internal Task<BringResult> Run(CancellationToken cancel = default(CancellationToken)) =>
            ForegroundAccess.BringForwardAsync(() => Enabled, () =>
            {
                if (BringCalls > 0 && BringWorks && ++Polls >= BecomesForegroundAfterPolls) Foreground = true;
                return Foreground;
            }, () => Minimized, () => Idle, () => { BringCalls++; return false; }, ms => { Delays.Add(ms); return Task.FromResult(0); }, Trace.Add, cancel);
    }

    internal static int Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "vcv-fgaccess-" + Guid.NewGuid().ToString("N"));
        try
        {
            Decision();
            Flag(root);
            Console.WriteLine("PASS: foreground access, " + assertions + " assertions; fakes only, no window was moved.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
        finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (Exception) { } }
    }

    private static void Decision()
    {
        var off = new Fake { Enabled = false };
        Check(off.Run().GetAwaiter().GetResult() == BringResult.NotNeeded && off.BringCalls == 0 && off.Delays.Count == 0, "The window was moved with the setting off.");

        var already = new Fake { Foreground = true };
        Check(already.Run().GetAwaiter().GetResult() == BringResult.NotNeeded && already.BringCalls == 0, "A window already in front was brought forward.");

        var busy = new Fake { Idle = ForegroundAccess.MinimumIdleMilliseconds - 1 };
        Check(busy.Run().GetAwaiter().GetResult() == BringResult.UserActive && busy.BringCalls == 0 && busy.Trace.Single().Contains("Typing"), "The window was taken while the user was typing elsewhere.");
        var justIdle = new Fake { Idle = ForegroundAccess.MinimumIdleMilliseconds };
        Check(justIdle.Run().GetAwaiter().GetResult() == BringResult.Brought && justIdle.BringCalls == 1, "An idle user's window was not brought forward.");

        var normal = new Fake();
        Check(normal.Run().GetAwaiter().GetResult() == BringResult.Brought && normal.BringCalls == 1 && normal.Delays.Last() == ForegroundAccess.PaintMilliseconds &&
            normal.Trace.Single() == "capture-brought-window-forward minimized=False ms=" + ForegroundAccess.ForegroundPollMilliseconds, "A normal bring-forward did not wait for paint or log: " + string.Join("|", normal.Trace));

        var minimized = new Fake { Minimized = true, BecomesForegroundAfterPolls = 3 };
        Check(minimized.Run().GetAwaiter().GetResult() == BringResult.Brought && minimized.Delays.Last() == ForegroundAccess.RestoredPaintMilliseconds && minimized.Trace.Single().Contains("minimized=True"),
            "A minimized window was not given time to paint after it was restored: " + string.Join("|", minimized.Trace));

        var stuck = new Fake { BringWorks = false };
        Check(stuck.Run().GetAwaiter().GetResult() == BringResult.Failed && stuck.BringCalls == 1 && stuck.Trace.Single().StartsWith("capture-bring-forward-failed") &&
            stuck.Delays.Sum() == ForegroundAccess.ForegroundSettleLimitMilliseconds, "A window that never came forward was not reported after the limit.");

        using (var cts = new CancellationTokenSource())
        {
            var cancelled = new Fake { BringWorks = false };
            cts.Cancel();
            bool threw = false;
            try { cancelled.Run(cts.Token).GetAwaiter().GetResult(); } catch (OperationCanceledException) { threw = true; }
            Check(threw && cancelled.BringCalls == 1, "Cancelling did not stop the wait.");
        }
        Check(ForegroundAccess.MinimumIdleMilliseconds >= 1000, "The idle guard is too short to protect typing.");
        Retry();
        Check(!ForegroundAccess.IsMinimized(0) && !ForegroundAccess.TryBringForward(0), "A missing window was treated as real.");
        // The keyboard watch counts as busy until it has been started and has then seen a quiet stretch; it holds nothing but a time stamp.
        using (var keys = new ForegroundAccess.KeyboardQuiet())
        {
            Check(keys.QuietMilliseconds == 0, "An unstarted keyboard watch reported quiet.");
            keys.Begin(); keys.Begin();
            Check(keys.QuietMilliseconds >= 0, "A started keyboard watch reported a negative time.");
            keys.End(); keys.End();
            Check(keys.QuietMilliseconds == 0, "An ended keyboard watch reported quiet.");
        }
    }

    // A user who was busy when the text became ready gets the window as soon as they have been idle long enough, without waiting to come back.
    private static void Retry()
    {
        // The wait loop: the first poll sees an active user, a later one an idle user and brings the window forward.
        int idle = 500, polls = 0, brought = 0;
        bool foreground = false;
        Func<bool> isForeground = () => foreground;
        Task<bool> wait = CaptureControllerServer.WaitForForegroundAsync(isForeground, 5000, 5, null, CancellationToken.None, async () =>
        {
            polls++;
            if (polls == 3) idle = ForegroundAccess.MinimumIdleMilliseconds;
            BringResult result = await ForegroundAccess.BringForwardAsync(() => true, isForeground, () => false, () => idle, () => { brought++; foreground = true; return true; },
                ms => Task.FromResult(0), null, CancellationToken.None, traceSkip: false);
            Check(polls < 3 ? result == BringResult.UserActive : result == BringResult.Brought, "The retry result was wrong at poll " + polls + ": " + result);
        });
        Check(wait.GetAwaiter().GetResult() && brought == 1 && polls == 3, "The wait did not bring the window forward as soon as the user was idle: polls=" + polls + " brought=" + brought);

        // Without a retry action the wait behaves as before: it simply waits.
        int calls = 0;
        bool waited = CaptureControllerServer.WaitForForegroundAsync(() => ++calls > 4, 5000, 5, null, CancellationToken.None).GetAwaiter().GetResult();
        Check(waited && calls > 4, "The plain wait changed.");
        Check(ForegroundAccess.MaximumFailedAttempts >= 2 && ForegroundAccess.MaximumFailedAttempts <= 5, "The failed-attempt limit is unreasonable.");
    }

    private static void Flag(string root)
    {
        Directory.CreateDirectory(root);
        Check(!TranscriptionSetup.ReadGlobalFlag(root, "bringForward", false), "A missing settings file turned the flag on.");
        Check(TranscriptionSetup.ReadGlobalFlag(root, "bringForward", true), "The default was not returned for a missing file.");
        string file = Path.Combine(root, "global.xml");
        File.WriteAllText(file, "<voiceSettings version=\"1\" revision=\"1\" rate=\"2\" />");
        Check(!TranscriptionSetup.ReadGlobalFlag(root, "bringForward", false), "An unset flag was on.");
        File.WriteAllText(file, "<voiceSettings version=\"1\" revision=\"1\" bringForward=\"true\" />");
        Check(TranscriptionSetup.ReadGlobalFlag(root, "bringForward", false), "The saved flag was not read.");
        File.WriteAllText(file, "<voiceSettings version=\"1\" revision=\"1\" bringForward=\"false\" />");
        Check(!TranscriptionSetup.ReadGlobalFlag(root, "bringForward", true), "A false flag was read as true.");
        File.WriteAllText(file, "<voiceSettings version=\"1\" revision=\"1\" bringForward=\"maybe\" />");
        Check(!TranscriptionSetup.ReadGlobalFlag(root, "bringForward", false), "A malformed flag was not the default.");
        File.WriteAllText(file, "<voiceSettings bringForward=");
        Check(!TranscriptionSetup.ReadGlobalFlag(root, "bringForward", false), "A malformed file was not the default.");
    }
}
