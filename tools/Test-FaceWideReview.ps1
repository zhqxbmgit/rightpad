# 10.7. Build both roles. Only the detached illustration role can be started by this script.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,[switch]$NoticeOnly)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$repo=$RightpadSourceRoot
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
. "$PSScriptRoot\Rightpad.Face.Augment\Prepare.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
   $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Local x64 shell required'}
Assert-RightpadPathSegment $Task
$results="$root\test-results"
$job="$results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $job) -or (Test-Path -LiteralPath $build)){throw 'Fresh job required'}
$name='Rightpad.Face.WideReview'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$generated="$results\20261229-face-portable-r30"
$fixture="$generated\candidate\Verify"
$library="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$desk="$results\20261229-face-portable-r71\evidence\inputs.json"
$wide="$results\20261230-face-portable-r1\evidence\inputs.json"
$trial="$results\20261230-face-portable-r2\evidence\inputs.json"
$flow="$results\20261230-face-continuity-r5\evidence\inputs.json"
$probe="$results\20261229-face-portable-r70\evidence\inputs.json"
$blink="$results\20261230-face-continuity-r13\evidence\inputs.json"
foreach($p in $desk,$wide,$trial,$flow,$probe,$blink){Assert-GuidedPath $p}
if((Get-FileHash $desk).Hash -cne '12490DA075B5124A939F62177E15FBBE7C1367DBBF4CD721D5F21AC204C02946' -or
   (Get-FileHash $wide).Hash -cne 'CA99D6B10062CB40E079635E404A1FBF1D1FA20A780993658560B5AFA3797FEC'){throw 'Changed 13.2 or 10.2 baseline'}
if((Get-FileHash $trial).Hash -cne '653EF4FEB87A1E8AAE5BA38AA4E91604ADC6E39F4CE83C3140E271C6FAEFFE9C' -or
   (Get-FileHash $flow).Hash -cne 'B79BA844482D5227AC9CED3FB77B0B6CA8290059220BFE51DE577489F06C2F0E' -or
   (Get-FileHash $probe).Hash -cne '0133A0A50C12B40C75AE645999F15B89E82D3981DD76D7D8428EAA53265BCF8D'){throw 'Changed Wide, continuity or probe baseline'}
if((Get-FileHash $blink).Hash -cne '151DF6AA6DC544B8F6EDFF16758E2ED37AB930ADF489DABA24325EF4F76CF35E'){throw 'Changed blink protection'}
Assert-GuidedCore
$pins=@{}
foreach($manifest in $desk,$wide,$trial,$flow,$probe,$blink){
    foreach($row in @(Get-Content -LiteralPath $manifest -Raw -Encoding utf8|ConvertFrom-Json)){
        $pins[$row.Path]=$row.Hash
    }
}
$python='C:\Users\zhq\AppData\Local\Programs\Python\Python314'
$gpu="$PSScriptRoot\Rightpad.Face.Augment"
$trainer="$PSScriptRoot\Rightpad.Face.TcnTrial"
$helpers=@("$PSScriptRoot\Rightpad.Face.Tcn\model.py","$PSScriptRoot\Rightpad.Face.Tcn\alignment.py",
    "$trainer\selection.py","$PSScriptRoot\Rightpad.Face.Ease\scale.py")
