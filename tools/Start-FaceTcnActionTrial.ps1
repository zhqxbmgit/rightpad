# Default preflight only. A new user-authorized session also requires -ShowOnce.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-onsetactions-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$folder="$root\test-results\$Task"
$ev="$folder\evidence"
$once="$folder\candidate\once"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$kit=@('TinyVideo.exe','locator.py','Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll','Rightpad.Face.TcnActionTrial.dll',
    'Rightpad.Face.TcnActionTrial.deps.json','Rightpad.Face.TcnActionTrial.runtimeconfig.json','Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$once,"$ev\ready.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$ev\ready.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$expected=@($kit|ForEach-Object{"$once\$_"})+@("$ev\inputs.json",$PSCommandPath,$dotnet)
$manifest=@(Get-Content -LiteralPath "$ev\ready.json" -Raw -Encoding utf8|ConvertFrom-Json)
if((Compare-Object $expected $manifest.Path) -or
    (Compare-Object $kit @(Get-ChildItem -LiteralPath $once -Force | ForEach-Object Name) -CaseSensitive) -or
    (Test-Path -LiteralPath "$ev\claimed")){throw 'Already used or changed kit'}
Assert-GuidedInputs $manifest
Assert-GuidedInputs @(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedCore

# Hold any consented result until both workers and the window are closed.
function Read-ActionSummary([string[]]$Lines) {
    if($Lines.Count -lt 2 -or $Lines[0] -cne 'READY actions' -or $Lines[-1] -cne 'CLOSED'){throw 'Missing close'}
    $model=$camera=$result=''
    $modelDone=$cameraDone=$cancelled=$false
    for($i=1;$i -lt $Lines.Count-1;$i++){
        $line=$Lines[$i]
        if($result){throw 'Trailing output'}
        if(!$model -and !$modelDone -and $line -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 locator=1$'){
            $model=$Matches[1]
        }elseif($model -and !$camera -and !$cameraDone -and
            $line -cmatch '^READY source=TailUhd60 pid=([1-9][0-9]*) width=3840 height=2160 rate=[0-9]+/[0-9]+ codec=[A-Z0-9]+ formats=[0-9]+ flags=[0-9]+$'){
            $camera=$Matches[1]
            if($model -ceq $camera){throw 'Invalid worker identity'}
        }elseif($line -cmatch '^EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $camera -ceq $Matches[1]){
            $cameraDone=$true;$camera=''
        }elseif($line -cmatch '^MODEL_EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $model -ceq $Matches[1] -and !$camera){
            $modelDone=$true;$model=''
        }elseif($line -ceq 'STOP cancelled pending camera request'){$cancelled=$true}
        elseif($line -cmatch '^RESULT ([0-9]{1,6}(?:,[0-9]{1,6}){3}) ([0-9]{1,6}(?:,[0-9]{1,6}){13}) ([0-9]{1,6}(?:,[0-9]{1,6}){13})$'){
            if(!$modelDone -or !$cameraDone -or $cancelled){throw 'Incomplete release'}
            $total=[int[]]($Matches[1] -split ',')
            if($total[0] -lt 500 -or $total[0] -gt 300000 -or $total[1] -lt 1){throw 'Invalid duration or frames'}
            $lights=0
            foreach($index in 2,3){
                $x=[int[]]($Matches[$index] -split ',')
                $lights+=$x[0]
                $matched=$x[1]+$x[2]
                $presses=$x[8]+$x[9]+$x[10]
                if($matched+$x[3]+$x[4]+$x[5]+$x[6] -ne $x[0] -or $matched+$x[7] -ne $presses+$x[11] -or
                    $x[11] -gt $x[10] -or $x[12] -ne $presses -or $x[13] -gt $total[0]+500){throw 'Invalid action totals'}
            }
            if($lights -gt $total[1]){throw 'Invalid lamp totals'}
            $result=$line
        }else{throw 'Unexpected action output'}
    }
    if($model -or $camera){throw 'Missing worker exit'}
    if($result){return $result}
}

if(!$ShowOnce){
    $prefix=@('READY actions','MODEL pid=10 cpu=1 locator=1',
        'READY source=TailUhd60 pid=11 width=3840 height=2160 rate=60/1 codec=NV12 formats=1 flags=0',
        'EXIT pid=11 ack=True forced=False code=0','MODEL_EXIT pid=10 ack=True forced=False code=0')
    $l='1,1,0,0,0,0,0,0,1,0,0,0,1,25'
    $r='2,2,0,0,0,0,0,0,0,0,1,1,1,300'
    $summary="RESULT 2500,80,0,1 $l $r"
    $good=$prefix+@($summary,'CLOSED')
    if((Read-ActionSummary $good) -cne $summary -or (Read-ActionSummary @('READY actions','CLOSED')) -or
        (Read-ActionSummary ($prefix+@('CLOSED')))){throw 'Return check'}
    foreach($case in @(@(0,'READY lamps'),@(1,'MODEL pid=11 cpu=1 locator=1'),@(3,'EXIT pid=12 ack=True forced=False code=0'),
        @(4,'MODEL_EXIT pid=10 ack=True forced=True code=0'),@(5,'LIGHTS 1,1,2,0'),@(5,"RESULT 2500,2,0,0 $l $r"),
        @(5,"RESULT 2500,80,0,1 $l 2,2,0,0,0,0,0,0,0,0,1,1,0,300"),@(6,$summary))){
        $bad=$good.Clone()
        $bad[$case[0]]=$case[1]
        try {$null=Read-ActionSummary $bad} catch {continue}
        throw 'Invalid return accepted'
    }
    Write-Output 'PASS preflight, 3 valid and 8 invalid returns, no device or personal data access'
    return
}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices|Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1){throw 'One unambiguous Tail 2S required'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$once
$info.RedirectStandardOutput=$info.RedirectStandardError=$true
$info.ArgumentList.Add("$once\Rightpad.Face.TcnActionTrial.dll")
$info.ArgumentList.Add('--onset-actions')
$info.Environment['RIGHTPAD_ACTION_ONCE']='OnsetActionsOnly'
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['CUDA_VISIBLE_DEVICES']='-1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$info.Environment['TEMP']=$info.Environment['TMP']="$folder\scratch"
$child=[Diagnostics.Process]::Start($info)
try{
    $err=$child.StandardError.ReadToEndAsync()
    $lines=[Collections.Generic.List[string]]::new()
    $release="$ev\release.log"
    while($null -ne ($line=$child.StandardOutput.ReadLine())){
        $lines.Add($line)
        if($line -ceq 'READY actions'){Write-Output "READY actions pid=$($child.Id)"}
        if($line -cmatch '^READY source=TailUhd60 '){Write-Output 'READY camera'}
        if($line -cmatch '^(MODEL_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
        }
    }
    $child.WaitForExit()
    Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
    if($child.ExitCode -ne 0 -or $err.Result.Length){
        if($err.Result.Trim() -cmatch '^STOP (desktop|loading|trial)$'){Write-Output $err.Result.Trim()}
        throw 'Incomplete session'
    }
    if(!(Test-Path -LiteralPath "$ev\claimed")){throw 'Unclaimed session'}
    Read-ActionSummary $lines.ToArray()
    Write-Output 'CLOSED actions'
}finally{$child.Dispose()}
