# Dedicated offline fixture. Create a new task, build exactly one project, run only its console DLL.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('^20261227-face-eyereliability-r[1-9][0-9]*$')]
    [string]$Task,
    [ValidateSet('Develop','Full')][string]$Suite = 'Full'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
Assert-RightpadPathSegment $Task
$root = Get-RightpadArtifactRoot
$repo = Split-Path $PSScriptRoot -Parent
if ($root -ine 'C:\rightpad-artifacts' -or $Task -cnotmatch '^20261227-face-eyereliability-r[1-9][0-9]*$') {
    throw 'Dedicated local EyeReliabilityStudy task required'
}
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$taskPath = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $taskPath) -or (Test-Path -LiteralPath $build)) { throw 'Use a new task' }
if (!(Test-Path -LiteralPath $dotnet -PathType Leaf)) { throw 'Portable SDK missing' }
$name = 'Rightpad.Face.EyeReliabilityStudy'
$project = Join-Path $repo "windows\$name"
$csproj = Join-Path $project "$name.csproj"
$r6 = Join-Path $root 'test-results\20261226-face-lightnext-r6\evidence\synthetic'
$fixed = @{
    'LightMeter.cs' = 'A3F378B1D4B18009625206CC27A3AA9B93357EC2B1508CD30B43397E77783D20'
    'Baseline.cs' = '3D4FD94475E15B6EC07ABF5710FD490D7652FAA47F8B4997C50E7A429E0B4C52'
    'TailMotion.cs' = 'B475E1784550828B8E8F81E63978E1A7631B5DADAB9F141E01AEF46BEFFADFEC'
    'Eyes.cs' = 'FD740FE0B5EC6628DBFE305FE28B7E7C1727407360C7F6B5F845F2FECAEEEA1D'
    'Signals.cs' = '175490AB9CDAFE5E7DF8147BADAC25964F6D9D80E5617193DDA7FBE39F7DED71'
    'Missing.cs' = 'F4F2402DA59F2F0BC76AFD228F77297A87C3DA5E2112842312A05DA216760D38'
    'EyeMeasure.cs' = '762CE16D9662C14948799995B2773E37597236F545D5D221B7CFE512D2667BF6'
    'Measurements.cs' = 'B9667069FC7CBF7FFE7F1A4F58CD408B81184FB84C52365740109508C30CBE43'
}
[xml]$xml = Get-Content -LiteralPath $csproj -Raw -Encoding UTF8
$links = $xml.SelectNodes('//Compile')
if ($xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content') -or
    $links.Count -ne 8) { throw 'Unexpected dependency' }
$inputs = @($PSCommandPath, (Join-Path $repo 'global.json'), (Join-Path $repo 'Directory.Build.props'),
    (Join-Path $PSScriptRoot 'Invoke-Development.ps1'), (Join-Path $PSScriptRoot 'ArtifactPaths.ps1'))
foreach ($link in $links) {
    if ($link.Include -cnotmatch '^\.\./Rightpad\.Face\.(LightStudy/(Baseline|LightMeter)|Natural/TailMotion|ExposureStudy/(EyeMeasure|Measurements)|JointStudy/(Eyes|Signals|Missing))\.cs$') {
        throw 'Unexpected source link'
    }
    $inputs += (Resolve-Path -LiteralPath (Join-Path $project $link.Include)).Path
}
$inputs += @(Get-ChildItem -LiteralPath $project -File | ForEach-Object FullName)
$prior = @{
    (Join-Path $root 'test-results\20261226-face-lightstudy-r4\evidence\synthetic\holdout-frames.csv')='BE24A23C9F77ECE92EAFA0DBFAF8E8A30FD2E7CFD4CF6FD84D09C9238B6B96F6'
    (Join-Path $r6 'holdout-frames.csv')='B9816B5109C8E5CCFD5C60655C75B273DDDDD2AF6AF38026DEB305590C781F95'
    (Join-Path $root 'test-results\20261226-face-motionnext-r5\evidence\synthetic\holdout-events.csv')='39ACC5011252B2765EFC8ABF33D7BAFABC5C3A9A2E40BA1477830E12C7746ECA'
}
foreach($old in $prior.Keys) {
    if ((Get-FileHash -LiteralPath $old).Hash -cne $prior[$old]) { throw 'Frozen synthetic table changed' }
    $inputs += $old
}
$inventory = @(Get-FileHash -LiteralPath $inputs)
foreach ($item in $inventory) {
    $key = [IO.Path]::GetFileName($item.Path)
    if ($fixed.ContainsKey($key) -and $fixed[$key] -cne $item.Hash) { throw "Frozen input changed: $key" }
}
function Assert-EyeReliabilityStudyInventory {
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
function Invoke-EyeReliabilityStudyDotNet([string]$log, [string[]]$arguments) {
    & $dotnet @arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $log)
    if ($LASTEXITCODE -ne 0) { throw "$log failed with exit code $LASTEXITCODE" }
}
Push-Location -LiteralPath $repo
try {
    foreach ($key in $localEnv.Keys) {
        $envSaved[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -cne '10.0.404') { throw 'Expected SDK 10.0.404' }
    "SDK $sdk, EyeReliabilityStudy $Suite, frozen LightStudy and TailMotion, synthetic only" |
        Set-Content -LiteralPath (Join-Path $evidence 'baseline.txt') -Encoding UTF8
    Assert-EyeReliabilityStudyInventory
    Invoke-EyeReliabilityStudyDotNet 'build.log' @('build',$csproj,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:NuGetAudit=false','-p:RestoreDisableParallel=true')
    $bin = Join-Path $build "$name\bin\Release\net10.0"
    $compiled = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object {
        $_.Name -cnotmatch '^Rightpad\.Face\.EyeReliabilityStudy\.(dll|deps\.json|runtimeconfig\.json|pdb)$'
    })) { throw 'Unexpected output' }
    $inventory += @(Get-FileHash -LiteralPath $compiled.FullName)
    $inventory | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'files.json') -Encoding UTF8
    Assert-EyeReliabilityStudyInventory
    $mode = '--' + $Suite.ToLowerInvariant()
    Set-Location -LiteralPath $work
    Invoke-EyeReliabilityStudyDotNet 'checks.log' @((Join-Path $bin "$name.dll"),$mode)
    Assert-EyeReliabilityStudyInventory
    $reports = @(Get-ChildItem -LiteralPath $work -File -Filter '*.csv')
    $required = if ($Suite -eq 'Full') { 12 } else { 7 }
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
