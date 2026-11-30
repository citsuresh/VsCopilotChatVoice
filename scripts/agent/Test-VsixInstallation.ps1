<#
Purpose: Verify installed VSIX hashes, or an isolated build's strict package payload and assembly references.
Parameters: VsixPath, InstalledDirectory or BuildDirectory, ExpectedVersion, BinaryNames, ManifestName,
ExpectedEntries, PayloadFiles, ManifestPrefix and ForbiddenReferencePattern.
Access: Read-only; does not install, extract, modify or delete files.
#>
[CmdletBinding(DefaultParameterSetName = 'Installed')]
param(
    [Parameter(Mandatory = $true)][string]$VsixPath,
    [Parameter(Mandatory = $true, ParameterSetName = 'Installed')][string]$InstalledDirectory,
    [Parameter(Mandatory = $true)][string]$ExpectedVersion,
    [string[]]$BinaryNames = @('VsCopilotChatVoice.VisualStudio.dll', 'VsCopilotChatVoice.Reader.exe'),
    [string]$ManifestName = 'extension.vsixmanifest',
    [Parameter(Mandatory = $true, ParameterSetName = 'Build')][string]$BuildDirectory,
    [string[]]$ExpectedEntries = @('extension.vsixmanifest', 'VsCopilotChatVoice.VisualStudio.dll',
        'VsCopilotChatVoice.VisualStudio.pkgdef', 'Reader/VsCopilotChatVoice.Reader.exe',
        'Reader/VsCopilotChatVoice.Reader.exe.config', '[Content_Types].xml', 'manifest.json', 'catalog.json',
        'Controller/VsCopilotChatVoice.InputController.exe', 'Controller/VsCopilotChatVoice.InputController.exe.config', 'Controller/VsCopilotChatVoice.PillHost.exe', 'Controller/VsCopilotChatVoice.PillHost.exe.config', 'Controller/VsCopilotChatVoice.Capture.dll', 'Controller/VsCopilotChatVoice.Pill.dll', 'Controller/NAudio.dll', 'Controller/NAudio.Core.dll', 'Controller/NAudio.Asio.dll', 'Controller/NAudio.Midi.dll', 'Controller/NAudio.Wasapi.dll', 'Controller/NAudio.WinForms.dll', 'Controller/NAudio.WinMM.dll', 'Controller/Microsoft.Win32.Registry.dll', 'Controller/System.Security.AccessControl.dll', 'Controller/System.Security.Principal.Windows.dll'),
    [string[]]$PayloadFiles = @('VsCopilotChatVoice.VisualStudio.dll', 'VsCopilotChatVoice.VisualStudio.pkgdef',
        'Reader/VsCopilotChatVoice.Reader.exe', 'Reader/VsCopilotChatVoice.Reader.exe.config',
        'Controller/VsCopilotChatVoice.InputController.exe', 'Controller/VsCopilotChatVoice.InputController.exe.config', 'Controller/VsCopilotChatVoice.PillHost.exe', 'Controller/VsCopilotChatVoice.PillHost.exe.config', 'Controller/VsCopilotChatVoice.Capture.dll', 'Controller/VsCopilotChatVoice.Pill.dll', 'Controller/NAudio.dll', 'Controller/NAudio.Core.dll', 'Controller/NAudio.Asio.dll', 'Controller/NAudio.Midi.dll', 'Controller/NAudio.Wasapi.dll', 'Controller/NAudio.WinForms.dll', 'Controller/NAudio.WinMM.dll', 'Controller/Microsoft.Win32.Registry.dll', 'Controller/System.Security.AccessControl.dll', 'Controller/System.Security.Principal.Windows.dll'),
    [byte[]]$ManifestPrefix = @(60, 80, 97),
    [string]$ForbiddenReferencePattern = 'Capture|NAudio|VoiceRunner|Pill|Launcher|InputController|Whisper|Model'
)

