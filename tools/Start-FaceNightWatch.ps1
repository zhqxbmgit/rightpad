# Verification is the default. Observation requires its own explicit action,
# a matching package and an unused marker. Never restart an interrupted session.
[CmdletBinding(DefaultParameterSetName='Verify')]
param(
    [Parameter(Mandatory)][string]$Task,
    [Parameter(ParameterSetName='Verify')][switch]$VerifyOnly,
    [Parameter(Mandatory,ParameterSetName='Observe')][switch]$ObserveOnce
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
function Test-NightWatchName([string]$Name) {
    return ($Name -cmatch '\A20261227-face-nightshare-r[1-9][0-9]*\z')
}
function Assert-NightWatchMarker([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item -isnot [IO.FileInfo] -or $item.Length -ne 0 -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Invalid one-use marker' }
}
if ($root -cne 'C:\rightpad-artifacts' -or !(Test-NightWatchName $Task)) {
    throw 'Expected a NightWatch task'
}
$folder = "$root\test-results\$Task"
$evidence = "$folder\evidence"
$package = "$folder\candidate\night-once"
$work = "$evidence\night-once"
$marker = "$root\test-results\20261227-face-nightshare-used"
Assert-NightWatchMarker "$root\test-results\20261226-face-nightwatch-used"
$log = "$evidence\night-view.log"
$exitReport = "$evidence\night-exit.json"
$dotnet = "$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$program = "$package\Rightpad.Face.NightWatch.dll"
$ticket = "$evidence\night-ready.json"
if ((Test-Path -LiteralPath $marker) -or (Test-Path -LiteralPath $work) -or
    (Test-Path -LiteralPath $log) -or (Test-Path -LiteralPath $exitReport)) {
    throw 'Used or incomplete observation, no retry'
}
function Assert-NightWatchFile([object[]]$Inventory,[string]$Path) {
    $records = @($Inventory | Where-Object { $_.Path -ceq $Path })
    if ($records.Count -ne 1 -or $records[0].Algorithm -cne 'SHA256' -or
        ((Get-Item -LiteralPath $Path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-FileHash -LiteralPath $Path).Hash -cne $records[0].Hash) { throw 'Changed component' }
}
foreach ($item in $root,"$root\test-results",$folder,"$folder\candidate",$package,$evidence,$ticket,"$evidence\proof.log") {
    if ((Get-Item -LiteralPath $item -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected link' }
}
$ticketHash = (Get-FileHash -LiteralPath $ticket).Hash
$expected = 'PASS night watch verified offline ' + $ticketHash
$saved = @(Get-Content -LiteralPath "$evidence\proof.log" -Encoding UTF8)
if ($saved.Count -ne 1 -or $saved[0] -cne $expected) { throw 'Missing offline proof' }
$ready = Get-Content -LiteralPath $ticket -Raw -Encoding UTF8 | ConvertFrom-Json
$names = @('Rightpad.Face.NightWatch.dll','Rightpad.Face.NightWatch.deps.json','Rightpad.Face.NightWatch.runtimeconfig.json',
    'Rightpad.Face.Natural.dll','TinyVideo.exe')
if (Compare-Object $names @(Get-ChildItem -LiteralPath $package -Force | ForEach-Object Name) -CaseSensitive) {
    throw 'Invalid one-time package'
}
foreach ($name in $names) { Assert-NightWatchFile $ready "$package\$name" }
Assert-NightWatchFile $ready "$evidence\watch-inputs.json"
$inputs = Get-Content -LiteralPath "$evidence\watch-inputs.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$summaryTool=Join-Path $PSScriptRoot 'NightWatchSummary.ps1'
foreach ($file in $PSCommandPath,$dotnet,(Join-Path $PSScriptRoot 'ArtifactPaths.ps1'),$summaryTool) {
    Assert-NightWatchFile $inputs $file
}
. $summaryTool
$check = @(& $dotnet $program --proof $evidence 2>&1)
if ($LASTEXITCODE -ne 0 -or $check.Count -ne 1 -or $check[0] -cne $expected) { throw 'Offline verification failed' }

$events = 'Waiting|Acquired|Format|Metadata|Pixels|Controls|Sent|Header|Packet|Slot|Published|Preview|Confirmed|Timing|Source|Shutdown|Request|Camera|Model|Session|Window|Clock|Cancelled'
$stagePattern = "\AJOINT stage=(?:$events)\z"
$faultPattern = "\AJOINT fault=(?:$events) hr=0x[0-9A-F]{8}\z"
$workerPattern = '\A(?:READY source=NightUhd(?:60|50|30) pid=(?<worker>[1-9][0-9]{0,9}) width=3840 height=2160 checked|' +
    'MODEL pid=(?<worker>[1-9][0-9]{0,9}) official=1\.4\.0 VIDEO=1 CPU=1 checked|' +
    '(?:MODEL_)?EXIT pid=(?<worker>[1-9][0-9]{0,9}) ack=(True|False) forced=(True|False) code=(?<code>0|-?[1-9][0-9]{0,9}))\z'
function Test-NightWatchStatus([string]$Line) {
    if ($Line -cmatch $stagePattern -or $Line -cmatch $faultPattern -or
        $Line -cmatch '\A(?:STOP Night (?:not started|released early)|PASS Night released complete|FAIL Night release)\z') {
        return $true
    }
    $match = [regex]::Match($Line,$workerPattern)
    $value = 0
    return ($match.Success -and [int]::TryParse($match.Groups['worker'].Value,[ref]$value) -and
        (!$match.Groups['code'].Success -or [int]::TryParse($match.Groups['code'].Value,[ref]$value)))
}
function Test-NightWatchRelease([string[]]$Records) {
    if (!$Records.Count) { return $false }
    if ($Records.Count -eq 1 -and $Records[0] -ceq 'STOP Night not started') { return $true }
    if ($Records[-1] -cnotin 'PASS Night released complete','STOP Night released early') { return $false }
    $early = $Records[-1] -ceq 'STOP Night released early'
    $rates = @(60,50,30)
    $next = 0
    $modelExit = $null
    $cameraExit = $null
    $modelId = 0
    $cameraSeen = $false
    # Each rate is a new worker pair. Do not accept a later worker until
    # both previous acknowledgements have arrived, in release order.
    for ($i = 0; $i -lt $Records.Count-1; $i++) {
        $line = $Records[$i]
        if (!(Test-NightWatchStatus $line)) { return $false }
        if ($line -cmatch $stagePattern) { continue }
        if ($line -cmatch '^MODEL pid=([0-9]+) ') {
            if ($modelExit -or $next -ge $rates.Count) { return $false }
            $modelId = [int]$Matches[1]
            $modelExit = "MODEL_EXIT pid=$modelId ack=True forced=False code=0"
            $cameraSeen = $false
        } elseif ($line -cmatch '^READY source=NightUhd([0-9]+) pid=([0-9]+) ') {
            if (!$modelExit -or $cameraSeen -or [int]$Matches[1] -ne $rates[$next] -or
                [int]$Matches[2] -eq $modelId) { return $false }
            $cameraSeen = $true
            $cameraExit = "EXIT pid=$($Matches[2]) ack=True forced=False code=0"
        } elseif ($cameraExit -and $line -ceq $cameraExit) {
            $cameraExit = $null
        } elseif ($modelExit -and !$cameraExit -and $line -ceq $modelExit) {
            # A cancellation between startup and opening the camera is final.
            if (!$cameraSeen) { return ($early -and $i -eq $Records.Count-2) }
            $modelExit = $null
            $next++
        } else {
            return $false
        }
    }
    return (!$modelExit -and !$cameraExit -and ($early -or $next -eq $rates.Count))
}
if (!$ObserveOnce -or $VerifyOnly) {
    # Synthetic status records only. No process lookup or device commands.
    foreach ($wrong in '20261226-face-nightwatch-r3','20261226-face-jointwatch-recheck-r1','20261227-face-nightshare-r0',
        '20261227-face-nightshare-r1-old','20261227-face-nightshare-r01') {
        if (Test-NightWatchName $wrong) { throw 'Invalid revision accepted' }
    }
    $m = 'MODEL pid=7 official=1.4.0 VIDEO=1 CPU=1 checked'
    $c = 'READY source=NightUhd60 pid=8 width=3840 height=2160 checked'
    $mx = 'MODEL_EXIT pid=7 ack=True forced=False code=0'
    $cx = 'EXIT pid=8 ack=True forced=False code=0'
    $bad = 'MODEL_EXIT pid=7 ack=False forced=True code=9'
    $ok = 'PASS Night released complete'
    $early = 'STOP Night released early'
    $first = @($m,$c,$cx,$mx)
    $middle = @($m.Replace('pid=7','pid=9'),$c.Replace('60 pid=8','50 pid=10'),
        $cx.Replace('pid=8','pid=10'),$mx.Replace('pid=7','pid=9'))
    $last = @($m.Replace('pid=7','pid=11'),$c.Replace('60 pid=8','30 pid=12'),
        $cx.Replace('pid=8','pid=12'),$mx.Replace('pid=7','pid=11'))
    $all = $first + $middle + $last
    if (!(Test-NightWatchRelease ($all + $ok)) -or !(Test-NightWatchRelease @($m,$mx,$early)) -or
        !(Test-NightWatchRelease ($first + $early)) -or !(Test-NightWatchRelease ($first + $middle + $early)) -or
        !(Test-NightWatchRelease @('STOP Night not started')) -or (Test-NightWatchRelease @($bad,$early)) -or
        (Test-NightWatchRelease @($m,$bad,$early)) -or (Test-NightWatchRelease @($m,$mx,$ok)) -or
        (Test-NightWatchRelease @($m,$mx,$mx,$early)) -or (Test-NightWatchRelease @($mx,$m,$early)) -or
        (Test-NightWatchRelease @($m,$mx.Replace('pid=7','pid=8'),$early)) -or
        (Test-NightWatchRelease @($m,$c,$mx,$cx,$early)) -or
        (Test-NightWatchRelease ($first + $last + $middle + $ok)) -or
        (Test-NightWatchRelease ($first + $middle + $ok)) -or (Test-NightWatchRelease ($all + $last + $ok)) -or
        (Test-NightWatchRelease (@($m,$c,$cx) + $middle + $mx + $last + $ok)) -or
        (Test-NightWatchRelease ($all + 'FAIL unrecognized status' + $ok))) {
        throw 'Release checks failed'
    }
    foreach ($eventName in $events.Split('|')) {
        $stage = "JOINT stage=$eventName"
        $fault = "JOINT fault=$eventName hr=0x80004005"
        if (!(Test-NightWatchStatus $fault) -or !(Test-NightWatchRelease ($first + $stage + $middle + $last + $ok)) -or
            (Test-NightWatchRelease ($first + $fault + $middle + $last + $ok))) { throw 'Stage or fault handling failed' }
    }
    foreach ($wrong in 'JOINT stage=Unknown','JOINT stage=Preview extra','JOINT stage=preview',
        'JOINT fault=Unknown hr=0x1234ABCD','JOINT fault=Camera hr=0x1234ABCD extra',
        'JOINT fault=Window hr=0x123abcd0','JOINT fault=Source hr=0x1234567','JOINT fault=Source hr=0x123456789',
        'JOINT stage=Source hr=0x1234ABCD','JOINT fault=Clock','JOINT stage=Packet hr=0x00000000',
        'READY source=NightUhd25 pid=8 width=3840 height=2160 checked',
        'READY source=TailUhd60 pid=8 width=3840 height=2160 checked',
        'MODEL_EXIT pid=0 ack=True forced=False code=0','EXIT pid=9999999999 ack=True forced=False code=0',
        'EXIT pid=8 ack=True forced=False code=0 extra','PASS Night released complete extra') {
        if (Test-NightWatchStatus $wrong) { throw 'Unapproved status accepted' }
    }
    if (!(Test-NightWatchRelease @($m,'JOINT stage=Cancelled',$mx,$early)) -or
        (Test-NightWatchRelease ($all + 'FAIL Night release' + $ok)) -or
        (Test-NightWatchRelease ($all + $ok + 'JOINT stage=Shutdown'))) { throw 'Invalid completion check' }
    Write-Output 'PASS simulated 60 50 30 releases, stops, diagnostic allowlist and rejection checks'
    Write-Output 'PASS verified one-time package only, no device discovery or observation'
    return
}
if (Test-Path -LiteralPath $marker) { throw 'Night observation already used' }
if (![Environment]::UserInteractive -or
    (Get-Process -Id $PID).SessionId -notin @(Get-Process -Name explorer | ForEach-Object SessionId)) {
    throw 'Interactive desktop required'
}
$deviceList = @(pnputil.exe /enum-devices /connected /class Camera)
$tail = @($deviceList | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($deviceList -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
    throw 'Missing or ambiguous Tail 2S'
}
$outcome = [ordered]@{
    Status='Failed'; ExitCode=$null; FirstFault=$null; RemainingWorker=$null
    InvalidLine=$false; LogError=$false; MarkersChecked=$false; TicketUnchanged=$false; ReleaseConfirmed=$false
}
$pending=@{}
function Invoke-NightWatchOnce([IO.StreamWriter]$Writer) {
    # Drain stderr through the same allowlist on Windows PowerShell. A nonzero
    # native exit must not terminate the pipeline before its status is saved.
    $ErrorActionPreference = 'Continue'
    $PSNativeCommandUseErrorActionPreference = $false
    & $dotnet $program --once $work 2>&1 | ForEach-Object {
        $line = "$_"
        if (Receive-NightWatchSummary $pending $line) {
            if ($pending.Invalid -or $_ -isnot [string]) { $outcome.InvalidLine = $true }
        } elseif (!(Test-NightWatchStatus $line)) {
            $outcome.InvalidLine = $true
        } else {
            if (!$outcome.FirstFault -and $line -cmatch $faultPattern) { $outcome.FirstFault = $line }
            if ($line -cmatch '\A(?:MODEL_)?EXIT pid=([0-9]+) ') {
                # Check at exit, including abnormal exits, before a potentially long result page.
                $workerPid = [int]$Matches[1]
                if ((Get-Process -Id $workerPid -ErrorAction SilentlyContinue) -and !$outcome.RemainingWorker) {
                    $outcome.RemainingWorker = $workerPid
                }
            }
            try { $Writer.WriteLine($line) } catch { $outcome.LogError = $true }
            Write-Output $line
        }
    }
    $outcome.ExitCode = $LASTEXITCODE
}

# Reserve this task before starting. A failed attempt never overwrites an older log.
$before = $env:RIGHTPAD_TAIL_INSTANCE
$null = New-Item -Path $work -ItemType Directory -ErrorAction Stop
try {
    $stream = [IO.File]::Open($log,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
    try {
        $writer = [IO.StreamWriter]::new($stream,[Text.UTF8Encoding]::new($false))
        try {
            $writer.AutoFlush = $true
            $env:RIGHTPAD_TAIL_INSTANCE = $tail[0].Matches[0].Groups[1].Value
            Invoke-NightWatchOnce $writer
        } finally { $writer.Dispose() }
    } finally { $stream.Dispose() }
    Assert-NightWatchMarker $marker
    $outcome.MarkersChecked = $true
    $outcome.TicketUnchanged = (Get-FileHash -LiteralPath $ticket).Hash -ceq $ticketHash
    $lines = @(Get-Content -LiteralPath $log -Encoding UTF8)
    $outcome.ReleaseConfirmed = Test-NightWatchRelease $lines
    if ($outcome.ExitCode -ne 0 -or $outcome.InvalidLine -or $outcome.FirstFault -or $outcome.RemainingWorker -or
        $outcome.LogError -or !$outcome.TicketUnchanged -or !$outcome.ReleaseConfirmed) {
        throw 'NightWatch failed. Check night-view.log and night-exit.json. No retry.'
    }
    $outcome.Status = if ($lines[-1] -ceq 'PASS Night released complete') { 'Complete' } else { 'Stopped' }
} finally {
    $env:RIGHTPAD_TAIL_INSTANCE = $before
    if ($outcome.Status -cne 'Complete') { $pending.Clear() }
    # Keep host checks separate from the original, ordered technical lines.
    $report = [IO.File]::Open($exitReport,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes(($outcome | ConvertTo-Json))
        $report.Write($bytes,0,$bytes.Length)
    } finally { $report.Dispose() }
}
# This is the only return channel. No transcript or summary file is created here.
Complete-NightWatchSummary $pending $outcome.Status
