# Offline only. The Windows source is compiled separately and never linked.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-gameprobe-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
Assert-RightpadPathSegment $Task
$repo=$RightpadSourceRoot
$root=Get-RightpadArtifactRoot
if ($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) { throw 'Local x64 shell required' }
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) { throw 'New task required' }
$name='Rightpad.Face.GameProbe'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$vc='C:\Program Files\Microsoft Visual Studio\18\Community\VC\Tools\MSVC\14.52.37025'
$compiler="$vc\bin\Hostx64\x64"
$sdk='C:\Program Files (x86)\Windows Kits\10'
$headers="$sdk\Include\10.0.26100.0"
$libs="$sdk\Lib\10.0.26100.0"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$compiler,$headers,$libs) {
    Assert-GuidedPath $path
}
if ((Get-FileHash -LiteralPath $dotnet).Hash -cne '0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240') {
    throw 'Unexpected SDK'
}
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$links=@('Fixtures.cs','Probe.cs','Pair.cs','ProcessChecks.cs','../Rightpad.Face.LoadStudy/Study.cs',
    '../Rightpad.Face.LoadStudy/Round.cs','../Rightpad.Face.LoadStudy/GameFrames.cs',
    '../Rightpad.Face.Binocular/EyeCrop.cs','../Rightpad.Face.Binocular/Contract.cs',
    '../Rightpad.Face.Binocular/Lamps.cs','../Rightpad.Face.Binocular/Segments.cs','../Rightpad.Face.PersonalFit/Signals.cs')
$actual=@($xml.SelectNodes('//Compile') | ForEach-Object Include)
if ($xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//ProjectReference|//PackageReference|//Content') -or
    $xml.Project.PropertyGroup.EnableDefaultCompileItems -cne 'false' -or
    (Compare-Object $links $actual -CaseSensitive)) { throw 'Unexpected build input' }
$files=@($PSCommandPath,$spec,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\global.json",
    "$repo\artifact-root.txt","$project\Decode.h","$project\SessionGuard.h","$project\WindowsSource.cpp","$project\Fixture.cpp",
    "$compiler\cl.exe","$compiler\link.exe","$compiler\dumpbin.exe",$dotnet)
$files+=@($links | ForEach-Object { [IO.Path]::GetFullPath("$project\$_") })
$inputs=@(Get-FileHash -LiteralPath $files)
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$empty=New-RightpadDirectory "$scratch\empty"
$native=New-RightpadDirectory "$build\Native"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
    'INCLUDE'="$vc\include;$headers\ucrt;$headers\shared;$headers\um;$headers\winrt"
    'LIB'="$vc\lib\x64;$libs\ucrt\x64;$libs\um\x64"; 'CL'=''; '_CL_'=''; 'LINK'=''; '_LINK_'=''
}
function Invoke-ProbeStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int]$Expected=0) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=if ($Tool -ceq $dotnet) {$repo} else {$native}
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    if ($Tool -cne $dotnet) {
        $info.StandardOutputEncoding=[Text.Encoding]::GetEncoding(936)
        $info.StandardErrorEncoding=$info.StandardOutputEncoding
    }
    foreach ($key in $envs.Keys) { $info.Environment[$key]=$envs[$key] }
    foreach ($arg in $Arguments) { $info.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit(60000)
        if ($timeout) { $child.Kill($true); $child.WaitForExit() }
        $log=$output.GetAwaiter().GetResult()+$errors.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$evidence\$Step.log",$log)
        if ($Step -notin 'imports','exports') {Write-Output $log}
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timeout } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or !$child.HasExited -or $child.ExitCode -ne $Expected) { throw "Failed step $Step" }
    } finally { $child.Dispose() }
}
try {
    $flags=@('/nologo','/std:c++20','/EHsc','/W4','/WX','/O2','/MT','/utf-8','/permissive-',
        '/D_WIN32_WINNT=0x0A00','/DUNICODE','/D_UNICODE','/c')
    foreach ($stem in 'WindowsSource','Fixture') {
        Invoke-ProbeStep $stem "$compiler\cl.exe" ($flags+@("/Fo$native\$stem.obj","$project\$stem.cpp"))
    }
    $library="$native\ProbeFixture.dll"
    Invoke-ProbeStep link "$compiler\link.exe" @('/nologo','/DLL','/WX',"/out:$library",
        "/implib:$native\ProbeFixture.lib","$native\Fixture.obj",'kernel32.lib')
    foreach ($kind in 'imports','exports') {
        Invoke-ProbeStep $kind "$compiler\dumpbin.exe" @('/nologo',"/$kind",$library)
    }
    $imports=[IO.File]::ReadAllText("$evidence\imports.log")
    $exports=[IO.File]::ReadAllText("$evidence\exports.log")
    $modules=@([regex]::Matches($imports,'(?im)^\s+([\w.-]+\.dll)\s*$') | ForEach-Object {$_.Groups[1].Value})
    if ($modules.Count -ne 1 -or $modules[0] -ine 'kernel32.dll' -or
        $imports -match 'TraceW|TraceEx|ProcessTrace|GetCursor|GetForeground|SendInput' -or
        $exports -cnotmatch '\bReplay\b' -or $exports -cnotmatch '\bRectangleCue\b' -or
        $exports -cnotmatch '\bCheckGuard\b' -or $exports -cnotmatch '\bStepGuard\b' -or
        $exports -notmatch '\b4 number of functions') {throw 'Unexpected native binding'}
    Invoke-ProbeStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$empty",'-p:UseSharedCompilation=false',
        '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
    $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
    foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json") {
        [IO.File]::Copy("$bin\$leaf","$check\$leaf",$false)
    }
    [IO.File]::Copy($library,"$check\ProbeFixture.dll",$false)
    $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    if ($checked.Count -ne 4) {throw 'Unexpected kit'}
    $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    Assert-GuidedInputs $inputs
    $dll="$check\$name.dll"
    Invoke-ProbeStep reject $dotnet @($dll,'--invalid') 64
    Invoke-ProbeStep checks $dotnet @($dll,'--fixtures-only')
    $result=Get-Content -LiteralPath "$evidence\game-only.json" -Raw | ConvertFrom-Json
    if ($result.LiveSource -ne $false -or $null -ne $result.ActualGame -or
        $result.Synthetic.Intervals -ne 999 -or $result.Synthetic.Fps -ne 100 -or $result.Checks -lt 450 -or
        $result.Paired.ok.Starts -ne 2 -or $result.Paired.spikes.SlowFrames -ne 30 -or
        $result.Paired.ok.OffSeconds -ne 60 -or $result.Paired.ok.OnSeconds -ne 60 -or
        $result.Paired.longWait.EntryUs -ne 179999999 -or $result.Paired.longWait.OnSeconds -ne 60 -or
        $result.Paired.expired.Starts -ne 0 -or $result.Cases.'Paired-expired' -cne 'Deadline' -or
        $result.Cases.'Paired-menuAt50' -cne 'Menu' -or
        $result.Paired.rescued.Starts -ne 1 -or $result.Paired.unverified.Result.Advice -cne 'Incomplete' -or
        $result.Guards.silence.StillAliveAtStop -ne $true -or $result.Guards.exit.Code -ne 23) {
        throw 'Unexpected synthetic result'
    }
    Assert-GuidedInputs $checked
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "PASS $Task"
