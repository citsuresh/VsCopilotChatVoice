<#
.SYNOPSIS
Starts the external pill host for one Visual Studio window and keeps it alive until that window closes.

.DESCRIPTION
Resolves a devenv.exe window (by -Hwnd or a unique -TitleContains), optionally finds the solution path from that devenv's
command line, and starts VsCopilotChatVoice.PillHost.exe with `--chat-hwnd <hwnd> [--solution <path>]` and the
VSCOPILOTCHATVOICE_PILL_UI=1 guard set for that child only. The host reads commands from stdin and exits when stdin closes, so
this script stays running, owning the pipe, until the host exits by itself (the chat window is gone) or you stop the script
(Ctrl+C or closing it); the host is then asked to `quit` and stopped by its own PID only if it does not exit.
The host only paints a pill while a request is active (it starts hidden); with no commands sent nothing is shown.
It never touches the microphone, a chat draft or any setting. The VSIX does not use this script.

.PARAMETER Hwnd           Visual Studio window handle (hex, 0x optional).
.PARAMETER TitleContains  Title substring of the target window instead of -Hwnd; must match exactly one devenv window.
.PARAMETER Solution       Absolute .sln/.slnx path. Default: the first such path on the devenv command line, else none.
.PARAMETER NoSolution     Do not pass --solution even if one could be found.
.PARAMETER HostPath       PillHost exe. Default: the newest of src\VsCopilotChatVoice.PillHost\bin\{Release,Debug}\net48.
.PARAMETER DryRun         Print what would be started and exit without starting anything.

.NOTES
Starts a process that can paint on screen (when a request is shown). Windows PowerShell 5.1 compatible.
Exit code: the host's exit code (0 normal, 2 faulted, 3 unhandled, 4 refused argument), or 1 for a launcher error.
#>
[CmdletBinding()]
param(
    [string]$Hwnd,
    [string]$TitleContains,
    [string]$Solution,
    [switch]$NoSolution,
    [string]$HostPath,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'

function Fail([string]$message) { [Console]::Error.WriteLine($message); exit 1 }

Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class PillLauncherWin
{
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    public static uint PidOf(IntPtr h) { uint p; GetWindowThreadProcessId(h, out p); return p; }
    public static string TitleOf(IntPtr h) { var s = new StringBuilder(256); GetWindowText(h, s, 256); return s.ToString(); }
    public static List<IntPtr> Visible() { var l = new List<IntPtr>(); EnumWindows((h, p) => { if (IsWindowVisible(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
}
'@

function Test-IsDevenv([IntPtr]$handle) {
    $p = [PillLauncherWin]::PidOf($handle)
    $proc = Get-Process -Id $p -ErrorAction SilentlyContinue
    return ($null -ne $proc -and $proc.ProcessName -eq 'devenv')
}

if ([string]::IsNullOrWhiteSpace($Hwnd) -eq [string]::IsNullOrWhiteSpace($TitleContains)) { Fail 'Pass exactly one of -Hwnd or -TitleContains.' }

if ($Hwnd) {
    $text = $Hwnd.Trim(); if ($text.StartsWith('0x', [StringComparison]::OrdinalIgnoreCase)) { $text = $text.Substring(2) }
    $value = [long]0
    if (-not [long]::TryParse($text, [Globalization.NumberStyles]::AllowHexSpecifier, [Globalization.CultureInfo]::InvariantCulture, [ref]$value)) { Fail "Not a hexadecimal window handle: $Hwnd" }
    $handle = [IntPtr]$value
}
else {
    $found = @([PillLauncherWin]::Visible() | Where-Object { (Test-IsDevenv $_) -and [PillLauncherWin]::TitleOf($_).Contains($TitleContains) })
    if ($found.Count -eq 0) { Fail "No visible Visual Studio window title contains '$TitleContains'." }
    if ($found.Count -gt 1) { Fail ("Several windows match; pass -Hwnd. Candidates: " + (($found | ForEach-Object { '0x{0:X} {1}' -f [long]$_, [PillLauncherWin]::TitleOf($_) }) -join ' | ')) }
    $handle = $found[0]
}
if (-not [PillLauncherWin]::IsWindow($handle)) { Fail ('Window 0x{0:X} does not exist.' -f [long]$handle) }
if (-not (Test-IsDevenv $handle)) { Fail ('Window 0x{0:X} does not belong to devenv.exe.' -f [long]$handle) }
$devenvPid = [PillLauncherWin]::PidOf($handle)

if (-not $HostPath) {
    $root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
    $candidates = foreach ($cfg in 'Release', 'Debug') {
        $c = Join-Path $root "src\VsCopilotChatVoice.PillHost\bin\$cfg\net48\VsCopilotChatVoice.PillHost.exe"
        if (Test-Path -LiteralPath $c) { Get-Item -LiteralPath $c }
    }
    $best = @($candidates | Sort-Object LastWriteTime -Descending | Select-Object -First 1)
    if ($best.Count -eq 0) { Fail 'PillHost is not built under src\VsCopilotChatVoice.PillHost\bin; build it or pass -HostPath.' }
    $HostPath = $best[0].FullName
}
if (-not (Test-Path -LiteralPath $HostPath -PathType Leaf)) { Fail "PillHost not found: $HostPath" }

if (-not $NoSolution -and -not $Solution) {
    $cim = Get-CimInstance Win32_Process -Filter "ProcessId = $devenvPid" -ErrorAction SilentlyContinue
    if ($cim -and $cim.CommandLine) {
        $m = [regex]::Match($cim.CommandLine, '"([A-Za-z]:\\[^"]+\.slnx?)"|([A-Za-z]:\\\S+\.slnx?)', 'IgnoreCase')
        if ($m.Success) { $Solution = if ($m.Groups[1].Success) { $m.Groups[1].Value } else { $m.Groups[2].Value } }
    }
}
if ($NoSolution) { $Solution = $null }
if ($Solution -and -not [IO.Path]::IsPathRooted($Solution)) { Fail '-Solution must be an absolute path.' }

$arguments = '--chat-hwnd 0x{0:X}' -f [long]$handle
if ($Solution) { $arguments += ' --solution "' + $Solution + '"' }
Write-Output ("Window: 0x{0:X} (devenv pid {1}) '{2}'" -f [long]$handle, $devenvPid, [PillLauncherWin]::TitleOf($handle))
Write-Output "Host:   $HostPath"
Write-Output "Args:   $arguments"
if ($DryRun) { Write-Output 'Dry run: nothing started.'; exit 0 }

$psi = New-Object Diagnostics.ProcessStartInfo
$psi.FileName = $HostPath
$psi.Arguments = $arguments
$psi.UseShellExecute = $false
$psi.RedirectStandardInput = $true
$psi.EnvironmentVariables.Remove('DOTNET_ROOT')
$psi.EnvironmentVariables['VSCOPILOTCHATVOICE_PILL_UI'] = '1'
$hostProcess = [Diagnostics.Process]::Start($psi)
Write-Output "Started host pid $($hostProcess.Id). It exits when the window closes; Ctrl+C stops it."
try {
    while (-not $hostProcess.WaitForExit(1000)) { }
    Write-Output "Host exited with code $($hostProcess.ExitCode)."
    exit $hostProcess.ExitCode
}
finally {
    if (-not $hostProcess.HasExited) {
        try { $hostProcess.StandardInput.WriteLine('quit'); $hostProcess.StandardInput.Flush() } catch { }
        if (-not $hostProcess.WaitForExit(5000)) { Stop-Process -Id $hostProcess.Id }
    }
}
