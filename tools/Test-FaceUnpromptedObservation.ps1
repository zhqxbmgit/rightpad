# Only View may show a window. Hardware starts exclusively from its Start button.
param([switch]$View,[switch]$Near,[switch]$Lights,[switch]$Official,[switch]$Simple,[switch]$LeftStudy,[switch]$RightStudy,[switch]$HoldStudy,[switch]$Tail,[switch]$EyeDetail,[switch]$Resolution,[switch]$TransferTest,[switch]$Transfer,[switch]$Pixels,[switch]$Cues,[switch]$Lamps,[switch]$Trio)
if ($Trio -and !$Lamps) { throw 'Trio requires lamps' }
if ($Lamps -and (!$Pixels -or $Cues)) { throw 'Lamps require pixels without prompts' }
if ($Cues -and !$Pixels) { throw 'Cues require Tail pixels' }
if ($Pixels -and (!$Tail -or $Resolution -or $EyeDetail -or $TransferTest -or $Transfer)) { throw 'Separate Tail pixel observation only' }
if ($Transfer -and (!$Tail -or $Resolution -or $EyeDetail -or $TransferTest)) { throw 'Separate Tail transfer only' }
if ($TransferTest -and (!$Resolution -or $View)) { throw 'Synthetic transfer test only' }
if ($Resolution -and (!$Tail -or $EyeDetail)) { throw 'Resolution requires separate Tail mode' }
if ($EyeDetail -and !$Tail) { throw 'Eye detail requires Tail' }
$ErrorActionPreference = 'Stop'
if ($Tail -and (!$Near -or $Official -or $Lights)) { throw 'Tail framing only' }
$comparisons = @($Simple,$LeftStudy,$RightStudy,$HoldStudy | Where-Object { $_ })
if ($comparisons.Count -gt 0 -and !($View -and $Official)) { throw 'Comparison requires official view' }
if ($comparisons.Count -gt 1) { throw 'Choose one comparison' }
if ($Official -and (!$Near -or $Lights)) { throw 'Direct scores require a separate near task' }
if ($Lights -and !($View -and $Near)) { throw 'Lights require near view' }
$build = Join-Path $root "builds\windows\$Task"
$output = Join-Path $build "Rightpad.Face.Natural\bin\$Configuration\net10.0-windows"
$program = Join-Path $output 'Rightpad.Face.Natural.dll'
$camera = Join-Path $build "Rightpad.Face.Camera\bin\$Configuration\net10.0-windows\TinyVideo.exe"
$worker = Join-Path $output 'TinyVideo.exe'
$prepare = Join-Path $PSScriptRoot 'Test-FaceModel.ps1'
$runtime = Join-Path $taskDirectory 'candidate\natural\runtime'
$manifest = Join-Path $evidence 'observation-files.json'
$ticket = Join-Path $evidence 'observation-ready.json'
if ($Near) { $ticket = Join-Path $evidence 'near-ready.json' }
if ($Official) { $ticket = Join-Path $evidence 'official-ready.json' }
if ($Tail) { $ticket = Join-Path $evidence 'tail-ready.json' }
if ($EyeDetail) { $ticket = Join-Path $evidence 'tail-eyes-ready.json' }
if ($Resolution) { $ticket = Join-Path $evidence 'tail-resolution-ready.json' }
if ($Transfer) { $ticket = Join-Path $evidence 'tail-transfer-ready.json' }
if ($Pixels) { $ticket = Join-Path $evidence 'tail-pixels-ready.json' }
if ($Cues) { $ticket = Join-Path $evidence 'tail-cues-ready.json' }
if ($Lamps) { $ticket = Join-Path $evidence 'tail-lamps-ready.json' }
if ($Trio) { $ticket = Join-Path $evidence 'tail-trio-ready.json' }
$log = if ($View) { 'observation-view.log' } else { 'observation-pipeline.log' }
$work = Join-Path $evidence $(if ($View) { 'observation-01' } else { 'pipeline-work' })
if ((Test-Path -LiteralPath $work) -or (Test-Path -LiteralPath (Join-Path $evidence $log))) {
    throw 'Observation task already used'
}
$checks = @{
    'integration-offline.log'='PASS integration offline'
    'unprompted-model.log'='PASS unprompted model offline'
    'camera-offline.log'='PASS offline'
}
$pass = if ($Tail) { 'PASS Tail offline' } else { 'PASS unprompted pipeline offline' }
if ($EyeDetail) { $pass='PASS Tail eyes offline' }
if ($Resolution) { $pass='PASS Tail resolution offline' }
if ($Transfer) { $pass='PASS Tail transfer offline' }
if ($Pixels) { $pass='PASS Tail pixels offline' }
if ($Cues) { $pass='PASS Tail cues offline' }
if ($Lamps) { $pass='PASS Tail lamps offline' }
if ($Trio) { $pass='PASS Tail trio offline' }
if ($View) { $checks['observation-pipeline.log']=$pass }
if ($Near) {
    $checks['near-offline.log']='PASS near offline'
    $checks['study-profile.log']='PASS lid profile'
}
foreach ($file in $checks.Keys) {
    if ((Get-Content -LiteralPath (Join-Path $evidence $file) -Tail 1) -ne $checks[$file]) { throw "Incomplete $file" }
}
function Assert-ObservationFiles($records) {
    foreach ($item in $records) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
if (!$View) {
    $files = @(Get-Content -LiteralPath (Join-Path $evidence 'unprompted-model-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json)
    $files += @(Get-Content -LiteralPath (Join-Path $evidence 'camera-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json)
    Assert-ObservationFiles $files
    if ($camera -notin $files.Path -or $program -notin $files.Path) { throw 'Missing verified components' }
    [IO.File]::Copy($camera,$worker,$false)
    $files += @(Get-FileHash -LiteralPath @($worker,$PSCommandPath,(Join-Path $PSScriptRoot 'Test-FaceCamera.ps1')))
    $files | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding UTF8
} else {
    $ready = @(Get-Content -LiteralPath $ticket -Raw -Encoding UTF8 | ConvertFrom-Json)
    if ($manifest -notin $ready.Path -or (Join-Path $evidence 'observation-pipeline.log') -notin $ready.Path) { throw 'Missing pipeline approval' }
    Assert-ObservationFiles $ready
    $files = @(Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json)
}
function Assert-ObservationBuild {
    $built = @(Get-ChildItem -LiteralPath $output -Force -Recurse -File)
    if ($built.Count -ne 5 -or ($built | Where-Object { $_.FullName -notin $files.Path }) -or
        $worker -notin $files.Path -or $camera -notin $files.Path -or $program -notin $files.Path -or
        (Get-FileHash -LiteralPath $worker).Hash -ne (Get-FileHash -LiteralPath $camera).Hash) {
        throw 'Unexpected observer build'
    }
    Assert-ObservationFiles $files
    & $prepare -Natural -VerifyOnly
}
Assert-ObservationBuild
$null = New-Item -Path $work -ItemType Directory -ErrorAction Stop
$entry = if ($View) { 'unprompted-view' } else { '--unprompted-pipeline' }
if ($Near) { $entry = if ($View) { 'near-view' } else { '--near-pipeline' } }
if ($Official) {
    if (!(Select-String -LiteralPath (Join-Path $evidence 'near-offline.log') -Pattern '^PASS direct scores offline$' -Quiet)) {
        throw 'Missing direct score test'
    }
    $entry = if ($View) { 'official-view' } else { '--official-pipeline' }
    if ($Simple) {
        if (!(Select-String -LiteralPath (Join-Path $evidence 'near-offline.log') -Pattern '^PASS A1 A2 A3 A4 offline$' -Quiet)) {
            throw 'Missing comparison tests'
        }
        $entry = 'simple-view'
    }
    if ($LeftStudy) {
        if (!(Select-String -LiteralPath (Join-Path $evidence 'near-offline.log') -Pattern '^PASS A4 L1 L2 L3 offline$' -Quiet)) {
            throw 'Missing left comparison tests'
        }
        $entry = 'left-view'
    }
    if ($RightStudy) {
        if (!(Select-String -LiteralPath (Join-Path $evidence 'near-offline.log') -Pattern '^PASS L3 R1 R2 offline$' -Quiet)) {
            throw 'Missing right comparison tests'
        }
        $entry = 'right-view'
    }
    if ($HoldStudy) {
        if (!(Select-String -LiteralPath (Join-Path $evidence 'near-offline.log') -Pattern '^PASS B1 B2 B3 offline$' -Quiet)) {
            throw 'Missing duration tests'
        }
        $entry = 'hold-view'
    }
}
if ($Lights) {
    if (!(Select-String -LiteralPath (Join-Path $evidence 'near-offline.log') -Pattern '^PASS paired lights offline$' -Quiet)) {
        throw 'Missing lights verification'
    }
    $entry = 'lights-view'
}
$originalInstance = $env:RIGHTPAD_TAIL_INSTANCE
if ($Tail) {
    $entry = if ($Resolution) { '--tail-resolution-pattern' } elseif ($EyeDetail) { '--tail-eyes-pattern' } else { '--tail-pattern' }
    if ($Transfer) { $entry='--tail-transfer-pattern' }
    if ($Pixels) { $entry='--tail-pixels-pattern' }
    if ($Cues) { $entry='--tail-cues-pattern' }
    if ($Lamps) { $entry='--tail-lamps-pattern' }
    if ($Trio) {
        $nearLog=Get-Content -LiteralPath (Join-Path $evidence 'near-offline.log') -Encoding UTF8
        if (!($nearLog -contains 'PASS A1 A2 A3 A4 offline') -or
            !($nearLog -contains 'PASS A4 L1 L2 L3 offline')) { throw 'Missing original comparison tests' }
        $entry='--tail-trio-pattern'
    }
    if ($View) {
        $devices = @(pnputil.exe /enum-devices /connected /class Camera)
        $matchesTail = @($devices | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
        if ($LASTEXITCODE -ne 0 -or $matchesTail.Count -ne 1 -or !($devices -match 'OBSBOT Tail 2S Camera\s*$')) {
            throw 'Missing or ambiguous Tail 2S camera'
        }
        $env:RIGHTPAD_TAIL_INSTANCE = $matchesTail[0].Matches[0].Groups[1].Value
        $entry = if ($Resolution) { 'tail-resolution-view' } elseif ($EyeDetail) { 'tail-eyes-view' } else { 'tail-view' }
        if ($Transfer) { $entry='tail-transfer-view' }
        if ($Pixels) { $entry='tail-pixels-view' }
        if ($Cues) { $entry='tail-cues-view' }
        if ($Lamps) { $entry='tail-lamps-view' }
        if ($Trio) { $entry='tail-trio-view' }
    }
}
try { Invoke-Recorded 'dotnet' @($program,$entry,$runtime,$work) $log }
finally {
    if ($Tail -and $View) { $env:RIGHTPAD_TAIL_INSTANCE = $originalInstance }
    Assert-ObservationBuild
}
$lines = Get-Content -LiteralPath (Join-Path $evidence $log) -Encoding UTF8
$summary = Join-Path $work 'observation-summary.txt'
if ($Pixels) {
    $sourceName=if ($View) { 'TailUhd60' } else { 'PatternBenchRate60' }
    $complete=!$View -or ($lines -contains 'TAIL retained')
    if ($Lamps -and !$View -and (!($lines -match '^PASS dual lamps,') -or
        !($lines -match '^PASS lamps v2 early lead,') -or
        !($lines -match '^PASS lamps v3 partial recovery,') -or
        !($lines -match '^PASS lamps v4 sustained direction,') -or
        !($lines -match '^PASS lamps v5 hybrid,') -or
        !($lines -match '^PASS hybrid native projection,') -or
        !($lines -match '^PASS motion profiles,') -or
        !($lines -match '^PASS motion cross-check,') -or
        !($lines -match '^PASS motion timing,') -or
        !($lines -match '^PASS motion partial,') -or
        !($lines -match '^PASS personal comparison,') -or
        (!$Trio -and !($lines -contains 'PASS Tail two lamps layout and clear')) -or
        !($lines -contains 'PASS Tail 4K shared, 30s no target, lamps off, release'))) { throw 'Missing lamp tests' }
    if ($Trio -and !$View -and (!($lines -match '^PASS Tail trio original rows,') -or
        !($lines -contains 'PASS Tail trio layout and clear') -or
        !($lines -contains 'PASS Tail trio empty, all six lamps off'))) { throw 'Missing trio tests' }
    if ($Cues -and !$View -and (!($lines -match '^PASS eye cues,') -or
        !($lines -match '^PASS lamps v4 sustained direction,') -or
        !($lines -match '^PASS guided native projection,') -or
        !($lines -match '^PASS guided motion,') -or
        !($lines -match '^PASS motion profiles,') -or
        !($lines -match '^PASS motion cross-check,') -or
        !($lines -match '^PASS motion timing,') -or
        !($lines -match '^PASS personal comparison,') -or
        !($lines -contains 'PASS Tail 4K shared, 29s four cues, no target, no lights, release'))) { throw 'Missing cue tests' }
    $events=@($lines -match '^(MODEL pid=|READY source=|TRANSFER |EXIT pid=|MODEL_EXIT pid=)')
    $pattern="^MODEL pid=(\d+) [^|]*\|READY source=$sourceName pid=(\d+) width=3840 height=2160 rate=60/1 [^|]*\|EXIT pid=\2 ack=True forced=False code=0\|MODEL_EXIT pid=\1 ack=True forced=False code=0$"
    if (($complete -and ($events.Count -ne 4 -or @($lines -match '^VIDEO frames=').Count -ne 1)) -or
        ($events.Count -gt 0 -and ($events -join '|') -notmatch $pattern) -or
        (!$View -and (!($lines -match '^PASS pixel bands,') -or ($lines -match '^TAIL clicked') -or
        (Test-Path -LiteralPath (Join-Path $work 'tail-summary.txt'))))) { throw 'Unexpected pixel sequence' }
    if ($View -and $complete) {
        $result=Get-Content -LiteralPath (Join-Path $work 'tail-summary.txt') -Encoding UTF8
        if ($Lamps -and (@($result -match '^LAMPS v=5 .* motionWindows=\d+ strictWindows=\d+ assisted=\d+,\d+$').Count -ne 1 -or
            ($result -match '^(CUE |SHADOW )'))) { throw 'Incomplete lamp summary' }
        if ($Trio -and (@($result -match '^TRIO frames=').Count -ne 1 -or
            @($result -match '^GROUP ms=200 ').Count -ne 1 -or
            (($result -match '^ROW (A4|L3|V5) left=\d+ right=\d+$' | ForEach-Object { ($_ -split ' ')[1] }) -join ',') -ne 'A4,L3,V5')) {
            throw 'Incomplete trio summary'
        }
        if ($Cues) {
            $order='rest,left1,relax1,right1,relax2,left2,relax3,right2,finish'
            foreach ($label in 'CUE','REVIEW','FLOW') {
                if ((($result -match "^$label " | ForEach-Object { ($_ -split ' ')[1] }) -join ',') -ne $order) {
                    throw 'Incomplete cue summary'
                }
            }
            if (@($result -match '^SHADOW LAMPS v=4 ').Count -ne 1 -or ($result -match '^LAMPS ') -or
                @($result -match '^flowLeft ').Count -ne 9 -or @($result -match '^flowRight ').Count -ne 9 -or
                @($result -match '^leadLeft ').Count -ne 9 -or @($result -match '^leadRight ').Count -ne 9) {
                throw 'Incomplete guided comparison'
            }
        }
        if (@($result -match '^PIXELS frames=').Count -ne 1 -or @($result -match '^PIXEL (left|right) located=').Count -ne 2 -or
            @($result -match '^RESOLUTION sourceHeight=2160 ').Count -ne 1) { throw 'Incomplete pixel summary' }
    }
}
if ($Transfer) {
    $sourceName=if ($View) { 'TailUhd60' } else { 'PatternUhdRate60' }
    $complete=!$View -or ($lines -contains 'TAIL retained')
    $events=@($lines -match '^(MODEL pid=|READY source=|TRANSFER |EXIT pid=|MODEL_EXIT pid=)')
    $pattern="^MODEL pid=(\d+) [^|]*\|READY source=$sourceName pid=(\d+) width=3840 height=2160 rate=60/1 [^|]*\|(TRANSFER switched in stream\|(TRANSFER complete\|)?)?EXIT pid=\2 ack=True forced=False code=0\|MODEL_EXIT pid=\1 ack=True forced=False code=0$"
    if (($complete -and ($events.Count -ne 6 -or @($lines -match '^VIDEO frames=').Count -ne 1)) -or
        ($events.Count -gt 0 -and ($events -join '|') -notmatch $pattern) -or
        @($lines -match '^MODEL pid=').Count -gt 1 -or @($lines -match '^READY source=').Count -gt 1 -or
        ($lines -match '^READ_ONLY ') -or (!$View -and ($lines -match '^TAIL clicked'))) { throw 'Unexpected transfer sequence' }
    if ($View -and $complete) {
        $result=Get-Content -LiteralPath (Join-Path $work 'tail-summary.txt') -Encoding UTF8
        if ((($result -match '^TRANSFER ') -join ',') -ne 'TRANSFER pipe,TRANSFER shared' -or
            @($result -match '^RESOLUTION sourceHeight=2160 ').Count -ne 2 -or
            @($result -match '^pickupMs ').Count -ne 2) { throw 'Incomplete transfer summary' }
    }
}
if ($Resolution) {
    $full = !$View -or ($lines -contains 'TAIL retained')
    $names = if ($View) { @('Tail60','TailUhd60') } else { @('PatternGuideRate60','PatternUhdRate60') }
    $step=0
    foreach ($line in $lines) {
        if ($line -match '^(MODEL|READY source=\S+|EXIT|MODEL_EXIT) pid=(\d+)') {
            $part=[int][math]::Floor($step/4)
            if ($part -gt 1) { throw 'Unexpected additional worker' }
            $k=$step%4
            $expected=@('MODEL',"READY source=$($names[$part])",'EXIT','MODEL_EXIT')
            if ($Matches[1] -ne $expected[$k]) { throw 'Unexpected resolution worker order' }
            $procId=$Matches[2]
            if ($k -eq 0) { $modelId=$procId }
            if ($k -eq 1) {
                $videoId=$procId
                $size=@('1920 height=1080','3840 height=2160')[$part]
                if (!$line.Contains("width=$size ")) { throw 'Wrong stream size' }
            }
            if ($k -ge 2) {
                $wanted=if ($k -eq 2) { $videoId } else { $modelId }
                if ($procId -ne $wanted -or !$line.EndsWith('ack=True forced=False code=0')) { throw 'Unclean resolution release' }
            }
            $step++
        }
    }
    if (($full -and $step -ne 8) -or $step%4 -ne 0) { throw 'Incomplete resolution sequence' }
}
if ($Official -and (!$View -or $lines -match '^READY source=') -and
    !($lines -contains 'DIRECT RFB1 eyeBlinkLeft eyeBlinkRight')) { throw 'Direct output missing' }
if (!$Tail -and $Near -and (!$View -or $lines[-1] -eq 'PASS observation complete') -and
    !($lines -match '^ORIENTATION raw clockwise=36 mirror=False$')) { throw 'Missing near orientation' }
if (!$View) {
    if ($lines[-1] -ne $pass -or (!$Transfer -and !$Pixels -and !($lines -match '^READY source=PatternGuideRate60 ')) -or
        !($lines -match '^EXIT pid=\d+ ack=True forced=False code=0$') -or
        !($lines -match '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$') -or (Test-Path -LiteralPath $summary)) {
        throw 'Incomplete pipeline'
    }
    if ($TransferTest) {
        $benchLog='uhd-transfer.log'
        if (Test-Path -LiteralPath (Join-Path $evidence $benchLog)) { throw 'Used benchmark' }
        try { Invoke-Recorded 'dotnet' @($program,'--uhd-transfer-offline',$runtime,$work) $benchLog }
        finally { Assert-ObservationBuild }
        $bench=Get-Content -LiteralPath (Join-Path $evidence $benchLog) -Encoding UTF8
        if ($bench[-1] -ne 'PASS UHD transfer offline' -or
            @($bench -match '^PASS UHD complete BGRA fixture$').Count -ne 4 -or
            @($bench -match '^BENCH round=[1-4] mode=(shared|pipe) warm=20 results=120 ').Count -ne 4 -or
            @($bench -match '^READY source=PatternBenchRate60 pid=\d+ width=3840 height=2160 rate=60/1 ').Count -ne 4 -or
            ($bench -match '^READY source=(?!PatternBenchRate60 )') -or ($bench -match '^TAIL clicked')) { throw 'Incomplete UHD evidence' }
        foreach ($kind in 'READY source=PatternBenchRate60','MODEL') {
            $starts = @($bench -match "^$kind pid=")
            $exitName = if ($kind -eq 'MODEL') { 'MODEL_EXIT' } else { 'EXIT' }
            if ($starts.Count -ne 4) { throw 'Unexpected benchmark workers' }
            foreach ($start in $starts) {
                $id=[regex]::Match($start,'pid=\d+').Value
                if (!($bench -contains "$exitName $id ack=True forced=False code=0")) { throw 'Unverified benchmark release' }
            }
        }
        Write-Output "PASS no-device benchmark only $evidence"
        return
    }
    $proof = @($manifest,(Join-Path $evidence $log))
    if ($Near) { $proof += @((Join-Path $evidence 'near-offline.log'),(Join-Path $evidence 'study-profile.log')) }
    Get-FileHash -LiteralPath $proof | ConvertTo-Json | Set-Content -LiteralPath $ticket -Encoding UTF8
    Write-Output "PASS offline observation build $evidence"
} elseif ($Tail) {
    $saved = Test-Path -LiteralPath (Join-Path $work 'tail-summary.txt') -PathType Leaf
    if (($lines -contains 'TAIL retained') -ne $saved -or $lines[-1] -notmatch '^TAIL started=(True|False) failed=False$' -or
        (!$Resolution -and !$Transfer -and !$Pixels -and ($lines -match '^READY source=(?!Tail60 )')) -or ($lines -match '^READ_ONLY ') -or
        @($lines -match '^TAIL clicked$').Count -gt 1) { throw 'Unexpected Tail result' }
    if (!$Resolution -and !$Transfer -and !$Pixels) { foreach ($kind in 'READY source=Tail60','MODEL') {
        $starts = @($lines -match "^$kind pid=")
        $exitName = if ($kind -eq 'MODEL') { 'MODEL_EXIT' } else { 'EXIT' }
        if ($starts.Count -gt 1 -or ($saved -and !$starts.Count)) { throw 'Unexpected worker count' }
        if ($starts.Count) {
            $id = [regex]::Match($starts[0],'pid=\d+').Value
            if (!($lines -contains "$exitName $id ack=True forced=False code=0")) { throw 'Unverified worker exit' }
        }
    }
    }
    Write-Output "PASS Tail window closed. Retained=$saved"
} elseif ($Official) {
    $saved = Test-Path -LiteralPath (Join-Path $work 'simple-summary.txt') -PathType Leaf
    $leftSaved = Test-Path -LiteralPath (Join-Path $work 'left-summary.txt') -PathType Leaf
    $rightSaved = Test-Path -LiteralPath (Join-Path $work 'right-summary.txt') -PathType Leaf
    $holdSaved = Test-Path -LiteralPath (Join-Path $work 'hold-summary.txt') -PathType Leaf
    if (($lines -contains 'HOLD B1 B2 B3') -ne [bool]$HoldStudy -or
        ($lines -contains 'HOLD retained') -ne $holdSaved -or ($holdSaved -and !$HoldStudy)) { throw 'Unexpected duration outcome' }
    if (($lines -contains 'RIGHT L3 R1 R2') -ne [bool]$RightStudy -or
        ($lines -contains 'RIGHT retained') -ne $rightSaved -or ($rightSaved -and !$RightStudy)) { throw 'Unexpected right comparison outcome' }
    if (($lines -contains 'LEFT A4 L1 L2 L3') -ne [bool]$LeftStudy -or
        ($lines -contains 'LEFT retained') -ne $leftSaved -or ($leftSaved -and !$LeftStudy)) { throw 'Unexpected left comparison outcome' }
    if (($lines -contains 'SIMPLE A1 A2 A3 A4') -ne [bool]$Simple -or
        ($lines -contains 'SIMPLE retained') -ne $saved -or ($saved -and !$Simple)) { throw 'Unexpected comparison outcome' }
    if ($lines[-1] -ne 'PASS direct closed' -or (Test-Path -LiteralPath $summary) -or
        (Test-Path -LiteralPath (Join-Path $work 'lights-summary.txt'))) { throw 'Unexpected direct result' }
    if ($lines -match '^READY source=' -and (!($lines -match '^READY source=Rate60Lights ') -or
        !($lines -match '^ORIENTATION raw clockwise=36 mirror=False$') -or
        !($lines -match '^EXIT pid=\d+ ack=True forced=False code=0$'))) { throw 'Unverified camera exit' }
    if ($lines -match '^MODEL pid=' -and !($lines -match '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$')) {
        throw 'Unverified model exit'
    }
} elseif ($Lights) {
    if ($lines[-1] -ne 'PASS lights closed' -or (Test-Path -LiteralPath $summary)) { throw 'Unexpected lights outcome' }
    $diagnostic = Join-Path $work 'lights-summary.txt'
    if (($lines -contains 'LIGHTS retained') -ne (Test-Path -LiteralPath $diagnostic -PathType Leaf)) {
        throw 'Unexpected diagnostics retention'
    }
    if ($lines -match '^READY source=' -and (!($lines -match '^READY source=Rate60Lights ') -or
        !($lines -match '^ORIENTATION raw clockwise=36 mirror=False$') -or
        !($lines -match '^EXIT pid=\d+ ack=True forced=False code=0$'))) { throw 'Unverified camera exit' }
    if ($lines -match '^MODEL pid=' -and !($lines -match '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$')) {
        throw 'Unverified model exit'
    }
} elseif ($lines[-1] -eq 'PASS observation complete') {
    if (!(Test-Path -LiteralPath $summary) -or !($lines -match '^READY source=Rate60 ') -or
        !($lines -match '^EXIT pid=\d+ ack=True forced=False code=0$') -or
        !($lines -match '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$')) { throw 'Unverified exit' }
} elseif ($lines[-1] -ne 'STOP observation discarded' -or (Test-Path -LiteralPath $summary)) {
    throw 'Unexpected observation outcome'
}
