# Check identity and control before offering the one-time ordinary panel.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-tcntrial-r[1-9][0-9]*$')][string]$Task,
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
$kit=@('TinyVideo.exe','Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll','locator.py','teach.py','model.py','alignment.py','Rightpad.Face.TcnTrial.dll',
    'selection.py','Rightpad.Face.TcnTrial.deps.json','Rightpad.Face.TcnTrial.runtimeconfig.json')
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
$env:RIGHTPAD_TCNTRIAL_ONCE=''
& $dotnet "$folder\candidate\check\Rightpad.Face.TcnTrial.dll" --control
if ($LASTEXITCODE -ne 0) {throw 'Receiver health could not be confirmed'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$check
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add("$check\Rightpad.Face.TcnTrial.dll")
$info.ArgumentList.Add('--panel')
$info.Environment['RIGHTPAD_TCNTRIAL_ONCE']='TCN_TRIAL'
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
    $model=$capture=$trainer=''
    $modelDone=$cameraDone=$trainingDone=0
    $complete=$false
    $result=''
    $schema='\ATCN(?:0|1 ms=[0-9]{1,5} frames=[0-9]{1,5} gaps=[0-9]{1,5} single=[0-9]{1,5}(,[0-9]{1,5}){8}'+
        ' tcn=[0-9]{1,5}(,[0-9]{1,5}){8} recovery=[0-9]{1,5},[0-9]{1,5} denied=[0-9]{1,5}(,[0-9]{1,5}){7})'+
        ' teach=[0-5],([0-9]|1[0-6]),[0-8](,[0-2]){8} weak=[0-2] old=[0-5](,[0-5]){7} new=[0-5](,[0-5]){7}\z'
    while ($null -ne ($line=$child.StandardOutput.ReadLine())) {
        if ($line -ceq 'READY panel=idle' -and !$offered){$offered=$true;Write-Output $line}
        elseif ($offered -and $line -cmatch '^STEP (Preview|Prepare|Demo|ClosingDemo|Train|Check|Lights|ClosingLights|Done|Stopped|Fault)$'){
            Write-Output $line
        }
        elseif ($offered -and !$model -and $line -cmatch '^MODEL pid=(\d+) cpu=1 locator=1$'){
            $model=$Matches[1];Write-Output 'LOCATOR ready'
        }
        elseif ($offered -and !$capture -and $line -cmatch '^READY source=TailUhd60 pid=(\d+) width=3840 height=2160 rate=\d+/\d+ codec=[A-Z0-9]+ formats=\d+ flags=\d+$'){
            $capture=$Matches[1];Write-Output 'CAMERA ready'
        }
        elseif ($offered -and !$trainer -and $line -cmatch '^TRAINER pid=(\d+)$'){
            if ($modelDone -ne 1 -or $cameraDone -ne 1 -or $trainingDone -ne 0){$unexpected=$true}
            $trainer=$Matches[1];Write-Output 'TEACH ready'
        }
        elseif ($line -cmatch '^(MODEL_|TRAINER_)?EXIT pid=(\d+) ack=(True|False) forced=(True|False) code=(-?\d+)$'){
            $ok=$Matches[3] -ceq 'True' -and $Matches[4] -ceq 'False' -and $Matches[5] -ceq '0'
            if ($Matches[1] -ceq 'MODEL_'){
                $ok=$ok -and $model -ceq $Matches[2];$model='';if($ok){$modelDone++};Write-Output "LOCATOR released=$ok"
            }elseif ($Matches[1] -ceq 'TRAINER_'){
                $ok=$ok -and $trainer -ceq $Matches[2];$trainer='';if($ok){$trainingDone++};Write-Output "TEACH released=$ok"
            }else{
                $ok=$ok -and $capture -ceq $Matches[2];$capture='';if($ok){$cameraDone++};Write-Output "CAMERA released=$ok"
            }
        }
        elseif ($line -ceq 'STOP cancelled pending camera request') {Write-Output 'CAMERA cancelled'}
        elseif ($line -ceq 'STOP cancelled') {Write-Output $line}
        elseif ($line -ceq 'STAGE complete' -and !$complete){$complete=$true;Write-Output $line}
        elseif ($line -ceq 'CLOSED') {$closed=$true}
        elseif ($complete -and !$result -and $line -cmatch $schema) {$result=$line}
        else {$unexpected=$true}
    }
    $child.WaitForExit()
    if ($unexpected -or !$offered -or !$closed -or $child.ExitCode -ne 0 -or $err.Result.Length -or
        !(Test-Path -LiteralPath "$evidence\claimed")){throw 'Incomplete exit'}
    if($complete){
        $expected=if($result.StartsWith('TCN1 ')){2}else{1}
        if(!$result -or $model -or $capture -or $trainer -or $modelDone -ne $expected -or
            $cameraDone -ne $expected -or $trainingDone -ne 1 -or
            ($expected -eq 2) -ne $result.Contains(' teach=0,')){throw 'Incomplete release'}
        Write-Output $result
    }
    Write-Output 'CLOSED'
}finally{$child.Dispose()}
