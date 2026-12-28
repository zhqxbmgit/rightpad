# P1 and optional P2/P3a. Build only the numeric project, with an empty local package source.
param([switch]$Reference,[switch]$Management)
$ErrorActionPreference = 'Stop'
$app = 'Rightpad.Face.PersonalReplay'
$source = Join-Path $repo "windows\$app"
$project = Join-Path $source "$app.csproj"
$build = Join-Path $root "builds\windows\$Task\$app"
$output = Join-Path $build "bin\$Configuration\net10.0"
if ((Test-Path -LiteralPath $build) -or (Get-ChildItem -LiteralPath $evidence -Force)) {
    throw 'Use a fresh local replay task.'
}
[xml]$spec = Get-Content -LiteralPath $project -Raw -Encoding UTF8
$links = @(
    '../Rightpad.Face.Natural/Reading.cs'
    '../Rightpad.Face.Natural/LightDiagnostics.cs'
    '../Rightpad.Face.Natural/SimpleComparison.cs'
    '../Rightpad.Face.Natural/BlinkDurationStudy.cs'
    '../Rightpad.Face.Natural/TailTrio.cs'
    '../Rightpad.Face.Natural/TailLamps.cs'
    '../Rightpad.Face.Natural/TailMotion.cs'
    '../Rightpad.Face.Natural/TailLampTests.cs'
    '../Rightpad.Face.EyeStudy/Aperture.cs'
    '../Rightpad.Face.EyeStudy/DirectionStudy.cs'
    '../Rightpad.Face.EyeStudy/EarlyStudy.cs'
)
if ($spec.Project.Sdk -ne 'Microsoft.NET.Sdk' -or
    $spec.SelectSingleNode('//Import|//Reference|//ProjectReference|//PackageReference|//FrameworkReference|//Target|//Content|//UseWPF') -or
    (Compare-Object $links @($spec.Project.ItemGroup.Compile | ForEach-Object { $_.Include }))) {
    throw 'Unexpected replay dependency'
}
$feed = New-RightpadDirectory (Join-Path $evidence 'empty-feed')
$inputs = @($project,$PSCommandPath,(Join-Path $PSScriptRoot 'Invoke-Development.ps1'),
    (Join-Path $repo 'Directory.Build.props'),(Join-Path $repo 'Directory.Build.targets'),(Join-Path $repo 'global.json')) +
    @(Get-ChildItem -LiteralPath $source -Filter '*.cs' -File -Recurse | ForEach-Object { $_.FullName }) +
    @($links | ForEach-Object { (Resolve-Path -LiteralPath (Join-Path $source $_)).Path })
$hashes = @(Get-FileHash -LiteralPath $inputs)
Invoke-Recorded 'dotnet' @('build',$project,'-c',$Configuration,'-m:1',
    "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
    '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-warnaserror') 'replay-build.log'
$assets = Get-Content -LiteralPath (Join-Path $build "obj\$Configuration\project.assets.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$files = @(Get-ChildItem -LiteralPath $output -File -Recurse)
if ($assets.libraries.PSObject.Properties.Name -or $files.Count -ne 4 -or
    ($files | Where-Object { $_.Name -notin @("$app.dll","$app.pdb","$app.deps.json","$app.runtimeconfig.json") })) {
    throw 'Framework-only console required'
}
$hashes += @(Get-FileHash -LiteralPath $files.FullName)
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'replay-files.json') -Encoding UTF8
function Assert-ReplayFiles {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
Assert-ReplayFiles
$destination = New-RightpadDirectory (Join-Path $evidence 'synthetic')
try {
    Invoke-Recorded 'dotnet' @((Join-Path $output "$app.dll"),'--synthetic',$destination) 'replay.log'
} finally { Assert-ReplayFiles }
$log = Get-Content -LiteralPath (Join-Path $evidence 'replay.log') -Encoding UTF8
if ($log[-1] -ne 'PASS P1 synthetic replay' -or !($log -match '^PASS Tail trio original rows') -or
    !($log -match '^PASS boundaries') -or !($log -match '^PASS integrity') -or !($log -match '^PASS causality') -or
    !($log -match '^PASS accounting')) {
    throw 'Incomplete numeric replay'
}
foreach ($name in 'summary.md','events.csv','timeline.csv','index.json','labels.json','frames.json') {
    if (!(Get-Item -LiteralPath (Join-Path $destination $name)).Length) { throw "Missing $name" }
}
Write-Output "PASS P1 numeric only. $($hashes.Count) files verified. $destination"
if ($Reference) {
    Assert-ReplayFiles
    $study = New-RightpadDirectory (Join-Path $evidence 'reference')
    try {
        Invoke-Recorded 'dotnet' @((Join-Path $output "$app.dll"),'--reference',$study) 'reference.log'
    } finally { Assert-ReplayFiles }
    $log = Get-Content -LiteralPath (Join-Path $evidence 'reference.log') -Encoding UTF8
    if ($log[-1] -ne 'PASS P2 constructed reference' -or !($log -match '^PASS continuity') -or
        !($log -match '^PASS adaptation') -or !($log -match '^PASS replay invariance')) {
        throw 'Incomplete reference study'
    }
    foreach ($name in 'summary.md','reference.csv','episodes.csv') {
        if (!(Get-Item -LiteralPath (Join-Path $study $name)).Length) { throw "Missing $name" }
    }
    Write-Output "PASS P2 constructed only. $($hashes.Count) files verified. $study"
}
if ($Management) {
    Assert-ReplayFiles
    $check = New-RightpadDirectory (Join-Path $evidence 'management')
    try {
        Invoke-Recorded 'dotnet' @((Join-Path $output "$app.dll"),'--management',$check) 'management.log'
    } finally { Assert-ReplayFiles }
    $log = Get-Content -LiteralPath (Join-Path $evidence 'management.log') -Encoding UTF8
    if ($log[-1] -ne 'PASS P3a synthetic management' -or !($log -match '^PASS lifecycle') -or
        !($log -match '^PASS pairing') -or !($log -match '^PASS storage') -or
        !(Get-Item -LiteralPath (Join-Path $check 'summary.md')).Length -or
        (Get-ChildItem -LiteralPath $check -Force | Where-Object Name -ne 'summary.md')) {
        throw 'Incomplete P3a checks or remaining test data'
    }
    Write-Output "PASS P3a constructed only. $($hashes.Count) files verified. $check"
}
