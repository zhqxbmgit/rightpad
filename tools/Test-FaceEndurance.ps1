# Independent 30 minute background validation. Compile only the hardware path.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-endurance-r[1-9][0-9]*$')][string]$Task)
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
$name='Rightpad.Face.Endurance'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$drawn="$results\20261227-face-binocular-r10\candidate"
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$feed,$drawn) { Assert-GuidedPath $path }
$pinned=[ordered]@{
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
    "$repo\artifact-root.txt",$spec,$csc,"$PSScriptRoot\Start-FaceEndurance.ps1",
    "$repo\windows\Rightpad.Face.Camera\Program.cs")
$files+=$refs+$wire+@($pinned.Keys)
[xml]$xml=Get-Content -LiteralPath $spec -Raw
$packages=@($xml.SelectNodes('//PackageReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $packages[0].Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//ProjectReference|//Content') -or
    $xml.Project.PropertyGroup.EnableDefaultCompileItems -cne 'false') {throw 'Unexpected component'}
$links=@(
    'PairWindow.cs','Session.cs','Vision.cs',
    '../Rightpad.Face.GamePair/CurrentB.cs','../Rightpad.Face.GamePair/Protection.cs',
    '../Rightpad.Face.LoadStudy/Round.cs',
    '../Rightpad.Face.LoadStudy/Metrics.cs','../Rightpad.Face.LoadStudy/Resources.cs','../Rightpad.Face.Binocular/EyeCrop.cs',
    '../Rightpad.Face.Binocular/Contract.cs','../Rightpad.Face.Binocular/CpuModel.cs','../Rightpad.Face.Binocular/Lamps.cs',
    '../Rightpad.Face.Binocular/Segments.cs','../Rightpad.Face.Demonstration/FrameBridge.cs','../Rightpad.Face.Demonstration/Locator.cs',
    '../Rightpad.Face.Demonstration/EyeAlignment.cs','../Rightpad.Face.Demonstration/DrawnFace.cs','../Rightpad.Face.Manager/LocalWorker.cs',
    '$(EnduranceSources)/Program.cs','../Rightpad.Face.Camera/Finder.cs','../Rightpad.Face.Camera/VideoRotation.cs',
    '../Rightpad.Face.Natural/UhdSlots.cs','../Rightpad.Face.ExposureStudy/Bridge.cs','../Rightpad.Face.ExposureStudy/Readings.cs',
    '../Rightpad.Face.ExposureStudy/ExposureReader.cs','../Rightpad.Face.PersonalFit/Signals.cs','../Rightpad.Face.PersonalFit/PersonalModel.cs',
    '../Rightpad.Face.LoadStudy/FixtureBoundary.cs')
if (Compare-Object $links @($xml.SelectNodes('//Compile') | ForEach-Object Include) -CaseSensitive) {throw 'Source list'}
$files+=@($links | Where-Object {$_ -notlike '*/Program.cs'} | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})
$inputs=@(Get-FileHash -LiteralPath $files)
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$once=New-RightpadDirectory "$folder\candidate\once"
$generated=New-RightpadDirectory "$build\EnduranceSources"
# Never extend time limits in any other project or existing kit.
function New-LongCaptureSource([string]$InputFile,[string]$Digest,[string]$Needle,[string]$Replacement) {
    $bytes=[IO.File]::ReadAllBytes($InputFile)
    if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($bytes)) -cne $Digest) {throw 'Unexpected capture source'}
    $code=[Text.UTF8Encoding]::new($false,$true).GetString($bytes)
    if ($code.IndexOf($Needle) -lt 0 -or $code.IndexOf($Needle) -ne $code.LastIndexOf($Needle)) {throw 'Unexpected deadline'}
    [IO.File]::WriteAllText("$generated\$([IO.Path]::GetFileName($InputFile))",$code.Replace($Needle,$Replacement))
}
New-LongCaptureSource "$repo\windows\Rightpad.Face.Camera\Program.cs" 'B040356D9210C69DBAE52ACEB72B8A66C337940678044DD7629103D6339A7B3B' 'TailCaptureLimit=360;' 'TailCaptureLimit=1850;'
New-LongCaptureSource "$camera\TinyVideo.cs" '836CA029B26FDE3C0ABE7242E487CB52D02A21B3B6DA8EFEB04F31F653409178' 'tail ? 380 :' 'mode=="TailUhd60" ? 1870 : tail ? 380 :'
$wire[-1]="$generated\TinyVideo.cs"
$inputs+=@(Get-FileHash -LiteralPath "$generated\Program.cs","$generated\TinyVideo.cs")
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''; 'RIGHTPAD_ENDURANCE_ONCE'=''; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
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
        Invoke-EnduranceStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            "-p:RightpadArtifactScope=$Task","-p:EnduranceSources=$generated","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
            '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        $managed=@("$name.dll","$name.deps.json","$name.runtimeconfig.json",
            'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
        foreach ($dir in $check,$once) {
            foreach ($leaf in $managed) { [IO.File]::Copy("$bin\$leaf","$dir\$leaf",$false) }
            [IO.File]::Copy($worker,"$dir\locator.py",$false)
        }
        [IO.File]::Copy("$drawn\model.json","$check\model.json",$false)
        [IO.File]::Copy("$drawn\synthetic.onnx","$check\synthetic.onnx",$false)
        Invoke-EnduranceStep camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
        Assert-GuidedInputs $inputs
        $checked=@(Get-ChildItem -LiteralPath $check,$once -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
        Invoke-EnduranceStep reject $dotnet @("$check\$name.dll",'--invalid') 64
        Invoke-EnduranceStep offline $dotnet @("$check\$name.dll",'--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Raw
        if ($proof -notmatch 'PASS virtual 1800s' -or $proof -match 'READY source=' -or
            [regex]::Matches($proof,'MODEL_EXIT pid=\d+ ack=True forced=False code=0').Count -ne 3 -or
            [regex]::Matches($proof,'(?m)^RESULT ').Count -ne 0) {throw 'No clean fixture release'}
        $virtual=($proof -split '\r?\n' | Where-Object {$_ -clike 'VIRTUAL RESULT *'}).Substring(8)
        if ($virtual -cnotmatch '^RESULT seconds=1800 processed=\d{1,6}(?:,\d{1,6}){5} usable=\d{1,6}(?:,\d{1,6}){5} stale=\d{1,7} age95=(?:NA|\d{1,3}\.\d) pauses=\d{1,7} gap=\d{1,6}\.\d cores=\d{1,3}\.\d{3} private=\d{1,7}\.\d(?:,\d{1,7}\.\d){2},-?\d{1,7}\.\d checkpoints=\d{1,7}\.\d(?:,\d{1,7}\.\d){5} handles=\d{1,8}(?:,\d{1,8}){2} advice=(Coverage|Review|Complete)$') {throw 'Unexpected numeric format'}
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
