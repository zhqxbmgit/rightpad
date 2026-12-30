# Isolated game-pair preparation. Real capture and trace binaries are compile-only.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task)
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
$name='Rightpad.Face.TcnGamePair'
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
$feed="$results\20261227-face-binocular-env-r1\feed"
$prev="$results\20261229-face-portable-r30"
$liveLib="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$prior="$results\20261229-face-portable-r43\evidence\inputs.json"
$tracing="$results\20261228-face-gamepair-r3\evidence\inputs.json"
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
    $library='CAD024E9740E3883C25E07E816CB4EAF661713EEE66872D1397D9F4540188AF5'
    "$liveLib\Rightpad.Face.Portable.dll"='4003D0FEDA8F9D82C0B9E001466B05A1204BE08DA13CE84A9052FCAE6A383153'
    $prior='A51EF7A621057DA1CC0A529B49C3320CFC4544E384142B5D646BDC8681FEA08A'
    $tracing='EE73D07E83E81102FEDC4C75A71038BD4CE424E31D60BE2F1DFC60F6DF99E9CB'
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
$shared="$repo\windows\Rightpad.Face.GameCheck"
$csc=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$files=@($PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\global.json",
    "$repo\artifact-root.txt","$probe\Decode.h","$probe\SessionGuard.h","$probe\WindowsSource.cpp",
    "$shared\FrameAccess.cpp","$shared\Watch.h","$shared\CheckFrames.cpp",$spec,$csc,
    "$PSScriptRoot\Start-FaceTcnGamePair.ps1","$compiler\cl.exe","$compiler\link.exe","$compiler\dumpbin.exe")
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
    '../Rightpad.Face.Demonstration/Locator.cs',
    '../Rightpad.Face.Demonstration/EyeAlignment.cs',
    '../Rightpad.Face.Natural/UhdSlots.cs',
    '../Rightpad.Face.Camera/VideoRotation.cs',
    '../Rightpad.Face.ExposureStudy/Bridge.cs',
    '../Rightpad.Face.ExposureStudy/Readings.cs',
    '../Rightpad.Face.ExposureStudy/ExposureReader.cs',
    '../Rightpad.Face.LoadStudy/Round.cs',
    '../Rightpad.Face.LoadStudy/Study.cs',
    '../Rightpad.Face.LoadStudy/GameFrames.cs',
    '../Rightpad.Face.LoadStudy/Metrics.cs',
    '../Rightpad.Face.LoadStudy/Resources.cs',
    '../Rightpad.Face.LoadStudy/FixtureBoundary.cs',
    '../Rightpad.Face.GameCheck/Controller.cs',
    '../Rightpad.Face.TcnLoadStudy/OnsetStream.cs',
    'PairWindow.cs',
    'PairRun.cs',
    'Vision.cs',
    'Desktop.cs',
    '../Rightpad.Face.TcnLoadStudy/Bench.cs',
    '../Rightpad.Face.Demonstration/DrawnFace.cs',
    '../Rightpad.Face.Camera/Program.cs',
    '../Rightpad.Face.Camera/Finder.cs')
if (Compare-Object $links @($xml.SelectNodes('//Compile') | ForEach-Object Include) -CaseSensitive) {throw 'Source list'}
$files+=@($links | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})
$coreFiles=@(Get-ChildItem -LiteralPath "$repo\windows\Rightpad.Face.Core" -File |
    Where-Object Extension -in '.cs','.csproj'|ForEach-Object FullName)
