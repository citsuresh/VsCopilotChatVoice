<#
Purpose: Read a caller-selected screenshot with installed, offline Windows OCR.
Parameters: ImagePath, LanguageTag (default en-US), and optional WordBounds.
WordBounds returns word records with line text and image-pixel rectangles, not screen coordinates.
Read-only: No file/settings modification, downloads or installation. Output can be sensitive.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][ValidateNotNullOrEmpty()][string]$ImagePath,
    [ValidateNotNullOrEmpty()][string]$LanguageTag = 'en-US',
    [switch]$WordBounds
)

$ErrorActionPreference = 'Stop'
$path = (Resolve-Path -LiteralPath $ImagePath).Path
if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw 'ImagePath must identify an existing file.' }
Add-Type -AssemblyName System.Runtime.WindowsRuntime
$asTask = [System.WindowsRuntimeSystemExtensions].GetMethods() | Where-Object {
    $_.Name -eq 'AsTask' -and $_.IsGenericMethod -and $_.GetParameters().Count -eq 1 -and
    $_.GetParameters()[0].ParameterType.Name -eq 'IAsyncOperation`1'
} | Select-Object -First 1
if ($null -eq $asTask) { throw 'The Windows Runtime asynchronous adapter is unavailable.' }

function Wait-ImageOperation($Operation, [Type]$ResultType) {
    $task = $asTask.MakeGenericMethod($ResultType).Invoke($null, @($Operation))
    $task.GetAwaiter().GetResult()
}

$language = [Windows.Globalization.Language,Windows.Globalization,ContentType=WindowsRuntime]::new($LanguageTag)
$engine = [Windows.Media.Ocr.OcrEngine,Windows.Foundation,ContentType=WindowsRuntime]::TryCreateFromLanguage($language)
if ($null -eq $engine) { throw "No installed Windows OCR recognizer supports $LanguageTag. No download was attempted." }
$file = Wait-ImageOperation ([Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime]::GetFileFromPathAsync($path)) `
    ([Windows.Storage.StorageFile,Windows.Storage,ContentType=WindowsRuntime])
$stream = Wait-ImageOperation ($file.OpenAsync([Windows.Storage.FileAccessMode]::Read)) `
    ([Windows.Storage.Streams.IRandomAccessStream,Windows.Storage.Streams,ContentType=WindowsRuntime])
$bitmap = $null
try {
    $decoder = Wait-ImageOperation ([Windows.Graphics.Imaging.BitmapDecoder,Windows.Foundation,ContentType=WindowsRuntime]::CreateAsync($stream)) `
        ([Windows.Graphics.Imaging.BitmapDecoder,Windows.Foundation,ContentType=WindowsRuntime])
    $bitmap = Wait-ImageOperation ($decoder.GetSoftwareBitmapAsync([Windows.Graphics.Imaging.BitmapPixelFormat]::Bgra8,
        [Windows.Graphics.Imaging.BitmapAlphaMode]::Premultiplied)) `
        ([Windows.Graphics.Imaging.SoftwareBitmap,Windows.Foundation,ContentType=WindowsRuntime])
    if ($bitmap.PixelWidth -gt [Windows.Media.Ocr.OcrEngine]::MaxImageDimension -or
        $bitmap.PixelHeight -gt [Windows.Media.Ocr.OcrEngine]::MaxImageDimension) {
        throw 'Image exceeds the installed OCR size limit; crop it before calling this script.'
    }
    $result = Wait-ImageOperation ($engine.RecognizeAsync($bitmap)) `
        ([Windows.Media.Ocr.OcrResult,Windows.Foundation,ContentType=WindowsRuntime])
    if ($WordBounds) {
        foreach ($line in $result.Lines) {
            foreach ($word in $line.Words) {
                $bounds = $word.BoundingRect
                [pscustomobject]@{
                    LineText = $line.Text
                    Text = $word.Text
                    X = $bounds.X
                    Y = $bounds.Y
                    Width = $bounds.Width
                    Height = $bounds.Height
                }
            }
        }
    }
    else { $result.Text }
}
finally {
    if ($null -ne $bitmap) { $bitmap.Dispose() }
    $stream.Dispose()
}