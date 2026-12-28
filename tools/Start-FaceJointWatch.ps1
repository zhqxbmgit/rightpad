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
function Test-LampTrialName([string]$Name) {
    return ($Name -cmatch '\A20261227-face-lamplids-r[1-9][0-9]*\z')
}
function Assert-JointWatchMarker([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force
    if ($item -isnot [IO.FileInfo] -or $item.Length -ne 0 -or
        ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Invalid one-use marker' }
}
if ($root -cne 'C:\rightpad-artifacts' -or !(Test-LampTrialName $Task)) {
    throw 'Expected a JointWatch lamp trial task'
}
$folder = "$root\test-results\$Task"
$evidence = "$folder\evidence"
$package = "$folder\candidate\joint-once"
$work = "$evidence\joint-once"
$original = "$root\test-results\20261227-face-lampfix-used"
$marker = "$root\test-results\20261227-face-lamplids-used"
$log = "$evidence\joint-view.log"
$exitReport = "$evidence\joint-exit.json"
$dotnet = "$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$program = "$package\Rightpad.Face.JointWatch.dll"
$ticket = "$evidence\joint-ready.json"
Assert-JointWatchMarker $original
if ((Test-Path -LiteralPath $marker) -or (Test-Path -LiteralPath $work) -or
    (Test-Path -LiteralPath $log) -or (Test-Path -LiteralPath $exitReport)) {
    throw 'Used or incomplete observation, no retry'
}
function Assert-JointWatchFile([object[]]$Inventory,[string]$Path) {
    $records = @($Inventory | Where-Object { $_.Path -ceq $Path })
    if ($records.Count -ne 1 -or $records[0].Algorithm -cne 'SHA256' -or
        ((Get-Item -LiteralPath $Path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-FileHash -LiteralPath $Path).Hash -cne $records[0].Hash) { throw 'Changed component' }
}
foreach ($item in $root,"$root\test-results",$folder,"$folder\candidate",$package,$evidence,$ticket,"$evidence\proof.log") {
    if ((Get-Item -LiteralPath $item -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected link' }
}
$ticketHash = (Get-FileHash -LiteralPath $ticket).Hash
$expected = 'PASS joint watch verified offline ' + $ticketHash
$saved = @(Get-Content -LiteralPath "$evidence\proof.log" -Encoding UTF8)
if ($saved.Count -ne 1 -or $saved[0] -cne $expected) { throw 'Missing offline proof' }
$ready = Get-Content -LiteralPath $ticket -Raw -Encoding UTF8 | ConvertFrom-Json
$names = @('Rightpad.Face.JointWatch.dll','Rightpad.Face.JointWatch.deps.json','Rightpad.Face.JointWatch.runtimeconfig.json',
    'Rightpad.Face.Natural.dll','TinyVideo.exe')
if (Compare-Object $names @(Get-ChildItem -LiteralPath $package -Force | ForEach-Object Name) -CaseSensitive) {
    throw 'Invalid one-time package'
}
foreach ($name in $names) { Assert-JointWatchFile $ready "$package\$name" }
Assert-JointWatchFile $ready "$evidence\watch-inputs.json"
$inputs = Get-Content -LiteralPath "$evidence\watch-inputs.json" -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($file in $PSCommandPath,$dotnet,(Join-Path $PSScriptRoot 'ArtifactPaths.ps1')) {
    Assert-JointWatchFile $inputs $file
}
$check = @(& $dotnet $program --proof $evidence 2>&1)
if ($LASTEXITCODE -ne 0 -or $check.Count -ne 1 -or $check[0] -cne $expected) { throw 'Offline verification failed' }

$events = 'Waiting|Acquired|Format|Metadata|Pixels|Controls|Sent|Header|Packet|Slot|Published|Preview|Confirmed|Timing|Source|Shutdown|Request|Camera|Model|Session|Window|Clock|Cancelled'
$stagePattern = "\AJOINT stage=(?:$events)\z"
$faultPattern = "\AJOINT fault=(?:$events) hr=0x[0-9A-F]{8}\z"
$workerPattern = '\A(?:READY source=TailUhd60 pid=(?<worker>[1-9][0-9]{0,9}) width=3840 height=2160 checked|' +
    'MODEL pid=(?<worker>[1-9][0-9]{0,9}) official=1\.4\.0 VIDEO=1 CPU=1 checked|' +
    '(?:MODEL_)?EXIT pid=(?<worker>[1-9][0-9]{0,9}) ack=(True|False) forced=(True|False) code=(?<code>0|-?[1-9][0-9]{0,9}))\z'
function Test-JointWatchStatus([string]$Line) {
    if ($Line -cmatch $stagePattern -or $Line -cmatch $faultPattern -or
        $Line -cmatch '\A(?:STOP Joint (?:not started|released early)|PASS Joint released complete|FAIL Joint release)\z') {
        return $true
    }
    $match = [regex]::Match($Line,$workerPattern)
    $value = 0
    return ($match.Success -and [int]::TryParse($match.Groups['worker'].Value,[ref]$value) -and
        (!$match.Groups['code'].Success -or [int]::TryParse($match.Groups['code'].Value,[ref]$value)))
}
function Test-JointWatchRelease([string[]]$Records) {
    foreach ($line in $Records) {
        if (!(Test-JointWatchStatus $line) -or $line -cmatch $faultPattern -or $line -ceq 'FAIL Joint release') {
            return $false
        }
    }
    if (!$Records.Count -or $Records[-1] -cmatch $stagePattern) { return $false }
    $Records = @($Records -cnotmatch $stagePattern)
    if ($Records.Count -eq 1 -and $Records[0] -ceq 'STOP Joint not started') { return $true }
    if (!$Records.Count -or $Records[-1] -cnotin 'PASS Joint released complete','STOP Joint released early') { return $false }
    $count = 1
    foreach ($tag in 'MODEL','READY') {
        $end = if ($tag -eq 'MODEL') { 'MODEL_EXIT' } else { 'EXIT' }
        $started = @($Records -cmatch "^$tag ")
        # An abnormal or unpaired exit is evidence of a worker, even on an early stop.
        $released = @($Records -cmatch "^$end ")
        if (!$started.Count -and !$released.Count -and $Records[-1] -ceq 'STOP Joint released early') { continue }
        if ($started.Count -ne 1 -or $released.Count -ne 1 -or
            [Array]::IndexOf($Records,$started[0]) -ge [Array]::IndexOf($Records,$released[0])) { return $false }
        $idMatch = [regex]::Match($started[0],' pid=([1-9]\d*) ')
        if (!$idMatch.Success -or $released[0] -cne "$end pid=$($idMatch.Groups[1].Value) ack=True forced=False code=0") {
            return $false
        }
        $count += 2
    }
    return ($Records.Count -eq $count)
}
if (!$ObserveOnce -or $VerifyOnly) {
    # Test parsed text only, with no process lookup or device commands.
    foreach ($wrong in '20261226-face-jointwatch-r1','20261226-face-jointwatch-recheck-r1','20261227-face-lampwatch-r4','20261227-face-lampminute-r1','20261227-face-lampfix-r3','20261227-face-lamplids-r0',
        '20261227-face-lamplids-r1-old','20261227-face-lamplids-r01') {
        if (Test-LampTrialName $wrong) { throw 'Invalid revision accepted' }
    }
    $m = 'MODEL pid=7 official=1.4.0 VIDEO=1 CPU=1 checked'
    $c = 'READY source=TailUhd60 pid=8 width=3840 height=2160 checked'
    $mx = 'MODEL_EXIT pid=7 ack=True forced=False code=0'
    $cx = 'EXIT pid=8 ack=True forced=False code=0'
    $bad = 'MODEL_EXIT pid=7 ack=False forced=True code=9'
    $ok = 'PASS Joint released complete'
    $early = 'STOP Joint released early'
    if (!(Test-JointWatchRelease @($m,$c,$cx,$mx,$ok)) -or !(Test-JointWatchRelease @($m,$mx,$early)) -or
        !(Test-JointWatchRelease @('STOP Joint not started')) -or (Test-JointWatchRelease @($bad,$early)) -or
        (Test-JointWatchRelease @($m,$bad,$early)) -or (Test-JointWatchRelease @($m,$mx,$ok)) -or
        (Test-JointWatchRelease @($m,$mx,$mx,$early)) -or (Test-JointWatchRelease @($mx,$m,$early)) -or
        (Test-JointWatchRelease @($m,$mx.Replace('pid=7','pid=8'),$early)) -or
        (Test-JointWatchRelease @($m,$c,$cx,$mx,'FAIL unrecognized status',$ok))) {
        throw 'Release checks failed'
    }
    foreach ($eventName in $events.Split('|')) {
        $stage = "JOINT stage=$eventName"
        $fault = "JOINT fault=$eventName hr=0x80004005"
        if (!(Test-JointWatchStatus $fault) -or !(Test-JointWatchRelease @($m,$stage,$c,$cx,$mx,$ok)) -or
            (Test-JointWatchRelease @($m,$c,$fault,$cx,$mx,$ok))) { throw 'Stage or fault handling failed' }
    }
    foreach ($wrong in 'JOINT stage=Unknown','JOINT stage=Preview extra','JOINT stage=preview',
        'JOINT fault=Unknown hr=0x1234ABCD','JOINT fault=Camera hr=0x1234ABCD extra',
        'JOINT fault=Window hr=0x123abcd0','JOINT fault=Source hr=0x1234567','JOINT fault=Source hr=0x123456789',
        'JOINT stage=Source hr=0x1234ABCD','JOINT fault=Clock','JOINT stage=Packet hr=0x00000000',
        'MODEL_EXIT pid=0 ack=True forced=False code=0','EXIT pid=9999999999 ack=True forced=False code=0',
        'EXIT pid=8 ack=True forced=False code=0 extra','PASS Joint released complete extra') {
        if (Test-JointWatchStatus $wrong) { throw 'Unapproved status accepted' }
    }
    if (!(Test-JointWatchRelease @($m,'JOINT stage=Cancelled',$mx,$early)) -or
        (Test-JointWatchRelease @($m,$c,$cx,$mx,'FAIL Joint release',$ok)) -or
        (Test-JointWatchRelease @($m,$c,$cx,$mx,$ok,'JOINT stage=Shutdown'))) { throw 'Invalid completion check' }
    Write-Output 'PASS simulated release, lamp trial identity, diagnostic allowlist and rejection checks'
    Write-Output 'PASS verified one-time package only, no device discovery or observation'
    return
}
Assert-JointWatchMarker $original
if (Test-Path -LiteralPath $marker) { throw 'Lamp trial already used' }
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
function Invoke-JointWatchOnce([IO.StreamWriter]$Writer) {
    # Drain stderr through the same allowlist on Windows PowerShell. A nonzero
    # native exit must not terminate the pipeline before its status is saved.
    $ErrorActionPreference = 'Continue'
    $PSNativeCommandUseErrorActionPreference = $false
    & $dotnet $program --once $work 2>&1 | ForEach-Object {
        $line = "$_"
        if (!(Test-JointWatchStatus $line)) {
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
            Invoke-JointWatchOnce $writer
        } finally { $writer.Dispose() }
    } finally { $stream.Dispose() }
    Assert-JointWatchMarker $original
    Assert-JointWatchMarker $marker
    $outcome.MarkersChecked = $true
    $outcome.TicketUnchanged = (Get-FileHash -LiteralPath $ticket).Hash -ceq $ticketHash
    $lines = @(Get-Content -LiteralPath $log -Encoding UTF8)
    $outcome.ReleaseConfirmed = Test-JointWatchRelease $lines
    if ($outcome.ExitCode -ne 0 -or $outcome.InvalidLine -or $outcome.FirstFault -or $outcome.RemainingWorker -or
        $outcome.LogError -or !$outcome.TicketUnchanged -or !$outcome.ReleaseConfirmed) {
        throw 'JointWatch failed. Check joint-view.log and joint-exit.json. No retry.'
    }
    $outcome.Status = if ($lines[-1] -ceq 'PASS Joint released complete') { 'Complete' } else { 'Stopped' }
} finally {
    $env:RIGHTPAD_TAIL_INSTANCE = $before
    # Keep host checks separate from the original, ordered technical lines.
    $report = [IO.File]::Open($exitReport,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try {
        $bytes = [Text.Encoding]::UTF8.GetBytes(($outcome | ConvertTo-Json))
        $report.Write($bytes,0,$bytes.Length)
    } finally { $report.Dispose() }
}
