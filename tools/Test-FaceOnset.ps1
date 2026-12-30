# New one-shot package. Compile both roles separately. Only generated data are run.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-onset-r[1-9][0-9]*$')][string]$Task)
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
$name='Rightpad.Face.Onset'
$spec="$repo\windows\$name\$name.csproj"
$portable="$root\builds\windows\20261229-face-portable-r17\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$library="$portable\Rightpad.Face.Portable.dll"
$launcher="$PSScriptRoot\Start-FaceOnset.ps1"
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$parseErrors=$null
$null=[System.Management.Automation.Language.Parser]::ParseFile($launcher,[ref]$null,[ref]$parseErrors)
if($parseErrors.Count){throw $parseErrors[0]}
if((Get-FileHash -LiteralPath $worker).Hash -cne 'C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB'){throw 'Locator changed'}
$prior=@()
$proofs=[ordered]@{
    "$root\test-results\20261229-face-ease-r8\evidence\inputs.json"='9CD9184479F724CFD2986200408FA4BBE3FA0C1F720C76C08D6D48CE7B732304'
    "$root\test-results\20261229-face-archive-r3\evidence\inputs.json"='607F14734653081188E3D36E4DF8C71B1623E695DD6C853C8802A6CA4308B540'
}
foreach($file in $proofs.Keys){
    if((Get-FileHash -LiteralPath $file).Hash -cne $proofs[$file]){throw 'Source manifest changed'}
    $list=@(Get-Content -LiteralPath $file -Raw -Encoding utf8|ConvertFrom-Json)
    Assert-GuidedInputs $list
    $prior+=@($file)+$list.Path
}
$compiler=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$train="$PSScriptRoot\Rightpad.Face.Tcn"
$trial="$PSScriptRoot\Rightpad.Face.TcnTrial"
$recipe=@("$train\model.py","$train\alignment.py","$trial\selection.py","$trial\teach.py","$PSScriptRoot\Rightpad.Face.Ease\scale.py")
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$all=@($xml.SelectNodes('//Compile|//Page')|ForEach-Object{[IO.Path]::GetFullPath("$repo\windows\$name\$($_.Include)")})
foreach($file in $recipe+@($library,$dotnet,$worker)){
    if($file -notin $prior){throw "Unverified input $file"}
}
$paths=@($PSCommandPath,$spec,$launcher,$worker,$dotnet,$compiler,$library,"$PSScriptRoot\Invoke-Development.ps1")+$all+$prior+$wire+$refs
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
$env:RIGHTPAD_TAIL_INSTANCE=$env:RIGHTPAD_ONSET_ONCE=''
foreach($role in 'Check','Trial'){
    $dest=if($role -eq 'Check'){New-RightpadDirectory "$base\candidate\check"}else{New-RightpadDirectory "$base\candidate\once"}
    $params=@('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',"-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
        "-p:RightpadArtifactScope=$Task","-p:OnsetBuild=$role","-p:PortableFolder=$portable",
        "-p:BaseIntermediateOutputPath=$build\$role\$name\obj/","-p:BaseOutputPath=$build\$role\$name\bin/")
    & $dotnet @params 2>&1|Tee-Object -FilePath "$ev\compile-$role.log"
    if($LASTEXITCODE){throw "Failed $role build"}
    $bin="$build\$role\$name\bin\Release\net10.0-windows\win-x64"
    $kit=@("$name.dll","$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
        'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
    if($role -eq 'Trial'){$kit+='Rightpad.Face.Portable.dll'}
    foreach($leaf in $kit){[IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)}
    foreach($file in $recipe){
        $leaf=[IO.Path]::GetFileName($file)
        if($leaf -eq 'alignment.py'){$leaf='r4_alignment.py'}
        elseif($leaf -eq 'scale.py'){$leaf='alignment.py'}
        [IO.File]::Copy($file,"$dest\$leaf",$false)
    }
}
$once="$base\candidate\once"
if((Get-FileHash "$once\Rightpad.Face.Portable.dll").Hash -cne (Get-FileHash $library).Hash){throw 'Library mismatch'}
[IO.File]::Copy($worker,"$once\locator.py",$false)
$adapter=@($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
    '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
    '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs|ForEach-Object {"/r:$_"})+$wire
& $dotnet @adapter 2>&1 | Tee-Object -FilePath "$ev\compile-adapter.log"
if($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath "$once\TinyVideo.exe").Hash -cne
    '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Adapter changed'}
Assert-GuidedInputs $inputs
& $dotnet "$once\$name.dll" --verify
if($LASTEXITCODE -ne 64){throw 'Real mode accepted invalid request'}
$check="$base\candidate\check"
& $dotnet "$check\$name.dll" --onset
if($LASTEXITCODE -ne 64){throw 'Fixture mode accepted real request'}
Assert-EaseIdle
& $dotnet "$check\$name.dll" --verify 2>&1|Tee-Object -FilePath "$ev\generated.log"
if($LASTEXITCODE -or !(Select-String -LiteralPath "$ev\generated.log" -Pattern '^PASS onset, CPU parity')){throw 'Fixture failed'}
if(Test-Path "$ev\claimed"){throw 'Consumed'}
Assert-GuidedInputs $inputs
$complete=@(Get-ChildItem -LiteralPath $once -Force -File|ForEach-Object FullName)+@("$ev\inputs.json","$ev\generated.log",$launcher,$dotnet)
Get-FileHash -LiteralPath $complete|ConvertTo-Json|Set-Content -LiteralPath "$ev\ready.json" -Encoding utf8
Write-Output 'PASS check and trial isolated, generated training and detached lamps, invalid role rejected'
Write-Output (Get-FileHash -LiteralPath "$ev\ready.json").Hash
