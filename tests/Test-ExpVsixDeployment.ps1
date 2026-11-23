<#
Purpose: Test the actual Exp deployment helper with a real package guard and fake processes.
Parameters: BinaryDirectory, ExpectedVersion, ExpectedIdentity and optional HelperPath.
Modifies: Creates/cleans one owned fixture directory; never starts an installer or VS.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BinaryDirectory,
    [Parameter(Mandatory = $true)][string]$ExpectedVersion,
    [Parameter(Mandatory = $true)][string]$ExpectedIdentity,
    [string]$HelperPath
)
$ErrorActionPreference = 'Stop'
if (!$HelperPath) { $HelperPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'scripts\agent\Install-ExpVsix.ps1' }
$directory = (Resolve-Path -LiteralPath $BinaryDirectory).Path
$fixture = Join-Path $directory ('.exp-deployment-fixture-' + [Guid]::NewGuid().ToString('N'))
$checks = 0
$state = @{ Calls = New-Object 'Collections.Generic.List[object]'; Rows = @(); Waits = 0; Disposals = 0; FailAt = 0 }
function Check([bool]$condition, [string]$reason) { $script:checks++; if (!$condition) { throw $reason } }
function Reset-State { $state.Calls.Clear(); $state.Rows = @(); $state.Waits = 0; $state.Disposals = 0; $state.FailAt = 0 }
function Get-CimInstance { param([string]$ClassName, [string]$Filter); $state.Rows }
function Start-Process {
    param([string]$FilePath, [string[]]$ArgumentList, [switch]$PassThru)
    $state.Calls.Add([pscustomobject]@{ FilePath = $FilePath; Arguments = $ArgumentList })
    $child = [pscustomobject]@{ Id = 100000 + $state.Calls.Count; ExitCode = $(if ($state.FailAt -eq $state.Calls.Count) { 7 } else { 0 }); Tracker = $state }
    $child | Add-Member ScriptMethod WaitForExit { $this.Tracker.Waits++ }
    $child | Add-Member ScriptMethod Dispose { $this.Tracker.Disposals++ }
    $child
}
try {
    [IO.Directory]::CreateDirectory($fixture) | Out-Null
    foreach ($name in @('VSIXInstaller.exe', 'devenv.exe')) { [IO.File]::WriteAllText((Join-Path $fixture $name), 'Fake process fixture only.') }
    $arguments = @{ IdeDirectory = $fixture; InstanceId = '0123ABCD';
        VsixPath = Join-Path $directory 'VsCopilotChatVoice.VisualStudio.vsix'; BuildDirectory = $directory;
        ExpectedVersion = $ExpectedVersion; ExpectedIdentity = $ExpectedIdentity }

    $preview = @(& $HelperPath @arguments -Replace -WhatIf)
    Check ($state.Calls.Count -eq 0 -and $preview.Count -eq 1 -and $preview[0].PackageVerified -and !$preview[0].InstallationAttempted) 'WhatIf started a process or returned a success-shaped installation receipt.'

    Reset-State
    $result = @(& $HelperPath @arguments -Replace)
    Check ($state.Calls.Count -eq 3 -and $state.Waits -eq 3 -and $state.Disposals -eq 3) 'Replace did not wait/dispose every official step.'
    Check (($state.Calls[0].Arguments -join '|') -ceq "/quiet|/rootSuffix:Exp|/instanceIds:0123ABCD|/uninstall:$ExpectedIdentity") 'Uninstall changed scope or selected another identity.'
    Check (($state.Calls[1].Arguments -join '|') -ceq ('/quiet|/rootSuffix:Exp|/instanceIds:0123ABCD|"' + $arguments.VsixPath + '"')) 'Install lost Exp/instance scope or package-path quoting.'
    Check (($state.Calls[2].Arguments -join '|') -ceq '/RootSuffix|Exp|/UpdateConfiguration') 'Refresh targeted a non-Exp hive.'
    Check ($state.Calls[0].FilePath -eq (Join-Path $fixture 'VSIXInstaller.exe') -and $state.Calls[1].FilePath -eq $state.Calls[0].FilePath -and $state.Calls[2].FilePath -eq (Join-Path $fixture 'devenv.exe')) 'A step launched an unselected executable.'
    Check ($result.Count -eq 4 -and $result[-1].PackageVerified -and $result[-1].InstallationAttempted -and !$result[-1].RuntimeVerified) 'Official exits claimed runtime acceptance or lost the final receipt.'

    Reset-State
    & $HelperPath @arguments | Out-Null
    Check ($state.Calls.Count -eq 2 -and $state.Calls[0].Arguments[-1] -eq ('"' + $arguments.VsixPath + '"')) 'Install without Replace unexpectedly uninstalled an extension.'

    foreach ($step in 1..3) {
        Reset-State; $state.FailAt = $step; $failure = $null
        try { & $HelperPath @arguments -Replace | Out-Null } catch { $failure = $_.Exception.Message }
        Check ($null -ne $failure -and $failure.Contains('failed with exit code 7')) 'An official nonzero exit was hidden.'
        Check ($state.Calls.Count -eq $step -and $state.Waits -eq $step -and $state.Disposals -eq $step) 'Failed deployment started a later step or leaked its process handle.'
    }

    foreach ($suffix in @('/RootSuffix Exp', '/rootSuffix:Exp', '/RootSuffix "Exp"', '"/RootSuffix" "Exp"', '"/RootSuffix:Exp"')) {
        Reset-State; $state.Rows = @([pscustomobject]@{ ExecutablePath = Join-Path $fixture 'devenv.exe'; CommandLine = "devenv.exe $suffix"; ProcessId = 12345 }); $failure = $null
        try { & $HelperPath @arguments -Replace | Out-Null } catch { $failure = $_.Exception.Message }
        Check ($null -ne $failure -and $failure.StartsWith('Close the experimental Visual Studio process') -and $state.Calls.Count -eq 0) 'Running Exp was not refused before any mutation.'
    }
    Reset-State; $state.Rows = @([pscustomobject]@{ ExecutablePath = Join-Path $fixture 'devenv.exe'; CommandLine = 'devenv.exe example.slnx'; ProcessId = 12345 })
    & $HelperPath @arguments | Out-Null
    Check ($state.Calls.Count -eq 2) 'A readable main-instance process blocked Exp deployment.'

    Reset-State; $state.Rows = @([pscustomobject]@{ ExecutablePath = Join-Path $fixture 'devenv.exe'; CommandLine = $null; ProcessId = 12345 }); $failure = $null
    try { & $HelperPath @arguments | Out-Null } catch { $failure = $_.Exception.Message }
    Check ($null -ne $failure -and $failure.StartsWith('Cannot inspect the command line') -and $state.Calls.Count -eq 0) 'Unreadable instance state became safe-to-install.'

    Reset-State; $arguments.ExpectedIdentity = $ExpectedIdentity + '.other'; $failure = $null
    try { & $HelperPath @arguments -Replace | Out-Null } catch { $failure = $_.Exception.Message }
    Check ($null -ne $failure -and $failure.StartsWith('Verified package does not match') -and $state.Calls.Count -eq 0) 'A mismatched explicit identity reached uninstall/install.'
    $arguments.ExpectedIdentity = $ExpectedIdentity; $arguments.ExpectedVersion = '999.0.0'; $failure = $null
    try { & $HelperPath @arguments -Replace | Out-Null } catch { $failure = $_.Exception.Message }
    Check ($null -ne $failure -and $failure.StartsWith('Package identity/version mismatch') -and $state.Calls.Count -eq 0) 'An unverified package reached uninstall/install.'
    Write-Output ('PASS: {0} Exp deployment assertions; fake processes, real package guard, no installation.' -f $checks)
}
finally { if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force } }