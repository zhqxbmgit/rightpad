# Only the synthetic entry point. No camera build, runtime, worker or view action.
param([switch]$BuildOnly,[switch]$Near,[switch]$TailMotion)
$ErrorActionPreference = 'Stop'
$app = 'Rightpad.Face.Natural'
$project = Join-Path $repo "windows\$app\$app.csproj"
$build = Join-Path $root "builds\windows\$Task\$app"
$output = Join-Path $build "bin\$Configuration\net10.0-windows"
$program = Join-Path $output "$app.dll"
$feed = Join-Path $evidence 'empty-feed'
if ($BuildOnly -and $TailMotion) { throw 'Choose only one isolated task' }
if ($BuildOnly -or $TailMotion) {
    if ($Near -or (Get-ChildItem -LiteralPath $evidence -Force)) { throw 'Use a new build task' }
    $null = New-RightpadDirectory $feed
}
if ((Test-Path -LiteralPath $build) -or (Get-ChildItem -LiteralPath $feed -Force) -or
    (!$BuildOnly -and !$TailMotion -and (Get-Content -LiteralPath (Join-Path $evidence 'study-unprompted.log') -Tail 1) -ne 'PASS unprompted')) {
    throw 'Expected a fresh build after synthetic regression.'
}
[xml]$xml = Get-Content -LiteralPath $project -Encoding UTF8 -Raw
$links = @('../Rightpad.Face.Manager/LocalWorker.cs','../Rightpad.Face.Camera/Program.cs','../Rightpad.Face.Camera/Finder.cs')
$studyLinks = @('../Rightpad.Face.EyeStudy/Aperture.cs','../Rightpad.Face.EyeStudy/DirectionStudy.cs','../Rightpad.Face.EyeStudy/EarlyStudy.cs','../Rightpad.Face.EyeStudy/RightStudy.cs','../Rightpad.Face.EyeStudy/OnsetStudy.cs','../Rightpad.Face.EyeStudy/NaturalCenter.cs')
$studyLinks += @('../Rightpad.Face.EyeStudy/PersonalFeatures.cs','../Rightpad.Face.EyeStudy/PersonalComparison.cs','../Rightpad.Face.EyeStudy/UnpromptedStudy.cs','../Rightpad.Face.EyeStudy/EarlyDiagnostics.cs','../Rightpad.Face.EyeStudy/EarlyStrategies.cs','../Rightpad.Face.EyeStudy/LidProfile.cs')
$links += '../Rightpad.Face.Camera/VideoRotation.cs'
$links += $studyLinks
if ($xml.SelectSingleNode('//Import|//Reference|//ProjectReference|//PackageReference|//Target|//Content') -or
    (Compare-Object $links @($xml.Project.ItemGroup.Compile | ForEach-Object { $_.Include }))) {
    throw 'Unexpected observation project dependency'
}
$sources = @($project,$PSCommandPath,(Join-Path $PSScriptRoot 'Invoke-Development.ps1'),
    (Join-Path $repo 'Directory.Build.props'),(Join-Path $repo 'Directory.Build.targets')) +
    @(Get-ChildItem -LiteralPath (Split-Path $project) -Filter '*.cs' -File -Recurse | ForEach-Object { $_.FullName })
$sources += @($links | ForEach-Object { (Resolve-Path -LiteralPath (Join-Path (Split-Path $project) $_)).Path })
$inputs = Get-FileHash -LiteralPath $sources
Invoke-Recorded 'dotnet' @('build',$project,'-c',$Configuration,'-m:1',
    "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
    '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-warnaserror') 'integration-build.log'
$assets = Get-Content -LiteralPath (Join-Path $build "obj\$Configuration\project.assets.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$files = @(Get-ChildItem -LiteralPath $output -File -Recurse)
if ($assets.libraries.PSObject.Properties.Name -or $files.Count -ne 4 -or
    ($files | Where-Object { $_.Name -notin @("$app.dll","$app.pdb","$app.deps.json","$app.runtimeconfig.json") })) {
    throw 'Expected framework-only observer'
}
$hashes = @($inputs) + @(Get-FileHash -LiteralPath $files.FullName)
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'unprompted-integration-files.json') -Encoding UTF8
function Assert-IntegrationFiles {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
Assert-IntegrationFiles
if ($BuildOnly) { Write-Output "BUILD ONLY $evidence"; return }
if ($TailMotion) {
    try { Invoke-Recorded 'dotnet' @($program,'--tail-motion-offline') 'tail-motion.log' }
    finally { Assert-IntegrationFiles }
    $lines=Get-Content -LiteralPath (Join-Path $evidence 'tail-motion.log') -Encoding UTF8
    if ($lines[-1] -ne 'PASS synthetic Tail motion' -or !($lines -match '^PASS pixel bands,') -or
        !($lines -match '^PASS lamps v4 sustained direction,') -or !($lines -match '^PASS personal comparison,') -or
        !($lines -match '^PASS lamps v5 hybrid,') -or !($lines -match '^PASS motion partial,') -or
        !($lines -match '^PASS hybrid native projection,') -or
        !($lines -match '^PASS motion profiles,') -or !($lines -match '^PASS motion timing,') -or
        !($lines -match '^PASS motion cross-check,') -or !($lines -match '^LIMIT synthetic wink') -or
        ($lines -match '^(TAIL |MODEL |READY source=)')) { throw 'Incomplete synthetic Tail motion check' }
    Write-Output "PASS synthetic only. $($hashes.Count) files verified. $evidence"
    return
}
if ($Near) {
    Invoke-Recorded 'dotnet' @($program,'--near-offline') 'near-offline.log'
    Assert-IntegrationFiles
    if ((Get-Content -LiteralPath (Join-Path $evidence 'near-offline.log') -Tail 1) -ne 'PASS near offline') {
        throw 'Near integration incomplete'
    }
}
Invoke-Recorded 'dotnet' @($program,'--unprompted-offline') 'integration-offline.log'
Assert-IntegrationFiles
if ((Get-Content -LiteralPath (Join-Path $evidence 'integration-offline.log') -Tail 1) -ne 'PASS integration offline') {
    throw 'Integration incomplete'
}
Write-Output "PASS offline integration $($hashes.Count) files verified. $evidence"
