# Off-screen only. Uses generated portable fixtures and the shared CPU path.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task)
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
$name='Rightpad.Face.TcnActionTrial'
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
$files=@(Get-ChildItem -LiteralPath "$fixtureModels\only\models\tcn","$fixtureModels\onset\models\tcn" -Recurse -File)
if($files.Count -ne 6){throw 'Unexpected fixture inventory'}
foreach($item in $files){
    for($node=$item.Directory;$null -ne $node;$node=$node.Parent){Assert-GuidedPath $node.FullName}
    Assert-GuidedPath $item.FullName
    if($item.Name -notin 'weights.rpm','model.json','current.json'){throw 'Unexpected generated file'}
    if($item.Extension -eq '.json' -and (Get-Content -LiteralPath $item.FullName -Raw|ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'No personal data'}
}
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$sources=@($xml.SelectNodes('//Compile|//Page')|ForEach-Object{
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.(?:cs|xaml)|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.(?:cs|xaml))$'){throw 'Unsupported source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$core="$repo\windows\Rightpad.Face.Core"
$coreFiles=@(Get-ChildItem -LiteralPath $core -File | Where-Object Extension -in '.cs','.csproj' | ForEach-Object FullName)
$sourceProof="$root\test-results\20261229-face-archive-r4\evidence\inputs.json"
$actionProof="$root\test-results\20261229-face-tcnactions-r4\evidence\inputs.json"
if((Get-FileHash $sourceProof).Hash -cne 'C8EDB4F084DBF2A989F4A5F4DE8B7A96F59FE1C77941092ECDD2BADA2AED2E94' -or
   (Get-FileHash $actionProof).Hash -cne 'A2D77EA3B73A8C52C031F59C33F3D0D0F3E938FB047332D3C05C914D94485232'){throw 'Reference inputs changed'}
$prior=@{}
foreach($proof in $actionProof,$sourceProof){
    foreach($row in @(Get-Content $proof -Encoding utf8 -Raw | ConvertFrom-Json)){$prior[$row.Path]=$row.Hash}
}
foreach($file in ($sources+$coreFiles)){
    if(!($file.StartsWith("$project\")) -and (Get-FileHash $file).Hash -cne $prior[$file]){throw "Unverified shared file $file"}
}
if(Select-String -LiteralPath ($sources+$coreFiles) -Pattern 'SendInput|mouse_event|keybd_event|SetCursorPos|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Rightpad\.Receiver|\.SaveSession\(|\.WriteExport\(|\.OpenVersion\(|OpenCurrent\('){throw 'Disallowed integration'}
$inputs=@(Get-FileHash -LiteralPath (@($PSCommandPath,$actionProof,$sourceProof,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1",$spec,$library,$dotnet,"$PSScriptRoot\Invoke-Development.ps1",
    "$repo\Directory.Build.props","$repo\Directory.Build.targets","$repo\global.json")+$sources+$coreFiles+$files.FullName))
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
    "-p:RightpadArtifactScope=$Task",'-p:ActionBuild=Check',"-p:PortableFolder=$assembly")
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
if([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll)) -match 'Rightpad.Face.Camera|FrameBridge|ProtectedSource|OwnedChild|OpenInputDesktop|TinyVideo|OpenTcnVault'){throw 'Unexpected live code'}
foreach($file in $files) {
    $rel=[IO.Path]::GetRelativePath($fixtureModels,$file.FullName)
    $target="$scratch\copies\$rel"
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    [IO.File]::Copy($file.FullName,$target,$false)
}
$models=@(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File | Get-FileHash)
foreach($stage in 'onset-actions','lesson','onset-lamps','verify'){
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
        if(!$child.WaitForExit(120000)){$child.Kill($true);$child.WaitForExit();throw 'Timeout'}
        $log=$out.GetAwaiter().GetResult()+$err.GetAwaiter().GetResult()
        $log|Set-Content -LiteralPath "$ev\$stage.log" -Encoding utf8
        Write-Output $log
        [ordered]@{Step=$stage;Pid=$child.Id;Code=$child.ExitCode;EndUtc=$child.ExitTime.ToUniversalTime()} |
            ConvertTo-Json -Compress|Add-Content -LiteralPath "$ev\processes.jsonl" -Encoding utf8
        if($stage -ne 'verify'){if($child.ExitCode -ne 64){throw 'Live entry not refused'}}
        elseif($child.ExitCode -ne 0 -or $log -notmatch 'PASS '){throw "Failed $stage"}
    }finally{$child.Dispose()}
}
Assert-GuidedInputs $inputs
Assert-GuidedInputs $models
if(@(Get-ChildItem -LiteralPath "$scratch\copies" -Recurse -File).Count -ne 6 -or $log -notmatch 'PASS constructed CPU stream' -or $log -notmatch '7 detached renders'){throw 'Test incomplete'}
if(@(Get-ChildItem -LiteralPath $ev -Filter '*.png').Count -ne 7){throw 'Screens missing'}
Get-ChildItem -LiteralPath $ev -File|Get-FileHash|ConvertTo-Json|Set-Content "$base\proof.json" -Encoding utf8
Write-Output 'PASS verified onset actions, no device or original model access'
