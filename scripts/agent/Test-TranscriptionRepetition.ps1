# Purpose: compare the built transcription runner's normal/short-clip modes with synthetic or opted-in recorded speech.
# Parameters: explicit capture assembly, engine/model, phrase/anchor, cases/margins, optional Record/RecordingSeconds/ReportPath.
# Modifies: creates/deletes exact owned WAVs in a private temporary directory; optionally creates a count-only report.
# Record requires approval and typing RECORD in an interactive console before opening the microphone. No playback, preferences, clipboard,
# deployment, engine/model changes or transcript output. Default synthetic mode never opens the microphone.
[CmdletBinding(SupportsShouldProcess = $true, DefaultParameterSetName = 'Synthetic')]
param(
    [Parameter(Mandatory = $true)][string]$CaptureAssemblyPath,
    [Parameter(Mandatory = $true)][string]$EnginePath,
    [Parameter(Mandatory = $true)][string]$ModelPath,
    [string]$Language = 'en',
    [string]$LeadingArguments = '-bs 8 -bo 8 -mc 0',
    [string]$Phrase = 'This is a recovery retry test.',
    [string]$Anchor = 'recovery',
    [Parameter(ParameterSetName = 'Synthetic')][ValidateRange(1, 10)][int[]]$SpokenRepetitions = @(1, 2, 3),
    [Parameter(ParameterSetName = 'Synthetic')][ValidateRange(0, 10000)][int[]]$TailSilenceMilliseconds = @(0, 2000),
    [ValidateRange(0, 30)][int[]]$FastMarginsSeconds = @(0, 3),
    [ValidateRange(1, 300)][int]$TimeoutSeconds = 120,
    [string]$TemporaryRoot = [IO.Path]::GetTempPath(),
    [Parameter(Mandatory = $true, ParameterSetName = 'Record')][switch]$Record,
    [Parameter(ParameterSetName = 'Record')][ValidateRange(3, 30)][int]$RecordingSeconds = 10,
    [string]$ReportPath
)

$ErrorActionPreference = 'Stop'
foreach ($path in @($CaptureAssemblyPath, $EnginePath, $ModelPath)) {
    if (-not [IO.Path]::IsPathRooted($path) -or -not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "An existing absolute file path is required: $path"
    }
}
if (-not [IO.Path]::IsPathRooted($TemporaryRoot) -or -not (Test-Path -LiteralPath $TemporaryRoot -PathType Container)) {
    throw 'TemporaryRoot must be an existing absolute directory.'
}
if ($ReportPath -and (-not [IO.Path]::IsPathRooted($ReportPath) -or (Test-Path -LiteralPath $ReportPath) -or
    -not (Test-Path -LiteralPath (Split-Path -Parent $ReportPath) -PathType Container))) {
    throw 'ReportPath must name a new absolute file in an existing directory.'
}
function Normalize-Words([string]$text) {
    return [regex]::Replace($text.ToLowerInvariant(), '[^\p{L}\p{Nd}]+', ' ').Trim()
}
$expectedPhrase = Normalize-Words $Phrase
$expectedAnchor = Normalize-Words $Anchor
if (-not $expectedPhrase -or -not $expectedAnchor) { throw 'Phrase and Anchor must contain words.' }
$anchorPattern = '(?<!\w)' + [regex]::Escape($expectedAnchor) + '(?!\w)'
if ([regex]::Matches($expectedPhrase, $anchorPattern).Count -ne 1) {
    throw 'Anchor must occur exactly once in Phrase.'
}
$phrasePattern = '(?<!\w)' + [regex]::Escape($expectedPhrase) + '(?!\w)'

