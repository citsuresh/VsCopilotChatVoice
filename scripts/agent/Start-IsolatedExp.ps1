# Purpose: launch and monitor one explicitly approved native-reader Exp run.
# Parameters: IdeDirectory, RunDirectory, SettingsRoot, PreferencePath,
# SharedReceiptPath (CSV Path/Hash), ExpectedSharedCount, StartupTimeoutSeconds, SilentSpeech,
# optional SolutionPath and PublicReplyProbe (content-free public API diagnostic).
# Modifies: creates a new run directory/log, starts Exp with private preferences,
# and monitors its exit. No installation, main VS, input, microphone or Send.
# The observed startup HWND is advisory; rediscover it before UI interaction.
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$IdeDirectory,
    [Parameter(Mandatory = $true)][string]$RunDirectory,
    [Parameter(Mandatory = $true)][string]$SettingsRoot,
    [Parameter(Mandatory = $true)][string]$PreferencePath,
    [Parameter(Mandatory = $true)][string]$SharedReceiptPath,
    [ValidateRange(1, 256)][int]$ExpectedSharedCount = 7,
    [ValidateRange(1, 600)][int]$StartupTimeoutSeconds = 60,
    [switch]$SilentSpeech,
    [string]$SolutionPath,
    [switch]$PublicReplyProbe
)

$ErrorActionPreference = 'Stop'
if ($SolutionPath -and ($SolutionPath -notmatch '^[A-Za-z]:\\' -or
    $SolutionPath -match '["\r\n]' -or !(Test-Path -LiteralPath $SolutionPath -PathType Leaf))) {
    throw 'SolutionPath must be an existing absolute local solution path without quotes or newlines.'
}
foreach ($path in @($IdeDirectory, $RunDirectory, $SettingsRoot, $PreferencePath, $SharedReceiptPath)) {
    if ($path -notmatch '^[A-Za-z]:\\') {
        throw 'Use explicit absolute local paths for the isolated run.'
    }
}
$ide = Join-Path $IdeDirectory 'devenv.exe'
if (!(Test-Path -LiteralPath $ide -PathType Leaf) -or
    !(Test-Path -LiteralPath $SettingsRoot -PathType Container)) {
    throw 'The selected IDE and private settings directory must exist.'
}
if (Test-Path -LiteralPath $RunDirectory) { throw 'RunDirectory must be new; retained runs are never overwritten.' }
foreach ($process in Get-CimInstance Win32_Process -Filter "Name='devenv.exe'") {
    if (!$process.ExecutablePath -or !$process.CommandLine) {
        throw 'Cannot verify existing Visual Studio process identity.'
    }
    if ($process.ExecutablePath -ieq $ide -and
        $process.CommandLine -match '(?i)(?:^|\s)"?/RootSuffix"?(?::|\s+)"?Exp"?(?:\s|$)') {
        throw 'The selected IDE already has a running Exp; no process was closed.'
    }
}
$baseline = @(Import-Csv -LiteralPath $SharedReceiptPath)
if ($baseline.Count -ne $ExpectedSharedCount) { throw 'Protected preference receipt count does not match.' }
foreach ($row in $baseline) {
    if ($row.Path -notmatch '^[A-Za-z]:\\' -or $row.Hash -notmatch '^[0-9A-Fa-f]{64}$') {
        throw 'Protected receipts require existing files and valid SHA-256 Path/Hash entries.'
    }
}
function Confirm-SharedPreferences {
    foreach ($row in $baseline) {
        if (!(Test-Path -LiteralPath $row.Path -PathType Leaf) -or
            (Get-FileHash -LiteralPath $row.Path -Algorithm SHA256).Hash -ne $row.Hash) {
            throw 'A protected shared preference hash changed or became unavailable.'
        }
    }
}
Confirm-SharedPreferences
New-Item -ItemType Directory -Path $RunDirectory | Out-Null
Get-ChildItem Env: | Where-Object { $_.Name.StartsWith('VSCOPILOTCHATVOICE_') } |
    ForEach-Object { Remove-Item -LiteralPath ('Env:' + $_.Name) }
$env:VSCOPILOTCHATVOICE_READER_PREVIEW = '1'
$env:VSCOPILOTCHATVOICE_EXPLICIT_REPLIES = '1'
$env:VSCOPILOTCHATVOICE_SETTINGS_ROOT = $SettingsRoot
$env:VSCOPILOTCHATVOICE_READER_PREFERENCE_PATH = $PreferencePath
if ($SilentSpeech) { $env:VSCOPILOTCHATVOICE_SPEECH_SILENT = '1' }
if ($PublicReplyProbe) { $env:VSCOPILOTCHATVOICE_PUBLIC_REPLY_PROBE = '1' }
$log = Join-Path $RunDirectory 'runtime.xml'
$arguments = @('/RootSuffix', 'Exp', '/Log', ('"' + $log + '"'))
if ($SolutionPath) { $arguments += ('"' + $SolutionPath + '"') }
$owned = Start-Process -FilePath $ide -ArgumentList $arguments -PassThru
try {
    $deadline = [DateTime]::UtcNow.AddSeconds($StartupTimeoutSeconds)
    do {
        Start-Sleep -Milliseconds 500
        $owned.Refresh()
        if ($owned.HasExited) { throw 'Owned Exp exited before becoming responsive.' }
        if ([DateTime]::UtcNow -gt $deadline) {
            throw "Owned Exp startup timed out; PID=$($owned.Id). No process was killed."
        }
    } while ($owned.MainWindowHandle -eq [IntPtr]::Zero -or !$owned.Responding)
    Confirm-SharedPreferences
    [pscustomobject]@{
        ProcessId = $owned.Id
        Hwnd = ('0x{0:X}' -f $owned.MainWindowHandle.ToInt64())
        HwndIsAdvisory = $true
        Responsive = $true
        PrivateSettings = $true
        SilentSpeech = [bool]$SilentSpeech
        CaptureInput = $false
        ProtectedPreferences = $baseline.Count
    } | ConvertTo-Json -Compress
    $owned.WaitForExit()
    $exitCode = $owned.ExitCode
    Confirm-SharedPreferences
    Write-Output ("Owned Exp exit=$exitCode; $($baseline.Count) shared preference hashes unchanged.")
    if ($exitCode -ne 0) { throw 'Owned Exp exited nonzero.' }
}
finally { $owned.Dispose() }