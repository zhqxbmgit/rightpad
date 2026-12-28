# Eye trial. Build both kits, only the check tree can run offline.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-eyetrial-r[1-9][0-9]*$')][string]$Task)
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
$name='Rightpad.Face.EyeTrial'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$drawn="$results\20261227-face-binocular-r10\candidate"
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$feed,$drawn) { Assert-GuidedPath $path }
$pinned=[ordered]@{
    # PersonalFit decisions and free-light latch from the accepted AutoFit r3 build.
    "$repo\windows\Rightpad.Face.PersonalFit\Signals.cs"='C50EC54A0D065EF586292D09C4C791D7529567F3A4CAC1B5DB666DECA3F220A5'
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    $worker='C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB'
    "$drawn\synthetic.onnx"='2B203C530557AE716DB08C1E4782A8A626904E61229BE9B29580CF22B543B427'
    "$drawn\model.json"='727C46FDD9D578CBA58C9935F1D172A01F6EBB1993D4A89C936874E2C3743AA0'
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
$csc=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$files=@($PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\global.json",
    "$repo\artifact-root.txt",$spec,$csc,"$PSScriptRoot\Start-FaceEyeTrial.ps1")
$files+=$refs+$wire+@($pinned.Keys)
[xml]$xml=Get-Content -LiteralPath $spec -Raw
$packages=@($xml.SelectNodes('//PackageReference'))
$core="$repo\windows\Rightpad.Face.Core"
$shared="$repo\windows\Rightpad.Face.EyeActions"
$refsToProjects=@($xml.SelectNodes('//ProjectReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $packages[0].Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//Content') -or
    $refsToProjects.Count -ne 1 -or $refsToProjects[0].Include -cne '../Rightpad.Face.Core/Rightpad.Face.Core.csproj' -or
    $xml.Project.PropertyGroup.EnableDefaultCompileItems -cne 'false' -or
    $xml.Project.PropertyGroup.EnableDefaultPageItems -cne 'false' -or
    $xml.SelectNodes('//Page').Count -ne 1 -or $xml.SelectSingleNode('//Page').Include -cne '../Rightpad.Face.EyeActions/Panel.xaml') {throw 'Unexpected component'}
$links=@(
    'PairWindow.cs',
    'Panel.Live.cs',
    'Session.Compare.cs',
    'FourWays.cs',
    'Panel.Guide.cs',
    'FourChecks.cs',
    'FreeStudy.cs',
    'Panel.Free.cs',
    'FreeChecks.cs',
    'TrialChecks.cs',
    '../Rightpad.Face.EyeActions/Actions.cs',
    '../Rightpad.Face.EyeActions/Bindings.cs',
    '../Rightpad.Face.EyeActions/Session.cs',
    '../Rightpad.Face.EyeActions/Panel.cs',
    '../Rightpad.Face.EyeActions/Panel.Editor.cs',
    '../Rightpad.Face.EyeActions/Panel.Layout.cs',
    '../Rightpad.Face.Validation/KeyDirectory.cs',
    '../Rightpad.Face.Manager/DeadlineWake.cs',
    'Vision.cs',
    '../Rightpad.Face.GamePair/CurrentB.cs',
    '../Rightpad.Face.GamePair/Protection.cs',
    '../Rightpad.Face.LoadStudy/FixtureBoundary.cs',
    '../Rightpad.Face.Binocular/EyeCrop.cs',
    '../Rightpad.Face.Binocular/Contract.cs',
    '../Rightpad.Face.Binocular/CpuModel.cs',
    '../Rightpad.Face.Binocular/Lamps.cs',
    '../Rightpad.Face.Binocular/Segments.cs',
    '../Rightpad.Face.Demonstration/FrameBridge.cs',
    '../Rightpad.Face.Demonstration/Locator.cs',
    '../Rightpad.Face.Demonstration/EyeAlignment.cs',
    '../Rightpad.Face.Demonstration/DrawnFace.cs',
    '../Rightpad.Face.Manager/LocalWorker.cs',
    '../Rightpad.Face.Camera/Program.cs',
    '../Rightpad.Face.Camera/Finder.cs',
    '../Rightpad.Face.Camera/VideoRotation.cs',
    '../Rightpad.Face.Natural/UhdSlots.cs',
    '../Rightpad.Face.ExposureStudy/Bridge.cs',
    '../Rightpad.Face.ExposureStudy/Readings.cs',
    '../Rightpad.Face.ExposureStudy/ExposureReader.cs',
    '../Rightpad.Face.PersonalFit/Signals.cs',
    '../Rightpad.Face.PersonalFit/PersonalModel.cs')
if (Compare-Object $links @($xml.SelectNodes('//Compile') | ForEach-Object Include) -CaseSensitive) {throw 'Source list'}
[xml]$other=Get-Content -LiteralPath "$core\Rightpad.Face.Core.csproj" -Raw
$common=@('ExampleObservation.cs','ExampleSession.cs','ExampleSession.Facts.cs','ExampleSession.Safety.cs','ExampleSession.Trial.cs',
    'FaceEvaluator.cs','FaceEvaluator.Safety.cs','FacePlan.cs','SimulatedInputs.cs')
if ($other.SelectSingleNode('//ItemGroup|//Import|//Target|//UsingTask') -or
    (Compare-Object $common @(Get-ChildItem -LiteralPath $core -File -Filter *.cs | ForEach-Object Name) -CaseSensitive)) {throw 'Unexpected shared source'}
$sources=@($links | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})+@($common | ForEach-Object {"$core\$_"})+@("$shared\Panel.xaml")
if (Select-String -LiteralPath ($sources+$wire) -Pattern 'SendInput|SetCursorPos|mouse_event|keybd_event|GetAsyncKeyState|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Clipboard\.|Rightpad\.Receiver') {throw 'Unexpected input or output component'}
if (Select-String -LiteralPath "$project\Panel.Live.cs","$project\Vision.cs","$project\Session.Compare.cs","$project\FourWays.cs","$project\Panel.Guide.cs","$project\FreeStudy.cs","$project\Panel.Free.cs" -Pattern 'BitmapEncoder|File\.|WriteAll|Save\(|Train\(') {throw 'Unexpected media persistence'}
$files+=@("$core\Rightpad.Face.Core.csproj")+@($sources | Where-Object { !$pinned.Contains($_) })
$inputs=@(Get-FileHash -LiteralPath $files)
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$once=New-RightpadDirectory "$folder\candidate\once"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''; 'RIGHTPAD_EYETRIAL_ONCE'=''; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
}
function Invoke-EyeTrialStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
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
        Invoke-EyeTrialStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            "-p:RightpadArtifactScope=$Task",'-p:EnableSourceControlManagerQueries=false',"-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
            '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        $managed=@("Rightpad.Face.Core.dll","$name.dll","$name.deps.json","$name.runtimeconfig.json",
            'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
        foreach ($dir in $check,$once) {
            foreach ($leaf in $managed) { [IO.File]::Copy("$bin\$leaf","$dir\$leaf",$false) }
            [IO.File]::Copy($worker,"$dir\locator.py",$false)
        }
        [IO.File]::Copy("$drawn\model.json","$check\model.json",$false)
        [IO.File]::Copy("$drawn\synthetic.onnx","$check\synthetic.onnx",$false)
        Invoke-EyeTrialStep camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
        Assert-GuidedInputs $inputs
        $checked=@(Get-ChildItem -LiteralPath $check,$once -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
        Invoke-EyeTrialStep reject $dotnet @("$check\$name.dll",'--invalid') 64
        Invoke-EyeTrialStep offline $dotnet @("$check\$name.dll",'--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Raw
        if ($proof -notmatch 'PASS isolated trial' -or $proof -notmatch 'PASS live handoff' -or
            $proof -notmatch 'PASS four rules, 375000 A frame checks' -or
            $proof -notmatch 'PASS 13 prompted intervals' -or
            $proof -notmatch 'PASS free sequences, both switches' -or
            $proof -notmatch 'PASS free panel, interruption' -or
            $proof -notmatch 'PASS end-to-end free drawing' -or
            $proof -notmatch 'PASS free-light default taps, both sides, 6 frame intervals' -or
            $proof -notmatch 'PASS same-frame comparison, gap and expiry, confirmation, no replay, stop, private totals' -or
            $proof -match 'READY source=' -or $proof -match '(?m)^RESULT ' -or
            [regex]::Matches($proof,'MODEL_EXIT pid=\d+ ack=True forced=False code=0').Count -ne 3 -or
            @(Get-ChildItem -LiteralPath $evidence -File -Filter '*.png').Count -ne 12) {throw 'Incomplete trial fixture'}
        Assert-GuidedInputs $checked
        Assert-GuidedCore
        Get-FileHash -LiteralPath "$evidence\check.json","$evidence\inputs.json","$evidence\offline.log" |
            ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
        Write-Output (Get-FileHash -LiteralPath "$evidence\ready.json").Hash
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "Completed local preflight $Task"
