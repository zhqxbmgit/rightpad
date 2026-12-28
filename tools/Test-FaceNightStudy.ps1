# Synthetic only. The test runs offscreen. A separate launcher can display the generated examples.
param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or
    $Task -cnotmatch '\A2026122[67]-face-night-study-r[1-9][0-9]*\z') {
    throw 'Use a dedicated NightStudy task'
}
$folder = "$root\test-results\$Task"
$build = "$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) { throw 'Fresh task required' }
$name = 'Rightpad.Face.NightStudy'
$src = Join-Path $RightpadSourceRoot "windows\$name"
$project = "$src\$name.csproj"
$development = Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$dotnet = "$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$baselines = @(
    "$root\test-results\20261226-face-exposure-study-r6\evidence\study-files.json"
    "$root\test-results\20261226-face-jointstudy-r6\evidence\study-files.json"
    "$root\test-results\20261226-face-lightnext-r6\evidence\files.json"
)

# Only explicit local, managed source links. Never resolve a path from a historical manifest.
[xml]$spec = Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($spec.Project.Sdk -cne 'Microsoft.NET.Sdk' -or
    $spec.Project.PropertyGroup.TargetFramework -cne 'net10.0-windows' -or
    $spec.Project.PropertyGroup.UseAppHost -ne 'false' -or $spec.Project.PropertyGroup.UseWPF -ne 'true' -or
    $spec.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content|//UsingTask') -or
    $spec.InnerText -match 'WINRT_BRIDGE|PROJECTION_FIXTURE') {
    throw 'Unexpected NightStudy project or dependency'
}
$allowed = '\A\.\./Rightpad\.Face\.(ExposureStudy/(Bridge|ExposureReader|Readings|RateStudy|Measurements|EyeMeasure|Comparison)' +
    '|LightStudy/(LightMeter|Baseline)|Natural/TailMotion|JointStudy/(Signals|Pattern)|LightStudyNext/ContourMeter)\.cs\z'
$linked = @(foreach ($node in $spec.SelectNodes('//Compile')) {
    $relative = $node.GetAttribute('Include')
    if ($relative -cnotmatch $allowed) { throw 'Unexpected source link' }
    [IO.Path]::GetFullPath((Join-Path $src $relative))
})
if ($linked.Count -ne 13 -or ($linked | Sort-Object -Unique).Count -ne $linked.Count) { throw 'Missing or duplicate links' }
$sources = @(Get-ChildItem -LiteralPath $src -Force)
if ($sources | Where-Object { $_.PSIsContainer -or ($_.Name -cne "$name.csproj" -and $_.Extension -cne '.cs') }) {
    throw 'Unexpected NightStudy source tree'
}
$inputs = @($PSCommandPath,$development,$dotnet,(Join-Path $PSScriptRoot 'ArtifactPaths.ps1'),
    (Join-Path $RightpadSourceRoot 'global.json'),(Join-Path $RightpadSourceRoot 'Directory.Build.props'),
    (Join-Path $RightpadSourceRoot 'artifact-root.txt')) + $baselines + $sources.FullName + $linked
if (Get-Item -LiteralPath $inputs -Force | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }) {
    throw 'Unexpected linked input'
}
$hashes = @(Get-FileHash -LiteralPath $inputs -Algorithm SHA256)
$exposure = Get-Content -LiteralPath $baselines[0] -Raw -Encoding UTF8 | ConvertFrom-Json
$joint = Get-Content -LiteralPath $baselines[1] -Raw -Encoding UTF8 | ConvertFrom-Json
$light = Get-Content -LiteralPath $baselines[2] -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($file in $linked) {
    $manifest = if ($file -like '*\Rightpad.Face.ExposureStudy\*') { $exposure }
        elseif ($file -like '*\Rightpad.Face.LightStudyNext\*') { $light }
        else { $joint }
    $expected = @($manifest | Where-Object { $_.Path -eq $file })
    $actual = @($hashes | Where-Object { $_.Path -eq $file })
    if ($expected.Count -ne 1 -or $actual.Count -ne 1 -or $expected[0].Algorithm -cne 'SHA256' -or
        $actual[0].Hash -cne $expected[0].Hash) { throw "Frozen source mismatch $file" }
}
function Assert-NightStudyInventory {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -cne $item.Hash) { throw "Changed file $($item.Path)" }
    }
    if (Compare-Object $sources.FullName (Get-ChildItem -LiteralPath $src -Force).FullName -CaseSensitive) {
        throw 'NightStudy source set changed'
    }
    if ($compiled.Count -and (Compare-Object $compiled.FullName (Get-ChildItem -LiteralPath $bin -Force).FullName -CaseSensitive)) {
        throw 'NightStudy output set changed'
    }
}

