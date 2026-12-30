# Default preflight only. A new user-authorized session also requires -Show.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [switch]$Show)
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
$live="$folder\candidate\once"
$name='Rightpad.Face.WideReview'
$kit=@('TinyVideo.exe','locator.py','Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll',"$name.exe","$name.dll",
    "$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
    'model.py','r4_alignment.py','alignment.py','teach.py','selection.py','enhance.py',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$live,"$folder\proof.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$folder\proof.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$manifest=@(Get-Content -LiteralPath "$folder\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $manifest
foreach($f in 'inputs.json','kits.json','verify.log','passed'){
    if("$ev\$f" -cnotin $manifest.Path){throw 'Missing evidence'}
}
if((Get-Content -LiteralPath "$ev\passed" -Raw).Trim() -cne 'RETEST-10.7' -or (Test-Path -LiteralPath "$ev\claimed")){throw 'Invalid or used session'}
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

# Validate a single sequence in memory. No summary is printed until the
# worker receipts, positive share, CPU disposal and process exit all agree.
function Read-WideReturn([string[]]$Lines) {
    if($Lines.Count -lt 6 -or $Lines[0] -cnotmatch '^TRAINER pid=([1-9][0-9]*)$'){throw 'Training entry'}
    if($Lines[1] -cne "TRAINER_EXIT pid=$($Matches[1]) ack=True forced=False code=0" -or
       $Lines[2] -cne 'CHECKED wide' -or $Lines[3] -cne 'READY retest' -or $Lines[-1] -cne 'CLOSED'){throw 'Missing release'}
    $model=$camera=$replay=''
    $released=0
    $reports=[Collections.Generic.List[string]]::new()
    $decision=$Lines[-2]
    for($i=4;$i -lt $Lines.Count-2;$i++){
        $line=$Lines[$i]
        if($replay){throw 'Trailing result'}
        if(!$model -and !$camera -and !$reports.Count -and !$released -and $line -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 locator=1$'){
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
            if($total[0] -lt 1 -or $total[0] -gt 360000 -or
               $checks[0] -gt $total[1] -or $checks[1] -gt $total[3]+$checks[2]){throw 'Invalid duration or background'}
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
        }elseif($reports.Count -eq 1 -and $line -cmatch '^REPLAY [0-9]{1,7}(?:,[0-9]{1,7}){21}$'){
            $v=[int[]]($line.Substring(7) -split ',')
            if($v[0] -lt 1728 -or $v[0] -gt 6144 -or $v[1]+$v[2] -gt 30 -or $v[3] -gt 24 -or $v[4] -gt 8 -or
                $v[5] -gt 918 -or $v[6] -gt 216 -or $v[7] -gt 60 -or $v[8]+$v[9] -gt 1890){throw 'Invalid replay'}
            $replay=$line
        }else{throw 'Unexpected output'}
    }
    if($camera -or $model){throw 'Missing worker exit'}
    if($decision -ceq 'DISCARD'){
        if($reports.Count -or $replay){throw 'Unrequested report'}
        return
    }
    if($decision -cne 'SHARE' -or !$replay -or $reports.Count -ne 1 -or $released -ne 1){throw 'Invalid close request'}
    $reports[0]
    $replay
}

function Read-ReviewReturn([string[]]$Lines){
    $diag=@($Lines | Where-Object { $_.StartsWith('DIAG ') })
    $core=@($Lines | Where-Object { !$_.StartsWith('DIAG ') })
    $ret=@(Read-WideReturn $core)
    if(!$ret.Count){
        if($diag.Count){throw 'Unrequested diagnostic'}
        return
    }
    if($diag.Count -ne 1 -or $Lines[-3] -cne $diag[0]){throw 'Missing diagnostic'}
    $json=$diag[0].Substring(5)
    if($json.Length -gt 40000 -or $json -cnotmatch '^\{[A-Za-z0-9"_. ,:{}+\[\]-]+\}$'){throw 'Malformed diagnostic'}
    $data=ConvertFrom-Json -InputObject $json -AsHashtable -Depth 10
    $row=$ret[0] -split ' '
    $totals=[int[]]($row[1] -split ',')
    $observed=[int[]]($row[5] -split ',')
    $recovery=$data.continuity
    if($data.version -ne 107 -or $data.inferred -ne $totals[1] -or $data.lost -ne $totals[2] -or
        $data.confirms -ne [int](($row[4] -split ',')[2]) -or ($data.phases -join ',') -cne ($observed[0..7] -join ',') -or
        $data.stages.Count -ne 9 -or $data.windows.overlap.Count -ne 10 -or $data.windows.sustained.Count -ne 9 -or
        $recovery.ByReason.Count -ne 10 -or $recovery.ByEpisode.Count -ne 10 -or $recovery.ManualCauses.Count -ne 5 -or
        ($recovery.ByEpisode|Measure-Object -Sum).Sum -ne $recovery.Episodes -or
        ($recovery.ByReason|Measure-Object -Sum).Sum -ne $recovery.Failures -or
        ($recovery.ManualCauses|Measure-Object -Sum).Sum -ne $recovery.Manual){throw 'Inconsistent diagnostic'}
    $stage=$data.review
    if($stage.reason -cnotin 'None','Repeated','Manual','Waiting','Unstable','Preparing' -or
       $stage.passed -isnot [bool] -or ($stage.passed -and ($stage.activeMs -lt 10000 -or $stage.stableMs -lt 2000)) -or
       (!$stage.passed -and ($data.guided.seen -gt 1 -or $data.complete)) -or
       $data.blink.rawLoss.Count -ne 10 -or ($data.blink.rawLoss | Measure-Object -Sum).Sum -ne $data.received -or
       ($totals[1] -eq 0 -and ($stage.reason -ceq 'None' -or $data.received -eq 0 -or $stage.passed -or
          $row[2] -cne '0,0,0,0,0,0,0,0,0,0,0,0,0,0' -or $row[3] -cne $row[2]))){throw 'Missing or invalid retest proof'}
    foreach($j in 0,1){
        $x=[int[]]($row[2+$j] -split ',')
        if($x[0] -ne $data.light[$j] -or $x[8] -ne $data.tap[$j] -or $x[12] -ne $data.release[$j]){throw 'Action mismatch'}
    }
    foreach($b in $data.stages){
        if($b.t.Count -ne 8 -or $b.n -ne ($b.t | Measure-Object -Sum).Sum){throw 'Stage mismatch'}
    }
    $ret
    $diag[0]
}

if(!$Show){
    $head=@('TRAINER pid=5','TRAINER_EXIT pid=5 ack=True forced=False code=0','CHECKED wide','READY retest')
    $source=@('MODEL pid=10 cpu=1 locator=1',
        'READY source=TailUhd60 pid=11 width=3840 height=2160 rate=60/1 codec=NV12 formats=1 flags=0',
        'EXIT pid=11 ack=True forced=False code=0','MODEL_EXIT pid=10 ack=True forced=False code=0')
    $rows=@(Get-Content -LiteralPath "$ev\verify.log" -Encoding utf8|Where-Object {$_ -cmatch '^(RESULT |REPLAY |SHARE$)'})
    $good=$head+$source+$rows+@('CLOSED')
    if(@(Read-WideReturn $good).Count -ne 2 -or
       @(Read-WideReturn ($head+@('DISCARD','CLOSED'))).Count -or
       @(Read-WideReturn ($head+$source+@('DISCARD','CLOSED'))).Count){throw 'Return check'}
    $diagnostic=@(Get-Content -LiteralPath "$ev\verify.log" -Encoding utf8|Where-Object { $_.StartsWith('DIAG ') })
    $full=$head+$source+@($rows[0],$rows[1])+$diagnostic+@('SHARE','CLOSED')
    if(@(Read-ReviewReturn $full).Count -ne 3 -or
       @(Read-ReviewReturn ($head+$source+@('DISCARD','CLOSED'))).Count){throw 'Generated diagnostic'}
    foreach($bad in @($good,($head+$source+$diagnostic+@('DISCARD','CLOSED')),
        ($full -creplace '"version":107','"version":103'),($full -creplace '"inferred":[0-9]+','"inferred":0'))){
        try {$null=Read-ReviewReturn $bad} catch {continue}
        throw 'Invalid diagnostic accepted'
    }
    $early=@(Get-Content -LiteralPath "$ev\verify.log" -Encoding utf8 | Where-Object { $_.StartsWith('FIXTURE ') } | ForEach-Object {$_.Substring(8)})
    $partial=$head+$source+@($early[0],$rows[1],$early[1],'SHARE','CLOSED')
    if(@(Read-ReviewReturn $partial).Count -ne 3){throw 'Early share'}
    $meta=ConvertFrom-Json -InputObject $early[1].Substring(5) -AsHashtable -Depth 10
    if($meta.review.reason -cne 'Waiting' -or $meta.review.passed -or $meta.blink.BeforeGap -ne 1){throw 'Guard or early stop missing'}
    $meta.review.reason='Preparing'
    $meta.phases=@(0)*8
    $meta.inferred=$meta.lost=$meta.confirms=0
    $meta.light=$meta.tap=$meta.release=@(0,0)
    $nothing=(@('0')*14)-join ','
    $empty=(@('0')*21)-join ','
    $zero="RESULT 8000,0,0,0 $nothing $nothing 0,0,0 $empty"
    $noData=$head+$source+@($zero,$rows[1],('DIAG '+($meta|ConvertTo-Json -Compress -Depth 10)),'SHARE','CLOSED')
    if(@(Read-ReviewReturn $noData).Count -ne 3){throw 'No frames review'}
    foreach($wrong in @(($noData -creplace '"reason":"Preparing"','"reason":"None"'),
       ($full -creplace '"activeMs":[0-9]+','"activeMs":12'),($partial -creplace '"seen":1','"seen":2'))){
        try {$null=Read-ReviewReturn $wrong} catch {continue}
        throw 'Inconsistent retest accepted'
    }
    $l='1,1,0,0,0,0,0,0,1,0,0,0,1,25'
    $r='2,2,0,0,0,0,0,0,0,0,1,1,1,300'
    $phases='65,5,10,0,0,0,0,0,20,5,5,0,0,0,0,0,0,0,0,3,0'
    $summary="RESULT 2500,80,0,1 $l $r 10,1,1 $phases"
    $good[8]=$summary
    if(@(Read-WideReturn $good).Count -ne 2){throw 'Tap and toggle'}
    foreach($case in @(@(0,'TRAINER pid=6'),@(1,'TRAINER_EXIT pid=5 ack=False forced=False code=0'),
        @(2,'REPLAY 1'),@(3,'READY desk'),@(4,'MODEL pid=11 cpu=1 locator=1'),@(6,'EXIT pid=12 ack=True forced=False code=0'),
        @(7,'MODEL_EXIT pid=10 ack=True forced=True code=0'),@(8,"RESULT 2500,2,0,1 $l $r 0,0,0 $phases"),
        @(8,"RESULT 2500,80,0,1 $l 2,2,0,0,0,0,0,0,0,0,1,1,0,300 0,0,0 $phases"),
        @(9,$summary),@(10,'DISCARD'),@(11,'SHARE'),@(8,"RESULT 2500,80,0,1 $l $r 81,1,1 $phases"),
        @(8,$summary.Replace('65,5,10','66,5,10')),@(8,$summary.Replace('20,5,5','20,6,5')),
        @(8,$summary.Replace('0,3,0','0,2,0')))){
        $bad=$good.Clone()
        $bad[$case[0]]=$case[1]
        try {$null=Read-WideReturn $bad} catch {continue}
        throw 'Invalid return accepted'
    }
    Write-Output 'PASS preflight with generated return, 8 valid and 23 invalid sequences. No personal or camera access.'
    return
}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices|Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1){throw 'One unambiguous Tail 2S required'}

