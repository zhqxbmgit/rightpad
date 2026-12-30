# CPU-only TCN background endurance. The device executable is compiled, never launched here.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
    [ValidateSet('Preflight','Probe','Checks','Study','Short')][string]$Mode='Preflight')
$short=$Mode -eq 'Short'
$isolated=$Mode -notin 'Preflight','Short'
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
$name='Rightpad.Face.TcnEndurance'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project) {
    Assert-GuidedPath $path
}
$feed="$results\20261227-face-binocular-env-r1\feed"
$prev="$results\20261229-face-portable-r30"
$liveLib="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$prior="$results\20261229-face-portable-r48\evidence\inputs.json"
$assembly="$prev\candidate\Verify"
$library="$assembly\Rightpad.Face.Portable.dll"
$fixtureModels="$prev\scratch\copies"
foreach ($p in $prev,$assembly,$library,$fixtureModels,$spec,$feed,$dotnet,"$prev\proof.json") {
    Assert-GuidedPath $p
}
if((Get-FileHash $library).Hash -cne 'CAD024E9740E3883C25E07E816CB4EAF661713EEE66872D1397D9F4540188AF5'){throw 'Fixture library changed'}
if((Get-FileHash $dotnet).Hash -cne '0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'){throw 'Wrong SDK'}
$bytes=[IO.File]::ReadAllBytes($library)
$strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
if($strings -notmatch 'constructed-only' -or $strings -match 'personal-local|Rightpad.EyeTcn|Rightpad.EyeModels|rightpad-personal'){throw 'Generated library required'}
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$dir="$fixtureModels\onset\models\tcn"
$id='e4d1807bde0948cda76270981de1002b'
$fixtures=@(Get-Item -LiteralPath "$dir\current.json","$dir\$id\model.json","$dir\$id\weights.rpm")
$pinned=[ordered]@{
    "$repo\windows\Rightpad.Face.LoadStudy\PixelKernel.cs"='FCD6469D3DD131A8C2C60173942D8DEDC2BA58BE8DA48B8F2038D01FF42A02AA'
    $library='CAD024E9740E3883C25E07E816CB4EAF661713EEE66872D1397D9F4540188AF5'
    "$liveLib\Rightpad.Face.Portable.dll"='4003D0FEDA8F9D82C0B9E001466B05A1204BE08DA13CE84A9052FCAE6A383153'
    $prior='C2B3F98FBF56032567EDC0D77F693BB780435B35078D6ACD9B9EE71A4AB0B4F5'

    "$dir\current.json"='46DBD7DD50080F55109CFAB372A88B127F7F0C8CD79475188183DB591779A0C6'
    "$dir\$id\model.json"='0DA99AF2AB1A47B8741D30E39FEED73ED8E8D1BA28DA9C3EB70B146C77966BB3'
    "$dir\$id\weights.rpm"='CDD0AC9B305E3B710FEF322A85D577009D23E89707A445F25E5BB3941AD0E85D'
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    $worker='C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB'
    "$feed\microsoft.ml.onnxruntime.1.32.0.nupkg"='A9150BC2992CBBB6722070DA9910E1FFA989A8BFC67BDD5BB8E745CA755641DB'
    "$feed\microsoft.ml.onnxruntime.managed.1.32.0.nupkg"='7A353AAE8873BCD621BA959F23DED579C9B116A018ECA7AF6242D05EE3A4E753'
    "$feed\system.memory.4.5.5.nupkg"='10F43DA352A29FB2B3188E4EDD4DCF5100194C8B526E4F61FE2E2B5623775A22'
    "$feed\system.numerics.tensors.9.0.0.nupkg"='B750243C36002A62B28B1AC5D3FBC284AD340BA1494CC36ACA110611A0B1F959'
}
if ($isolated) { $pinned.Remove("$liveLib\Rightpad.Face.Portable.dll") }
foreach ($entry in $pinned.GetEnumerator()) {
    Assert-GuidedPath $entry.Key
    if ((Get-FileHash -LiteralPath $entry.Key).Hash -cne $entry.Value) {throw 'Unexpected fixture or tool'}
}
Assert-GuidedCore
foreach($item in $fixtures){
    for($node=$item.Directory;$null -ne $node;$node=$node.Parent){Assert-GuidedPath $node.FullName}
    Assert-GuidedPath $item.FullName
    if($item.Name -notin 'weights.rpm','model.json','current.json'){throw 'Unexpected generated file'}
    if($item.Extension -eq '.json' -and (Get-Content -LiteralPath $item.FullName -Raw|ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'No personal data'}
}
$csc=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$files=@($PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\global.json",
    "$repo\artifact-root.txt",$spec,$csc,"$PSScriptRoot\Start-FaceTcnEndurance.ps1",
    "$repo\windows\Rightpad.Face.Camera\Program.cs")
$files+=$refs+$wire+@($pinned.Keys)
[xml]$xml=Get-Content -LiteralPath $spec -Raw
$packages=@($xml.SelectNodes('//PackageReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $packages[0].Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//Import|//UsingTask|//Target|//Content|//Page') -or
    $xml.SelectSingleNode('//EnableDefaultCompileItems').InnerText -cne 'false' -or
    $xml.SelectSingleNode('//ProjectReference').Include -cne '../Rightpad.Face.Core/Rightpad.Face.Core.csproj' -or
    $xml.SelectSingleNode('//Reference').Include -cne 'Rightpad.Face.Portable') {throw 'Unexpected component'}
$links=@(
    '../Rightpad.Face.Tcn/State.cs',
    '../Rightpad.Face.Binocular/EyeCrop.cs',
    '../Rightpad.Face.Binocular/Segments.cs',
    '../Rightpad.Face.Binocular/Contract.cs',
    '../Rightpad.Face.Manager/DeadlineWake.cs',
    '../Rightpad.Face.Manager/LocalWorker.cs',
    '../Rightpad.Face.EyeActions/Bindings.cs',
    '../Rightpad.Face.EyeActions/Actions.cs',
    '../Rightpad.Face.EyeActions/Session.cs',
    '../Rightpad.Face.TcnActions/TemporalActions.cs',
    '../Rightpad.Face.TcnActionTrial/Comparison.cs',
    '../Rightpad.Face.Demonstration/FrameBridge.cs',
    '$(EnduranceSources)/Locator.cs',
    '../Rightpad.Face.Demonstration/EyeAlignment.cs',
    '../Rightpad.Face.Natural/UhdSlots.cs',
    '../Rightpad.Face.Camera/VideoRotation.cs',
    '../Rightpad.Face.ExposureStudy/Bridge.cs',
    '../Rightpad.Face.ExposureStudy/Readings.cs',
    '../Rightpad.Face.ExposureStudy/ExposureReader.cs',
    '../Rightpad.Face.LoadStudy/Round.cs',
    '../Rightpad.Face.LoadStudy/Metrics.cs',
    '../Rightpad.Face.LoadStudy/PixelKernel.cs',
    '../Rightpad.Face.LoadStudy/Resources.cs',
    '../Rightpad.Face.LoadStudy/FixtureBoundary.cs',
    '../Rightpad.Face.TcnLoadStudy/OnsetStream.cs',
    'PairWindow.cs',
    '../Rightpad.Face.TcnGamePair/Vision.cs',
    '../Rightpad.Face.TcnGamePair/Desktop.cs',
    'BackgroundClock.cs',
    'Timing.cs',
    'Statistics.cs',
    'Run.cs',
    'Checks.cs',
    '../Rightpad.Face.TcnLoadStudy/Bench.cs',
    '../Rightpad.Face.Demonstration/DrawnFace.cs',
    '$(EnduranceSources)/Program.cs',
    '../Rightpad.Face.Camera/Finder.cs')
if (Compare-Object $links @($xml.SelectNodes('//Compile') | ForEach-Object Include) -CaseSensitive) {throw 'Source list'}
$locatorSource="$repo\windows\Rightpad.Face.Demonstration\Locator.cs"
$localLinks=@($links | Where-Object {$_ -notlike '$(EnduranceSources)/*'} | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})+@($locatorSource)
$files+=$localLinks
$coreFiles=@(Get-ChildItem -LiteralPath "$repo\windows\Rightpad.Face.Core" -File |
    Where-Object Extension -in '.cs','.csproj'|ForEach-Object FullName)
