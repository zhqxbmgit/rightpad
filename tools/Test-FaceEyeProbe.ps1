# Stage 13.2: build and verify using generated data only. Never launch Live here.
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
$name='Rightpad.Face.EyeProbe'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$generated="$results\20261229-face-portable-r30"
$fixture="$generated\candidate\Verify"
$copies="$generated\scratch\copies"
$library="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$prior="$results\20261229-face-portable-r35\evidence\inputs.json"
$long="$results\20261229-face-portable-r59\evidence\inputs.json"
$desk="$results\20261229-face-portable-r63\evidence\inputs.json"
Assert-GuidedPath $desk
if((Get-FileHash $desk).Hash -cne 'B4C0E54784F440AF03A226D5DFC076C4C7954972130DB5AD0EDA6F670BB3DB96'){throw 'Changed desk baseline'}
Assert-GuidedCore
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$prior,$long,$feed,$generated,$copies){
    Assert-GuidedPath $path
}
if((Get-FileHash $prior).Hash -cne '8010488C6F6AA57A35EB45086FFD1B5E6F26F70D73A62B21095C2A37308B3511' -or
   (Get-FileHash $long).Hash -cne '3ED2CA4CF88A647428F9D0453830FF70B2976CFD6EFE4D4DF322FDA75A4AFC26'){throw 'Changed baseline'}
$ref="$results\20261229-face-portable-r69\evidence\inputs.json"
Assert-GuidedPath $ref
if((Get-FileHash $ref).Hash -cne '0EE22CB03FA3A188E860D8596CBBBD993F472EC4F5F8D1748DB09AF76FAB488B'){throw 'Probe baseline'}
$pins=@{}
foreach($manifest in $prior,$long,$desk,$ref){
    foreach($row in @(Get-Content -LiteralPath $manifest -Raw -Encoding utf8|ConvertFrom-Json)){
        $pins[$row.Path]=$row.Hash
    }
}
$pins["$repo\windows\Rightpad.Face.DeskTrial\Recognition.cs"]='7E585CE38829EA2C49F28E53155A9CA089C3F7F865EED5D7ED965A638078A10B'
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
    if($_.Include -cin '$(DeskSources)/Locator.cs','$(DeskSources)/OnsetModel.cs'){return}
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
$locator="$repo\windows\Rightpad.Face.Demonstration\Locator.cs"
$observer="$PSScriptRoot\Rightpad.Face.EyeProbe\observe.py"
$sources+=@($simulation,$locator)
if(Select-String -LiteralPath $sources -Pattern 'SendInput|mouse_event|keybd_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|\.OpenCurrent\(|\.LoadClip\(|\.AddModel\(|\.SaveCheckedTcn\(|\.SaveReview\(|\.PreviewChange\('){throw 'Unexpected integration'}
$models=@()
foreach($type in 'only','onset'){
    $id=if($type -ceq 'only'){'6ae8b87202a644e890f584a5375c0614'}else{'e4d1807bde0948cda76270981de1002b'}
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
$inputs=@(Get-FileHash -LiteralPath ($fixed+$sources+@($prior,$long,$desk,$ref,$observer,$PSCommandPath,$spec,"$PSScriptRoot\Start-FaceEyeProbe.ps1",
    "$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props","$repo\Directory.Build.targets",
    "$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\Invoke-Development.ps1")))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $job){throw 'Task root'}
