# Original AutoFit r3 free lamps. Build both kits, only the check tree can run offline.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-originallamp-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
Assert-RightpadPathSegment $Task
$repo=$RightpadSourceRoot
$root=Get-RightpadArtifactRoot
$errorsInLauncher=$null
$syntax=[System.Management.Automation.Language.Parser]::ParseFile(
    "$PSScriptRoot\Start-FaceOriginalLamp.ps1",[ref]$null,[ref]$errorsInLauncher)
if ($errorsInLauncher.Count) {throw $errorsInLauncher[0]}
$parts=@($syntax.FindAll({param($x)
    $x -is [System.Management.Automation.Language.StringConstantExpressionAst] -and
    $x.Value -match '^\^RESULT |^ losses=|^ runs=|^ adapt=|^ E='
},$true))
$numbers='RESULT lampMs=60000 starts=2,1 seen=2,1 losses=0,0,0 classes=5,0,0,4,2'+
    ' unclear=0,0,0,0,0,0 runs=2,1 pairs=2,1 blocked='+(@('0')*16 -join ',')+' quick='+(@('0')*20 -join ',')
$numbers+=' adapt=15,10,1,2,3,0,0 E='+(@('0')*21 -join ',')+' F='+(@('0')*21 -join ',')+' denied='+(@('0')*8 -join ',')
if ($parts.Count -ne 5 -or $numbers -cnotmatch ($parts.Value -join '') -or
    $numbers.Replace('adapt=15,10,1','adapt=15,10,2') -cmatch ($parts.Value -join '') -or
    ($numbers+' extra') -cmatch ($parts.Value -join '') -or $numbers.Replace('pairs=','') -cmatch ($parts.Value -join '')) {
    throw 'Lamp aggregate schema'
}
Write-Output 'PASS launcher syntax and fixed-format result'
if ($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) { throw 'Local x64 shell required' }
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) { throw 'New task required' }
$name='Rightpad.Face.OriginalLamp'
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
    "$repo\artifact-root.txt",$spec,$csc,"$PSScriptRoot\Start-FaceOriginalLamp.ps1")
$files+=$refs+$wire+@($pinned.Keys)
[xml]$xml=Get-Content -LiteralPath $spec -Raw
$packages=@($xml.SelectNodes('//PackageReference'))
$original="$repo\windows\Rightpad.Face.AutoFit"
$refsToProjects=@($xml.SelectNodes('//ProjectReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $packages[0].Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//Content') -or
    $refsToProjects.Count -ne 0 -or
    $xml.Project.PropertyGroup.EnableDefaultCompileItems -cne 'false' -or
    $xml.Project.PropertyGroup.EnableDefaultPageItems -cne 'false' -or
    $xml.SelectNodes('//Page').Count -ne 1 -or $xml.SelectSingleNode('//Page').Include -cne '../Rightpad.Face.AutoFit/FitWindow.xaml') {throw 'Unexpected component'}
$links=@(
    'PairWindow.cs',
    'FitRun.cs',
    'FitFrames.cs',
    'FitWindow.xaml.cs',
    'LampStats.cs',
    'NaturalRecovery.cs',
    'SameView.cs',
    'RecoveryChecks.cs',
    'Checks.cs',
    '../Rightpad.Face.Binocular/EyeTile.cs',
    '../Rightpad.Face.GamePair/CurrentB.cs',
    '../Rightpad.Face.GamePair/Protection.cs',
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
$sources=@($links | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})+@("$original\FitWindow.xaml")
# Match the actual r3 inputs, including the WPF page, crop, decoder and CPU.
$r3="$results\20261227-face-autofit-r3\evidence"
$inputs3="$r3\inputs.json"
$built3="$r3\built.json"
if ((Get-FileHash -LiteralPath $inputs3).Hash -cne '6F3E07CB768226331975375F1754F4CED1A8A5E92F3672CB56DAA246E796DF2E' -or
    (Get-FileHash -LiteralPath $built3).Hash -cne 'A95A3C16D2EE9F3678A5FF6982B00952FBD9743CC28497A51EA0049B2CBE6219') {throw 'r3 receipts'}
