# Stage 10.11: build and verify using generated data only. Never launch Live here.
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
$name='Rightpad.Face.SingleTrial'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$generated="$results\20261229-face-portable-r30"
$fixture="$generated\candidate\Verify"
$copies="$generated\scratch\copies"
$library="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$desk="$results\20261229-face-portable-r71\evidence\inputs.json"
$single="$results\20261230-face-continuity-r22\evidence\inputs.json"
$flow="$root\builds\windows\20261230-face-continuity-r22\ContinuitySources"
Assert-GuidedCore
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$desk,$single,$flow,$feed,$generated,$copies){
    Assert-GuidedPath $path
}
if((Get-FileHash $desk).Hash -cne '12490DA075B5124A939F62177E15FBBE7C1367DBBF4CD721D5F21AC204C02946' -or
   (Get-FileHash $single).Hash -cne 'BDFC04B33FBBC9373F5DBF85C770CC1CA2DF4DD0122866F310E56EAAD4C92E66'){throw 'Changed baseline'}
$pins=@{}
foreach($manifest in $desk,$single){
    foreach($row in @(Get-Content -LiteralPath $manifest -Raw -Encoding utf8|ConvertFrom-Json)){
        $pins[$row.Path]=$row.Hash
    }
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
    if($_.Include -cin '$(DeskSources)/Session.cs','$(DeskSources)/Tracking.cs','$(DeskSources)/Panel.cs','$(DeskSources)/OnsetModel.cs','$(DeskSources)/TemporalActions.cs'){return}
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
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$simulation="$repo\windows\Rightpad.Face.Desk\Simulation.cs"
$panel="$repo\windows\Rightpad.Face.EyeActions\Panel.cs"
$actions="$repo\windows\Rightpad.Face.TcnActions\TemporalActions.cs"
$sources+=@($simulation,$panel,$actions,"$flow\Session.cs","$flow\Tracking.cs")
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
$inputs=@(Get-FileHash -LiteralPath ($fixed+$sources+@($desk,$single,$PSCommandPath,$spec,"$PSScriptRoot\Start-FaceSingleTrial.ps1",
    "$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props","$repo\Directory.Build.targets",
    "$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\Invoke-Development.ps1")))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $job){throw 'Task root'}
