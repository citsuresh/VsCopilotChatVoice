<#
Purpose: Automatically deliver NEW completed Copilot Chat replies, observed through UI Automation, to the
native Reader inbox of ONE Exp Visual Studio instance, so its Speaker/queue policies can read them aloud.
Source label: HEURISTIC UIA-observed completion (footer present, chat idle, hash settled over several polls).
This is NOT authoritative and NOT native completion proof; it is the approved external fallback and can misjudge
(a reply may be delivered early or missed). Replies are delivered Detailed-only.
Parameters: ExpPid (Exp devenv PID), BuildDirectory (holds the Reader.Tests.exe harness and Reader.exe),
PollSeconds, MaxReplies (0 = until timeout), TimeoutMinutes, LogPath, SelfTest (offline pure checks only).
Modifies: Sends one explicit-reply frame per new reply to that Exp instance's inbox over its named pipe, and
appends content-free lines (hash prefix, block count, result) to LogPath. No keys, clicks, focus changes, draft
edits, Send, microphone or retries. Reply text is never logged.
#>
[CmdletBinding()]
param(
    [int]$ExpPid,
    [string]$BuildDirectory,
    [ValidateRange(0.25, 30)][double]$PollSeconds = 0.5,
    [ValidateRange(0, 1000)][int]$MaxReplies = 0,
    [ValidateRange(1, 480)][int]$TimeoutMinutes = 120,
    [string]$LogPath = (Join-Path $env:TEMP 'vcv-auto-read.log'),
    [switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
$script:MaxBlocks = 60
$script:MaxBlockChars = 1200
$script:MaxFrameBytes = 60000

function Remove-InlineMarkup([string]$text) {
    $t = [regex]::Replace($text, '!?\[([^\]]*)\]\([^)]*\)', '$1')       # [label](url) -> label
    $t = [regex]::Replace($t, 'https?://\S+', 'a link')
    $t = $t -replace '\*\*|__', '' -replace '`', ''
    $t = [regex]::Replace($t, '(?<![\w*])\*(?!\s)([^*]+?)\*(?![\w*])', '$1')  # *emphasis* -> emphasis
    ([regex]::Replace($t, '\s+', ' ')).Trim()
}

function Split-LongText([string]$text) {
    if ($text.Length -le $script:MaxBlockChars) { return , $text }
    $parts = New-Object System.Collections.Generic.List[string]
    $current = ''
    foreach ($sentence in [regex]::Split($text, '(?<=[.!?])\s+')) {
        while ($sentence.Length -gt $script:MaxBlockChars) {
            if ($current) { $parts.Add($current); $current = '' }
            $cut = $sentence.LastIndexOf(' ', $script:MaxBlockChars - 1)
            if ($cut -lt 1) { $cut = $script:MaxBlockChars }
            $parts.Add($sentence.Substring(0, $cut).Trim()); $sentence = $sentence.Substring($cut).Trim()
        }
        if (-not $sentence) { continue }
        if ($current -and ($current.Length + 1 + $sentence.Length) -gt $script:MaxBlockChars) { $parts.Add($current); $current = $sentence }
        else { $current = if ($current) { "$current $sentence" } else { $sentence } }
    }
    if ($current) { $parts.Add($current) }
    , $parts.ToArray()
}

# Pure: Copilot markdown reply text -> Reader blocks (heading|paragraph|bullet|step). Code blocks are not read aloud.
function ConvertTo-ReplyBlocks([string]$Text) {
    $blocks = New-Object System.Collections.Generic.List[object]
    $paragraph = New-Object System.Collections.Generic.List[string]
    $inFence = $false; $fenceNoted = $false
    $add = {
        param([string]$kind, [string]$value, [int]$number)
        $clean = Remove-InlineMarkup $value
        if (-not $clean -or $clean -notmatch '\w') { return }
        foreach ($piece in (Split-LongText $clean)) {
            $block = [ordered]@{ id = 'b' + ($blocks.Count + 1); kind = $kind; text = $piece }
            if ($kind -eq 'step') { $block['number'] = [Math]::Max(1, $number) }
            $blocks.Add($block)
        }
    }
    $flush = { if ($paragraph.Count) { & $add 'paragraph' ($paragraph -join ' ') 0; $paragraph.Clear() } }
    foreach ($raw in ($Text -replace "`r`n", "`n" -replace "`r", "`n").Split("`n")) {
        $line = $raw.TrimEnd()
        if ($line -match '^\s*(```|~~~)') {
            & $flush
            if (-not $inFence -and -not $fenceNoted) { & $add 'paragraph' 'Code block omitted.' 0; $fenceNoted = $true }
            $inFence = -not $inFence; continue
        }
        if ($inFence) { continue }
        if (-not $line.Trim()) { & $flush; $fenceNoted = $false; continue }
        if ($line -match '^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$') { continue }   # table separator row
        if ($line -match '^\s*\|') { & $flush; & $add 'bullet' (($line.Trim().Trim('|') -split '\|' | ForEach-Object { $_.Trim() }) -join ', ') 0; continue }
        if ($line -match '^\s{0,3}#{1,6}\s+(.+)$') { & $flush; & $add 'heading' $Matches[1] 0; continue }
        if ($line -match '^\s*[-*+]\s+(.+)$') { & $flush; & $add 'bullet' $Matches[1] 0; continue }
        if ($line -match '^\s*(\d{1,3})[.)]\s+(.+)$') { & $flush; & $add 'step' $Matches[2] ([int]$Matches[1]); continue }
        $paragraph.Add($line.Trim())
    }
    & $flush
    if ($blocks.Count -gt $script:MaxBlocks) {
        $keep = $blocks.GetRange(0, $script:MaxBlocks - 1)
        $keep.Add([ordered]@{ id = 'b' + $script:MaxBlocks; kind = 'paragraph'; text = 'The rest of this reply is not read aloud.' })
        return , $keep.ToArray()
    }
    , $blocks.ToArray()
}

function Invoke-SelfTest {
    $failures = 0
    function Check([bool]$ok, [string]$name) { if (-not $ok) { $script:failures++; Write-Output "FAIL: $name" } }
    $sample = "# Title`n`nIntro **bold** line`ncontinues here with ``code`` and [a link](http://x.test/p).`n`n- first bullet`n- second *bullet*`n`n1. step one`n2. step two`n`n``````powershell`nRemove-Item C:\x`n```````n`n| a | b |`n|---|---|`n| 1 | 2 |`n`nDone."
    $b = ConvertTo-ReplyBlocks $sample
    Check ($b.Count -eq 10) "block count was $($b.Count)"
    Check ($b[0].kind -eq 'heading' -and $b[0].text -eq 'Title') 'heading'
    Check ($b[1].kind -eq 'paragraph' -and $b[1].text -eq 'Intro bold line continues here with code and a link.') "paragraph join/markup: $($b[1].text)"
    Check ($b[2].kind -eq 'bullet' -and $b[3].text -eq 'second bullet') 'bullets'
    Check ($b[4].kind -eq 'step' -and $b[4].number -eq 1 -and $b[5].number -eq 2) 'steps'
    Check ($b[6].text -eq 'Code block omitted.') 'code omitted once'
    Check (-not (($b | ForEach-Object { $_.text }) -join ' ' -match 'Remove-Item')) 'code text leaked'
    Check ($b[7].kind -eq 'bullet' -and $b[7].text -eq 'a, b' -and $b[8].text -eq '1, 2') 'table rows'
    Check ($b[9].text -eq 'Done.') 'trailing paragraph'
    Check ((@($b | ForEach-Object { $_.id } | Select-Object -Unique)).Count -eq $b.Count) 'ids unique'
    $long = ('Sentence number one is here. ' * 120)
    $lb = ConvertTo-ReplyBlocks $long
    Check ($lb.Count -ge 3 -and -not ($lb | Where-Object { $_.text.Length -gt $script:MaxBlockChars })) 'long text split within limit'
    $many = ConvertTo-ReplyBlocks ((1..200 | ForEach-Object { "Paragraph $_ text.`n" }) -join "`n")
    Check ($many.Count -eq $script:MaxBlocks -and $many[-1].text -like 'The rest*') 'block cap with notice'
    Check ((ConvertTo-ReplyBlocks "   `n`n").Count -eq 0) 'empty text yields no blocks'
    if ($failures) { Write-Output "FAIL: $failures self-test failure(s)"; exit 1 }
    Write-Output 'PASS: auto-read block conversion self-test, 12 checks; no UI, process or pipe used'
}

if ($SelfTest) { Invoke-SelfTest; return }

if (-not $ExpPid -or -not $BuildDirectory) { throw 'ExpPid and BuildDirectory are required.' }
$harness = Join-Path $BuildDirectory 'VsCopilotChatVoice.Reader.Tests.exe'
$readerExe = Join-Path $BuildDirectory 'VsCopilotChatVoice.Reader.exe'
foreach ($p in @($harness, $readerExe)) { if (-not (Test-Path -LiteralPath $p -PathType Leaf)) { throw "Required executable is missing: $p" } }
$here = $PSScriptRoot
$proc = Get-CimInstance Win32_Process -Filter "ProcessId=$ExpPid" -ErrorAction SilentlyContinue
if (-not $proc -or $proc.Name -ne 'devenv.exe' -or $proc.CommandLine -notmatch '(?i)/RootSuffix\s+"?Exp"?(\s|$)') {
    throw 'ExpPid must be a running devenv.exe started with /RootSuffix Exp.'
}
function Write-Log([string]$line) { Add-Content -LiteralPath $LogPath -Value ("{0:o} {1}" -f (Get-Date), $line) -Encoding UTF8 }
function Get-Hwnd { $p = Get-Process -Id $ExpPid -ErrorAction Stop; if ($p.MainWindowHandle -eq 0) { throw 'Exp has no main window yet.' }; '0x{0:X}' -f $p.MainWindowHandle.ToInt64() }

$OutputEncoding = New-Object System.Text.UTF8Encoding($false)
# Baseline: whatever reply is already complete is NOT read; only replies that appear after the watcher starts are.
# Wait (bounded) until the Exp window exists and exactly one chat is observable, so the launcher can start us early.
$baselineDeadline = (Get-Date).AddMinutes(10)
$base = $null
while ($true) {
    try {
        $hwnd = Get-Hwnd
        $sw = [Diagnostics.Stopwatch]::StartNew()
        $base = (& (Join-Path $here 'Read-ChatRepliesUia.ps1') -Hwnd $hwnd) | ConvertFrom-Json
        if ($base.Status -eq 'Observed') { Write-Log ('baseline inspectSeconds={0:N1} (one UIA poll; completion needs at least 2 polls + {1}s pause each)' -f $sw.Elapsed.TotalSeconds, $PollSeconds); break }
        Write-Output "Waiting for an observable Exp chat ($($base.Status): $($base.Reason))..."
    } catch { Write-Output "Waiting for the Exp window ($($_.Exception.Message))..." }
    if ((Get-Date) -gt $baselineDeadline) { throw 'No observable Exp chat within 10 minutes; open the Copilot chat in Exp and rerun.' }
    Start-Sleep -Seconds 5
}
$last = if ($base.LastReply) { [string]$base.LastReply.Sha256 } else { '' }
Write-Log "start pid=$ExpPid hwnd=$hwnd baseline=$($last.Substring(0, [Math]::Min(12, $last.Length))) source=heuristic-UIA"
Write-Output "Watching Exp $ExpPid for new completed replies (heuristic UIA completion, not authoritative; Detailed-only). Log: $LogPath"

$deadline = (Get-Date).AddMinutes($TimeoutMinutes)
$delivered = 0
while ((Get-Date) -lt $deadline -and ($MaxReplies -eq 0 -or $delivered -lt $MaxReplies)) {
    $hwnd = Get-Hwnd
    $wait = & (Join-Path $here 'Wait-ChatReplyUia.ps1') -Hwnd $hwnd -AfterSha256 $last -IncludeText -TimeoutSeconds 120 -PollSeconds $PollSeconds | ConvertFrom-Json
    if ($wait.Status -eq 'TimedOut') { continue }
    if ($wait.Status -ne 'Completed') { Write-Log "wait status=$($wait.Status) reason=$($wait.Reason)"; Write-Output "Stopped: $($wait.Status) - $($wait.Reason)"; break }
    $detected = Get-Date
    Write-Log "wait completed polls=$($wait.Polls) firstCompleteMs=$($wait.Observation.FirstCompleteMilliseconds)"
    $reply = $wait.Observation.LastReply
    $sha = [string]$reply.Sha256
    $last = $sha   # never re-offer this reply, whatever the delivery outcome (no automatic retry)
    $blocks = ConvertTo-ReplyBlocks ([string]$reply.Text)
    if ($blocks.Count -eq 0) { Write-Log "reply=$($sha.Substring(0,12)) skipped=NoReadableText"; continue }
    $metadataStarted = Get-Date
    $json = & $harness --metadata-inspect $ExpPid
    $metadataMs = [int]((Get-Date) - $metadataStarted).TotalMilliseconds
    if ($LASTEXITCODE -ne 0) { Write-Log "reply=$($sha.Substring(0,12)) result=MetadataFailed metadataMs=$metadataMs"; Write-Output 'Metadata inspection failed; reply not delivered.'; continue }
    $meta = $json | ConvertFrom-Json
    $target = if ($meta.targets.Count -eq 1) { $meta.targets[0] } else { $null }
    if ($meta.code -ne 'Ok' -or -not $target -or $target.status -ne 'Observed' -or $target.trusted -ne $true -or $target.responding -ne $false -or $target.readOnly -ne $false) {
        Write-Log "reply=$($sha.Substring(0,12)) result=NoEligibleTarget targets=$($meta.targets.Count)"; Write-Output 'No single eligible chat target; reply not delivered.'; continue
    }
    $request = [ordered]@{
        version = 1; requestId = [guid]::NewGuid().ToString(); clientPid = $PID
        instanceId = $meta.instanceId; sessionId = $target.sessionId; clientId = $target.clientId; epoch = $target.epoch
        replyId = 'uia-' + $sha.Substring(0, 32); completed = $true; detailed = $blocks; concise = $null
    }
    $frame = $request | ConvertTo-Json -Depth 8 -Compress
    if ([Text.Encoding]::UTF8.GetByteCount($frame) -gt $script:MaxFrameBytes) {
        $request.detailed = @($blocks[0..([Math]::Max(0, [int]($blocks.Count / 2) - 1))] + [ordered]@{ id = 'bx'; kind = 'paragraph'; text = 'The rest of this reply is not read aloud.' })
        $frame = $request | ConvertTo-Json -Depth 8 -Compress
    }
    $deliveryStarted = Get-Date
    $out = $frame | & $readerExe --deliver-native-reply $ExpPid 2>&1
    $deliveryMs = [int]((Get-Date) - $deliveryStarted).TotalMilliseconds
    $result = if ($LASTEXITCODE -eq 0) { ($out -join ' ') -replace '^Explicit reply:\s*(\w+).*', '$1' } else { 'DeliveryFailed' }
    Write-Log "reply=$($sha.Substring(0,12)) blocks=$($blocks.Count) result=$result waitPolls=$($wait.Polls) firstCompleteToSettledSeconds=$($wait.Observation.FirstCompleteSeconds) firstCompleteMs=$($wait.Observation.FirstCompleteMilliseconds) detectToDeliverSeconds=$([int]((Get-Date) - $detected).TotalSeconds) metadataMs=$metadataMs deliveryMs=$deliveryMs"
    Write-Output "Reply $($sha.Substring(0,8)): $result ($($blocks.Count) blocks)"
    if ($LASTEXITCODE -eq 0) { $delivered++ }
}
Write-Log "stop delivered=$delivered"
Write-Output "Watcher finished. Delivered $delivered."
