<#
Purpose: Compare two caller-selected, same-size screenshots using exact local ARGB pixels.
Parameters: BeforePath, AfterPath and InteriorMargin (pixels excluded from each interior edge).
Access: Read-only; emits dimensions/counts/fractions, not image content. No UI or file changes.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$BeforePath,
    [Parameter(Mandatory = $true)][string]$AfterPath,
    [ValidateRange(0, 32767)][int]$InteriorMargin = 0
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$before = New-Object Drawing.Bitmap (Resolve-Path -LiteralPath $BeforePath).Path
try {
    $after = New-Object Drawing.Bitmap (Resolve-Path -LiteralPath $AfterPath).Path
    try {
        if ($before.Width -ne $after.Width -or $before.Height -ne $after.Height) {
            throw 'Screenshot dimensions must match.'
        }
        if (2 * $InteriorMargin -ge $before.Width -or 2 * $InteriorMargin -ge $before.Height) {
            throw 'InteriorMargin must leave a nonempty interior.'
        }
        [long]$changed = 0
        [long]$interiorChanged = 0
        for ($y = 0; $y -lt $before.Height; $y++) {
            for ($x = 0; $x -lt $before.Width; $x++) {
                if ($before.GetPixel($x, $y).ToArgb() -ne $after.GetPixel($x, $y).ToArgb()) {
                    $changed++
                    if ($x -ge $InteriorMargin -and $y -ge $InteriorMargin -and
                        $x -lt $before.Width - $InteriorMargin -and $y -lt $before.Height - $InteriorMargin) {
                        $interiorChanged++
                    }
                }
            }
        }
        [long]$total = [long]$before.Width * $before.Height
        [long]$interiorTotal = [long]($before.Width - 2 * $InteriorMargin) * ($before.Height - 2 * $InteriorMargin)
        [pscustomobject]@{
            Width = $before.Width
            Height = $before.Height
            TotalPixels = $total
            ChangedPixels = $changed
            ChangedFraction = $changed / [double]$total
            InteriorPixels = $interiorTotal
            InteriorChangedPixels = $interiorChanged
            InteriorChangedFraction = $interiorChanged / [double]$interiorTotal
        }
    }
    finally { $after.Dispose() }
}
finally { $before.Dispose() }