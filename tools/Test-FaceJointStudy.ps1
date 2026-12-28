# Offline only. NewTask creates the task, then one managed WPF project runs offscreen.
param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
$folder = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or
    $Task -cnotmatch '\A20261226-face-jointstudy-r[1-9][0-9]*\z' -or
    (Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {
    throw 'Fresh dedicated JointStudy task required'
}
$name = 'Rightpad.Face.JointStudy'
$src = Join-Path $RightpadSourceRoot "windows\$name"
$project = Join-Path $src "$name.csproj"
$development = Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$frozen = Join-Path $root 'test-results\20261226-face-lightstudy-r4\evidence\files.json'
$exposure = Join-Path $root 'test-results\20261226-face-exposure-study-r6\evidence\study-files.json'
$pixels = Join-Path $RightpadSourceRoot 'windows\Rightpad.Face.Natural\TailPixels.cs'
$baseline = Join-Path $RightpadSourceRoot 'windows\Rightpad.Face.LightStudy\Baseline.cs'
$expected = @(
    '../Rightpad.Face.ExposureStudy/Bridge.cs', '../Rightpad.Face.ExposureStudy/ExposureReader.cs',
    '../Rightpad.Face.ExposureStudy/Readings.cs', '../Rightpad.Face.ExposureStudy/RateStudy.cs',
    '../Rightpad.Face.ExposureStudy/Measurements.cs', '../Rightpad.Face.ExposureStudy/EyeMeasure.cs',
    '../Rightpad.Face.LightStudy/LightMeter.cs', '../Rightpad.Face.LightStudy/Baseline.cs',
    '../Rightpad.Face.Natural/TailMotion.cs'
)
[xml]$xml = Get-Content -LiteralPath $project -Encoding UTF8 -Raw
$links = @($xml.SelectNodes('//Compile') | ForEach-Object { $_.GetAttribute('Include') })
if ($xml.Project.Sdk -cne 'Microsoft.NET.Sdk' -or
    $xml.Project.PropertyGroup.TargetFramework -cne 'net10.0-windows' -or
    $xml.Project.PropertyGroup.UseAppHost -ne 'false' -or $xml.Project.PropertyGroup.UseWPF -ne 'true' -or
    $xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content|//UsingTask') -or
    $xml.InnerText -match 'WINRT_BRIDGE|PROJECTION_FIXTURE' -or $links.Count -ne $expected.Count -or
    (Compare-Object $expected $links -CaseSensitive)) {
    throw 'Unexpected JointStudy project or dependency'
}
$linked = @($expected | ForEach-Object { [IO.Path]::GetFullPath((Join-Path $src $_)) })
$sources = @(Get-ChildItem -LiteralPath $src -Force)
if ($sources | Where-Object { $_.PSIsContainer -or ($_.Name -cne "$name.csproj" -and $_.Extension -cnotin '.cs','.xaml') }) {
    throw 'Unexpected source tree'
}
$inputs = @($PSCommandPath,$development,$dotnet,$frozen,$exposure,$pixels,(Join-Path $PSScriptRoot 'ArtifactPaths.ps1'),
    (Join-Path $RightpadSourceRoot 'global.json'),(Join-Path $RightpadSourceRoot 'Directory.Build.props'),
    (Join-Path $RightpadSourceRoot 'artifact-root.txt')) + $sources.FullName + $linked
$hashes = @(Get-FileHash -LiteralPath $inputs -Algorithm SHA256)
function Assert-JointStudyInventory {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
    if (Compare-Object $sources.FullName (Get-ChildItem -LiteralPath $src -Force).FullName -CaseSensitive) {
        throw 'JointStudy source set changed'
    }
}

# Never follow paths supplied by a manifest. Match only explicitly linked files.
$r4 = Get-Content -LiteralPath $frozen -Raw -Encoding UTF8 | ConvertFrom-Json
$r6 = Get-Content -LiteralPath $exposure -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($file in $linked) {
    $manifest = if ($file -like '*\Rightpad.Face.ExposureStudy\*') { $r6 } else { $r4 }
    $entry = @($manifest | Where-Object { $_.Path -eq $file })
    if ($entry.Count -ne 1 -or $entry[0].Algorithm -ne 'SHA256' -or
        $entry[0].Hash -ne (Get-FileHash -LiteralPath $file).Hash) {
        throw "Frozen study mismatch for $file"
    }
}
function Get-JointStudyMethod([string]$Path,[string]$Signature) {
    $text = [IO.File]::ReadAllText($Path).Replace([string][char]13,'')
    $start = $text.IndexOf("    internal static $Signature(",[StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing $Signature" }
    $end = $text.IndexOf(([string][char]10 + '    }' + [char]10),$start,[StringComparison]::Ordinal)
    if ($end -le $start) { throw "Unrecognised method $Signature" }
    $text.Substring($start,$end-$start+6)
}
foreach ($signature in 'TailMotion.Site Site','double? Measure') {
    if (![string]::Equals((Get-JointStudyMethod $pixels $signature),(Get-JointStudyMethod $baseline $signature),
        [StringComparison]::Ordinal)) { throw "Natural baseline differs for $signature" }
}

$created = & $development -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Unexpected task root' }
$evidence = Join-Path $folder 'evidence'
$feed = New-RightpadDirectory "$evidence\empty-feed"
$patterns = New-RightpadDirectory "$evidence\patterns"
$temp = New-RightpadDirectory "$folder\scratch"
$bin = "$build\$name\bin\Release\net10.0-windows"
$program = "$bin\$name.dll"
function Invoke-JointStudyDotNet([string]$Log,[string[]]$Arguments) {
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
    "SDK $sdk, ExposureStudy r6 and LightStudy r4 matched, Natural Site and Measure identical" |
        Set-Content -LiteralPath "$evidence\baseline.txt" -Encoding UTF8
    Assert-JointStudyInventory
    Invoke-JointStudyDotNet 'study-build.log' @('build',$project,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true')
    $compiled = @(Get-ChildItem -LiteralPath $bin -Force)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object {
        $_.PSIsContainer -or !$_.Length -or $_.Name -cnotmatch '^Rightpad\.Face\.JointStudy\.(dll|deps\.json|runtimeconfig\.json|pdb)$'
    })) { throw 'Unexpected JointStudy build output' }
    $hashes += @(Get-FileHash -LiteralPath $compiled.FullName)
    $hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\study-files.json" -Encoding UTF8
    Assert-JointStudyInventory
    Set-Location -LiteralPath $evidence
    try { Invoke-JointStudyDotNet 'study-check.log' @($program,'--fixture',$patterns) }
    finally { Assert-JointStudyInventory }
    if (Compare-Object $compiled.FullName (Get-ChildItem -LiteralPath $bin -Force).FullName -CaseSensitive) {
        throw 'JointStudy output set changed'
    }
    if ((Get-Content -LiteralPath "$evidence\study-check.log" -Encoding UTF8 -Tail 1) -cne 'PASS joint study generated only') {
        throw 'Missing JointStudy completion marker'
    }
    $views = @('overview.png','eyes.png','methods.png','continuity.png','exposure.png','timing.png','limited.png')
    $images = @(Get-ChildItem -LiteralPath $patterns -Force)
    if ($images.Count -ne $views.Count -or (Compare-Object $views $images.Name -CaseSensitive)) {
        throw 'Unexpected JointStudy view set'
    }
    foreach ($image in $images) {
        if ($image.PSIsContainer -or ($image.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $image.Length -lt 24 -or [BitConverter]::ToString([IO.File]::ReadAllBytes($image.FullName),0,8) -cne '89-50-4E-47-0D-0A-1A-0A') {
            throw "Invalid generated PNG $($image.Name)"
        }
    }
    $demo = "$folder\candidate\Joint-Demo.cmd"
    @('@echo off','setlocal','set "DOTNET_PROCESSOR_COUNT=1"',('"' + $dotnet + '" "' + $program + '" --demo')) |
        Set-Content -LiteralPath $demo -Encoding ASCII
    Get-FileHash -LiteralPath (@($demo) + $images.FullName) | ConvertTo-Json |
        Set-Content -LiteralPath "$evidence\generated-files.json" -Encoding UTF8
    Write-Output "PASS $($hashes.Count) files verified, seven generated views. $evidence"
}
finally {
    Pop-Location
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key,$saved[$key],'Process') }
}
