# Build isolated real and generated kits. No device discovery or interactive entry.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-tcnlibrary-r[1-9][0-9]{2,}$')][string]$Task)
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
$next=([int]($Task -split '-r')[-1])+1
$nextTask="20261228-face-tcnlibrary-r$next"
$reload="$results\$nextTask"
if((Test-Path -LiteralPath $reload) -or (Test-Path -LiteralPath "$root\builds\windows\$nextTask")){throw 'New reload task required'}
$name='Rightpad.Face.TcnLive'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$train="$PSScriptRoot\Rightpad.Face.Tcn"
$trial="$PSScriptRoot\Rightpad.Face.TcnTrial"
$python='C:\Users\zhq\AppData\Local\Programs\Python\Python314\python.exe'
$envRoot="$results\20261227-face-binocular-env-r1"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$feed,$train,$trial) { Assert-GuidedPath $path }
$pinned=[ordered]@{
    "$train\model.py"='9A5B0D87D719721986F5AD1AFD7FB523F0EA2D45FB5465B3B2E6F3160F86E44F'
    "$trial\teach.py"='6D341384C7004CB5549D43274300A6913C411C2E93C42A0DD168FC9DDE7FE326'
    "$trial\selection.py"='F0B726EDEAF785CA7EE310A0E1B33F43511C23EDCED4D537C9EDFB320ED4FA60'
    "$repo\windows\Rightpad.Face.Tcn\Neural.cs"='F23E045F5CA8CBD05C21ED5F8B84AA1C0719AE549FD22EAC134E8FD6797DF75D'
    "$repo\windows\Rightpad.Face.Library\VersionWindow.cs"='399F601AB30743A6297C1882B4EDFF2C728BB6FDAE9A123F1A0BDE68E21AF6F7'
    "$repo\windows\Rightpad.Face.PersonalFit\Signals.cs"='C50EC54A0D065EF586292D09C4C791D7529567F3A4CAC1B5DB666DECA3F220A5'
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    $python='03168C01B7B7491423350E82C26FEE71F35B43694D1319D3C668BDA6903A0C38'
    'C:\Users\zhq\AppData\Local\Programs\Python\Python314\python314.dll'='FDE89CDB5C2D08AE65DE7EF4ABCA1876C93BA3796002F5AC0BF7E4D4F5A94DA0'
    "$envRoot\evidence\ready.json"='B22BC86BBD564CA9E221129B3EA09E1768481A062DF6423F8E9D5BCC429A7125'
    "$feed\microsoft.ml.onnxruntime.1.32.0.nupkg"='A9150BC2992CBBB6722070DA9910E1FFA989A8BFC67BDD5BB8E745CA755641DB'
    "$feed\microsoft.ml.onnxruntime.managed.1.32.0.nupkg"='7A353AAE8873BCD621BA959F23DED579C9B116A018ECA7AF6242D05EE3A4E753'
    "$feed\system.memory.4.5.5.nupkg"='10F43DA352A29FB2B3188E4EDD4DCF5100194C8B526E4F61FE2E2B5623775A22'
    "$feed\system.numerics.tensors.9.0.0.nupkg"='B750243C36002A62B28B1AC5D3FBC284AD340BA1494CC36ACA110611A0B1F959'
}
foreach ($entry in $pinned.GetEnumerator()) {
    Assert-GuidedPath $entry.Key
    if ((Get-FileHash -LiteralPath $entry.Key).Hash -cne $entry.Value) {throw 'Unexpected fixture or tool'}
}
$draw="$PSScriptRoot\Rightpad.Face.TcnLibrary\draw.py"
$launcher="$PSScriptRoot\Start-FaceTcnLive.ps1"
$parseErrors=$null
$null=[System.Management.Automation.Language.Parser]::ParseFile($launcher,[ref]$null,[ref]$parseErrors)
if($parseErrors.Count){throw $parseErrors[0]}
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$base4="$results\20261228-face-tcntrial-r4\evidence\inputs.json"
$base6="$results\20261228-face-tcnlibrary-r6\evidence\inputs.json"
if((Get-FileHash -LiteralPath $base4).Hash -cne 'F7436334B3531258F9AE71530DE2396F3E0433F896DA1E3D2CFF89C4260AD7D6' -or
   (Get-FileHash -LiteralPath $base6).Hash -cne 'FDB7FA454C0D9D03656CDC882A99E10AD06D6C9BEEA8FA1B46595AF848A0670D'){throw 'Base manifests'}
