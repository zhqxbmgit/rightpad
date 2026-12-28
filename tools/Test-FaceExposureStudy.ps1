# Standalone, generated-only. NewTask is the only shared action used.
param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
$sdk = 'C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or
    $Task -cnotmatch '\A20261226-face-exposure-study-r[1-9][0-9]*\z' -or
    (Test-Path -LiteralPath "$root\test-results\$Task") -or (Test-Path -LiteralPath "$root\builds\windows\$Task")) {
    throw 'Fresh dedicated offline task required'
}
$name = 'Rightpad.Face.ExposureStudy'
$src = Join-Path $RightpadSourceRoot "windows\$name"
$project = Join-Path $src "$name.csproj"
$development = Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$hostExe = Join-Path $sdk 'dotnet.exe'
[xml]$xml = Get-Content -LiteralPath $project -Encoding UTF8 -Raw
if ($xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content|//Compile')) {
    throw 'Unexpected project dependency'
}
$code = @(Get-ChildItem -LiteralPath $src -File -Filter '*.cs')
$inputs = @($project,$PSCommandPath,$development,(Join-Path $PSScriptRoot 'ArtifactPaths.ps1'),
    (Join-Path $RightpadSourceRoot 'Directory.Build.props'),$hostExe) + $code.FullName
$hashes = @(Get-FileHash -LiteralPath $inputs)
$folder = & $development -Action NewTask -Task $Task -Configuration Release
if ($folder -cne "$root\test-results\$Task") { throw 'Unexpected task location' }
$evidence = Join-Path $folder 'evidence'
$feed = New-RightpadDirectory "$evidence\empty-feed"
$patterns = New-RightpadDirectory "$evidence\patterns"
$fxOut = New-RightpadDirectory "$root\builds\windows\$Task\ExposureBridge"
$bin = "$root\builds\windows\$Task\$name\bin\Release\net10.0-windows"
function Assert-StudyInputs {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed $($item.Path)" }
    }
    if (Compare-Object $code.FullName (Get-ChildItem -LiteralPath $src -File -Filter '*.cs').FullName) { throw 'Source set changed' }
}
function Invoke-StudyCompiler([string[]]$Parameters,[string]$LogName) {
    & $hostExe @Parameters 2>&1 | Tee-Object -FilePath (Join-Path $evidence $LogName)
    if ($LASTEXITCODE -ne 0) { throw "Offline task failed ($LASTEXITCODE) – $LogName" }
}

# Use the same installed Framework projection as TinyVideo without linking a camera worker.
$fx = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$metadata = Join-Path $env:SystemRoot 'System32\WinMetadata'
$refs = foreach ($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {
    "/r:$fx\$lib.dll"
}
$refs += foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') { "/r:$metadata\Windows.$lib.winmd" }
$bridge = Join-Path $fxOut 'ExposureBridge.dll'
$common = @("$sdk\sdk\10.0.404\Roslyn\bincore\csc.dll",'/nologo','/noconfig','/nostdlib+','/optimize+',
    '/deterministic+','/warnaserror+','/platform:x64','/define:WINRT_BRIDGE')+
    $refs+@("$src\ExposureReader.cs","$src\Bridge.cs","$src\Readings.cs")
$fixture = Join-Path $fxOut 'ProjectionFixture.exe'
Invoke-StudyCompiler ($common+@('/target:library',"/out:$bridge")) 'projection-build.log'
Invoke-StudyCompiler ($common+@('/target:exe','/define:PROJECTION_FIXTURE',"/out:$fixture",
    "$src\ExposureChecks.cs","$src\ProjectionChecks.cs")) 'projection-test-build.log'
Write-Output 'PASS read-only WinRT projection compiled'
Invoke-StudyCompiler @('build',$project,'-c','Release','-m:1','-warnaserror',
    "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
    '-p:NuGetAudit=false','-p:UseSharedCompilation=false') 'study-build.log'
$out = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
if ($out.Count -ne 4 -or ($out | Where-Object { $_.Name -cnotmatch '^Rightpad\.Face\.ExposureStudy\.(dll|deps\.json|runtimeconfig\.json|pdb)$' })) {
    throw 'Unexpected build output'
}
$hashes += Get-FileHash -LiteralPath (@($bridge,$fixture)+$out.FullName)
$hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\study-files.json" -Encoding UTF8
Assert-StudyInputs
$program = "$bin\$name.dll"
try {
    & $fixture --fixture 2>&1 | Tee-Object -FilePath "$evidence\projection-check.log"
    if ($LASTEXITCODE -ne 0) { throw 'Framework fake input check failed' }
    Invoke-StudyCompiler @($program,'--fixture',$patterns) 'study-check.log'
} finally { Assert-StudyInputs }
$log = Get-Content -LiteralPath "$evidence\study-check.log" -Encoding UTF8
$proof = @(Get-Content -LiteralPath "$evidence\projection-check.log" -Encoding UTF8)
if ($proof.Count -ne 2 -or $proof[0] -cnotlike 'PASS value layout *' -or
    $proof[1] -cne 'PASS Framework generated fields only' -or @($log -ceq $proof[0]).Count -ne 1) {
    throw 'Framework and NET fixture layouts differ'
}
foreach ($step in 'exposure','cadence','eyes','timeline','views') {
    if (@($log -ceq "PASS $step").Count -ne 1) { throw "Missing $step" }
}
if ($log[-1] -cne 'PASS exposure study generated only' -or (Get-ChildItem -LiteralPath $patterns -Force).Count -ne 5) {
    throw 'Missing offline evidence'
}
foreach ($scene in 'metadata','controls','rates','eyes','missing') {
    if (!(Get-Item -LiteralPath "$patterns\$scene.png").Length) { throw "Missing $scene" }
}
@('@echo off',('"' + $hostExe + '" "' + $program + '" --demo')) | Set-Content -LiteralPath "$folder\candidate\Exposure-Demo.cmd" -Encoding ASCII
Write-Output "PASS $($hashes.Count) files verified. Offline only. $evidence"
