# Dedicated offline fixture. Create a new task, build exactly one project, run only its console DLL.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('^20261227-face-dynamicsstudy-r[1-9][0-9]*$')]
    [string]$Task,
    [ValidateSet('Develop','Full')][string]$Suite = 'Full'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
Assert-RightpadPathSegment $Task
$root = Get-RightpadArtifactRoot
$repo = Split-Path $PSScriptRoot -Parent
if ($root -ine 'C:\rightpad-artifacts' -or $Task -cnotmatch '^20261227-face-dynamicsstudy-r[1-9][0-9]*$') {
    throw 'Dedicated local DynamicsStudy task required'
}
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$taskPath = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $taskPath) -or (Test-Path -LiteralPath $build)) { throw 'Use a new task' }
if (!(Test-Path -LiteralPath $dotnet -PathType Leaf)) { throw 'Portable SDK missing' }
$name = 'Rightpad.Face.DynamicsStudy'
$project = Join-Path $repo "windows\$name"
$csproj = Join-Path $project "$name.csproj"
$natural = Join-Path $repo 'windows\Rightpad.Face.Natural'
$baseline = Join-Path $repo 'windows\Rightpad.Face.LightStudy\Baseline.cs'
$fixed = @{
    'Scenarios.cs' = 'C6D583BD4FD9690E4EC26F3E2A4440961FE0B6F3A434B207C3E3BEEA54250667'
    'Comparison.cs' = '16BCA83113C73FB76EC9A4ED56CEF0E48C981770AFDCBFAC1404AD5AD12BB593'
    'Reopening.cs' = '58B4579C2C8EB67255F4CC7FC233601D8A0B270E016E782CAE015C8F69655B19'
    'TailPixels.cs' = '7E7186CAE2A737AC80460D7370688B346FB7BC10AA1271B7707CDC39A722E938'
    'TailLamps.cs' = 'DB25C466D8F6823CE56442762851207A49987370EAB9445E0BD9A3D91789CC9A'
    'Reading.cs' = 'F85F6FAF828D22D696322249BA3AB1E19C32731F597A1BA3BD3FD67232A8D935'
    'Test-FacePhaseReplay.mjs' = '2937FF1E5133FE25AB4BA4177B18BDE73FF22B9C6782DEDC0EB5D413F55CFD62'
    'Baseline.cs' = '3D4FD94475E15B6EC07ABF5710FD490D7652FAA47F8B4997C50E7A429E0B4C52'
    'TailMotion.cs' = 'B475E1784550828B8E8F81E63978E1A7631B5DADAB9F141E01AEF46BEFFADFEC'
}
[xml]$xml = Get-Content -LiteralPath $csproj -Raw -Encoding UTF8
$links = $xml.SelectNodes('//Compile')
if ($xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content') -or
    $links.Count -ne 7) { throw 'Unexpected dependency' }
$inputs = @($PSCommandPath, (Join-Path $repo 'global.json'), (Join-Path $repo 'Directory.Build.props'),
    (Join-Path $PSScriptRoot 'Invoke-Development.ps1'), (Join-Path $PSScriptRoot 'ArtifactPaths.ps1'))
