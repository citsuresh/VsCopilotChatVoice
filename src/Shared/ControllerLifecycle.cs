#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace VsCopilotChatVoice.Lifetime
{
    internal enum ControllerAction { None, Launch, RequestStop, CancelStop }

    // When the capture controller should run, as a pure rule with no clock, process or UI (time is passed in, in milliseconds).
    //   Launch      the chat toolbar is shown and no controller is running (after a back-off, and not after too many quick failures);
    //   RequestStop the chat has been gone for GraceMilliseconds and a controller is running (the controller itself exits only when idle);
    //   CancelStop  the chat came back while a stop was requested and the controller is still running.
    // A controller that exits on its own while the chat is shown counts as a failure: the next launch waits 2 s, 4 s, 8 s ... up to a minute, and
    // after MaximumFailures quick failures in a row no more launches are tried until the chat has gone away and come back. A controller that ran
    // for StableMilliseconds before exiting resets the count.
    internal sealed class ControllerLifecycle
    {
        internal const int GraceMilliseconds = 60_000;
        internal const int StableMilliseconds = 30_000;
        internal const int MaximumFailures = 5;
        internal const int BaseBackoffMilliseconds = 2_000;
        internal const int MaximumBackoffMilliseconds = 60_000;

        private long? absentSince;
        private long launchedAt, nextLaunch;
        private bool owned = true;

        internal bool Running { get; private set; }
        internal bool StopRequested { get; private set; }
        internal bool GivenUp { get; private set; }
        internal int Failures { get; private set; }
        // False when a controller was already serving this Visual Studio (started by a script, not by the extension): it is never asked to stop.
        internal bool Owned => owned;

        // Called on every tick with whether the chat toolbar is currently shown.
        internal ControllerAction Next(bool chatShown, long now)
        {
            if (chatShown)
            {
                absentSince = null;
                if (Running && StopRequested) { StopRequested = false; return ControllerAction.CancelStop; }
                if (!Running && !GivenUp && now >= nextLaunch) return ControllerAction.Launch;
                return ControllerAction.None;
            }
            if (absentSince == null) absentSince = now;
            if (!Running)
            {
                // A fresh appearance of the chat later gets a fresh try.
                GivenUp = false; Failures = 0; nextLaunch = 0;
                return ControllerAction.None;
            }
            if (!StopRequested && now - absentSince.Value >= GraceMilliseconds)
            {
                if (!owned) return ControllerAction.None;
                StopRequested = true;
                return ControllerAction.RequestStop;
            }
            return ControllerAction.None;
        }

        // The controller was started by this extension.
        internal void Launched(long now) { Running = true; owned = true; StopRequested = false; launchedAt = now; }

        // A controller was already serving this Visual Studio; it is left alone.
        internal void Adopted(long now) { Running = true; owned = false; StopRequested = false; launchedAt = now; }

        // The controller could not be started (missing file, refused by Windows).
        internal void LaunchFailed(long now) => Failed(now);

        // The controller's process ended.
        internal void Exited(long now)
        {
            bool asked = StopRequested;
            long ranFor = now - launchedAt;
            Running = false; StopRequested = false;
            if (asked || !owned) { Failures = 0; return; }
            if (ranFor >= StableMilliseconds) Failures = 0;
            Failed(now);
        }

        private void Failed(long now)
        {
            Running = false; StopRequested = false;
            Failures++;
            if (Failures >= MaximumFailures) GivenUp = true;
            int shift = Math.Min(Failures - 1, 5);
            long backoff = Math.Min((long)MaximumBackoffMilliseconds, (long)BaseBackoffMilliseconds << shift);
            nextLaunch = now + backoff;
        }
    }

    // The one name both sides use for "the chat is gone, stop the controller when it is idle" (one per Visual Studio process).
    internal static class ControllerStopSignal
    {
        internal static string EventName(int ownerProcessId)
        {
            if (ownerProcessId <= 0) throw new ArgumentOutOfRangeException(nameof(ownerProcessId));
            return "Local\\VsCopilotChatVoice.ControllerStop." + ownerProcessId.ToString(CultureInfo.InvariantCulture);
        }
    }

    // A small log file that cannot grow without limit: when it passes MaximumBytes it becomes "<name>.1" (replacing the previous one) and a new
    // file starts. Content-free lines only; a failure to write is swallowed (logging must never break the controller).
    internal sealed class BoundedLogFile
    {
        private readonly object gate = new object();
        private readonly string path;
        private readonly long maximumBytes;

        internal BoundedLogFile(string path, long maximumBytes = 1_000_000)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A log path is required.", nameof(path));
            if (maximumBytes < 1024) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            this.path = path; this.maximumBytes = maximumBytes;
        }

        internal void Write(string line)
        {
            if (line == null) return;
            lock (gate)
            {
                try
                {
                    string? directory = Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    if (File.Exists(path) && new FileInfo(path).Length >= maximumBytes)
                    {
                        string old = path + ".1";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(path, old);
                    }
                    File.AppendAllText(path, line + Environment.NewLine, new UTF8Encoding(false));
                }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException || error is NotSupportedException) { }
            }
        }
    }
}
