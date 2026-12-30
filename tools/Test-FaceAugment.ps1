# Step 10.2. Build both roles, execute only the generated verification role.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$repo=$RightpadSourceRoot
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
. "$PSScriptRoot\Rightpad.Face.Augment\Prepare.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
   $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Local x64 shell required'}
Assert-RightpadPathSegment $Task
$results="$root\test-results"
$job="$results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $job) -or (Test-Path -LiteralPath $build)){throw 'Fresh job required'}
$name='Rightpad.Face.Augment'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$generated="$results\20261229-face-portable-r30"
$fixture="$generated\candidate\Verify"
$copies="$generated\scratch\copies"
$library="$root\builds\windows\20261229-face-portable-r29\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$ref="$results\20261229-face-portable-r73\evidence\inputs.json"
Assert-GuidedPath $ref
if((Get-FileHash $ref).Hash -cne '170C5E773F45CAAE91CBDDC6B5E2DB6D3C351ED7D3CF036B45D890F08919A72A'){throw 'Probe baseline'}
$onset="$results\20261229-face-onset-r1\evidence\inputs.json"
Assert-GuidedPath $onset
if((Get-FileHash $onset).Hash -cne 'B35FE6F14A400BCFE9E297DD33C1A8BA3D442501BE36F5956DE30126D1D9F6C0'){throw 'Onset baseline'}
$pins=@{}
foreach($manifest in $onset,$ref){
    foreach($row in @(Get-Content -LiteralPath $manifest -Raw -Encoding utf8|ConvertFrom-Json)){
        $pins[$row.Path]=$row.Hash
    }
}
$python='C:\Users\zhq\AppData\Local\Programs\Python\Python314'
$gpu="$PSScriptRoot\Rightpad.Face.Augment"
$worker="$PSScriptRoot\Rightpad.Face.TcnTrial"
$helpers=@("$PSScriptRoot\Rightpad.Face.Tcn\model.py","$PSScriptRoot\Rightpad.Face.Tcn\alignment.py",
    "$worker\selection.py","$PSScriptRoot\Rightpad.Face.Ease\scale.py")
$training=@("$worker\teach.py","$repo\windows\Rightpad.Face.TcnLibrary\Teach.cs","$python\python.exe","$python\python314.dll",
    "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1","$results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin")+$helpers
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$feed,$generated,$copies){
    Assert-GuidedPath $path
}
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
if($xml.SelectSingleNode('//Import|//UsingTask|//Content|//Target') -or
    $xml.SelectSingleNode('//EnableDefaultItems').InnerText -cne 'false' -or
    $xml.SelectSingleNode('//EnableDefaultCompileItems').InnerText -cne 'false' -or
    $xml.SelectNodes('//ProjectReference|//Reference|//PackageReference|//FrameworkReference').Count -ne 3 -or
    $xml.SelectSingleNode('//FrameworkReference').Include -cne 'Microsoft.WindowsDesktop.App.WPF' -or
    $xml.SelectSingleNode('//Reference').Include -cne 'Rightpad.Face.Portable' -or
    $xml.SelectSingleNode('//PackageReference').Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $xml.SelectSingleNode('//PackageReference').Version -cne '[1.32.0]'){throw 'Unexpected dependency'}
