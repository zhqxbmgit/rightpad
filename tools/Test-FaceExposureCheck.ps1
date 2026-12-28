# Built-in data only. Compile the pure reader against both local runtimes.
# No observation preparation, device access, model, launch ticket or submission.
param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root=Get-RightpadArtifactRoot
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or $Task -cnotmatch '\A20261227-face-aecheck-r[1-9][0-9]*\z') {
    throw 'Use the dedicated exposure check task'
}
$folder="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'Use a fresh task'}
$development=Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$windows="$RightpadSourceRoot\windows"
$name='Rightpad.Face.ExposureCheck'
$src="$windows\$name"
$project="$src\$name.csproj"
$exp="$windows\Rightpad.Face.ExposureStudy"
$native="$windows\Rightpad.Face.FrameMetadataStudy\NativeMaps.cpp"
$sdk="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404"
$dotnet="$sdk\dotnet.exe"
$compiler="$sdk\sdk\10.0.404\Roslyn\bincore\csc.dll"
$vc='C:\Program Files\Microsoft Visual Studio\18\Community\VC\Tools\MSVC\14.52.37025'
$kit='C:\Program Files (x86)\Windows Kits\10'
$inc="$kit\Include\10.0.26100.0"
$lib="$kit\Lib\10.0.26100.0"
$cl="$vc\bin\Hostx64\x64\cl.exe"
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach ($file in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime') {
    "$fx\$file.dll"
}
[xml]$spec=Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($spec.SelectSingleNode('//PackageReference|//Import|//ProjectReference|//Reference|//Target|//UsingTask') -or
    $spec.InnerText -match 'WINRT_BRIDGE|PROJECTION_FIXTURE') {throw 'Unexpected dependency'}
$links=foreach ($item in $spec.SelectNodes('//Compile[@Include]')) {
    if ($item.Include -cnotmatch '^\.\./Rightpad\.Face\.ExposureStudy/(ExposureReader|Bridge|Readings|RateStudy)\.cs$') {
        throw 'Unexpected link'
    }
    [IO.Path]::GetFullPath("$src\$($item.Include)")
}
$baseline=Get-Content -LiteralPath "$root\test-results\20261227-face-framemeta-r4\evidence\inputs.json" -Raw | ConvertFrom-Json
foreach ($path in @($links)+@($native,$dotnet,$compiler,$cl)) {
    $item=@($baseline | Where-Object Path -eq $path)
    if ($item.Count -ne 1 -or (Get-FileHash -LiteralPath $path).Hash -ne $item[0].Hash) {throw "Unexpected baseline $path"}
}
$sources=@($PSCommandPath,$project,$native,$dotnet,$compiler,$cl,"$inc\um\mfapi.h",$development,
    "$PSScriptRoot\ArtifactPaths.ps1","$RightpadSourceRoot\Directory.Build.props","$RightpadSourceRoot\global.json",
    "$RightpadSourceRoot\artifact-root.txt")+$refs+$links+@(Get-ChildItem -LiteralPath $src -File | Select-Object -ExpandProperty FullName)
$hashes=Get-FileHash -LiteralPath ($sources | Sort-Object -Unique)
$created=& $development -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Unexpected task directory'}
$evidence="$folder\evidence"
$feed=New-RightpadDirectory "$evidence\empty-feed"
$scratch=New-RightpadDirectory "$folder\scratch"
$fixture=New-RightpadDirectory "$build\NativeFixture"
$patterns=New-RightpadDirectory "$evidence\patterns"
$hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding UTF8

function Invoke-ExposureCheckTool([string]$Exe,[string[]]$Parameters,[string]$Log) {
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
    Invoke-ExposureCheckTool $cl @('/nologo','/std:c++20','/W3','/WX','/EHsc','/MT','/O1','/LD','/Zc:__cplusplus','/permissive-',
        "/I$vc\include","/I$inc\cppwinrt","/I$inc\ucrt","/I$inc\um","/I$inc\shared","/I$inc\winrt",
        "/Fo$fixture\NativeMaps.obj",$native,'/link',"/OUT:$fixture\NativeMaps.dll",
        "/IMPLIB:$fixture\NativeMaps.lib","/LIBPATH:$vc\lib\x64","/LIBPATH:$lib\um\x64","/LIBPATH:$lib\ucrt\x64",
        'windowsapp.lib','mfuuid.lib') 'native-build.log'
    $common=@($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+','/warnaserror+',
        '/platform:x64','/target:exe',"/out:$fixture\MapTest.exe") + @($refs | ForEach-Object {"/r:$_"})
    Invoke-ExposureCheckTool $dotnet ($common+@("$exp\ExposureReader.cs","$src\FrameProbe.cs","$src\NativeChecks.cs")) 'probe-build.log'
    Invoke-ExposureCheckTool "$fixture\MapTest.exe" @('--fixture') 'probe-check.log'
    Invoke-ExposureCheckTool $dotnet @('build',$project,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false') 'build.log'
    $bin="$build\$name\bin\Release\net10.0-windows"
    $main="$bin\$name.dll"
    $compiled=@(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object Name -cnotmatch '^Rightpad\.Face\.ExposureCheck\.(dll|pdb|deps\.json|runtimeconfig\.json)$')) {
        throw 'Unexpected runtime content'
    }
    Invoke-ExposureCheckTool $dotnet @($main,'--fixture',$patterns) 'checks.log'
    $log=Get-Content -LiteralPath "$evidence\checks.log" -Encoding UTF8
    if ($log.Count -ne 7 -or $log[-1] -cne 'PASS isolated exposure check' -or
        (Get-ChildItem -LiteralPath $patterns -File).Count -ne 6) {throw 'Incomplete verification'}
    foreach ($png in 'AutoEmpty','Manual','Late','Conflict','Unknown','detail') {
        if (!(Get-Item -LiteralPath "$patterns\$png.png").Length) {throw "Missing demo view $png"}
    }
    $demo="$folder\candidate\Exposure-Check-Demo.cmd"
    @('@echo off','set DOTNET_CLI_TELEMETRY_OPTOUT=1','set DOTNET_NOLOGO=1',
        ('"'+$dotnet+'" "'+$main+'" --demo')) | Set-Content -LiteralPath $demo -Encoding ASCII
    $outputs=@($demo)+$compiled.FullName+@(Get-ChildItem -LiteralPath $fixture,$patterns -File | Select-Object -ExpandProperty FullName)
    Get-FileHash -LiteralPath $outputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\outputs.json" -Encoding UTF8
    Write-Output "PASS offline only. $evidence"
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
