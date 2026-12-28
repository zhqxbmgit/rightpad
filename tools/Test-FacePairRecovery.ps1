# Explicit build, read-only check, or one foreground readback with deadline protection. No video.
param(
    [Parameter(Mandatory)][string]$Task,
    [Parameter(Mandatory)][ValidateSet('BuildTest','InspectOnly','ForegroundOnce')][string]$Action
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root=Get-RightpadArtifactRoot
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or $Task -cnotmatch '\A20261227-face-pairrecovery-r[1-9][0-9]*\z') {
    throw 'Use the dedicated control recovery task'
}
$folder="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
$development=Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$windows="$RightpadSourceRoot\windows"
$name='Rightpad.Face.PairRecovery'
$src="$windows\$name"
$project="$src\$name.csproj"
$sdk="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404"
$dotnet="$sdk\dotnet.exe"
[xml]$spec=Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($spec.SelectSingleNode('//PackageReference|//Import|//ProjectReference|//Reference|//Target|//UsingTask') -or
    $spec.InnerText -match 'WINRT_BRIDGE|PROJECTION_FIXTURE') {throw 'Unexpected dependency'}
$links=@("$windows\Rightpad.Face.PairWatch\Sentinel.cs")
if ($spec.SelectNodes('//Compile').Count -ne 1 -or
    (Compare-Object $links @($spec.SelectNodes('//Compile') | ForEach-Object { [IO.Path]::GetFullPath("$src\$($_.Include)") }))) {
    throw 'Only the checked Sentinel can be linked'
}
$baseline=Get-Content -LiteralPath "$root\test-results\20261227-face-pairwatch-r8\evidence\watch-inputs.json" -Raw | ConvertFrom-Json
foreach ($path in @($links)+@($dotnet)) {
    $item=@($baseline | Where-Object Path -eq $path)
    if ($item.Count -ne 1 -or (Get-FileHash -LiteralPath $path).Hash -ne $item[0].Hash) {throw "Unexpected baseline $path"}
}
$sources=@($PSCommandPath,$project,$dotnet,$development,"$PSScriptRoot\Invoke-PairRecoveryGuard.ps1",
    "$PSScriptRoot\ArtifactPaths.ps1","$RightpadSourceRoot\Directory.Build.props","$RightpadSourceRoot\global.json",
    "$RightpadSourceRoot\artifact-root.txt")+$links+@(Get-ChildItem -LiteralPath $src -File | Select-Object -ExpandProperty FullName)
$hashes=Get-FileHash -LiteralPath ($sources | Sort-Object -Unique)
$evidence="$folder\evidence"
$bin="$build\$name\bin\Release\net10.0-windows"
$main="$bin\$name.dll"
$marker="$root\test-results\20261227-face-pairfront-used"
if ((Get-FileHash -LiteralPath "$root\test-results\20261227-face-pairdiagnostic-used").Hash -cne
    'F49DC6161D899BFA6E7902526F04BAF0B5C0398AD28C587E73F464E01F8CDE18') {throw 'Previous diagnosis not intact'}
if ((Get-FileHash -LiteralPath "$root\test-results\20261227-face-pairrecovery-used").Hash -cne
    '6D709E0F272CC40858BB2BEA72714874BDDBCA68386755157DA3AF736485446C') {throw 'Previous check not intact'}
