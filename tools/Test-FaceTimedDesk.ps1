# Stage 13.8. Execute only detached Verify on drawings and isolated settings.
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
$name='Rightpad.Face.TimedDesk'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$generated="$results\20261229-face-portable-r30"
$fixture="$generated\candidate\Verify"
$copies="$generated\scratch\copies"
$library="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$desk="$results\20261230-face-portable-r20\evidence\inputs.json"
$flow="$root\builds\windows\20261230-face-portable-r20\DeskSources"
Assert-GuidedCore
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$desk,$flow,$feed,$generated,$copies){
    Assert-GuidedPath $path
}
if((Get-FileHash $desk).Hash -cne '5648E9363126071B5E2516D6320C22C4D152354B185E68911D191B116836D4BE'){throw 'Changed baseline'}
$pins=@{}
foreach($row in @(Get-Content -LiteralPath $desk -Raw -Encoding utf8|ConvertFrom-Json)){
    $pins[$row.Path]=$row.Hash
}
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
if($xml.SelectSingleNode('//Import|//UsingTask|//Content|//Target') -or
    $xml.SelectSingleNode('//EnableDefaultItems').InnerText -cne 'false' -or
    $xml.SelectSingleNode('//EnableDefaultCompileItems').InnerText -cne 'false' -or
    $xml.SelectNodes('//ProjectReference|//Reference|//PackageReference').Count -ne 3 -or
    $xml.SelectSingleNode('//ProjectReference').Include -cne '../Rightpad.Face.Core/Rightpad.Face.Core.csproj' -or
    $xml.SelectSingleNode('//Reference').Include -cne 'Rightpad.Face.Portable' -or
    $xml.SelectSingleNode('//PackageReference').Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $xml.SelectSingleNode('//PackageReference').Version -cne '[1.32.0]'){throw 'Unexpected dependency'}
