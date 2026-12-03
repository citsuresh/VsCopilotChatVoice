<#
Purpose: Verify exact-source entry/error counts in a Visual Studio activity log without emitting its contents.
Parameters: LogPath, Source, MinimumEntries, ExpectedErrors, optional AllowConcurrentWrite,
and MonitorStateLimit (0 by default; up to 100 whitelisted content-free watcher/recovery states).
Access: Read-only; does not change files, VS, focus or settings.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$LogPath,
    [ValidateNotNullOrEmpty()][string]$Source = 'VsCopilotChatVoice',
    [ValidateRange(0, 2147483647)][int]$MinimumEntries = 1,
    [ValidateRange(0, 2147483647)][int]$ExpectedErrors = 0,
    [switch]$AllowConcurrentWrite,
    [ValidateRange(0, 100)][int]$MonitorStateLimit = 0
)

$ErrorActionPreference = 'Stop'
$settings = New-Object Xml.XmlReaderSettings
$settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit
$settings.XmlResolver = $null
$document = New-Object Xml.XmlDocument
$document.XmlResolver = $null
$stream = $null
$reader = $null
try {
    $path = (Resolve-Path -LiteralPath $LogPath).Path
    if ($AllowConcurrentWrite) {
        $stream = [IO.File]::Open($path, [IO.FileMode]::Open, [IO.FileAccess]::Read, [IO.FileShare]::ReadWrite)
        $reader = [Xml.XmlReader]::Create($stream, $settings)
    }
    else { $reader = [Xml.XmlReader]::Create($path, $settings) }
    $document.Load($reader)
}
finally {
    try { if ($reader) { $reader.Dispose() } }
    finally { if ($stream) { $stream.Dispose() } }
}
if ($document.DocumentElement.Name -ne 'activity') { throw 'Expected a Visual Studio activity log.' }
$entries = @($document.SelectNodes('/activity/entry') | Where-Object { $_.source -ceq $Source })
$errors = @($entries | Where-Object { $_.type -ieq 'Error' })
if ($entries.Count -lt $MinimumEntries) {
    throw "Expected at least $MinimumEntries entries for $Source; found $($entries.Count)."
}
if ($errors.Count -ne $ExpectedErrors) {
    throw "Expected $ExpectedErrors errors for $Source; found $($errors.Count)."
}
$result = [pscustomobject]@{ Source = $Source; Entries = $entries.Count; Errors = $errors.Count }
if ($MonitorStateLimit -gt 0) {
    $pattern = '^Reader: (reply monitor (?:started|stopped|baseline taken; replies already on screen are not read|' +
        'activity responding=(?:True|False|Unknown) baseline=(?:True|False) newTurn=(?:True|False) freshBody=(?:True|False)|' +
        'admission=(?:NoChat|ExtractionUnavailable|Baseline|NoAssistantTurn|NewTurnUnconfirmed|FreshBodyUnconfirmed|WaitingForCompletion|Streaming|RespondingUnconfirmed|Delivering|ProbeFailed)|' +
        'observation result=(?:Refreshed|Unavailable|Cancelled|Failed)|rediscovery scheduled delayMs=3000|' +
        'startup logical baseline=(?:True|False)|responding detected|polling=(?:fast intervalMs=100|normal intervalMs=300)|' +
        'turn identity baseline (?:captured|unavailable; reply delivery remains blocked)|' +
        'first turn confirmed by appended logical question and answer identities|new assistant body identity observed|' +
        'new turn observed later=\d+ source=(?:Current|Recovered|Unavailable|Untracked|LimitExceeded) respondingToTurnMs=(?:\d+|unknown)|' +
        'first assistant text observed chars=\d+ newTurnToTextMs=(?:\d+|unknown) respondingToTextMs=(?:\d+|unknown)|' +
        'offers a finished reply chars=\d+|did not deliver: (?:NoEligibleTarget|StillResponding|NoReadableText|Cancelled)|' +
        'sees rows=\d+ tail=\d+ named=\d+ (?:no-assistant-turn|reply bodies=\d+ tools=\d+ footer=(?:True|False) later=\d+ chars=\d+) ' +
        'source=(?:Current|Recovered|Unavailable|Untracked|LimitExceeded)' +
        '(?: logical=(?:-1|\d+) rawBodies=\d+ rawTools=\d+ rawFooters=\d+ ' +
        'reason=(?:Current|Recovered|Empty|MissingFirstIdentity|NoRetainedRows|NoOverlap|IncompleteSuffix|MissingOverlapIdentity|' +
        'OverlapMismatch|DuplicateIdentity|NoIdentities|LimitExceeded|UnclassifiedRecovery) ' +
        'cache=\d+ anchor=(?:-1|\d+) overlap=\d+ matched=\d+ sample=[0-8] ids=[0-8] known=[0-8] ' +
        'anchors=(?:none|(?:-2|-1|\d+)(?:,(?:-2|-1|\d+)){0,7}) ' +
        '(?:extraction=(?:Complete|Windowed|Unavailable|CharacterLimit|NodeLimit|DepthLimit) )?' +
        'responding=(?:True|False|Unknown) baseline=(?:True|False) saw=(?:True|False) ' +
        'stream=(?:True|False) mismatch=(?:True|False) failed=(?:True|False) sent=\d+)?))$'
    $states = @(
        foreach ($entry in $entries) {
            if ($entry.description -cmatch $pattern) { [pscustomobject]@{ State = $matches[1] } }
        }
    )
    $result | Add-Member -NotePropertyName MonitorStates -NotePropertyValue @($states | Select-Object -Last $MonitorStateLimit)
}
$result