$sources=@($xml.SelectNodes('//Compile|//Page') | ForEach-Object {
    if($_.Include -ceq '$(AugmentSources)/Teach.cs'){return}
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.(?:cs|xaml)|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.(?:cs|xaml))$'){throw 'Source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
if(Select-String -LiteralPath $sources -Pattern 'SendInput|mouse_event|keybd_event|SetCursorPos|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|OpenTcnStream|\.WriteExport\(|\.OpenVersion\(|\.SaveCheckedTcn\(|\.SaveReview\(|\.PreviewChange\(|\.Sessions\(|\.Reviews\(|InspectAll|ReadReview|TinyVideo|Rightpad\.Face\.Camera'){throw 'Unexpected dependency'}
$dir="$copies\onset\models\tcn"
$id='e4d1807bde0948cda76270981de1002b'
foreach($parent in "$copies\onset","$copies\onset\models",$dir,"$dir\$id"){Assert-GuidedPath $parent}
$models=@("$dir\current.json","$dir\$id\model.json","$dir\$id\weights.rpm")
$packages=@($pins.Keys|Where-Object { $_.StartsWith("$feed\") -and $_.EndsWith('.nupkg') })
if($packages.Count -ne 4){throw 'Incomplete feed'}
$fixed=@($dotnet,"$fixture\Rightpad.Face.Portable.dll","$library\Rightpad.Face.Portable.dll")+$models+$packages+$training
foreach($file in ($fixed+$sources)){
    if($file.StartsWith("$project\")){continue}
    Assert-GuidedPath $file
    if((Get-FileHash -LiteralPath $file).Hash -cne $pins[$file]){throw "Baseline mismatch $file"}
}
foreach($model in $models){
    if($model.EndsWith('.json') -and (Get-Content -LiteralPath $model -Raw |ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'No personal data'}
}
$inputs=@(Get-FileHash -LiteralPath ($fixed+$sources+@($ref,$onset,"$gpu\Prepare.ps1","$gpu\enhance.py",$PSCommandPath,$spec,"$PSScriptRoot\Invoke-FaceAugment.ps1",
    "$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props","$repo\Directory.Build.targets",
    "$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\Invoke-Development.ps1")))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $job){throw 'Task root'}
$ev="$job\evidence"
$scratch=New-RightpadDirectory "$job\scratch"
$shared=New-RightpadDirectory "$build\AugmentSources"
New-AugmentTransport $repo $shared
$inputs+=@(Get-FileHash -LiteralPath "$shared\Teach.cs","$shared\teach.py")
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$ev\inputs.json" -Encoding utf8
$env:TEMP=$env:TMP=$env:DOTNET_CLI_HOME=$scratch
$env:NUGET_PACKAGES="$scratch\packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_AUGMENT=''
function Invoke-AugmentCheck([string]$Stage,[string]$Tool,[string[]]$Arguments,[int]$Expected=0){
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
        $timeout=!$p.WaitForExit(480000)
        if($timeout){$p.Kill($true);$p.WaitForExit()}
        $log=$out.GetAwaiter().GetResult()+$err.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$ev\$Stage.log",$log)
        if($p.ExitCode -ne $Expected){Write-Output "$Stage $log"}else{Write-Output "$Stage OK"}
        [ordered]@{Step=$Stage;Pid=$p.Id;Code=$p.ExitCode;Exited=$p.HasExited;TimedOut=$timeout;
            EndUtc=$p.ExitTime.ToUniversalTime()} |ConvertTo-Json -Compress| Add-Content -LiteralPath "$ev\processes.jsonl" -Encoding utf8
        if($timeout -or !$p.HasExited -or $p.ExitCode -ne $Expected){throw "Failed $Stage"}
    } finally {$p.Dispose()}
}
try {
    $kit=@()
    foreach($kind in 'Check','Analysis'){
        $source=if($kind -ceq 'Check'){$fixture}else{$library}
        $target=if($kind -ceq 'Check'){'check'}else{'once'}
        $dest=New-RightpadDirectory "$job\candidate\$target"
        Invoke-AugmentCheck "build-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            '-t:Rebuild','-p:UseSharedCompilation=false','-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',
            "-p:RestoreSources=$feed",'-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
            "-p:RightpadArtifactScope=$Task","-p:AugmentBuild=$kind","-p:AugmentSources=$shared","-p:PortableFolder=$source")
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        foreach($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Portable.dll',
            'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll'){
            [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
            $kit+=Get-FileHash -LiteralPath "$dest\$leaf"
        }
        if((Get-FileHash "$dest\Rightpad.Face.Portable.dll").Hash -cne $pins["$source\Rightpad.Face.Portable.dll"] -or
           (Get-FileHash "$dest\onnxruntime.dll").Hash -cne '348C3D29D6995EEE37E3451825EADDB7EA7400BE3AFDA6CA2286B12BC775F042'){throw 'Dependency mismatch'}
        foreach($file in ($helpers+@("$gpu\enhance.py","$shared\teach.py"))){
            $leaf=[IO.Path]::GetFileName($file)
            if($leaf -ceq 'alignment.py'){$leaf='r4_alignment.py'}
            elseif($leaf -ceq 'scale.py'){$leaf='alignment.py'}
            [IO.File]::Copy($file,"$dest\$leaf",$false)
            $kit+=Get-FileHash -LiteralPath "$dest\$leaf"
        }
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        $code=[Text.Encoding]::ASCII.GetString($bytes)
        $strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
        if($code -match 'SendInput|Rightpad.Receiver|ViGEm|keybd_event|mouse_event|VirtualHid|TinyVideo|SaveReview|OpenVersion' -or
            $code -notmatch 'OpenCurrent' -or $code -notmatch 'LoadClip' -or
            ($kind -ceq 'Check' -and ($code -notmatch 'Generated' -or $strings -match 'rightpad-personal')) -or
            ($kind -ceq 'Analysis' -and ($code -match 'PreviewSamples|GeneratedSource|SampleApproval|VerifyScoring' -or
            $strings -notmatch 'rightpad-personal'))){throw 'Incorrect build'}
    }
    $kit|ConvertTo-Json|Set-Content -LiteralPath "$ev\kits.json" -Encoding utf8
    foreach($file in $models){
        $target=Join-Path "$scratch\copies" ([IO.Path]::GetRelativePath($copies,$file))
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($file,$target,$false)
        if((Get-FileHash $target).Hash -cne $pins[$file]){throw 'Invalid copy'}
    }
    $data=@(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File |Get-FileHash)
    $app="$job\candidate\check\$name.dll"
    Assert-GuidedInputs $kit
    Invoke-AugmentCheck 'refuse' $dotnet @($app,'--compare') 64
    Assert-EaseIdle
    Invoke-AugmentCheck 'verify' $dotnet @($app,'--verify')
    if(@(Select-String -LiteralPath "$ev\verify.log" -Pattern '^TRAINER_EXIT pid=[0-9]+ ack=True forced=False code=0$').Count -ne 3 -or
       !(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS 3 isolated GPU fits') -or
       @(Select-String -LiteralPath "$ev\verify.log" -Pattern '^PASS frozen GPU and CPU').Count -ne 3){
        throw 'Incomplete test'
    }
    Assert-GuidedInputs $kit
    Assert-GuidedInputs $data
    Assert-GuidedInputs $inputs
    Set-Content -LiteralPath "$ev\passed" -Value 'AUGMENT-10.2' -Encoding utf8
    Write-Output 'PASS generated GPU fits, CPU replay, single model and role isolation'
} finally {
    Get-ChildItem -LiteralPath $ev -File | Get-FileHash | ConvertTo-Json | Set-Content "$job\proof.json" -Encoding utf8
}
$receipt=(Get-FileHash -LiteralPath "$job\proof.json").Hash
& "$PSScriptRoot\Invoke-FaceAugment.ps1" -Task $Task -Receipt $receipt
Write-Output "Receipt $receipt"
