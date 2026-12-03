<#
Purpose: Verify legacy and versioned VSIX publication with isolated synthetic packages, including same-folder symbol preservation.
Parameters: optional HelperPath; defaults to scripts\agent\Publish-VsixToBin.ps1.
Access: Creates and removes one owned temporary fixture directory. No real build artifacts, installation, UI or settings.
#>
[CmdletBinding()]
param([string]$HelperPath)

$ErrorActionPreference = 'Stop'
if (-not $HelperPath) { $HelperPath = Join-Path $PSScriptRoot '..\scripts\agent\Publish-VsixToBin.ps1' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression
$root = Join-Path ([IO.Path]::GetTempPath()) ('vcv-publish-fixture-' + [Guid]::NewGuid().ToString('N'))
[void](New-Item -ItemType Directory -Path $root)
$assertions = 0
function Check([bool]$Condition, [string]$Message) {
    $script:assertions++
    if (-not $Condition) { throw $Message }
}
function New-Package([string]$Path, [string]$Version, [string]$Payload) {
    $zip = [IO.Compression.ZipFile]::Open($Path, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($pair in @(@('extension.vsixmanifest', ('<PackageManifest><Metadata><Identity Version="' + $Version + '" /></Metadata></PackageManifest>')), @('payload.txt', $Payload))) {
            $writer = New-Object IO.StreamWriter($zip.CreateEntry($pair[0]).Open())
            try { $writer.Write($pair[1]) } finally { $writer.Dispose() }
        }
    }
    finally { $zip.Dispose() }
}
try {
    $build = Join-Path $root 'build'
    [void](New-Item -ItemType Directory -Path $build)
    $source = Join-Path $build 'VsCopilotChatVoice.VisualStudio.vsix'
    $legacy = Join-Path $root 'legacy'
    New-Package $source '0.5.104' 'First synthetic payload'
    $originalHash = (Get-FileHash -LiteralPath $source).Hash
    $result = & $HelperPath -BuildDirectory $build -Destination $legacy
    Check (($result.PSObject.Properties.Name -join ',') -ceq 'Vsix,Version,Sha256') 'Legacy result shape changed.'
    Check ($result.Version -eq '0.5.104' -and $result.Sha256 -eq $originalHash) 'Legacy publication changed package content or version.'
    Check ([IO.Path]::GetFileName($result.Vsix) -ceq 'VsCopilotChatVoice.VisualStudio.vsix') 'Legacy package name changed.'
    Remove-Item -LiteralPath $source
    New-Package $source '0.5.105' 'Second synthetic payload'
    $result = & $HelperPath -BuildDirectory $build -Destination $legacy
    Check ((Get-FileHash -LiteralPath (Join-Path $legacy 'VsCopilotChatVoice.VisualStudio.previous.vsix')).Hash -eq $originalHash) 'Legacy previous-package preservation failed.'
    Check ($result.Version -eq '0.5.105') 'Legacy replacement did not read the new manifest.'

    $versioned = Join-Path $root 'versioned'
    $result = & $HelperPath -BuildDirectory $build -Destination $versioned -Versioned
    Check ([IO.Path]::GetFileName($result.Vsix) -ceq 'VsCopilotChatVoice.0.5.105.vsix') 'Versioned publication omitted the manifest version.'
    $frozenHash = $result.Sha256
    $refused = $false
    try { & $HelperPath -BuildDirectory $build -Destination $versioned -Versioned | Out-Null }
    catch { $refused = $_.Exception.Message -like 'That version is already published*' }
    Check $refused 'An existing versioned destination was overwritten.'
    Check ((Get-FileHash -LiteralPath $result.Vsix).Hash -eq $frozenHash) 'A refused publication altered the package.'

    $symbol = Join-Path $versioned 'Synthetic.pdb'
    [IO.File]::WriteAllText($symbol, 'Synthetic symbol sentinel')
    $symbolHash = (Get-FileHash -LiteralPath $symbol).Hash
    $result = & $HelperPath -BuildDirectory $versioned -Destination $versioned -Versioned -VsixFileName 'VsCopilotChatVoice.0.5.105.vsix'
    Check ($result.Sha256 -eq $frozenHash -and (Get-FileHash -LiteralPath $symbol).Hash -eq $symbolHash) 'Same-folder publication changed the package or symbols.'
    $symbols = @(Import-Csv -LiteralPath (Join-Path $versioned 'VsCopilotChatVoice.VisualStudio.symbols.csv'))
    Check ($symbols.Count -eq 1 -and $symbols[0].File -ceq 'Synthetic.pdb' -and $symbols[0].SHA256 -eq $symbolHash) 'The publication receipt does not identify the preserved symbol bytes.'
    Check ((Get-Content -LiteralPath (Join-Path $versioned 'VsCopilotChatVoice.VisualStudio.version.txt') -Raw) -match ('version=0\.5\.105 .*sha256=' + $frozenHash)) 'The version/hash receipt was not written.'
    $refused = $false
    try { & $HelperPath -BuildDirectory $build -Destination $legacy -VsixFileName '..\outside.vsix' | Out-Null }
    catch { $refused = $_.Exception.Message -like 'VsixFileName must be*' }
    Check $refused 'A package name escaped its build directory.'
    New-Package (Join-Path $build 'Invalid.vsix') 'invalid' 'Synthetic payload'
    $refused = $false
    try { & $HelperPath -BuildDirectory $build -Destination (Join-Path $root 'invalid') -VsixFileName 'Invalid.vsix' -Versioned | Out-Null }
    catch { $refused = $_.Exception.Message -like 'The package must contain a numeric manifest version*' }
    Check $refused 'A malformed manifest version became a destination path.'
    Check (-not (Test-Path -LiteralPath (Join-Path $root 'invalid'))) 'Invalid publication created a destination.'
    Write-Output "PASS: $assertions VSIX publication assertions; synthetic fixtures only."
}
finally { Remove-Item -LiteralPath $root -Recurse -Force }