$files+=$coreFiles+@("$repo\Directory.Build.targets")
$baseline=@{}
foreach($record in $tracing,$prior){
    foreach($row in @(Get-Content -LiteralPath $record -Raw -Encoding utf8|ConvertFrom-Json)){$baseline[$row.Path]=$row.Hash}
}
foreach($file in $files){
    if($file -match '\.(?:Tcn\\State|TcnActions\\TemporalActions|TcnActionTrial\\Comparison|EyeActions\\[^\\]+|GameCheck\\(?:Controller|FrameAccess|Watch)|GameProbe\\[^\\]+|Demonstration\\(?:Locator|FrameBridge|EyeAlignment)|LoadStudy\\(?:GameFrames|Round|Resources|Metrics|Study))\.(cs|cpp|h)$' -and
        (Get-FileHash -LiteralPath $file).Hash -cne $baseline[$file]){throw "Changed shared source $file"}
}
if(Select-String -LiteralPath @($links|ForEach-Object {[IO.Path]::GetFullPath("$project\$_")}) -Pattern 'SendInput|keybd_event|mouse_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|\.LoadClip\(|\.AddModel\(|\.SaveReview\(|\.PreviewChange\('){throw 'Unexpected integration'}
$inputs=@(Get-FileHash -LiteralPath ($files|Sort-Object -Unique))
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$once=New-RightpadDirectory "$folder\candidate\once"
$native=New-RightpadDirectory "$build\Native"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''; 'RIGHTPAD_GAME_ONCE'=''; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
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
        if($Step -eq 'offline'){try{$child.PriorityClass=[Diagnostics.ProcessPriorityClass]::BelowNormal}catch{}}
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit($(if($Step -eq "offline"){205000}else{60000}))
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
    $flags+=@('/Gy','/DRP_PAIR','/DRP_CPU_ONLY')
    function Build-CheckNative([string]$Stem,[string]$Suffix,[string[]]$Extra) {
        Invoke-GameCheckStep "compile-$Stem" "$compiler\cl.exe" ($flags+@("/Fo$native\$Stem.obj","$shared\$Stem.cpp"))
        Invoke-GameCheckStep "link-$Stem" "$compiler\link.exe" (@('/nologo','/WX','/opt:ref','/opt:icf','/dynamicbase','/nxcompat',
            "/out:$check\$Stem.$Suffix","/implib:$native\$Stem.lib","$native\$Stem.obj",'kernel32.lib','ole32.lib','user32.lib','advapi32.lib')+$Extra)
    }
        Build-CheckNative CheckFrames exe @('/subsystem:console','d3d11.lib')
        Build-CheckNative FrameAccess exe @('/subsystem:console')
        Invoke-GameCheckStep simulation "$compiler\cl.exe" ($flags+@('/DRP_SIMULATE',"/Fo$native\FrameSimulation.obj","$shared\FrameAccess.cpp"))
        Invoke-GameCheckStep link-sim "$compiler\link.exe" @('/nologo','/WX','/opt:ref','/opt:icf','/subsystem:console',
            "/out:$check\FrameSimulation.exe","$native\FrameSimulation.obj",'kernel32.lib','ole32.lib','user32.lib','advapi32.lib')
        foreach ($stem in 'FrameAccess','FrameSimulation','CheckFrames') {
            Invoke-GameCheckStep "imports-$stem" "$compiler\dumpbin.exe" @('/nologo','/imports',"$check\$stem.exe")
            $imports=Get-Content -LiteralPath "$evidence\imports-$stem.log" -Raw
            if ($imports -match 'SendInput|ShellExecute|GetAsyncKeyState|SetWindowsHook|SetForegroundWindow|SetCursorPos|SetCursorInfo|ReadProcessMemory|WriteProcessMemory|SetClipCursor|WinHttp|ws2_32') {throw 'Unexpected native imports'}
            if ($stem -ne 'FrameAccess' -and $imports -match 'StartTrace|EnableTrace|ControlTrace|ProcessTrace') {throw 'Unexpected trace capability'}
        }
        foreach($kind in 'Check','Live'){
            $lib=if($kind -eq 'Check'){$assembly}else{$liveLib}
            $dest=if($kind -eq 'Check'){$check}else{$once}
            Invoke-GameCheckStep "build-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers','-t:Rebuild',
                "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
                '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false','-p:RestoreDisableParallel=true',
                '-p:BuildInParallel=false','-p:NuGetAudit=false',"-p:GameBuild=$kind","-p:PortableFolder=$lib")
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
                $code -match 'CurrentB|CpuModel|SendInput|MediaCapture|OpenCurrent\x00'){throw "Unexpected $kind modules"}
            [IO.File]::Copy($worker,"$dest\locator.py",$false)
        }
        foreach($file in $fixtures){
            $rel=[IO.Path]::GetRelativePath($fixtureModels,$file.FullName)
            $target="$scratch\copies\$rel"
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
            [IO.File]::Copy($file.FullName,$target,$false)
            if((Get-FileHash $target).Hash -cne $pinned[$file.FullName]){throw 'Unexpected fixture copy'}
        }
        [IO.File]::Copy("$check\CheckFrames.exe","$once\CheckFrames.exe",$false)
        [IO.File]::Move("$check\FrameAccess.exe","$once\FrameAccess.exe",$false)
        Invoke-GameCheckStep camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
        if((Get-FileHash "$once\TinyVideo.exe").Hash -cne '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Camera adapter mismatch'}
        Assert-GuidedInputs $inputs
        $checked=@(Get-ChildItem -LiteralPath $check,$once -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
        Invoke-GameCheckStep reject $dotnet @("$check\$name.dll",'--invalid') 64
        Invoke-GameCheckStep reject-live $dotnet @("$check\$name.dll",'--panel') 64
        Invoke-GameCheckStep interrupt $dotnet @("$check\$name.dll",'--interrupt')
        if(@(Select-String -LiteralPath "$evidence\interrupt.log" -Pattern '^PASS boundary ').Count -ne 7){throw 'Incomplete boundary checks'}
        if(!(Select-String -LiteralPath "$evidence\interrupt.log" -Pattern 'PASS early foreground interruption')){throw 'No proof of release'}
        Invoke-GameCheckStep offline $dotnet @("$check\$name.dll",'--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Raw
        if ($proof -notmatch 'PASS no cue 30s' -or $proof -notmatch 'MODEL_EXIT pid=\d+ ack=True forced=False code=0' -or
            $proof -match 'READY source=' -or @(Get-ChildItem -LiteralPath $evidence -Filter '*.png').Count -ne 8) {throw 'No clean fixture release'}
        Assert-GuidedInputs $checked
        Assert-GuidedCore
        Get-FileHash -LiteralPath "$evidence\check.json","$evidence\inputs.json","$evidence\interrupt.log","$evidence\offline.log" |
            ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
        Write-Output (Get-FileHash -LiteralPath "$evidence\ready.json").Hash
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "Completed local preflight $Task"
