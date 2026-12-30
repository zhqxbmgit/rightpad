# 10.9. Build both roles, execute the detached illustration role only.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-continuity-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$repo=$RightpadSourceRoot
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Local x64 shell required'}
Assert-RightpadPathSegment $Task
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)){throw 'Fresh job required'}
$name='Rightpad.Face.LocatorPair'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$ref="$results\20261230-face-portable-r10\evidence\inputs.json"
foreach($p in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$ref){Assert-GuidedPath $p}
if((Get-FileHash $ref).Hash -cne '6A94EBBC8DAF03A46E9304FAD34ADB17C7652146DA00AB6F0EBFA4DBC807CFA2'){throw 'Shared baseline'}
$pins=@{}
foreach($row in @(Get-Content $ref -Encoding utf8 -Raw|ConvertFrom-Json)){$pins[$row.Path]=$row.Hash}
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
if($xml.SelectSingleNode('//Import|//UsingTask|//Content|//Target|//PackageReference|//Reference|//Page|//ProjectReference') -or
   $xml.SelectSingleNode('//EnableDefaultItems').InnerText -cne 'false' -or
   $xml.SelectSingleNode('//EnableDefaultCompileItems').InnerText -cne 'false'){throw 'Unexpected dependency'}
$src=@($xml.SelectNodes('//Compile')|ForEach-Object {
    if($_.Include -ceq '$(PairSources)/Locator.cs'){return}
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.cs|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.cs)$'){throw 'Source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$csc=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$locator="$repo\windows\Rightpad.Face.Demonstration\Locator.cs"
$snippet="$PSScriptRoot\Rightpad.Face.LocatorPair\detect.py"
$fixed=$src+$refs+$wire+@($dotnet,$csc,$locator,$worker,"$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props",
    "$repo\Directory.Build.targets","$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1")
foreach($file in $fixed){
    Assert-GuidedPath $file
    if(!$file.StartsWith("$project\") -and (Get-FileHash -LiteralPath $file).Hash -cne $pins[$file]){
        throw "Unexpected shared source $file"
    }
}
$no='SendInput|SetCursorPos|keybd_event|mouse_event|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|OnnxRuntime|LocalStore|rightpad-personal|Rightpad\.Receiver|\.OpenCurrent\(|torch\.|\.SaveReview\('
if(Select-String -LiteralPath ($src+@($snippet)) -Pattern $no){throw 'Unexpected integration'}
Assert-GuidedCore
$inputs=@(Get-FileHash -LiteralPath (($fixed+@($spec,$ref,$PSCommandPath,$snippet,"$PSScriptRoot\Start-FaceLocatorPair.ps1"))|Sort-Object -Unique))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $folder){throw 'Wrong task root'}
$evidence="$folder\evidence"
$scratch=New-RightpadDirectory "$folder\scratch"
$feed=New-RightpadDirectory "$scratch\empty-feed"
$shared=New-RightpadDirectory "$build\PairSources"
function Set-PairAnchor([string]$Code,[string]$Find,[string]$Replacement) {
    if([regex]::Matches($Code,[regex]::Escape($Find)).Count -ne 1){throw "Unrecognized code anchor $Find"}
    $Code.Replace($Find,$Replacement)
}
# Keep the base receiver, ticket and digest validation. Isolate the
# expanded wire under a different handshake and remove the old Ask method.
$cs=[IO.File]::ReadAllText($locator)
$cs=Set-PairAnchor $cs 'internal sealed class Locator' 'internal sealed partial class Locator'
$cs=Set-PairAnchor $cs 'RBC3' 'RBP9'
$cs=Set-PairAnchor $cs 'cpu=1 locator=1' 'cpu=1 paired=serial'
$from=$cs.IndexOf('    internal async Task<Mesh> Ask(')
$to=$cs.IndexOf('    private async Task Connect(')
if($from -lt 0 -or $to -le $from){throw 'Locator signature'}
[IO.File]::WriteAllText("$shared\Locator.cs",$cs.Remove($from,$to-$from))
$py=[IO.File]::ReadAllText($worker)
$py=Set-PairAnchor $py 'Single-face CPU VIDEO locator.' 'Paired serial CPU VIDEO locator.'
$py=Set-PairAnchor $py 'def load():' 'def load(cap):'
$py=Set-PairAnchor $py 'num_faces=1,' 'num_faces=cap,'
$py=Set-PairAnchor $py 'with load() as task:' 'with load(1) as single, load(2) as multiple:'
$py=Set-PairAnchor $py 'b"RBC3"' 'b"RBP9"'
$from=$py.IndexOf('                began = ticks()')
$to=$py.IndexOf('                c.memset(raw, 0, size)')
if($from -lt 0 -or $to -le $from){throw 'Worker signature'}
$py=$py.Substring(0,$from)+'                compare(single, multiple, image, stamp, num, header, digest, send)
                del image, digest
'+$py.Substring($to)
$marker='def serve(pipe, offline):'
$py=Set-PairAnchor $py $marker ([IO.File]::ReadAllText($snippet)+[char]10+[char]10+$marker)
[IO.File]::WriteAllText("$shared\locator.py",$py)
$inputs+=@(Get-FileHash -LiteralPath "$shared\Locator.cs","$shared\locator.py")
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'
}
function Invoke-PairStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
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
        Write-Output $log
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timeout } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or !$child.HasExited -or $child.ExitCode -notin $Expected) { throw "Failed step $Step" }
    } finally { $child.Dispose() }
}
try {
    $kit=@()
    foreach($kind in 'Check','Live'){
        $target=if($kind -ceq 'Check'){'check'}else{'once'}
        $dest=New-RightpadDirectory "$folder\candidate\$target"
        Invoke-PairStep "build-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            '-t:Rebuild','-p:UseSharedCompilation=false','-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',
            "-p:RestoreSources=$feed",'-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
            "-p:RightpadArtifactScope=$Task","-p:PairRole=$kind","-p:PairSources=$shared")
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        foreach($leaf in "$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json"){
            [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
            $kit+=Get-FileHash -LiteralPath "$dest\$leaf"
        }
        $deps=Get-Content "$dest\$name.deps.json" -Raw |ConvertFrom-Json -AsHashtable
        if ($deps.libraries.Count -ne 1 -or !$deps.libraries.Contains("$name/1.0.0")){throw 'Unexpected dependency'}
        [IO.File]::Copy("$shared\locator.py","$dest\locator.py",$false)
        $kit+=Get-FileHash -LiteralPath "$dest\locator.py"
        if($kind -ceq 'Live'){
            $once=$dest
        Invoke-PairStep camera-build $dotnet (@($csc,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
            '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
            '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs | ForEach-Object {"/r:$_"})+$wire)
            $kit+=Get-FileHash -LiteralPath "$dest\TinyVideo.exe"
            if($kit[-1].Hash -cne '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Camera adapter'}
        }
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        $code=[Text.Encoding]::ASCII.GetString($bytes)
        $strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
        if($code -match $no -or $strings -match 'rightpad-personal' -or
            ($kind -ceq 'Check' -and ($code -notmatch 'DrawnFace' -or $code -match 'CaptureError|TinyVideo')) -or
            ($kind -ceq 'Live' -and ($code -cmatch 'DrawnFace|PngBitmapEncoder|Snapshot|GenerateFixture' -or $strings -notmatch 'TinyVideo.exe'))){throw "Incorrect build $kind"}
    }
    $kit|ConvertTo-Json|Set-Content -LiteralPath "$evidence\kits.json" -Encoding utf8
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $inputs
    $app="$folder\candidate\check\$name.exe"
    Invoke-PairStep reject $app @('--compare') 64
    Invoke-PairStep offline $app @('--verify')
    $proof=Get-Content -LiteralPath "$evidence\offline.log" -Encoding utf8 -Raw
    foreach($result in 'UHD slot','switched caps','paired VIDEO','30 seconds','voluntary stop'){
        if($proof -notmatch ("(?m)^PASS "+$result)){throw "Missing verification $result"}
    }
    $workers=[regex]::Matches($proof,'(?m)^MODEL pid=([0-9]+) cpu=1 paired=serial\r?$')
    if($workers.Count -ne 3 -or (Test-Path "$evidence\claimed")){throw 'Unexpected role'}
    foreach($match in $workers){
        if(!$proof.Contains("MODEL_EXIT pid=$($match.Groups[1].Value) ack=True forced=False code=0")){throw 'Worker exit'}
    }
    Assert-GuidedCore
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $inputs
    Set-Content "$evidence\passed" -Value 'PAIR-10.9' -Encoding utf8
} finally {
    Get-ChildItem -LiteralPath $evidence -File|Get-FileHash|ConvertTo-Json|Set-Content "$folder\proof.json" -Encoding utf8
}
Write-Output "PASS $Task evidence $((Get-FileHash -LiteralPath "$folder\proof.json").Hash)"
