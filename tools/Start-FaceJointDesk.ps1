# Stage 13.11. Only a verified, single-use pair can enter the two-minute trial.
# Preflight is entirely offline. Only -Show launches the local panel.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [switch]$Show)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$folder="$root\test-results\$Task"
$ev="$folder\evidence"
$live="$folder\candidate\Local"
$name='Rightpad.Face.JointDesk'
$kit=@('TinyVideo.exe','locator.py','Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll',"$name.exe","$name.dll",
    "$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$live,"$folder\proof.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$folder\proof.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$manifest=@(Get-Content -LiteralPath "$folder\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $manifest
foreach($f in 'inputs.json','kits.json','identity-refusal.log','joined.log','refuse.log','passed'){
    if("$ev\$f" -cnotin $manifest.Path){throw 'Missing evidence'}
}
if((Get-Content -LiteralPath "$ev\passed" -Raw).Trim() -cne 'JOINT-DESK-13.11'){throw 'Incomplete verification'}
$inputs=@(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
$kits=@(Get-Content -LiteralPath "$ev\kits.json" -Raw -Encoding utf8|ConvertFrom-Json)
if($PSCommandPath -inotIn $inputs.Path){throw 'Launcher not covered'}
function Confirm-DeskKit {
    if((Compare-Object $kit @(Get-ChildItem -LiteralPath $live -Force | ForEach-Object Name) -CaseSensitive) -or
       (Compare-Object @($kit|ForEach-Object{"$live\$_"}) @($kits.Path | Where-Object { $_.StartsWith("$live\") }))){throw 'Changed kit'}
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $kits
}
Confirm-DeskKit
Assert-GuidedCore

$observer="$folder\candidate\ReceiverLocal"
Assert-GuidedPath $observer
$receiver='Rightpad.Face.JointReceiver'
$required=@("$receiver.exe","$receiver.dll","$receiver.deps.json","$receiver.runtimeconfig.json",'Rightpad.Receiver.dll','Rightpad.Face.Core.dll')
if((Compare-Object $required @(Get-ChildItem -LiteralPath $observer -Force | ForEach-Object Name) -CaseSensitive) -or
    (Compare-Object @($required|ForEach-Object{"$observer\$_"}) @($kits.Path | Where-Object { $_.StartsWith("$observer\") }))){throw 'Changed receiver kit'}
foreach($script in 'FaceJointReturns.ps1','Invoke-FaceJointPair.ps1'){
    if("$PSScriptRoot\$script" -inotIn $inputs.Path){throw 'Missing script'}
    . "$PSScriptRoot\$script"
}
Test-JointReturns
if(!$Show){return}
if(![Environment]::UserInteractive -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Interactive standard user only'}
[IO.File]::Open("$folder\scratch\shown",'CreateNew','Write','None').Dispose()
Invoke-FaceJointPair $folder $kits -Real
