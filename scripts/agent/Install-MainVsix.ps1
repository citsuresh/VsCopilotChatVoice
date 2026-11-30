<#
Purpose: Install (or remove) the verified VSIX in the MAIN Visual Studio instance (no RootSuffix), for a person who asked for the Debug build to
run in their normal Visual Studio. The Exp counterpart is Install-ExpVsix.ps1.
Parameters: IdeDirectory, InstanceId, VsixPath, BuildDirectory, ExpectedVersion, ExpectedIdentity; -Replace uninstalls this identity first;
-Uninstall only removes it.
Modifies: The main instance's installation of this one extension (and runs /UpdateConfiguration). Never closes Visual Studio: it refuses while any
main-instance devenv.exe is running (an installer cannot replace a loaded extension), never touches the Exp hive, another extension or any setting, and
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
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
if ($Replace -and $Uninstall) { throw 'Use -Replace or -Uninstall, not both.' }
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
            throw "The main Visual Studio (PID $($process.ProcessId)) is running. Save your work and close it yourself first; nothing was closed or changed."
        }
    }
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
if ($Replace -or $Uninstall) {
    Invoke-DeploymentStep 'Uninstall' $installer @('/quiet', "/instanceIds:$InstanceId", "/uninstall:$ExpectedIdentity")
}
if (-not $Uninstall) {
    Invoke-DeploymentStep 'Install' $installer @('/quiet', "/instanceIds:$InstanceId", ('"' + $package + '"'))
}
Invoke-DeploymentStep 'UpdateConfiguration' $devenv @('/UpdateConfiguration')
[pscustomobject]@{ PackageVerified = $true; InstallationAttempted = $true; Instance = 'Main'; Identity = $ExpectedIdentity; Removed = [bool]$Uninstall; RuntimeVerified = $false }
