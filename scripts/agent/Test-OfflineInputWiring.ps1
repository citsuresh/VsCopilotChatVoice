<#
.SYNOPSIS
Exp-only live check of the gated offline input wiring: Left Ctrl hold and mic press, then the new log entries.

.DESCRIPTION
Brings the Exp window forward, clicks the chat input, holds Left Ctrl for 1.5 s, optionally presses and releases the
mic button, and prints the new "Offline input" entries from the Exp activity log (XML written with devenv /Log).
Expected lifecycle per gesture: SolitaryDown/RequestCapture, CaptureReady, SolitaryRelease, CaptureStopped, ResultAccepted.
The chat draft is never typed into; do not speak. Uses the red-dot cursor while it sends input and hands focus back to -HostHwnd.
Exp must already run with the gate set for that process, with the external InputController started for its PID.

.PARAMETER ExpHwnd   Exp main window handle (decimal int64).
.PARAMETER HostHwnd  Window to return focus to afterwards (decimal int64).
.PARAMETER Log       Path of the Exp /Log file.
.PARAMETER InputX    Screen X of the chat input (also InputY). .PARAMETER MicX  Screen X of the mic button (also MicY).
.PARAMETER SkipMic   Only run the Left Ctrl hold.
.PARAMETER SettleMs  Wait after clicking the input before the hold (default 500; use 4000 right after window activation).

.NOTES
Sends mouse and keyboard input and moves focus; reads the log only. Never commits or changes files.
#>
param([Parameter(Mandatory)][int64]$ExpHwnd, [Parameter(Mandatory)][int64]$HostHwnd, [Parameter(Mandatory)][string]$Log,
      [int]$InputX, [int]$InputY, [int]$MicX, [int]$MicY, [switch]$SkipMic, [int]$SettleMs = 500)
$ErrorActionPreference = 'Stop'
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class WiringInput {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
}
'@
[void][WiringInput]::SetProcessDPIAware()
. "$env:USERPROFILE\.copilot\skills\ui-interaction\scripts\AgentCursor.ps1"
function Get-Entries { $t = Get-Content $Log -Raw
  [regex]::Matches($t, '<entry>.*?</entry>', 'Singleline') | ? { $_.Value -match 'Offline input' } | % {
    [regex]::Match($_.Value, '<time>(.*?)</time>').Groups[1].Value + ' ' + [regex]::Match($_.Value, '<description>(.*?)</description>', 'Singleline').Groups[1].Value } }
function Click($x, $y, $holdMs = 120) {
  [WiringInput]::SetCursorPos($x, $y); Start-Sleep -Milliseconds 150
  [WiringInput]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds $holdMs
  [WiringInput]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
$before = @(Get-Entries).Count
Enable-AgentCursor
try {
  Set-AgentForegroundWindow ([IntPtr]$ExpHwnd) | Out-Null; Start-Sleep -Milliseconds 600
  Click $InputX $InputY
  Start-Sleep -Milliseconds $SettleMs
  'STEP ctrl: hold Left Ctrl 1.5 s'
  [WiringInput]::keybd_event(0xA2, 0x1D, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 1500
  [WiringInput]::keybd_event(0xA2, 0x1D, 2, [UIntPtr]::Zero)
  Start-Sleep -Seconds 3
  $mid = @(Get-Entries)
  'ctrl new entries:'; $mid | select -Skip $before
  if (-not $SkipMic) {
    'STEP mic: press and release'
    Click $MicX $MicY 400
    Start-Sleep -Seconds 4
    $after = @(Get-Entries)
    'mic new entries:'; $after | select -Skip $mid.Count
  }
}
finally {
  Restore-AgentCursor
  try { Set-AgentForegroundWindow ([IntPtr]$HostHwnd) | Out-Null } catch { 'focus handback failed: ' + $_.Exception.Message }
}
