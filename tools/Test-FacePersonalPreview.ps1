# Each mode requires separate evidence. Only the P3o guided trial may offer retention.
param([switch]$View,[switch]$Check,[switch]$Sample,[switch]$Location,[switch]$Tracking,[switch]$RightWatch)
$ErrorActionPreference = 'Stop'
$build = Join-Path $root "builds\windows\$Task"
$bridge = 'Rightpad.Face.PersonalTail'
$bin = Join-Path $build "$bridge\bin\$Configuration\net10.0-windows"
$video = Join-Path $build "Rightpad.Face.Camera\bin\$Configuration\net10.0-windows\TinyVideo.exe"
$package = Join-Path $taskDirectory 'candidate\personal-preview'
$program = Join-Path $package "$bridge.dll"
$worker = Join-Path $package 'TinyVideo.exe'
$manifest = Join-Path $evidence 'preview-files.json'
$ready = Join-Path $evidence 'preview-ready.json'
$pattern = Join-Path $evidence 'preview-pattern.log'
$work = Join-Path $evidence $(if ($View) { 'preview-once' } else { 'preview-pattern' })
$log = if ($View) { 'preview-view.log' } else { 'preview-pattern.log' }
if ($Check) {
    $work = Join-Path $evidence $(if ($View) { 'check-once' } else { 'check-pattern' })
    $log = if ($View) { 'check-view.log' } else { 'check-pattern.log' }
    $checkTicket = Join-Path $evidence 'check-ready.json'
    $checkLog = Join-Path $evidence 'check-pattern.log'
    $workerManifest = Join-Path $evidence 'worker-files.json'
    $prepare = Join-Path $PSScriptRoot 'Test-FaceModel.ps1'
}
if ($Sample -or $Location -or $Tracking) {
    if (!$Check) { throw 'Joint check required' }
    $work = Join-Path $evidence $(if ($View) { 'sample-once' } else { 'sample-pattern' })
    $log = if ($View) { 'sample-view.log' } else { 'sample-pattern.log' }
    $sampleLog = Join-Path $evidence 'sample-pattern.log'
    $sampleTicket = Join-Path $evidence 'sample-ready.json'
    $library = Join-Path $taskDirectory 'candidate\My-Eye-Data.cmd'
}
if ($Location -or $Tracking) {
    if ($Sample) { throw 'Location cannot retain samples' }
    $work = Join-Path $evidence $(if ($View) { 'location-once' } else { 'location-pattern' })
    $log = if ($View) { 'location-view.log' } else { 'location-pattern.log' }
    $locationLog = Join-Path $evidence 'location-pattern.log'
    $locationTicket = Join-Path $evidence 'location-ready.json'
}
if ($Tracking) {
    if ($Location) { throw 'Separate tracking task required' }
    $work = Join-Path $evidence $(if ($View) { 'tracking-once' } else { 'tracking-pattern' })
    $log = if ($View) { 'tracking-view.log' } else { 'tracking-check.log' }
    $trackLog = Join-Path $evidence 'tracking-check.log'
    $trackKernel = Join-Path $evidence 'tracking-pattern.log'
    $trackTicket = Join-Path $evidence 'tracking-ready.json'
}
if ($RightWatch) {
    $verb = if ($View) { 'View' } else { 'Test' }
    $watchKind = if ($imagingWatch) { 'ImagingWatch' } else { 'PersonalRightWatch' }
    $key = if ($imagingWatch) { 'imaging' } else { 'right' }
    $tag = if ($imagingWatch) { 'P3v' } else { 'P3t' }
    $fixtureEnd = if ($imagingWatch) { 'PASS P3v imaging fixtures' } else { 'PASS P3s constructed only' }
    $expectedPattern = if ($imagingWatch) { 'PASS P3v native pattern no face, no measurement, released' } else { 'PASS P3t native pattern no face, no report, no recorder, released' }
    $marker = Join-Path $root "test-results\20261226-face-personal-$watchStage-used"
    if (!$Check -or $Sample -or $Location -or $Tracking -or $Action -ne "$($verb)Face$watchKind" -or
        $Task -cnotmatch "^20261226-face-personal-$watchStage-r[1-9][0-9]*$" -or (Test-Path -LiteralPath $marker)) {
        throw 'Expected a matching unused one-time observation task'
    }
    $work = Join-Path $evidence $(if ($View) { "$key-once" } else { "$key-pattern" })
    $log = if ($View) { "$key-view.log" } else { "$key-pattern.log" }
    $rightTicket = Join-Path $evidence "$key-ready.json"
    $rightCheck = Join-Path $evidence "$key-check.log"
    $rightPattern = Join-Path $evidence "$key-pattern.log"
    if ((Get-Content -LiteralPath $rightCheck -Tail 1) -ne $fixtureEnd) {
        throw 'Right observation fixture required'
    }
}
if ($View -and ((Test-Path -LiteralPath (Join-Path $evidence 'right-once')) -or
    (Test-Path -LiteralPath (Join-Path $evidence 'imaging-once')) -or
    (Test-Path -LiteralPath (Join-Path $evidence 'tracking-once')) -or
    (Test-Path -LiteralPath (Join-Path $evidence 'location-once')) -or
    (Test-Path -LiteralPath (Join-Path $evidence 'sample-once')) -or
    (Test-Path -LiteralPath (Join-Path $evidence 'preview-once')) -or
    (Test-Path -LiteralPath (Join-Path $evidence 'check-once')))) { throw 'Already used for viewing' }