$created = & $development -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Unexpected task root' }
$evidence = "$folder\evidence"
$feed = New-RightpadDirectory "$evidence\empty-feed"
$patterns = New-RightpadDirectory "$evidence\patterns"
$temp = New-RightpadDirectory "$folder\scratch"
$bin = "$build\$name\bin\Release\net10.0-windows"
$program = "$bin\$name.dll"
$compiled = @()
function Invoke-NightStudyDotNet([string]$Log,[string[]]$Arguments) {
    & $dotnet @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $Log)
    if ($LASTEXITCODE -ne 0) { throw "$Log failed with exit code $LASTEXITCODE" }
}
$saved = @{}
$localEnv = @{
    'TEMP'=$temp; 'TMP'=$temp; 'DOTNET_CLI_HOME'=$temp; 'NUGET_PACKAGES'="$temp\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='1'; 'MSBUILDDISABLENODEREUSE'='1'
}
Push-Location -LiteralPath $RightpadSourceRoot
try {
    foreach ($key in $localEnv.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    $sdk = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -cne '10.0.404') { throw 'Expected SDK 10.0.404' }
    "SDK $sdk, $($linked.Count) linked sources matched r6 manifests, synthetic only" |
        Set-Content -LiteralPath "$evidence\baseline.txt" -Encoding UTF8
    $hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\night-inputs.json" -Encoding UTF8
    Assert-NightStudyInventory
    Invoke-NightStudyDotNet 'night-build.log' @('build',$project,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true')
    $compiled = @(Get-ChildItem -LiteralPath $bin -Force)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object {
        $_.PSIsContainer -or !$_.Length -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $_.Name -cnotmatch '\ARightpad\.Face\.NightStudy\.(dll|deps\.json|runtimeconfig\.json|pdb)\z'
    })) { throw 'Unexpected NightStudy build output' }
    $hashes += @(Get-FileHash -LiteralPath $compiled.FullName -Algorithm SHA256)
    $hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\night-files.json" -Encoding UTF8
    Assert-NightStudyInventory
    Set-Location -LiteralPath $evidence
    try { Invoke-NightStudyDotNet 'night-check.log' @($program,'--fixture',$patterns) }
    finally { Assert-NightStudyInventory }
    if ((Get-Content -LiteralPath "$evidence\night-check.log" -Encoding UTF8 -Tail 1) -cne 'PASS night fixtures') {
        throw 'Missing NightStudy completion marker'
    }
    $views = @('overview.png','exposure.png','quality.png','methods.png','missing.png','tradeoff.png')
    $images = @(Get-ChildItem -LiteralPath $patterns -Force)
    if ($images.Count -ne $views.Count -or (Compare-Object $views $images.Name -CaseSensitive)) {
        throw 'Unexpected NightStudy view set'
    }
    foreach ($image in $images) {
        if ($image.PSIsContainer -or ($image.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $image.Length -lt 24 -or [BitConverter]::ToString([IO.File]::ReadAllBytes($image.FullName),0,8) -cne '89-50-4E-47-0D-0A-1A-0A') {
            throw "Invalid generated PNG $($image.Name)"
        }
    }
    $demo = "$folder\candidate\Night-Demo.cmd"
    @('@echo off','setlocal','set "DOTNET_PROCESSOR_COUNT=1"',('"' + $dotnet + '" "' + $program + '" --demo')) |
        Set-Content -LiteralPath $demo -Encoding ASCII
    Get-FileHash -LiteralPath (@($demo) + $images.FullName) -Algorithm SHA256 | ConvertTo-Json |
        Set-Content -LiteralPath "$evidence\generated-files.json" -Encoding UTF8
    Write-Output "PASS $($hashes.Count) files verified, six generated views. $evidence"
}
catch {
    $_ | Out-String | Set-Content -LiteralPath "$evidence\failure.txt" -Encoding UTF8
    throw
}
finally {
    Pop-Location
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key,$saved[$key],'Process') }
}