$sources=@($xml.SelectNodes('//Compile|//Page') | ForEach-Object {
    if($_.Include -cin '$(DeskSources)/Program.cs','$(DeskSources)/DeskLifetime.cs','$(DeskSources)/SingleRecovery.cs','$(DeskSources)/Continuity.cs','$(DeskSources)/ContinuousChecks.cs','$(DeskSources)/Recognition.cs','$(DeskSources)/BlinkGuard.cs','$(DeskSources)/Panel.Desk.cs','$(DeskSources)/Capture.cs','$(DeskSources)/Illustrated.cs','$(DeskSources)/Checks.cs','$(DeskSources)/Session.cs','$(DeskSources)/Tracking.cs','$(DeskSources)/Panel.cs','$(DeskSources)/OnsetModel.cs','$(DeskSources)/TemporalActions.cs'){return}
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.(?:cs|xaml)|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.(?:cs|xaml))$'){throw 'Source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$sources+=@(Get-ChildItem -LiteralPath "$repo\windows\Rightpad.Face.Core" -File|Where-Object Extension -in '.cs','.csproj'|ForEach-Object FullName)
$csc=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs")
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$prepare="$PSScriptRoot\Prepare-FaceTimedDesk.ps1"
$units=@('TemporalActions.cs','Panel.cs','OnsetModel.cs','Session.cs','Tracking.cs','BlinkGuard.cs',
    'SingleRecovery.cs','Continuity.cs','Illustrated.cs')
$originals=@{
    'Program.cs'="$repo\windows\Rightpad.Face.SingleDesk\Program.cs"
    'DeskLifetime.cs'="$repo\windows\Rightpad.Face.ContinuousDesk\DeskLifetime.cs"
    'Recognition.cs'="$flow\Recognition.cs"
    'Panel.Desk.cs'="$flow\Panel.Desk.cs"
    'ContinuousChecks.cs'="$flow\ContinuousChecks.cs"
    'Checks.cs'="$flow\Checks.cs"
    'Capture.cs'="$flow\Capture.cs"
    'TinyVideo.cs'="$flow\TinyVideo.cs"
}
$sources+=@($originals.Values | Where-Object {$_ -notin $wire})
$sources+=@($units|ForEach-Object {"$flow\$_"})
if(![IO.File]::ReadAllText($worker).Contains('running_mode=v.RunningMode.VIDEO, num_faces=1,')){throw 'Single locator required'}
if(Select-String -LiteralPath $sources -Pattern 'SendInput|mouse_event|keybd_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|\.OpenCurrent\(|\.LoadClip\(|\.AddModel\(|\.SaveCheckedTcn\(|\.SaveReview\(|\.PreviewChange\('){throw 'Unexpected integration'}
$models=@()
foreach($type in 'onset'){
    $id='e4d1807bde0948cda76270981de1002b'
    $dir="$copies\$type\models\tcn"
    foreach($parent in "$copies\$type","$copies\$type\models",$dir,"$dir\$id"){Assert-GuidedPath $parent}
    $models+=@("$dir\current.json","$dir\$id\model.json","$dir\$id\weights.rpm")
}
$packages=@($pins.Keys|Where-Object { $_.StartsWith("$feed\") -and $_.EndsWith('.nupkg') })
if($packages.Count -ne 4){throw 'Incomplete feed'}
$fixed=@($dotnet,"$fixture\Rightpad.Face.Portable.dll","$library\Rightpad.Face.Portable.dll")+$models+$packages+@($worker,$csc)+$wire+$refs
foreach($file in ($fixed+$sources)){
    if($file.StartsWith("$project\")){continue}
    Assert-GuidedPath $file
    if((Get-FileHash -LiteralPath $file).Hash -cne $pins[$file]){throw "Baseline mismatch $file"}
}
foreach($model in $models){
    if($model.EndsWith('.json') -and (Get-Content -LiteralPath $model -Raw |ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'No personal data'}
}
$inputs=@(Get-FileHash -LiteralPath ($fixed+$sources+@($desk,$prepare,$PSCommandPath,$spec,"$PSScriptRoot\Start-FaceTimedDesk.ps1",
    "$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props","$repo\Directory.Build.targets",
    "$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\Invoke-Development.ps1")))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $job){throw 'Task root'}
$ev="$job\evidence"
$scratch=New-RightpadDirectory "$job\scratch"
$shared=New-RightpadDirectory "$build\DeskSources"
foreach($leaf in $units){
    [IO.File]::Copy("$flow\$leaf","$shared\$leaf",$false)
    if((Get-FileHash "$shared\$leaf").Hash -cne $pins["$flow\$leaf"]){throw 'Recovery adapter changed'}
}
. $prepare
Write-TimedDeskSources $shared $originals $pins
$adapted=@(Get-ChildItem -LiteralPath $shared -File | ForEach-Object FullName)
if($adapted.Count -ne ($units.Count+$originals.Count) -or
   (Select-String -LiteralPath $adapted -Pattern 'SendInput|mouse_event|keybd_event|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.AddModel\(')){throw 'Unexpected adapter'}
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
    $one=[Threading.Mutex]::new($false,"Local\Rightpad.Face.SingleDesk.Check.$Task")
    try{
        if(!$one.WaitOne(0)){throw 'Check in use'}
        try{Invoke-DeskCheck 'busy' $app @('--busy') 65}finally{$one.ReleaseMutex()}
    } finally {$one.Dispose()}
    $counts=@{first=1;reopen=0;discard=2;verify=1;cycles=3;fault=2}
    foreach($stage in 'first','reopen','discard','verify','cycles','fault'){
        Invoke-DeskCheck $stage $app @("--$stage")
        $log=Get-Content -LiteralPath "$ev\$stage.log" -Raw -Encoding UTF8
        if($log -cnotmatch '(?m)^PASS '){throw "No check passed in $stage"}
        if($stage -ne 'verify' -and $log -cmatch '(?m)^(RESULT |FLOW |SHARE)'){throw 'Unrequested share'}
        $pending=''
        $exits=0
        foreach($line in ($log -split '\r?\n')){
            if($line -cmatch '^MODEL pid=([0-9]+) cpu=1 locator=1$'){
                if($pending){throw 'Overlapping locator'}
                $pending=$Matches[1]
            }elseif($line.StartsWith('MODEL_EXIT ')){
                if(!$pending -or $line -cne "MODEL_EXIT pid=$pending ack=True forced=False code=0"){throw 'Unclean exit'}
                $pending=''
                $exits++
            }
        }
        if($pending -or ($exits -ne $counts[$stage] -and !($stage -eq 'fault' -and $exits -eq 3))){throw "Missing clean exit $stage"}
    }
    if(@(Get-ChildItem -LiteralPath $ev -Filter '*.png').Count -ne 22 -or
        !(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS TIMED') -or
        !(Select-String -LiteralPath "$ev\discard.log" -Pattern '^PASS RECHECK complete') -or
        !(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS RECHECK background') -or
        !(Select-String -LiteralPath "$ev\discard.log" -Pattern '^PASS CONTINUOUS complete') -or
        !(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS single CPU') -or
        !(Select-String -LiteralPath "$ev\discard.log" -Pattern '^PASS direct unmodified drawing crops') -or
        !(Select-String -LiteralPath "$ev\discard.log" -Pattern '^PASS SINGLE limits') -or
        !(Select-String -LiteralPath "$ev\fault.log" -Pattern '^PASS desktop loss') -or
        !(Select-String -LiteralPath "$ev\cycles.log" -Pattern '^PASS repeat three') -or
        @(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File).Count -ne 3){throw 'Incomplete verification'}
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $data
    Assert-GuidedInputs $inputs
    Assert-GuidedCore
    Set-Content -LiteralPath "$ev\passed" -Value 'TIMED-DESK-13.8' -Encoding utf8
    Write-Output 'PASS both builds, constructed apphost only, desktop settings, repeated streams, review, coverage, lifetime and handback'
} finally {
    Get-ChildItem -LiteralPath $ev -File | Get-FileHash | ConvertTo-Json | Set-Content "$job\proof.json" -Encoding utf8
}
$receipt=(Get-FileHash -LiteralPath "$job\proof.json").Hash
& "$PSScriptRoot\Start-FaceTimedDesk.ps1" -Task $Task -Receipt $receipt
Write-Output "Receipt $receipt"
