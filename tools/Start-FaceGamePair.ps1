# Check identity and control before offering the one-time ordinary panel.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-gamepair-r[1-9][0-9]*$')][string]$Task,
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
$kit=@('CheckFrames.exe','FrameAccess.exe','TinyVideo.exe','Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll','locator.py','Rightpad.Face.GamePair.dll',
    'Rightpad.Face.GamePair.deps.json','Rightpad.Face.GamePair.runtimeconfig.json')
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
& $dotnet "$folder\candidate\check\Rightpad.Face.GamePair.dll" --control
if ($LASTEXITCODE -ne 0) {throw 'Receiver health could not be confirmed'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$check
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add("$check\Rightpad.Face.GamePair.dll")
$info.ArgumentList.Add('--panel')
$info.Environment['RIGHTPAD_GAME_ONCE']='PAIR'
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['TEMP']="$folder\scratch"
$info.Environment['TMP']="$folder\scratch"
$info.Environment['RIGHTPAD_GAME_FRAME_HASH']=(@(Get-Content -LiteralPath "$evidence\check.json" -Raw | ConvertFrom-Json) |
    Where-Object { $_.Path -ceq "$check\FrameAccess.exe" }).Hash
$info.Environment['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$child=[Diagnostics.Process]::Start($info)
try {
    $err=$child.StandardError.ReadToEndAsync()
    $offered=$false
    $closed=$false
    $model=$capture=$null
    $modelDone=$cameraDone=$complete=$false
    $pass='[0-9]{1,6}(?:,[0-9]{1,7}\.[0-9]{1,3}){5}(?:,[0-9]{1,6}){3}(?:,[0-9]{1,7}\.[0-9]{1,3}){2}'
    $schema='^RESULT off='+$pass+' on='+$pass+' work=[0-9]{1,6},[0-9]{1,5}\.[0-9],[0-9]{1,5}\.[0-9]{2} mouse=(Unknown|Same|Worse) view=(Unknown|Same|Worse) advice=(ControlFirst|CheckLoad|NeedFeel|Close|Variation|Incomplete)$'
    $result=''
    while ($null -ne ($line=$child.StandardOutput.ReadLine())) {
        if ($line -ceq 'READY guard=closed frames=120' -and !$offered) {$offered=$true;Write-Output $line}
        elseif ($line -cmatch '^BLOCK preflight -?[0-9]{1,10}$' -and !$offered) {Write-Output $line}
        elseif ($offered -and $line -cmatch '^STAGE (select|unavailable|armed|front|offWarm|off|offDrain|preparing|onWarm|on|onDrain|closing|complete)$') {
            if ($line -ceq 'STAGE complete') {$complete=$true}
            Write-Output $line
        }
        elseif ($offered -and $line -cmatch '^STOP [A-Za-z]{1,16} -?[0-9]{1,10}$') {Write-Output $line}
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
            ($line -cmatch $schema -or $line -ceq 'RESULT scene=unconfirmed')) {$result=$line}
        else {throw 'Unexpected output'}
    }
    $child.WaitForExit()
    if (!$closed -or $child.ExitCode -ne 0 -or $err.Result.Length -or !(Test-Path -LiteralPath "$evidence\claimed")) {throw 'Incomplete exit'}
    if ($result) {Write-Output $result}
    Write-Output 'CLOSED'
} finally { $child.Dispose() }
