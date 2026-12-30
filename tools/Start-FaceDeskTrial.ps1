# Default preflight only. A new user-authorized session also requires -Show.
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
$live="$folder\candidate\Live"
$name='Rightpad.Face.DeskTrial'
$kit=@('TinyVideo.exe','locator.py','Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll',"$name.exe","$name.dll",
    "$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$live,"$folder\proof.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$folder\proof.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$manifest=@(Get-Content -LiteralPath "$folder\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $manifest
foreach($f in 'inputs.json','kits.json','first.log','reopen.log','verify.log','passed'){
    if("$ev\$f" -cnotin $manifest.Path){throw 'Missing evidence'}
}
if((Get-Content -LiteralPath "$ev\passed" -Raw).Trim() -cne 'DESK-13.2' -or (Test-Path -LiteralPath "$ev\claimed")){throw 'Invalid or used session'}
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

# Only the launcher keeps results across process boundaries. Do not emit any
# user statistics until a SHARE followed by clean exit of the last window.
function Read-DeskReturn([string[]]$Lines) {
    if($Lines.Count -lt 3 -or $Lines[0] -cne 'READY desk' -or $Lines[-1] -cne 'CLOSED'){throw 'Missing close'}
    $model=$camera=$settings=$next=''
    $released=0
    $reports=[Collections.Generic.List[string]]::new()
    $decision=$Lines[-2]
    for($i=1;$i -lt $Lines.Count-2;$i++){
        $line=$Lines[$i]
        if($settings){throw 'Trailing result'}
        if(!$model -and !$camera -and !$reports.Count -and $line -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 locator=1$'){
            $model=$Matches[1]
        }elseif($model -and !$camera -and $line -cmatch '^READY source=TailUhd60 pid=([1-9][0-9]*) width=3840 height=2160 rate=[0-9]+/[0-9]+ codec=[A-Z0-9]+ formats=[0-9]+ flags=[0-9]+$'){
            $camera=$Matches[1]
            if($model -ceq $camera){throw 'Invalid worker identity'}
        }elseif($line -cmatch '^EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $camera -ceq $Matches[1]){
            $camera=''
            $released++
        }elseif($line -cmatch '^MODEL_EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $model -ceq $Matches[1] -and !$camera){
            $model=''
        }elseif($line -ceq 'STOP cancelled pending camera request' -and $model){
            continue
        }elseif(!$model -and !$camera -and $line -cmatch '^RESULT ([0-9]{1,7}(?:,[0-9]{1,7}){3}) ([0-9]{1,7}(?:,[0-9]{1,7}){13}) ([0-9]{1,7}(?:,[0-9]{1,7}){13}) ([0-9]{1,7}(?:,[0-9]{1,7}){2}) ([0-9]{1,7}(?:,[0-9]{1,7}){20})$'){
            $total=[int[]]($Matches[1] -split ',')
            $checks=[int[]]($Matches[4] -split ',')
            $observed=[int[]]($Matches[5] -split ',')
            if(($observed[0..7] | Measure-Object -Sum).Sum -ne $total[1]){throw 'Phase counts'}
            foreach($j in 0,1,2){if($observed[$j+8] -gt $observed[$j]){throw 'Phase lengths'}}
            if($total[0] -lt 1 -or $total[0] -gt 360000 -or $total[1] -lt 1 -or
               $checks[0] -gt $total[1] -or $checks[1] -gt $total[3]){throw 'Invalid duration or background'}
            $lights=0
            foreach($index in 2,3){
                $x=[int[]]($Matches[$index] -split ',')
                $lights+=$x[0]
                $matched=$x[1]+$x[2]
                $presses=$x[8]+$x[9]+$x[10]
                if($matched+$x[3]+$x[4]+$x[5]+$x[6] -ne $x[0] -or $matched+$x[7] -ne $presses+$x[11] -or
                    $x[11] -gt $x[10] -or $x[12] -ne $presses -or $x[13] -gt $total[0]+500){throw 'Invalid actions'}
            }
            if($lights -gt $total[1] -or $reports.Count -ge $released){throw 'Invalid lamp totals or missing release'}
            if($observed[19]+$observed[20] -ne $lights){throw 'Trigger counts'}
            $reports.Add($line)
        }elseif($line -cmatch '^SETTINGS [0-9]{1,7},[01],[012]$'){
            $settings=$line
        }else{throw 'Unexpected desk output'}
    }
    if($camera -or $model){throw 'Missing worker exit'}
    if($decision -ceq 'DISCARD'){
        if($reports.Count -or $settings){throw 'Unrequested report'}
    }elseif(!$settings){throw 'Missing setting check'}
    elseif($decision -cmatch '^REOPEN ([A-F0-9]{64})$'){$next=$Matches[1]}
    elseif($decision -cne 'SHARE'){throw 'Invalid close request'}
    return [pscustomobject]@{Reports=$reports.ToArray();Settings=$settings;Next=$next;Share=$decision -ceq 'SHARE'}
}

if(!$Show){
    $source=@('MODEL pid=10 cpu=1 locator=1',
        'READY source=TailUhd60 pid=11 width=3840 height=2160 rate=60/1 codec=NV12 formats=1 flags=0',
        'EXIT pid=11 ack=True forced=False code=0','MODEL_EXIT pid=10 ack=True forced=False code=0')
    $head=@('READY desk')+$source
    $l='1,1,0,0,0,0,0,0,1,0,0,0,1,25'
    $r='2,2,0,0,0,0,0,0,0,0,1,1,1,300'
    $phases='65,5,10,0,0,0,0,0,20,5,5,0,0,0,0,0,0,0,0,3,0'
    $summary="RESULT 2500,80,0,1 $l $r 10,1,1 $phases"
    $end=@('SETTINGS 1,1,0','SHARE','CLOSED')
    $good=$head+@($summary)+$end
    if(!(Read-DeskReturn $good).Share -or (Read-DeskReturn ($head+@('DISCARD','CLOSED'))).Share -or
       !(Read-DeskReturn (@('READY desk')+$end)).Share -or
       (Read-DeskReturn ($head+$source+@($summary,$summary)+$end)).Reports.Count -ne 2){throw 'Return check'}
    # Use actual constructed result lines, adding only the camera handshake absent from Verify.
    foreach($stage in 'first','reopen'){
        $lines=@(Get-Content -LiteralPath "$ev\$stage.log" -Encoding utf8 | Where-Object {$_ -cmatch '^(RESULT |SETTINGS |REOPEN |SHARE$)'})
        $work=@('READY desk')
        foreach($item in $lines){if($item.StartsWith('RESULT ')){$work+=$source}}
        $ret=Read-DeskReturn ($work+$lines+@('CLOSED'))
        if($stage -ceq 'first' -and (!$ret.Next -or $ret.Share -or $ret.Reports.Count -ne 1) -or
           $stage -ceq 'reopen' -and ($ret.Next -or !$ret.Share -or $ret.Reports.Count -ne 2)){throw 'Process round-trip'}
    }
    foreach($case in @(@(0,'READY lamps'),@(1,'MODEL pid=11 cpu=1 locator=1'),@(3,'EXIT pid=12 ack=True forced=False code=0'),
        @(4,'MODEL_EXIT pid=10 ack=True forced=True code=0'),@(5,'LIGHTS 1,1,2,0'),@(5,"RESULT 2500,2,0,1 $l $r 0,0,0 $phases"),
        @(5,"RESULT 2500,80,0,1 $l 2,2,0,0,0,0,0,0,0,0,1,1,0,300 0,0,0 $phases"),@(6,$summary),@(7,'DISCARD'),
        @(7,'REOPEN bad'),@(8,'SHARE'),@(5,"RESULT 2500,80,0,1 $l $r 81,1,1 $phases"),
        @(5,$summary.Replace('65,5,10','66,5,10')),@(5,$summary.Replace('20,5,5','20,6,5')),
        @(5,$summary.Replace('0,3,0','0,2,0')))){
        $bad=$good.Clone()
        $bad[$case[0]]=$case[1]
        try {$null=Read-DeskReturn $bad} catch {continue}
        throw 'Invalid return accepted'
    }
    Write-Output 'PASS preflight, two constructed process returns, 4 valid and 15 invalid controls, no device or personal access'
    return
}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices|Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1){throw 'One unambiguous Tail 2S required'}

$release="$ev\release.log"
$previous=''
$pending=[Collections.Generic.List[string]]::new()
do {
    Confirm-DeskKit
    $info=[Diagnostics.ProcessStartInfo]::new("$live\$name.exe")
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WorkingDirectory=$live
    $info.RedirectStandardOutput=$info.RedirectStandardError=$true
    $info.ArgumentList.Add('--panel')
    $info.Environment['RIGHTPAD_DESK_TRIAL']=$Task
    [void]$info.Environment.Remove('RIGHTPAD_DESK_PREVIOUS')
    if($previous){$info.Environment['RIGHTPAD_DESK_PREVIOUS']=$previous}
    $info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
    $info.Environment['CUDA_VISIBLE_DEVICES']='-1'
    $info.Environment['DOTNET_PROCESSOR_COUNT']='2'
    $info.Environment['TEMP']=$info.Environment['TMP']="$folder\scratch"
    $child=[Diagnostics.Process]::Start($info)
    try{
        $err=$child.StandardError.ReadToEndAsync()
        $lines=[Collections.Generic.List[string]]::new()
        while($null -ne ($line=$child.StandardOutput.ReadLine())){
            $lines.Add($line)
            if($line -ceq 'READY desk'){Write-Output "READY desk pid=$($child.Id)"}
            if($line -cmatch '^READY source=TailUhd60 '){Write-Output 'READY camera'}
            if($line -cmatch '^(MODEL_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
                Add-Content -LiteralPath $release -Value $line -Encoding utf8
                Write-Output $line
            }
        }
        $child.WaitForExit()
        Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
        if($child.ExitCode -ne 0 -or $err.Result.Length -or !(Test-Path -LiteralPath "$ev\claimed")){throw 'Incomplete session'}
        $ret=Read-DeskReturn $lines.ToArray()
        foreach($value in $ret.Reports){$pending.Add($value)}
        if($ret.Settings){$pending.Add($ret.Settings)}
        $previous=$ret.Next
    } finally {$child.Dispose()}
}while($previous)
if($ret.Share){
    if(!($pending -cmatch '^RESULT ')){throw 'No complete result'}
    $pending.ToArray()
    Write-Output 'SHARED'
}
$pending.Clear()
Write-Output 'CLOSED desk'
