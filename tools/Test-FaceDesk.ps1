# Stage 13.1. Build both no-camera applications. Run only the generated-data variant.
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
$name='Rightpad.Face.Desk'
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
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$prior,$long,$feed,$generated,$copies){
    Assert-GuidedPath $path
}
if((Get-FileHash $prior).Hash -cne '8010488C6F6AA57A35EB45086FFD1B5E6F26F70D73A62B21095C2A37308B3511' -or
   (Get-FileHash $long).Hash -cne '3ED2CA4CF88A647428F9D0453830FF70B2976CFD6EFE4D4DF322FDA75A4AFC26'){throw 'Changed baseline'}
$pins=@{}
foreach($manifest in $prior,$long){
    foreach($row in @(Get-Content -LiteralPath $manifest -Raw -Encoding utf8|ConvertFrom-Json)){
        $pins[$row.Path]=$row.Hash
    }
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
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.(?:cs|xaml)|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.(?:cs|xaml))$'){throw 'Source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$sources+=@(Get-ChildItem -LiteralPath "$repo\windows\Rightpad.Face.Core" -File|Where-Object Extension -in '.cs','.csproj'|ForEach-Object FullName)
if(Select-String -LiteralPath $sources -Pattern 'SendInput|mouse_event|keybd_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|\.OpenCurrent\(|\.LoadClip\(|\.AddModel\(|\.SaveCheckedTcn\(|\.SaveReview\(|\.PreviewChange\(|TinyVideo|MediaCapture|FrameBridge|locator\.py'){throw 'Unexpected integration'}
$models=@()
foreach($type in 'only','onset'){
    $id=if($type -ceq 'only'){'6ae8b87202a644e890f584a5375c0614'}else{'e4d1807bde0948cda76270981de1002b'}
    $dir="$copies\$type\models\tcn"
    foreach($parent in "$copies\$type","$copies\$type\models",$dir,"$dir\$id"){Assert-GuidedPath $parent}
    $models+=@("$dir\current.json","$dir\$id\model.json","$dir\$id\weights.rpm")
}
$packages=@($pins.Keys|Where-Object { $_.StartsWith("$feed\") -and $_.EndsWith('.nupkg') })
if($packages.Count -ne 4){throw 'Incomplete feed'}
$fixed=@($dotnet,"$fixture\Rightpad.Face.Portable.dll","$library\Rightpad.Face.Portable.dll")+$models+$packages
foreach($file in ($fixed+$sources)){
    if($file.StartsWith("$project\")){continue}
    Assert-GuidedPath $file
    if((Get-FileHash -LiteralPath $file).Hash -cne $pins[$file]){throw "Baseline mismatch $file"}
}
foreach($model in $models){
    if($model.EndsWith('.json') -and (Get-Content -LiteralPath $model -Raw |ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'No personal data'}
}
$inputs=@(Get-FileHash -LiteralPath ($fixed+$sources+@($prior,$long,$PSCommandPath,$spec,
    "$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props","$repo\Directory.Build.targets",
    "$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\Invoke-Development.ps1")))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $job){throw 'Task root'}
$ev="$job\evidence"
$scratch=New-RightpadDirectory "$job\scratch"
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
        $timeout=!$p.WaitForExit(90000)
        if($timeout){$p.Kill($true);$p.WaitForExit()}
        $log=$out.GetAwaiter().GetResult()+$err.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$ev\$Stage.log",$log)
        Write-Output "$Stage $log"
        [ordered]@{Step=$Stage;Pid=$p.Id;Code=$p.ExitCode;Exited=$p.HasExited;TimedOut=$timeout;
            EndUtc=$p.ExitTime.ToUniversalTime()} |ConvertTo-Json -Compress| Add-Content -LiteralPath "$ev\processes.jsonl" -Encoding utf8
        if($timeout -or !$p.HasExited -or $p.ExitCode -ne $Expected){throw "Failed $Stage"}
    } finally {$p.Dispose()}
}
try {
    $kit=@()
    foreach($kind in 'Check','Local'){
        $source=if($kind -ceq 'Check'){$fixture}else{$library}
        $target=if($kind -ceq 'Check'){'Verify'}else{'Local'}
        $dest=New-RightpadDirectory "$job\candidate\$target"
        Invoke-DeskCheck "build-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            '-t:Rebuild','-p:UseSharedCompilation=false','-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',
            "-p:RestoreSources=$feed",'-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
            "-p:RightpadArtifactScope=$Task","-p:DeskBuild=$kind","-p:PortableFolder=$source")
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        foreach($leaf in "$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Portable.dll',
            'Rightpad.Face.Core.dll','Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll'){
            [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
            $kit+=Get-FileHash -LiteralPath "$dest\$leaf"
        }
        if((Get-FileHash "$dest\Rightpad.Face.Portable.dll").Hash -cne $pins["$source\Rightpad.Face.Portable.dll"] -or
           (Get-FileHash "$dest\onnxruntime.dll").Hash -cne '348C3D29D6995EEE37E3451825EADDB7EA7400BE3AFDA6CA2286B12BC775F042'){throw 'Dependency mismatch'}
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        $code=[Text.Encoding]::ASCII.GetString($bytes)
        $strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
        if($code -match 'Rightpad.Face.Camera|TinyVideo|Mediacapture|FrameBridge|SendInput|Rightpad.Receiver' -or
            $code -notmatch 'OpenTcnStream' -or
            ($kind -ceq 'Check' -and ($code -notmatch 'Generated' -or $strings -match 'rightpad-personal')) -or
            ($kind -ceq 'Local' -and ($code -match 'LocalStore.Generated|TestPanel|Snapshot' -or $strings -notmatch 'rightpad-personal'))){throw 'Incorrect build'}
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
    Invoke-DeskCheck 'refuse' $app @('--panel') 64
    $one=[Threading.Mutex]::new($false,"Local\Rightpad.Face.Desk.Check.$Task")
    try{
        if(!$one.WaitOne(0)){throw 'Check in use'}
        try{Invoke-DeskCheck 'busy' $app @('--busy') 65}finally{$one.ReleaseMutex()}
    } finally {$one.Dispose()}
    foreach($stage in 'first','reopen','verify'){
        Invoke-DeskCheck $stage $app @("--$stage")
        if(!(Select-String -LiteralPath "$ev\$stage.log" -Pattern '^PASS ')){throw "Missing report $stage"}
    }
    if(@(Get-ChildItem -LiteralPath $ev -Filter '*.png').Count -ne 12 -or
        !(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS detached dispatcher') -or
        (Test-Path -LiteralPath "$scratch\desk") -or @(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File).Count -ne 6){throw 'Incomplete verification'}
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $data
    Assert-GuidedInputs $inputs
    Write-Output 'PASS two no-camera builds, constructed apphost only, no personal access, standalone restart'
} finally {
    Get-ChildItem -LiteralPath $ev -File | Get-FileHash | ConvertTo-Json | Set-Content "$job\proof.json" -Encoding utf8
}