if ((Test-Path -LiteralPath $work) -or (Test-Path -LiteralPath (Join-Path $evidence $log))) {
    throw 'Preview already used'
}
if ((Get-Content -LiteralPath (Join-Path $evidence 'personal-tail.log') -Tail 1) -ne 'PASS P3c constructed Tail bridge only' -or
    (Get-Content -LiteralPath (Join-Path $evidence 'camera-offline.log') -Tail 1) -ne 'PASS offline') {
    throw 'Checked camera and personal Tail builds required'
}
function Assert-PreviewFiles($records) {
    foreach ($item in $records) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "File changed $($item.Path)" }
    }
}
if (!$View -and !$Check) {
    if ((Test-Path -LiteralPath $package) -or (Test-Path -LiteralPath $ready)) { throw 'Fresh package required' }
    $files = @(Get-Content -LiteralPath (Join-Path $evidence 'tail-files.json') -Encoding UTF8 -Raw | ConvertFrom-Json)
    $files += @(Get-Content -LiteralPath (Join-Path $evidence 'camera-files.json') -Encoding UTF8 -Raw | ConvertFrom-Json)
    $files += @(Get-FileHash -LiteralPath @($PSCommandPath,(Join-Path $PSScriptRoot 'Test-FaceCamera.ps1'),
        (Join-Path $evidence 'camera-offline.log'),(Join-Path $evidence 'personal-tail.log')))
    Assert-PreviewFiles $files
    $null = New-RightpadDirectory $package
    $source = @(Get-ChildItem -LiteralPath $bin -Force -File) + @(Get-Item -LiteralPath $video)
    foreach ($file in $source) {
        if ($file.FullName -notin $files.Path) { throw 'Unverified component' }
        $dest = Join-Path $package $file.Name
        [IO.File]::Copy($file.FullName,$dest,$false)
        if ((Get-FileHash -LiteralPath $dest).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) { throw 'Copy changed' }
        $files += @(Get-FileHash -LiteralPath $dest)
    }
    $files | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding UTF8
} else {
    $proof = @(Get-Content -LiteralPath $ready -Raw -Encoding UTF8 | ConvertFrom-Json)
    if ($manifest -notin $proof.Path -or $pattern -notin $proof.Path -or
        (Get-Content -LiteralPath $pattern -Tail 1) -ne 'PASS P3e preview pattern only') { throw 'Preview checks incomplete' }
    Assert-PreviewFiles $proof
    $files = @(Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json)
}
function Assert-PreviewPackage {
    Assert-PreviewFiles $files
    $built = @(Get-ChildItem -LiteralPath $package -Force -Recurse)
    if ($program -notin $files.Path -or $worker -notin $files.Path -or $video -notin $files.Path -or
        ($built | Where-Object { $_.FullName -notin $files.Path -or
         $_.Name -notmatch '^(TinyVideo\.exe|Rightpad\.Face\.(Natural|PersonalWindow|PersonalReplay|PersonalTail)\.(dll|pdb|deps\.json|runtimeconfig\.json))$' }) -or
        (Get-FileHash -LiteralPath $video).Hash -ne (Get-FileHash -LiteralPath $worker).Hash) { throw 'Unexpected preview package' }
}
Assert-PreviewPackage
$mode = '--preview-pattern'
if ($Check) {
    if ((Get-Content -LiteralPath (Join-Path $evidence 'personal-worker.log') -Tail 1) -ne 'PASS P3d local model generated frames only') {
        throw 'Model fixture required'
    }
    if ($View -or $Sample -or $Location -or $Tracking -or $RightWatch) {
        $checkProof = @(Get-Content -LiteralPath $checkTicket -Raw -Encoding UTF8 | ConvertFrom-Json)
        if ($ready -notin $checkProof.Path -or $checkLog -notin $checkProof.Path -or $workerManifest -notin $checkProof.Path -or
            (Get-Content -LiteralPath $checkLog -Tail 1) -ne 'PASS P3f pattern only') { throw 'Check proof missing' }
        Assert-PreviewFiles $checkProof
    }
    $modelFiles = @(Get-Content -LiteralPath $workerManifest -Raw -Encoding UTF8 | ConvertFrom-Json)
    Assert-PreviewFiles $modelFiles
    & $prepare -Natural -VerifyOnly
    if (($Sample -and $View) -or $Location -or $Tracking) {
        $sampleProof = @(Get-Content -LiteralPath $sampleTicket -Raw -Encoding UTF8 | ConvertFrom-Json)
        if ($checkTicket -notin $sampleProof.Path -or $sampleLog -notin $sampleProof.Path -or $library -notin $sampleProof.Path -or
            (Get-Content -LiteralPath $sampleLog -Tail 1) -ne 'PASS P3o pattern only') { throw 'Sample proof missing' }
        Assert-PreviewFiles $sampleProof
    }
    if (($Location -and $View) -or $Tracking) {
        $proof = @(Get-Content -LiteralPath $locationTicket -Raw -Encoding UTF8 | ConvertFrom-Json)
        if ($sampleTicket -notin $proof.Path -or $locationLog -notin $proof.Path -or
            (Get-Content -LiteralPath $locationLog -Tail 1) -ne 'PASS P3h pattern only') { throw 'Location proof missing' }
        Assert-PreviewFiles $proof
    }
    if ($Tracking) {
        if ((Get-Content -LiteralPath $trackKernel -Tail 1) -ne 'PASS P3i constructed UHD tracking only') { throw 'Missing kernel tests' }
        if ($View) {
            $proof = @(Get-Content -LiteralPath $trackTicket -Raw -Encoding UTF8 | ConvertFrom-Json)
            if ($locationTicket -notin $proof.Path -or $trackKernel -notin $proof.Path -or $trackLog -notin $proof.Path -or
                (Get-Content -LiteralPath $trackLog -Tail 1) -ne 'PASS P3j pattern only') { throw 'Missing tracking tests' }
            Assert-PreviewFiles $proof
        }
    }
    $mode = if ($RightWatch) { "--$key-pattern" } elseif ($Tracking) { '--tracking-pattern' } elseif ($Location) { '--location-pattern' } elseif ($Sample) { '--sample-pattern' } else { '--check-pattern' }
    if ($RightWatch) {
        $natural = Join-Path $taskDirectory 'candidate\natural'
        $rightPaths = @($checkTicket,$checkLog,$ready,$manifest,$workerManifest,$rightCheck,$rightPattern,
            (Join-Path $PSScriptRoot 'ArtifactPaths.ps1'),(Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source,
            (Join-Path $natural 'runtime\natural.py'),(Join-Path $natural 'runtime\python.exe'),
            (Join-Path $natural 'model\face_landmarker.task')) +
            @(Get-ChildItem -LiteralPath $package -File -Force | ForEach-Object FullName)
        if ($View) {
            $rightProof = @(Get-Content -LiteralPath $rightTicket -Raw -Encoding UTF8 | ConvertFrom-Json)
            if ((Compare-Object $rightPaths $rightProof.Path) -or
                (Get-Content -LiteralPath $rightPattern -Tail 1) -cne "PASS $tag pattern only") {
                throw 'Missing right observation verification'
            }
            Assert-PreviewFiles $rightProof
            if ((Get-Content -LiteralPath (Join-Path $evidence "$key-proof.log") -Tail 1) -cne
                ("PASS $tag verified offline " + (Get-FileHash -LiteralPath $rightTicket).Hash)) { throw 'Right preflight missing' }
        }
    }
}
$before = $env:RIGHTPAD_TAIL_INSTANCE
try {
    if ($View) {
        if (![Environment]::UserInteractive -or
            (Get-Process -Id $PID).SessionId -notin @(Get-Process -Name explorer | ForEach-Object SessionId)) {
            throw 'Interactive desktop required'
        }
        $devices = @(pnputil.exe /enum-devices /connected /class Camera)
        $tail = @($devices | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
        if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
            throw 'Missing or ambiguous Tail 2S'
        }
        $env:RIGHTPAD_TAIL_INSTANCE = $tail[0].Matches[0].Groups[1].Value
        $mode = if ($RightWatch) { "--$key-once" } elseif ($Tracking) { '--tracking-once' } elseif ($Location) { '--location-once' } elseif ($Sample) { '--sample-once' } elseif ($Check) { '--check-once' } else { '--preview-once' }
    }
    $null = New-Item -ItemType Directory -Path $work -ErrorAction Stop
    if ($RightWatch -and $View) {
        # Keep only worker identities, release status and window lifecycle.
        # No transcript, screenshots, video diagnostics or participant data.
        & dotnet $program $mode $work 2>&1 | ForEach-Object {
            $line = "$_"
            if ($line -cmatch '^(READY source=TailUhd60 pid=\d+ width=3840 height=2160 |MODEL pid=\d+ official=1\.4\.0 VIDEO=1 CPU=1 )') {
                $Matches[1] + 'checked'
            } elseif ($imagingWatch -and $line -cmatch '^IMAGING stop=(Focus|Closed|Stalled|Deadline|Heartbeat|Worker|PreviewTimeout|NoFreshFrame|Failure)$') {
                $line
            } elseif ($line -cmatch '^((MODEL_)?EXIT pid=\d+ ack=(True|False) forced=(True|False) code=-?\d+|(RIGHT|IMAGING) waiting for click|STOP P3[tv] (not started|released early)|PASS P3[tv] released complete)$') {
                $line
            } elseif ($line -match '^(FAIL|READ_ONLY|CAPTURE_ERROR)') {
                'FAIL worker or host'
            }
        } | Tee-Object -FilePath (Join-Path $evidence $log)
        if ($LASTEXITCODE -ne 0) { throw 'Right observation failed' }
    } elseif ($Sample -and $View) {
        # Keep even the post-consent counts out of the evidence log.
        $localResult = @()
        & dotnet $program $mode $work 2>&1 | ForEach-Object {
            if ("$_" -like 'LOCAL *') { $localResult += "$_" } else { $_ }
        } | Tee-Object -FilePath (Join-Path $evidence $log)
        if ($LASTEXITCODE -ne 0) { throw 'Guided observation failed' }
    } else {
        Invoke-Recorded 'dotnet' @($program,$mode,$work) $log
    }
} finally {
    if ($View) { $env:RIGHTPAD_TAIL_INSTANCE = $before }
    Assert-PreviewPackage
    if ($RightWatch -and $View) { Assert-PreviewFiles $rightProof }
    if ($Check) {
        Assert-PreviewFiles $modelFiles
        & $prepare -Natural -VerifyOnly
    }
}
$lines = Get-Content -LiteralPath (Join-Path $evidence $log) -Encoding UTF8
if ($Check) {
    if ($RightWatch -and $View) {
        if ((Get-Item -LiteralPath $marker).Length -ne 0) { throw 'Bad right observation marker' }
        if ($lines[-1] -eq "STOP $tag not started" -and !($lines -match '^(MODEL|READY|EXIT)')) {
            Write-Output 'STOP no preview requested'
            return
        }
    }
    if ($Sample -and $View -and $lines[-1] -eq 'STOP sample not started' -and !($lines -match '^(READY|MODEL|EXIT)')) {
        Write-Output 'STOP sample not started'
        return
    }
    if ($View -and $lines[-1] -eq 'STOP check not started' -and !($lines -match '^(READY|MODEL|EXIT)')) {
        Write-Output 'STOP check not started'
        return
    }
    $sourceName = if ($View) { 'TailUhd60' } else { 'PatternBenchRate60' }
    $starts = @($lines -match "^READY source=$sourceName pid=\d+ width=3840 height=2160 ")
    $exits = @($lines -match '^EXIT pid=\d+ ack=True forced=False code=0$')
    $models = @($lines -match '^MODEL pid=\d+ official=1\.4\.0 VIDEO=1 CPU=1 ')
    $closed = @($lines -match '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$')
    if ($starts.Count -ne 1 -or $exits.Count -ne 1 -or $models.Count -ne 1 -or $closed.Count -ne 1 -or
        $starts[0].Split(' ')[2] -ne $exits[0].Split(' ')[1] -or $models[0].Split(' ')[1] -ne $closed[0].Split(' ')[1] -or
        ($lines -match '^(FAIL|READ_ONLY|CAPTURE_ERROR)')) { throw 'Incomplete check or release' }
    if ($RightWatch -and !$View) {
        if ($lines[-1] -cne "PASS $tag pattern only" -or
            !($lines -ccontains $expectedPattern) -or
            ($lines -match '^(LOCAL|SAMPLE|COVERAGE|TRACKING|LOCATION) ') -or
            (Test-Path -LiteralPath $rightTicket)) { throw 'Incomplete right observation pattern' }
        Get-FileHash -LiteralPath $rightPaths | ConvertTo-Json | Set-Content -LiteralPath $rightTicket -Encoding UTF8
        Invoke-Recorded 'dotnet' @($program,"--$key-proof",$evidence) "$key-proof.log"
        if ((Get-Content -LiteralPath (Join-Path $evidence "$key-proof.log") -Tail 1) -cne
            ("PASS $tag verified offline " + (Get-FileHash -LiteralPath $rightTicket).Hash)) { throw 'Right preflight failed' }
        Write-Output "PASS $tag checked observation, no hardware. $evidence"
        return
    }
    if ($Tracking -and !$View) {
        if ($lines[-1] -ne 'PASS P3j pattern only' -or
            !($lines -match '^PASS tracking native 4K shared CPU no opening, no prompts, aggregate only$') -or
            ($lines -match '^(LOCAL|TRACKING|BLIND|MISS|COVERAGE|SAMPLE) ')) { throw 'Incomplete tracking check' }
        foreach ($case in 'complete','clear','lost','focus','cancel','fault') {
            if (@($lines -match "^PASS tracking $case rows=0 prompts=0$").Count -ne 1) { throw "Missing tracking fixture $case" }
        }
        Get-FileHash -LiteralPath @($locationTicket,$trackKernel,$trackLog) | ConvertTo-Json | Set-Content -LiteralPath $trackTicket -Encoding UTF8
        Write-Output "PASS P3j tracking ready, no hardware. $evidence"
        return
    }
    if ($Location -and !$View) {
        if ($lines[-1] -ne 'PASS P3h pattern only' -or
            !($lines -match '^PASS native 4K pattern, shared, CPU, no opening, no prompts, aggregate only$') -or
            ($lines -match '^(LOCAL|COVERAGE|LOCATION|LOCATE) ')) { throw 'Incomplete location check' }
        foreach ($case in 'quick','position','scale','noReturn','unstable','lost','focus','fault','cancel') {
            if (@($lines -match "^PASS location $case rows=0$").Count -ne 1) { throw "Missing location fixture $case" }
        }
        Get-FileHash -LiteralPath @($sampleTicket,$locationLog) | ConvertTo-Json | Set-Content -LiteralPath $locationTicket -Encoding UTF8
        Write-Output "PASS P3h location ready, no hardware. $evidence"
        return
    }
    if ($Sample -and !$View) {
        foreach ($case in 'once','decline','focus','interrupt','failed-exit','long-loss','unstable','moved','scale','cancel','empty','trailing','no-sites','keep') {
            if (@($lines -match "^PASS sample $case$").Count -ne 1) { throw "Missing sample fixture $case" }
        }
        foreach ($case in 'deadline','silent','focus','cancel','just-in-time') {
            if (@($lines -match "^PASS opening $case$").Count -ne 1) { throw "Missing opening fixture $case" }
        }
        if ($lines[-1] -ne 'PASS P3o pattern only' -or @($lines -match '^PASS sample ').Count -ne 14 -or
            !($lines -match '^PASS P3o adaptive fixture, delayed cue, natural recovery, deadline, redaction, replay, consent and exit$') -or
            @($lines -match '^PASS adaptive ').Count -ne 8 -or
            !($lines -match '^PASS opening native timeout 15000 ms all missing$') -or
            !($lines -match '^LOCATION_STOP Opening$') -or
            !($lines -match '^PASS segmented independent replay, fixed sites, four pairs, withheld prompts, redaction, trailing loss$') -or
            !($lines -match '^PASS private replay DPAPI tamper expiry delete recovery$') -or
            !($lines -match '^PASS native 4K pattern, shared, CPU, no face, no summary, clean release$') -or
            ($lines -match '^(LOCAL|COVERAGE) ') -or (Test-Path -LiteralPath $library)) { throw 'Incomplete trial checks' }
        $hostPath = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
        if ($hostPath -notmatch '^[a-zA-Z]:[a-zA-Z0-9\\_. -]+\\dotnet.exe$') { throw 'Expected local dotnet' }
        @('@echo off',('"' + $hostPath + '" "%~dp0personal-preview\Rightpad.Face.PersonalWindow.dll" --eye-library')) |
            Set-Content -LiteralPath $library -Encoding Ascii
        Get-FileHash -LiteralPath @($checkTicket,$sampleLog,$library) | ConvertTo-Json | Set-Content -LiteralPath $sampleTicket -Encoding UTF8
        Write-Output "PASS P3o sample ready, no hardware. $evidence"
        return
    }
    if (!$View) {
        if ($lines[-1] -ne 'PASS P3f pattern only' -or @($lines -match '^PASS check .* rows=0 cues=0 ').Count -ne 4 -or
            !($lines -match '^PASS native 4K pattern, shared, CPU, no face, no summary, clean release$') -or
            ($lines -match '^COVERAGE ')) { throw 'Incomplete combined verification' }
        Get-FileHash -LiteralPath @($ready,$workerManifest,$checkLog) | ConvertTo-Json | Set-Content -LiteralPath $checkTicket -Encoding UTF8
        Write-Output "PASS P3f check ready, no hardware. $evidence"
        return
    }
    foreach ($file in (Get-ChildItem -LiteralPath $work -Recurse -File -Force)) {
        if ($file.FullName -eq (Join-Path $work 'used') -and $file.Length -eq 0) { continue }
        if ($file.FullName -ne (Join-Path $work 'mpl\fontlist-v3.11.0.json') -or
            (Get-Content -LiteralPath $file.FullName -Encoding UTF8 -Raw | ConvertFrom-Json).__class__ -ne 'FontManager') {
            throw 'Unexpected output from check'
        }
    }
    if ($RightWatch) {
        if ($lines[-1] -cnotin "PASS $tag released complete","STOP $tag released early") {
            throw 'Unconfirmed right observation release'
        }
        Write-Output "PASS $tag both workers released, no recording"
        return
    }
    if ($Tracking) {
        if ($lines -match '^(LOCAL|COVERAGE|SAMPLE|PAIRS|EYE|LOCATION|LOCATE) ') { throw 'Unexpected trial activity' }
        if ($lines[-1] -eq 'PASS P3j tracking released') {
            if (@($lines -match '^TRACKING status=(complete|opening|incomplete) .* rows=0$').Count -ne 1) { throw 'Invalid tracking result' }
            foreach ($label in 'MISS','BLIND','LOCAL_TRACK','pairErrorPx','frozenErrorPx','widthErrorPct','trackingMs','seedMs') {
                if (@($lines -match "^$label ").Count -ne 1) { throw "Missing tracking summary $label" }
            }
        } elseif ($lines[-1] -notmatch '^STOP check no summary ' -or ($lines -match '^(TRACKING|MISS|BLIND|LOCAL_TRACK) ')) {
            throw 'Invalid tracking stop'
        }
        Write-Output "PASS tracking workers both released. $evidence"
        return
    }
    if ($Location) {
        if ($lines -match '^(LOCAL|COVERAGE|SAMPLE|PAIRS|EYE) ') { throw 'Unexpected trial activity' }
        if ($lines[-1] -eq 'PASS P3h location released') {
            if (@($lines -match '^LOCATION status=(complete|opening|incomplete) .* rows=0$').Count -ne 1 -or
                @($lines -match '^LOCATE (opening|natural|rightPrompt|leftPrompt) ').Count -ne 4) { throw 'Missing location summary' }
        } elseif ($lines[-1] -notmatch '^STOP check no summary ' -or ($lines -match '^(LOCATE|LOCATION) ')) {
            throw 'Invalid location result'
        }
        Write-Output "PASS location workers both released. $evidence"
        return
    }
    if ($Sample) {
        if ($lines[-1] -notmatch '^PASS P3o released retained=(True|False) state=\w+$' -or
            $localResult.Count -ne [int]($lines[-1] -match 'retained=True') -or ($lines -match '^(LOCAL|COVERAGE) ')) {
            throw 'Incomplete sample result'
        }
        Write-Output "PASS guided workers both released. $evidence"
        Write-Output $localResult
        return
    }
    if ($lines[-1] -eq 'PASS P3f joint check released') {
        if (@($lines -match '^COVERAGE ').Count -ne 1 -or @($lines -match '^PAIRS ').Count -ne 1 -or
            @($lines -match '^EYE ').Count -ne 2) { throw 'Missing coverage' }
    } elseif ($lines[-1] -notmatch '^STOP check no summary ' -or ($lines -match '^COVERAGE ')) { throw 'Invalid result' }
    Write-Output "PASS joint workers both released. $evidence"
    return
}
if ($lines -match '^(MODEL|FAIL|READ_ONLY|CAPTURE_ERROR)') { throw 'Unexpected preview activity' }
if ($View -and $lines[-1] -eq 'STOP preview not started' -and !($lines -match '^(READY|EXIT|PREVIEW source)')) {
    Write-Output 'STOP no preview requested'
    return
}
$sourceName = if ($View) { 'TailUhd60' } else { 'PatternBenchRate60' }
$count = if ($View) { 1 } else { 4 }
$starts = @($lines -match "^READY source=$sourceName pid=\d+ width=3840 height=2160 ")
$exits = @($lines -match '^EXIT pid=\d+ ack=True forced=False code=0$')
if ($starts.Count -ne $count -or $exits.Count -ne $count -or
    @($lines -match "^PREVIEW source=$sourceName shared=True angle=-22 mirror=False model=False$").Count -ne $count -or
    @($lines -match '^PREVIEW draws=.* released=True$').Count -ne $count) { throw 'Incomplete preview evidence' }
for ($i=0;$i -lt $count;$i++) {
    if ($starts[$i].Split(' ')[2] -ne $exits[$i].Split(' ')[1]) { throw 'Wrong camera process' }
}
if (!$View) {
    if ($lines[-1] -ne 'PASS P3e preview pattern only' -or @($lines -match '^PASS preview .* samples=0 cues=0 singleRun=True$').Count -ne 4) {
        throw 'Incomplete pattern verification'
    }
    Get-FileHash -LiteralPath @($manifest,$pattern) | ConvertTo-Json | Set-Content -LiteralPath $ready -Encoding UTF8
    Write-Output "PASS P3e ready, no camera opened. $evidence"
} else {
    if (@(Get-ChildItem -LiteralPath $work -Recurse -Force).Count -ne 1 -or
        (Get-Item -LiteralPath (Join-Path $work 'used')).Length -ne 0) { throw 'Unexpected preview data' }
    if ($lines[-1] -notin 'PASS P3e preview released','STOP preview before first frame') { throw 'Unverified preview' }
    Write-Output "PASS one preview closed, $($files.Count) checks. $evidence"
}