$training=@("$trainer\teach.py","$repo\windows\Rightpad.Face.TcnLibrary\Teach.cs","$python\python.exe","$python\python314.dll",
    "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1","$results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin")+$helpers
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$feed,$generated ){
    Assert-GuidedPath $path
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
    if($_.Include -cin '$(DeskSources)/Assessment.cs','$(DeskSources)/Study.cs','$(DeskSources)/Teach.cs','$(DeskSources)/Session.cs','$(DeskSources)/Tracking.cs','$(DeskSources)/Panel.cs','$(DeskSources)/Locator.cs','$(DeskSources)/TemporalActions.cs'){return}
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
$tracker="$repo\windows\Rightpad.Face.Continuity\Tracking.cs"
$session="$repo\windows\Rightpad.Face.EyeActions\Session.cs"
$observer="$PSScriptRoot\Rightpad.Face.EyeProbe\observe.py"
$locator="$repo\windows\Rightpad.Face.Demonstration\Locator.cs"
$panel="$repo\windows\Rightpad.Face.EyeActions\Panel.cs"
$actions="$repo\windows\Rightpad.Face.TcnActions\TemporalActions.cs"
$study="$repo\windows\Rightpad.Face.Augment\Study.cs"
$sources+=@($tracker,$session,$observer,$locator,$panel,$actions,$study,"$gpu\Prepare.ps1","$gpu\enhance.py")
if(Select-String -LiteralPath $sources -Pattern 'SendInput|mouse_event|keybd_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|\.OpenCurrent\(|\.AddModel\(|\.SaveCheckedTcn\(|\.SaveReview\(|\.PreviewChange\('){throw 'Unexpected integration'}
$score="$repo\windows\Rightpad.Face.Archive\Assessment.cs"
$sources+=$score
$packages=@($pins.Keys|Where-Object { $_.StartsWith("$feed\") -and $_.EndsWith('.nupkg') })
if($packages.Count -ne 4){throw 'Incomplete feed'}
$fixed=@($dotnet,"$fixture\Rightpad.Face.Portable.dll","$library\Rightpad.Face.Portable.dll")+$training+$packages+@($worker,$csc)+$wire+$refs
foreach($file in ($fixed+$sources)){
    if($file.StartsWith("$project\")){continue}
    Assert-GuidedPath $file
    if((Get-FileHash -LiteralPath $file).Hash -cne $pins[$file]){throw "Baseline mismatch $file"}
}
$inputs=@(Get-FileHash -LiteralPath ($fixed+$sources+@($desk,$wide,$trial,$flow,$probe,$blink,$PSCommandPath,$spec,"$PSScriptRoot\Start-FaceWideReview.ps1",
    "$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props","$repo\Directory.Build.targets",
    "$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\Invoke-Development.ps1")))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $job){throw 'Task root'}
$ev="$job\evidence"
$scratch=New-RightpadDirectory "$job\scratch"
# Use the pinned model observer, fresh confirmation, and the same camera
# worker. Supply the one already validated CPU instance instead of a store.
$shared=New-RightpadDirectory "$build\DeskSources"
# Only scoring is needed. Exclude the archive's unused current-model reader.
$base=[IO.File]::ReadAllText($score)
$cut=$base.IndexOf('    internal static Review? TryRun(')
if($cut -lt 1 -or $base.Substring(0,$cut) -match 'OpenCurrent|LocalStore'){throw 'Scorer isolation'}
[IO.File]::WriteAllText("$shared\Assessment.cs",$base.Substring(0,$cut)+'}')
$inputs+=Get-FileHash -LiteralPath "$shared\Assessment.cs"
New-AugmentTransport $repo $shared
foreach($leaf in 'Teach.cs','teach.py'){
    if((Get-FileHash "$shared\$leaf").Hash -cne $pins["$root\builds\windows\20261230-face-portable-r1\AugmentSources\$leaf"]){throw 'Training transport changed'}
}
function Set-ContinuityAnchor([string]$Code,[string]$Find,[string]$Replacement) {
    if([regex]::Matches($Code,[regex]::Escape($Find)).Count -ne 1){throw "Unrecognized code anchor $Find"}
    $Code.Replace($Find,$Replacement)
}
# Two boundary hooks in the private copy used for recovery.
$code=[IO.File]::ReadAllText($session)
$line='        actions.Clear(version,now,cause);'
$code=Set-ContinuityAnchor $code $line ('        ObserveBoundary(cause,loseTarget);'+[char]10+$line)
$line='        if(stable<3) return;'
$code=Set-ContinuityAnchor $code $line ('        if(RecoverBeforeManual(id)) return;'+[char]10+$line)
[IO.File]::WriteAllText("$shared\Session.cs",$code)
if((Get-FileHash "$shared\Session.cs").Hash -cne $pins["$root\builds\windows\20261230-face-continuity-r5\ContinuitySources\Session.cs"]){throw 'Changed recovery session'}
# Byte-for-byte the 10.6 adapter with the post-crop guard. No prior binary is run.
$adapter="$root\builds\windows\20261230-face-continuity-r13\ContinuitySources\Tracking.cs"
Assert-GuidedPath $adapter
if((Get-FileHash $adapter).Hash -cne $pins[$adapter]){throw 'Changed isolated adapter'}
[IO.File]::Copy($adapter,"$shared\Tracking.cs",$false)
if((Get-FileHash "$shared\Tracking.cs").Hash -cne $pins[$adapter]){throw 'Changed adapter copy'}
$inputs+=Get-FileHash -LiteralPath $adapter
$py=[IO.File]::ReadAllText($worker)
if(!$py.Contains(' + digest)') -or !$py.Contains('def serve(pipe, offline):')){throw 'Locator protocol'}
$py=$py.Replace('def serve(pipe, offline):',[IO.File]::ReadAllText($observer)+[char]10+[char]10+'def serve(pipe, offline):')
$py=$py.Replace(' + digest)',' + digest + diagnostic_positions(result.face_landmarks))')
$py=Set-ContinuityAnchor $py 'num_faces=1,' 'num_faces=2,'
[IO.File]::WriteAllText("$shared\locator.py",$py)
$loc=[IO.File]::ReadAllText($locator)
$loc=$loc.Replace('private long sequence;','private long sequence;
    private readonly byte[] suffix = new byte[192];
    internal readonly double[] Lids = new double[24];')
$loc=$loc.Replace('await pipe.ReadExactlyAsync(reply, token);','await pipe.ReadExactlyAsync(reply, token);
            await pipe.ReadExactlyAsync(suffix,token);
            Buffer.BlockCopy(suffix,0,Lids,0,suffix.Length);
            Array.Clear(suffix);
            if (Lids.Any(p => !double.IsFinite(p))) throw new InvalidDataException("Landmarks");')
$loc=$loc.Replace('Array.Clear(client.reply);','Array.Clear(client.reply);
                Array.Clear(client.Lids);
                Array.Clear(client.suffix);')
[IO.File]::WriteAllText("$shared\Locator.cs",$loc)
$grid=[IO.File]::ReadAllText($study).Replace('internal sealed class Study(','internal sealed partial class Study(')
[IO.File]::WriteAllText("$shared\Study.cs",$grid)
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
$inputs+=@(Get-FileHash -LiteralPath "$shared\Study.cs","$shared\Session.cs","$shared\Tracking.cs","$shared\Teach.cs","$shared\teach.py","$shared\Panel.cs","$shared\Locator.cs","$shared\locator.py","$shared\TemporalActions.cs")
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
        $timeout=!$p.WaitForExit(480000)
        if($timeout){$p.Kill($true);$p.WaitForExit()}
        $log=$out.GetAwaiter().GetResult()+$err.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$ev\$Stage.log",$log)
        if($Stage -notlike 'build-*' -or $p.ExitCode -ne $Expected){Write-Output ($Stage+' '+($log -replace '(?m)^(?:FIXTURE )?DIAG [^\r\n]+','DIAG generated'))}else{Write-Output "$Stage OK"}
        [ordered]@{Step=$Stage;Pid=$p.Id;Code=$p.ExitCode;Exited=$p.HasExited;TimedOut=$timeout;
            EndUtc=$p.ExitTime.ToUniversalTime()} |ConvertTo-Json -Compress| Add-Content -LiteralPath "$ev\processes.jsonl" -Encoding utf8
        if($timeout -or !$p.HasExited -or $p.ExitCode -ne $Expected){throw "Failed $Stage"}
    } finally {$p.Dispose()}
}
try {
    $kit=@()
    $roles=if($NoticeOnly){'Check'}else{@('Check','Live')}
    foreach($kind in $roles){
        $source=if($kind -ceq 'Check'){$fixture}else{$library}
        $target=if($kind -ceq 'Check'){'check'}else{'once'}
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
        [IO.File]::Copy("$shared\locator.py","$dest\locator.py",$false)
        $kit+=Get-FileHash -LiteralPath "$dest\locator.py"
        if($kind -ceq 'Live'){
            $once=$dest
        Invoke-DeskCheck camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
            $kit+=Get-FileHash -LiteralPath "$dest\TinyVideo.exe"
            if($kit[-1].Hash -cne '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Camera adapter'}
        }
        foreach($file in ($helpers+@("$gpu\enhance.py","$shared\teach.py"))){
            $leaf=[IO.Path]::GetFileName($file)
            if($leaf -ceq 'alignment.py'){$leaf='r4_alignment.py'}
            elseif($leaf -ceq 'scale.py'){$leaf='alignment.py'}
            [IO.File]::Copy($file,"$dest\$leaf",$false)
            $kit+=Get-FileHash -LiteralPath "$dest\$leaf"
        }
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        $code=[Text.Encoding]::ASCII.GetString($bytes)
        $strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
        if($code -match 'SendInput|Rightpad.Receiver|ViGEm|keybd_event|mouse_event|VirtualHid' -or
            $code -match 'OpenTcnStream|OpenCurrent|SaveCheckedTcn|SaveReview|OpenVersion|ActionSettings' -or $code -notmatch 'LoadClip' -or
            ($kind -ceq 'Check' -and ($code -notmatch 'Generated' -or $code -match 'CaptureError|TinyVideo' -or $strings -match 'rightpad-personal')) -or
            ($kind -ceq 'Live' -and ($code -cmatch 'PreviewSamples|SampleApproval|DrawnFace|TestPanel|Snapshot|StartAndReopen|<Generate>|PngBitmapEncoder|DrawingPath|PathCheck|DirectImages' -or $strings -notmatch 'rightpad-personal'))){throw 'Incorrect build'}
    }
    $kit|ConvertTo-Json|Set-Content -LiteralPath "$ev\kits.json" -Encoding utf8
    $app="$job\candidate\check\$name.exe"
    Assert-GuidedInputs $kit
    Invoke-DeskCheck 'refuse' $app @('--retest') 64
    if($NoticeOnly){
        Invoke-DeskCheck 'notice' $app @('--notice')
        if(@(Select-String -LiteralPath "$ev\notice.log" -Pattern '^PASS repeated candidate').Count -ne 1 -or
            (Test-Path -LiteralPath "$job\candidate\once") -or (Test-Path -LiteralPath "$ev\claimed") -or
            (Test-Path -LiteralPath "$scratch\copies")){throw 'Notice test scope'}
        Assert-GuidedInputs $kit
        Assert-GuidedInputs $inputs
        Set-Content -LiteralPath "$ev\notice-only" -Value 'OFFLINE-10.7' -Encoding utf8
        return
    }
    # Transient desktop load can outlast the build. Still require the same
    # idle check immediately before the generated trial, never relax it.
    for($attempt=0;$attempt -lt 31;$attempt++){
        try {Assert-EaseIdle;break}
        catch {
            if($attempt -eq 30 -or $_.Exception.Message -cne 'Offline GPU unavailable or busy'){throw}
            Start-Sleep -Seconds 2
        }
    }
    Invoke-DeskCheck 'verify' $app @('--verify')
    foreach($pattern in '^PASS frozen GPU and CPU','^TRAINER_EXIT pid=[0-9]+ ack=True forced=False code=0$',
        '^PASS 3456 generated','^PASS actual trained CPU','^PASS detached dispatcher','^PASS direct unmodified',
        '^PASS retest stable','^PASS early panel','^PASS desktop fault','^PASS repeated candidate','^CHECKED wide$','^SHARE$','^DISCARD$','^CLOSED$'){
        if(@(Select-String -LiteralPath "$ev\verify.log" -Pattern $pattern).Count -ne 1){throw "Incomplete verification $pattern"}
    }
    if(@(Get-ChildItem -LiteralPath $ev -Filter '*.png').Count -ne 9 -or
       (Get-ChildItem -LiteralPath $scratch -Recurse -File -Filter '*.rpm')){throw 'Verification files'}
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $inputs
    Assert-GuidedCore
    Set-Content -LiteralPath "$ev\passed" -Value 'RETEST-10.7' -Encoding utf8
    Write-Output 'PASS isolated builds, one transient GPU fit, CPU verification and detached panel'
} finally {
    Get-ChildItem -LiteralPath $ev -File | Get-FileHash | ConvertTo-Json | Set-Content "$job\proof.json" -Encoding utf8
}
$receipt=(Get-FileHash -LiteralPath "$job\proof.json").Hash
& "$PSScriptRoot\Start-FaceWideReview.ps1" -Task $Task -Receipt $receipt
Write-Output "Receipt $receipt"
