# Deliberately no launch, model-library, camera, device or network entry point.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-tcn-r[1-9][0-9]*$')][string]$Task,
      [switch]$Development,[switch]$LearnOnly)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
Assert-RightpadPathSegment $Task
$repo=$RightpadSourceRoot
$root=Get-RightpadArtifactRoot
if ($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess -or
    ($LearnOnly -and !$Development)) { throw 'Offline check required' }
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'New task required'}
$name='Rightpad.Face.Tcn'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$trainer="$PSScriptRoot\$name"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$envRoot="$results\20261227-face-binocular-env-r1"
$feed="$envRoot\feed"
$basePython='C:\Users\zhq\AppData\Local\Programs\Python\Python314'
$python="$basePython\python.exe"
foreach($p in $root,$results,"$root\builds","$root\builds\windows",$envRoot,$feed,$trainer) {Assert-GuidedPath $p}
$pinned=[ordered]@{
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    $python='03168C01B7B7491423350E82C26FEE71F35B43694D1319D3C668BDA6903A0C38'
    "$basePython\python314.dll"='FDE89CDB5C2D08AE65DE7EF4ABCA1876C93BA3796002F5AC0BF7E4D4F5A94DA0'
    "$envRoot\evidence\ready.json"='B22BC86BBD564CA9E221129B3EA09E1768481A062DF6423F8E9D5BCC429A7125'
    "$repo\windows\Rightpad.Face.PersonalFit\Signals.cs"='C50EC54A0D065EF586292D09C4C791D7529567F3A4CAC1B5DB666DECA3F220A5'
    "$repo\windows\Rightpad.Face.AutoFit\FitWindow.xaml"='BA8CCEB42CC11540BAC97FB6C5D94D4569A3FE5832AEF5FDCB532AF7F7F0D4E3'
    "$repo\windows\Rightpad.Face.Binocular\EyeTile.cs"='EF67E7F0CD546E176B6A73647E49667E377007939114C2D370A07728FF2CBE9E'
    "$repo\windows\Rightpad.Face.Binocular\Contract.cs"='8141BA6D7DC644DA3B346B6E7AF7A6A1A74AA18130929880CCD04ACEB62C5FAB'
    "$repo\windows\Rightpad.Face.Binocular\EyeCrop.cs"='859ECA36DABB15DC3216A097215E71E2EB2124EC4700F61FBF09EA4DDEDAE7D6'
    "$repo\windows\Rightpad.Face.Binocular\Lamps.cs"='75F1F6B3B4EE02D68D9E4B893922C2779ECD1888976B7089FDFB6EC720DDACAF'
    "$repo\windows\Rightpad.Face.Binocular\Segments.cs"='90E6AD5C1B2C775713C0E51F40FA35FAF712E084336D8484DCF02A97895BEC2F'
}
foreach ($entry in $pinned.GetEnumerator()) {
    Assert-GuidedPath $entry.Key
    if ((Get-FileHash -LiteralPath $entry.Key).Hash -cne $entry.Value) {throw "Unexpected baseline $($entry.Key)"}
}
$frozen=@(Get-Content -LiteralPath "$envRoot\evidence\ready.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $frozen
$files=@($PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\global.json",
    "$repo\artifact-root.txt","$trainer\patterns.py","$trainer\fixture.py","$trainer\pilot.py","$trainer\model.py",
    "$trainer\alignment.py")+@($pinned.Keys)
if (!$LearnOnly) {
    Assert-GuidedPath $project
    [xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
    $links=@($xml.SelectNodes('//Compile|//Page')|ForEach-Object Include)
    $packages=@($xml.SelectNodes('//PackageReference'))
    if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
        $packages[0].Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//ProjectReference|//Import|//Reference|//UsingTask|//Target|//Content') -or
        $xml.Project.PropertyGroup.EnableDefaultCompileItems -cne 'false' -or
        $xml.Project.PropertyGroup.EnableDefaultPageItems -cne 'false') {throw 'Project contract'}
    $src=@($links | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})
    $shared=@($pinned.Keys | Where-Object {$_ -like "$repo\windows\*"})
    if (Compare-Object $shared @($src|Where-Object {$_ -notlike "$project\*"}) -CaseSensitive) {throw 'Shared contract'}
    if (Select-String -LiteralPath $src -Pattern 'SendInput|SetCursorPos|keybd_event|mouse_event|SetWindowsHookEx|GetAsyncKeyState|VirtualHid|ViGEm|UdpClient|HttpClient|Clipboard\.|Rightpad\.Receiver|CurrentB\.|LocalApplicationData|Vault\.|VideoCapture|MediaCapture|Rightpad.Face.Camera|Process\.Start') {throw 'Unexpected dependency'}
    $files+=@($spec)+@($src|Where-Object {$_ -like "$project\*"})
}
$inputs=@(Get-FileHash -LiteralPath $files)
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Task root'}
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
}
function Invoke-TcnStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$(if($Step -like "learning*"){$scratch}else{$repo})
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    foreach ($key in $envs.Keys) { $info.Environment[$key]=$envs[$key] }
    foreach ($arg in $Arguments) { $info.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit($(if($Step -in "offline","learning"){200000}else{80000}))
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
    $mode=if($Development){'--development'}else{'--heldout'}
    Invoke-TcnStep learning-reject $python @('-I','-B','-S',"$trainer\fixture.py",'--unknown') 64
    Invoke-TcnStep learning $python @('-I','-B','-S',"$trainer\fixture.py",$mode)
    $measure=Get-Content -LiteralPath "$evidence\learning.json" -Raw -Encoding utf8|ConvertFrom-Json
    foreach ($key in 'image','time','drawings','guideimage','guidetime','guidedrawings'){
        $ext=if($key -like '*drawings'){'bin'}else{'onnx'}
        if ((Get-FileHash -LiteralPath "$check\$key.$ext").Hash -cne $measure."$($key)Digest"){throw 'Graph or test sequence changed'}
    }
    if($LearnOnly){Write-Output 'PASS fixture learning only';return}
    Invoke-TcnStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        "-p:RightpadArtifactScope=$Task",'-p:EnableSourceControlManagerQueries=false',"-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
        '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
    $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
    $managed=@("$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
    foreach($leaf in $managed){[IO.File]::Copy("$bin\$leaf","$check\$leaf",$false)}
    $checked=@(Get-ChildItem -LiteralPath $check -File|ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    $checked|ConvertTo-Json|Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    Invoke-TcnStep reject $dotnet @("$check\$name.dll",'--panel') 64
    Invoke-TcnStep offline $dotnet @("$check\$name.dll",'--verify')
    $log=Get-Content -LiteralPath "$evidence\offline.log" -Raw
    $need=@('PASS graph envelope, role and CPU contract','PASS 1031250 phase steps','PASS guided 24 whole clips',
        'Guided pilot CPU agreement 1152 frames','PASS original free lamps','PASS 18 interruption',
        'PASS direction and CPU agreement 4860 frames','PASS isolated causal fixtures')
    if(!$Development){$need+=@('heldout=True','PASS independent CPU agreement 4800 frames','PASS 60s real clock CPU drawing replay')}
    foreach($record in $need){if(!$log.Contains($record)){throw "Missing verification $record"}}
    if($log -match '(?m)^(RESULT |TCN1 )' -or $measure.holdout -eq [bool]$Development -or
       @(Get-ChildItem -LiteralPath $evidence -File -Filter '*.png').Count -ne 6){throw 'Incomplete validation'}
    Assert-GuidedInputs $checked
} finally {
    Get-ChildItem -LiteralPath $evidence -File|ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json|Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $frozen
}
Write-Output "Completed offline check $Task"
