# Default preflight only. A new user-authorized session also requires -ShowOnce.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-onset-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$folder="$root\test-results\$Task"
$ev="$folder\evidence"
$once="$folder\candidate\once"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$kit=@('TinyVideo.exe','teach.py','model.py','alignment.py','r4_alignment.py','selection.py','locator.py','Rightpad.Face.Portable.dll','Rightpad.Face.Onset.dll',
    'Rightpad.Face.Onset.deps.json','Rightpad.Face.Onset.runtimeconfig.json','Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$once,"$ev\ready.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$ev\ready.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$expected=@($kit|ForEach-Object{"$once\$_"})+@("$ev\inputs.json","$ev\generated.log",$PSCommandPath,$dotnet)
$manifest=@(Get-Content -LiteralPath "$ev\ready.json" -Raw -Encoding utf8|ConvertFrom-Json)
if((Compare-Object $expected $manifest.Path) -or
    (Compare-Object $kit @(Get-ChildItem -LiteralPath $once -Force | ForEach-Object Name) -CaseSensitive) -or
    (Test-Path -LiteralPath "$ev\claimed")){throw 'Already used or changed kit'}
Assert-GuidedInputs $manifest
Assert-GuidedInputs @(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedCore

# Release only consented totals after a clean shutdown. No tally is logged.
function Read-OnsetSummary([string[]]$Lines){
    if($Lines.Count -lt 6 -or $Lines[0] -cne 'PREPARE onset' -or
        $Lines[1] -cnotmatch '^TRAINER pid=([1-9][0-9]*)$'){throw 'Missing trainer'}
    $trainer=$Matches[1]
    if($Lines[2] -cne "TRAINER_EXIT pid=$trainer ack=True forced=False code=0" -or
        $Lines[3] -cne 'VERIFIED CPU' -or $Lines[4] -cne 'READY onset' -or $Lines[-1] -cne 'CLOSED'){throw 'Startup or close mismatch'}
    $model=$cam=$result=''
    $modelDone=$camDone=$stopped=$false
    for($i=5;$i -lt $Lines.Count-1;$i++){
        $line=$Lines[$i]
        if($result){throw 'Trailing output'}
        if(!$model -and !$modelDone -and $line -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 locator=1$'){
            $model=$Matches[1]
        }elseif(!$cam -and !$camDone -and $line -cmatch '^READY source=TailUhd60 pid=([1-9][0-9]*) width=3840 height=2160 rate=[0-9]+/[0-9]+ codec=[A-Z0-9]+ formats=[0-9]+ flags=[0-9]+$'){
            $cam=$Matches[1]
        }elseif($line -cmatch '^MODEL_EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $model -ceq $Matches[1]){
            $modelDone=$true;$model=''
        }elseif($line -cmatch '^EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $cam -ceq $Matches[1]){
            $camDone=$true;$cam=''
        }elseif($line -ceq 'STOP cancelled pending camera request'){$stopped=$true}
        elseif($line -cmatch '^LIGHTS ([0-9]{1,5}),([0-9]{1,5}),([1-9][0-9]{0,4}),([0-9]{1,5})$'){
            if(([int]$Matches[1]+[int]$Matches[2]) -gt [int]$Matches[3]){throw 'Invalid counts'}
            $result=$line
        }else{throw 'Unexpected output'}
    }
    if($model -or $cam -or ($result -and (!$modelDone -or !$camDone -or $stopped))){throw 'Incomplete release'}
    if($result){return $result}
}
if(!$ShowOnce){
    $start=@('PREPARE onset','TRAINER pid=9','TRAINER_EXIT pid=9 ack=True forced=False code=0','VERIFIED CPU','READY onset')
    $release=@('MODEL pid=10 cpu=1 locator=1','READY source=TailUhd60 pid=11 width=3840 height=2160 rate=60/1 codec=NV12 formats=1 flags=0',
        'EXIT pid=11 ack=True forced=False code=0','MODEL_EXIT pid=10 ack=True forced=False code=0')
    $good=$start+$release+@('LIGHTS 1,1,288,0','CLOSED')
    if((Read-OnsetSummary $good) -cne 'LIGHTS 1,1,288,0' -or (Read-OnsetSummary ($start+@('CLOSED'))) -or
        (Read-OnsetSummary ($start+$release+@('CLOSED')))){throw 'Invalid return'}
    foreach($test in @(@(2,'TRAINER_EXIT pid=8 ack=True forced=False code=0'),@(3,'READY onset'),
        @(7,'EXIT pid=12 ack=True forced=False code=0'),@(8,'MODEL_EXIT pid=10 ack=True forced=True code=0'),
        @(9,'SAVED 1,2,3'),@(9,'LIGHTS 1,3,1,0'),@(10,'UNKNOWN'))){
        $bad=$good.Clone()
        $bad[$test[0]]=$test[1]
        try{$null=Read-OnsetSummary $bad}catch{continue}
        throw 'Unexpected acceptance'
    }
    Write-Output 'PASS preflight, 3 valid and 7 invalid returns, no devices, no personal data'
    return
}
Assert-EaseIdle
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
$info.ArgumentList.Add("$once\Rightpad.Face.Onset.dll")
$info.ArgumentList.Add('--onset')
$info.Environment['RIGHTPAD_ONSET_ONCE']='MemoryLamps'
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
        if($line -in 'PREPARE onset','VERIFIED CPU','READY onset' -or $line -cmatch '^(TRAINER|MODEL) pid=|^READY source=TailUhd60 '){
            Write-Output $line
        }
        if($line -cmatch '^(MODEL_|TRAINER_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
            Write-Output $line
        }
    }
    $child.WaitForExit()
    Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
    if($child.ExitCode -ne 0 -or $err.Result.Length){
        if($err.Result -cmatch '^STOP [a-z]+ [A-Za-z0-9]+[\r\n]*$'){Write-Output $err.Result.Trim()}
        throw "Onset ended abnormally, exit $($child.ExitCode)"
    }
    if(!(Test-Path -LiteralPath "$ev\claimed")){throw 'Unclaimed session'}
    Read-OnsetSummary $lines.ToArray()
    Write-Output 'CLOSED onset'
}finally{$child.Dispose()}