Add-Type -AssemblyName System.Speech
[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path -Parent $CaptureAssemblyPath) 'NAudio.Core.dll')) | Out-Null
$assembly = [Reflection.Assembly]::LoadFrom($CaptureAssemblyPath)
$flags = [Reflection.BindingFlags]'Instance, Public, NonPublic'
$configurationType = $assembly.GetType('VsCopilotChatVoice.Transcription.EngineConfiguration', $true)
$runnerType = $assembly.GetType('VsCopilotChatVoice.Capture.TranscriptionRunner', $true)
$resultType = $assembly.GetType('VsCopilotChatVoice.Capture.TranscriptionResult', $true)
$leadingProperty = $configurationType.GetProperty('LeadingArguments', $flags)
$marginProperty = $configurationType.GetProperty('FastMarginSeconds', $flags)
$statusProperty = $resultType.GetProperty('Status', $flags)
$textProperty = $resultType.GetProperty('Text', $flags)
$runMethod = $runnerType.GetMethod('Run', $flags, $null, [type[]]@([string], [Threading.CancellationToken]), $null)
if ($null -eq $leadingProperty -or $null -eq $marginProperty -or $null -eq $statusProperty -or
    $null -eq $textProperty -or $null -eq $runMethod) {
    throw 'The supplied capture assembly does not expose the expected internal runner contract.'
}
if ($Record) {
    $ownershipType = $assembly.GetType('VsCopilotChatVoice.Gestures.RecordingOwnership', $true)
    $acquireMethod = $ownershipType.GetMethod('TryAcquire', $flags)
    $sourceType = $assembly.GetType('VsCopilotChatVoice.Capture.WaveInAudioSource', $true)
    $captureType = $assembly.GetType('VsCopilotChatVoice.Capture.CaptureSession', $true)
    if ($null -eq $acquireMethod) { throw 'The supplied assembly lacks the recording ownership contract.' }
    $SpokenRepetitions = @(1)
    $TailSilenceMilliseconds = @(0)
}
if (-not $PSCmdlet.ShouldProcess('Private temporary audio and the configured local engine',
    $(if ($Record) { 'Wait for user RECORD confirmation, record one short clip, compare modes, then delete audio' }
      else { 'Synthesize comparison cases, compare modes, then delete audio' }))) { return }
if ($Record -and ($Host.Name -ne 'ConsoleHost' -or [Console]::IsInputRedirected -or -not [Environment]::UserInteractive)) {
    throw 'Record mode requires an interactive PowerShell console with non-redirected input.'
}

