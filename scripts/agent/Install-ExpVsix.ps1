<#
Purpose: Deploy a strictly verified VSIX to one Visual Studio experimental instance only.
Parameters: IdeDirectory, InstanceId, VsixPath, BuildDirectory, ExpectedVersion,
ExpectedIdentity and Replace (uninstall this identity before installing).
Modifies: The selected Exp extension installation and configuration. Never closes VS,
targets the main hive, resets a hive, changes another extension, builds, or pushes.
Use -WhatIf to validate inputs/package and preview without starting any process.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)][string]$IdeDirectory,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Fa-f0-9]+$')][string]$InstanceId,
    [Parameter(Mandatory = $true)][string]$VsixPath,
    [Parameter(Mandatory = $true)][string]$BuildDirectory,
    [Parameter(Mandatory = $true)][string]$ExpectedVersion,
    [Parameter(Mandatory = $true)][ValidatePattern('^[A-Za-z0-9._-]+$')][string]$ExpectedIdentity,
    [switch]$Replace
)

$ErrorActionPreference = 'Stop'
$ide = (Resolve-Path -LiteralPath $IdeDirectory).Path
$package = (Resolve-Path -LiteralPath $VsixPath).Path
$installer = Join-Path $ide 'VSIXInstaller.exe'
$devenv = Join-Path $ide 'devenv.exe'
foreach ($path in @($installer, $devenv, $package)) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required deployment file is missing: $path" }
}
$verified = & (Join-Path $PSScriptRoot 'Test-VsixInstallation.ps1') -VsixPath $package `
    -BuildDirectory $BuildDirectory -ExpectedVersion $ExpectedVersion
if ($verified.Identity -cne $ExpectedIdentity) { throw 'Verified package does not match the explicitly selected extension identity.' }

foreach ($process in Get-CimInstance Win32_Process -Filter "Name='devenv.exe'") {
    if (!$process.ExecutablePath) { throw "Cannot inspect Visual Studio process $($process.ProcessId); experimental-instance state is unverified." }
    if ($process.ExecutablePath -ieq $devenv) {
        if (!$process.CommandLine) { throw "Cannot inspect the command line of Visual Studio process $($process.ProcessId)." }
        if ($process.CommandLine -match '(?i)(?:^|\s)"?/RootSuffix"?(?::|\s+)"?Exp"?(?:\s|$)') {
            throw "Close the experimental Visual Studio process $($process.ProcessId) gracefully before deployment. No process was closed."
        }
    }
}

function Invoke-DeploymentStep([string]$Step, [string]$Executable, [string[]]$Arguments) {
    $child = Start-Process -FilePath $Executable -ArgumentList $Arguments -PassThru
    try {
        Write-Host ("Running {0}; PID={1}" -f $Step, $child.Id)
        $child.WaitForExit()
        if ($child.ExitCode -ne 0) { throw "Experimental deployment step '$Step' failed with exit code $($child.ExitCode). No later step was started." }
        [pscustomobject]@{ Step = $Step; ProcessId = $child.Id; ExitCode = $child.ExitCode }
    }
    finally { $child.Dispose() }
}

$action = if ($Replace) { 'Replace and configure the verified extension' } else { 'Install and configure the verified extension' }
if (!$PSCmdlet.ShouldProcess("Visual Studio instance $InstanceId, RootSuffix Exp, extension $ExpectedIdentity", $action)) {
    [pscustomobject]@{ PackageVerified = $true; InstallationAttempted = $false; RootSuffix = 'Exp'; Identity = $ExpectedIdentity }
    return
}
if ($Replace) {
    Invoke-DeploymentStep 'Uninstall' $installer @('/quiet', '/rootSuffix:Exp', "/instanceIds:$InstanceId", "/uninstall:$ExpectedIdentity")
}
Invoke-DeploymentStep 'Install' $installer @('/quiet', '/rootSuffix:Exp', "/instanceIds:$InstanceId", ('"' + $package + '"'))
Invoke-DeploymentStep 'UpdateConfiguration' $devenv @('/RootSuffix', 'Exp', '/UpdateConfiguration')
[pscustomobject]@{ PackageVerified = $true; InstallationAttempted = $true; RootSuffix = 'Exp'; Identity = $ExpectedIdentity; RuntimeVerified = $false }