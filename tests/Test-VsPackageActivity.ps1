<#
Purpose: Exercise the real activity-log checker's content-free whitelist and default compatibility.
Parameters: optional HelperPath; defaults to scripts\agent\Test-VsPackageActivity.ps1 in this repository.
Access: Creates and removes one owned synthetic XML fixture; no VS, UI, speech or production data.
#>
[CmdletBinding()]
param([string]$HelperPath)

$ErrorActionPreference = 'Stop'
if (-not $HelperPath) { $HelperPath = Join-Path $PSScriptRoot '..\scripts\agent\Test-VsPackageActivity.ps1' }
$assertions = 0
function Check([bool]$Condition, [string]$Message) {
    $script:assertions++
    if (-not $Condition) { throw $Message }
}
$path = Join-Path ([IO.Path]::GetTempPath()) ('vcv-activity-fixture-' + [Guid]::NewGuid().ToString('N') + '.xml')
$document = New-Object Xml.XmlDocument
$root = $document.CreateElement('activity')
[void]$document.AppendChild($root)
function Add-Entry([string]$Description, [string]$Source = 'VsCopilotChatVoice', [string]$Type = 'Information') {
    $entry = $document.CreateElement('entry')
    foreach ($pair in @(@('source', $Source), @('type', $Type), @('description', $Description))) {
        $node = $document.CreateElement($pair[0])
        $node.InnerText = $pair[1]
        [void]$entry.AppendChild($node)
    }
    [void]$root.AppendChild($entry)
}
$legacy = 'Reader: reply monitor sees rows=9 tail=9 named=9 no-assistant-turn source=Unavailable'
$prefix = $legacy + ' logical=27 rawBodies=4 rawTools=4 rawFooters=1 reason='
$suffix = ' cache=6 anchor=-1 overlap=0 matched=0 sample=8 ids=7 known=2 anchors=-2,-1,2,-1,4,-1,-1,-1 responding=Unknown baseline=False saw=True stream=True mismatch=False failed=False sent=1'
$reasons = @('Current', 'Recovered', 'Empty', 'MissingFirstIdentity', 'NoRetainedRows', 'NoOverlap', 'IncompleteSuffix',
    'MissingOverlapIdentity', 'OverlapMismatch', 'DuplicateIdentity', 'NoIdentities', 'LimitExceeded', 'UnclassifiedRecovery')