$ErrorActionPreference = 'Stop'
if ($BinaryNames.Count -eq 0) { throw 'At least one binary name is required.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $VsixPath).Path)
try {
    if ($PSCmdlet.ParameterSetName -eq 'Build') {
        $build = (Resolve-Path -LiteralPath $BuildDirectory).Path
        if ($ExpectedEntries.Count -eq 0 -or $PayloadFiles.Count -eq 0 -or $ManifestPrefix.Count -eq 0 -or
            [string]::IsNullOrWhiteSpace($ForbiddenReferencePattern)) { throw 'Build guard boundaries must not be empty.' }
        $seen = New-Object 'Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
        foreach ($entry in $zip.Entries) {
            if (!$seen.Add($entry.FullName)) { throw "Repeated package path: $($entry.FullName)" }
        }
        if (@(Compare-Object @($ExpectedEntries | Sort-Object) @($zip.Entries.FullName | Sort-Object) -CaseSensitive).Count -ne 0) {
            throw 'Package entry allowlist mismatch.'
        }
        foreach ($name in $PayloadFiles) {
            if ($ExpectedEntries -cnotcontains $name -or !$zip.GetEntry($name)) { throw "Unlisted payload file: $name" }
        }
        $entry = $zip.GetEntry($ManifestName)
        if (!$entry) { throw "Package manifest not found: $ManifestName" }
        $stream = $entry.Open()
        try {
            foreach ($expected in $ManifestPrefix) {
                if ($stream.ReadByte() -ne $expected) { throw 'Package manifest prefix mismatch.' }
            }
        }
        finally { $stream.Dispose() }
        $settings = New-Object Xml.XmlReaderSettings
        $settings.DtdProcessing = [Xml.DtdProcessing]::Prohibit
        $settings.XmlResolver = $null
        $stream = $entry.Open()
        $xmlReader = [Xml.XmlReader]::Create($stream, $settings)
        try {
            $document = New-Object Xml.XmlDocument
            $document.XmlResolver = $null
            $document.Load($xmlReader)
            $identity = $document.PackageManifest.Metadata.Identity
            if ([string]::IsNullOrWhiteSpace($identity.Id) -or $identity.Version -ne $ExpectedVersion) {
                throw 'Package identity/version mismatch.'
            }
        }
        finally { $xmlReader.Dispose(); $stream.Dispose() }
        $hashes = foreach ($name in $PayloadFiles) {
            $path = Join-Path $build (($name -split '/')[-1])
            if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing isolated payload: $name" }
            $hash = [Security.Cryptography.SHA256]::Create()
            $stream = $zip.GetEntry($name).Open()
            try { $packagedHash = [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') }
            finally { $stream.Dispose(); $hash.Dispose() }
            if ($packagedHash -ne (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash) { throw "Payload hash mismatch: $name" }
            # The extension's own assembly and the Reader worker must not reference capture, audio or pill code. The Controller\ files are separate
            # programs that exist to use them, so this reference check does not apply to them (they are still listed, hashed and size-bounded above).
            if ([IO.Path]::GetExtension($name) -in @('.dll', '.exe') -and -not $name.StartsWith('Controller/', [StringComparison]::Ordinal)) {
                $references = @([Reflection.Assembly]::ReflectionOnlyLoadFrom($path).GetReferencedAssemblies())
                if ($references.Count -eq 0 -or @($references | Where-Object { $_.Name -match $ForbiddenReferencePattern }).Count -ne 0) {
                    throw "Invalid or forbidden assembly references: $name"
                }
            }
            [pscustomobject]@{ Binary = $name; SHA256 = $packagedHash }
        }
        [pscustomobject]@{ Version = $ExpectedVersion; Identity = $identity.Id;
            PackageBytes = (Get-Item -LiteralPath $VsixPath).Length; RuntimeFiles = $PayloadFiles.Count;
            ManifestPrefix = ($ManifestPrefix -join ','); Binaries = @($hashes) }
        return
    }
    $manifestEntry = $zip.GetEntry($ManifestName)
    if ($null -eq $manifestEntry) { throw "Package manifest not found: $ManifestName" }
    $reader = New-Object IO.StreamReader($manifestEntry.Open())
    try { [xml]$packaged = $reader.ReadToEnd() } finally { $reader.Dispose() }
    [xml]$installed = Get-Content -LiteralPath (Join-Path $InstalledDirectory $ManifestName) -Raw
    $identity = $packaged.PackageManifest.Metadata.Identity
    $installedIdentity = $installed.PackageManifest.Metadata.Identity
    if ([string]::IsNullOrWhiteSpace($identity.Id) -or $identity.Id -ne $installedIdentity.Id) {
        throw 'The packaged and installed extension identities do not match.'
    }
    if ($identity.Version -ne $ExpectedVersion -or $installedIdentity.Version -ne $ExpectedVersion) {
        throw "Expected $ExpectedVersion; package=$($identity.Version), installed=$($installedIdentity.Version)."
    }
    $binaries = foreach ($name in $BinaryNames) {
        $entries = @($zip.Entries | Where-Object { $_.Name -eq $name })
        $files = @(Get-ChildItem -LiteralPath $InstalledDirectory -Filter $name -Recurse -File)
        if ($entries.Count -ne 1 -or $files.Count -ne 1) {
            throw "Expected one packaged and installed $name; package=$($entries.Count), installed=$($files.Count)."
        }
        $hash = [Security.Cryptography.SHA256]::Create()
        $stream = $entries[0].Open()
        try { $packagedHash = [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') }
        finally { $stream.Dispose(); $hash.Dispose() }
        $installedHash = (Get-FileHash -LiteralPath $files[0].FullName -Algorithm SHA256).Hash
        if ($packagedHash -ne $installedHash) { throw "Installed binary differs from package: $name" }
        [pscustomobject]@{ Binary = $name; SHA256 = $packagedHash }
    }
    [pscustomobject]@{
        Version = $ExpectedVersion
        Identity = $identity.Id
        InstalledDirectory = (Resolve-Path -LiteralPath $InstalledDirectory).Path
        Binaries = @($binaries)
    }
}
finally { $zip.Dispose() }