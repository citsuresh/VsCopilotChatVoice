<#
Purpose: Start ONE Exp Visual Studio with the Debug/Exp opt-in gates for the native Reader, explicit-reply delivery,
metadata bridge and in-chat microphone, then start the external capture controller (record + whisper transcription
+ guarded draft insertion; sends only when the user's Send after inserting setting is on, default off) and optionally the UIA reply watcher for automatic reading.
Parameters: BuildDirectory (isolated OutDir holding InputController.exe, PillHost.exe and the watcher inputs),
SolutionPath, EngineExe/ModelPath (optional pair pinning an engine and model for a test run; by default the controller uses
the pair chosen in Settings and dictation is off until both are chosen; nothing is copied or downloaded), AutoRead, EnableMic, NoInsert,
ExpStartupSeconds, optional paired SettingsRoot/PreferencePath for isolated voice preferences.
Modifies: Starts Exp (existing preferences unless private paths are supplied), the external controller and optionally the watcher,
and sets launch-only environment variables for those children. No installation, no main-instance VS, no Send.
Microphone: OFF unless -EnableMic or -PackageController is passed. Even then nothing records at
launch: the controller opens the default microphone ONLY while the in-chat Mic button/hold key is actively
recording (VSCOPILOTCHATVOICE_CAPTURE_HW=1 is set for that child only). Auto-read completion is heuristic UIA.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BuildDirectory,
    [Parameter(Mandatory = $true)][string]$SolutionPath,
    [string]$IdeDirectory = 'C:\Program Files\Microsoft Visual Studio\18\Insiders\Common7\IDE',
    # By default the controller reads the engine and model chosen in Settings (--use-settings); dictation stays off until both are
    # chosen. Pass -EngineExe and -ModelPath together to pin a specific pair for a test run instead.
    [string]$EngineExe,
    [string]$ModelPath,
    [string]$EngineArguments = '-bs 8 -bo 8 -mc 0',
    [switch]$AutoRead,
    [switch]$EnableMic,
    # The extension starts and stops the controller itself (from its own Controller folder, while the chat toolbar is shown); this script then starts none.
    [switch]$PackageController,
    [switch]$NoInsert,
    [ValidateRange(10, 300)][int]$ExpStartupSeconds = 90,
    [string]$SettingsRoot,
    [string]$PreferencePath
)

$ErrorActionPreference = 'Stop'
if ([bool]$SettingsRoot -ne [bool]$PreferencePath) { throw 'Supply both SettingsRoot and PreferencePath, or neither.' }
if ($SettingsRoot) {
    foreach ($path in @($SettingsRoot, $PreferencePath)) {
        if ($path -notmatch '^[A-Za-z]:\\' -or $path -match '["\r\n]') {
            throw 'Private preference paths must be explicit absolute local paths without quotes or newlines.'
        }
    }
    if (-not (Test-Path -LiteralPath $SettingsRoot -PathType Container) -or
        -not (Test-Path -LiteralPath (Split-Path -Parent $PreferencePath) -PathType Container)) {
        throw 'Private settings and preference-parent directories must already exist.'
    }
}
$build = (Resolve-Path -LiteralPath $BuildDirectory).Path
$ide = Join-Path $IdeDirectory 'devenv.exe'
$controller = Join-Path $build 'VsCopilotChatVoice.InputController.exe'
$pill = Join-Path $build 'VsCopilotChatVoice.PillHost.exe'
if ([bool]$EngineExe -ne [bool]$ModelPath) { throw 'Supply both EngineExe and ModelPath, or neither (neither = use the engine and model chosen in Settings).' }
$required = @($ide, $SolutionPath)
if ($EnableMic) { $required += @($controller, $pill) }
if ($EnableMic -and $EngineExe) { $required += @($EngineExe, $ModelPath) }
foreach ($p in $required) { if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { throw "Required file is missing: $p" } }
foreach ($process in Get-CimInstance Win32_Process -Filter "Name='devenv.exe'") {
    if ($process.ExecutablePath -ieq $ide -and $process.CommandLine -match '(?i)/RootSuffix"?\s+"?Exp"?(\s|$)') {
        throw "An Exp instance (PID $($process.ProcessId)) is already running; close it gracefully first. No process was closed."
    }
}

