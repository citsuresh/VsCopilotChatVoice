#nullable enable
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Threading;
using VsCopilotChatVoice.Input;
using VsCopilotChatVoice.Lifetime;

namespace VsCopilotChatVoice.VisualStudio;

// Starts the capture controller (the program that records, transcribes and inserts) while the Copilot Chat toolbar is shown, and stops it when the
// chat has been gone for a while. The rule itself is ControllerLifecycle; this class only carries it out: it starts the program from the extension's
// own Controller folder, keeps its output in a size-bounded log, and asks it to stop through a named event, on which the controller exits only
// when it is idle (never during a recording, transcription or insertion, nor while a failed insertion's text waits for Copy or Dismiss).
// The controller also ends by itself when this Visual Studio process ends. UI thread only.
internal sealed class ControllerSupervisor : IDisposable
{
    // Set to "1" when something else starts the controller (the launch scripts do), so two controllers never serve the same Visual Studio.
    internal const string DisableVariable = "VSCOPILOTCHATVOICE_NO_CONTROLLER";
    // Development override: a folder holding a controller build (the controller and pill host programs) to use instead of the packaged one.
    internal const string DirectoryVariable = "VSCOPILOTCHATVOICE_CONTROLLER_DIR";
    internal const string ControllerFile = "VsCopilotChatVoice.InputController.exe";
    internal const string PillHostFile = "VsCopilotChatVoice.PillHost.exe";
    internal const string PackagedFolder = "Controller";

    // What the controller needs switched on in its own environment (the same gates the launch scripts set for it).
    internal static readonly string[] GateVariables =
    {
        "VSCOPILOTCHATVOICE_CAPTURE_HW", "VSCOPILOTCHATVOICE_INPUT_CAPTURE", "VSCOPILOTCHATVOICE_METADATA_POC", "VSCOPILOTCHATVOICE_INPUT_INSERT"
    };

    private readonly Func<bool> chatShown;
    private readonly Action<string> log;
    private readonly Action<Exception> report;
    private readonly string packageDirectory;
    private readonly ControllerLifecycle lifecycle = new ControllerLifecycle();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly DispatcherTimer timer;
    private readonly int ownerProcessId = Process.GetCurrentProcess().Id;
    private readonly BoundedLogFile logFile;
    private EventWaitHandle? stopEvent;
    private Process? process;
    private bool disposed;

    internal ControllerSupervisor(Func<bool> chatShown, Action<string> log, Action<Exception> report, string packageDirectory, string? logPath = null)
    {
        this.chatShown = chatShown ?? throw new ArgumentNullException(nameof(chatShown));
        this.log = log ?? throw new ArgumentNullException(nameof(log));
        this.report = report ?? throw new ArgumentNullException(nameof(report));
        this.packageDirectory = packageDirectory ?? throw new ArgumentNullException(nameof(packageDirectory));
        logFile = new BoundedLogFile(logPath ?? DefaultLogPath());
        timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (sender, args) => Tick();
        timer.Start();
        log("controller supervisor started; the controller runs while the chat toolbar is shown");
    }

    internal static bool IsEnabled(string? disable = null) => (disable ?? Environment.GetEnvironmentVariable(DisableVariable)) != "1";

    internal static void ConfigureGates(ProcessStartInfo start, string? insertion)
    {
        foreach (string name in GateVariables) start.EnvironmentVariables[name] = "1";
        if (insertion == "0") start.EnvironmentVariables["VSCOPILOTCHATVOICE_INPUT_INSERT"] = "0";
    }

    internal static string DefaultLogPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VsCopilotChatVoice", "Logs", "controller.log");

    // The folder to run the controller from: the development override if it holds both programs, otherwise the extension's Controller folder.
    internal static string? ResolveDirectory(string packageDirectory, string? overrideDirectory)
    {
        if (!string.IsNullOrWhiteSpace(overrideDirectory) && overrideDirectory!.IndexOfAny(Path.GetInvalidPathChars()) < 0 && overrideDirectory.IndexOf('"') < 0 &&
            Path.IsPathRooted(overrideDirectory) && HasBoth(overrideDirectory)) return overrideDirectory;
        string packaged = Path.Combine(packageDirectory, PackagedFolder);
        return HasBoth(packaged) ? packaged : null;
    }

    private static bool HasBoth(string directory) =>
        File.Exists(Path.Combine(directory, ControllerFile)) && File.Exists(Path.Combine(directory, PillHostFile));