foreach ($link in $links) {
    if ($link.Include -ceq '$(BaseIntermediateOutputPath)ColumnProbe.g.cs') { continue }
    if ($link.Include -cnotmatch '^\.\./Rightpad\.Face\.(ConfirmStudy/Scenarios|BandStudy/Comparison|LightStudy/Baseline|Natural/(TailMotion|TailLamps)|PhaseStudy/Reopening)\.cs$') {
        throw 'Unexpected source link'
    }
    $inputs += (Resolve-Path -LiteralPath (Join-Path $project $link.Include)).Path
}
$inputs += @(Get-ChildItem -LiteralPath $project -File | ForEach-Object FullName)
$inputs += @( (Join-Path $natural 'TailPixels.cs'), (Join-Path $natural 'Reading.cs') )
$replay = Join-Path $PSScriptRoot 'Test-FacePhaseReplay.mjs'
$inputs += $replay
$oldData = Join-Path $root 'test-results\20261227-face-confirmstudy-r2\evidence\synthetic'
$inputs += @((Join-Path $oldData 'events.csv'), (Join-Path $oldData 'frames.csv'))
$fixed['events.csv']='8D5549BB558780210303D2C45DE515148E44ABF50167D81B4F6BCD57BDC3D5B0'
$fixed['frames.csv']='5B7A89FE9FA3E72047E90EA9AB2888398E5F5CC0177BD823C2DF9FACBB99BE86'
$inventory = @(Get-FileHash -LiteralPath $inputs)
foreach ($item in $inventory) {
    $key = [IO.Path]::GetFileName($item.Path)
    if ($fixed.ContainsKey($key) -and $fixed[$key] -cne $item.Hash) { throw "Frozen input changed: $key" }
}
function Assert-DynamicsStudyInventory {
    foreach ($item in $inventory) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -cne $item.Hash) { throw "Changed during run: $($item.Path)" }
    }
}
$created = & (Join-Path $PSScriptRoot 'Invoke-Development.ps1') -Action NewTask -Task $Task
if ($created -ine $taskPath) { throw 'Unexpected task root' }
$evidence = Join-Path $taskPath 'evidence'
$feed = New-RightpadDirectory (Join-Path $evidence 'empty-feed')
$work = New-RightpadDirectory (Join-Path $evidence 'synthetic')
$temp = New-RightpadDirectory (Join-Path $taskPath 'scratch')
$envSaved = @{}
$localEnv = @{
    'TEMP'=$temp; 'TMP'=$temp; 'DOTNET_CLI_HOME'=$temp; 'NUGET_PACKAGES'=(Join-Path $temp 'packages')
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='1'; 'MSBUILDDISABLENODEREUSE'='1'
}
function Invoke-DynamicsStudyDotNet([string]$log, [string[]]$arguments) {
    & $dotnet @arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $log)
    if ($LASTEXITCODE -ne 0) { throw "$log failed with exit code $LASTEXITCODE" }
}
Push-Location -LiteralPath $repo
try {
    foreach ($key in $localEnv.Keys) {
        $envSaved[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    # Observe the exact 25 heights before selection, in a task-local copy only.
    $obj = New-RightpadDirectory (Join-Path $build "$name\obj\Release")
    $generated = Join-Path $obj 'ColumnProbe.g.cs'
    $source = [IO.File]::ReadAllText($baseline).Replace("`r","")
    $live = [IO.File]::ReadAllText((Join-Path $natural 'TailPixels.cs')).Replace("`r","")
    $reading = [IO.File]::ReadAllText((Join-Path $natural 'Reading.cs'))
    $start = 'internal static double? Measure('
    $end = 'return best==0 ? null : 100d*best/width;'
    $measure = $source.Substring($source.IndexOf($start),$source.IndexOf($end)+$end.Length-$source.IndexOf($start))
    if (!$live.Contains($measure)) { throw 'Dark band no longer agrees with TailPixels' }
    $measure = $measure.Replace($start,$start+'Span<int> strips,')
    $measure = $measure.Replace('Span<int> group=', 'heights.CopyTo(strips); Span<int> group=')
    $histogram = $reading.Substring($reading.IndexOf('internal sealed class Histogram'),
        $reading.IndexOf('internal sealed class Summary')-$reading.IndexOf('internal sealed class Histogram'))
    $probe = "namespace Rightpad.Face.Natural;`n$histogram`ninternal static class ColumnProbe {`n$measure`n} }"
    [IO.File]::WriteAllText($generated,$probe)
    if ((Get-FileHash -LiteralPath $generated).Hash -cne '52BDA45E78805DDB91F42463E8C61519CE8A1DE214B04C681D357C47837D18AA') {
        throw 'Unexpected change to r3 column probe'
    }
    $inventory += @(Get-FileHash -LiteralPath $generated)
    # Compile the original filter as an isolated module. No access to its previous results.
    $prior = [IO.File]::ReadAllText($replay)
    $begin = $prior.IndexOf('function makeFilter()')
    $finish = $prior.IndexOf('for (const [series, expected]')
    if ($begin -lt 0 -or $finish -le $begin) { throw 'Filter boundary changed' }
    $filter = Join-Path $work 'Filter.mjs'
    [IO.File]::WriteAllText($filter,"import assert from 'node:assert/strict';`nexport "+$prior.Substring($begin,$finish-$begin))
    $inventory += @(Get-FileHash -LiteralPath $filter)
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -cne '10.0.404') { throw 'Expected SDK 10.0.404' }
    "SDK $sdk, DynamicsStudy $Suite, frozen V5, dual-eye dynamics and fixed controls, synthetic only" |
        Set-Content -LiteralPath (Join-Path $evidence 'baseline.txt') -Encoding UTF8
    Assert-DynamicsStudyInventory
    Invoke-DynamicsStudyDotNet 'build.log' @('build',$csproj,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:NuGetAudit=false','-p:RestoreDisableParallel=true')
    $bin = Join-Path $build "$name\bin\Release\net10.0"
    $compiled = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object {
        $_.Name -cnotmatch '^Rightpad\.Face\.DynamicsStudy\.(dll|deps\.json|runtimeconfig\.json|pdb)$'
    })) { throw 'Unexpected output' }
    $inventory += @(Get-FileHash -LiteralPath $compiled.FullName)
    $inventory | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'files.json') -Encoding UTF8
    Assert-DynamicsStudyInventory
    $mode = '--' + $Suite.ToLowerInvariant()
    Set-Location -LiteralPath $work
    Invoke-DynamicsStudyDotNet 'checks.log' @((Join-Path $bin "$name.dll"),$mode)
    Assert-DynamicsStudyInventory
    & node (Join-Path $project 'Replay.mjs') $mode $oldData 2>&1 | Tee-Object -FilePath (Join-Path $evidence 'replay.log')
    if ($LASTEXITCODE -ne 0) { throw 'Replay failed' }
    Assert-DynamicsStudyInventory
    $reports = @(Get-ChildItem -LiteralPath $work -File -Filter '*.csv')
    $required = if ($Suite -eq 'Full') { 8 } else { 4 }
    if ($reports.Count -ne $required -or ($reports | Where-Object Length -eq 0)) { throw 'Incomplete evidence' }
    Get-FileHash -LiteralPath $reports.FullName | ConvertTo-Json |
        Set-Content -LiteralPath (Join-Path $evidence 'reports.json') -Encoding UTF8
    Write-Output "PASS $Task, $($reports.Count) reports, inventory unchanged"
}
catch {
    $_ | Out-String | Set-Content -LiteralPath (Join-Path $evidence 'failure.txt') -Encoding UTF8
    throw
}
finally {
    Pop-Location
    foreach ($key in $envSaved.Keys) { [Environment]::SetEnvironmentVariable($key,$envSaved[$key],'Process') }
}
