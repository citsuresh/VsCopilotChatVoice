<#
Purpose: Verify exact-source entry/error counts in a Visual Studio activity log without emitting its contents.
Parameters: LogPath, Source, MinimumEntries, ExpectedErrors and optional AllowConcurrentWrite.
Access: Read-only; does not change files, VS, focus or settings.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$LogPath,
    [ValidateNotNullOrEmpty()][string]$Source = 'VsCopilotChatVoice',
    [ValidateRange(0, 2147483647)][int]$MinimumEntries = 1,
    [ValidateRange(0, 2147483647)][int]$ExpectedErrors = 0,
    [switch]$AllowConcurrentWrite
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
[pscustomobject]@{ Source = $Source; Entries = $entries.Count; Errors = $errors.Count }