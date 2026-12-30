# Build the isolated replay tool. --verify uses generated data only.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-ease-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
$root=Get-RightpadArtifactRoot
$repo=$RightpadSourceRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Local PowerShell x64 required'}
Assert-RightpadPathSegment $Task
$base="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $base) -or (Test-Path -LiteralPath $build)){throw 'Fresh job required'}
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$root\test-results\20261227-face-binocular-env-r1\feed"
$assembly="$root\builds\windows\20261229-face-portable-r17\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$library="$assembly\Rightpad.Face.Portable.dll"
$train="$PSScriptRoot\Rightpad.Face.Tcn"
$trial="$PSScriptRoot\Rightpad.Face.TcnTrial"
$scripts=@("$train\model.py","$train\alignment.py","$trial\selection.py","$trial\teach.py",
    "$PSScriptRoot\Rightpad.Face.Ease\profile_clips.py","$PSScriptRoot\Rightpad.Face.Ease\scale.py")
$pinned=[ordered]@{
    "$train\model.py"='9A5B0D87D719721986F5AD1AFD7FB523F0EA2D45FB5465B3B2E6F3160F86E44F'
    "$train\alignment.py"='26E0EED2364E30938305923F38E36DEFE2A92D8CC0289010C24EEDDECFF1EA06'
    "$trial\teach.py"='6D341384C7004CB5549D43274300A6913C411C2E93C42A0DD168FC9DDE7FE326'
    "$trial\selection.py"='F0B726EDEAF785CA7EE310A0E1B33F43511C23EDCED4D537C9EDFB320ED4FA60'
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    'C:\Users\zhq\AppData\Local\Programs\Python\Python314\python.exe'='03168C01B7B7491423350E82C26FEE71F35B43694D1319D3C668BDA6903A0C38'
    'C:\Users\zhq\AppData\Local\Programs\Python\Python314\python314.dll'='FDE89CDB5C2D08AE65DE7EF4ABCA1876C93BA3796002F5AC0BF7E4D4F5A94DA0'
    "$root\test-results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin"='1E6E837B673B01D6D73A284C96E0008EE454B6427776EF7352B6FA3123A6606D'
}
foreach($k in $pinned.Keys){if((Get-FileHash -LiteralPath $k).Hash -cne $pinned[$k]){throw "R4 input $k"}}
if((Get-FileHash -LiteralPath $library).Hash -cne '573F323904BA41772589881D5368672F075FCD028B342CE17C605824E82E5F07'){throw 'Portable library mismatch'}
$name='Rightpad.Face.Ease'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$sources=@($xml.SelectNodes('//Compile')|ForEach-Object{
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.cs|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.cs)$'){throw 'Unknown source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$inputs=@(Get-FileHash -LiteralPath (@($PSCommandPath,$spec,$library,$dotnet,"$PSScriptRoot\Invoke-FaceEase.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\ArtifactPaths.ps1",
    "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1","$repo\Directory.Build.props","$repo\Directory.Build.targets","$repo\global.json")+$sources+@($pinned.Keys)+$scripts[-2..-1]))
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
$params=@('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
    '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',"-p:RestoreSources=$feed",
    '-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
    "-p:RightpadArtifactScope=$Task","-p:PortableFolder=$assembly",
    "-p:BaseIntermediateOutputPath=$build\$name\obj/","-p:BaseOutputPath=$build\$name\bin/")
& $dotnet @params 2>&1 | Tee-Object -FilePath "$ev\compile.log"
if($LASTEXITCODE){throw 'Build failed'}
$bin="$build\$name\bin\Release\net10.0-windows\win-x64"
$dest=New-RightpadDirectory "$base\candidate\check"
foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Portable.dll',
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
    [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
}
foreach($file in $scripts){
    $leaf=[IO.Path]::GetFileName($file)
    if($leaf -eq 'alignment.py'){$leaf='r4_alignment.py'}
    elseif($leaf -eq 'scale.py'){$leaf='alignment.py'}
    [IO.File]::Copy($file,"$dest\$leaf",$false)
}
Assert-EaseIdle
& $dotnet "$dest\$name.dll" --verify 2>&1|Tee-Object -FilePath "$ev\generated.log"
if($LASTEXITCODE){throw 'Generated checks failed'}
Assert-GuidedInputs $inputs
$real=New-RightpadDirectory "$base\candidate\once"
foreach($file in Get-ChildItem -LiteralPath $dest -File){[IO.File]::Copy($file.FullName,"$real\$($file.Name)",$false)}
Get-ChildItem -LiteralPath $real -File|Get-FileHash|ConvertTo-Json|Set-Content "$ev\outputs.json" -Encoding utf8
Write-Output "PASS $Task isolated generated checks"
