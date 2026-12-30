# New one-shot package. Compile both roles separately. Only generated data are run.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task)
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
$repo=$RightpadSourceRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$base="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $base) -or (Test-Path -LiteralPath $build)){throw 'Fresh task required'}
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$root\test-results\20261227-face-binocular-env-r1\feed"
$name='Rightpad.Face.Keep'
$spec="$repo\windows\$name\$name.csproj"
$portable="$root\builds\windows\20261229-face-portable-r17\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$library="$portable\Rightpad.Face.Portable.dll"
$launcher="$PSScriptRoot\Start-FaceKeep.ps1"
$proof="$root\test-results\20261229-face-onset-r1\evidence\inputs.json"
if((Get-FileHash -LiteralPath $proof).Hash -cne 'B35FE6F14A400BCFE9E297DD33C1A8BA3D442501BE36F5956DE30126D1D9F6C0'){throw 'Different source list'}
$fixed=@(Get-Content -LiteralPath $proof -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $fixed
$prior=@($fixed.Path)
$fixture="$root\test-results\20261229-face-portable-r16"
$generated="$fixture\candidate\Verify"
$fixtureLib="$generated\Rightpad.Face.Portable.dll"
if((Get-FileHash -LiteralPath $fixtureLib).Hash -cne '99659E0D21EA68969CF012AC44CDB074EDDE179C78C72078B6727FD068E3944F'){throw 'Different test library'}
$fixtureModels="$fixture\scratch\copies\first backup\face\models"
$files=@(Get-ChildItem -LiteralPath $fixtureModels -Recurse -File -Force)
if($files.Count -ne 6){throw 'Unexpected fixture inventory'}
foreach($file in $files){
    for($node=$file.Directory;$null -ne $node;$node=$node.Parent){Assert-GuidedPath $node.FullName}
    Assert-GuidedPath $file.FullName
    if($file.Name -notin 'weights.rpm','model.json','current.json'){throw 'Unexpected fixture'}
    if($file.Extension -eq '.json' -and (Get-Content -LiteralPath $file.FullName -Raw|ConvertFrom-Json).Content.Audience -cne 'constructed-only'){throw 'Generated only'}
}
$train="$PSScriptRoot\Rightpad.Face.Tcn"
$trial="$PSScriptRoot\Rightpad.Face.TcnTrial"
$recipe=@("$train\model.py","$train\alignment.py","$trial\selection.py","$trial\teach.py","$PSScriptRoot\Rightpad.Face.Ease\scale.py")
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$all=@($xml.SelectNodes('//Compile|//Page')|ForEach-Object{[IO.Path]::GetFullPath("$repo\windows\$name\$($_.Include)")})
foreach($file in $recipe+@($library,$dotnet)){
    if($file -notin $prior){throw "Unverified input $file"}
}
$paths=@($PSCommandPath,$spec,$launcher,$dotnet,$library,$fixtureLib,$proof,"$PSScriptRoot\Invoke-Development.ps1")+$all+$prior+$files.FullName
$inputs=@(Get-FileHash -LiteralPath @($paths|Sort-Object -Unique))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $base){throw 'Output path'}
$scratch=New-RightpadDirectory "$base\scratch"
$ev="$base\evidence"
$inputs|ConvertTo-Json|Set-Content -LiteralPath "$ev\inputs.json" -Encoding utf8
$env:TEMP=$env:TMP=$env:DOTNET_CLI_HOME=$scratch
$env:NUGET_PACKAGES="$scratch\packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_TAIL_INSTANCE=$env:RIGHTPAD_KEEP_ONCE=''
foreach($role in 'Check','Trial'){
    $dest=if($role -eq 'Check'){New-RightpadDirectory "$base\candidate\check"}else{New-RightpadDirectory "$base\candidate\once"}
    $assembly=if($role -eq 'Check'){$generated}else{$portable}
    $params=@('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',"-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
        "-p:RightpadArtifactScope=$Task","-p:KeepBuild=$role","-p:PortableFolder=$assembly",
        "-p:BaseIntermediateOutputPath=$build\$role\$name\obj/","-p:BaseOutputPath=$build\$role\$name\bin/")
    & $dotnet @params 2>&1|Tee-Object -FilePath "$ev\compile-$role.log"
    if($LASTEXITCODE){throw "Failed $role build"}
    $bin="$build\$role\$name\bin\Release\net10.0-windows\win-x64"
    $kit=@("$name.dll","$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
        'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
    $kit+='Rightpad.Face.Portable.dll'
    foreach($leaf in $kit){[IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)}
    foreach($file in $recipe){
        $leaf=[IO.Path]::GetFileName($file)
        if($leaf -eq 'alignment.py'){$leaf='r4_alignment.py'}
        elseif($leaf -eq 'scale.py'){$leaf='alignment.py'}
        [IO.File]::Copy($file,"$dest\$leaf",$false)
    }
}
$once="$base\candidate\once"
$check="$base\candidate\check"
if((Get-FileHash "$once\Rightpad.Face.Portable.dll").Hash -cne (Get-FileHash $library).Hash -or
    (Get-FileHash "$check\Rightpad.Face.Portable.dll").Hash -cne (Get-FileHash $fixtureLib).Hash){throw 'Library mismatch'}
Assert-GuidedInputs $inputs
& $dotnet "$once\$name.dll" --verify
if($LASTEXITCODE -ne 64){throw 'Unexpected real launch'}
& $dotnet "$check\$name.dll" --confirm
if($LASTEXITCODE -ne 64){throw 'Unexpected test launch'}
$working=New-RightpadDirectory "$scratch\copies\keep"
$cold=New-RightpadDirectory "$scratch\copies\cold"
Copy-Item -LiteralPath $fixtureModels -Destination $working -Recurse
Assert-EaseIdle
& $dotnet "$check\$name.dll" --verify 2>&1|Tee-Object -FilePath "$ev\generated.log"
if($LASTEXITCODE){throw 'Generated test failure'}
Copy-Item -LiteralPath "$working\models" -Destination $cold -Recurse
& $dotnet "$check\$name.dll" --check-cold 2>&1|Tee-Object -FilePath "$ev\cold.log"
if($LASTEXITCODE -or (Test-Path -LiteralPath "$ev\claimed")){throw 'Cold test failure'}
Assert-GuidedInputs $inputs
$complete=@(Get-ChildItem -LiteralPath $once -Force -File|ForEach-Object FullName)+@("$ev\inputs.json","$ev\generated.log","$ev\cold.log",$launcher,$dotnet)
Get-FileHash -LiteralPath $complete|ConvertTo-Json|Set-Content -LiteralPath "$ev\ready.json" -Encoding utf8
Write-Output 'PASS training, regression, save, select, cold and rollback, no device'
Write-Output (Get-FileHash -LiteralPath "$ev\ready.json").Hash