$legacy=@(Get-Content -LiteralPath $inputs3 -Raw -Encoding UTF8 | ConvertFrom-Json)
$legacyFiles=@("$repo\windows\Rightpad.Face.Compare\FitFrames.cs","$original\FitRun.cs","$original\FitWindow.xaml.cs")
$match=@($sources | Where-Object {$_ -notlike "$project\*" -and $_ -notlike '*\Rightpad.Face.GamePair\*' -and $_ -notlike '*\CpuModel.cs'})
$match+=$legacyFiles+$wire+@($worker)
foreach($src in $match) {
    $row=@($legacy | Where-Object Path -eq $src)
    if ($row.Count -ne 1 -or (Get-FileHash -LiteralPath $src).Hash -cne $row[0].Hash) {throw "Not r3 $src"}
}
Write-Output "PASS AutoFit r3 verified inputs $($match.Count)"
function Assert-OriginalLampBlock([string]$Before,[string]$After,[string]$Start,[string]$End) {
    $a=[IO.File]::ReadAllText($Before).Replace([string][char]13,'')
    $b=[IO.File]::ReadAllText($After).Replace([string][char]13,'')
    $i=$a.IndexOf($Start,[StringComparison]::Ordinal)
    $j=$a.IndexOf($End,$i+1,[StringComparison]::Ordinal)
    if ($i -lt 0 -or $j -le $i -or !$b.Contains($a.Substring($i,$j-$i))) {throw "Original lamp block $Start"}
}
$frames="$project\FitFrames.cs"
Assert-OriginalLampBlock $legacyFiles[0] $frames 'private readonly record struct Anchor' 'private void Lost'
Assert-OriginalLampBlock $legacyFiles[0] $frames 'bool ordered = key.Run' 'if (Running && key.ArrivalUs'
Assert-OriginalLampBlock $legacyFiles[0] $frames 'accepted = key;' '                return;'
Assert-OriginalLampBlock $legacyFiles[0] $frames 'var frames = new Frames' 'internal static Task Stream'
Assert-OriginalLampBlock $legacyFiles[1] "$project\FitRun.cs" 'private bool Stable =>' 'internal Action<TrainingSet'
Assert-OriginalLampBlock $legacyFiles[1] "$project\FitRun.cs" 'if (stable > 0) token++;' 'switch(page)'
Assert-OriginalLampBlock $legacyFiles[2] "$project\FitWindow.xaml.cs" 'bool preview = v.Preview' 'if (v.Running)'
Assert-OriginalLampBlock $legacyFiles[2] "$project\FitWindow.xaml.cs" 'case Stage.Lighting:' 'case Stage.ConfirmSave:'
$files+=@($inputs3,$built3)+$legacyFiles
if (Select-String -LiteralPath ($sources+$wire) -Pattern 'SendInput|SetCursorPos|mouse_event|keybd_event|GetAsyncKeyState|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Clipboard\.|Rightpad\.Receiver') {throw 'Unexpected input or output component'}
if (Select-String -LiteralPath "$project\FitFrames.cs","$project\FitRun.cs","$project\FitWindow.xaml.cs","$project\LampStats.cs","$project\NaturalRecovery.cs","$project\SameView.cs" -Pattern 'BitmapEncoder|File\.|WriteAll|Save\(|Train\(|Vault\.|\.Fit\(') {throw 'Unexpected persistence or training'}
$files+=@($sources | Where-Object { !$pinned.Contains($_) })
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
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''; 'RIGHTPAD_ORIGINALLAMP_ONCE'=''; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
}
function Invoke-OriginalLampStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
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
        Invoke-OriginalLampStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            "-p:RightpadArtifactScope=$Task",'-p:EnableSourceControlManagerQueries=false',"-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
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
        Invoke-OriginalLampStep camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
        $camDigest=@(Get-Content -LiteralPath $built3 -Raw -Encoding UTF8 | ConvertFrom-Json | Where-Object Path -like '*\TinyVideo.exe')
        if ($camDigest.Count -ne 1 -or (Get-FileHash -LiteralPath "$once\TinyVideo.exe").Hash -cne $camDigest[0].Hash) {throw 'Camera not r3'}
        Write-Output 'PASS exact r3 camera executable'
        Assert-GuidedInputs $inputs
        $checked=@(Get-ChildItem -LiteralPath $check,$once -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
        Invoke-OriginalLampStep reject $dotnet @("$check\$name.dll",'--invalid') 64
        Invoke-OriginalLampStep offline $dotnet @("$check\$name.dll",'--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Raw
        if ($proof -notmatch 'PASS isolated original lamp' -or
            $proof -notmatch 'PASS 375000 original lamp frames' -or
            $proof -notmatch 'PASS lamp neutral and interruption audit' -or
            $proof -notmatch 'PASS preview reference, recovery, veto, duplicate and loss protections' -or
            $proof -notmatch 'PASS three-way comparison, 375000 frames, independent release' -or
            $proof -notmatch 'PASS late preview never arms or mutates a confirmed session' -or
            $proof -notmatch 'PASS original preview and tiles' -or
            $proof -notmatch 'PASS lamp timeout, focus, stop, opt-in only' -or
            $proof -notmatch 'PASS one minute drawing with CPU and locator' -or
            $proof -match 'READY source=' -or $proof -match '(?m)^RESULT ' -or
            [regex]::Matches($proof,'MODEL_EXIT pid=\d+ ack=True forced=False code=0').Count -ne 1 -or
            @(Get-ChildItem -LiteralPath $evidence -File -Filter '*.png').Count -ne 6) {throw 'Incomplete lamp fixture'}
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
