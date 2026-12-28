# Dedicated offline fixture. Create a new task, build exactly one project, run only its console DLL.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)]
    [ValidatePattern('^20261226-face-lightstudy-r[1-9][0-9]*$')]
    [string]$Task,
    [switch]$DevelopmentOnly
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
Assert-RightpadPathSegment $Task
$root = Get-RightpadArtifactRoot
$repo = Split-Path $PSScriptRoot -Parent
if ($root -ine 'C:\rightpad-artifacts' -or $Task -cnotmatch '^20261226-face-lightstudy-r[1-9][0-9]*$') {
    throw 'Dedicated local LightStudy task required'
}
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$taskPath = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $taskPath) -or (Test-Path -LiteralPath $build)) { throw 'Use a new task' }
if (!(Test-Path -LiteralPath $dotnet -PathType Leaf)) { throw 'Portable SDK missing' }
$name = 'Rightpad.Face.LightStudy'
$project = Join-Path $repo "windows\$name"
$csproj = Join-Path $project "$name.csproj"
$natural = Join-Path $repo 'windows\Rightpad.Face.Natural'
$motion = Join-Path $natural 'TailMotion.cs'
$pixels = Join-Path $natural 'TailPixels.cs'
[xml]$xml = Get-Content -LiteralPath $csproj -Raw -Encoding UTF8
$links = $xml.SelectNodes('//Compile')
if ($xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content') -or
    $links.Count -ne 1 -or $links[0].Include -cne '../Rightpad.Face.Natural/TailMotion.cs') {
    throw 'Unexpected project reference'
}
$paint = Join-Path $natural 'TailPixelTests.cs'
$inputs = @($PSCommandPath, $motion, $pixels, $paint, (Join-Path $repo 'global.json'),
    (Join-Path $repo 'Directory.Build.props'), (Join-Path $PSScriptRoot 'Invoke-Development.ps1'),
    (Join-Path $PSScriptRoot 'ArtifactPaths.ps1'))
$inputs += @(Get-ChildItem -LiteralPath $project -File | ForEach-Object FullName)
$inventory = @(Get-FileHash -LiteralPath $inputs)
function Assert-LightStudyInventory {
    foreach ($item in $inventory) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -cne $item.Hash) { throw "Changed during run: $($item.Path)" }
    }
}
function Get-LightStudyMethods([string]$path, [string[]]$methods = @('TailMotion.Site Site', 'double? Measure')) {
    $code = [IO.File]::ReadAllText($path).Replace([string][char]13,'')
    foreach ($signature in $methods) {
        $start = $code.IndexOf("    internal static $signature(",[StringComparison]::Ordinal)
        if ($start -lt 0) { throw "Missing method $signature" }
        $end = $code.IndexOf(([string][char]10 + '    }' + [char]10),$start,[StringComparison]::Ordinal)
        if ($end -le $start) { throw "Unrecognised method $signature" }
        $code.Substring($start, $end - $start + 6)
    }
}
$original = Get-LightStudyMethods $pixels
$copy = Get-LightStudyMethods (Join-Path $project 'Baseline.cs')
if ($original[0] -cne $copy[0] -or $original[1] -cne $copy[1]) { throw 'Baseline differs from Natural' }
if ((Get-LightStudyMethods $paint 'void Paint') -cne (Get-LightStudyMethods (Join-Path $project 'LegacyPattern.cs') 'void Paint')) {
    throw 'Independent renderer differs from Natural'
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
function Invoke-LightStudyDotNet([string]$log, [string[]]$arguments) {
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
    "SDK $sdk, exact Site and Measure, linked TailMotion, developmentOnly=$DevelopmentOnly" |
        Set-Content -LiteralPath (Join-Path $evidence 'baseline.txt') -Encoding UTF8
    Assert-LightStudyInventory
    Invoke-LightStudyDotNet 'build.log' @('build',$csproj,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:NuGetAudit=false','-p:RestoreDisableParallel=true')
    $bin = Join-Path $build "$name\bin\Release\net10.0"
    $compiled = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object {
        $_.Name -cnotmatch '^Rightpad\.Face\.LightStudy\.(dll|deps\.json|runtimeconfig\.json|pdb)$'
    })) { throw 'Unexpected output' }
    $inventory += @(Get-FileHash -LiteralPath $compiled.FullName)
    $inventory | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'files.json') -Encoding UTF8
    Assert-LightStudyInventory
    $mode = if ($DevelopmentOnly) { '--development' } else { '--offline' }
    Set-Location -LiteralPath $work
    Invoke-LightStudyDotNet 'checks.log' @((Join-Path $bin "$name.dll"),$mode)
    Assert-LightStudyInventory
    $reports = @(Get-ChildItem -LiteralPath $work -File -Filter '*.csv')
    $expected = if ($DevelopmentOnly) { 12 } else { 23 }
    if ($reports.Count -ne $expected) { throw 'Incomplete evidence' }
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
