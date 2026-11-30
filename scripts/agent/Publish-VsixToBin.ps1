<#
Purpose: Copy the VSIX from an isolated build folder to one fixed, git-ignored place (<repository>\bin) under a stable name, so the latest build is
always found in the same location. Also writes a one-line version note beside it (version, build time, SHA-256, source folder).
Parameters: BuildDirectory (the OutDir the VSIX was built into), optional Destination (default: <repository>\bin).
Modifies: Only the two files in the destination folder (the previous VSIX is kept as VsCopilotChatVoice.VisualStudio.previous.vsix). Never installs,
closes anything, builds or pushes.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BuildDirectory,
    [string]$Destination
)

$ErrorActionPreference = 'Stop'
$build = (Resolve-Path -LiteralPath $BuildDirectory).Path
$source = Join-Path $build 'VsCopilotChatVoice.VisualStudio.vsix'
if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "No VSIX in the build folder: $source" }
if (-not $Destination) { $Destination = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'bin' }
if ($Destination -notmatch '^[A-Za-z]:\\' -or $Destination -match '["\r\n]') { throw 'The destination must be an absolute local path.' }
New-Item -ItemType Directory -Force -Path $Destination | Out-Null

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($source)
try {
    $entry = $zip.GetEntry('extension.vsixmanifest')
    $reader = New-Object IO.StreamReader($entry.Open())
    try { [xml]$manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
}
finally { $zip.Dispose() }
$version = $manifest.PackageManifest.Metadata.Identity.Version

$target = Join-Path $Destination 'VsCopilotChatVoice.VisualStudio.vsix'
$previous = Join-Path $Destination 'VsCopilotChatVoice.VisualStudio.previous.vsix'
if (Test-Path -LiteralPath $target) { Copy-Item -LiteralPath $target -Destination $previous -Force }
Copy-Item -LiteralPath $source -Destination $target -Force
$hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
$note = "version=$version built=$((Get-Item -LiteralPath $source).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')) sha256=$hash source=$build"
Set-Content -LiteralPath (Join-Path $Destination 'VsCopilotChatVoice.VisualStudio.version.txt') -Value $note -Encoding ASCII
[pscustomobject]@{ Vsix = $target; Version = $version; Sha256 = $hash }
