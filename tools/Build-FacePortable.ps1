# Build the offline management tool only. This script has no access step.
[CmdletBinding()]
param(
 [Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
 [Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$CheckedTask
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
$repo=$RightpadSourceRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
Assert-RightpadPathSegment $CheckedTask
$prev="$root\test-results\$CheckedTask"
$base="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $base) -or (Test-Path -LiteralPath $build)) {throw 'Fresh job required'}
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$root\test-results\20261227-face-binocular-env-r1\feed"
$name='Rightpad.Face.Portable'
$spec="$repo\windows\$name\$name.csproj"
$runner="$PSScriptRoot\Invoke-FacePortable.ps1"
foreach($p in $prev,"$prev\evidence",$spec,$dotnet,$feed,$runner) {Assert-GuidedPath $p}
$proof=@(Get-Content "$prev\proof.json" -Raw -Encoding utf8 | ConvertFrom-Json)
foreach($item in $proof) {
    if([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($item.Path)) -ine "$prev\evidence"){throw 'Evidence path'}
}
Assert-GuidedInputs $proof
foreach ($stage in 'pair-preflight','pair-write','pair-compare','pair-restore','faults','final') {
    $log="$prev\evidence\$stage.log"
    if ($log -notin $proof.Path -or !(Select-String -LiteralPath $log -Pattern '^PASS ')) {throw "Missing check $stage"}
}
$inputs=@(Get-Content "$prev\evidence\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
if($spec -notin $inputs.Path -or $dotnet -notin $inputs.Path -or "$repo\windows\$name\LocalProgram.cs" -notin $inputs.Path) {throw 'Source mismatch'}
Assert-GuidedInputs $inputs
$inputs+=@(Get-FileHash -LiteralPath $PSCommandPath,$runner,"$prev\proof.json")
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $base) {throw 'Output location'}
$scratch=New-RightpadDirectory "$base\scratch"
$inputs | ConvertTo-Json | Set-Content "$base\evidence\inputs.json" -Encoding utf8
$env:DOTNET_CLI_HOME=$env:TEMP=$env:TMP=$scratch
$env:NUGET_PACKAGES="$scratch\packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:DOTNET_PROCESSOR_COUNT='2'
foreach ($kind in 'Library','Manager','Viewer') {
    $params=@('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',"-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
        "-p:RightpadArtifactScope=$Task","-p:PortableBuild=$kind",
        "-p:BaseIntermediateOutputPath=$build\$kind\$name\obj/","-p:BaseOutputPath=$build\$kind\$name\bin/")
    & $dotnet @params 2>&1 | Tee-Object -FilePath "$base\evidence\compile-$kind.log"
    if($LASTEXITCODE){throw "Build failed $kind"}
}
Assert-GuidedInputs $inputs
$bin="$build\Manager\$name\bin\Release\net10.0-windows\win-x64"
$dest=New-RightpadDirectory "$base\candidate\Manager"
foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
    [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
}
Get-ChildItem -LiteralPath $dest -File | Get-FileHash | ConvertTo-Json |
    Set-Content "$base\evidence\manager.json" -Encoding utf8
$viewer=New-RightpadDirectory "$base\candidate\Viewer"
$src="$build\Viewer\$name\bin\Release\net10.0-windows\win-x64"
foreach ($leaf in "$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
    [IO.File]::Copy("$src\$leaf","$viewer\$leaf",$false)
}
Get-ChildItem -LiteralPath $viewer -File | Get-FileHash | ConvertTo-Json |
    Set-Content "$base\evidence\viewer.json" -Encoding utf8
Get-ChildItem -LiteralPath "$base\evidence" -File | Get-FileHash | ConvertTo-Json |
    Set-Content "$base\proof.json" -Encoding utf8
Write-Output 'PASS compiled only, no model read'
