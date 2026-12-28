# Dedicated offline fixture. Create a new task, build exactly one project, run only its console DLL.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('^20261226-face-lightnext-r[1-9][0-9]*$')]
    [string]$Task,
    [ValidateSet('Audit','Develop','Preflight','Full')][string]$Suite = 'Full'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
Assert-RightpadPathSegment $Task
$root = Get-RightpadArtifactRoot
$repo = Split-Path $PSScriptRoot -Parent
if ($root -ine 'C:\rightpad-artifacts' -or $Task -cnotmatch '^20261226-face-lightnext-r[1-9][0-9]*$') {
    throw 'Dedicated local LightStudyNext task required'
}
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$taskPath = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $taskPath) -or (Test-Path -LiteralPath $build)) { throw 'Use a new task' }
if (!(Test-Path -LiteralPath $dotnet -PathType Leaf)) { throw 'Portable SDK missing' }
$name = 'Rightpad.Face.LightStudyNext'
$project = Join-Path $repo "windows\$name"
$csproj = Join-Path $project "$name.csproj"
$study = Join-Path $repo 'windows\Rightpad.Face.LightStudy'
$r4 = Join-Path $root 'test-results\20261226-face-lightstudy-r4\evidence\synthetic'
$fixed = @{
    'LightMeter.cs' = 'A3F378B1D4B18009625206CC27A3AA9B93357EC2B1508CD30B43397E77783D20'
    'Baseline.cs' = '3D4FD94475E15B6EC07ABF5710FD490D7652FAA47F8B4997C50E7A429E0B4C52'
    'LegacyPattern.cs' = '6BA4F64B21CDD5F204DDC06A1A423E2DD992A85F0D6F7B455B8986A90E6F4DCE'
    'Patterns.cs' = 'E58EA9B1D55559AA6E7FD48E6BD9421B3C980A3F57DECA268D6BA91C5C3A7974'
    'Comparison.cs' = '7A689A46C00C685DC25CB9C21D5E7A3AE3AE856DC48977595BA0806CF6CF3D63'
    'TailMotion.cs' = 'B475E1784550828B8E8F81E63978E1A7631B5DADAB9F141E01AEF46BEFFADFEC'
    'holdout-frames.csv' = 'BE24A23C9F77ECE92EAFA0DBFAF8E8A30FD2E7CFD4CF6FD84D09C9238B6B96F6'
    'holdout-original-window.csv' = '5734673E351F6C5E861109B365F7A24B9766FB7F6FF336654A76C22C9B99577D'
}
[xml]$xml = Get-Content -LiteralPath $csproj -Raw -Encoding UTF8
$links = $xml.SelectNodes('//Compile')
if ($xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content') -or
    $links.Count -ne 7) { throw 'Unexpected dependency' }
$inputs = @($PSCommandPath, (Join-Path $repo 'global.json'), (Join-Path $repo 'Directory.Build.props'),
    (Join-Path $PSScriptRoot 'Invoke-Development.ps1'), (Join-Path $PSScriptRoot 'ArtifactPaths.ps1'))
foreach ($link in $links) {
    if ($link.Include -ceq '$(BaseIntermediateOutputPath)FactorProbe.g.cs') { continue }
    if ($link.Include -cnotmatch '^\.\./Rightpad\.Face\.(LightStudy/(Baseline|Comparison|LightMeter|Patterns|LegacyPattern)|Natural/TailMotion)\.cs$') {
        throw 'Unexpected source link'
    }
    $inputs += (Resolve-Path -LiteralPath (Join-Path $project $link.Include)).Path
}
$inputs += @(Get-ChildItem -LiteralPath $project -File | ForEach-Object FullName)
$inputs += @((Join-Path $r4 'holdout-frames.csv'), (Join-Path $r4 'holdout-original-window.csv'))
$inventory = @(Get-FileHash -LiteralPath $inputs)
foreach ($item in $inventory) {
    $key = [IO.Path]::GetFileName($item.Path)
    if ($fixed.ContainsKey($key) -and $fixed[$key] -cne $item.Hash) { throw "Frozen input changed: $key" }
}
function Assert-LightStudyNextInventory {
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
function Invoke-LightStudyNextDotNet([string]$log, [string[]]$arguments) {
    & $dotnet @arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $log)
    if ($LASTEXITCODE -ne 0) { throw "$log failed with exit code $LASTEXITCODE" }
}
Push-Location -LiteralPath $repo
try {
    foreach ($key in $localEnv.Keys) {
        $envSaved[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    # Instrument only an isolated copy, exposing the post-trim central count.
    # Original B/C remain linked and are checked independently on every frame.
    $obj = New-RightpadDirectory (Join-Path $build "$name\obj\Release")
    $probe = Join-Path $obj 'FactorProbe.g.cs'
    $source = [IO.File]::ReadAllText((Join-Path $study 'LightMeter.cs'))
    $pos = $source.IndexOf('public static class LightMeter',[StringComparison]::Ordinal)
    if ($pos -lt 0) { throw 'Meter mismatch' }
    $body = $source.Substring($pos).Replace('public static class LightMeter','internal static class FactorProbe')
    $body = $body.Replace('Axis axis, Method method)', 'Axis axis, Method method, out int middle, out bool wing)')
    $body = $body.Replace('if (location is not', 'middle = 0; wing = false; if (location is not')
    $body = $body.Replace('Failure status = Failure.None;', 'middle = b; wing = center is {} z && (Agrees(z, first) || Agrees(z, last)); Failure status = Failure.None;')
    [IO.File]::WriteAllText($probe, 'namespace Rightpad.Face.LightStudy;' + [Environment]::NewLine + $body)
    $inventory += @(Get-FileHash -LiteralPath $probe)
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -cne '10.0.404') { throw 'Expected SDK 10.0.404' }
    "SDK $sdk, LightStudyNext $Suite, frozen LightStudy and TailMotion, synthetic only" |
        Set-Content -LiteralPath (Join-Path $evidence 'baseline.txt') -Encoding UTF8
    Assert-LightStudyNextInventory
    Invoke-LightStudyNextDotNet 'build.log' @('build',$csproj,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:NuGetAudit=false','-p:RestoreDisableParallel=true')
    $bin = Join-Path $build "$name\bin\Release\net10.0"
    $compiled = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object {
        $_.Name -cnotmatch '^Rightpad\.Face\.LightStudyNext\.(dll|deps\.json|runtimeconfig\.json|pdb)$'
    })) { throw 'Unexpected output' }
    $inventory += @(Get-FileHash -LiteralPath $compiled.FullName)
    $inventory | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'files.json') -Encoding UTF8
    Assert-LightStudyNextInventory
    $mode = '--' + $Suite.ToLowerInvariant()
    Set-Location -LiteralPath $work
    Invoke-LightStudyNextDotNet 'checks.log' @((Join-Path $bin "$name.dll"),$mode)
    Assert-LightStudyNextInventory
    $reports = @(Get-ChildItem -LiteralPath $work -File -Filter '*.csv')
    $required = switch ($Suite) { 'Full' { 10 } 'Preflight' { 7 } 'Develop' { 4 } default { 3 } }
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
