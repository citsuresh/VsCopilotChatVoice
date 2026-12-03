<#
Purpose: Install (or remove) the verified VSIX in the MAIN Visual Studio instance (no RootSuffix), for a person who asked for the Debug build to
run in their normal Visual Studio. The Exp counterpart is Install-ExpVsix.ps1.
Parameters: IdeDirectory, InstanceId, VsixPath, BuildDirectory, ExpectedVersion, ExpectedIdentity; -Replace uninstalls this identity first;
Uninstall only removes it. Optional CloseTargetProcessId/ExpectedStart/RestartSolution explicitly request a saved-work,
exact-instance graceful close and reopen; HandoffDelaySeconds allows the initiating chat to finish before closing.
Modifies: The main instance's installation of this one extension (and runs /UpdateConfiguration). By default refuses any running main instance.
Only the explicit handoff closes its verified saved target; another main instance blocks it. Never touches the Exp hive, another extension or any setting, and
never builds or pushes. Use -WhatIf to validate the package and preview without starting any process.
Only run when the person has asked for the main instance (it is not covered by the Exp deployment pre-approval).
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)][string]$IdeDirectory,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Fa-f0-9]+$')][string]$InstanceId,
    [Parameter(Mandatory = $true)][string]$VsixPath,
    [Parameter(Mandatory = $true)][string]$BuildDirectory,
    [Parameter(Mandatory = $true)][string]$ExpectedVersion,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9._-]+$')][string]$ExpectedIdentity,
    [switch]$Replace,
    [switch]$Uninstall,
    [ValidateRange(1, 2147483647)][int]$CloseTargetProcessId,
    [string]$ExpectedStart,
    [string]$RestartSolution,
    [ValidateRange(0, 300)][int]$HandoffDelaySeconds = 0
)

$ErrorActionPreference = 'Stop'
if ($Replace -and $Uninstall) { throw 'Use -Replace or -Uninstall, not both.' }
if ($CloseTargetProcessId) {
    if ($Uninstall -or -not $ExpectedStart -or -not $RestartSolution) {
        throw 'Graceful upgrade handoff requires ExpectedStart and RestartSolution, and cannot be combined with Uninstall.'
    }
    $RestartSolution = (Resolve-Path -LiteralPath $RestartSolution).Path
    if ($RestartSolution -match '["\r\n]') { throw 'Unsupported solution path.' }
} elseif ($ExpectedStart -or $RestartSolution -or $HandoffDelaySeconds) { throw 'Handoff options require CloseTargetProcessId.' }
$ide = (Resolve-Path -LiteralPath $IdeDirectory).Path
$package = (Resolve-Path -LiteralPath $VsixPath).Path
$installer = Join-Path $ide 'VSIXInstaller.exe'
$devenv = Join-Path $ide 'devenv.exe'
foreach ($path in @($installer, $devenv, $package)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required deployment file is missing: $path" }
}
$verified = & (Join-Path $PSScriptRoot 'Test-VsixInstallation.ps1') -VsixPath $package -BuildDirectory $BuildDirectory -ExpectedVersion $ExpectedVersion
if ($verified.Identity -cne $ExpectedIdentity) { throw 'Verified package does not match the explicitly selected extension identity.' }

foreach ($process in Get-CimInstance Win32_Process -Filter "Name='devenv.exe'") {
    if (!$process.ExecutablePath) { throw "Cannot inspect Visual Studio process $($process.ProcessId); the state of the main instance is unverified." }
    if ($process.ExecutablePath -ieq $devenv) {
        if (!$process.CommandLine) { throw "Cannot inspect the command line of Visual Studio process $($process.ProcessId)." }
        if ($process.CommandLine -notmatch '(?i)(?:^|\s)"?/RootSuffix"?(?::|\s+)"?Exp"?(?:\s|$)') {
            if (-not $CloseTargetProcessId -or $process.ProcessId -ne $CloseTargetProcessId) {
                throw "Another/main Visual Studio (PID $($process.ProcessId)) is running; nothing was closed or changed."
            }
        }
    }
}

$exitArguments = @{}
if ($CloseTargetProcessId) {
    $exitArguments = @{ TargetProcessId = $CloseTargetProcessId; ExpectedStart = $ExpectedStart; IdeDirectory = $ide;
        MainInstance = $true; ExpectedSolution = $RestartSolution; ExitWaitSeconds = 120 }
    $preflight = & (Join-Path $PSScriptRoot 'Request-ExpExit.ps1') @exitArguments
    if ($preflight.UnsavedDocuments -ne 0) { throw 'Unsaved documents; no upgrade handoff started.' }
}

