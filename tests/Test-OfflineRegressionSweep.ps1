<#
Purpose: Verify actual serial-runner stderr, exit-code and PASS-summary handling with a fake executable.
Parameters: BinaryDirectory (isolated output), SweepPath (existing runner).
Modifies: Creates and removes one owned fake-executable fixture directory; no live UI, audio or preferences.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BinaryDirectory,
    [string]$SweepPath
)
$ErrorActionPreference = 'Stop'
if (!$SweepPath) { $SweepPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'scripts\agent\Invoke-OfflineRegressionSweep.ps1' }
$directory = (Resolve-Path -LiteralPath $BinaryDirectory).Path
$fixture = Join-Path $directory ('.offline-sweep-fixture-' + [Guid]::NewGuid().ToString('N'))
$checks = 0
function Check([bool]$condition, [string]$reason) {
    $script:checks++
    if (!$condition) { throw $reason }
}
try {
    [IO.Directory]::CreateDirectory($fixture) | Out-Null
    $source = @'
using System;
using System.IO;
public static class OfflineSweepFixture
{
    public static int Main(string[] args)
    {
        if (args.Length != 2) return 2;
        string mode = File.ReadAllText(args[1]);
        Console.Error.WriteLine("Expected offline diagnostic.");
        if (mode == "missing") { Console.WriteLine("Finished without a summary."); return 0; }
        Console.WriteLine("PASS: 1 collector assertions.");
        if (mode == "multiple") Console.WriteLine("PASS: 2 collector assertions.");
        return mode == "nonzero" ? 7 : 0;
    }
}
'@
    Add-Type -TypeDefinition $source -OutputAssembly (Join-Path $fixture 'VsCopilotChatVoice.Reader.Tests.exe') -OutputType ConsoleApplication
    $modePath = Join-Path $fixture 'VsCopilotChatVoice.VisualStudio.dll'
    foreach ($mode in @('success', 'nonzero', 'missing', 'multiple')) {
        [IO.File]::WriteAllText($modePath, $mode)
        $failure = $null
        $output = @()
        try { $output = @(& $SweepPath -BinaryDirectory $fixture -Routes '--error-boundaries-probe' 6>&1) }
        catch { $failure = $_.Exception.Message }
        if ($mode -eq 'success') {
            Check ($null -eq $failure) 'Successful stderr-bearing fake route was rejected.'
            $rows = @($output | Where-Object { $_.PSObject.Properties['Route'] })
            Check ($rows.Count -eq 1 -and $rows[0].Assertions -eq 1) 'Successful fake route lost its assertion receipt.'
            Check (@($output | Where-Object { $_.ToString().Contains('Expected offline diagnostic.') }).Count -gt 0) 'Native stderr was hidden.'
        }
        elseif ($mode -eq 'nonzero') {
            Check ($null -ne $failure -and $failure.StartsWith('Offline route failed (7):')) 'A nonzero route with a PASS summary became success.'
        }
        else {
            Check ($null -ne $failure -and $failure.StartsWith('Missing or ambiguous assertion summary:')) 'Missing or duplicate PASS summaries became success.'
        }
    }
    Write-Output ('PASS: {0} offline-sweep assertions.' -f $checks)
}
finally {
    if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force }
}