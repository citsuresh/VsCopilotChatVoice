using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using VsCopilotChatVoice.InputController;
using VsCopilotChatVoice.Lifetime;

// When the capture controller runs: launch when the chat toolbar is shown, stop after a grace period when it is gone, retry limits and back-off,
// the stop-event name, and the bounded log file. Pure rules and temp files; no process is started.
internal static class ControllerLifecycleRegressionTests
{
    private static int assertions;

    private static void Check(bool value, string description)
    {
        assertions++;
        if (!value) throw new InvalidOperationException(description);
    }

    internal static int Run()
    {
        string root = Path.Combine(Path.GetTempPath(), "vcv-lifecycle-" + Guid.NewGuid().ToString("N"));
        try
        {
            Rules();
            Failures();
            Names();
            ShutdownAdmission().GetAwaiter().GetResult();
            Log(root);
            Console.WriteLine("PASS: controller lifecycle, " + assertions + " assertions; no process was started.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine("FAIL: " + ex); return 1; }
        finally { try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch (Exception) { } }
    }

    private static async Task ShutdownAdmission()
    {
        var activity = new ControllerActivity();
        bool requested = true, busy = false;
        int stops = 0;
        activity.IsBusy = () => busy;
        var pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        activity.HasPendingWork = () => pending.Task;
        Task<bool> check = activity.TryStopAsync(() => requested, () => stops++);
        Check(!check.IsCompleted, "The fake dispatcher check did not suspend shutdown.");
        requested = false;
        pending.SetResult(false);
        Check(!await check && stops == 0, "A withdrawn stop used a stale idle result.");

        requested = true;
        pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        check = activity.TryStopAsync(() => requested, () => stops++);
        Check(activity.TryBeginStart(), "Start was rejected before shutdown admission.");
        pending.SetResult(false);
        Check(!await check && stops == 0, "Shutdown cancelled a start still preparing before active assignment.");
        busy = true;
        activity.EndStart();
        Check(!await activity.TryStopAsync(() => requested, () => stops++), "An active request was stopped.");
        busy = false;

        pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        check = activity.TryStopAsync(() => requested, () => stops++);
        Check(activity.TryBeginStart(), "A second start was rejected before admission.");
        activity.EndStart();
        pending.SetResult(false);
        Check(!await check && stops == 0, "Shutdown reused a pending-work result from before a completed start.");
        activity.HasPendingWork = () => Task.FromResult(true);
        Check(!await activity.TryStopAsync(() => requested, () => stops++), "Pending recovery was discarded.");
        activity.HasPendingWork = () => Task.FromResult(false);
        Check(await activity.TryStopAsync(() => requested, () => stops++) && stops == 1, "A current idle stop was not admitted.");
        Check(!activity.TryBeginStart(), "Start was admitted after shutdown committed.");
        Check(!await activity.TryStopAsync(() => requested, () => stops++) && stops == 1, "Shutdown committed twice.");
    }

    private static void Rules()
    {
        var l = new ControllerLifecycle();
        Check(l.Next(false, 0) == ControllerAction.None && !l.Running, "A controller was launched with no chat.");
        Check(l.Next(true, 1000) == ControllerAction.Launch, "The chat toolbar being shown did not launch the controller.");
        l.Launched(1000);
        Check(l.Running && l.Owned && l.Next(true, 2000) == ControllerAction.None, "A running controller was launched again.");

        // The chat disappears: nothing happens until the grace period has passed.
        Check(l.Next(false, 10_000) == ControllerAction.None, "The controller was stopped at once when the chat disappeared.");
        Check(l.Next(false, 10_000 + ControllerLifecycle.GraceMilliseconds - 1) == ControllerAction.None, "The controller was stopped before the grace period.");
        // The chat flickers back before the grace period ends: the absence is forgotten and the grace starts over.
        Check(l.Next(true, 40_000) == ControllerAction.None && l.Running && !l.StopRequested, "A chat that came back did not cancel the pending stop.");
        Check(l.Next(false, 50_000) == ControllerAction.None, "The absence did not start a new grace period.");
        Check(l.Next(false, 50_000 + ControllerLifecycle.GraceMilliseconds) == ControllerAction.RequestStop && l.StopRequested, "The controller was not asked to stop after the grace period.");
        Check(l.Next(false, 200_000) == ControllerAction.None, "The stop was requested more than once.");
        // The chat returns while the controller is still busy finishing: the request is withdrawn.
        Check(l.Next(true, 201_000) == ControllerAction.CancelStop && !l.StopRequested && l.Running, "A returning chat did not withdraw the stop request.");
        // Stopped for real after a request.
        Check(l.Next(false, 300_000) == ControllerAction.None && l.Next(false, 300_000 + ControllerLifecycle.GraceMilliseconds) == ControllerAction.RequestStop, "A second stop was not requested.");
        l.Exited(400_000);
        Check(!l.Running && l.Failures == 0 && !l.GivenUp, "A requested stop counted as a failure.");
        Check(l.Next(false, 401_000) == ControllerAction.None, "A stopped controller was launched with no chat.");
        Check(l.Next(true, 402_000) == ControllerAction.Launch, "The chat coming back did not launch the controller again.");

        // A controller that was already serving this Visual Studio is adopted and never asked to stop.
        var adopted = new ControllerLifecycle();
        adopted.Adopted(0);
        Check(!adopted.Owned && adopted.Next(true, 100) == ControllerAction.None, "An adopted controller was launched or touched.");
        Check(adopted.Next(false, 200) == ControllerAction.None && adopted.Next(false, 200 + ControllerLifecycle.GraceMilliseconds * 5) == ControllerAction.None && !adopted.StopRequested,
            "An adopted controller was asked to stop.");
    }

    private static void Failures()
    {
        var l = new ControllerLifecycle();
        long now = 0;
        long[] expectedDelays = { 2000, 4000, 8000, 16000 };
        for (int i = 0; i < expectedDelays.Length; i++)
        {
            Check(l.Next(true, now) == ControllerAction.Launch, "Launch " + i + " was not offered.");
            l.Launched(now);
            now += 1000;                                   // dies after one second: a quick failure
            l.Exited(now);
            Check(l.Failures == i + 1 && !l.GivenUp, "Failure " + i + " was not counted.");
            Check(l.Next(true, now + expectedDelays[i] - 1) == ControllerAction.None, "Launch " + i + " did not wait for its back-off.");
            Check(l.Next(true, now + expectedDelays[i]) == ControllerAction.Launch, "Launch " + i + " was not allowed after its back-off.");
            now += expectedDelays[i];
        }
        l.Launched(now); now += 1000; l.Exited(now);
        Check(l.Failures == ControllerLifecycle.MaximumFailures && l.GivenUp, "The retry limit was not reached.");
        Check(l.Next(true, now + 10 * 60_000) == ControllerAction.None, "A launch was tried after giving up.");
        // Gone and back again: a fresh try.
        Check(l.Next(false, now + 11 * 60_000) == ControllerAction.None && !l.GivenUp && l.Failures == 0, "Giving up was not reset when the chat went away.");
        Check(l.Next(true, now + 12 * 60_000) == ControllerAction.Launch, "No fresh try after the chat came back.");

        // A controller that ran for a good while before exiting is not a quick failure.
        var stable = new ControllerLifecycle();
        stable.Launched(0);
        stable.Exited(ControllerLifecycle.StableMilliseconds);
        Check(stable.Failures == 1, "A stable run that ended was not counted once.");
        var again = new ControllerLifecycle();
        for (int i = 0; i < 3; i++) { again.Launched(0); again.Exited(1000); }
        again.Launched(100_000); again.Exited(100_000 + ControllerLifecycle.StableMilliseconds);
        Check(again.Failures == 1 && !again.GivenUp, "A stable run did not reset the failure count.");

        // A launch that could not even start counts the same way and backs off.
        var broken = new ControllerLifecycle();
        broken.LaunchFailed(0);
        Check(broken.Failures == 1 && broken.Next(true, 1999) == ControllerAction.None && broken.Next(true, 2000) == ControllerAction.Launch, "A failed launch did not back off.");
        long maximum = 0; var capped = new ControllerLifecycle();
        for (int i = 0; i < 20; i++) { capped.LaunchFailed(maximum); }
        Check(capped.GivenUp, "Repeated failed launches never gave up.");
    }

    private static void Names()
    {
        Check(ControllerStopSignal.EventName(1234) == "Local\\VsCopilotChatVoice.ControllerStop.1234", "The stop event name changed.");
        bool refused = false;
        try { ControllerStopSignal.EventName(0); } catch (ArgumentOutOfRangeException) { refused = true; }
        Check(refused, "A zero process id was accepted.");
        Check(ControllerStopSignal.EventName(1) != ControllerStopSignal.EventName(2), "Two Visual Studio processes share a stop event.");
    }

    private static void Log(string root)
    {
        string path = Path.Combine(root, "logs", "controller.log");
        var log = new BoundedLogFile(path, 2048);
        for (int i = 0; i < 100; i++) log.Write("line " + i + " " + new string('x', 60));
        Check(File.Exists(path) && File.Exists(path + ".1"), "The log did not rotate.");
        Check(new FileInfo(path).Length < 4096 && new FileInfo(path + ".1").Length < 4096, "The log files grew past their bound.");
        Check(Directory.GetFiles(Path.GetDirectoryName(path)).Length == 2, "The log left more than two files.");
        Check(File.ReadAllText(path).Contains("line 99"), "The newest line was lost.");
        log.Write(null);
        new BoundedLogFile(Path.Combine(root, "no" + new string('?', 1) + "pe", "x.log")).Write("a path that cannot be written must not throw");
        bool refused = false;
        try { new BoundedLogFile(" "); } catch (ArgumentException) { refused = true; }
        Check(refused, "An empty log path was accepted.");
    }
}
