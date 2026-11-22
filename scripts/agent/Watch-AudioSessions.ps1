<#
.SYNOPSIS
    Logs changes to the default playback device's audio sessions (process, state, volume, mute).
.DESCRIPTION
    Read-only diagnostic for the other-application audio policy (ducking/suppression). It lists every
    session on the default render device and prints one timestamped line whenever a session appears,
    disappears, or its volume, mute or state changes. It never changes any audio setting and does not
    use the microphone. Stop it with Ctrl+C or let -DurationSeconds elapse.
.PARAMETER DurationSeconds
    How long to watch. Default 60.
.PARAMETER IntervalMs
    Poll interval in milliseconds. Default 200.
.PARAMETER OutputFile
    Optional file that also receives the lines (UTF-8, overwritten).
.EXAMPLE
    .\scripts\agent\Watch-AudioSessions.ps1 -DurationSeconds 90 -OutputFile $env:TEMP\audio-sessions.txt
#>
[CmdletBinding()]
param(
    [int]$DurationSeconds = 60,
    [int]$IntervalMs = 200,
    [string]$OutputFile
)

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class AudioSessionSnapshot
{
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), ClassInterface(ClassInterfaceType.None)] class MMDeviceEnumerator { }
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDeviceEnumerator
    { int EnumAudioEndpoints(int dataFlow, uint stateMask, out object devices); int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDevice
    { int Activate(ref Guid iid, uint clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.Interface)] out object iface); }
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionManager2
    { int GetAudioSessionControl(ref Guid g, uint f, out IAudioSessionControl c); int GetSimpleAudioVolume(ref Guid g, uint f, out ISimpleAudioVolume v); int GetSessionEnumerator(out IAudioSessionEnumerator e); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionEnumerator
    { int GetCount(out int count); int GetSession(int index, out IAudioSessionControl session); }
    [ComImport, Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionControl { }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioSessionControl2
    { int GetState(out int state); int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string n); int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string n, ref Guid c); int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string p); int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string p, ref Guid c); int GetGroupingParam(out Guid g); int SetGroupingParam(ref Guid g, ref Guid c); int RegisterAudioSessionNotification(IntPtr n); int UnregisterAudioSessionNotification(IntPtr n); int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id); int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id); int GetProcessId(out uint pid); }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ISimpleAudioVolume
    { int SetMasterVolume(float l, ref Guid c); int GetMasterVolume(out float l); int SetMute(bool m, ref Guid c); int GetMute(out bool m); }

    // Each entry: pid, state (0 inactive, 1 active, 2 expired), volume, muted, instance identifier.
    public static List<object[]> Read()
    {
        var result = new List<object[]>();
        var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        IMMDevice device; Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
        Guid iid = typeof(IAudioSessionManager2).GUID; object managerObject;
        Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23, IntPtr.Zero, out managerObject));
        var manager = (IAudioSessionManager2)managerObject;
        IAudioSessionEnumerator sessions; Marshal.ThrowExceptionForHR(manager.GetSessionEnumerator(out sessions));
        int count; Marshal.ThrowExceptionForHR(sessions.GetCount(out count));
        for (int i = 0; i < count; i++)
        {
            IAudioSessionControl control; Marshal.ThrowExceptionForHR(sessions.GetSession(i, out control));
            var control2 = (IAudioSessionControl2)control; var volume = (ISimpleAudioVolume)control;
            uint pid; int state; float level; bool muted; string instance;
            control2.GetProcessId(out pid); control2.GetState(out state);
            volume.GetMasterVolume(out level); volume.GetMute(out muted); control2.GetSessionInstanceIdentifier(out instance);
            result.Add(new object[] { (int)pid, state, level, muted, instance });
        }
        return result;
    }
}
'@

function Get-Name([int]$ProcessId) {
    if ($ProcessId -eq 0) { return 'system' }
    $p = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
    if ($p) { return $p.ProcessName } else { return 'exited' }
}

$stateNames = @('inactive', 'active', 'expired')
$known = @{}
$clock = [Diagnostics.Stopwatch]::StartNew()
$lines = New-Object System.Collections.Generic.List[string]
function Emit([string]$text) {
    $line = '{0,7:N2}s {1}' -f $clock.Elapsed.TotalSeconds, $text
    Write-Output $line
    $lines.Add($line)
}

Emit "watching for $DurationSeconds s (read-only)"
while ($clock.Elapsed.TotalSeconds -lt $DurationSeconds) {
    $seen = @{}
    try {
        foreach ($s in [AudioSessionSnapshot]::Read()) {
            $key = "$($s[0])|$($s[4])"
            $seen[$key] = $true
            $text = '{0} (pid {1}) {2} volume {3:P0} muted {4}' -f (Get-Name $s[0]), $s[0], $stateNames[$s[1]], $s[2], $s[3]
            if (-not $known.ContainsKey($key)) { Emit "NEW     $text" }
            elseif ($known[$key] -ne $text) { Emit "CHANGED $text   (was: $($known[$key]))" }
            $known[$key] = $text
        }
        foreach ($key in @($known.Keys)) {
            if (-not $seen.ContainsKey($key)) { Emit "GONE    $($known[$key])"; $known.Remove($key) }
        }
    }
    catch { Emit "READ-ERROR $($_.Exception.Message)" }
    Start-Sleep -Milliseconds $IntervalMs
}
if ($OutputFile) { [IO.File]::WriteAllLines($OutputFile, $lines, (New-Object Text.UTF8Encoding($false))) }