    internal static string BuildArguments(int ownerProcessId, string pillHostPath)
    {
        if (ownerProcessId <= 0) throw new ArgumentOutOfRangeException(nameof(ownerProcessId));
        if (string.IsNullOrWhiteSpace(pillHostPath) || pillHostPath.IndexOf('"') >= 0) throw new ArgumentException("An unquoted pill host path is required.", nameof(pillHostPath));
        return "--capture --owner-pid " + ownerProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture) + " --use-settings --pill-host \"" + pillHostPath + "\"";
    }

    private void Tick()
    {
        if (disposed) return;
        try
        {
            switch (lifecycle.Next(chatShown(), clock.ElapsedMilliseconds))
            {
                case ControllerAction.Launch: Launch(); break;
                case ControllerAction.RequestStop: SetStop(true, "the chat has been gone for a while; asking the controller to stop when it is idle"); break;
                case ControllerAction.CancelStop: SetStop(false, "the chat is back; the stop request was withdrawn"); break;
            }
        }
        catch (Exception error) when (!(error is OutOfMemoryException))
        {
            try { report(error); } catch (Exception) { /* reporting must never break the timer */ }
        }
    }

    private void SetStop(bool requested, string message)
    {
        if (stopEvent == null) return;
        if (requested) stopEvent.Set(); else stopEvent.Reset();
        log("controller: " + message);
    }

    private void Launch()
    {
        long now = clock.ElapsedMilliseconds;
        string? directory = ResolveDirectory(packageDirectory, Environment.GetEnvironmentVariable(DirectoryVariable));
        if (directory == null)
        {
            log("controller files were not found in the extension; no controller started");
            lifecycle.LaunchFailed(now);
            return;
        }
        // Something else already serves this Visual Studio (a launch script started a controller): leave it alone.
        if (File.Exists(@"\\.\pipe\" + InputControllerProtocol.PipeName(ownerProcessId)))
        {
            lifecycle.Adopted(now);
            log("a controller is already serving this Visual Studio; it was not started by the extension and will be left running");
            return;
        }
        try
        {
            stopEvent ??= new EventWaitHandle(false, EventResetMode.ManualReset, ControllerStopSignal.EventName(ownerProcessId));
            stopEvent.Reset();
            var start = new ProcessStartInfo(Path.Combine(directory, ControllerFile), BuildArguments(ownerProcessId, Path.Combine(directory, PillHostFile)))
            {
                UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = directory,
                RedirectStandardOutput = true, RedirectStandardError = true
            };
            ConfigureGates(start, Environment.GetEnvironmentVariable("VSCOPILOTCHATVOICE_INPUT_INSERT"));
            var child = new Process { StartInfo = start, EnableRaisingEvents = true };
            string prefix = "[" + ownerProcessId + "] ";
            child.OutputDataReceived += (sender, args) => { if (args.Data != null) logFile.Write(prefix + args.Data); };
            child.ErrorDataReceived += (sender, args) => { if (args.Data != null) logFile.Write(prefix + args.Data); };
            child.Exited += (sender, args) => timer.Dispatcher.BeginInvoke(new Action(() => OnExited(child)));
            if (!child.Start()) { child.Dispose(); lifecycle.LaunchFailed(now); log("the controller did not start"); return; }
            child.BeginOutputReadLine();
            child.BeginErrorReadLine();
            process = child;
            lifecycle.Launched(now);
            log("controller started (process " + child.Id + ") from " + (directory == Path.Combine(packageDirectory, PackagedFolder) ? "the extension" : "the development override"));
        }
        catch (Exception error) when (error is Win32Exception || error is InvalidOperationException || error is IOException || error is UnauthorizedAccessException)
        {
            lifecycle.LaunchFailed(now);
            log("the controller could not be started (" + error.GetType().Name + ")");
        }
    }

    private void OnExited(Process child)
    {
        if (disposed) return;
        int code = -1;
        try { code = child.ExitCode; } catch (InvalidOperationException) { }
        bool expected = lifecycle.StopRequested;
        if (ReferenceEquals(process, child)) { process = null; lifecycle.Exited(clock.ElapsedMilliseconds); }
        try { child.Dispose(); } catch (InvalidOperationException) { }
        log("controller " + (expected ? "stopped when idle" : "exited by itself") + " (code " + code + ")");
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        timer.Stop();
        // The controller ends with this Visual Studio anyway; the request makes it leave as soon as it is idle if this is only the package unloading.
        try { if (lifecycle.Running && lifecycle.Owned) stopEvent?.Set(); } catch (ObjectDisposedException) { }
        try { stopEvent?.Dispose(); } catch (ObjectDisposedException) { }
        try { process?.Dispose(); } catch (InvalidOperationException) { }
        process = null;
    }
}
