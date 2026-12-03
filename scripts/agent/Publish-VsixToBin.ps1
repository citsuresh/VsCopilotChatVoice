<#
Purpose: Copy the VSIX from an isolated build folder to one fixed, git-ignored place (<repository>\bin) under a stable name, so the latest build is
always found in the same location. Also writes a one-line version note beside it (version, build time, SHA-256, source folder).
Parameters: BuildDirectory (the OutDir the VSIX was built into), optional Destination (default: <repository>\bin),
VsixFileName (default: legacy package name), Versioned (default destination bin\<manifest version> and versioned package name).
Modifies: Destination package/receipt files (legacy previous package is kept as VsCopilotChatVoice.VisualStudio.previous.vsix).
Versioned publication also records build-folder DLL/EXE/PDB hashes beside the package; binaries and symbols remain untouched. Never installs,
closes anything, builds or pushes.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BuildDirectory,
    [string]$Destination,
    [string]$VsixFileName = 'VsCopilotChatVoice.VisualStudio.vsix',
    [switch]$Versioned
)

$ErrorActionPreference = 'Stop'
$build = (Resolve-Path -LiteralPath $BuildDirectory).Path
if ([IO.Path]::GetFileName($VsixFileName) -cne $VsixFileName -or $VsixFileName -notlike '*.vsix') { throw 'VsixFileName must be a VSIX file name without a directory.' }
$source = Join-Path $build $VsixFileName
if (!(Test-Path -LiteralPath $source -PathType Leaf)) { throw "No VSIX in the build folder: $source" }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead($source)
try {
    $entry = $zip.GetEntry('extension.vsixmanifest')
    if (-not $entry) { throw 'The package has no extension.vsixmanifest.' }
    $reader = New-Object IO.StreamReader($entry.Open())
    try { [xml]$manifest = $reader.ReadToEnd() } finally { $reader.Dispose() }
}
finally { $zip.Dispose() }
$version = $manifest.PackageManifest.Metadata.Identity.Version
if ($version -notmatch '^\d+\.\d+\.\d+(?:\.\d+)?$') { throw 'The package must contain a numeric manifest version.' }
if (-not $Destination) {
    $Destination = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'bin'
    if ($Versioned) { $Destination = Join-Path $Destination $version }
}
if ($Destination -notmatch '^[A-Za-z]:\\' -or $Destination -match '["\r\n]') { throw 'The destination must be an absolute local path.' }
New-Item -ItemType Directory -Force -Path $Destination | Out-Null

$name = 'VsCopilotChatVoice.VisualStudio.vsix'
if ($Versioned) { $name = "VsCopilotChatVoice.$version.vsix" }
$target = Join-Path $Destination $name
$previous = Join-Path $Destination 'VsCopilotChatVoice.VisualStudio.previous.vsix'
if ([IO.Path]::GetFullPath($target) -ine $source) {
    if (Test-Path -LiteralPath $target) {
        if ($Versioned) { throw 'That version is already published; preserve it and use a new version.' }
        Copy-Item -LiteralPath $target -Destination $previous -Force
    }
    Copy-Item -LiteralPath $source -Destination $target -Force
}
$hash = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
$note = "version=$version built=$((Get-Item -LiteralPath $source).LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss')) sha256=$hash source=$build"
Set-Content -LiteralPath (Join-Path $Destination 'VsCopilotChatVoice.VisualStudio.version.txt') -Value $note -Encoding ASCII
if ($Versioned) {
    Get-ChildItem -LiteralPath $build -File | Where-Object { $_.Extension -in @('.dll', '.exe', '.pdb') } |
        Sort-Object Name | ForEach-Object {
            [pscustomobject]@{ File = $_.Name; SHA256 = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash }
        } | Export-Csv -LiteralPath (Join-Path $Destination 'VsCopilotChatVoice.VisualStudio.symbols.csv') -NoTypeInformation -Encoding UTF8
}
[pscustomobject]@{ Vsix = $target; Version = $version; Sha256 = $hash }
