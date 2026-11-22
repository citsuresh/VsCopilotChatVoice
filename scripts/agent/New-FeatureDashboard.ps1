<#
.SYNOPSIS
Builds a progress dashboard from docs\FEATURE_CHECKLIST.md.

.DESCRIPTION
Reads the checklist (phase headings are "## ..." lines, items are "- [x]" done, "- [~]" in progress, "- [!]" blocked or "- [ ]" open lines) and writes
  - a self-contained HTML page (one small inline script for auto refresh, no network; light/dark aware) and
  - a Markdown page with text progress bars that Visual Studio's Markdown preview can render.
The checklist stays the single source of truth; regenerate after every checklist change. The generated files are derived
and may be deleted at any time. Item text is HTML-encoded; nothing outside the checklist is read.

.PARAMETER ChecklistPath  Checklist to read. Default: docs\FEATURE_CHECKLIST.md next to this script's repo root.
.PARAMETER HtmlPath       HTML output. Default: docs\feature-dashboard.html. Pass '' to skip.
.PARAMETER MarkdownPath   Markdown output. Default: docs\FEATURE_DASHBOARD.md. Pass '' to skip.

.PARAMETER NoChecklistHeader  Do not rewrite the checklist's "**Progress:**" line (by default it is kept equal to the computed totals).

