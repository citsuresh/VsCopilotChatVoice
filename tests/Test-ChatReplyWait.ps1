<#
Purpose: Verify reply-wait settling and fractional polling against a synthetic observer.
Parameters: HelperPath (optional path to Wait-ChatReplyUia.ps1).
Modifies: Creates and removes one owned temporary fixture directory only; no live UI, chat, speech or preferences.
#>
[CmdletBinding()]
param([string]$HelperPath)

$ErrorActionPreference = 'Stop'
if (-not $HelperPath) { $HelperPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'scripts\agent\Wait-ChatReplyUia.ps1' }
$HelperPath = (Resolve-Path -LiteralPath $HelperPath).Path
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('vcv-wait-test-' + [guid]::NewGuid().ToString('N'))
$assertions = 0
function Check([bool]$Value, [string]$Message) {
    $script:assertions++
    if (-not $Value) { throw $Message }
}
function Observation([string]$Hash, [bool]$Complete = $true, [bool]$Busy = $false) {
    @{ Status = 'Observed'; ChatBusy = $Busy; LastReply = @{ Complete = $Complete; Sha256 = $Hash; LaterTurns = 0 } }
}
function Wait-Fixture([object[]]$Observations, [string]$After = '', [int]$SettlePolls = 2) {
    $Observations | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $fixture 'observations.json') -Encoding UTF8
    '0' | Set-Content -LiteralPath (Join-Path $fixture 'count.txt') -Encoding ASCII
    & $HelperPath -Hwnd '0x1' -AfterSha256 $After -TimeoutSeconds 5 -PollSeconds 0.25 -SettlePolls $SettlePolls -ObserverPath $observer | ConvertFrom-Json
}
New-Item -ItemType Directory -Path $fixture | Out-Null
try {
    $observer = Join-Path $fixture 'observer.ps1'
    @'
param([string]$Hwnd, [switch]$IncludeText, [switch]$AllowMainInstance)
$ErrorActionPreference = 'Stop'
$countPath = Join-Path $PSScriptRoot 'count.txt'
$count = [int](Get-Content -LiteralPath $countPath -Raw)
$observations = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'observations.json') -Raw | ConvertFrom-Json
($count + 1).ToString() | Set-Content -LiteralPath $countPath -Encoding ASCII
$observations[[Math]::Min($count, $observations.Count - 1)] | ConvertTo-Json -Depth 5 -Compress
'@ | Set-Content -LiteralPath $observer -Encoding UTF8
    $a = 'a' * 64
    $b = 'b' * 64
    $result = Wait-Fixture @((Observation $a), (Observation $a))
    Check ($result.Status -eq 'Completed' -and $result.Polls -eq 2) 'Fractional polling bypassed the two-snapshot guard.'
    Check ($result.Observation.LastReply.Sha256 -eq $a) 'Settling returned a different reply identity.'
    Check ($null -ne $result.Observation.FirstCompleteMilliseconds -and $result.Observation.FirstCompleteMilliseconds -ge 0) 'Millisecond settling diagnostics are missing.'
    Check ($null -ne $result.Observation.FirstCompleteSeconds) 'Existing seconds diagnostics were removed.'

    $result = Wait-Fixture @((Observation $a), (Observation $b), (Observation $b))
    Check ($result.Status -eq 'Completed' -and $result.Polls -eq 3 -and $result.Observation.LastReply.Sha256 -eq $b) 'A changed candidate did not restart settling.'
    $result = Wait-Fixture @((Observation $a), (Observation $a $false $true), (Observation $a), (Observation $a))
    Check ($result.Status -eq 'Completed' -and $result.Polls -eq 4) 'An incomplete observation retained the previous stable candidate.'
    $result = Wait-Fixture @((Observation $a), (Observation $a $false $true), (Observation $a), (Observation $a)) -After $a
    Check ($result.Status -eq 'Completed' -and $result.Polls -eq 4) 'The old completed reply bypassed the observed-activity guard.'
    $result = Wait-Fixture @((Observation $a), (Observation $a), (Observation $a)) -SettlePolls 3
    Check ($result.Status -eq 'Completed' -and $result.Polls -eq 3) 'A configured third matching observation was skipped.'

    $result = & $HelperPath -Hwnd '0x1' -AfterSha256 'invalid' -ObserverPath $observer | ConvertFrom-Json
    Check ($result.Status -eq 'Refused' -and $result.Polls -eq 0) 'An invalid baseline identity reached the observer.'
    $result = & $HelperPath -Hwnd '0x1' -PollSeconds 3 -TimeoutSeconds 5 -ObserverPath $observer | ConvertFrom-Json
    Check ($result.Status -eq 'Refused' -and $result.Polls -eq 0) 'The poll-to-timeout boundary was weakened.'
    $result = & $HelperPath -Hwnd '0x1' -SettlePolls 1 -ObserverPath $observer | ConvertFrom-Json
    Check ($result.Status -eq 'Refused' -and $result.Polls -eq 0) 'A single-observation configuration was accepted.'
    $rejected = $false
    try { & $HelperPath -Hwnd '0x1' -PollSeconds 0.1 -ObserverPath $observer | Out-Null }
    catch [Management.Automation.ParameterBindingException] { $rejected = $true }
    Check $rejected 'Polling below 250 milliseconds was accepted.'
    Write-Output "PASS: $assertions reply wait assertions; synthetic observer only."
}
finally { Remove-Item -LiteralPath $fixture -Recurse -Force }