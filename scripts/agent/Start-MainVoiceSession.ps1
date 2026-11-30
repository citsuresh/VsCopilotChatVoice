<#
Purpose: Start the MAIN Visual Studio (no RootSuffix) with the Debug build's opt-in gates for the native Reader, explicit-reply delivery, metadata
bridge and in-chat microphone, then start the external capture controller (record + whisper transcription + guarded draft insertion; sends only when
the user's Send after inserting setting is on, default off). The Exp counterpart is Start-ExpVoiceSession.ps1.
Parameters: BuildDirectory (OutDir holding InputController.exe and PillHost.exe), SolutionPath, IdeDirectory, EnableMic, NoInsert, StartupSeconds,
optional paired SettingsRoot/PreferencePath (otherwise the per-user default settings location is used, as for any normal install).
Modifies: Starts the main Visual Studio, the external controller, and sets launch-only environment variables (including
VSCOPILOTCHATVOICE_MAIN_VS=1, the Debug build's main-instance opt-in) for those children only. It cannot reach an already running Visual Studio (a
process keeps the environment it started with), so it refuses while a main instance runs and never closes one. No installation, no Send.
Microphone: OFF unless -EnableMic or -PackageController is passed. Even then nothing records at launch: the controller opens the microphone only while the Mic button
or the recording key is actively recording.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BuildDirectory,
    [Parameter(Mandatory = $true)][string]$SolutionPath,
    [string]$IdeDirectory = 'C:\Program Files\Microsoft Visual Studio\18\Insiders\Common7\IDE',
    [switch]$EnableMic,
    # The extension starts and stops the controller itself (from its own Controller folder, while the chat toolbar is shown); this script then starts none.
    [switch]$PackageController,
    [switch]$NoInsert,
    [ValidateRange(10, 300)][int]$StartupSeconds = 120,
    [string]$SettingsRoot,
    [string]$PreferencePath
)

$ErrorActionPreference = 'Stop'
if ([bool]$SettingsRoot -ne [bool]$PreferencePath) { throw 'Supply both SettingsRoot and PreferencePath, or neither.' }
if ($SettingsRoot) {
    foreach ($path in @($SettingsRoot, $PreferencePath)) {
        if ($path -notmatch '^[A-Za-z]:\\' -or $path -match '["\r\n]') { throw 'Settings paths must be explicit absolute local paths without quotes or newlines.' }
    }
    if (-not (Test-Path -LiteralPath $SettingsRoot -PathType Container) -or -not (Test-Path -LiteralPath (Split-Path -Parent $PreferencePath) -PathType Container)) {
        throw 'The settings and preference-parent directories must already exist.'
    }
}
$build = (Resolve-Path -LiteralPath $BuildDirectory).Path
$ide = Join-Path $IdeDirectory 'devenv.exe'
$controller = Join-Path $build 'VsCopilotChatVoice.InputController.exe'
$pill = Join-Path $build 'VsCopilotChatVoice.PillHost.exe'
$required = @($ide, $SolutionPath)
if ($EnableMic) { $required += @($controller, $pill) }
foreach ($p in $required) { if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { throw "Required file is missing: $p" } }
foreach ($process in Get-CimInstance Win32_Process -Filter "Name='devenv.exe'") {
    if ($process.ExecutablePath -ieq $ide -and $process.CommandLine -notmatch '(?i)/RootSuffix"?\s+"?Exp"?(\s|$)') {
        throw "The main Visual Studio (PID $($process.ProcessId)) is already running. Its environment cannot be changed, so save and close it yourself, then run this again. Nothing was closed."
    }
}

# Launch-only gates. Cleared first so nothing stale from this shell leaks in.
Get-ChildItem Env: | Where-Object { $_.Name.StartsWith('VSCOPILOTCHATVOICE_') } | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
Remove-Item Env:DOTNET_ROOT -ErrorAction SilentlyContinue
$env:VSCOPILOTCHATVOICE_MAIN_VS = '1'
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
$runDir = Join-Path $env:TEMP ('vcv-main-session-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $runDir | Out-Null
Write-Output "Diagnostics folder: $runDir (activity log, controller output)"
$vs = Start-Process -FilePath $ide -ArgumentList @('/Log', ('"' + (Join-Path $runDir 'vs-activity.xml') + '"'), ('"' + $SolutionPath + '"')) -PassThru
$deadline = (Get-Date).AddSeconds($StartupSeconds)
do { Start-Sleep -Milliseconds 500; $vs.Refresh() } until (($vs.MainWindowHandle -ne 0 -and $vs.Responding) -or $vs.HasExited -or (Get-Date) -gt $deadline)
if ($vs.HasExited -or $vs.MainWindowHandle -eq 0) { throw 'Visual Studio did not show a responsive main window in time.' }
Get-ChildItem Env: | Where-Object { $_.Name.StartsWith('VSCOPILOTCHATVOICE_') } | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
Write-Output "Main Visual Studio started: PID $($vs.Id), window '$($vs.MainWindowTitle)'"

$result = [ordered]@{ RunDirectory = $runDir; VsPid = $vs.Id; ControllerPid = $null }
if ($EnableMic -and -not $PackageController) {
    $env:VSCOPILOTCHATVOICE_MAIN_VS = '1'
    $env:VSCOPILOTCHATVOICE_CAPTURE_HW = '1'
    $env:VSCOPILOTCHATVOICE_INPUT_CAPTURE = '1'
    $env:VSCOPILOTCHATVOICE_METADATA_POC = '1'
    if ($SettingsRoot) {
        $env:VSCOPILOTCHATVOICE_SETTINGS_ROOT = $SettingsRoot
        $env:VSCOPILOTCHATVOICE_READER_PREFERENCE_PATH = $PreferencePath
    }
    if (-not $NoInsert) { $env:VSCOPILOTCHATVOICE_INPUT_INSERT = '1' }
    $argList = @('--capture', '--owner-pid', $vs.Id, '--use-settings', '--pill-host', ('"' + $pill + '"'))
    $ctl = Start-Process -FilePath $controller -ArgumentList $argList -PassThru -WindowStyle Hidden -RedirectStandardOutput (Join-Path $runDir 'controller.out.log') -RedirectStandardError (Join-Path $runDir 'controller.err.log')
    Get-ChildItem Env: | Where-Object { $_.Name.StartsWith('VSCOPILOTCHATVOICE_') } | ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
    Start-Sleep -Seconds 3
    if ($ctl.HasExited) { throw "The capture controller exited immediately (code $($ctl.ExitCode)); owner or settings check failed." }
    $result.ControllerPid = $ctl.Id
    Write-Output "Capture controller started: PID $($ctl.Id) (insertion $(if ($NoInsert) { 'off' } else { 'on; sends only if the Send after inserting setting is on (default off)' }))"
}
[pscustomobject]$result
