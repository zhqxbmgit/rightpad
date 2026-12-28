# Only local, hidden, non-game preflight. No request for elevation.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-gamecheck-r[1-9][0-9]*$')][string]$Task,
    [switch]$EmptyTrace)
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
$name='Rightpad.Face.GameCheck'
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
$probe="$repo\windows\Rightpad.Face.GameProbe"
$files=@($PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\global.json",
    "$repo\artifact-root.txt","$probe\Decode.h","$probe\SessionGuard.h","$probe\WindowsSource.cpp",
    "$project\Access.cpp","$project\FrameAccess.cpp","$project\Watch.h","$project\CheckFrames.cpp",
    $spec,"$project\Controller.cs","$project\Screen.cs","$PSScriptRoot\Start-FaceGameCheck.ps1",
    "$compiler\cl.exe","$compiler\link.exe","$compiler\dumpbin.exe",$dotnet)
[xml]$xml=Get-Content -LiteralPath $spec -Raw
if ($xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//ProjectReference|//PackageReference|//Content') -or
    $xml.Project.PropertyGroup.EnableDefaultCompileItems -cne 'false') {throw 'Unexpected component'}
$links=@('../Rightpad.Face.LoadStudy/Round.cs','../Rightpad.Face.LoadStudy/GameFrames.cs',
    '../Rightpad.Face.Binocular/EyeCrop.cs','../Rightpad.Face.Binocular/Contract.cs',
    '../Rightpad.Face.Binocular/Lamps.cs','../Rightpad.Face.Binocular/Segments.cs','../Rightpad.Face.PersonalFit/Signals.cs')
if (Compare-Object ($links+@('Controller.cs','Screen.cs')) @($xml.SelectNodes('//Compile') | ForEach-Object Include) -CaseSensitive) {throw 'Source list'}
$files+=@($links | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})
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
function Invoke-GameCheckStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=if ($Tool -ceq $dotnet) {$repo} else {$native}
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    if ($Tool.StartsWith($compiler)) {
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
        if ($Step -notlike 'imports*') {Write-Output $log}
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timeout } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or !$child.HasExited -or $child.ExitCode -notin $Expected) { throw "Failed step $Step" }
    } finally { $child.Dispose() }
}
try {
    $flags=@('/nologo','/std:c++20','/EHsc','/W4','/WX','/O2','/MT','/utf-8','/permissive-',
        '/D_WIN32_WINNT=0x0A00','/DUNICODE','/D_UNICODE','/c')
    $flags+='/Gy'
    function Build-CheckNative([string]$Stem,[string]$Suffix,[string[]]$Extra) {
        Invoke-GameCheckStep "compile-$Stem" "$compiler\cl.exe" ($flags+@("/Fo$native\$Stem.obj","$project\$Stem.cpp"))
        Invoke-GameCheckStep "link-$Stem" "$compiler\link.exe" (@('/nologo','/WX','/opt:ref','/opt:icf','/dynamicbase','/nxcompat',
            "/out:$check\$Stem.$Suffix","/implib:$native\$Stem.lib","$native\$Stem.obj",'kernel32.lib','ole32.lib','user32.lib','advapi32.lib')+$Extra)
    }
    if ($EmptyTrace) {
    Build-CheckNative Access exe @('/subsystem:console')
    Invoke-GameCheckStep imports "$compiler\dumpbin.exe" @('/nologo','/imports',"$check\Access.exe")
    $imports=[IO.File]::ReadAllText("$evidence\imports.log")
    if ($imports -match 'EnableTrace|ProcessTrace|GetForegroundWindow|GetCursorInfo|SendInput|ShellExecute') {throw 'Access imports'}
    Assert-GuidedInputs $inputs
    Invoke-GameCheckStep access "$check\Access.exe" @('--empty-check') @(0,5)
    $access=[IO.File]::ReadAllText("$evidence\access.log").Trim()
    if ($access -ceq 'StartTraceW=5 created=0 providers=0 files=0') {
        Write-Output 'BLOCKED ETW access denied. No session created.'
    } elseif ($access -cne 'StartTraceW=0 created=1 providers=0 files=0 bound=1 matched=1 stop=0 release=1') {
        throw 'Unexpected trace status'
    }
    } else {
        Build-CheckNative CheckFrames exe @('/subsystem:console','d3d11.lib')
        Build-CheckNative FrameAccess exe @('/subsystem:console')
        Invoke-GameCheckStep simulation "$compiler\cl.exe" ($flags+@('/DRP_SIMULATE',"/Fo$native\FrameSimulation.obj","$project\FrameAccess.cpp"))
        Invoke-GameCheckStep link-sim "$compiler\link.exe" @('/nologo','/WX','/opt:ref','/opt:icf','/subsystem:console',
            "/out:$check\FrameSimulation.exe","$native\FrameSimulation.obj",'kernel32.lib','ole32.lib','user32.lib','advapi32.lib')
        foreach ($stem in 'FrameAccess','FrameSimulation','CheckFrames') {
            Invoke-GameCheckStep "imports-$stem" "$compiler\dumpbin.exe" @('/nologo','/imports',"$check\$stem.exe")
            $imports=Get-Content -LiteralPath "$evidence\imports-$stem.log" -Raw
            if ($imports -match 'SendInput|ShellExecute|GetAsyncKeyState|SetWindowsHook|SetForegroundWindow|SetCursorPos|SetCursorInfo|ReadProcessMemory|WriteProcessMemory|SetClipCursor|WinHttp|ws2_32') {throw 'Unexpected native imports'}
            if ($stem -ne 'FrameAccess' -and $imports -match 'StartTrace|EnableTrace|ControlTrace|ProcessTrace') {throw 'Unexpected trace capability'}
        }
        Invoke-GameCheckStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$empty",'-p:UseSharedCompilation=false',
            '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json") {
            [IO.File]::Copy("$bin\$leaf","$check\$leaf",$false)
        }
        Assert-GuidedInputs $inputs
        Invoke-GameCheckStep reject $dotnet @("$check\$name.dll",'--invalid') 64
        Invoke-GameCheckStep offline $dotnet @("$check\$name.dll",'--verify')
    }
    $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    Assert-GuidedInputs $checked
    if (!$EmptyTrace) {
        Get-FileHash -LiteralPath "$evidence\check.json","$evidence\inputs.json","$evidence\offline.log" |
            ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
        Write-Output (Get-FileHash -LiteralPath "$evidence\ready.json").Hash
    }
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "Completed local preflight $Task"