function Get-RecoveryInventory {
    $files=@(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($files.Count -ne 4 -or ($files | Where-Object Name -cnotmatch '^Rightpad\.Face\.PairRecovery\.(dll|pdb|deps\.json|runtimeconfig\.json)$')) {
        throw 'Unexpected runtime content'
    }
    @($hashes)+@(Get-FileHash -LiteralPath (@($files.FullName)+@("$evidence\fixture.log")))
}
if ($Action -ne 'BuildTest') {
    $expected=Get-Content -LiteralPath "$evidence\verified.json" -Raw | ConvertFrom-Json
    if (Compare-Object $expected @(Get-RecoveryInventory) -Property Path,Hash -CaseSensitive) {throw 'Unverified build'}
    $cycle=$Action -eq 'ForegroundOnce'
    if ($cycle -and (Test-Path -LiteralPath $marker)) {throw 'Control check already claimed'}
    if ($cycle -and !(Test-Path -LiteralPath "$evidence\inspect-passed.log")) {throw 'Inspect first'}
    if (![Environment]::UserInteractive -or
        (Get-Process -Id $PID).SessionId -notin @(Get-Process -Name explorer | ForEach-Object SessionId)) {
        throw 'Interactive desktop required'
    }
    $deviceList = @(pnputil.exe /enum-devices /connected /class Camera)
    $tail = @($deviceList | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
    if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($deviceList -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
        throw 'Missing or ambiguous Tail 2S'
    }
    $oldInstance=$env:RIGHTPAD_TAIL_INSTANCE
    $oldRequest=$env:RIGHTPAD_EXPOSURE_REQUEST
    try {
        $env:RIGHTPAD_TAIL_INSTANCE=$tail[0].Matches[0].Groups[1].Value
        $option='--inspect'
        if ($cycle) {
            $option='--foreground'
            $env:RIGHTPAD_EXPOSURE_REQUEST='foreground-readback'
        }
        $log="$evidence\$Action-$([DateTime]::UtcNow.Ticks).log"
        & $dotnet $main $option | Tee-Object -FilePath $log
        $status=$LASTEXITCODE
        $lines=@(Get-Content -LiteralPath $log)
        if ($status -ne 0 -or $lines.Count -ne (2+[int]$cycle) -or
            $lines[0] -cne 'ARMED auto face EV=0 ISO=100..6400 preview=off' -or
            $lines[-1] -cne 'CONFIRMED auto face EV=0 ISO=100..6400 preview=off guardExit=0' -or
            ($cycle -and ($lines[1] -cne 'MANUAL shutter=1/60 ISO=6400 preview=off' -or !(Test-Path -LiteralPath $marker)))) {
            throw "Check not confirmed ($status). Verify settings independently. Do not repeat the switch."
        }
        if (!$cycle -and !(Test-Path -LiteralPath $marker)) {
            $lines | Set-Content -LiteralPath "$evidence\inspect-passed.log" -Encoding UTF8
        }
    } finally {
        $env:RIGHTPAD_TAIL_INSTANCE=$oldInstance
        $env:RIGHTPAD_EXPOSURE_REQUEST=$oldRequest
    }
    return
}
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'Use a fresh task'}
$created=& $development -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Unexpected task directory'}
$evidence="$folder\evidence"
$feed=New-RightpadDirectory "$evidence\empty-feed"
$scratch=New-RightpadDirectory "$folder\scratch"
$hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding UTF8

function Invoke-PairRecoveryTool([string]$Exe,[string[]]$Parameters,[string]$Log) {
    & $Exe @Parameters 2>&1 | Tee-Object -FilePath "$evidence\$Log"
    if ($LASTEXITCODE -ne 0) {throw "Failure in $Log ($LASTEXITCODE)"}
}
$localEnv=@{
    'TEMP'=$scratch;'TMP'=$scratch;'DOTNET_CLI_HOME'=$scratch;'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1';'DOTNET_NOLOGO'='1';'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false';'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='1';'MSBUILDDISABLENODEREUSE'='1'
}
$saved=@{}
Push-Location -LiteralPath $RightpadSourceRoot
try {
    foreach ($key in $localEnv.Keys) {
        $saved[$key]=[Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    Invoke-PairRecoveryTool $dotnet @('build',$project,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false') 'build.log'
    & $dotnet $main --unsupported
    if ($LASTEXITCODE -ne 64) {throw 'Unknown entry not rejected'}
    Invoke-PairRecoveryTool $dotnet @($main,'--fixture') 'fixture.log'
    $checks=@(Get-Content -LiteralPath "$evidence\fixture.log")
    if ($checks.Count -ne 6 -or $checks[5] -cne 'PASS foreground readback, incomplete readings, no click, deadline and failed recovery' -or $checks[4] -cne 'PASS numeric formats, pending fields, mismatch and timeout' -or $checks[0] -cne 'PASS scheduled virtual recovery on release' -or
        $checks[1] -cne 'PASS scheduled virtual recovery on disconnect' -or
        $checks[2] -cne 'UNCONFIRMED stage=MANUAL earlyRecovery=True' -or
        $checks[3] -cne 'PASS recovery receipt alone cannot confirm manual mode') { throw 'Fixture verification failed' }
    Get-RecoveryInventory | ConvertTo-Json | Set-Content -LiteralPath "$evidence\verified.json" -Encoding UTF8
} catch {
    $_ | Out-String | Set-Content -LiteralPath "$evidence\failure.txt" -Encoding UTF8
    throw
} finally {
    Pop-Location
    foreach ($key in $saved.Keys) {[Environment]::SetEnvironmentVariable($key,$saved[$key],'Process')}
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -cne $item.Hash) {throw "Changed input $($item.Path)"}
    }
}