$files+=$coreFiles+@("$repo\Directory.Build.targets")
$baseline=@{}
foreach($record in @($prior)){
    foreach($row in @(Get-Content -LiteralPath $record -Raw -Encoding utf8|ConvertFrom-Json)){$baseline[$row.Path]=$row.Hash}
}
foreach($file in $files){
    if($file -match '\.(?:Tcn\\State|TcnActions\\TemporalActions|TcnActionTrial\\Comparison|EyeActions\\[^\\]+|Demonstration\\(?:Locator|FrameBridge|EyeAlignment)|LoadStudy\\(?:GameFrames|Round|Resources|Metrics|Study))\.(cs|cpp|h)$' -and
        (Get-FileHash -LiteralPath $file).Hash -cne $baseline[$file]){throw "Changed shared source $file"}
}
if(Select-String -LiteralPath $localLinks -Pattern 'SendInput|keybd_event|mouse_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|\.LoadClip\(|\.AddModel\(|\.SaveReview\(|\.PreviewChange\('){throw 'Unexpected integration'}
$inputs=@(Get-FileHash -LiteralPath ($files|Sort-Object -Unique))
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
if (!$isolated) { $once=New-RightpadDirectory "$folder\candidate\once" }
$generated=New-RightpadDirectory "$build\EnduranceSources"
# Never extend time limits in any other project or existing kit.
function New-LongCaptureSource([string]$InputFile,[string]$Digest,[string]$Needle,[string]$Replacement) {
    $bytes=[IO.File]::ReadAllBytes($InputFile)
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -cne $Digest) {throw 'Unexpected capture source'}
    $code=[Text.UTF8Encoding]::new($false,$true).GetString($bytes)
    if ($code.IndexOf($Needle) -lt 0 -or $code.IndexOf($Needle) -ne $code.LastIndexOf($Needle)) {throw 'Unexpected deadline'}
    [IO.File]::WriteAllText("$generated\$([IO.Path]::GetFileName($InputFile))",$code.Replace($Needle,$Replacement))
}
# Expose only the two already verified worker timestamps before clearing the
# reply. Keep the pinned locator and its pipe protocol intact for all other tools.
$loc=[IO.File]::ReadAllText($locatorSource)
$return='return Decode(key, request, reply, digest, Stopwatch.GetTimestamp());'
if ($loc.Split($return,[StringSplitOptions]::None).Count -ne 2 -or $loc.Split('private long sequence;',[StringSplitOptions]::None).Count -ne 2) {throw 'Locator structure'}
$loc=$loc.Replace('private long sequence;','private long sequence; internal (long Start, long End) Work {get; private set;}')
$loc=$loc.Replace($return,'var mesh=Decode(key, request, reply, digest, Stopwatch.GetTimestamp());
            Work=(Time.Us(BitConverter.ToInt64(reply,40)),Time.Us(BitConverter.ToInt64(reply,48)));
            return mesh;')
[IO.File]::WriteAllText("$generated\Locator.cs",$loc)
$inputs+=@(Get-FileHash -LiteralPath "$generated\Locator.cs")
if ($short) {
    # The short trial fits inside the original unextended 360/380 s guards.
    [IO.File]::Copy("$repo\windows\Rightpad.Face.Camera\Program.cs","$generated\Program.cs",$false)
    if((Get-FileHash "$generated\Program.cs").Hash -cne 'B040356D9210C69DBAE52ACEB72B8A66C337940678044DD7629103D6339A7B3B' -or
        (Get-FileHash "$camera\TinyVideo.cs").Hash -cne '836CA029B26FDE3C0ABE7242E487CB52D02A21B3B6DA8EFEB04F31F653409178'){throw 'Original adapter required'}
    $inputs+=@(Get-FileHash -LiteralPath "$generated\Program.cs")
} elseif (!$isolated) {
New-LongCaptureSource "$repo\windows\Rightpad.Face.Camera\Program.cs" 'B040356D9210C69DBAE52ACEB72B8A66C337940678044DD7629103D6339A7B3B' 'TailCaptureLimit=360;' 'TailCaptureLimit=1850;'
New-LongCaptureSource "$camera\TinyVideo.cs" '836CA029B26FDE3C0ABE7242E487CB52D02A21B3B6DA8EFEB04F31F653409178' 'tail ? 380 :' 'mode=="TailUhd60" ? 1870 : tail ? 380 :'
$wire[-1]="$generated\TinyVideo.cs"
$inputs+=@(Get-FileHash -LiteralPath "$generated\Program.cs","$generated\TinyVideo.cs")
}
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''; 'RIGHTPAD_ENDURANCE_ONCE'=''; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'
}
function Invoke-EnduranceStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$repo
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    foreach ($key in $envs.Keys) { $info.Environment[$key]=$envs[$key] }
    foreach ($arg in $Arguments) { $info.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        if($Step -in 'verify','probe','study'){try{$child.PriorityClass=[Diagnostics.ProcessPriorityClass]::BelowNormal}catch{}}
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit($(switch ($Step){'verify'{250000} 'probe'{250000} 'study'{1890000} default{60000}}))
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
        $kinds=@('Check')
        if(!$isolated){$kinds+='Live'}
        foreach($kind in $kinds){
            $lib=if($kind -eq 'Check'){$assembly}else{$liveLib}
            $dest=if($kind -eq 'Check'){$check}else{$once}
            Invoke-EnduranceStep "build-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers','-t:Rebuild',
                "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
                '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false','-p:RestoreDisableParallel=true',
                '-p:BuildInParallel=false','-p:NuGetAudit=false',"-p:ContinuityTrial=$short","-p:EnduranceBuild=$kind","-p:EnduranceSources=$generated","-p:PortableFolder=$lib")
            $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
            foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",
                'Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll','Microsoft.ML.OnnxRuntime.dll',
                'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll'){
                [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
            }
            if ((Get-FileHash "$dest\Rightpad.Face.Portable.dll").Hash -cne $pinned["$lib\Rightpad.Face.Portable.dll"] -or
                (Get-FileHash "$dest\onnxruntime.dll").Hash -cne '348C3D29D6995EEE37E3451825EADDB7EA7400BE3AFDA6CA2286B12BC775F042'){throw 'Verifier or CPU dependency'}
            $code=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$dest\$name.dll"))
            if(($kind -eq 'Live' -and ($code -match 'DrawnFace' -or $code -notmatch 'OpenTcnStream')) -or
                ($kind -eq 'Check' -and $code -match 'TinyVideo|CaptureError|OpenTcnVault') -or
                $code -match 'FrameAccess|FrameSimulation|CurrentB|CpuModel|SendInput|MediaCapture|OpenCurrent\x00'){throw "Unexpected $kind modules"}
            [IO.File]::Copy($worker,"$dest\locator.py",$false)
        }
        foreach($file in $fixtures){
            $rel=[IO.Path]::GetRelativePath($fixtureModels,$file.FullName)
            $target="$scratch\copies\$rel"
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
            [IO.File]::Copy($file.FullName,$target,$false)
            if((Get-FileHash $target).Hash -cne $pinned[$file.FullName]){throw 'Unexpected fixture copy'}
        }
        if (!$isolated) {
        Invoke-EnduranceStep camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
        $adapter=if($short){'2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'}else{'961B719CD24AE21114A81003243F6B7B607977F497C4E74125CC82840A64C261'}
        if((Get-FileHash "$once\TinyVideo.exe").Hash -cne $adapter){throw 'Camera adapter mismatch'}
        }
        Assert-GuidedInputs $inputs
        $places=@($check)
        if(!$isolated){$places+=$once}
        $checked=@(Get-ChildItem -LiteralPath $places -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
        Invoke-EnduranceStep reject $dotnet @("$check\$name.dll",'--invalid') 64
        Invoke-EnduranceStep reject-live $dotnet @("$check\$name.dll",'--panel') 64
        if($Mode -in 'Probe','Study'){
            $trial=$Mode.ToLowerInvariant()
            Invoke-EnduranceStep $trial $dotnet @("$check\$name.dll","--$trial")
            $trace=Get-Content -LiteralPath "$evidence\$trial.log" -Raw
            if($trace -notmatch "PASS --$trial no reentry" -or $trace -match 'READY source=' -or
                $trace -notmatch 'MODEL_EXIT pid=\d+ ack=True forced=False code=0' -or
                $trace -notmatch 'clean=True balanced=True' -or $trace -notmatch 'STAGE complete'){throw 'Study incomplete'}
            Assert-GuidedInputs $checked
            Assert-GuidedCore
            Write-Output "Completed constructed-only $trial $Task"
            return
        }
        $tests=@('stop','watch','cutoff','setup','verify')
        foreach($stepName in $tests){
            Invoke-EnduranceStep $stepName $dotnet @("$check\$name.dll","--$stepName")
            $proof=Get-Content -LiteralPath "$evidence\$stepName.log" -Raw
            if($proof -notmatch "PASS --$stepName no reentry" -or $proof -match 'READY source=' -or
               $proof -notmatch 'MODEL_EXIT pid=\d+ ack=True forced=False code=0' -or
               $proof -notmatch 'clean=True balanced=True'){throw 'Missing clean release'}
            if($stepName -eq 'cutoff' -and ($proof -notmatch 'PASS early cutoff' -or
                $proof -notmatch 'STAGE incomplete' -or $proof -match 'STAGE complete|RESULT seconds=')){
                throw 'Incomplete cutoff verification'
            }
            if($stepName -eq 'setup' -and ($proof -notmatch 'PASS setup wait stopped' -or
                $proof -notmatch 'STAGE incomplete' -or $proof -match 'STAGE running|STAGE complete|RESULT seconds=')){
                throw 'Incomplete setup cutoff verification'
            }
        }
        $virtual=if($short){180}else{1800}
        if ($proof -notmatch "VIRTUAL RESULT seconds=$virtual " -or $proof -notmatch 'DRAWING RESULT seconds=180 ' -or
            $proof -notmatch "PASS protocol $virtual measured diagnostics" -or
            $proof -notmatch 'PASS 180 seconds, 181 resource points' -or
            $proof -notmatch 'PASS manual re-confirmation' -or $proof -notmatch 'STAGE complete' -or
            $proof -notmatch 'PASS 15 exact UHD reductions and rotations' -or
            $proof -notmatch 'PASS coverage gap' -or
            @(Get-ChildItem -LiteralPath $evidence -Filter '*.png').Count -ne 7) {throw 'Incomplete evidence'}
        Assert-GuidedInputs $checked
        Assert-GuidedCore
        if ($isolated) { Write-Output "Completed constructed-only checks $Task"; return }
        $receipts=@("$evidence\check.json","$evidence\inputs.json")+@($tests|ForEach-Object {"$evidence\$_.log"})
        Get-FileHash -LiteralPath $receipts |
            ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
        Write-Output (Get-FileHash -LiteralPath "$evidence\ready.json").Hash
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "Completed local preflight $Task"