$ev="$job\evidence"
$scratch=New-RightpadDirectory "$job\scratch"
# Bind the previously verified single-tracker session, crop and recovery.
$shared=New-RightpadDirectory "$build\DeskSources"
foreach($leaf in 'Session.cs','Tracking.cs'){
    [IO.File]::Copy("$flow\$leaf","$shared\$leaf",$false)
    if((Get-FileHash "$shared\$leaf").Hash -cne $pins["$flow\$leaf"]){throw 'Recovery adapter changed'}
}
# Keep the exact onset-only loader, CPU inference call and reset. Tracking
# owns the version and submission gates, so omit the old Submit adapter.
$src=[IO.File]::ReadAllText($simulation)
$cut=$src.IndexOf('    // One CPU stream.')
$reset=$src.IndexOf('    internal void Reset()')
$end=$src.IndexOf('// No capture source.')
if($cut -lt 1 -or $reset -lt $cut -or $end -lt $reset -or !$src.Contains('(Tcn.Phase)stream.Observe(pair, key.ArrivalUs).Phase')){throw 'Unexpected model source'}
$method='    internal Tcn.Phase Predict(ReadOnlySpan<float> pair,long at) => (Tcn.Phase)stream.Observe(pair,at).Phase;'
$modelUnit=$src.Substring(0,$cut).Replace('    private VersionTag epoch;','')+$method+[char]10+$src.Substring($reset,$end-$reset)
[IO.File]::WriteAllText("$shared\OnsetModel.cs",$modelUnit)
$ui=[IO.File]::ReadAllText($panel)
if([regex]::Matches($ui,'session\.Confirm\(request\);').Count -ne 1){throw 'Panel binding'}
$from=$ui.IndexOf('        if(rendered.Confirmation is { } request) {')
$until=$ui.IndexOf('        noticeText=Text(')
if($from -lt 0 -or $until -le $from -or !$ui.Substring($from,$until-$from).Contains('session.Confirm(request);')){throw 'Confirmation binding'}
$ui=$ui.Substring(0,$from)+'        ConfirmationControl();'+[char]10+$ui.Substring($until)
[IO.File]::WriteAllText("$shared\Panel.cs",$ui)
# Observe the already decided phase, inside the existing session lock. The
# observer has no return path to the cycle and sees neither pixels nor scores.
$logic=[IO.File]::ReadAllText($actions)
$after='Light = decision.Light;'
if([regex]::Matches($logic,[regex]::Escape($after)).Count -ne 1){throw 'Phase observation'}
[IO.File]::WriteAllText("$shared\TemporalActions.cs",$logic.Replace($after,$after+[char]10+'        CountPhase(version,key,phase);'))
$inputs+=@(Get-FileHash -LiteralPath "$shared\Session.cs","$shared\Tracking.cs","$shared\Panel.cs","$shared\OnsetModel.cs","$shared\TemporalActions.cs")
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
    foreach($kind in 'Check','Live'){
        $source=if($kind -ceq 'Check'){$fixture}else{$library}
        $target=if($kind -ceq 'Check'){'Verify'}else{'Live'}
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
        if($kind -ceq 'Live'){
            $once=$dest
        Invoke-DeskCheck camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
            $kit+=Get-FileHash -LiteralPath "$dest\TinyVideo.exe"
            if($kit[-1].Hash -cne '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Camera adapter'}
        }
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        $code=[Text.Encoding]::ASCII.GetString($bytes)
        $strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
        if($code -match 'SendInput|Rightpad.Receiver|ViGEm|keybd_event|mouse_event|VirtualHid' -or
            $code -notmatch 'OpenTcnStream' -or $code -notmatch 'SingleRecovery' -or $code -notmatch 'ConfirmationNotice' -or
            $code -match 'ActionSettings|OpenVersion|SaveCheckedTcn|LoadClip|PreviewSamples|Neural|TrainingSet' -or
            ($kind -ceq 'Check' -and ($code -notmatch 'Generated' -or $code -match 'CaptureError|TinyVideo' -or $strings -match 'rightpad-personal')) -or
            ($kind -ceq 'Live' -and ($code -cmatch 'DrawnFace|TestPanel|Snapshot|StartAndReopen|<Generate>|PngBitmapEncoder|DrawingPath|PathCheck|DirectImages' -or $strings -notmatch 'rightpad-personal'))){throw 'Incorrect build'}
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
    $one=[Threading.Mutex]::new($false,"Local\Rightpad.Face.SingleTrial.Check.$Task")
    try{
        if(!$one.WaitOne(0)){throw 'Check in use'}
        try{Invoke-DeskCheck 'busy' $app @('--busy') 65}finally{$one.ReleaseMutex()}
    } finally {$one.Dispose()}
    foreach($stage in 'discard','verify'){
        Invoke-DeskCheck $stage $app @("--$stage")
        $log=Get-Content -LiteralPath "$ev\$stage.log" -Raw -Encoding UTF8
        $ids=[regex]::Matches($log,'(?m)^MODEL pid=([0-9]+) cpu=1 locator=1\r?$')
        if($ids.Count -ne 1 -or !$log.Contains("MODEL_EXIT pid=$($ids[0].Groups[1].Value) ack=True forced=False code=0")){throw 'Missing clean exit'}
        if($stage -ceq 'discard' -and ($log -cmatch '(?m)^(RESULT |FLOW |SHARE)' -or $log -cnotmatch '(?m)^DISCARD')){throw 'Unrequested share'}
    }
    if(@(Get-ChildItem -LiteralPath $ev -Filter '*.png').Count -ne 6 -or
        !(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS single CPU') -or
        !(Select-String -LiteralPath "$ev\discard.log" -Pattern '^PASS direct unmodified drawing crops') -or
        !(Select-String -LiteralPath "$ev\discard.log" -Pattern '^PASS desktop guard') -or
        @(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File).Count -ne 3){throw 'Incomplete verification'}
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $data
    Assert-GuidedInputs $inputs
    Assert-GuidedCore
    Set-Content -LiteralPath "$ev\passed" -Value 'SINGLE-10.11' -Encoding utf8
    Write-Output 'PASS both builds, constructed apphost only, detached CPU pipeline, single recovery and handback'
} finally {
    Get-ChildItem -LiteralPath $ev -File | Get-FileHash | ConvertTo-Json | Set-Content "$job\proof.json" -Encoding utf8
}
$receipt=(Get-FileHash -LiteralPath "$job\proof.json").Hash
& "$PSScriptRoot\Start-FaceSingleTrial.ps1" -Task $Task -Receipt $receipt
Write-Output "Receipt $receipt"