$old=@(Get-Content -LiteralPath $base4 -Raw -Encoding UTF8|ConvertFrom-Json)+@(Get-Content -LiteralPath $base6 -Raw -Encoding UTF8|ConvertFrom-Json)
Assert-GuidedCore
$csc=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$files=@($launcher,$worker,$base4,$base6,$csc,$PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\Directory.Build.targets","$repo\global.json",
    "$repo\artifact-root.txt",$spec,$draw,"$train\alignment.py","$train\pilot.py","$train\patterns.py")+@($pinned.Keys)
[xml]$xml=Get-Content -LiteralPath $spec -Raw
$packages=@($xml.SelectNodes('//PackageReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $packages[0].Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//Content|//ProjectReference') -or
    $xml.SelectSingleNode('//EnableDefaultCompileItems').InnerText -cne 'false' -or
    $xml.SelectSingleNode('//EnableDefaultPageItems').InnerText -cne 'false') {throw 'Unexpected component'}
$sources=@($xml.SelectNodes('//Compile|//Page') | ForEach-Object {
    $item=$_.Include
    if($item -cnotmatch '^(?:[A-Za-z.]+\.(?:cs|xaml)|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.(?:cs|xaml))$'){
        throw 'Unexpected linked item'
    }
    [IO.Path]::GetFullPath("$project\$item")
})
$files+=$refs+$wire
$compat="$PSScriptRoot\Rightpad.Face.Demonstration\ArchiveSource.ps1"
. $compat
$files+=$compat
$shared=@(Get-ArchiveSharedSource $repo)
if($shared.Count -ne 4){throw 'Unexpected shared input count'}
$compare=@($sources | Where-Object {$_ -notlike "$project\*"})+$wire+@($worker,$draw,$csc,"$train\patterns.py","$train\pilot.py","$train\alignment.py","$repo\windows\Rightpad.Face.TcnTrial\Recorder.cs")
foreach($path in $compare) {
    $hash=(Get-FileHash -LiteralPath $path).Hash
    # The complete source is separately pinned. Also require the exact r6
    # contents of the original branch to match the historical input list.
    $branch=@($shared|Where-Object {$_.Path -eq $path -and $_.Full -ceq $hash})
    if($branch.Count -eq 1){$hash=$branch[0].Original}
    if(!@($old|Where-Object { $_.Path -eq $path -and $_.Hash -ceq $hash }).Count){throw "Not verified input $path"}
}
function Read-LiveText([string]$p){[IO.File]::ReadAllText($p).Replace([string][char]13,'').TrimEnd()}
if((Read-LiveText "$project\Recorder.cs") -cne (Read-LiveText "$repo\windows\Rightpad.Face.TcnTrial\Recorder.cs").Replace(
    'Guide = Rightpad.Face.TcnTrial.Trial','Guide = Rightpad.Face.PersonalFit.LiveSource') -or
    (Read-LiveText "$project\LessonWindow.xaml") -cne (Read-LiveText "$repo\windows\Rightpad.Face.AutoFit\FitWindow.xaml").Replace(
    'Rightpad.Face.PersonalFit.FitWindow','Rightpad.Face.PersonalFit.LessonWindow')){throw 'Unexpected adaptation'}
