# Synthetic checks only. No device discovery. Camera executable is compile-only
# and is never present next to the fixture.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261227-face-choices-r[1-9][0-9]*$')][string]$Task,
      [ValidateSet('Pairing','Locator','Check','Prepare')][string]$Suite='Check')
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
Assert-RightpadPathSegment $Task
$repo=$RightpadSourceRoot
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7) {throw 'Local PowerShell 7 required'}
$folder="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'New task required'}
Assert-GuidedNightBaseline
Assert-GuidedPrevious
Assert-GuidedCore
$name='Rightpad.Face.Demonstration'
$project="$repo\windows\$name"
$tools="$PSScriptRoot\$name"
$spec="$project\$name.csproj"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$compiler=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$launcher="$PSScriptRoot\Start-FaceDemonstration.ps1"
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
if ($csproj.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//UsingTask|//Content')) {throw 'Unexpected dependency'}
$src=@($PSCommandPath,$dotnet,$compiler,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$repo\global.json","$repo\Directory.Build.props","$repo\artifact-root.txt")
$src+=@(Get-ChildItem -LiteralPath $tools,$project -File -Force | ForEach-Object FullName)
if ($Suite -eq 'Prepare') {
    $src+=@($launcher,$adapter,$wireTest)+$wireSources+$basicRefs+$winrtRefs
}
foreach ($link in $csproj.SelectNodes('//Compile')) {
    if ($link.Include -cnotmatch '^\.\./Rightpad\.Face\.(Camera|Manager|Natural|ExposureStudy|Binocular)/[A-Za-z]+\.cs$') {throw 'Invalid link'}
    $src+=[IO.Path]::GetFullPath("$project\$($link.Include)")
}
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Wrong task path'}
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$feed=New-RightpadDirectory "$scratch\empty-feed"
$envs=@{
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'CUDA_VISIBLE_DEVICES'='-1'
    'RIGHTPAD_TAIL_INSTANCE'=''; 'RIGHTPAD_GUIDED_ONCE'=''
}
function Invoke-GuidedProcess([string]$Step,[string]$Exe,[string[]]$Arguments) {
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
        $timeout=!$child.WaitForExit(130000)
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
    Invoke-GuidedProcess build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
        '-p:RestoreDisableParallel=true','-p:BuildInParallel=false')
    $bin="$build\$name\bin\Release\net10.0-windows"
    $managed=@("$name.dll","$name.deps.json","$name.runtimeconfig.json")
    foreach ($file in $managed) { [IO.File]::Copy("$bin\$file","$check\$file",$false) }
    [IO.File]::Copy("$tools\locator.py","$check\locator.py",$false)
    $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    Assert-GuidedInputs $inputs
    if ($Suite -ne 'Locator') { Invoke-GuidedProcess checks $dotnet @("$check\$name.dll",'--check') }
    if ($Suite -ne 'Pairing') {
        $option=if ($Suite -eq 'Locator') {'--locate'} else {'--rehearse'}
        Invoke-GuidedProcess locator $dotnet @("$check\$name.dll",$option)
    }
    Assert-GuidedInputs $checked
    if ($Suite -eq 'Prepare') {
        $null=New-RightpadDirectory "$build\Generated"
        $null=New-RightpadDirectory "$build\Capture"
        $common=@($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe')+@($basicRefs | ForEach-Object {"/r:$_"})
        # The fixture has no device source or WinRT reference.
        Invoke-GuidedProcess wire-build $dotnet ($common+@('/define:JOINT_WATCH','/main:JointWireCheck',"/out:$wire")+
            $wireSources+@($wireTest))
        Invoke-GuidedProcess wire $wire @()
        Invoke-GuidedProcess camera-build $dotnet ($common+@('/define:JOINT_WATCH,WINRT_BRIDGE',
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
        $logs=@('inputs.json','check.json','checks.log','locator.log','wire.log','wire-build.log',
            'camera-build.log','built.json','build.log')
        $components=@(Get-ChildItem -LiteralPath $once -Force | ForEach-Object FullName)
        $components+=@($logs | ForEach-Object {"$evidence\$_"})
        $ready=@(Get-FileHash -LiteralPath $components)
        $ready | ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
        Invoke-GuidedProcess proof $dotnet @("$once\$name.dll",'--proof')
        $saved=@(Get-Content -LiteralPath "$evidence\proof.log" -Encoding utf8)
        $receipt='PASS guided offline '+(Get-FileHash -LiteralPath "$evidence\ready.json").Hash
        if ($saved.Count -ne 1 -or $saved[0] -cne $receipt) {throw 'Unexpected offline receipt'}
        Assert-GuidedInputs $ready
        Assert-GuidedInputs $built
        & $launcher -Task $Task -VerifyOnly
    }
} finally {
    Assert-GuidedInputs $inputs
    Assert-GuidedNightBaseline
    Assert-GuidedPrevious
    Assert-GuidedCore
}
Write-Output "PASS $Suite $Task"
