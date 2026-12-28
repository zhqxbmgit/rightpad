# Synthetic checks only. No device discovery. Camera executable is compile-only
# and is never present next to the fixture.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261227-face-autofit-r[1-9][0-9]*$')][string]$Task,
      [ValidateSet('Logic','Learn','Rounds','Timed','Check','Prepare')][string]$Suite='Check')
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.AutoFit\Guard.ps1"
$root=Get-RightpadArtifactRoot
Assert-RightpadPathSegment $Task
$repo=$RightpadSourceRoot
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7) {throw 'Local PowerShell 7 required'}
$folder="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'New task required'}
Assert-AutoFitProtection
$name='Rightpad.Face.AutoFit'
$project="$repo\windows\$name"
$tools="$PSScriptRoot\$name"
$spec="$project\$name.csproj"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$compiler=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$launcher="$PSScriptRoot\Start-FaceAutoFit.ps1"
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$metadata="$env:SystemRoot\System32\WinMetadata"
$basicRefs=foreach ($lib in 'mscorlib','System','System.Core','System.Runtime') { "$fx\$lib.dll" }
$winrtRefs=@("$fx\System.Runtime.InteropServices.WindowsRuntime.dll","$fx\System.Threading.Tasks.dll")
$winrtRefs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') { "$metadata\Windows.$lib.winmd" }
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$adapter="$camera\TinyVideo.cs"
$candidate="$build\Capture\TinyVideo.exe"
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$wireSources=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs")
$wireTest="$camera\JointWireCheck.cs"
$wire="$build\Generated\WireTest.exe"
[xml]$csproj=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$packages=@($csproj.SelectNodes('//PackageReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or $packages[0].Version -cne '[1.32.0]') {throw 'Unexpected CPU dependency'}
if ($csproj.SelectSingleNode('//ProjectReference|//Import|//Target|//Reference|//UsingTask|//Content')) {throw 'Unexpected dependency'}
$lab="$root\test-results\20261227-face-binocular-env-r1"
$shared="$PSScriptRoot\Rightpad.Face.Demonstration"
$engine="$PSScriptRoot\Rightpad.Face.PersonalFit\fit.py"
$autoEngine="$PSScriptRoot\Rightpad.Face.Compare\fit.py"
$src=@($engine,$autoEngine,"$PSScriptRoot\Rightpad.Face.Compare\Guard.ps1","$PSScriptRoot\Rightpad.Face.Library\Guard.ps1","$PSScriptRoot\Rightpad.Face.PersonalFit\Guard.ps1","$lab\evidence\ready.json","$shared\Guard.ps1","$shared\locator.py",$PSCommandPath,$dotnet,$compiler,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$repo\global.json","$repo\Directory.Build.props","$repo\artifact-root.txt")
$src+=@(Get-ChildItem -LiteralPath $tools,$project -File -Force | ForEach-Object FullName)
if ($Suite -eq 'Prepare') {
    $src+=@($launcher,$adapter,$wireTest)+$wireSources+$basicRefs+$winrtRefs
}
foreach ($link in $csproj.SelectNodes('//Compile')) {
    if ($link.Include -cnotmatch '^\.\./Rightpad\.Face\.(Camera|Manager|Natural|ExposureStudy|Binocular|Demonstration|PersonalFit|Library|Compare)/[A-Za-z]+\.cs$') {throw 'Invalid link'}
    $src+=[IO.Path]::GetFullPath("$project\$($link.Include)")
}
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Wrong task path'}
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$feed="$lab\feed"
$envs=@{
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$lab\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'CUDA_VISIBLE_DEVICES'='-1'
    'RIGHTPAD_AUTOFIT_ONCE'=''; 'RIGHTPAD_AUTOFIT_SCOPE'=''
    'RIGHTPAD_TAIL_INSTANCE'=''; 'RIGHTPAD_FIT_ONCE'=''; 'RIGHTPAD_FIT_LIGHTS'=''
}
function Invoke-FitProcess([string]$Step,[string]$Exe,[string[]]$Arguments) {
    Write-Output "Starting $Step"
    $wireOnly=$Step -ceq 'wire' -and $Exe -ceq $wire -and !$Arguments.Count -and $Suite -eq 'Prepare'
    if ((Test-Path -LiteralPath "$check\TinyVideo.exe") -or ($Exe -cne $dotnet -and !$wireOnly) -or
        ($Arguments -contains '--once') -or ($Arguments -contains $candidate)) {throw 'Offline checks only'}
    $info=[Diagnostics.ProcessStartInfo]::new($Exe)
    $info.UseShellExecute=$false
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.CreateNoWindow=$true
    $info.WorkingDirectory=$repo
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    foreach ($key in $envs.Keys) { $info.Environment[$key]=$envs[$key] }
    foreach ($arg in $Arguments) { $info.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit(375000)
        if ($timeout) { $child.Kill($true); $child.WaitForExit() }
        $log=$output.GetAwaiter().GetResult()+$errors.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$evidence\$Step.log",$log)
        Write-Output $log
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timeout } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or !$child.HasExited -or $child.ExitCode -ne 0) { throw "Failed step $Step" }
    } finally { $child.Dispose() }
}
$inputs=@(Get-FileHash -LiteralPath ($src | Sort-Object -Unique))
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
try {
    Invoke-FitProcess build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
        '-p:RestoreDisableParallel=true','-p:BuildInParallel=false')
    $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
    $managed=@("$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
    foreach ($file in $managed) { [IO.File]::Copy("$bin\$file","$check\$file",$false) }
    [IO.File]::Copy($engine,"$check\engine.py",$false)
    [IO.File]::Copy($autoEngine,"$check\fit.py",$false)
    [IO.File]::Copy("$shared\locator.py","$check\locator.py",$false)
    $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    Assert-GuidedInputs $inputs
    if ($Suite -in 'Logic','Check','Prepare') { Invoke-FitProcess checks $dotnet @("$check\$name.dll",'--check') }
    if ($Suite -in 'Learn','Check','Prepare') { Invoke-FitProcess learn $dotnet @("$check\$name.dll",'--learn') }
    if ($Suite -in 'Rounds','Check','Prepare') {
        Invoke-FitProcess rounds $dotnet @("$check\$name.dll",'--rounds')
        Invoke-FitProcess reopen $dotnet @("$check\$name.dll",'--reopen')
    }
    if ($Suite -in 'Timed','Check','Prepare') {
        $option=if ($Suite -eq 'Prepare') {'--minute'} else {'--rehearse'}
        Invoke-FitProcess seed $dotnet @("$check\$name.dll",'--seed')
        Invoke-FitProcess timed $dotnet @("$check\$name.dll",$option)
        Invoke-FitProcess reload-lamps $dotnet @("$check\$name.dll",'--reload-lamps')
    }
    Assert-GuidedInputs $checked
    if ($Suite -eq 'Prepare') {
        $null=New-RightpadDirectory "$build\Generated"
        $null=New-RightpadDirectory "$build\Capture"
        $common=@($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe')+@($basicRefs | ForEach-Object {"/r:$_"})
        # The fixture has no device source or WinRT reference.
        Invoke-FitProcess wire-build $dotnet ($common+@('/define:JOINT_WATCH','/main:JointWireCheck',"/out:$wire")+
            $wireSources+@($wireTest))
        Invoke-FitProcess wire $wire @()
        Invoke-FitProcess camera-build $dotnet ($common+@('/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$candidate")+@($winrtRefs | ForEach-Object {"/r:$_"})+$wireSources+@($adapter))
        Assert-GuidedInputs $inputs
        $outputs=@($managed | ForEach-Object {"$bin\$_"})+@($candidate,$wire)
        $built=@(Get-FileHash -LiteralPath $outputs)
        $built | ConvertTo-Json | Set-Content -LiteralPath "$evidence\built.json" -Encoding utf8
        $once=New-RightpadDirectory "$folder\candidate\once"
        foreach ($file in $checked) {
            [IO.File]::Copy($file.Path,(Join-Path $once (Split-Path $file.Path -Leaf)),$false)
        }
        [IO.File]::Copy($candidate,"$once\TinyVideo.exe",$false)
        $logs=@('inputs.json','check.json','checks.log','learn.log','timed.log','wire.log','wire-build.log',
            'seed.log','rounds.log','reopen.log','reload-lamps.log','camera-build.log','built.json','build.log','runtime.sha256')
        $components=@(Get-ChildItem -LiteralPath $once -Force | ForEach-Object FullName)
        $components+=@($logs | ForEach-Object {"$evidence\$_"})
        $ready=@(Get-FileHash -LiteralPath $components)
        $ready | ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
        Invoke-FitProcess proof $dotnet @("$once\$name.dll",'--proof')
        $saved=@(Get-Content -LiteralPath "$evidence\proof.log" -Encoding utf8)
        $receipt='PASS fit offline '+(Get-FileHash -LiteralPath "$evidence\ready.json").Hash
        if ($saved.Count -ne 1 -or $saved[0] -cne $receipt) {throw 'Unexpected offline receipt'}
        Assert-GuidedInputs $ready
        Assert-GuidedInputs $built
        & $launcher -Task $Task -VerifyOnly
    }
} finally {
    Assert-GuidedInputs $inputs
    Assert-AutoFitProtection
}
Write-Output "PASS $Suite $Task"