try {
    Add-Entry 'Reader: reply monitor started'
    Add-Entry $legacy
    $newStates = @(
        'activity responding=Unknown baseline=False newTurn=False freshBody=False',
        'admission=ProbeFailed', 'admission=NoAssistantTurn', 'observation result=Failed', 'observation result=Unavailable',
        'rediscovery scheduled delayMs=3000', 'startup logical baseline=True', 'responding detected',
        'polling=fast intervalMs=100', 'turn identity baseline captured',
        'first turn confirmed by appended logical question and answer identities', 'new assistant body identity observed',
        'new turn observed later=0 source=Current respondingToTurnMs=unknown',
        'first assistant text observed chars=42 newTurnToTextMs=10 respondingToTextMs=500',
        'offers a finished reply chars=42', 'did not deliver: NoEligibleTarget'
    )
    foreach ($state in $newStates) {
        Add-Entry ('Reader: reply monitor ' + $state)
        Add-Entry ('Reader: reply monitor ' + $state + ' PRIVATE')
    }
    $extractions = @('Complete', 'Windowed', 'Unavailable', 'CharacterLimit', 'NodeLimit', 'DepthLimit')
    foreach ($extraction in $extractions) { Add-Entry ($prefix + 'Empty' + $suffix.Replace('responding=', ('extraction=' + $extraction + ' responding='))) }
    Add-Entry ($prefix + 'Empty' + $suffix.Replace('responding=', 'extraction=PRIVATE responding='))
    Add-Entry 'Reader: reply monitor admission=PRIVATE'
    Add-Entry 'Reader: reply monitor observation result=PRIVATE'
    Add-Entry 'Reader: reply monitor rediscovery scheduled delayMs=PRIVATE'
    Add-Entry 'Reader: reply monitor did not deliver: PRIVATE'
    foreach ($reason in $reasons) { Add-Entry ($prefix + $reason + $suffix) }
    $valid = $prefix + 'NoOverlap' + $suffix
    Add-Entry ($valid + ' PRIVATE FIXTURE TEXT')
    Add-Entry ($prefix + 'PRIVATE FIXTURE TEXT' + $suffix)
    Add-Entry ($valid.Replace('anchors=-2,-1,2,-1,4,-1,-1,-1', 'anchors=-2,-1,2,-1,4,-1,-1,-1,5'))
    Add-Entry ($valid.Replace('sample=8', 'sample=9'))
    Add-Entry ($valid.Replace('responding=Unknown', 'responding=PRIVATE'))
    Add-Entry ($valid.Replace('anchor=-1', 'anchor=-2'))
    Add-Entry ($valid.Replace('rawBodies=4', 'rawBodies=PRIVATE'))
    Add-Entry $valid 'vscopilotchatvoice'
    Add-Entry 'Unrelated PRIVATE FIXTURE TEXT'
    Add-Entry 'Reader: reply monitor baseline taken; replies already on screen are not read'
    $document.Save($path)

    $default = & $HelperPath -LogPath $path
    Check (($default.PSObject.Properties.Name -join ',') -ceq 'Source,Entries,Errors') 'Default output shape changed.'
    Check ($default.Errors -eq 0 -and $default.Entries -eq $root.ChildNodes.Count - 1) 'Exact-source entry/error counts changed.'
    $zero = & $HelperPath -LogPath $path -MonitorStateLimit 0
    Check (($zero | ConvertTo-Json -Compress) -ceq ($default | ConvertTo-Json -Compress)) 'Explicit zero changed default output.'
    $states = (& $HelperPath -LogPath $path -MonitorStateLimit 100).MonitorStates
    Check ($states.Count -eq $reasons.Count + $newStates.Count + $extractions.Count + 3) 'Whitelist admitted extra text, malformed fields or a different source, or dropped a known reason.'
    foreach ($state in $newStates) {
        Check (@($states | Where-Object { $_.State -ceq ('reply monitor ' + $state) }).Count -eq 1) 'A fixed monitor stage was lost or admitted extra text.'
    }
    foreach ($reason in $reasons) {
        Check (@($states | Where-Object { $_.State -ceq (($prefix + $reason + $suffix).Substring(8)) }).Count -eq 1) ('Diagnostic reason was not retained exactly once: ' + $reason)
    }
    Check (@($states | Where-Object { $_.State -match 'PRIVATE' }).Count -eq 0) 'Synthetic private text escaped the whitelist.'
    $last = (& $HelperPath -LogPath $path -MonitorStateLimit 2).MonitorStates
    Check ($last.Count -eq 2 -and $last[0].State -ceq (($prefix + 'UnclassifiedRecovery' + $suffix).Substring(8)) -and
        $last[1].State -ceq 'reply monitor baseline taken; replies already on screen are not read') 'Ordering or limit changed.'
    $stream = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::ReadWrite)
    try {
        $shared = & $HelperPath -LogPath $path -MonitorStateLimit 100 -AllowConcurrentWrite
        Check ($shared.MonitorStates.Count -eq $states.Count) 'Concurrent-write sharing changed the whitelist.'
    }
    finally { $stream.Dispose() }
    Add-Entry 'Synthetic error not emitted' 'VsCopilotChatVoice' 'Error'
    $document.Save($path)
    $rejected = $false
    try { & $HelperPath -LogPath $path | Out-Null } catch { $rejected = $_.Exception.Message -like 'Expected 0 errors*' }
    Check $rejected 'An unexpected package error was hidden.'
    $expected = & $HelperPath -LogPath $path -ExpectedErrors 1
    Check ($expected.Errors -eq 1) 'An explicitly expected error was not counted.'
    Write-Output "PASS: $assertions activity-log assertions; synthetic fixture only."
}
finally { if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path } }