.NOTES
Modifies the two output files and the checklist's Progress line only. Windows PowerShell 5.1 compatible.
#>
[CmdletBinding()]
param(
    [string]$ChecklistPath,
    [string]$HtmlPath,
    [string]$MarkdownPath,
    [switch]$NoChecklistHeader
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
if (-not $PSBoundParameters.ContainsKey('ChecklistPath')) { $ChecklistPath = Join-Path $root 'docs\FEATURE_CHECKLIST.md' }
if (-not $PSBoundParameters.ContainsKey('HtmlPath')) { $HtmlPath = Join-Path $root 'docs\feature-dashboard.html' }
if (-not $PSBoundParameters.ContainsKey('MarkdownPath')) { $MarkdownPath = Join-Path $root 'docs\FEATURE_DASHBOARD.md' }

$utf8 = New-Object Text.UTF8Encoding($false)
$lines = [IO.File]::ReadAllText($ChecklistPath, $utf8) -split "`r?`n"

$phases = New-Object Collections.Generic.List[object]
$current = $null
foreach ($line in $lines) {
    if ($line -match '^## (.+)$') {
        $current = [pscustomobject]@{ Title = $Matches[1].Trim(); Items = New-Object Collections.Generic.List[object] }
        $phases.Add($current)
    }
    elseif ($current -and $line -match '^- \[( |x|X|~|!)\] (.+)$') {
        $mark = $Matches[1]; $current.Items.Add([pscustomobject]@{ Done = ($mark -eq 'x' -or $mark -eq 'X'); Active = ($mark -eq '~'); Blocked = ($mark -eq '!'); Index = $current.Items.Count; Text = $Matches[2].Trim() })
    }
}
if ($phases.Count -eq 0) { throw "No phases found in $ChecklistPath" }

$totalDone = 0; $totalAll = 0; $totalActive = 0; $totalBlocked = 0
foreach ($p in $phases) {
    $d = @($p.Items | Where-Object { $_.Done }).Count
    $p | Add-Member -NotePropertyName Done -NotePropertyValue $d
    $p | Add-Member -NotePropertyName Active -NotePropertyValue @($p.Items | Where-Object { $_.Active }).Count
    $p | Add-Member -NotePropertyName Blocked -NotePropertyValue @($p.Items | Where-Object { $_.Blocked }).Count
    $p | Add-Member -NotePropertyName Total -NotePropertyValue $p.Items.Count
    $totalDone += $d; $totalAll += $p.Items.Count; $totalActive += $p.Active; $totalBlocked += $p.Blocked
}
$activePhases = @($phases | Where-Object { $_.Active -gt 0 })
$blockedPhases = @($phases | Where-Object { $_.Blocked -gt 0 })
$blockedTags = if ($blockedPhases.Count -gt 0) { ' (' + ((@($blockedPhases | ForEach-Object { $_.Title -replace ' - .*$', '' })) -join ', ') + ')' } else { '' }
$activeTags = if ($activePhases.Count -gt 0) { ' (' + ((@($activePhases | ForEach-Object { $_.Title -replace ' - .*$', '' })) -join ', ') + ')' } else { '' }
function Get-Percent([int]$done, [int]$total) { if ($total -eq 0) { 0 } else { [int][Math]::Floor(100.0 * $done / $total) } }
$overall = Get-Percent $totalDone $totalAll
$activePct = Get-Percent $totalActive $totalAll
$blockedPct = Get-Percent $totalBlocked $totalAll
$stamp = (Get-Date).ToString('yyyy-MM-dd HH:mm')

function Encode([string]$text) {
    $e = [Net.WebUtility]::HtmlEncode($text)
    [regex]::Replace($e, '`([^`]+)`', '<code>$1</code>')
}

if ($HtmlPath) {
    $sb = New-Object Text.StringBuilder
    [void]$sb.AppendLine('<!DOCTYPE html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">')
    [void]$sb.AppendLine('<title>VsCopilotChatVoice feature progress</title><style>')
    [void]$sb.AppendLine(':root{color-scheme:light dark;--bg:#f5f6fa;--fg:#1f2330;--muted:#6b7080;--card:#fff;--line:#e3e5ee;--track:#e3e5ee;--done:#2e7d32;--active:#1976d2;--blocked:#d32f2f;--glow:rgba(25,118,210,.55);--open:#9aa0ae;--shadow:0 1px 3px rgba(20,24,40,.08),0 4px 14px rgba(20,24,40,.06)}')
    [void]$sb.AppendLine('@media (prefers-color-scheme:dark){:root{--bg:#16171b;--fg:#e8e9ee;--muted:#9a9fae;--card:#22242a;--line:#32353d;--track:#34373f;--done:#66bb6a;--active:#64b5f6;--blocked:#ef5350;--glow:rgba(100,181,246,.6);--open:#7b8090;--shadow:0 1px 3px rgba(0,0,0,.4)}}')
    [void]$sb.AppendLine('*{box-sizing:border-box}body{background:var(--bg);color:var(--fg);font:14px/1.5 "Segoe UI",system-ui,sans-serif;margin:0;padding:28px 20px}.wrap{max-width:1040px;margin:0 auto}')
    [void]$sb.AppendLine('.hero{background:linear-gradient(120deg,#3f51b5,#1976d2 60%,#26a69a);color:#fff;border-radius:14px;padding:22px 26px;box-shadow:var(--shadow)}')
    [void]$sb.AppendLine('.hero h1{margin:0;font-size:24px;font-weight:600}.hero .sub{opacity:.85;font-size:12px;margin-top:4px}')
    [void]$sb.AppendLine('.legend{display:flex;flex-wrap:wrap;gap:16px;margin-top:12px;font-size:12px}.legend span{display:inline-flex;align-items:center;gap:6px}')
    [void]$sb.AppendLine('.sw{width:10px;height:10px;border-radius:50%;display:inline-block}.sw.d{background:#81c784}.sw.a{background:#64b5f6;animation:flash 1.2s ease-in-out infinite}.sw.o{background:rgba(255,255,255,.55)}.sw.b{background:#ef5350}')
    [void]$sb.AppendLine('.stats{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin:16px 0}')
    [void]$sb.AppendLine('.tile{background:var(--card);border:1px solid var(--line);border-radius:12px;padding:14px 16px;box-shadow:var(--shadow)}')
    [void]$sb.AppendLine('.tile .n{font-size:30px;font-weight:600;line-height:1.1}.tile .l{color:var(--muted);font-size:12px;margin-top:2px}')
    [void]$sb.AppendLine('.tile.d .n{color:var(--done)}.tile.a .n{color:var(--active)}.tile.o .n{color:var(--open)}.tile.b .n{color:var(--blocked)}.tile.b.z .n{color:var(--open)}.tile.ring{display:flex;align-items:center;gap:14px}')
    [void]$sb.AppendLine('.ring-c{width:84px;height:84px;border-radius:50%;flex:none;display:grid;place-items:center;background:conic-gradient(var(--done) 0 var(--p1),var(--active) var(--p1) var(--p2),var(--blocked) var(--p2) var(--p3),var(--track) var(--p3) 100%)}')
    [void]$sb.AppendLine('.ring-c b{width:62px;height:62px;border-radius:50%;background:var(--card);display:grid;place-items:center;font-size:19px}')
    [void]$sb.AppendLine('.card{background:var(--card);border:1px solid var(--line);border-radius:12px;padding:14px 18px;margin:12px 0;box-shadow:var(--shadow)}')
    [void]$sb.AppendLine('.bar{display:flex;height:12px;background:var(--track);border-radius:6px;overflow:hidden;margin:8px 0}.bar.big{height:18px;border-radius:9px}')
    [void]$sb.AppendLine('.bar>span{display:block;height:100%}.bar>.d{background:var(--done)}.bar>.a{background:var(--active)}.bar>.b{background:var(--blocked)}')
    [void]$sb.AppendLine('@keyframes flash{0%,100%{opacity:1}50%{opacity:.3}}@keyframes ping{0%{box-shadow:0 0 0 0 var(--glow)}70%{box-shadow:0 0 0 9px transparent}100%{box-shadow:0 0 0 0 transparent}}')
    [void]$sb.AppendLine('.flash{animation:flash 1.2s ease-in-out infinite}.dot{display:inline-block;width:10px;height:10px;border-radius:50%;background:var(--active);margin-right:6px;vertical-align:middle;animation:ping 1.4s ease-out infinite,flash 1.2s ease-in-out infinite}')
    [void]$sb.AppendLine('.act{border-left:5px solid var(--active)}.act h2{font-size:15px;margin:0 0 6px;color:var(--active)}.act li{background:rgba(25,118,210,.09);border-radius:6px;margin:4px 0;padding:6px 10px 6px 32px}.act li.a:before{left:12px;top:7px}')
    [void]$sb.AppendLine('.blk{border-left:5px solid var(--blocked)}.blk h2{font-size:15px;margin:0 0 6px;color:var(--blocked)}.blk li{background:rgba(211,47,47,.09);border-radius:6px;margin:4px 0;padding:6px 10px 6px 32px}.blk li.b:before{left:12px;top:7px}')
    [void]$sb.AppendLine('.phase{border-left:5px solid var(--line)}.phase.c{border-left-color:var(--done)}.phase.p{border-left-color:var(--active)}.phase.b{border-left-color:var(--blocked)}')
    [void]$sb.AppendLine('.row{display:flex;align-items:center;justify-content:space-between;gap:12px;flex-wrap:wrap}.pt{font-weight:600;font-size:15px}.pt small{color:var(--muted);font-weight:400;margin-left:6px}')
    [void]$sb.AppendLine('.badge{font-size:11px;font-weight:600;padding:2px 9px;border-radius:10px;color:#fff;background:var(--open);margin-right:8px}.badge.c{background:var(--done)}.badge.p{background:var(--active)}.badge.b{background:var(--blocked)}')
    [void]$sb.AppendLine('.cnt{color:var(--muted);font-size:12px;font-variant-numeric:tabular-nums}details{margin-top:4px}summary{cursor:pointer;color:var(--muted);font-size:12px}')
    [void]$sb.AppendLine('ul{list-style:none;padding:0;margin:6px 0}li{padding:3px 0 3px 24px;position:relative}li:before{position:absolute;left:2px;top:3px}')
    [void]$sb.AppendLine('li.d:before{content:"\2714";color:var(--done)}li.o:before{content:"\25CB";color:var(--open)}li.a{font-weight:600}li.a:before{content:"\25CF";color:var(--active);animation:flash 1.2s ease-in-out infinite}li.d{color:var(--muted)}li.b{font-weight:600}li.b:before{content:"\25A0";color:var(--blocked)}')
    [void]$sb.AppendLine('code{font-family:Consolas,monospace;font-size:12px;background:var(--track);padding:0 4px;border-radius:3px}.foot{color:var(--muted);font-size:11px;margin-top:18px;text-align:center}')
    [void]$sb.AppendLine('.hc{position:absolute;opacity:0;pointer-events:none}.toolbar{margin:14px 0 0;display:flex;flex-wrap:wrap;align-items:center;gap:10px}')
    [void]$sb.AppendLine('.rf{display:inline-flex;align-items:center;gap:8px;flex-wrap:wrap;background:var(--card);border:1px solid var(--line);border-radius:20px;padding:4px 6px 4px 14px;box-shadow:var(--shadow);font-size:12px;color:var(--muted)}')
    [void]$sb.AppendLine('.rf select,.rf button{font:inherit;color:var(--fg);background:var(--bg);border:1px solid var(--line);border-radius:14px;padding:3px 10px;cursor:pointer}.rf button{background:var(--active);border-color:var(--active);color:#fff;font-weight:600}.rf button:hover{filter:brightness(1.1)}.rf b{color:var(--fg);font-weight:600;font-variant-numeric:tabular-nums}')
    [void]$sb.AppendLine('.tog{display:inline-flex;align-items:center;gap:8px;cursor:pointer;user-select:none;background:var(--card);border:1px solid var(--line);border-radius:20px;padding:6px 14px;box-shadow:var(--shadow);font-weight:600}')
    [void]$sb.AppendLine('.tog i{width:16px;height:16px;border:2px solid var(--open);border-radius:4px;display:inline-block;position:relative}')
    [void]$sb.AppendLine('.hc:checked~.toolbar .tog{border-color:var(--active)}.hc:checked~.toolbar .tog i{background:var(--active);border-color:var(--active)}.hc:checked~.toolbar .tog i:after{content:"\2714";color:#fff;font-size:11px;position:absolute;left:1px;top:-3px}')
    [void]$sb.AppendLine('.hc:focus-visible~.toolbar .tog{outline:2px solid var(--active)}.hc:checked~.phase.c,.hc:checked~.phase li.d{display:none}')
    [void]$sb.AppendLine('@media (prefers-reduced-motion:reduce){.flash,.dot,.sw.a,li.a:before{animation:none}}')
    [void]$sb.AppendLine('</style></head><body><div class="wrap"><input type="checkbox" id="hc" class="hc" checked>')
    $phasesDone = @($phases | Where-Object { $_.Total -gt 0 -and $_.Done -eq $_.Total }).Count
    $openAll = $totalAll - $totalDone - $totalActive - $totalBlocked
    $p2 = [Math]::Min(100, $overall + $activePct)
    $p3 = [Math]::Min(100, $p2 + $blockedPct)
    $dot = if ($totalActive -gt 0) { '<i class="dot"></i>' } else { '' }
    [void]$sb.AppendLine('<div class="hero"><h1>VsCopilotChatVoice feature progress</h1>')
    [void]$sb.AppendLine("<div class=`"sub`">Generated $stamp from docs\FEATURE_CHECKLIST.md. Regenerate with scripts\agent\New-FeatureDashboard.ps1.</div>")
    [void]$sb.AppendLine('<div class="legend"><span><i class="sw d"></i>Done</span><span><i class="sw a"></i>In progress (flashing)</span><span><i class="sw b"></i>Blocked</span><span><i class="sw o"></i>Open</span></div></div>')
    [void]$sb.AppendLine('<div class="toolbar"><label class="tog" for="hc"><i></i>Hide completed</label><span class="rf"><button type="button" id="rn" title="Reload this page from disk now">Refresh now</button><label for="ri">Auto refresh</label><select id="ri"><option value="0">Off</option><option value="10">10 s</option><option value="30">30 s</option><option value="60">1 min</option><option value="300">5 min</option></select><span id="rc"></span><span>loaded <b id="lt"></b></span></span></div>')
    [void]$sb.AppendLine('<div class="stats">')
    [void]$sb.AppendLine("<div class=`"tile ring`"><div class=`"ring-c`" style=`"--p1:$overall%;--p2:$p2%;--p3:$p3%`"><b>$overall%</b></div><div><div class=`"n`">$totalDone<small style=`"font-size:14px;color:var(--muted)`"> / $totalAll</small></div><div class=`"l`">items complete</div></div></div>")
    [void]$sb.AppendLine("<div class=`"tile a`"><div class=`"n`">$dot$totalActive</div><div class=`"l`">in progress now$(Encode $activeTags)</div></div>")
    $bz = if ($totalBlocked -eq 0) { ' z' } else { '' }
    [void]$sb.AppendLine("<div class=`"tile b$bz`"><div class=`"n`">$totalBlocked</div><div class=`"l`">blocked$(Encode $blockedTags)</div></div>")
    [void]$sb.AppendLine("<div class=`"tile o`"><div class=`"n`">$openAll</div><div class=`"l`">open</div></div>")
    [void]$sb.AppendLine("<div class=`"tile d`"><div class=`"n`">$phasesDone<small style=`"font-size:14px;color:var(--muted)`"> / $($phases.Count)</small></div><div class=`"l`">phases complete</div></div>")
    [void]$sb.AppendLine('</div>')
    $aFlash = if ($totalActive -gt 0) { 'a flash' } else { 'a' }
    [void]$sb.AppendLine("<div class=`"card`"><div class=`"row`"><span class=`"pt`">Overall</span><span class=`"cnt`">$totalDone done &middot; $totalActive in progress$(Encode $activeTags)$(if ($totalBlocked) { " &middot; $totalBlocked blocked$(Encode $blockedTags)" }) &middot; $openAll open</span></div><div class=`"bar big`"><span class=`"d`" style=`"width:$overall%`"></span><span class=`"$aFlash`" style=`"width:$activePct%`"></span><span class=`"b`" style=`"width:$blockedPct%`"></span></div></div>")
    if ($totalBlocked -gt 0) {
        [void]$sb.AppendLine('<div class="card blk"><h2>Blocked - needs attention</h2><ul>')
        foreach ($p in $blockedPhases) { foreach ($i in ($p.Items | Where-Object { $_.Blocked })) { [void]$sb.AppendLine("<li class=`"b`"><b>$(Encode ($p.Title -replace ' - .*$',''))</b>: $(Encode $i.Text)</li>") } }
        [void]$sb.AppendLine('</ul></div>')
    }
    if ($totalActive -gt 0) {
        [void]$sb.AppendLine('<div class="card act"><h2>In progress</h2><ul>')
        foreach ($p in $activePhases) { foreach ($i in ($p.Items | Where-Object { $_.Active })) { [void]$sb.AppendLine("<li class=`"a`"><b>$(Encode ($p.Title -replace ' - .*$',''))</b>: $(Encode $i.Text)</li>") } }
        [void]$sb.AppendLine('</ul></div>')
    }
    foreach ($p in $phases) {
        $pct = Get-Percent $p.Done $p.Total
        $open = $p.Total - $p.Done
        $apct = Get-Percent $p.Active $p.Total
        if ($p.Active -gt 0 -and $apct -eq 0) { $apct = 1 }
        $bpct = Get-Percent $p.Blocked $p.Total
        if ($p.Blocked -gt 0 -and $bpct -eq 0) { $bpct = 1 }
        $state = if ($p.Total -gt 0 -and $p.Done -eq $p.Total) { 'c' } elseif ($p.Blocked -gt 0) { 'b' } elseif ($p.Done -gt 0 -or $p.Active -gt 0) { 'p' } else { '' }
        $badge = switch ($state) { 'c' { 'Complete' } 'b' { 'Blocked' } 'p' { 'In progress' } default { 'Not started' } }
        $tag = $p.Title -replace ' - .*$', ''
        $name = ($p.Title -replace '^.*? - ', '') -replace '\s*\(in progress\)\s*$', ''
        $segCls = if ($p.Active -gt 0) { 'a flash' } else { 'a' }
        $badgeCls = if ($p.Active -gt 0 -and $state -eq 'p') { "badge $state flash" } else { "badge $state" }
        [void]$sb.AppendLine("<div class=`"card phase $state`">")
        [void]$sb.AppendLine("<div class=`"row`"><span class=`"pt`">$(Encode $tag)<small>$(Encode $name)</small></span><span><span class=`"$badgeCls`">$badge</span><span class=`"cnt`">$($p.Done)/$($p.Total) &middot; $pct%$(if ($p.Active) { " &middot; $($p.Active) in progress" })$(if ($p.Blocked) { " &middot; $($p.Blocked) blocked" })</span></span></div>")
        [void]$sb.AppendLine("<div class=`"bar`"><span class=`"d`" style=`"width:$pct%`"></span><span class=`"$segCls`" style=`"width:$apct%`"></span><span class=`"b`" style=`"width:$bpct%`"></span></div>")
        $isOpen = if ($open -gt 0) { ' open' } else { '' }
        [void]$sb.AppendLine("<details$isOpen><summary>$open remaining ($($p.Active) in progress$(if ($p.Blocked) { ", $($p.Blocked) blocked" })), $($p.Done) done</summary><ul>")
        foreach ($i in ($p.Items | Sort-Object { if ($_.Blocked) { -1 } elseif ($_.Active) { 0 } elseif ($_.Done) { 2 } else { 1 } }, { $_.Index })) {
            $cls = if ($i.Done) { 'd' } elseif ($i.Blocked) { 'b' } elseif ($i.Active) { 'a' } else { 'o' }
            [void]$sb.AppendLine("<li class=`"$cls`">$(Encode $i.Text)</li>")
        }
        [void]$sb.AppendLine('</ul></details></div>')
    }
    [void]$sb.AppendLine('<div class="foot">Derived from docs\FEATURE_CHECKLIST.md; do not edit by hand. Refresh only reloads this file from disk; regenerate it with scripts\agent\New-FeatureDashboard.ps1. No network.</div></div>')
    # Only script in the page: reload timer plus remembered Hide completed and interval choices (localStorage, best effort).
    [void]$sb.AppendLine('<script>(function(){var KI="fd.refresh",KH="fd.hide",sel=document.getElementById("ri"),cnt=document.getElementById("rc"),hc=document.getElementById("hc"),left=0;')
    [void]$sb.AppendLine('function get(k){try{return localStorage.getItem(k)}catch(e){return null}}function set(k,v){try{localStorage.setItem(k,v)}catch(e){}}')
    [void]$sb.AppendLine('var h=get(KH);if(h!==null){hc.checked=(h==="1")}hc.addEventListener("change",function(){set(KH,hc.checked?"1":"0")});')
    [void]$sb.AppendLine('var s=get(KI);if(s===null){s="30"}sel.value=s;if(sel.value!==s){sel.value="30"}')
    [void]$sb.AppendLine('function show(){cnt.textContent=left>0?"next in "+left+" s":"auto refresh off"}function reset(){left=parseInt(sel.value,10)||0;show()}')
    [void]$sb.AppendLine('sel.addEventListener("change",function(){set(KI,sel.value);reset()});document.getElementById("rn").addEventListener("click",function(){location.reload()});')
    [void]$sb.AppendLine('document.getElementById("lt").textContent=new Date().toLocaleTimeString();reset();')
    [void]$sb.AppendLine('setInterval(function(){if(left>0){left--;if(left<=0){location.reload();return}}show()},1000);})();</script></body></html>')
    [IO.File]::WriteAllText($HtmlPath, $sb.ToString(), $utf8)
}

if ($MarkdownPath) {
    # Coloured emoji work in any Markdown viewer; inline HTML/CSS colour is stripped by Visual Studio's preview.
    $green = [char]::ConvertFromUtf32(0x1F7E9); $white = [char]::ConvertFromUtf32(0x2B1C)
    $tick = [char]::ConvertFromUtf32(0x2705); $blue = [char]::ConvertFromUtf32(0x1F7E6); $blueDot = [char]::ConvertFromUtf32(0x1F535); $idle = [char]::ConvertFromUtf32(0x26AA)
    $red = [char]::ConvertFromUtf32(0x1F7E5); $redDot = [char]::ConvertFromUtf32(0x1F534)
    function Get-TextBar([int]$pct, [int]$activePct = 0, [int]$blockedPct = 0) { $n = [int][Math]::Round($pct / 10.0); $a = [Math]::Min(10 - $n, [int][Math]::Ceiling($activePct / 10.0)); $b = [Math]::Min(10 - $n - $a, [int][Math]::Ceiling($blockedPct / 10.0)); ($green * $n) + ($blue * $a) + ($red * $b) + ($white * (10 - $n - $a - $b)) }
    function Get-Status($d, $t, $a = 0, $b = 0) { if ($t -gt 0 -and $d -eq $t) { $tick } elseif ($b -gt 0) { $redDot } elseif ($d -gt 0 -or $a -gt 0) { $blueDot } else { $idle } }
    $md = New-Object Text.StringBuilder
    [void]$md.AppendLine('# VsCopilotChatVoice feature progress')
    [void]$md.AppendLine()
    [void]$md.AppendLine("Generated $stamp from ``docs\FEATURE_CHECKLIST.md`` by ``scripts\agent\New-FeatureDashboard.ps1``. Do not edit by hand. Same content as ``feature-dashboard.html``.")
    [void]$md.AppendLine()
    [void]$md.AppendLine("**Overall: $overall% ($totalDone of $totalAll complete, $totalActive in progress$activeTags$(if ($totalBlocked) { ", $totalBlocked blocked$blockedTags" }))**  $(Get-TextBar $overall $activePct $blockedPct)")
    [void]$md.AppendLine()
    [void]$md.AppendLine("Legend: $green done, $blue in progress, $red blocked, $white open. Phase icons: $tick complete, $blueDot in progress, $redDot blocked, $idle not started.")
    if ($totalBlocked -gt 0) {
        [void]$md.AppendLine()
        [void]$md.AppendLine("## $redDot Blocked - needs attention")
        [void]$md.AppendLine()
        foreach ($p in $blockedPhases) { foreach ($i in ($p.Items | Where-Object { $_.Blocked })) { [void]$md.AppendLine("- $red **$($p.Title -replace ' - .*$','')**: $($i.Text)") } }
    }
    if ($totalActive -gt 0) {
        [void]$md.AppendLine()
        [void]$md.AppendLine("## $blueDot In progress")
        [void]$md.AppendLine()
        foreach ($p in $activePhases) { foreach ($i in ($p.Items | Where-Object { $_.Active })) { [void]$md.AppendLine("- $blue **$($p.Title -replace ' - .*$','')**: $($i.Text)") } }
    }
    [void]$md.AppendLine()
    [void]$md.AppendLine('| | Phase | Done | Progress |')
    [void]$md.AppendLine('| --- | --- | --- | --- |')
    foreach ($p in $phases) {
        $pct = Get-Percent $p.Done $p.Total
        [void]$md.AppendLine("| $(Get-Status $p.Done $p.Total $p.Active $p.Blocked) | $($p.Title -replace '\|','/') | $($p.Done)/$($p.Total)$(if ($p.Active) { " (+$($p.Active) in progress)" })$(if ($p.Blocked) { " ($($p.Blocked) blocked)" }) | $(Get-TextBar $pct (Get-Percent $p.Active $p.Total) (Get-Percent $p.Blocked $p.Total)) $pct% |")
    }
    foreach ($p in $phases) {
        [void]$md.AppendLine()
        [void]$md.AppendLine("## $(Get-Status $p.Done $p.Total $p.Active $p.Blocked) $($p.Title) - $($p.Done)/$($p.Total)")
        [void]$md.AppendLine()
        foreach ($i in ($p.Items | Sort-Object { if ($_.Blocked) { -1 } elseif ($_.Active) { 0 } elseif ($_.Done) { 2 } else { 1 } }, { $_.Index })) {
            $mark = if ($i.Done) { $tick } elseif ($i.Blocked) { $red } elseif ($i.Active) { $blue } else { $white }
            [void]$md.AppendLine("- $mark $($i.Text)")
        }
    }
    [IO.File]::WriteAllText($MarkdownPath, $md.ToString(), $utf8)
}
if (-not $NoChecklistHeader) {
    # Keep the checklist's own "Progress:" line equal to the computed totals, so the count never has to be recomputed by hand.
    $raw = [IO.File]::ReadAllText($ChecklistPath, $utf8)
    $bars = [int][Math]::Round(20.0 * $totalDone / $totalAll)
    $header = '**Progress:** `[' + ('#' * $bars) + ('-' * (20 - $bars)) + '] ' + $overall + '%` ' + [char]0x2014 + ' ' + $totalDone + ' of ' + $totalAll + ' checklist items complete.'
    $updated = [regex]::Replace($raw, '(?m)^\*\*Progress:\*\*.*$', { param($m) $header })
    if ($updated -ne $raw) { [IO.File]::WriteAllText($ChecklistPath, $updated, $utf8) }
}

"{0} of {1} items ({2}%)" -f $totalDone, $totalAll, $overall
