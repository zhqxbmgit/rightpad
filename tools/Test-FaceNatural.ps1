# Explicit observation only. Offline runs the pattern source, never a camera.
param([Parameter(Mandatory)][ValidateSet('TestFaceEyeGuide','ViewFaceEyeGuide','TestFaceNatural','ViewFaceNatural','TestFaceEyes','ViewFaceEyes','TestFaceOptics','ViewFaceOptics','TestFaceCompare','ViewFaceCompare','ViewFaceZoom','TestFaceRates','ProbeFaceRates','ViewFaceRates','TestFaceEyeCompare','ViewFaceEyeCompare','TestFaceEyeParallel','ViewFaceEyeParallel','TestFaceEyeJoint','ViewFaceEyeJoint','TestFaceEyeMotion','ViewFaceEyeMotion')][string]$Mode)
$ErrorActionPreference = 'Stop'
$offline = $Mode -in 'TestFaceEyeGuide','TestFaceNatural','TestFaceEyes','TestFaceOptics','TestFaceCompare','TestFaceRates','TestFaceEyeCompare','TestFaceEyeParallel','TestFaceEyeJoint','TestFaceEyeMotion'
$kind = if ($Mode -in 'TestFaceEyes','ViewFaceEyes') { 'eyes' } elseif ($Mode -in 'TestFaceOptics','ViewFaceOptics') { 'optics' } else { 'natural' }
if ($Mode -in 'TestFaceCompare','ViewFaceCompare') { $kind = 'compare' }
if ($Mode -eq 'ViewFaceZoom') { $kind = 'zoom' }
if ($Mode -in 'TestFaceRates','ProbeFaceRates','ViewFaceRates') { $kind = 'rates' }
if ($Mode -in 'TestFaceEyeMotion','ViewFaceEyeMotion') { $kind = 'eyemotion' }
if ($Mode -in 'TestFaceEyeJoint','ViewFaceEyeJoint') { $kind = 'eyejoint' }
if ($Mode -in 'TestFaceEyeParallel','ViewFaceEyeParallel') { $kind = 'eyeparallel' }
if ($Mode -in 'TestFaceEyeCompare','ViewFaceEyeCompare') { $kind = 'eyecompare' }
if ($Mode -in 'TestFaceEyeGuide','ViewFaceEyeGuide') { $kind = 'eyeguide' }
$checkedKind = if ($kind -eq 'zoom') { 'compare' } else { $kind }
$operation = if ($offline) { 'offline' } elseif ($Mode -eq 'ProbeFaceRates') { 'probe' } else { 'view' }
$app = 'Rightpad.Face.Natural'
$build = Join-Path $root "builds\windows\$Task"
$output = Join-Path $build "$app\bin\$Configuration\net10.0-windows"
$manifest = Join-Path $evidence 'natural-files.json'
$program = Join-Path $output "$app.dll"
$worker = Join-Path $output 'TinyVideo.exe'
$runtime = Join-Path $taskDirectory 'candidate\natural\runtime'
$prepare = Join-Path $PSScriptRoot 'Test-FaceModel.ps1'
if ($kind -eq 'eyeguide') {
    $prepare = Join-Path $PSScriptRoot 'Test-FaceEyeScreen.ps1'
    $runtime = Join-Path $taskDirectory 'candidate\eyes\runtime'
}
$work = Join-Path $evidence "$kind-$operation"
$log = "$kind-$operation.log"
if ((Test-Path -LiteralPath $work) -or (Test-Path -LiteralPath (Join-Path $evidence $log))) { throw 'Do not overwrite prior observations' }
if ($offline) {
    & (Join-Path $PSScriptRoot 'Test-FaceCamera.ps1') -Mode TestFaceCamera
    $feed = Join-Path $evidence 'empty-feed'
    $project = Join-Path $repo "windows\$app\$app.csproj"
    [xml]$xml = Get-Content -LiteralPath $project -Encoding UTF8 -Raw
    $links = @('../Rightpad.Face.Manager/LocalWorker.cs','../Rightpad.Face.Camera/Program.cs','../Rightpad.Face.Camera/Finder.cs')
    $studyLinks = @('../Rightpad.Face.EyeStudy/Aperture.cs','../Rightpad.Face.EyeStudy/DirectionStudy.cs','../Rightpad.Face.EyeStudy/EarlyStudy.cs','../Rightpad.Face.EyeStudy/RightStudy.cs','../Rightpad.Face.EyeStudy/OnsetStudy.cs','../Rightpad.Face.EyeStudy/NaturalCenter.cs')
    $studyLinks += @('../Rightpad.Face.EyeStudy/PersonalFeatures.cs','../Rightpad.Face.EyeStudy/PersonalComparison.cs','../Rightpad.Face.EyeStudy/UnpromptedStudy.cs','../Rightpad.Face.EyeStudy/EarlyDiagnostics.cs','../Rightpad.Face.EyeStudy/EarlyStrategies.cs','../Rightpad.Face.EyeStudy/LidProfile.cs')
    $studyLinks += '../Rightpad.Face.Camera/VideoRotation.cs'
    $links += $studyLinks
    if ($xml.SelectSingleNode('//Import|//Reference|//ProjectReference|//PackageReference|//Target|//Content') -or
        (Compare-Object $links @($xml.Project.ItemGroup.Compile | ForEach-Object { $_.Include }))) {
        throw 'Unexpected observation project dependency'
    }
    Invoke-Recorded 'dotnet' @('build',$project,'-c',$Configuration,'-m:1',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-warnaserror') 'natural-build.log'
    $assets = Get-Content -LiteralPath (Join-Path $build "$app\obj\$Configuration\project.assets.json") -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($assets.libraries.PSObject.Properties.Name) { throw 'External dependencies in observer' }
    $camera = Join-Path $build "Rightpad.Face.Camera\bin\$Configuration\net10.0-windows\TinyVideo.exe"
    [IO.File]::Copy($camera,$worker,$false)
    $files = @(Get-ChildItem -LiteralPath $output -File -Recurse)
    if ($files.Count -ne 5 -or ($files | Where-Object { $_.Name -notin @('TinyVideo.exe',"$app.dll","$app.pdb","$app.deps.json","$app.runtimeconfig.json") })) {
        throw 'Unexpected observer output'
    }
    $sources = @($project,$prepare,$PSCommandPath,(Join-Path $repo 'tools\Rightpad.Face.Worker\natural.py')) +
        @(Get-ChildItem -LiteralPath (Split-Path $project) -Filter '*.cs' -File | ForEach-Object { $_.FullName })
    $sources += @($studyLinks | ForEach-Object { (Resolve-Path -LiteralPath (Join-Path (Split-Path $project) $_)).Path })
    if ($kind -eq 'eyeguide') {
        $sources += @('guide.py','screen.py','replay.py' | ForEach-Object { Join-Path $repo "tools\Rightpad.Face.EyeScreen\$_" })
    }
    Get-FileHash -LiteralPath ($files.FullName+$sources) | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding UTF8
} elseif ((Get-Content -LiteralPath (Join-Path $evidence "$checkedKind-offline.log") -Tail 1 -Encoding UTF8) -ne "PASS offline" -or
          (Get-Content -LiteralPath (Join-Path $evidence 'camera-offline.log') -Tail 1 -Encoding UTF8) -ne 'PASS offline') {
    throw 'This build must pass both offline checks first'
}
$cameraFiles = Get-Content -LiteralPath (Join-Path $evidence 'camera-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$hashes = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
function Assert-NaturalInventory {
    $video = $cameraFiles | Where-Object { $_.Path.EndsWith('\TinyVideo.exe') }
    if ($program -notin $hashes.Path -or $worker -notin $hashes.Path -or
        (Get-FileHash -LiteralPath $worker).Hash -ne $video.Hash -or
        @(Get-ChildItem -LiteralPath $output -File -Recurse).Count -ne 5) { throw 'Unexpected observation build' }
    foreach ($item in ($cameraFiles+$hashes)) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
Assert-NaturalInventory
# Zoom mode now captures a fresh 1080p control immediately before its trial.
# The camera worker also checks the live value/range again before any write.
if ($kind -eq 'eyeguide') {
    & $prepare -Guide -VerifyOnly:(!$offline)
} else { & $prepare -Natural -VerifyOnly:(!$offline) }
$null = New-RightpadDirectory $work
$entry = if ($kind -eq 'natural') { $operation } else { "$kind-$operation" }
try { Invoke-Recorded 'dotnet' @($program,$entry,$runtime,$work) $log }
finally {
    if ($kind -eq 'zoom') {
        $state = Join-Path $work 'zoom-state.log'
        if (Test-Path -LiteralPath $state) {
            $events = @(Get-Content -LiteralPath $state)
            if ($events.Count -ge 2) {
                $events | Select-Object -Skip 1
                if ($events[-1] -ne 'restored=0') {
                    Invoke-Recorded 'dotnet' @($program,'zoom-return',$runtime,$work) 'zoom-return.log'
                }
                if ((Get-Content -LiteralPath $state -Tail 1) -ne 'restored=0') { throw 'Zoom recovery not verified' }
            }
        }
    }
    Assert-NaturalInventory
    if ($kind -eq 'eyeguide') { & $prepare -Guide -VerifyOnly }
    else { & $prepare -Natural -VerifyOnly }
}
Write-Output "PASS checked $operation build and runtime."