Write-Output "PASS r4 and r6 shared inputs $($compare.Count), alias and view"
if (Select-String -LiteralPath ($sources+$wire) -Pattern 'SendInput|SetCursorPos|mouse_event|keybd_event|GetAsyncKeyState|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Clipboard\.|Rightpad\.Receiver|Rightpad\.EyeModels|CurrentB\.') {throw 'Unexpected source'}
$frozen=@(Get-Content -LiteralPath "$envRoot\evidence\ready.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $frozen
$files+=@($sources | Where-Object { !$pinned.Contains($_) })
$inputs=@(Get-FileHash -LiteralPath $files)
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$second=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $nextTask -Configuration Release
if($second -cne $reload){throw 'Wrong second root'}
$evidence="$folder\evidence"
$once=New-RightpadDirectory "$folder\candidate\once"
$read=New-RightpadDirectory "$reload\candidate\once"
$null=New-RightpadDirectory "$reload\scratch"
$trainRole="$evidence\Train.role"
$lampRole="$reload\evidence\Lamps.role"
[IO.File]::WriteAllText($trainRole,'Train')
[IO.File]::WriteAllText($lampRole,'Lamps')
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
}
function Invoke-TcnLiveStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$(if($Step -eq 'draw'){$scratch}else{$repo})
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    foreach ($key in $envs.Keys) { $info.Environment[$key]=$envs[$key] }
    foreach ($arg in $Arguments) { $info.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit(180000)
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
    $buildArgs=@('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        '-p:EnableSourceControlManagerQueries=false',"-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
        '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
    foreach ($flavor in 'library','fixture') {
        Invoke-TcnLiveStep $flavor $dotnet ($buildArgs+@("-p:RightpadArtifactScope=$Task",
            "-p:BaseIntermediateOutputPath=$build\$flavor\$name\obj/",
            "-p:BaseOutputPath=$build\$flavor\$name\bin/","-p:TcnFixture=$($flavor -eq 'fixture')"))
    }
    foreach($dest in $check,$once,$read) {
        $kind=if($dest -eq $check){'fixture'}else{'library'}
        $bin="$build\$kind\$name\bin\Release\net10.0-windows\win-x64"
        foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",
            'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
            [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
        }
        [IO.File]::Copy($worker,"$dest\locator.py",$false)
        if($dest -ne $read) {
            foreach ($src in "$train\model.py","$train\alignment.py","$trial\selection.py","$trial\teach.py") {
                [IO.File]::Copy($src,"$dest\$([IO.Path]::GetFileName($src))",$false)
            }
        }
    }
    Invoke-TcnLiveStep camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
        '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
        '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
    if((Get-FileHash -LiteralPath "$once\TinyVideo.exe").Hash -cne '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Camera adapter changed'}
    [IO.File]::Copy("$once\TinyVideo.exe","$read\TinyVideo.exe",$false)
    $dll="$check\$name.dll"
    Invoke-TcnLiveStep reject $dotnet @($dll,'--train') 64
    Invoke-TcnLiveStep draw $python @('-I','-B','-S',$draw)
    $checked=@(Get-ChildItem -LiteralPath $check,$once,$read -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    $checked+=@(Get-FileHash -LiteralPath $trainRole,$lampRole)
    $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    Assert-GuidedInputs $inputs
    Invoke-TcnLiveStep verify $dotnet @($dll,'--verify')
    $proof=Get-Content -LiteralPath "$evidence\verify.log" -Raw
    foreach($msg in 'PASS UHD','PASS frozen GPU and CPU','PASS 24 clips','PASS confirmed paired save') {
        if(!$proof.Contains($msg)){throw "Missing check $msg"}
    }
    if($proof -match 'READY source=' -or
        [regex]::Matches($proof,'MODEL_EXIT pid=\d+ ack=True forced=False code=0').Count -ne 1 -or
        [regex]::Matches($proof,'TRAINER_EXIT pid=\d+ ack=True forced=False code=0').Count -ne 1){throw 'Incomplete release'}
    $before=(Get-FileHash -LiteralPath "$scratch\generated-tcn\tcn.rpt").Hash
    Invoke-TcnLiveStep cold $dotnet @($dll,'--cold')
    $proof=Get-Content -LiteralPath "$evidence\cold.log" -Raw
    if(!$proof.Contains('PASS cold same ID and 40320 floats') -or $proof -match 'TRAINER|MODEL pid=|READY source=' -or
        (Get-FileHash -LiteralPath "$scratch\generated-tcn\tcn.rpt").Hash -cne $before -or
        @(Get-ChildItem -LiteralPath $evidence -File -Filter '*.png').Count -ne 15){throw 'Cold check'}
    Assert-GuidedCore
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $checked
    Assert-GuidedInputs $frozen
    Get-FileHash -LiteralPath "$evidence\inputs.json","$evidence\check.json","$evidence\processes.jsonl","$evidence\verify.log","$evidence\cold.log" |
        ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
    Write-Output (Get-FileHash -LiteralPath "$evidence\ready.json").Hash
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "Completed preflight build $Task"
