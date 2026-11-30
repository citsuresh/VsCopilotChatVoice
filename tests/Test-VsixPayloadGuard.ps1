<#
Purpose: Exercise the strict VSIX build guard with the real isolated package and synthetic archive mutations.
Parameters: BinaryDirectory, GuardPath (optional existing verification script).
Modifies: Creates and cleans one uniquely owned temporary fixture directory. No installation or live actions.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BinaryDirectory,
    [string]$GuardPath
)
$ErrorActionPreference = 'Stop'
if (!$GuardPath) { $GuardPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'scripts\agent\Test-VsixInstallation.ps1' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$directory = (Resolve-Path -LiteralPath $BinaryDirectory).Path
$package = Join-Path $directory 'VsCopilotChatVoice.VisualStudio.vsix'
$root = Join-Path ([IO.Path]::GetTempPath()) ('vcv-vsix-guard-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $root
$assertions = 0
function Check([bool]$value, [string]$message) {
    $script:assertions++
    if (!$value) { throw $message }
}
function Refuses([scriptblock]$operation, [string]$reason) {
    $message = $null
    try { $null = & $operation }
    catch { $message = $_.Exception.Message }
    Check ($null -ne $message -and $message -like "*$reason*") "Guard did not refuse with the expected reason: $reason ($message)"
}
function Write-Archive([string]$path, [string]$mode) {
    $input = [IO.Compression.ZipFile]::OpenRead($package)
    $output = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in $input.Entries) {
            if ($mode -eq 'missing' -and $entry.FullName -eq 'Reader/VsCopilotChatVoice.Reader.exe.config') { continue }
            if ($mode -eq 'controller-missing' -and $entry.FullName -eq 'Controller/VsCopilotChatVoice.InputController.exe') { continue }
            $copy = $output.CreateEntry($entry.FullName)
            $source = $entry.Open(); $target = $copy.Open()
            try {
                if ($mode -eq 'bom' -and $entry.FullName -eq 'extension.vsixmanifest') { $target.Write([byte[]]@(239,187,191), 0, 3) }
                if ((($mode -eq 'hash') -and $entry.FullName -eq 'Reader/VsCopilotChatVoice.Reader.exe.config') -or
                    (($mode -eq 'controller-hash') -and $entry.FullName -eq 'Controller/VsCopilotChatVoice.PillHost.exe.config')) {
                    $target.WriteByte(0)
                }
                else { $source.CopyTo($target) }
            }
            finally { $source.Dispose(); $target.Dispose() }
        }
        if ($mode -eq 'duplicate') { $null = $output.CreateEntry('Reader/VsCopilotChatVoice.Reader.exe') }
        if ($mode -eq 'case-duplicate') { $null = $output.CreateEntry('reader/vscopilotchatvoice.reader.exe') }
        if ($mode -eq 'forbidden') { $null = $output.CreateEntry('NAudio.dll') }
        if ($mode -eq 'unexpected') { $null = $output.CreateEntry('extra.txt') }
        if ($mode -eq 'controller-extra') { $null = $output.CreateEntry('Controller/extra.exe') }
    }
    finally { $input.Dispose(); $output.Dispose() }
}
try {
    $zip = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        $reader = New-Object IO.StreamReader($zip.GetEntry('extension.vsixmanifest').Open())
        try { [xml]$manifest = $reader.ReadToEnd(); $version = [string]$manifest.PackageManifest.Metadata.Identity.Version }
        finally { $reader.Dispose() }
    }
    finally { $zip.Dispose() }
    $result = & $GuardPath -VsixPath $package -BuildDirectory $directory -ExpectedVersion $version
    Check ($result.RuntimeFiles -eq 20 -and $result.Binaries.Count -eq 20) 'Valid package did not verify the four runtime files and the sixteen Controller files.'
    $names = @($result.Binaries | ForEach-Object { $_.Binary })
    foreach ($needed in @('Controller/VsCopilotChatVoice.InputController.exe', 'Controller/VsCopilotChatVoice.PillHost.exe', 'Controller/NAudio.dll')) {
        Check ($names -contains $needed) "The package guard did not verify $needed."
    }
    Check ($result.ManifestPrefix -eq '60,80,97' -and $result.PackageBytes -gt 0) 'Manifest prefix or measured package size was missing.'
    foreach ($mode in @('missing','duplicate','case-duplicate','forbidden','unexpected','bom','hash','controller-missing','controller-extra','controller-hash')) {
        $fixture = Join-Path $root ($mode + '.vsix')
        Write-Archive $fixture $mode
        $reason = switch ($mode) {
            'duplicate' { 'Repeated package path' }
            'case-duplicate' { 'Repeated package path' }
            'bom' { 'prefix mismatch' }
            'hash' { 'Payload hash mismatch' }
            'controller-hash' { 'Payload hash mismatch' }
            default { 'allowlist mismatch' }
        }
        Refuses { & $GuardPath -VsixPath $fixture -BuildDirectory $directory -ExpectedVersion $version } $reason
    }
    Refuses { & $GuardPath -VsixPath $package -BuildDirectory $directory -ExpectedVersion '999.0.0' } 'identity/version mismatch'
    Refuses { & $GuardPath -VsixPath $package -BuildDirectory $directory -ExpectedVersion $version -ForbiddenReferencePattern 'mscorlib' } 'forbidden assembly references'
    Refuses { & $GuardPath -VsixPath $package -BuildDirectory $directory -ExpectedVersion $version -ExpectedEntries @() } 'boundaries must not be empty'
    Refuses { & $GuardPath -VsixPath $package -BuildDirectory $directory -ExpectedVersion $version -PayloadFiles @('unknown.exe') } 'Unlisted payload'
    $emptyBuild = Join-Path $root 'empty-build'; $null = New-Item -ItemType Directory -Path $emptyBuild
    Refuses { & $GuardPath -VsixPath $package -BuildDirectory $emptyBuild -ExpectedVersion $version } 'Missing isolated payload'
    $installed = Join-Path $root 'installed'; $null = New-Item -ItemType Directory -Path $installed
    $zip = [IO.Compression.ZipFile]::OpenRead($package)
    try {
        foreach ($entry in $zip.Entries | Where-Object { $_.Name -in @('extension.vsixmanifest','VsCopilotChatVoice.VisualStudio.dll','VsCopilotChatVoice.Reader.exe') }) {
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $installed $entry.Name))
        }
    }
    finally { $zip.Dispose() }
    $legacy = & $GuardPath -VsixPath $package -InstalledDirectory $installed -ExpectedVersion $version
    Check ($legacy.Binaries.Count -eq 2 -and $legacy.Version -eq $version) 'Existing installed-verification mode changed.'
    Write-Output "PASS: $assertions VSIX payload guard assertions; isolated archives only."
}
finally { Remove-Item -LiteralPath $root -Recurse -Force }