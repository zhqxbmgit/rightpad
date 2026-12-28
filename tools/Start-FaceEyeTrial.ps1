# Check identity and control before offering the one-time ordinary panel.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-eyetrial-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,[switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
Assert-RightpadPathSegment $Task
$root=Get-RightpadArtifactRoot
if ($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7) {throw 'Unexpected desktop'}
$folder="$root\test-results\$Task"
$evidence="$folder\evidence"
$check="$folder\candidate\once"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
foreach ($p in $root,"$root\test-results",$folder,$evidence,"$folder\candidate",$check,"$evidence\ready.json") {Assert-GuidedPath $p}
if ((Get-FileHash -LiteralPath "$evidence\ready.json").Hash -cne $Receipt) {throw 'Receipt mismatch'}
foreach($list in 'ready','check','inputs') { Assert-GuidedInputs @(Get-Content -LiteralPath "$evidence\$list.json" -Raw | ConvertFrom-Json) }
$kit=@('Rightpad.Face.Core.dll','TinyVideo.exe','Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll','locator.py','Rightpad.Face.EyeTrial.dll',
    'Rightpad.Face.EyeTrial.deps.json','Rightpad.Face.EyeTrial.runtimeconfig.json')
if (Compare-Object $kit @(Get-ChildItem -LiteralPath $check -Force | ForEach-Object Name) -CaseSensitive) {throw 'Unexpected kit'}
if (Test-Path -LiteralPath "$evidence\claimed") {throw 'Already claimed'}
Assert-GuidedCore
if (!$ShowOnce) {Write-Output 'PASS preflight package only, no launch';return}
if (![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
    throw 'One unambiguous Tail 2S is required'
}
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_TAIL_INSTANCE=''
$env:RIGHTPAD_EYETRIAL_ONCE=''
& $dotnet "$folder\candidate\check\Rightpad.Face.EyeTrial.dll" --control
if ($LASTEXITCODE -ne 0) {throw 'Receiver health could not be confirmed'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$check
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add("$check\Rightpad.Face.EyeTrial.dll")
$info.ArgumentList.Add('--panel')
$info.Environment['RIGHTPAD_EYETRIAL_ONCE']='EYE_TRIAL'
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['TEMP']="$folder\scratch"
$info.Environment['TMP']="$folder\scratch"
$info.Environment['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$child=[Diagnostics.Process]::Start($info)
try {
    $err=$child.StandardError.ReadToEndAsync()
    $unexpected=$false
    $offered=$false
    $closed=$false
    $model=$capture=$null
    $modelDone=$cameraDone=$complete=$false
    $schema='^RESULT seconds=\d{1,3} left=\d{1,5} right=\d{1,5} longestMs=\d{1,6},\d{1,6} releases=\d{1,5}'+
        ' lamps=\d{1,5},\d{1,5} matches=\d{1,5} gated=\d{1,5} other=\d{1,5},\d{1,5}'+
        ' losses=\d{1,5},\d{1,5} ms=\d{1,6}(,\d{1,6}){3} frames=\d{1,5} runs=\d{1,5},\d{1,5} pairs=\d{1,5},\d{1,5} changed=0'+
        ' free=\d{1,5}(,\d{1,5}){4},[01],[0234](,\d{1,5}){38}'+
        ' A=\d{1,5}(,\d{1,5}){98} B=\d{1,5}(,\d{1,5}){98} C=\d{1,5}(,\d{1,5}){98} D=\d{1,5}(,\d{1,5}){98}$'
    $result=''
    while ($null -ne ($line=$child.StandardOutput.ReadLine())) {
        if ($line -ceq 'READY panel=idle' -and !$offered) {$offered=$true;Write-Output $line}
        elseif ($offered -and $line -cmatch '^STAGE (starting|running|releasing|complete)$') {
            if ($line -ceq 'STAGE complete') {$complete=$true}
            Write-Output $line
        }
        elseif ($offered -and $line -cmatch '^STOP (starting|model|locator|camera|eyes|watch|desktop|control|cancelled|releasing|balance|panel)$') {Write-Output $line}
        elseif ($offered -and !$model -and $line -cmatch '^MODEL pid=(\d+) cpu=1 locator=1$') {$model=$Matches[1];Write-Output 'LOCATOR ready'}
        elseif ($offered -and !$capture -and $line -cmatch '^READY source=TailUhd60 pid=(\d+) width=3840 height=2160 rate=\d+/\d+ codec=[A-Z0-9]+ formats=\d+ flags=\d+$') {$capture=$Matches[1];Write-Output 'CAMERA ready'}
        elseif ($offered -and $line -cmatch '^(MODEL_)?EXIT pid=(\d+) ack=(True|False) forced=(True|False) code=(-?\d+)$') {
            $clean=$Matches[3] -ceq 'True' -and $Matches[4] -ceq 'False' -and $Matches[5] -ceq '0'
            if ($Matches[1]) {$modelDone=$clean -and $Matches[2] -ceq $model;Write-Output "LOCATOR released=$modelDone"}
            else {$cameraDone=$clean -and $Matches[2] -ceq $capture;Write-Output "CAMERA released=$cameraDone"}
        }
        elseif ($line -ceq 'STOP cancelled pending camera request') {Write-Output 'CAMERA cancelled'}
        elseif ($line -ceq 'CLOSED') {$closed=$true}
        elseif ($complete -and $modelDone -and $cameraDone -and !$result -and
            $line -cmatch $schema) {$result=$line}
        else { $unexpected=$true }
    }
    $child.WaitForExit()
    if ($unexpected -or !$closed -or $child.ExitCode -ne 0 -or $err.Result.Length -or !(Test-Path -LiteralPath "$evidence\claimed")) {throw 'Incomplete exit'}
    if ($complete -and !($modelDone -and $cameraDone)) {throw 'Missing clean exit'}
    if ($result) {Write-Output $result}
    Write-Output 'CLOSED'
} finally { $child.Dispose() }