function Invoke-DeploymentStep([string]$Step, [string]$Executable, [string[]]$Arguments) {
    $child = Start-Process -FilePath $Executable -ArgumentList $Arguments -PassThru
    try {
        Write-Host ("Running {0}; PID={1}" -f $Step, $child.Id)
        $child.WaitForExit()
        if ($child.ExitCode -ne 0) { throw "Main-instance deployment step '$Step' failed with exit code $($child.ExitCode). No later step was started." }
        [pscustomobject]@{ Step = $Step; ProcessId = $child.Id; ExitCode = $child.ExitCode }
    }
    finally { $child.Dispose() }
}

$action = if ($Uninstall) { 'Remove the extension' } elseif ($Replace) { 'Replace and configure the verified extension' } else { 'Install and configure the verified extension' }
if (!$PSCmdlet.ShouldProcess("MAIN Visual Studio instance $InstanceId, extension $ExpectedIdentity", $action)) {
    [pscustomobject]@{ PackageVerified = $true; InstallationAttempted = $false; Instance = 'Main'; Identity = $ExpectedIdentity }
    return
}
if ($CloseTargetProcessId) {
    Write-Host "Handoff ready: verified PID $CloseTargetProcessId; graceful close in $HandoffDelaySeconds seconds. No files will be saved or processes killed."
    if ($HandoffDelaySeconds) { Start-Sleep -Seconds $HandoffDelaySeconds }
    & (Join-Path $PSScriptRoot 'Request-ExpExit.ps1') @exitArguments -Close -Confirm:$false
    foreach ($process in Get-CimInstance Win32_Process -Filter "Name='devenv.exe'") {
        if (!$process.ExecutablePath -or ($process.ExecutablePath -ieq $devenv -and
            (!$process.CommandLine -or $process.CommandLine -notmatch '(?i)(?:^|\s)"?/RootSuffix"?(?::|\s+)"?Exp"?(?:\s|$)'))) {
            throw 'A main/uninspectable VS process is still running; installation blocked.'
        }
    }
    $reverified = & (Join-Path $PSScriptRoot 'Test-VsixInstallation.ps1') -VsixPath $package -BuildDirectory $BuildDirectory -ExpectedVersion $ExpectedVersion
    if ($reverified.Identity -cne $ExpectedIdentity -or
        (Compare-Object @($verified.Binaries.SHA256) @($reverified.Binaries.SHA256))) { throw 'Package changed during the handoff; installation blocked.' }
}
if ($Replace -or $Uninstall) {
    Invoke-DeploymentStep 'Uninstall' $installer @('/quiet', "/instanceIds:$InstanceId", "/uninstall:$ExpectedIdentity")
}
if (-not $Uninstall) {
    Invoke-DeploymentStep 'Install' $installer @('/quiet', "/instanceIds:$InstanceId", ('"' + $package + '"'))
}
Invoke-DeploymentStep 'UpdateConfiguration' $devenv @('/UpdateConfiguration')
if ($CloseTargetProcessId) {
    $extensions = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\18.0_$InstanceId\Extensions"
    $installed = @(foreach ($manifest in Get-ChildItem -LiteralPath $extensions -Filter extension.vsixmanifest -Recurse -File) {
        [xml]$xml = Get-Content -LiteralPath $manifest.FullName -Raw
        if ($xml.PackageManifest.Metadata.Identity.Id -ceq $ExpectedIdentity) { $manifest.Directory.FullName }
    })
    if ($installed.Count -ne 1) { throw 'Expected exactly one installed extension; reopen blocked.' }
    $names = @($verified.Binaries | ForEach-Object { ($_.Binary -split '/')[-1] })
    & (Join-Path $PSScriptRoot 'Test-VsixInstallation.ps1') -VsixPath $package -InstalledDirectory $installed[0] -ExpectedVersion $ExpectedVersion -BinaryNames $names
    $reopened = Start-Process -FilePath $devenv -ArgumentList ('"' + $RestartSolution + '"') -PassThru
    $deadline = (Get-Date).AddSeconds(120)
    do { Start-Sleep -Milliseconds 500; $reopened.Refresh() } until ($reopened.HasExited -or
        ($reopened.MainWindowHandle -ne 0 -and $reopened.Responding) -or (Get-Date) -ge $deadline)
    if ($reopened.HasExited -or $reopened.MainWindowHandle -eq 0 -or -not $reopened.Responding) { throw 'Installed payload verified, but reopened VS is not responsive.' }
    [pscustomobject]@{ ReopenedPid = $reopened.Id; Responding = $reopened.Responding; Solution = $RestartSolution }
}
[pscustomobject]@{ PackageVerified = $true; InstallationAttempted = $true; Instance = 'Main'; Identity = $ExpectedIdentity; Removed = [bool]$Uninstall; RuntimeVerified = $false }
