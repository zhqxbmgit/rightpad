[CmdletBinding()]
param([Parameter(Mandatory)][string]$Directory)
# Read a completed scene take only. Never connect to a device or the receiver.
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Directory).Path
$meta = Get-Content -Raw -LiteralPath (Join-Path $root 'conditions.json') -Encoding UTF8 | ConvertFrom-Json
$summary = Get-Content -Raw -LiteralPath (Join-Path $root 'summary.json') -Encoding UTF8 | ConvertFrom-Json
$intervals = [Collections.Generic.List[long]]::new()
$events = $frames = $drawn = $streak = $longest = $over = $count = 0
$dx = $dy = $pendingX = $pendingY = 0.0
$last = $lastDraw = $lastActive = -1L
$frameDrawn = $false
$active = $false
$ended = $false
foreach($line in [IO.File]::ReadLines((Join-Path $root 'series.csv'))) {
    $count++
    $c = $line.Split([char]',')
    if($c.Length -ne 12 -or $ended){throw "Malformed row $count"}
    if($count -eq 1) {
        if($c[0] -ne 'kind' -or $c[11] -ne 'angular_gap_deg'){throw 'Unknown CSV schema'}
        continue
    }
    $now = [long]$c[1]
    $elapsed = [long]$c[2]
    if($now -lt $last -or $elapsed -lt $lastActive){throw "Clock reversed at $count"}
    $last = $now
    $lastActive = $elapsed
    $kind = $c[0]
    if($kind -in @('begin','resume')) {
        if($active){throw "Duplicate start at $count"}
        $lastDraw = -1L
        $streak = 0
        $active = $true
        $frameDrawn = $true
    } elseif ($kind -eq 'motion') {
        if(!$active){throw "Motion outside active segment at $count"}
        $events++
        $pendingX += [double]$c[4]
        $pendingY += [double]$c[5]
    } elseif ($kind -eq 'frame' -or $kind.StartsWith('pause_')) {
        if(!$active){throw "Unexpected frame or pause at $count"}
        if([math]::Abs($pendingX - [double]$c[4]) -gt 0.001 -or [math]::Abs($pendingY - [double]$c[5]) -gt 0.001) {
            throw "Event sum disagrees at $count"
        }
        $dx += $pendingX
        $dy += $pendingY
        $pendingX = $pendingY = 0.0
        if($kind -eq 'frame') {
            $frames++
            if([int]$c[3] -ne $frames){throw "Frame numbering at $count"}
            $frameDrawn = $false
        } else {
            $active = $false
        }
    } elseif ($kind -eq 'post_draw') {
        if(!$active -or $frameDrawn -or [int]$c[3] -ne $frames){throw "Unpaired render signal at $count"}
        $drawn++
        $frameDrawn = $true
        if($lastDraw -ge 0) {
            $us = $now-$lastDraw
            $intervals.Add($us)
            if($us -gt 12500) {
                $over++
                $streak++
                $longest = [math]::Max($streak, $longest)
            } else { $streak=0 }
        }
        $lastDraw = $now
    } elseif ($kind.StartsWith('end_') -or $kind -eq 'end') {
        $ended = $true
    } else {throw "Unknown event at $count"}
}
if(!$ended -or $summary.error -or $events -ne $summary.events -or $frames -ne $summary.frames -or
   $drawn -ne $summary.post_draw -or [math]::Abs($dx-$summary.dx) -gt 0.001 -or
   [math]::Abs($dy-$summary.dy) -gt 0.001 -or [math]::Abs($lastActive/1e6-$summary.seconds) -gt 0.000001) {
    throw 'Incomplete take or summary mismatch'
}
$intervals.Sort()
function Get-IntervalPercentile([double]$Fraction) {
    if($intervals.Count -gt 0) {
        return $intervals[[int][math]::Ceiling($intervals.Count*$Fraction)-1] / 1000.0
    }
}
[pscustomobject]@{
    Run=$meta.run
    Mode=$meta.mode
    Seconds=$summary.seconds
    Events=$events
    Frames=$frames
    PostDraw=$drawn
    FramesWithoutPostDraw=$frames-$drawn
    Dx=$dx
    Dy=$dy
    P50_ms=Get-IntervalPercentile 0.50
    P95_ms=Get-IntervalPercentile 0.95
    P99_ms=Get-IntervalPercentile 0.99
    Maximum_ms=Get-IntervalPercentile 1.0
    Over12_5ms=$over
    LongestRunOver12_5ms=$longest
}
