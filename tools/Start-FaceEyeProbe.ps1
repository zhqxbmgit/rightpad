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
$name='Rightpad.Face.EyeProbe'
$kit=@('TinyVideo.exe','locator.py','Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll',"$name.exe","$name.dll",
    "$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$live,"$folder\proof.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$folder\proof.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$manifest=@(Get-Content -LiteralPath "$folder\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $manifest
foreach($f in 'inputs.json','kits.json','verify.log','passed'){
    if("$ev\$f" -cnotin $manifest.Path){throw 'Missing evidence'}
}
if((Get-Content -LiteralPath "$ev\passed" -Raw).Trim() -cne 'EYE-PROBE-13.2' -or (Test-Path -LiteralPath "$ev\claimed")){throw 'Invalid or used session'}
$inputs=@(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
$kits=@(Get-Content -LiteralPath "$ev\kits.json" -Raw -Encoding utf8|ConvertFrom-Json)
if($PSCommandPath -inotIn $inputs.Path){throw 'Launcher not covered'}
function Confirm-ProbeKit {
    if((Compare-Object $kit @(Get-ChildItem -LiteralPath $live -Force | ForEach-Object Name) -CaseSensitive) -or
       (Compare-Object @($kit|ForEach-Object{"$live\$_"}) @($kits.Path | Where-Object { $_.StartsWith("$live\") }))){throw 'Changed kit'}
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $kits
}
Confirm-ProbeKit
Assert-GuidedCore


function Test-Report([string]$Json) {
    if($Json.Length -gt 25000 -or $Json -cnotmatch '^\{[a-zA-Z0-9".,:{}+\[\]-]+\}$'){throw 'Report size or type'}
    $r=ConvertFrom-Json -InputObject $Json -AsHashtable -Depth 10 -ErrorAction Stop
    if($r.version -ne 1 -or $r.complete -isnot [bool] -or $r.phases.Count -ne 8 -or $r.optics.Count -ne 2 -or
        $r.stages.Count -ne 9 -or $r.light.Count -ne 2 -or $r.tap.Count -ne 2 -or $r.release.Count -ne 2 -or
        $r.denied.Count -ne 8 -or $r.inferred -lt 0 -or $r.inferred -gt $r.cropped -or $r.cropped -gt $r.both -or
        $r.both -gt $r.face -or $r.face -gt $r.located -or $r.located -gt $r.received -or
        ($r.phases | Measure-Object -Sum).Sum -ne $r.inferred){throw 'Frame ledger'}
    foreach($i in 0,1){
        $o=$r.optics[$i]
        if($r.tap[$i] -ne $r.release[$i] -or $r.tap[$i] -gt $r.light[$i] -or
           $o.n -gt $r.inferred -or $o.marks -gt $o.n -or $o.same+$o.changes -ne $o.n){throw 'Eye ledger'}
    }
    $frames=0
    $cues=@(0,1,0,2,0,1,0,2,0)
    for($i=0;$i -lt 9;$i++){
        $b=$r.stages[$i]
        if($b.cue -ne $cues[$i] -or $b.n -lt 0 -or $b.eyes.Count -ne 2 -or $b.t.Count -ne 8 -or
           $b.avg.Count -ne 4 -or $b.peak.Count -ne 4 -or ($b.t|Measure-Object -Sum).Sum -ne $b.n){throw 'Cue ledger'}
        $frames+=$b.n
    }
    if($frames -gt $r.inferred){throw 'Repeated observation'}
}
function Read-ProbeReturn([string[]]$Lines) {
    if($Lines.Count -lt 2 -or $Lines[0] -cne 'READY probe' -or $Lines[-1] -cne 'CLOSED'){throw 'Missing close'}
    $model=$camera=$summary=''
    $modelDone=$cameraDone=$false
    for($i=1;$i -lt $Lines.Count-1;$i++){
        $line=$Lines[$i]
        if($summary){throw 'Unexpected trailing data'}
        if(!$model -and !$modelDone -and $line -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 locator=1$'){
            $model=$Matches[1]
        }elseif($model -and !$camera -and !$cameraDone -and $line -cmatch '^READY source=TailUhd60 pid=([1-9][0-9]*) width=3840 height=2160 rate=[0-9]+/[0-9]+ codec=[A-Z0-9]+ formats=[0-9]+ flags=[0-9]+$'){
            $camera=$Matches[1]
            if($camera -ceq $model){throw 'Worker identity'}
        }elseif($line -cmatch '^EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $camera -ceq $Matches[1]){
            $cameraDone=$true;$camera=''
        }elseif($line -cmatch '^MODEL_EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $model -ceq $Matches[1] -and !$camera){
            $modelDone=$true;$model=''
        }elseif($line -ceq 'STOP cancelled pending camera request' -and $model){
            continue
        }elseif($line.StartsWith('REPORT ') -and $cameraDone -and $modelDone){
            $summary=$line.Substring(7)
            Test-Report $summary
        }else{throw 'Unexpected response'}
    }
    if($camera -or $model){throw 'Missing release'}
    if($summary){return $summary}
}

if(!$Show){
    $source=@('READY probe','MODEL pid=10 cpu=1 locator=1',
        'READY source=TailUhd60 pid=11 width=3840 height=2160 rate=60/1 codec=NV12 formats=1 flags=0',
        'EXIT pid=11 ack=True forced=False code=0','MODEL_EXIT pid=10 ack=True forced=False code=0')
    $report=@(Get-Content -LiteralPath "$ev\verify.log" -Encoding utf8|Where-Object { $_.StartsWith('REPORT ') })
    if($report.Count -ne 1){throw 'No constructed report'}
    $good=$source+@($report[0],'CLOSED')
    if((Read-ProbeReturn $good) -cne $report[0].Substring(7) -or (Read-ProbeReturn ($source+@('CLOSED'))) -or
        (Read-ProbeReturn @('READY probe','CLOSED'))){throw 'Return check'}
    foreach($case in @(@(0,'READY actions'),@(1,'MODEL pid=11 cpu=1 locator=1'),@(3,'EXIT pid=13 ack=True forced=False code=0'),
        @(4,'MODEL_EXIT pid=10 ack=True forced=True code=0'),@(5,'REPORT {}'),@(5,$report[0].Replace('"version":1','"version":2')),
        @(5,$report[0].Replace('"cue":2','"cue":3')),@(5,$report[0].Replace('"inferred":','"inferred":9')),@(6,'OPEN'))){
        $bad=$good.Clone()
        $bad[$case[0]]=$case[1]
        try{$null=Read-ProbeReturn $bad}catch{continue}
        throw 'Malformed result accepted'
    }
    Write-Output 'PASS preflight, constructed report, discard, empty close and 9 invalid responses, no device or personal access'
    return
}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices|Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1){throw 'One unambiguous Tail 2S required'}

$release="$ev\release.log"

$info=[Diagnostics.ProcessStartInfo]::new("$live\$name.exe")
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$live
$info.RedirectStandardOutput=$info.RedirectStandardError=$true
$info.ArgumentList.Add('--panel')
$info.Environment['RIGHTPAD_EYE_PROBE']=$Task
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
        if($line -ceq 'READY probe'){Write-Output "READY probe pid=$($child.Id)"}
        if($line -cmatch '^READY source=TailUhd60 '){Write-Output 'READY camera'}
        if($line -cmatch '^(MODEL_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
            Write-Output $line
        }
    }
    $child.WaitForExit()
    Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
    if($child.ExitCode -ne 0 -or $err.Result.Length -or !(Test-Path -LiteralPath "$ev\claimed")){throw 'Incomplete session'}
    $result=Read-ProbeReturn $lines.ToArray()
    if($result){Write-Output "SHARED $result"}
    Write-Output 'CLOSED probe'
}finally{$child.Dispose()}
