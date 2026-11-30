<#
Purpose: Set (or remove with -Remove) the opt-in environment variables of the Debug build for the CURRENT USER, once, so a Visual Studio started
normally (Start menu, taskbar, a solution file) has the voice features available. Together with the controller shipped in the extension, no launch
script is needed afterwards.
Variables (all prefixed VSCOPILOTCHATVOICE_, none affects another program): MAIN_VS, READER_PREVIEW, EXPLICIT_REPLIES, METADATA_POC, INPUT_CAPTURE.
Modifies: Only those five per-user variables (HKCU\Environment). Nothing machine-wide, no settings file, no Visual Studio process. A running program
keeps the environment it started with, so Visual Studio must be started again afterwards. They also apply to the experimental instance.
Use -WhatIf to see what would change. -Remove deletes exactly these five variables.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
param([switch]$Remove)

$ErrorActionPreference = 'Stop'
$names = 'VSCOPILOTCHATVOICE_MAIN_VS', 'VSCOPILOTCHATVOICE_READER_PREVIEW', 'VSCOPILOTCHATVOICE_EXPLICIT_REPLIES',
    'VSCOPILOTCHATVOICE_METADATA_POC', 'VSCOPILOTCHATVOICE_INPUT_CAPTURE'
foreach ($name in $names) {
    $current = [Environment]::GetEnvironmentVariable($name, 'User')
    $target = if ($Remove) { $null } else { '1' }
    if ($current -eq $target) { Write-Output "$name already $(if ($Remove) { 'unset' } else { '1' })"; continue }
    if ($PSCmdlet.ShouldProcess("user environment variable $name", $(if ($Remove) { 'remove' } else { 'set to 1' }))) {
        [Environment]::SetEnvironmentVariable($name, $target, 'User')
        Write-Output "$name $(if ($Remove) { 'removed' } else { 'set to 1' })"
    }
}
Write-Output 'Start Visual Studio again for the change to take effect.'
