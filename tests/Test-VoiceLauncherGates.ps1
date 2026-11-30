<#
Purpose: Execute only the launchers' parsed gate assignments across every microphone/controller/insertion mode.
Modifies: Process-local test environment only, restored afterwards. Never executes a launcher or starts a process.
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$names = @('VSCOPILOTCHATVOICE_INPUT_CAPTURE', 'VSCOPILOTCHATVOICE_INPUT_INSERT', 'VSCOPILOTCHATVOICE_NO_CONTROLLER')
$original = @{}
foreach ($name in $names) { $original[$name] = [Environment]::GetEnvironmentVariable($name) }
$assertions = 0
try {
    foreach ($file in @('Start-ExpVoiceSession.ps1', 'Start-MainVoiceSession.ps1')) {
        $path = Join-Path (Split-Path -Parent $PSScriptRoot) ('scripts\agent\' + $file)
        $tokens = $null; $errors = $null
        $ast = [Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors)
        if ($errors.Count) { throw "Launcher parsing failed: $errors" }
        $end = $ast.EndBlock.Statements | Where-Object { $_ -is [Management.Automation.Language.AssignmentStatementAst] -and $_.Left.Extent.Text -eq '$runDir' } | Select-Object -First 1
        if (!$end) { throw "Missing launch boundary in $file" }
        $gates = @($ast.EndBlock.Statements | Where-Object {
            $_.Extent.StartOffset -lt $end.Extent.StartOffset -and
            ($_.Extent.Text -match '^\$env:VSCOPILOTCHATVOICE_INPUT_CAPTURE\s*=' -or
             $_.Extent.Text -match '^if \(\$NoInsert\)' -or
             $_.Extent.Text -match '^if \(\$EnableMic -and -not \$PackageController\)')
        })
        if ($gates.Count -ne 3) { throw "Expected exactly three gate statements in $file" }
        $code = [scriptblock]::Create(($gates | ForEach-Object { $_.Extent.Text }) -join "`n")
        foreach ($EnableMic in @($false, $true)) {
            foreach ($PackageController in @($false, $true)) {
                foreach ($NoInsert in @($false, $true)) {
                    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $null) }
                    . $code
                    $expected = if ($EnableMic -or $PackageController) { '1' } else { '0' }
                    $assertions++
                    if ($env:VSCOPILOTCHATVOICE_INPUT_CAPTURE -ne $expected) { throw "$file capture mode mismatch" }
                    $assertions++
                    if (($env:VSCOPILOTCHATVOICE_INPUT_INSERT -eq '0') -ne $NoInsert) { throw "$file insertion suppression mismatch" }
                    $assertions++
                    if (($env:VSCOPILOTCHATVOICE_NO_CONTROLLER -eq '1') -ne ($EnableMic -and !$PackageController)) { throw "$file controller ownership mismatch" }
                }
            }
        }
    }
    Write-Output "PASS: $assertions launcher gate assertions; no launcher or process started."
}
finally {
    foreach ($name in $names) { [Environment]::SetEnvironmentVariable($name, $original[$name]) }
}
