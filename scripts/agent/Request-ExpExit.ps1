<#
Purpose: Count unsaved documents, or gracefully close one explicitly verified Experimental Visual Studio.
Parameters: TargetProcessId, ExpectedStart (yyyy-MM-dd HH:mm:ss.fff), IdeDirectory, Close, ExitWaitSeconds.
Access: Read-only by default. Close requests File/Exit through that PID's exact ROT entry only when all documents are saved.
Never saves documents, closes a main instance, stops debugging, kills processes, installs or changes preferences.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [Parameter(Mandatory = $true)][ValidateRange(1, 2147483647)][int]$TargetProcessId,
    [Parameter(Mandatory = $true)][string]$ExpectedStart,
    [Parameter(Mandatory = $true)][string]$IdeDirectory,
    [switch]$Close,
    [ValidateRange(1, 120)][int]$ExitWaitSeconds = 30
)

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -eq 'Core') { throw 'This helper requires Windows PowerShell on .NET Framework.' }
$ide = (Resolve-Path -LiteralPath $IdeDirectory).Path
$devenv = Join-Path $ide 'devenv.exe'
$process = Get-Process -Id $TargetProcessId
if ($process.StartTime.ToString('yyyy-MM-dd HH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture) -cne $ExpectedStart) {
    throw 'Target PID/start time does not match the approved Experimental instance.'
}
$native = Get-CimInstance Win32_Process -Filter "ProcessId=$TargetProcessId"
if ($native.ExecutablePath -ine $devenv -or
    $native.CommandLine -notmatch '(?i)(?:^|\s)"?[/\-]RootSuffix"?(?::|\s+)"?Exp"?(?:\s|$)') {
    throw 'Target is not the explicitly selected IDE executable with RootSuffix Exp.'
}
$interop = Join-Path $ide 'PublicAssemblies\Microsoft.VisualStudio.Interop.dll'
Add-Type -Path $interop
if (-not ('VcvExpExit.Native' -as [type])) {
    Add-Type -ReferencedAssemblies $interop -TypeDefinition @'
using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using EnvDTE;
namespace VcvExpExit
{
    public static class Native
    {
        public static int Inspect(int pid, bool close)
        {
            object[] args = { (uint)0, null };
            typeof(Marshal).GetMethod("CreateBindCtx", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, args);
            var context = (IBindCtx)args[1];
            IRunningObjectTable rot;
            context.GetRunningObjectTable(out rot);
            IEnumMoniker iterator;
            rot.EnumRunning(out iterator);
            var monikers = new IMoniker[1];
            while (iterator.Next(1, monikers, IntPtr.Zero) == 0)
            {
                string name;
                monikers[0].GetDisplayName(context, null, out name);
                if (name != "!VisualStudio.DTE.18.0:" + pid) continue;
                object instance;
                rot.GetObject(monikers[0], out instance);
                var dte = (DTE)instance;
                int unsaved = 0;
                for (int i = 1; i <= dte.Documents.Count; i++)
                    if (!dte.Documents.Item(i).Saved) unsaved++;
                if (close)
                {
                    if (unsaved != 0) throw new InvalidOperationException("Experimental instance has unsaved documents; no exit requested.");
                    dte.Quit();
                }
                return unsaved;
            }
            throw new InvalidOperationException("The exact Experimental instance ROT entry is unavailable.");
        }
    }
}
'@
}
$unsaved = [VcvExpExit.Native]::Inspect($TargetProcessId, $false)
$requested = $false
if ($Close -and $unsaved -ne 0) { throw 'Experimental instance has unsaved documents; no exit requested.' }
if ($Close -and $PSCmdlet.ShouldProcess("Experimental Visual Studio PID $TargetProcessId", 'Request graceful exit after rechecking saved documents')) {
    [void][VcvExpExit.Native]::Inspect($TargetProcessId, $true)
    $requested = $true
    if (-not $process.WaitForExit($ExitWaitSeconds * 1000)) {
        throw 'Graceful exit was requested but the target is still running; no process was killed and deployment must not proceed.'
    }
}
[pscustomobject]@{ ExpPid = $TargetProcessId; UnsavedDocuments = $unsaved; ExitRequested = $requested; Exited = $process.HasExited }