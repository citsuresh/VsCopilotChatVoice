<#
Purpose: Run the existing offline executable probes serially and report assertion counts.
Parameters: BinaryDirectory (isolated build output), Routes (optional subset), ReportPath (optional new JSON file).
Modifies: Probes create/clean isolated test files and processes; optional report file. No source edits or live routes.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BinaryDirectory,
    [string[]]$Routes,
    [string]$ReportPath
)

$ErrorActionPreference = 'Stop'
$directory = (Resolve-Path -LiteralPath $BinaryDirectory).Path
$tests = Join-Path $directory 'VsCopilotChatVoice.Reader.Tests.exe'
$reader = Join-Path $directory 'VsCopilotChatVoice.Reader.exe'
$dll = Join-Path $directory 'VsCopilotChatVoice.VisualStudio.dll'
$controller = Join-Path $directory 'VsCopilotChatVoice.InputController.exe'
$specs = [ordered]@{
    '--explicit-reply-probe' = 'plain'
    '--error-boundaries-probe' = 'dll'
    '--external-failure-cleanup-probe' = 'plain'
    '--offline-sweep-probe' = 'sweep'
    '--vsix-payload-probe' = 'package'
    '--reader-reopen-probe' = 'plain'
    '--reader-reopen-cleanup-probe' = 'plain'
    '--reader-reply-binding-probe' = 'plain'
    '--native-reply-subscription-probe' = 'plain'
    '--input-insertion-coordinator-probe' = 'plain'
    '--speaker-persistence-probe' = 'dll'
    '--reply-delivery-probe' = 'dll'
    '--playback-driver-probe' = 'dll'
    '--recovery-clipboard-probe' = 'plain'
    '--reply-queue-probe' = 'dll'
    '--automatic-playback-probe' = 'dll'
    '--speaker-state-probe' = 'dll'
    '--chat-monitor-probe' = 'plain'
    '--reply-blocks-probe' = 'plain'
    '--reply-stream-probe' = 'plain'
    '--transcription-setup-probe' = 'plain'
    '--engine-check-probe' = 'plain'
    '--foreground-access-probe' = 'plain'
    '--controller-lifecycle-probe' = 'plain'
    '--controller-supervisor-probe' = 'dll'
    '--input-pill-probe' = 'dll'
    '--pill-appearance-sync-probe' = 'dll'
    '--input-pill-isolation-probe' = 'plain'
    '--input-read-aloud-probe' = 'dll'
    '--input-capture-wiring-probe' = 'dll'
    '--input-backend-probe' = 'controller'
    '--input-wiring-probe' = 'both'
    '--input-foundation-probe' = 'plain'
    '--input-capture-probe' = 'plain'
    '--input-commit-probe' = 'plain'
    '--input-target-probe' = 'plain'
    '--input-recovery-probe' = 'plain'
    '--input-helper-probe' = 'plain'
    '--input-clipboard-probe' = 'plain'
    '--input-surface-probe' = 'plain'
    '--input-insertion-adapter-probe' = 'plain'
    '--input-uia-provider-probe' = 'plain'
    '--input-uia-paste-probe' = 'plain'
    '--voice-runner-probe' = 'plain'
    '--capture-probe' = 'plain'
    '--transcription-probe' = 'plain'
    '--settings-probe' = 'dll'
    '--gesture-probe' = 'dll'
    '--toolbar' = 'dll'
    '--native-reader-probe' = 'dll'
    '--native-reader-accessibility-probe' = 'dll'
    '--reader-playback-probe' = 'dll'
    '--speech-worker-probe' = 'plain'
    '--pill-probe' = 'plain'
    '--pill-window-probe' = 'plain'
    '--recovery-form-a11y-probe' = 'controller'
    '--pill-host-probe' = 'plain'
    '--pill-host-protocol-probe' = 'plain'
    '--pill-anchor-probe' = 'plain'
    '--pill-measure-probe' = 'plain'
    '--pill-style-probe' = 'plain'
    '--speech-options-probe' = 'dll'
    '--reply-history-probe' = 'dll'
    '--speech-capabilities-probe' = 'dll'
    '--bridge-probe' = 'dll'
    '--contracts-probe' = 'dll'
    '--reader-model-probe' = 'dll'
    'reader-self-test' = 'reader'
    'reader-integration' = 'integration'
}
if (!$Routes -or $Routes.Count -eq 0) { $Routes = @($specs.Keys) }
$selected = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::Ordinal)
foreach ($route in $Routes) {
    if (!$specs.Contains($route) -or !$selected.Add($route)) { throw "Unknown or repeated offline route: $route" }
}
if ($ReportPath) {
    if (![IO.Path]::IsPathRooted($ReportPath)) { throw 'ReportPath must be absolute.' }
    if (Test-Path -LiteralPath $ReportPath) { throw 'ReportPath must name a new file.' }
}
$previous = @{}
foreach ($name in @('DOTNET_ROOT', 'VSCOPILOTCHATVOICE_CAPTURE_HW', 'VSCOPILOTCHATVOICE_PILL_WINDOW', 'VSCOPILOTCHATVOICE_SPEECH_SILENT')) {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    [Environment]::SetEnvironmentVariable($name, $null, 'Process')
}
[Environment]::SetEnvironmentVariable('VSCOPILOTCHATVOICE_SPEECH_SILENT', '1', 'Process')
$results = New-Object 'System.Collections.Generic.List[object]'
try {
    foreach ($route in $Routes) {
        $executable = $tests
        $arguments = @($route)
        switch ($specs[$route]) {
            'sweep' {
                $executable = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
                $arguments = @('-NoProfile', '-NonInteractive', '-File',
                    (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'tests\Test-OfflineRegressionSweep.ps1'),
                    '-BinaryDirectory', $directory)
            }
            'package' {
                $executable = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
                $arguments = @('-NoProfile', '-NonInteractive', '-File',
                    (Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'tests\Test-VsixPayloadGuard.ps1'),
                    '-BinaryDirectory', $directory)
            }
            'dll' { $arguments += $dll }
            'controller' { $arguments += $controller }
            'both' { $arguments += @($dll, $controller) }
            'reader' { $executable = $reader; $arguments = @('--self-test') }
            'integration' { $arguments = @() }
        }
        foreach ($path in @($executable) + @($arguments | Where-Object { $_ -eq $dll -or $_ -eq $controller })) {
            if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required isolated binary is missing: $path" }
        }
        Write-Host "Running $route"
        $previousActionPreference = $ErrorActionPreference
        try {
            $ErrorActionPreference = 'Continue'
            $output = @(& $executable @arguments 2>&1)
            $exitCode = $LASTEXITCODE
        }
        finally { $ErrorActionPreference = $previousActionPreference }
        $lines = @($output | ForEach-Object { $_.ToString() })
        $lines | ForEach-Object { Write-Host $_ }
        if ($exitCode -ne 0) { throw "Offline route failed ($exitCode): $route" }
        $pass = @($lines | Where-Object { $_ -match '^PASS:' -and $_ -match '\bassertions\b' })
        if ($pass.Count -ne 1) { throw "Missing or ambiguous assertion summary: $route" }
        $match = [regex]::Match($pass[0], '\b(?<count>[0-9][0-9,]*)\s+(?:[A-Za-z/-]+\s+)*assertions\b')
        if (!$match.Success) { throw "Unrecognized assertion count: $route" }
        $count = [int]::Parse($match.Groups['count'].Value.Replace(',', ''), [Globalization.CultureInfo]::InvariantCulture)
        $results.Add([pscustomobject]@{ Route = $route; Assertions = $count })
    }
    if ($ReportPath) { $results.ToArray() | ConvertTo-Json | Set-Content -LiteralPath $ReportPath -Encoding UTF8 }
    $results.ToArray()
    Write-Host ("PASS: {0} serial routes, {1} assertions." -f $results.Count, ($results | Measure-Object Assertions -Sum).Sum)
}
finally {
    foreach ($name in $previous.Keys) { [Environment]::SetEnvironmentVariable($name, $previous[$name], 'Process') }
}