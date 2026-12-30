# Off-screen only. No camera, trainer, original vault or live launcher.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
      [ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Fixture='20261229-face-portable-r16')
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$compat="$PSScriptRoot\Rightpad.Face.Demonstration\ArchiveSource.ps1"
. $compat
$root=Get-RightpadArtifactRoot
$repo=$RightpadSourceRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
Assert-RightpadPathSegment $Fixture
$prev="$root\test-results\$Fixture"
$base="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $base) -or (Test-Path -LiteralPath $build)) {throw 'Fresh job required'}
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$root\test-results\20261227-face-binocular-env-r1\feed"
$name='Rightpad.Face.Archive'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$assembly="$prev\candidate\Verify"
$library="$assembly\Rightpad.Face.Portable.dll"
$fixtureModels="$prev\scratch\copies\first backup\face\models"
foreach ($p in $prev,$assembly,$library,$fixtureModels,$spec,$feed,$dotnet,"$prev\proof.json","$prev\evidence\locked-pair.json") {
    Assert-GuidedPath $p
}
if((Get-Content -LiteralPath "$prev\evidence\locked-pair.json" -Raw|ConvertFrom-Json).ColdRestore -cne 'Passed'){throw 'No tested generated models'}
$bytes=[IO.File]::ReadAllBytes($library)
$strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
if($strings -notmatch 'constructed-only' -or $strings -match 'personal-local|Rightpad.EyeTcn|Rightpad.EyeModels|rightpad-personal'){throw 'Generated library required'}
$files=@(Get-ChildItem -LiteralPath $fixtureModels -Recurse -File)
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
$inputs=@(Get-FileHash -LiteralPath (@($PSCommandPath,$compat,$spec,$library,$dotnet,"$PSScriptRoot\Invoke-Development.ps1",
    "$repo\Directory.Build.props","$repo\Directory.Build.targets","$repo\global.json")+$sources+$files.FullName))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $base){throw 'Scope'}
$scratch=New-RightpadDirectory "$base\scratch"
$ev="$base\evidence"
$branches=@(Get-ArchiveSharedSource $repo)
if($branches.Count -ne 4){throw 'Missing shared inputs'}
$branches|ConvertTo-Json|Set-Content "$ev\legacy-branches.json" -Encoding utf8
Write-Output 'PASS all four original r6 and r105 source branches unchanged'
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
    "-p:RightpadArtifactScope=$Task",'-p:ArchiveBuild=Check',"-p:PortableFolder=$assembly",
    "-p:BaseIntermediateOutputPath=$build\$name\obj/","-p:BaseOutputPath=$build\$name\bin/")
& $dotnet @params 2>&1 | Tee-Object -FilePath "$ev\compile.log"
if($LASTEXITCODE){throw 'Failed checks build'}
$bin="$build\$name\bin\Release\net10.0-windows\win-x64"
$dest=New-RightpadDirectory "$base\candidate\Verify"
foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Portable.dll',
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
    [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
}
if((Get-FileHash "$dest\Rightpad.Face.Portable.dll").Hash -ne (Get-FileHash $library).Hash){throw 'Wrong verifier'}
$dll="$dest\$name.dll"
if([Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes($dll)) -match 'Rightpad.Face.Camera|FrameBridge|ProtectedSource|OwnedChild|OpenInputDesktop|Locator|Protection|TinyVideo'){throw 'Unexpected live code'}
foreach($part in 'archive','only') {
    foreach($file in $files) {
        $rel=[IO.Path]::GetRelativePath($fixtureModels,$file.FullName)
        $target="$scratch\copies\$part\models\$rel"
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
        [IO.File]::Copy($file.FullName,$target,$false)
    }
}
foreach($stage in 'lesson','lamps','onset-lamps','verify','cold'){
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
        if($stage -in 'lesson','lamps','onset-lamps'){if($child.ExitCode -ne 64){throw 'Live entry not refused'}}
        elseif($child.ExitCode -ne 0 -or $log -notmatch 'PASS '){throw "Failed $stage"}
    }finally{$child.Dispose()}
}
Assert-GuidedInputs $inputs
if(@(Get-ChildItem -LiteralPath $ev -Filter '*.png').Count -ne 14){throw 'Screens missing'}
Get-ChildItem -LiteralPath $ev -File|Get-FileHash|ConvertTo-Json|Set-Content "$base\proof.json" -Encoding utf8
Write-Output 'PASS independent sample archive, no device or original model access'