$ev="$job\evidence"
$scratch=New-RightpadDirectory "$job\scratch"
# In the diagnostic build only, read the auxiliary scores already returned
# by the same Observe call. Keep the exact public CPU library and phase.
$shared=New-RightpadDirectory "$build\ProbeSources"
$src=[IO.File]::ReadAllText($simulation)
$cut=$src.IndexOf('// No capture source.')
if($cut -lt 1){throw 'Model source'}
$src=$src.Substring(0,$cut)
$prediction='stream.Observe(pair, key.ArrivalUs).Phase'
if(!$src.Contains($prediction)){throw 'Expected one inference'}
$src=$src.Replace('private VersionTag epoch;','private VersionTag epoch;
    internal (int Phase,double None,double Left,double Right,double Relax) Last;')
$src=$src.Replace($prediction,'(Last = stream.Observe(pair, key.ArrivalUs)).Phase')
[IO.File]::WriteAllText("$shared\OnsetModel.cs",$src)

# A fixed suffix of twelve (x,y) points from this same landmark solution
# follows the unchanged header, coordinates and digest on the verified pipe.
$py=[IO.File]::ReadAllText($worker)
if(!$py.Contains(' + digest)') -or !$py.Contains('def serve(pipe, offline):')){throw 'Locator protocol'}
$py=$py.Replace('def serve(pipe, offline):',[IO.File]::ReadAllText($observer)+[char]10+[char]10+'def serve(pipe, offline):')
$py=$py.Replace(' + digest)',' + digest + diagnostic_positions(result.face_landmarks))')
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
$inputs+=@(Get-FileHash -LiteralPath "$shared\Locator.cs","$shared\OnsetModel.cs","$shared\locator.py")
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$ev\inputs.json" -Encoding utf8
$env:TEMP=$env:TMP=$env:DOTNET_CLI_HOME=$scratch
$env:NUGET_PACKAGES="$scratch\packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_TAIL_INSTANCE=''
function Invoke-ProbeCheck([string]$Stage,[string]$Tool,[string[]]$Arguments,[int]$Expected=0){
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
        if($p.ExitCode -ne $Expected){Write-Output "$Stage $($log -replace '(?m)^REPORT .*','')"}else{Write-Output "$Stage OK"}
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
        Invoke-ProbeCheck "build-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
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
        Invoke-ProbeCheck camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
            $kit+=Get-FileHash -LiteralPath "$dest\TinyVideo.exe"
            if($kit[-1].Hash -cne '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Camera adapter'}
        }
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        $code=[Text.Encoding]::ASCII.GetString($bytes)
        $strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
        if($code -match 'SendInput|Rightpad.Receiver|ViGEm|keybd_event|mouse_event|VirtualHid' -or
            $code -notmatch 'OpenTcnStream' -or
            ($kind -ceq 'Check' -and ($code -notmatch 'Generated' -or $code -match 'CaptureError|TinyVideo' -or $strings -match 'rightpad-personal')) -or
            ($kind -ceq 'Live' -and ($code -cmatch 'DrawnFace|TestPanel|Snapshot|StartAndReopen|<Generate>|PngBitmapEncoder|ProbeFixture|ActionSettings|DrawingPath|PathCheck|DirectImages' -or $strings -notmatch 'rightpad-personal'))){throw 'Incorrect build'}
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
    Invoke-ProbeCheck 'refuse' $app @('--panel') 64
    $one=[Threading.Mutex]::new($false,"Local\Rightpad.Face.EyeProbe.Check.$Task")
    try{
        if(!$one.WaitOne(0)){throw 'Check in use'}
        try{Invoke-ProbeCheck 'busy' $app @('--busy') 65}finally{$one.ReleaseMutex()}
    } finally {$one.Dispose()}
    Invoke-ProbeCheck verify $app @('--verify')
    if(@(Get-ChildItem -LiteralPath $ev -Filter '*.png').Count -ne 5 -or
       @(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS ').Count -ne 4 -or
       @(Select-String -LiteralPath "$ev\verify.log" -Pattern '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$').Count -ne 3 -or
       @(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File).Count -ne 6){throw 'Incomplete verification'}
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $data
    Assert-GuidedInputs $inputs
    Assert-GuidedCore
    Set-Content -LiteralPath "$ev\passed" -Value 'EYE-PROBE-13.2' -Encoding utf8
    Write-Output 'PASS two builds, detached check only, CPU locator and real drawing crops, handoff and disposal'
} finally {
    Get-ChildItem -LiteralPath $ev -File | Get-FileHash | ConvertTo-Json | Set-Content "$job\proof.json" -Encoding utf8
}
$receipt=(Get-FileHash -LiteralPath "$job\proof.json").Hash
& "$PSScriptRoot\Start-FaceEyeProbe.ps1" -Task $Task -Receipt $receipt
Write-Output "Receipt $receipt"
