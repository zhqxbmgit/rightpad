param(
    [ValidateSet('NewTask','TestFaceImaging','TestFaceTail','TestFaceTailMotion','ViewFaceTail','BuildFaceNear','ViewFaceNear','ViewFaceLights','TestFaceOfficial','ViewFaceOfficial','ViewFaceSimple','ViewFaceLeft','ViewFaceRight','ViewFaceHold','BuildWindows','TestWindows','BuildFaceValidation','TestFaceValidation','TestFaceStream','TestFaceManager','TestFaceVectors','TestFacePreview','TestFaceModel','TestFaceObservation','TestFaceCamera','ProbeFaceCamera','ViewFaceCamera','ViewFaceAlignment','TestFaceEyeGuide','ViewFaceEyeGuide','TestFaceNatural','ViewFaceNatural','TestFaceEyes','ViewFaceEyes','TestFaceOptics','ViewFaceOptics','TestFaceCompare','ViewFaceCompare','ViewFaceZoom','TestFaceRates','ProbeFaceRates','ViewFaceRates','TestFaceEyeReplay','TestFaceEyeScreen','TestFaceEyeStudy','TestFaceEyeEvidence','TestFacePersonalStudy','TestFacePersonalReplay','TestFacePersonalReference','TestFacePersonalManagement','TestFacePersonalWindow','TestFacePersonalCurves','TestFacePersonalWhole','ReadFacePersonalWhole','TestFacePersonalCandidates','ReadFacePersonalCandidates','TestFacePersonalSides','ReadFacePersonalSides','ReadFacePersonalCurves','ReadFacePersonalSegments','TestFacePersonalTail','TestFacePersonalRight','ViewFaceImagingWatch','TestFaceImagingWatch','TestFacePersonalRightWatch','ViewFacePersonalRightWatch','TestFacePersonalTracking','TestFacePersonalWorker','TestFacePersonalPreview','ViewFacePersonalPreview','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck','ViewFacePersonalCheck','ViewFacePersonalSample','ViewFacePersonalLocation','ViewFacePersonalTrackCheck','TestFaceLocalReliability','TestFaceUnpromptedStudy','TestFaceEarlyCoverage','TestFaceEarlyDiagnostics','TestFaceEarlyStrategies','TestFaceLidProfile','TestFaceNear','TestFaceUnpromptedIntegration','TestFaceUnpromptedModel','TestFaceUnpromptedObservation','ViewFaceUnpromptedObservation','TestFaceEyeCompare','ViewFaceEyeCompare','TestFaceEyeParallel','ViewFaceEyeParallel','TestFaceEyeJoint','ViewFaceEyeJoint','TestFaceEyeMotion','ViewFaceEyeMotion','BuildNative','TestAndroidJvm','TestRemoteLayoutJava','TestProtocolsJava','Backup')][string]$Action = 'NewTask',
    [string]$Task = ((Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-development'),
    [string]$ArtifactRoot = '',
    [ValidateSet('Debug','Release')][string]$Configuration = 'Release',
    [string[]]$TestArguments = @(),
    [switch]$ReuseDeployedNative,
    [switch]$TailEyes,
    [switch]$TailResolution,
    [switch]$TailTransfer,
    [switch]$TailPixels,
    [switch]$TailCues,
    [switch]$TailLamps,
    [switch]$TailTrio,
    [switch]$UhdTransferTest
)
$ErrorActionPreference = 'Stop'
if ($Action -eq 'TestFacePersonalRight' -and
    ($args.Count -or ($PSBoundParameters.Keys | Where-Object { $_ -notin 'Action','Task','Configuration' }) -or
     $Configuration -cne 'Release' -or $Task -cnotmatch '^20261226-face-personal-p3s-r[1-9][0-9]*$')) {
    throw 'Use a dedicated P3s Release fixture task without overrides.'
}
if ($TailCues -and !$TailPixels) { throw 'Cues require the Tail pixel task' }
if ($TailLamps -and (!$TailPixels -or $TailCues)) { throw 'Lamps require Tail pixels without prompts' }
if ($TailTrio -and !$TailLamps) { throw 'Trio requires Tail lamps' }
if ($TailPixels -and ($TailResolution -or $TailEyes -or $UhdTransferTest -or $TailTransfer -or $Action -notin 'TestFaceTail','ViewFaceTail')) { throw 'Separate Tail pixel task required' }
if ($TailTransfer -and ($TailResolution -or $TailEyes -or $UhdTransferTest -or $Action -notin 'TestFaceTail','ViewFaceTail')) { throw 'Separate Tail transfer task required' }
if ($UhdTransferTest -and ($Action -ne 'TestFaceTail' -or !$TailResolution)) { throw 'Offline Tail resolution only' }
if ($TailEyes -and $Action -notin 'TestFaceTail','ViewFaceTail') { throw 'Tail eyes requires Tail verification or view' }
if ($TailResolution -and ($TailEyes -or $Action -notin 'TestFaceTail','ViewFaceTail')) { throw 'Separate Tail resolution task required' }
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot $ArtifactRoot
if ($Action -eq 'TestFaceImaging' -and
    ($args.Count -or ($PSBoundParameters.Keys | Where-Object { $_ -notin 'Action','Task','Configuration' }) -or
     $Configuration -cne 'Release' -or $Task -cnotmatch '^20261226-face-imaging-p3u-r[1-9][0-9]*$' -or
     $root -cne 'C:\rightpad-artifacts' -or (Test-Path -LiteralPath (Join-Path $root "test-results\$Task")) -or
     (Test-Path -LiteralPath (Join-Path $root "builds\windows\$Task")) -or
     (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source -ine
        (Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'))) {
    throw 'Use a fresh local P3u imaging fixture task with the portable SDK.'
}
$imagingWatch = $Action -in 'TestFaceImagingWatch','ViewFaceImagingWatch'
# Independent one-shot identity for the approved repeat. Never reset the original marker.
$watchStage = if ($imagingWatch) { 'p3v-recheck' } else { 'p3t' }
$rightWatch = $imagingWatch -or $Action -in 'TestFacePersonalRightWatch','ViewFacePersonalRightWatch'
if ($rightWatch -and
    ($args.Count -or ($PSBoundParameters.Keys | Where-Object { $_ -notin 'Action','Task','Configuration' }) -or
     $Configuration -cne 'Release' -or $Task -cnotmatch "^20261226-face-personal-$watchStage-r[1-9][0-9]*$" -or
     $root -ne 'C:\rightpad-artifacts' -or (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source -ne
        (Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'))) {
    throw 'Use the dedicated local right observation with the checked SDK.'
}
if (!$rightWatch -and $Task -match '-face-personal-p3[tv]-' -and $Action -like 'View*') {
    throw 'The right observation package has no other view modes.'
}
if ($Action -eq 'TestFacePersonalRight' -and $root -ne 'C:\rightpad-artifacts') {
    throw 'P3s requires the default local artifact root.'
}
if ($Action -in 'ViewFacePersonalPreview','ViewFacePersonalCheck','ViewFacePersonalSample','ViewFacePersonalLocation','ViewFacePersonalTrackCheck' -and ($ReuseDeployedNative -or $TestArguments.Count -or $root -like '\\*')) {
    throw 'Local preview only, without additional options.'
}
$isCandidates = $Action -in 'TestFacePersonalCandidates','ReadFacePersonalCandidates'
$isSides = $Action -in 'TestFacePersonalSides','ReadFacePersonalSides'
$personalStage = if ($isSides) { 'p3r' } elseif ($isCandidates) { 'p3q' } else { 'p3p' }
if (($isSides -or $isCandidates -or $Action -in 'TestFacePersonalWhole','ReadFacePersonalWhole') -and
    ($root -ne 'C:\rightpad-artifacts' -or $ArtifactRoot -or $Task -cnotmatch "^20261226-face-personal-$personalStage-r[1-9][0-9]*$" -or
     $Configuration -ne 'Release' -or $TestArguments.Count -or $ReuseDeployedNative)) {
    throw 'Use the dedicated local comparison task without overrides.'
}
if ($Action -in 'TestFacePersonalReplay','TestFacePersonalReference','TestFacePersonalManagement','TestFacePersonalWindow','TestFacePersonalCurves','TestFacePersonalWhole','TestFacePersonalCandidates','TestFacePersonalSides','TestFacePersonalTail','TestFacePersonalRight','TestFaceImagingWatch','TestFacePersonalRightWatch','TestFacePersonalTracking','TestFacePersonalWorker','TestFacePersonalPreview','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck') {
    Assert-RightpadPathSegment $Task
    if ($ReuseDeployedNative -or $TestArguments.Count -or $root -like '\\*' -or
        (Test-Path -LiteralPath (Join-Path $root "test-results\$Task")) -or
        (Test-Path -LiteralPath (Join-Path $root "builds\windows\$Task"))) {
        throw 'Personal replay needs a fresh local task without other options.'
    }
}
$taskDirectory = if ($Action -in 'ReadFacePersonalWhole','ReadFacePersonalCandidates','ReadFacePersonalSides','ViewFaceImagingWatch','ViewFacePersonalRightWatch') { Join-Path $root "test-results\$Task" }
    else { New-RightpadTask $Task $root }
$evidence = Join-Path $taskDirectory 'evidence'
$repo = $script:RightpadSourceRoot
function Invoke-Recorded([string]$Command, [string[]]$Arguments, [string]$Name) {
    & $Command @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $Name)
    if ($LASTEXITCODE -ne 0) { throw "$Command failed ($LASTEXITCODE); see $evidence\$Name" }
}
switch ($Action) {
    'TestFaceImaging' { & (Join-Path $PSScriptRoot 'Test-FaceImaging.ps1') }
    'ViewFaceImagingWatch' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -View -Check -RightWatch
    }
    'ViewFacePersonalRightWatch' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -View -Check -RightWatch
    }
    'ViewFacePersonalPreview' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -View
    }
    'ViewFacePersonalTrackCheck' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -View -Check -Tracking
    }
    'ViewFacePersonalLocation' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -View -Check -Location
    }
    'ViewFacePersonalSample' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -View -Check -Sample
    }
    'ViewFacePersonalCheck' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -View -Check
    }
    { $_ -in 'TestFacePersonalTail','TestFacePersonalRight','TestFaceImagingWatch','TestFacePersonalRightWatch','TestFacePersonalTracking','TestFacePersonalWorker','TestFacePersonalPreview','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck' } {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalReplay.ps1') -Reference -Management
        & (Join-Path $PSScriptRoot 'Test-FacePersonalWindow.ps1')
        & (Join-Path $PSScriptRoot 'Test-FacePersonalTail.ps1')
        if ($Action -in 'TestFaceImagingWatch','TestFacePersonalRightWatch','TestFacePersonalWorker','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck') {
            & (Join-Path $PSScriptRoot 'Test-FacePersonalWorker.ps1')
        }
        if ($Action -in 'TestFaceImagingWatch','TestFacePersonalRightWatch','TestFacePersonalPreview','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck') {
            & (Join-Path $PSScriptRoot 'Test-FaceCamera.ps1') -Mode TestFaceCamera -AfterPersonal
            & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1')
            if ($Action -in 'TestFaceImagingWatch','TestFacePersonalRightWatch','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck') {
                & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -Check
                if ($rightWatch) {
                    & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -Check -RightWatch
                }
                if ($Action -in 'TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck') {
                    & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -Check -Sample
                    if ($Action -in 'TestFacePersonalLocation','TestFacePersonalTrackCheck') {
                        & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -Check -Location
                        if ($Action -eq 'TestFacePersonalTrackCheck') {
                            & (Join-Path $PSScriptRoot 'Test-FacePersonalPreview.ps1') -Check -Tracking
                        }
                    }
                }
            }
        }
    }
    'ReadFacePersonalSegments' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalCurves.ps1') -Read -Segments
    }
    'ReadFacePersonalCurves' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalCurves.ps1') -Read
    }
    { $_ -in 'ReadFacePersonalWhole','ReadFacePersonalCandidates','ReadFacePersonalSides' } {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalWhole.ps1') -Read -Candidates:$isCandidates -Sides:$isSides
    }
    { $_ -in 'TestFacePersonalCurves','TestFacePersonalWhole','TestFacePersonalCandidates','TestFacePersonalSides' } {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalReplay.ps1') -Reference -Management
        & (Join-Path $PSScriptRoot 'Test-FacePersonalWindow.ps1')
        & (Join-Path $PSScriptRoot 'Test-FacePersonalCurves.ps1')
        if ($Action -ne 'TestFacePersonalCurves') {
            & (Join-Path $PSScriptRoot 'Test-FacePersonalWhole.ps1') -Candidates:$isCandidates -Sides:$isSides
        }
    }
    'TestFacePersonalWindow' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalReplay.ps1') -Reference -Management
        & (Join-Path $PSScriptRoot 'Test-FacePersonalWindow.ps1')
    }
    'TestFacePersonalManagement' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalReplay.ps1') -Reference -Management
    }
    'TestFacePersonalReference' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalReplay.ps1') -Reference
    }
    'TestFacePersonalReplay' {
        & (Join-Path $PSScriptRoot 'Test-FacePersonalReplay.ps1')
    }
    'ViewFaceTail' {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'No output or test options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedObservation.ps1') -Tail -Near -View -EyeDetail:$TailEyes -Resolution:$TailResolution -Transfer:$TailTransfer -Pixels:$TailPixels -Cues:$TailCues -Lamps:$TailLamps -Trio:$TailTrio
    }
    'TestFaceTail' {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'No output or test options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceEyeStudy.ps1') -Unprompted -Coverage -Diagnostics -Strategies -ProfileStudy
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedIntegration.ps1') -Near
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedModel.ps1')
        & (Join-Path $PSScriptRoot 'Test-FaceCamera.ps1') -Mode TestFaceCamera -AfterPattern
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedObservation.ps1') -Tail -Near -EyeDetail:$TailEyes -Resolution:$TailResolution -TransferTest:$UhdTransferTest -Transfer:$TailTransfer -Pixels:$TailPixels -Cues:$TailCues -Lamps:$TailLamps -Trio:$TailTrio
    }
    'TestFaceOfficial' {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'No output or test options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceEyeStudy.ps1') -Personal -Reliability -Unprompted -Coverage -Diagnostics -Strategies -ProfileStudy
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedIntegration.ps1') -Near
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedModel.ps1')
        & (Join-Path $PSScriptRoot 'Test-FaceCamera.ps1') -Mode TestFaceCamera -AfterPattern
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedObservation.ps1') -Near -Official
    }
    { $_ -in 'ViewFaceOfficial','ViewFaceSimple','ViewFaceLeft','ViewFaceRight','ViewFaceHold' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'No output or test options.' }
        $mode = @{
            Simple = $Action -eq 'ViewFaceSimple'
            LeftStudy = $Action -eq 'ViewFaceLeft'
            RightStudy = $Action -eq 'ViewFaceRight'
            HoldStudy = $Action -eq 'ViewFaceHold'
        }
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedObservation.ps1') -View -Near -Official @mode
    }
    'NewTask' { $taskDirectory }
    'TestFaceTailMotion' {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Synthetic motion check accepts no options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedIntegration.ps1') -TailMotion
    }
    'BuildFaceNear' {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Build accepts no options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedIntegration.ps1') -BuildOnly
    }
    { $_ -in 'ViewFaceNear','ViewFaceLights' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Observation accepts no options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedObservation.ps1') -View -Near -Lights:($Action -eq 'ViewFaceLights')
    }
    { $_ -in 'TestFaceEyeScreen','TestFaceEyeReplay' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Offline eye screening accepts no options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceEyeScreen.ps1') -Replay:($Action -eq 'TestFaceEyeReplay')
    }
    { $_ -in 'TestFaceEyeStudy','TestFaceEyeEvidence','TestFacePersonalStudy','TestFaceLocalReliability','TestFaceUnpromptedStudy','TestFaceEarlyCoverage','TestFaceEarlyDiagnostics','TestFaceEarlyStrategies','TestFaceLidProfile','TestFaceNear','TestFaceUnpromptedIntegration','TestFaceUnpromptedModel','TestFaceUnpromptedObservation' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Offline eye study accepts no options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceEyeStudy.ps1') -Review:($Action -eq 'TestFaceEyeEvidence') -Personal:($Action -eq 'TestFacePersonalStudy') -Reliability:($Action -eq 'TestFaceLocalReliability') -Unprompted:($Action -in 'TestFaceUnpromptedStudy','TestFaceEarlyCoverage','TestFaceEarlyDiagnostics','TestFaceEarlyStrategies','TestFaceLidProfile','TestFaceNear','TestFaceUnpromptedIntegration','TestFaceUnpromptedModel','TestFaceUnpromptedObservation') -Coverage:($Action -in 'TestFaceEarlyCoverage','TestFaceEarlyDiagnostics','TestFaceEarlyStrategies','TestFaceLidProfile','TestFaceNear') -Diagnostics:($Action -in 'TestFaceEarlyDiagnostics','TestFaceEarlyStrategies','TestFaceLidProfile','TestFaceNear') -Strategies:($Action -in 'TestFaceEarlyStrategies','TestFaceLidProfile','TestFaceNear') -ProfileStudy:($Action -in 'TestFaceLidProfile','TestFaceNear')
        if ($Action -in 'TestFaceNear','TestFaceUnpromptedIntegration','TestFaceUnpromptedModel','TestFaceUnpromptedObservation') {
            & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedIntegration.ps1') -Near:($Action -eq 'TestFaceNear')
        }
        if ($Action -in 'TestFaceNear','TestFaceUnpromptedModel','TestFaceUnpromptedObservation') {
            & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedModel.ps1')
        }
        if ($Action -in 'TestFaceNear','TestFaceUnpromptedObservation') {
            & (Join-Path $PSScriptRoot 'Test-FaceCamera.ps1') -Mode TestFaceCamera -AfterPattern
            & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedObservation.ps1') -Near:($Action -eq 'TestFaceNear')
        }
    }
    'ViewFaceUnpromptedObservation' {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Observation accepts no options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceUnpromptedObservation.ps1') -View
    }
    { $_ -in 'TestFaceEyeGuide','ViewFaceEyeGuide','TestFaceNatural','ViewFaceNatural','TestFaceEyes','ViewFaceEyes','TestFaceOptics','ViewFaceOptics','TestFaceCompare','ViewFaceCompare','ViewFaceZoom','TestFaceRates','ProbeFaceRates','ViewFaceRates','TestFaceEyeCompare','ViewFaceEyeCompare','TestFaceEyeParallel','ViewFaceEyeParallel','TestFaceEyeJoint','ViewFaceEyeJoint','TestFaceEyeMotion','ViewFaceEyeMotion' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Observation accepts no output or test options.' }
        & (Join-Path $PSScriptRoot 'Test-FaceNatural.ps1') -Mode $Action
    }
    { $_ -in 'TestFaceCamera','ProbeFaceCamera','ViewFaceCamera','ViewFaceAlignment' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Camera validation accepts no receiver switches.' }
        & (Join-Path $PSScriptRoot 'Test-FaceCamera.ps1') -Mode $Action
    }
    { $_ -in 'TestFaceManager','TestFaceVectors','TestFacePreview','TestFaceModel','TestFaceObservation' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Manager tests accept no receiver switches.' }
        & (Join-Path $PSScriptRoot 'Test-FaceManager.ps1') -Model:($Action -eq 'TestFaceModel') -Vectors:($Action -eq 'TestFaceVectors') -Preview:($Action -eq 'TestFacePreview') -Observation:($Action -eq 'TestFaceObservation')
    }
    'TestFaceStream' {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Stream tests accept no receiver switches.' }
        & (Join-Path $PSScriptRoot 'Test-FaceStream.ps1')
    }
    { $_ -in 'BuildFaceValidation','TestFaceValidation' } {
        if ($ReuseDeployedNative -or $TestArguments.Count) { throw 'Face validation has no native reuse or receiver test switches.' }
        & (Join-Path $PSScriptRoot 'FaceValidation.ps1') -Action $Action -Task $Task -ArtifactRoot $root -Configuration $Configuration
    }
    'BuildWindows' {
        $candidate = Join-Path $taskDirectory "candidate\$Configuration"
        if (Test-Path -LiteralPath $candidate) { throw "Candidate exists; use a fresh task identity: $candidate" }
        $extra=@()
        if($ReuseDeployedNative) {
            if($Configuration -ne 'Release') {throw 'Deployed native reuse is Release only'}
            $native=New-RightpadDirectory (Join-Path $root "builds\native\$Task\Release\bin")
            $formal=Join-Path $repo 'windows\Rightpad.Receiver\bin\Release\net8.0-windows'
            $record=@(foreach($name in @('Rightpad.VirtualHid.dll','libvirtualhid-LICENSE.txt','lizardbyte-common-LICENSE.txt')) {
                $source=Join-Path $formal $name
                Copy-Item -LiteralPath $source -Destination $native -Force
                $hash=(Get-FileHash -LiteralPath $source).Hash
                if((Get-FileHash -LiteralPath (Join-Path $native $name)).Hash -ne $hash) {throw "Native copy mismatch: $name"}
                [ordered]@{path=$source;sha256=$hash;reused=$true}
            })
            $record | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'native-reuse.json') -Encoding UTF8
            $extra=@('-p:RightpadReuseNative=true')
        }
        Invoke-Recorded 'dotnet' (@('build', (Join-Path $repo 'windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj'), '-c', $Configuration, "-p:RightpadArtifactsRoot=$root", "-p:RightpadArtifactScope=$Task", '-m:1')+$extra) 'windows-build.log'
        $output = Join-Path $root "builds\windows\$Task\Rightpad.Receiver\bin\$Configuration\net10.0-windows"
        Copy-Item -LiteralPath $output -Destination $candidate -Recurse
        Get-ChildItem -LiteralPath $candidate -File -Recurse | ForEach-Object { [ordered]@{path=$_.FullName.Substring($candidate.Length+1);bytes=$_.Length;writtenUtc=$_.LastWriteTimeUtc.ToString('o');sha256=(Get-FileHash -LiteralPath $_.FullName).Hash} } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'candidate.json') -Encoding UTF8
    }
    { $_ -in 'TestWindows','TestRemoteLayoutJava','TestProtocolsJava' } {
        $test = Join-Path $root "builds\windows\$Task\Rightpad.Receiver.Tests\bin\$Configuration\net10.0-windows\Rightpad.Receiver.Tests.dll"
        if (!(Test-Path -LiteralPath $test)) { throw "Build this task first: $test" }
        $logName = 'windows-tests.log'
        if ($Action -in 'TestRemoteLayoutJava','TestProtocolsJava') {
            $classes = Join-Path $root "builds\android\$Task\jvm-tests"
            $peers = @('LayoutPeer')
            if ($Action -eq 'TestProtocolsJava') { $peers += 'ProtocolPeer','SharedPhoneLoopback' }
            foreach ($peer in $peers) {
                if (!(Test-Path -LiteralPath (Join-Path $classes "com\rightpad\capture\$peer.class"))) {
                    throw "Run TestAndroidJvm with task $Task first to compile $peer."
                }
            }
            $java = if ($env:JAVA_HOME) { Join-Path $env:JAVA_HOME 'bin\java.exe' } else { (Get-Command java.exe -CommandType Application).Source }
            $TestArguments = @('--remote-layout-java', $java, $classes)
            $logName = 'remote-layout-java.log'
        } elseif ($TestArguments.Count -eq 1 -and $TestArguments[0] -eq '--remote-layout') {
            $logName = 'remote-layout-tests.log'
        }
        $previousTemp=$env:TEMP; $previousTmp=$env:TMP
        try {
            $env:TEMP=New-RightpadDirectory (Join-Path $evidence 'temporary-fixtures')
            $env:TMP=$env:TEMP
            if ($Action -eq 'TestProtocolsJava') {
                Invoke-Recorded 'dotnet' @($test, '--protocols-java', $java, $classes) 'protocols-java.log'
            }
            Invoke-Recorded 'dotnet' (@($test) + $TestArguments) $logName
            if ($Action -eq 'TestProtocolsJava') {
                Invoke-Recorded 'dotnet' @($test, '--shared-phone-loopback', $java, $classes) 'shared-phone-loopback.log'
            }
        } finally { $env:TEMP=$previousTemp; $env:TMP=$previousTmp }
    }
    'BuildNative' { & (Join-Path $repo 'windows\tools\BuildVirtualHid.ps1') -Configuration $Configuration -ArtifactRoot $root -Scope $Task }
    'TestAndroidJvm' { & (Join-Path $repo 'android\tests\Test-ProtocolV2Encoder.ps1') -ArtifactRoot $root -Scope $Task 2>&1 | Tee-Object -FilePath (Join-Path $evidence 'android-jvm.log') }
    'Backup' { & (Join-Path $PSScriptRoot 'New-RecoveryBackup.ps1') -TaskDirectory $taskDirectory }
}
