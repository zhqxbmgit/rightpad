# Dedicated offline fixture. Create a new task, build exactly one project, run only its console DLL.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('^20261226-face-motionnext-r[1-9][0-9]*$')]
    [string]$Task,
    [ValidateSet('Audit','Develop','Full')][string]$Suite = 'Full'
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
Assert-RightpadPathSegment $Task
$root = Get-RightpadArtifactRoot
$repo = Split-Path $PSScriptRoot -Parent
if ($root -ine 'C:\rightpad-artifacts' -or $Task -cnotmatch '^20261226-face-motionnext-r[1-9][0-9]*$') {
    throw 'Dedicated local MotionStudyNext task required'
}
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$taskPath = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $taskPath) -or (Test-Path -LiteralPath $build)) { throw 'Use a new task' }
if (!(Test-Path -LiteralPath $dotnet -PathType Leaf)) { throw 'Portable SDK missing' }
$name = 'Rightpad.Face.MotionStudyNext'
$project = Join-Path $repo "windows\$name"
$csproj = Join-Path $project "$name.csproj"
$r6 = Join-Path $root 'test-results\20261226-face-lightnext-r6\evidence\synthetic'
$fixed = @{
    'LightMeter.cs' = 'A3F378B1D4B18009625206CC27A3AA9B93357EC2B1508CD30B43397E77783D20'
    'Baseline.cs' = '3D4FD94475E15B6EC07ABF5710FD490D7652FAA47F8B4997C50E7A429E0B4C52'
    'LegacyPattern.cs' = '6BA4F64B21CDD5F204DDC06A1A423E2DD992A85F0D6F7B455B8986A90E6F4DCE'
    'Patterns.cs' = 'E58EA9B1D55559AA6E7FD48E6BD9421B3C980A3F57DECA268D6BA91C5C3A7974'
    'Comparison.cs' = '7A689A46C00C685DC25CB9C21D5E7A3AE3AE856DC48977595BA0806CF6CF3D63'
    'TailMotion.cs' = 'B475E1784550828B8E8F81E63978E1A7631B5DADAB9F141E01AEF46BEFFADFEC'
    'holdout-frames.csv' = 'B9816B5109C8E5CCFD5C60655C75B273DDDDD2AF6AF38026DEB305590C781F95'
    'ContourMeter.cs' = 'FD6AEA82C6CB9E9DE98EEBBB61B15B36042DE1AAFFAACFD464B3DE943A8DDCCE'
    'Scenes.cs' = 'B6CBC9FB8784AE97BB161BED2F8B03A7E2705B6140CDF8569A3657583C7ADACA'
}
[xml]$xml = Get-Content -LiteralPath $csproj -Raw -Encoding UTF8
$links = $xml.SelectNodes('//Compile')
if ($xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content') -or
    $links.Count -ne 9) { throw 'Unexpected dependency' }
$inputs = @($PSCommandPath, (Join-Path $repo 'global.json'), (Join-Path $repo 'Directory.Build.props'),
    (Join-Path $PSScriptRoot 'Invoke-Development.ps1'), (Join-Path $PSScriptRoot 'ArtifactPaths.ps1'))
foreach ($link in $links) {
    if ($link.Include -ceq '$(BaseIntermediateOutputPath)MotionProbe.g.cs') { continue }
    if ($link.Include -cnotmatch '^\.\./Rightpad\.Face\.(LightStudy/(Baseline|Comparison|LightMeter|Patterns|LegacyPattern)|Natural/TailMotion|LightStudyNext/(ContourMeter|Scenes))\.cs$') {
        throw 'Unexpected source link'
    }
    $inputs += (Resolve-Path -LiteralPath (Join-Path $project $link.Include)).Path
}
$inputs += @(Get-ChildItem -LiteralPath $project -File | ForEach-Object FullName)
$inputs += (Join-Path $r6 'holdout-frames.csv')
$inventory = @(Get-FileHash -LiteralPath $inputs)
foreach ($item in $inventory) {
    $key = [IO.Path]::GetFileName($item.Path)
    if ($fixed.ContainsKey($key) -and $fixed[$key] -cne $item.Hash) { throw "Frozen input changed: $key" }
}
function Assert-MotionStudyNextInventory {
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
function Invoke-MotionStudyNextDotNet([string]$log, [string[]]$arguments) {
    & $dotnet @arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $log)
    if ($LASTEXITCODE -ne 0) { throw "$log failed with exit code $LASTEXITCODE" }
}
Push-Location -LiteralPath $repo
try {
    foreach ($key in $localEnv.Keys) {
        $envSaved[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    # Observe raw per-zone validity even when the original rejects the entire eye.
    $obj = New-RightpadDirectory (Join-Path $build "$name\obj\Release")
    $probe = Join-Path $obj 'MotionProbe.g.cs'
    $body = [IO.File]::ReadAllText((Join-Path $repo 'windows\Rightpad.Face.Natural\TailMotion.cs'))
    $guard = 'if(mask!=7 && (!partial || !Enough(mask))) return null;'
    if (!$body.Contains($guard)) {throw 'Frozen mask check changed'}
    $body = $body.Replace('TailMotion','MotionProbe').Replace($guard,'')
    [IO.File]::WriteAllText($probe, $body)
    $inventory += @(Get-FileHash -LiteralPath $probe)
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -cne '10.0.404') { throw 'Expected SDK 10.0.404' }
    "SDK $sdk, MotionStudyNext $Suite, frozen LightStudy and TailMotion, synthetic only" |
        Set-Content -LiteralPath (Join-Path $evidence 'baseline.txt') -Encoding UTF8
    Assert-MotionStudyNextInventory
    Invoke-MotionStudyNextDotNet 'build.log' @('build',$csproj,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:NuGetAudit=false','-p:RestoreDisableParallel=true')
    $bin = Join-Path $build "$name\bin\Release\net10.0"
    $compiled = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object {
        $_.Name -cnotmatch '^Rightpad\.Face\.MotionStudyNext\.(dll|deps\.json|runtimeconfig\.json|pdb)$'
    })) { throw 'Unexpected output' }
    $inventory += @(Get-FileHash -LiteralPath $compiled.FullName)
    $inventory | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'files.json') -Encoding UTF8
    Assert-MotionStudyNextInventory
    $mode = '--' + $Suite.ToLowerInvariant()
    Set-Location -LiteralPath $work
    Invoke-MotionStudyNextDotNet 'checks.log' @((Join-Path $bin "$name.dll"),$mode)
    Assert-MotionStudyNextInventory
    $reports = @(Get-ChildItem -LiteralPath $work -File -Filter '*.csv')
    $required = switch ($Suite) { 'Full' { 11 } 'Develop' { 5 } default { 2 } }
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
