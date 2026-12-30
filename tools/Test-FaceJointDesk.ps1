# Stage 13.11. Execute only detached Verify on drawings and isolated settings.
# Local is compiled and statically inspected only. Never open the local panel here.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$repo=$RightpadSourceRoot
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
   $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Local x64 shell required'}
Assert-RightpadPathSegment $Task
$results="$root\test-results"
$job="$results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $job) -or (Test-Path -LiteralPath $build)){throw 'Fresh job required'}
$name='Rightpad.Face.JointDesk'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$generated="$results\20261229-face-portable-r30"
$fixture="$generated\candidate\Verify"
$copies="$generated\scratch\copies"
$library="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$desk="$results\20261230-face-portable-r21\evidence\inputs.json"
$flow="$root\builds\windows\20261230-face-portable-r21\DeskSources"
Assert-GuidedCore
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$desk,$flow,$feed,$generated,$copies){
    Assert-GuidedPath $path
}
if((Get-FileHash $desk).Hash -cne 'FE8F797E95454934C76DE37E2D83498824533017BFE316A1CB1ED52AAEB1EB02'){throw 'Changed baseline'}
$pins=@{}
foreach($row in @(Get-Content -LiteralPath $desk -Raw -Encoding utf8|ConvertFrom-Json)){
    $pins[$row.Path]=$row.Hash
}
$csc=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs")
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$prior=@(Get-Content -LiteralPath $desk -Raw -Encoding utf8 | ConvertFrom-Json)
Assert-GuidedInputs $prior
$old="$results\20261230-face-output-r8\manifest.json"
if((Get-FileHash $old).Hash -cne '44FE68B1B7C55EDE379E2012CAA4F49891DB3C88AB5401872949E3D86E24DD22'){throw 'Changed 13.10 baseline'}
$links=@(Get-Content -LiteralPath $old -Raw -Encoding utf8 | ConvertFrom-Json | Where-Object { $_.path.StartsWith("$repo\windows\Rightpad.Face.OutputCheck\") })
if(!$links.Count){throw 'Missing simulation'}
foreach($entry in $links){if((Get-FileHash -LiteralPath $entry.path).Hash -cne $entry.sha256){throw 'Changed 13.10 source'}}
$models=@($pins.Keys|Where-Object { $_.StartsWith("$copies\onset\models\tcn\") })
if($models.Count -ne 3){throw 'Unexpected fixture'}
foreach($model in $models){
    if($model.EndsWith('.json') -and (Get-Content -LiteralPath $model -Raw |ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'No personal data'}
}
$receiver='Rightpad.Face.JointReceiver'
$server="$repo\windows\$receiver"
$prepare="$PSScriptRoot\Prepare-FaceJointDesk.ps1"
$extra=@($desk,$old,$prepare,$PSCommandPath,"$PSScriptRoot\Start-FaceJointDesk.ps1",
    "$PSScriptRoot\Invoke-FaceJointPair.ps1","$PSScriptRoot\FaceJointReturns.ps1")+$links.path
$extra+=@(Get-ChildItem -LiteralPath $project,$server -File | ForEach-Object FullName)
$extra+=@(Get-ChildItem -LiteralPath "$repo\windows\Rightpad.Receiver" -Recurse -File |
    Where-Object { $_.Extension -in '.cs','.csproj','.xaml' -and $_.FullName -notmatch '\\(obj|bin)\\' }|ForEach-Object FullName)
$inputs=$prior+@(Get-FileHash -LiteralPath $extra)
Assert-GuidedInputs $inputs
foreach($unit in Get-ChildItem -LiteralPath $flow -File -Filter '*.cs'){
    if(!$pins[$unit.FullName]){throw 'Unpinned desk source'}
}
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $job){throw 'Task root'}
$ev="$job\evidence"
$scratch=New-RightpadDirectory "$job\scratch"
$shared=New-RightpadDirectory "$build\DeskSources"
. $prepare
Write-JointSources $flow $shared $repo
$adapted=@(Get-ChildItem -LiteralPath $shared -File |ForEach-Object FullName)
$inputs+=@(Get-FileHash -LiteralPath $adapted)
$wire+=@("$shared\TinyVideo.cs","$shared\DeskLifetime.cs")
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$ev\inputs.json" -Encoding utf8
$env:TEMP=$env:TMP=$env:DOTNET_CLI_HOME=$scratch
$env:NUGET_PACKAGES="$scratch\packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_TAIL_INSTANCE=''
function Invoke-DeskCheck([string]$Stage,[string]$Tool,[string[]]$Arguments,[int]$Expected=0){
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$repo
    $info.RedirectStandardOutput=$info.RedirectStandardError=$true
    foreach($a in $Arguments){$info.ArgumentList.Add($a)}
    $p=[Diagnostics.Process]::Start($info)
    try {
        $out=$p.StandardOutput.ReadToEndAsync()
        $err=$p.StandardError.ReadToEndAsync()
        $timeout=!$p.WaitForExit(90000)
        if($timeout){$p.Kill($true);$p.WaitForExit()}
        $log=$out.GetAwaiter().GetResult()+$err.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$ev\$Stage.log",$log)
        if($Stage -notlike 'build-*' -or $p.ExitCode -ne $Expected){Write-Output "$Stage $log"}else{Write-Output "$Stage OK"}
        [ordered]@{Step=$Stage;Pid=$p.Id;Code=$p.ExitCode;Exited=$p.HasExited;TimedOut=$timeout;
            EndUtc=$p.ExitTime.ToUniversalTime()} |ConvertTo-Json -Compress| Add-Content -LiteralPath "$ev\processes.jsonl" -Encoding utf8
        if($timeout -or !$p.HasExited -or $p.ExitCode -ne $Expected){throw "Failed $Stage"}
    } finally {$p.Dispose()}
}
try {
    $kit=@()
    foreach($kind in 'Check','Local'){
        $source=if($kind -ceq 'Check'){$fixture}else{$library}
        $target=if($kind -ceq 'Check'){'Verify'}else{'Local'}
        $dest=New-RightpadDirectory "$job\candidate\$target"
        Invoke-DeskCheck "build-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            '-t:Rebuild','-p:UseSharedCompilation=false','-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',
            "-p:RestoreSources=$feed",'-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
            "-p:RightpadArtifactScope=$Task","-p:DeskBuild=$kind","-p:DeskSources=$shared","-p:PortableFolder=$source")
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        foreach($leaf in "$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Portable.dll',
            'Rightpad.Face.Core.dll','Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll'){
            [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
            $kit+=Get-FileHash -LiteralPath "$dest\$leaf"
        }
        if((Get-FileHash "$dest\Rightpad.Face.Portable.dll").Hash -cne $pins["$source\Rightpad.Face.Portable.dll"] -or
           (Get-FileHash "$dest\onnxruntime.dll").Hash -cne '348C3D29D6995EEE37E3451825EADDB7EA7400BE3AFDA6CA2286B12BC775F042'){throw 'Dependency mismatch'}
        [IO.File]::Copy($worker,"$dest\locator.py",$false)
        $kit+=Get-FileHash -LiteralPath "$dest\locator.py"
        if($kind -ceq 'Local'){
            $localKit=$dest
            Invoke-DeskCheck camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$localKit\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
            $kit+=Get-FileHash -LiteralPath "$dest\TinyVideo.exe"
            $symbols=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$dest\TinyVideo.exe"))
            if($symbols -notmatch 'CameraCutoff' -or $symbols -notmatch 'DeskLifetime' -or $symbols -notmatch 'Requested' -or $symbols -notmatch 'RequestFrame'){throw 'Camera lease'}
        }
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        $code=[Text.Encoding]::ASCII.GetString($bytes)
        $strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
        if($code -match 'SendInput|Rightpad.Receiver|ViGEm|keybd_event|mouse_event|VirtualHid' -or
            $code -notmatch 'CaptureStart' -or $code -notmatch 'ReviewCandidate' -or $code -notmatch 'ObserveTiming' -or $code -notmatch 'OpenTcnStream' -or $code -notmatch 'DeskLifetime' -or $code -notmatch 'RefreshRange' -or $code -notmatch 'MovingEyeOutlier' -or $code -notmatch 'SingleRecovery' -or $code -notmatch 'ConfirmationNotice' -or
            $code -notmatch 'ActionSettings' -or $code -match 'OpenVersion|SaveCheckedTcn|LoadClip|PreviewSamples|Neural|TrainingSet' -or
            ($kind -ceq 'Check' -and ($code -notmatch 'Generated' -or $code -match 'CaptureError|TinyVideo|TailDevice|SpecialFolder' -or $strings -match 'rightpad-personal|pnputil')) -or
            ($kind -ceq 'Local' -and ($code -notmatch 'TailDevice' -or $code -cmatch 'ExpireSoon|RecheckCases|UsePreviousWait|Disturb|ContinuousChecks|DrawnFace|TestPanel|Snapshot|StartAndReopen|<Generate>|PngBitmapEncoder|DrawingPath|PathCheck|DirectImages' -or $strings -notmatch 'rightpad-personal'))){throw 'Incorrect build'}
    }
    foreach($kind in 'Check','Local'){
        $target=if($kind -ceq 'Check'){'ReceiverVerify'}else{'ReceiverLocal'}
        $dest=New-RightpadDirectory "$job\candidate\$target"
        Invoke-DeskCheck "build-receiver-$kind" $dotnet @('build',"$server\$receiver.csproj",'-c','Release','-m:1','-nr:false','--disable-build-servers',
            '-t:Rebuild','-p:UseSharedCompilation=false','-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',
            "-p:RestoreSources=$feed",'-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
            "-p:RightpadArtifactScope=$Task","-p:DeskBuild=$kind","-p:DeskSources=$shared",'-p:RightpadFaceSimulation=true')
        $bin="$build\$receiver\bin\Release\net10.0-windows"
        foreach($leaf in "$receiver.exe","$receiver.dll","$receiver.deps.json","$receiver.runtimeconfig.json",'Rightpad.Receiver.dll','Rightpad.Face.Core.dll'){
            [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
            $kit+=Get-FileHash -LiteralPath "$dest\$leaf"
        }
        $code=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$dest\$receiver.dll"))
        if($code -notmatch 'SimulatedDesk' -or $code -notmatch 'JointPeer' -or $code -notmatch 'BindingReview' -or
           $code -match 'SendInput|ViGEm|keybd_event|mouse_event|VirtualHid|ReceiverRuntime|UdpClient|HttpClient' -or
           ($kind -eq 'Check') -eq ($code -match 'get_DefaultPath')){throw 'Unexpected receiver composition'}
    }
    $kit|ConvertTo-Json|Set-Content -LiteralPath "$ev\kits.json" -Encoding utf8
    foreach($file in $models){
        $target=Join-Path "$scratch\copies" ([IO.Path]::GetRelativePath($copies,$file))
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($file,$target,$false)
        if((Get-FileHash $target).Hash -cne $pins[$file]){throw 'Invalid copy'}
    }
    $data=@(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File |Get-FileHash)
    $app="$job\candidate\Verify\$name.exe"
    Assert-GuidedInputs $kit
    Invoke-DeskCheck 'refuse' $app @('--panel') 64
    . "$PSScriptRoot\Invoke-FaceJointPair.ps1"
    . "$PSScriptRoot\FaceJointReturns.ps1"
    Invoke-FaceJointPair $job $kit -WrongPeer
    Invoke-FaceJointPair $job $kit
    Test-JointReturns
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $data
    Assert-GuidedInputs $inputs
    Set-Content -LiteralPath "$ev\passed" -Value 'JOINT-DESK-13.11' -Encoding utf8
} finally {
    Get-ChildItem -LiteralPath $ev -File |Get-FileHash|ConvertTo-Json|Set-Content -LiteralPath "$job\proof.json" -Encoding utf8
}
$receipt=(Get-FileHash -LiteralPath "$job\proof.json").Hash
& "$PSScriptRoot\Start-FaceJointDesk.ps1" -Task $Task -Receipt $receipt
Write-Output "Receipt $receipt"
