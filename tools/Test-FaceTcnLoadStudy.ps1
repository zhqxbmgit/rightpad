# Stage 12.1. Generated input only. No live package, trace, device or game.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
      [ValidateSet('Short','Full','Trend')][string]$Suite='Full')
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
$repo=$RightpadSourceRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$Fixture='20261229-face-portable-r30'
$prev="$root\test-results\$Fixture"
$base="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $base) -or (Test-Path -LiteralPath $build)) {throw 'Fresh job required'}
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$root\test-results\20261227-face-binocular-env-r1\feed"
$name='Rightpad.Face.TcnLoadStudy'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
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
$files=@(Get-Item -LiteralPath "$dir\current.json","$dir\$id\model.json","$dir\$id\weights.rpm")
$pinned=[ordered]@{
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
foreach($item in $files){
    for($node=$item.Directory;$null -ne $node;$node=$node.Parent){Assert-GuidedPath $node.FullName}
    Assert-GuidedPath $item.FullName
    if($item.Name -notin 'weights.rpm','model.json','current.json'){throw 'Unexpected generated file'}
    if($item.Extension -eq '.json' -and (Get-Content -LiteralPath $item.FullName -Raw|ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'No personal data'}
}
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$allowed=@{
    Tcn='State'
    Binocular='EyeCrop Segments Contract'
    Manager='DeadlineWake LocalWorker'
    EyeActions='Bindings Actions Session'
    TcnActions='TemporalActions'
    TcnActionTrial='Comparison'
    Demonstration='FrameBridge Locator EyeAlignment DrawnFace'
    Natural='UhdSlots'
    Camera='VideoRotation'
    ExposureStudy='Bridge Readings ExposureReader'
    LoadStudy='Round Study GameFrames Metrics Resources FixtureBoundary'
}
$links=foreach ($key in $allowed.Keys) { foreach ($file in $allowed[$key].Split(' ')) {"../Rightpad.Face.$key/$file.cs"} }
$actual=@($xml.SelectNodes('//Compile')|ForEach-Object Include)
if ((Compare-Object ($links+@('Host.cs','Checks.cs','Reports.cs','OnsetStream.cs','Bench.cs')) $actual -CaseSensitive) -or
    $xml.SelectSingleNode('//Import|//UsingTask|//Target|//Content|//Page') -or
    $xml.SelectSingleNode('//DefineConstants').InnerText -cne '$(DefineConstants);TCN_ACTIONS'){throw 'Unexpected project input'}
$sources=@($xml.SelectNodes('//Compile|//Page')|ForEach-Object{
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.(?:cs|xaml)|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.(?:cs|xaml))$'){throw 'Unsupported source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$core="$repo\windows\Rightpad.Face.Core"
$coreFiles=@(Get-ChildItem -LiteralPath $core -File | Where-Object Extension -in '.cs','.csproj' | ForEach-Object FullName)
$actionProof="$root\test-results\20261229-face-portable-r35\evidence\inputs.json"
if((Get-FileHash $actionProof).Hash -cne '8010488C6F6AA57A35EB45086FFD1B5E6F26F70D73A62B21095C2A37308B3511'){throw 'Reference inputs changed'}
$prior=@{}
foreach($row in @(Get-Content $actionProof -Encoding utf8 -Raw | ConvertFrom-Json)){$prior[$row.Path]=$row.Hash}
foreach($file in ($sources+$coreFiles)){
    if($file.StartsWith("$project\") -or $file.StartsWith("$repo\windows\Rightpad.Face.LoadStudy\") -or
        $file -eq "$repo\windows\Rightpad.Face.Demonstration\DrawnFace.cs"){continue}
    if((Get-FileHash $file).Hash -cne $prior[$file]){throw "Unverified shared file $file"}
}
if(Select-String -LiteralPath ($sources+$coreFiles) -Pattern 'SendInput|mouse_event|keybd_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|OpenCurrent\('){throw 'Disallowed integration'}
$inputs=@(Get-FileHash -LiteralPath (@($PSCommandPath,$actionProof,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1",$spec,$library,$dotnet,"$PSScriptRoot\Invoke-Development.ps1",
    "$repo\Directory.Build.props","$repo\Directory.Build.targets","$repo\global.json")+$sources+$coreFiles+@($pinned.Keys)))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $base){throw 'Scope'}
$scratch=New-RightpadDirectory "$base\scratch"
$ev="$base\evidence"
$inputs|ConvertTo-Json|Set-Content "$ev\inputs.json" -Encoding utf8
$env:TEMP=$env:TMP=$env:DOTNET_CLI_HOME=$scratch
$env:NUGET_PACKAGES="$scratch\packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_TAIL_INSTANCE=''
$params=@('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
    '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',"-p:RestoreSources=$feed",
    '-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
    "-p:RightpadArtifactScope=$Task","-p:PortableFolder=$assembly")
& $dotnet @params 2>&1 | Tee-Object -FilePath "$ev\compile.log"
if($LASTEXITCODE){throw 'Failed checks build'}
$bin="$build\$name\bin\Release\net10.0-windows\win-x64"
$dest=New-RightpadDirectory "$base\candidate\Verify"
foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll',
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
    [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
}
if((Get-FileHash "$dest\Rightpad.Face.Portable.dll").Hash -ne (Get-FileHash $library).Hash){throw 'Wrong verifier'}
$dll="$dest\$name.dll"
if([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll)) -match 'ProtectedSource|OpenInputDesktop|TinyVideo|OpenTcnVault|MediaCapture|StartTraceW|OpenTraceW|SendInput|TriggerOutput|PersonalFit|CpuModel'){throw 'Unexpected live code'}
[IO.File]::Copy($worker,"$dest\locator.py",$false)
foreach($file in $files) {
    $rel=[IO.Path]::GetRelativePath($fixtureModels,$file.FullName)
    $target="$scratch\copies\$rel"
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    [IO.File]::Copy($file.FullName,$target,$false)
}
$models=@(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File | Get-FileHash)
$timed=if($Suite -eq 'Full'){'pair'}else{'short'}
$verified=@(Get-ChildItem -LiteralPath $dest -File|Get-FileHash)
$stages=@('onset-actions','lesson','live','game','check',$timed)
$reports=@('off','on','cost','long','present','guard')
if($Suite -eq 'Trend'){$stages+='trend'; $reports+='trend'}
foreach($stage in $stages){
    $info=[Diagnostics.ProcessStartInfo]::new($dotnet)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$scratch
    $info.RedirectStandardOutput=$info.RedirectStandardError=$true
    $info.ArgumentList.Add($dll);$info.ArgumentList.Add("--$stage")
    $child=[Diagnostics.Process]::Start($info)
    try{
        try{$child.PriorityClass=[Diagnostics.ProcessPriorityClass]::BelowNormal}catch{}
        $out=$child.StandardOutput.ReadToEndAsync();$err=$child.StandardError.ReadToEndAsync()
        if(!$child.WaitForExit(240000)){$child.Kill($true);$child.WaitForExit();throw 'Timeout'}
        $log=$out.GetAwaiter().GetResult()+$err.GetAwaiter().GetResult()
        $log|Set-Content -LiteralPath "$ev\$stage.log" -Encoding utf8
        Write-Output $log
        [ordered]@{Step=$stage;Pid=$child.Id;Code=$child.ExitCode;EndUtc=$child.ExitTime.ToUniversalTime()} |
            ConvertTo-Json -Compress|Add-Content -LiteralPath "$ev\processes.jsonl" -Encoding utf8
        if($stage -notin 'check',$timed,'trend'){if($child.ExitCode -ne 64){throw 'Live entry not refused'}}
        elseif($child.ExitCode -ne 0 -or $log -notmatch 'PASS '){throw "Failed $stage"}
        if($stage -in $timed,'trend'){
            if([regex]::Matches($log,'MODEL pid=\d+ cpu=1 locator=1').Count -ne 1 -or
               [regex]::Matches($log,'MODEL_EXIT pid=\d+ ack=True forced=False code=0').Count -ne 1 -or
               ($stage -eq $timed -and $log -notmatch '(?s)PASS off .*MODEL pid=.*MODEL_EXIT .*PASS on ') -or
               ($stage -eq 'trend' -and $log -notmatch '(?s)MODEL_EXIT .*PASS trend 180s')){
                throw 'Incomplete worker cleanup or order'
            }
        }
    }finally{$child.Dispose()}
}
Assert-GuidedInputs $inputs
Assert-GuidedInputs $models
Assert-GuidedInputs $verified
Assert-GuidedCore
if(@(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File).Count -ne 3){throw 'Fixture inventory changed'}
foreach($leaf in $reports){
    $report=Get-Content -LiteralPath "$ev\$leaf.json" -Raw -Encoding utf8|ConvertFrom-Json
    if(!$report){throw 'Missing evidence'}
}
$verified|ConvertTo-Json|Set-Content "$ev\package.json" -Encoding utf8
Get-ChildItem -LiteralPath $ev -File|Get-FileHash|ConvertTo-Json|Set-Content "$base\proof.json" -Encoding utf8
Write-Output "PASS $Task $Suite constructed CPU only, no device, gameplay, output or personal data"