$directory = Join-Path $TemporaryRoot ('vcv-transcription-repetition-' + [Guid]::NewGuid().ToString('N'))
if (Test-Path -LiteralPath $directory) { throw 'The owned synthetic-audio directory already exists.' }
[IO.Directory]::CreateDirectory($directory) | Out-Null
$ownedFiles = New-Object 'System.Collections.Generic.List[string]'
$comparisonResults = New-Object 'System.Collections.Generic.List[object]'
try {
    foreach ($repetitions in $SpokenRepetitions) {
        foreach ($silence in $TailSilenceMilliseconds) {
            $wave = Join-Path $directory ([Guid]::NewGuid().ToString('N') + '.wav')
            $ownedFiles.Add($wave)
            if ($Record) {
                Write-Host 'Microphone is OFF. Stop any Reader audio before continuing.'
                Write-Host "When RECORDING appears, say this once: $Phrase"
                Write-Host 'The same clip will be compared locally and deleted; do not close this console during capture/comparison.'
                if ((Read-Host 'Type RECORD to start; anything else cancels') -cne 'RECORD') {
                    throw 'Recording cancelled before opening the microphone.'
                }
                $ownership = [Activator]::CreateInstance($ownershipType, $flags, $null, [object[]]@($null),
                    [Globalization.CultureInfo]::InvariantCulture)
                $source = $session = $null
                try {
                    if ($acquireMethod.Invoke($ownership, @()).ToString() -eq 'Busy') {
                        throw 'Another recorder owns the microphone; no recording was started.'
                    }
                    $source = [Activator]::CreateInstance($sourceType)
                    $session = [Activator]::CreateInstance($captureType, [object[]]@($source, [string]$wave,
                        [TimeSpan]::FromSeconds($RecordingSeconds), [int]($RecordingSeconds * 32000)))
                    $session.Start()
                    $announced = $false
                    while (-not $session.Completion.IsCompleted) {
                        if (-not $announced -and $session.State.ToString() -eq 'Recording') {
                            Write-Host 'RECORDING - speak once, then stay quiet. Capture stops automatically.'
                            $announced = $true
                        }
                        Start-Sleep -Milliseconds 50
                    }
                    $captured = $session.Completion.GetAwaiter().GetResult()
                    if ($captured.Bytes -le 0) { throw 'The recording contained no audio samples.' }
                }
                finally {
                    if ($null -ne $session) { $session.Dispose() }
                    elseif ($null -ne $source) { $source.Dispose() }
                    $ownership.Dispose()
                }
                Write-Host 'Microphone is OFF. Comparing the same recording locally; no playback.'
            }
            else {
                $synthesizer = New-Object System.Speech.Synthesis.SpeechSynthesizer
                try {
                    $format = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(16000,
                        [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
                    $synthesizer.SetOutputToWaveFile($wave, $format)
                    $prompt = New-Object System.Speech.Synthesis.PromptBuilder
                    for ($i = 0; $i -lt $repetitions; $i++) {
                        $prompt.AppendText($Phrase)
                        if ($i + 1 -lt $repetitions) { $prompt.AppendBreak([TimeSpan]::FromMilliseconds(250)) }
                    }
                    $synthesizer.Speak($prompt)
                }
                finally { $synthesizer.Dispose() }
            }

            $reader = New-Object NAudio.Wave.WaveFileReader([string]$wave)
            try {
                $originalBytes = $reader.Length
                if ($reader.WaveFormat.SampleRate -ne 16000 -or $reader.WaveFormat.BitsPerSample -ne 16 -or
                    $reader.WaveFormat.Channels -ne 1) { throw 'Synthetic audio must be 16 kHz mono PCM16.' }
                if ($silence -gt 0) {
                    $paddedWave = Join-Path $directory ([Guid]::NewGuid().ToString('N') + '.wav')
                    $ownedFiles.Add($paddedWave)
                    $writer = New-Object NAudio.Wave.WaveFileWriter([string]$paddedWave, $reader.WaveFormat)
                    try {
                        $reader.CopyTo($writer)
                        $paddingBytes = [int]($reader.WaveFormat.AverageBytesPerSecond * $silence / 1000)
                        $padding = New-Object byte[] $paddingBytes
                        $writer.Write($padding, 0, $padding.Length)
                    }
                    finally { $writer.Dispose() }
                    $wave = $paddedWave
                }
            }
            finally { $reader.Dispose() }
            $reader = New-Object NAudio.Wave.WaveFileReader([string]$wave)
            try {
                $expectedBytes = $originalBytes + [int](32000 * $silence / 1000)
                if ($reader.Length -ne $expectedBytes) { throw 'Synthetic trailing-silence length did not match the requested case.' }
                $seconds = $reader.TotalTime.TotalSeconds
            }
            finally { $reader.Dispose() }
            foreach ($margin in $FastMarginsSeconds) {
                $configuration = [Activator]::CreateInstance($configurationType, $flags, $null,
                    [object[]]@($EnginePath, $ModelPath, $Language), [Globalization.CultureInfo]::InvariantCulture)
                $leadingProperty.SetValue($configuration, $LeadingArguments)
                $marginProperty.SetValue($configuration, $margin)
                $runner = [Activator]::CreateInstance($runnerType, $flags, $null,
                    [object[]]@($configuration, [TimeSpan]::FromSeconds($TimeoutSeconds), [int]65536),
                    [Globalization.CultureInfo]::InvariantCulture)
                $result = $runMethod.Invoke($runner, [object[]]@([string]$wave, [Threading.CancellationToken]::None))
                $status = $statusProperty.GetValue($result).ToString()
                if ($status -ne 'Succeeded') { throw "Transcription comparison failed: $status (repetitions=$repetitions, silence=$silence, margin=$margin)." }
                $text = $textProperty.GetValue($result)
                $words = Normalize-Words $text
                $expected = ((1..$repetitions | ForEach-Object { $expectedPhrase }) -join ' ')
                $row = [pscustomobject]@{
                    SpokenRepetitions = $repetitions
                    TailSilenceMilliseconds = $silence
                    AudioSeconds = [Math]::Round($seconds, 2)
                    FastMarginSeconds = $margin
                    PhraseOccurrences = [regex]::Matches($words, $phrasePattern).Count
                    AnchorOccurrences = [regex]::Matches($words, $anchorPattern).Count
                    ExactWords = $words -ceq $expected
                    Characters = $text.Length
                }
                $comparisonResults.Add($row)
                $row
                $text = $words = $result = $null
            }
        }
    }
}
finally {
    foreach ($file in $ownedFiles) {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file -ErrorAction Stop }
    }
    [IO.Directory]::Delete($directory, $false)
}
if ($ReportPath) {
    New-Item -ItemType File -Path $ReportPath -Value ($comparisonResults.ToArray() | ConvertTo-Json -Depth 3) -ErrorAction Stop | Out-Null
}
