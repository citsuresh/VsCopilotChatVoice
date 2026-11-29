<#
Purpose: Exercise the real capture-insertion Prepare/Complete path with a synthetic transcript, then clear only its exact marker.
Parameters: AssemblyPath, OwnerPid, WindowHandle, Marker, CaptureHotkeyDisabled. Requires the caller's UI lock, quiet check, cursor indicator and verified empty focused Exp composer.
Modifies: The selected Exp draft and transient clipboard only. No Send or direct capture request. Synthetic Ctrl chords can trigger an enabled capture frontend, so the caller must disable capture/hotkey handling and explicitly confirm that prerequisite. No draft/clipboard content is output.
An unresolved clipboard restore keeps this owned probe process and its snapshot alive for explicit recovery; never terminate it merely to finish the test.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$AssemblyPath,
    [Parameter(Mandatory = $true)][int]$OwnerPid,
    [Parameter(Mandatory = $true)][long]$WindowHandle,
    [string]$Marker = 'voice production insertion probe',
    [switch]$CaptureHotkeyDisabled
)
$ErrorActionPreference = 'Stop'
if (-not $CaptureHotkeyDisabled) {
    throw 'Disable the Exp capture frontend/hotkey first, then confirm with -CaptureHotkeyDisabled. Synthetic Ctrl chords must not start microphone capture.'
}
$identity = Get-CimInstance Win32_Process -Filter "ProcessId=$OwnerPid"
if ($identity.Name -ne 'devenv.exe' -or $identity.CommandLine -notmatch '(?i)/RootSuffix\s+Exp') {
    throw 'Synthetic insertion probe requires an explicitly selected Exp instance.'
}
if ([string]::IsNullOrWhiteSpace($Marker) -or $Marker.Length -gt 80 -or $Marker.IndexOf([char]0) -ge 0) {
    throw 'A short synthetic marker is required.'
}
$assembly = (Resolve-Path -LiteralPath $AssemblyPath).Path
Add-Type -TypeDefinition @'
using System;
using System.Collections;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

public static class SyntheticInsertionProbe
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    public static IDisposable RetainedHost { get; private set; }
    [StructLayout(LayoutKind.Sequential)]
    private struct LastInput { public uint Size; public uint Tick; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInput input);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    private static uint Stamp()
    {
        LastInput input = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
        if (!GetLastInputInfo(ref input)) throw new InvalidOperationException("Input stamp unavailable.");
        return input.Tick;
    }
    public static bool Run(string path, int owner, long window, string marker)
    {
        Assembly assembly = Assembly.LoadFrom(path);
        Type type = assembly.GetType("VsCopilotChatVoice.InputController.CaptureInsertionHost", true);
        Action<string> report = message => Console.WriteLine("synthetic-probe:" + message);
        object host = type.GetMethod("Create", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { "1", "1", owner, report });
        long generation = 1;
        uint expectedInput = Stamp();
        bool retainOriginal = false;
        try
        {
            bool prepared = ((Task<bool>)type.GetMethod("PrepareAsync", Instance)
                .Invoke(host, new object[] { generation, (long?)window, CancellationToken.None })).GetAwaiter().GetResult();
            IDictionary requests = (IDictionary)type.GetField("requests", Instance).GetValue(host);
            object coordinator = requests[generation];
            string refusal = coordinator.GetType().GetProperty("Refusal", Instance).GetValue(coordinator, null).ToString();
            Console.WriteLine("SyntheticPrepare=" + prepared + "; Refusal=" + refusal);
            if (!prepared || refusal != "None") return false;
            if (GetForegroundWindow() != new IntPtr(window))
            {
                Console.WriteLine("SyntheticComplete refused before mutation: foreground changed.");
                return false;
            }
            // An uncancelled fixture admits once; production retains its own focus/revision/clipboard guards.
            Func<bool> admit = () =>
            {
                bool foreground = GetForegroundWindow() == new IntPtr(window);
                Console.WriteLine("SyntheticAdmission: inputUnchanged=" + (Stamp() == expectedInput) + "; foreground=" + foreground);
                return foreground;
            };
            retainOriginal = true;
            bool inserted = ((Task<bool>)type.GetMethod("CompleteAsync", Instance)
                .Invoke(host, new object[] { generation, marker, CancellationToken.None, admit })).GetAwaiter().GetResult();
            Console.WriteLine("SyntheticCompleteInserted=" + inserted);
            object adapter = coordinator.GetType().GetField("adapter", Instance).GetValue(coordinator);
            object provider = adapter == null ? null : adapter.GetType().GetField("provider", Instance).GetValue(adapter);
            if (provider != null)
            {
                object paste = provider.GetType().GetProperty("LastPaste", Instance).GetValue(provider, null);
                bool changed = (bool)paste.GetType().GetProperty("ClipboardChanged", Instance).GetValue(paste, null);
                object restored = paste.GetType().GetProperty("ClipboardRestored", Instance).GetValue(paste, null);
                retainOriginal = changed && !object.Equals(restored, true);
                Console.WriteLine("SyntheticClipboardRestored=" + (restored == null ? "Unknown" : restored.ToString()));
            }
            if (!inserted || retainOriginal) return false;
            object clear = provider.GetType().GetMethod("ClearMarkerForSmoke", Instance)
                .Invoke(provider, new object[] { marker });
            bool cleared = (bool)clear.GetType().GetProperty("Cleared", Instance).GetValue(clear, null);
            object reason = clear.GetType().GetProperty("Reason", Instance).GetValue(clear, null);
            Console.WriteLine("SyntheticMarkerCleared=" + cleared + "; Reason=" + reason);
            return cleared && reason.ToString() == "None";
        }
        finally
        {
            if (retainOriginal) RetainedHost = (IDisposable)host;
            else ((IDisposable)host).Dispose();
        }
    }
}
'@
$passed = $false
try { $passed = [SyntheticInsertionProbe]::Run($assembly, $OwnerPid, $WindowHandle, $Marker) }
catch {
    if ([SyntheticInsertionProbe]::RetainedHost -eq $null) { throw }
    "Probe completion failed: $($_.Exception.GetType().Name); restoration is unresolved."
}
if (-not $passed) {
    if ([SyntheticInsertionProbe]::RetainedHost -ne $null) {
        "BLOCKED: original clipboard retained in owned probe PID=$PID; no automatic retry/disposal."
        while ($true) { Start-Sleep -Seconds 30 }
    }
    throw 'Synthetic production insertion probe did not pass. No automatic insertion retry.'
}
'PASS: synthetic production Prepare/Complete and exact-marker cleanup; no recording or Send.'