$release="$ev\release.log"
Confirm-DeskKit
Assert-EaseIdle
$info=[Diagnostics.ProcessStartInfo]::new("$live\$name.exe")
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$live
$info.RedirectStandardOutput=$info.RedirectStandardError=$true
$info.ArgumentList.Add('--retest')
$info.Environment['RIGHTPAD_WIDE_RETEST']=$Task
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['CUDA_VISIBLE_DEVICES']='-1'
$info.Environment['DOTNET_EnableDiagnostics']='0'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$info.Environment['TEMP']=$info.Environment['TMP']="$folder\scratch"
$child=[Diagnostics.Process]::Start($info)
try{
    $err=$child.StandardError.ReadToEndAsync()
    $lines=[Collections.Generic.List[string]]::new()
    while($null -ne ($line=$child.StandardOutput.ReadLine())){
        $lines.Add($line)
        if($line -cmatch '^TRAINER pid=[0-9]+$' -or $line -ceq 'CHECKED wide'){Write-Output $line}
        if($line -ceq 'READY retest'){Write-Output "READY retest pid=$($child.Id)"}
        if($line -cmatch '^READY source=TailUhd60 '){Write-Output 'READY camera'}
        if($line -cmatch '^(TRAINER_|MODEL_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
            Write-Output $line
        }
    }
    $child.WaitForExit()
    Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
    if($child.ExitCode -ne 0 -or $err.Result.Length -or !(Test-Path -LiteralPath "$ev\claimed")){
        if($err.Result -cmatch '^STOP [A-Za-z0-9.]+[\r\n]*$'){Write-Output $err.Result.Trim()}
        throw "Incomplete trial, code $($child.ExitCode)"
    }
    $ret=@(Read-ReviewReturn $lines.ToArray())
    if(Get-ChildItem -LiteralPath "$folder\scratch\teach" -Recurse -Force -File){throw 'Unexpected training file'}
    if($ret.Count -eq 3){$ret;Write-Output 'SHARED'}else{Write-Output 'DISCARDED'}
    $lines.Clear()
    Write-Output 'CLOSED retest'
} finally {$child.Dispose()}
