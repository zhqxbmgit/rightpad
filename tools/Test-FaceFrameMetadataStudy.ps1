# Independent, synthetic exposure investigation. No observation / device option.
param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root=Get-RightpadArtifactRoot
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or $Task -cnotmatch '\A20261227-face-framemeta-r[1-9][0-9]*\z') {
    throw 'Dedicated local task required'
}
$folder="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'Use a new task'}
$development=Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$windows="$RightpadSourceRoot\windows"
$name='Rightpad.Face.FrameMetadataStudy'
$src="$windows\$name"
$project="$src\$name.csproj"
$exp="$windows\Rightpad.Face.ExposureStudy"
$wire="$PSScriptRoot\Rightpad.Face.Camera\JointWire.cs"
$hostSource="$windows\Rightpad.Face.Camera\Program.cs"
$watch="$windows\Rightpad.Face.JointWatch\WatchFeed.cs"
$summary="$PSScriptRoot\NightWatchSummary.ps1"
$sdk="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404"
$dotnet="$sdk\dotnet.exe"
$compiler="$sdk\sdk\10.0.404\Roslyn\bincore\csc.dll"
$vc='C:\Program Files\Microsoft Visual Studio\18\Community\VC\Tools\MSVC\14.52.37025'
$kit='C:\Program Files (x86)\Windows Kits\10'
$inc="$kit\Include\10.0.26100.0"
$lib="$kit\Lib\10.0.26100.0"
$cl="$vc\bin\Hostx64\x64\cl.exe"
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach ($file in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {
    "$fx\$file.dll"
}
$refs+=foreach ($file in 'Foundation','Devices','Media','Graphics','Storage') {
    "$env:SystemRoot\System32\WinMetadata\Windows.$file.winmd"
}
[xml]$spec=Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($spec.SelectSingleNode('//PackageReference|//Import|//ProjectReference|//Reference|//Target|//UsingTask') -or
    $spec.Project.PropertyGroup.EnableDefaultCompileItems -ne 'false') {throw 'Unexpected dependency'}
$linked=foreach ($row in $spec.SelectNodes('//Compile')) {
    foreach ($link in ($row.Include -split ';')) {
        if (!$link.StartsWith('../')) {continue}
        if ($link -notmatch '^\.\./Rightpad\.Face\.(ExposureStudy|LightStudy|JointStudy|NightStudy|NightWatch|Natural)/[A-Za-z]+\.cs$') {throw 'Unexpected link'}
        [IO.Path]::GetFullPath("$src\$link")
    }
}
$sources=@($linked)+@($PSCommandPath,$wire,$hostSource,$watch,$summary,$dotnet,$compiler,$cl,
    "$inc\um\mfapi.h",$development,"$PSScriptRoot\ArtifactPaths.ps1","$RightpadSourceRoot\Directory.Build.props",
    "$RightpadSourceRoot\global.json","$RightpadSourceRoot\artifact-root.txt")+$refs+
    @(Get-ChildItem -LiteralPath $src -File | Select-Object -ExpandProperty FullName)
$hashes=Get-FileHash -LiteralPath ($sources | Sort-Object -Unique)
$newList=Get-Content -LiteralPath "$root\test-results\20261227-face-nightshare-r2\evidence\watch-files.json" -Raw | ConvertFrom-Json
foreach ($inputPath in (@($wire,$hostSource,$watch,$summary,$dotnet,$compiler)+$linked+$refs)) {
    $old=@($newList | Where-Object Path -eq $inputPath)
    if ($old.Count -ne 1 -or (Get-FileHash -LiteralPath $inputPath).Hash -cne $old[0].Hash) {
        throw "Input differs from NightWatch r2: $inputPath"
    }
}
$created=& $development -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Unexpected task directory'}
$evidence="$folder\evidence"
$feed=New-RightpadDirectory "$evidence\empty-feed"
$scratch=New-RightpadDirectory "$folder\scratch"
$fixture=New-RightpadDirectory "$build\FrameFixture"
$hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding UTF8
function Invoke-FrameStudy([string]$Exe,[string[]]$Parameters,[string]$Log) {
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
    . "$src\History.ps1"
    Test-FrameHistory $root $evidence

    # Isolate the numeric packet reader and trace checks. Only namespace
    # aliases change in WatchFeed. No reference to the real host or ingress.
    $code=Get-Content -Raw -LiteralPath $hostSource -Encoding UTF8
    $start=$code.IndexOf('    private static void Require(')
    $end=$code.IndexOf('    // A within-frame method comparison')
    if ($start -lt 0 -or $end -le $start) {throw 'Missing pure packet functions'}
    $excerpt=$code.Substring($start,$end-$start)
    if ($excerpt -match 'Process|OwnedChild|DllImport|File\.|Device|StartAsync') {throw 'Packet slice scope'}
    $header='#nullable enable'+[Environment]::NewLine+'using System.Diagnostics; namespace Fixture.Rightpad.Face.Camera; internal static class Program {'
    ($header+[Environment]::NewLine+$excerpt+'}') | Set-Content -Encoding UTF8 -LiteralPath "$fixture\Packet.g.cs"
    (Get-Content -Raw -LiteralPath $watch -Encoding UTF8).Replace('extern alias capture;','#nullable enable').Replace('capture::','global::Fixture.') |
        Set-Content -Encoding UTF8 -LiteralPath "$fixture\WatchFeed.g.cs"

    $native=@('/nologo','/std:c++20','/W3','/EHsc','/MT','/O1','/LD','/Zc:__cplusplus','/permissive-',
        "/I$vc\include","/I$inc\cppwinrt","/I$inc\ucrt","/I$inc\um","/I$inc\shared","/I$inc\winrt",
        "/Fo$fixture\NativeMaps.obj","$src\NativeMaps.cpp",'/link',"/OUT:$fixture\NativeMaps.dll",
        "/IMPLIB:$fixture\NativeMaps.lib","/LIBPATH:$vc\lib\x64","/LIBPATH:$lib\um\x64","/LIBPATH:$lib\ucrt\x64",
        'windowsapp.lib','mfuuid.lib')
    Invoke-FrameStudy $cl $native 'native.log'
    $common=@($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+','/warnaserror+',
        '/platform:x64','/target:exe','/main:Producer')+@($refs | ForEach-Object {"/r:$_"})+
        @($wire,"$exp\Bridge.cs","$exp\Readings.cs","$exp\ExposureReader.cs","$src\Producer.cs")
    foreach ($tag in 'joint','night') {
        $flags=if ($tag -eq 'joint') {'JOINT_WATCH,WINRT_BRIDGE'} else {'JOINT_WATCH,NIGHT_WATCH,WINRT_BRIDGE'}
        $exe="$fixture\$tag-fixture.exe"
        Invoke-FrameStudy $dotnet ($common+@("/define:$flags","/out:$exe")) "$tag-build.log"
        Invoke-FrameStudy $exe @('--fixture') "$tag-projection.log"
    }
    Invoke-FrameStudy $dotnet @('build',$project,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false') 'study-build.log'
    $bin="$build\$name\bin\Release\net10.0"
    $log=@(Invoke-FrameStudy $dotnet @("$bin\$name.dll",'--fixture') 'study-check.log')
    . $summary
    $lines=@($log -clike 'FIXTURE *')
    if ($lines.Count -ne 12 -or $log[-1] -cnotlike 'PASS 48 synthetic*') {throw 'Missing checks'}
    foreach ($row in $lines) {
        $line=$row.Substring(8)
        $queue=@{}
        if (!(Receive-NightWatchSummary $queue $line) -or
            (Complete-NightWatchSummary $queue 'Complete') -cne $line -or $queue.Count) {throw 'Summary mismatch'}
        $null=Receive-NightWatchSummary $queue $line
        if ((Complete-NightWatchSummary $queue 'Stopped') -or $queue.Count) {throw 'Cancelled summary escaped'}
        $null=Receive-NightWatchSummary $queue $line
        $null=Receive-NightWatchSummary $queue $line
        if ((Complete-NightWatchSummary $queue 'Complete') -or $queue.Count) {throw 'Duplicate summary escaped'}
    }
    $log | Where-Object {$_ -cnotlike 'FIXTURE *'} | Select-Object -Last 1
    $results=@(Get-ChildItem -LiteralPath $fixture,$bin -File | Select-Object -ExpandProperty FullName)
    Get-FileHash -LiteralPath $results | ConvertTo-Json | Set-Content -Encoding UTF8 -LiteralPath "$evidence\outputs.json"
    'PASS 12 synthetic summary handoffs, cancellation and duplicate rejection' |
        Tee-Object -FilePath "$evidence\summary-check.log"
    Write-Output $evidence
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