# Launch-only gates for Exp. Cleared first so nothing stale from this shell leaks in.
Get-ChildItem Env: | Where-Object { $_.Name.StartsWith('VSCOPILOTCHATVOICE_') } | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
Remove-Item Env:DOTNET_ROOT -ErrorAction SilentlyContinue
$env:VSCOPILOTCHATVOICE_READER_PREVIEW = '1'
$env:VSCOPILOTCHATVOICE_EXPLICIT_REPLIES = '1'
# This script starts the controller itself (-EnableMic): the extension must not also start one for this Visual Studio.
if ($EnableMic -and -not $PackageController) { $env:VSCOPILOTCHATVOICE_NO_CONTROLLER = '1' }
$env:VSCOPILOTCHATVOICE_INPUT_CAPTURE = if ($EnableMic -or $PackageController) { '1' } else { '0' }
if ($NoInsert) { $env:VSCOPILOTCHATVOICE_INPUT_INSERT = '0' }
$env:VSCOPILOTCHATVOICE_METADATA_POC = '1'
if ($SettingsRoot) {
    $env:VSCOPILOTCHATVOICE_SETTINGS_ROOT = $SettingsRoot
    $env:VSCOPILOTCHATVOICE_READER_PREFERENCE_PATH = $PreferencePath
}
$runDir = Join-Path $env:TEMP ('vcv-session-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $runDir | Out-Null
Write-Output "Diagnostics folder: $runDir (Exp activity log, controller output)"
$exp = Start-Process -FilePath $ide -ArgumentList @('/RootSuffix', 'Exp', '/Log', ('"' + (Join-Path $runDir 'exp-activity.xml') + '"'), ('"' + $SolutionPath + '"')) -PassThru
$deadline = (Get-Date).AddSeconds($ExpStartupSeconds)
do { Start-Sleep -Milliseconds 500; $exp.Refresh() } until (($exp.MainWindowHandle -ne 0 -and $exp.Responding) -or $exp.HasExited -or (Get-Date) -gt $deadline)
if ($exp.HasExited -or $exp.MainWindowHandle -eq 0) { throw 'Exp did not show a responsive main window in time.' }
Get-ChildItem Env: | Where-Object { $_.Name.StartsWith('VSCOPILOTCHATVOICE_') } | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
Write-Output "Exp started: PID $($exp.Id), window '$($exp.MainWindowTitle)'"

$result = [ordered]@{ RunDirectory = $runDir; ExpPid = $exp.Id; ControllerPid = $null; WatcherPid = $null }
if ($EnableMic -and -not $PackageController) {
    $env:VSCOPILOTCHATVOICE_CAPTURE_HW = '1'
    $env:VSCOPILOTCHATVOICE_INPUT_CAPTURE = '1'
    $env:VSCOPILOTCHATVOICE_METADATA_POC = '1'
    if ($SettingsRoot) {
        $env:VSCOPILOTCHATVOICE_SETTINGS_ROOT = $SettingsRoot
        $env:VSCOPILOTCHATVOICE_READER_PREFERENCE_PATH = $PreferencePath
    }
    if (-not $NoInsert) { $env:VSCOPILOTCHATVOICE_INPUT_INSERT = '1' }
    $argList = @('--capture', '--owner-pid', $exp.Id)
    if ($EngineExe) { $argList += @('--engine', ('"' + $EngineExe + '"'), '--model', ('"' + $ModelPath + '"'), '--leading-args', ('"' + $EngineArguments + '"')) } else { $argList += '--use-settings' }
    $argList += @('--pill-host', ('"' + $pill + '"'))
    $ctl = Start-Process -FilePath $controller -ArgumentList $argList -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $runDir 'controller.out.log') -RedirectStandardError (Join-Path $runDir 'controller.err.log')
    Get-ChildItem Env: | Where-Object { $_.Name.StartsWith('VSCOPILOTCHATVOICE_') } | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
    Start-Sleep -Seconds 3
    if ($ctl.HasExited) { throw "The capture controller exited immediately (code $($ctl.ExitCode)); engine/model/owner check failed." }
    $result.ControllerPid = $ctl.Id
    Write-Output "Capture controller started: PID $($ctl.Id) (insertion $(if ($NoInsert) { 'off' } else { 'on; sends only if the Send after inserting setting is on (default off)' }))"
}
if ($AutoRead) {
    $watcher = Join-Path $PSScriptRoot 'Watch-ChatRepliesAuto.ps1'
    $w = Start-Process -FilePath 'powershell.exe' -PassThru -WindowStyle Minimized -ArgumentList @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $watcher + '"'), '-ExpPid', $exp.Id, '-BuildDirectory', ('"' + $build + '"'))
    $result.WatcherPid = $w.Id
    Write-Output "Auto-read watcher started: PID $($w.Id) (heuristic UIA-observed replies; log in %TEMP%cv-auto-read.log)"
}
[pscustomobject]$result
