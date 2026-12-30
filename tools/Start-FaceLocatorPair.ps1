# Default preflight only. A new user-authorized session also requires -Show.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-continuity-r[1-9][0-9]*$')][string]$Task,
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
$live="$folder\candidate\once"
$name='Rightpad.Face.LocatorPair'
$kit=@('TinyVideo.exe','locator.py',"$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json")
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$live,"$folder\proof.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$folder\proof.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$manifest=@(Get-Content -LiteralPath "$folder\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $manifest
foreach($f in 'inputs.json','kits.json','offline.log','passed'){
    if("$ev\$f" -cnotin $manifest.Path){throw 'Missing evidence'}
}
if((Get-Content -LiteralPath "$ev\passed" -Raw).Trim() -cne 'PAIR-10.9' -or (Test-Path -LiteralPath "$ev\claimed")){throw 'Invalid or used session'}
$inputs=@(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
$kits=@(Get-Content -LiteralPath "$ev\kits.json" -Raw -Encoding utf8|ConvertFrom-Json)
if($PSCommandPath -inotIn $inputs.Path){throw 'Launcher not covered'}
function Confirm-ComparisonKit {
    if((Compare-Object $kit @(Get-ChildItem -LiteralPath $live -Force | ForEach-Object Name) -CaseSensitive) -or
       (Compare-Object @($kit|ForEach-Object{"$live\$_"}) @($kits.Path | Where-Object { $_.StartsWith("$live\") }))){throw 'Changed kit'}
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $kits
}
Confirm-ComparisonKit
Assert-GuidedCore


# The process pipes are private. Only report an explicitly handed-back
# aggregate after both owned workers have exited. No live data in log files.
function Read-PairReturn([string[]]$Lines) {
    if($Lines.Count -lt 3 -or $Lines[0] -cne 'READY compare' -or $Lines[-1] -cne 'CLOSED'){throw 'Missing panel receipt'}
    $model=$camera=$summary=''
    $stage=0
    for($i=1;$i -lt $Lines.Count-2;$i++){
        $s=$Lines[$i]
        if(!$stage -and $s -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 paired=serial$'){$model=$Matches[1];$stage=1}
        elseif($stage -eq 1 -and $s -cmatch '^READY source=TailUhd60 pid=([1-9][0-9]*) width=3840 height=2160 rate=\d+/\d+ codec=[A-Z0-9]+ formats=\d+ flags=\d+$'){
            $camera=$Matches[1]
            if($camera -ceq $model){throw 'Reused worker'}
            $stage=2
        }elseif($stage -eq 2 -and $s -ceq "EXIT pid=$camera ack=True forced=False code=0"){$stage=3}
        elseif($stage -in 1,3 -and $s -ceq "MODEL_EXIT pid=$model ack=True forced=False code=0"){$stage=4}
        elseif($stage -in 0,4 -and $s.StartsWith('SUMMARY ') -and !$summary -and $i -eq $Lines.Count-3){
            $summary=$s.Substring(8)
        }else{throw 'Unrecognized sequence or unclean release'}
    }
    if($stage -notin 0,4){throw 'Missing release'}
    if($Lines[-2] -ceq 'DISCARD' -and !$summary){return}
    if($Lines[-2] -cne 'SHARE' -or !$summary -or $summary.Length -gt 14000){throw 'Missing decision'}
    $data=ConvertFrom-Json -InputObject $summary
    if($data.end -cnotin 'complete','stopped','timeout','camera','locator','desktop','ended' -or
        $data.parts.Count -ne 9 -or $data.total.id -ne -1 -or
        (($data.total.n -gt 0 -or $data.end -eq 'complete') -and !$camera)){throw 'Invalid source'}
    $index=-1
    foreach($b in (@($data.total)+$data.parts)){
        if($b.id -ne $index -or $b.n -lt 0 -or $b.n -gt 9000 -or
            $b.both+$b.only1+$b.only2+$b.neither -ne $b.n -or $b.emptyBoth -gt $b.neither -or
            $b.one.ok -ne $b.both+$b.only1 -or $b.two.ok -ne $b.both+$b.only2 -or
            $b.one.two -ne 0 -or $b.late -gt $b.n){throw 'Invalid paired counts'}
        foreach($m in $b.one,$b.two){
            if($m.ok+$m.empty+$m.two+$m.bad -ne $b.n -or $m.outages -gt $b.n-$m.ok -or
                $m.empty -lt $b.emptyBoth -or $m.jump -gt $m.ok){throw 'Invalid observation counts'}
        }
        $index++
    }
    foreach($name in 'n','late','both','only1','only2','neither','emptyBoth'){
        if(($data.parts|Measure-Object -Property $name -Sum).Sum -ne $data.total.$name){throw 'Segment totals'}
    }
    return $summary
}
if(!$Show){
    $a='MODEL pid=1 cpu=1 paired=serial'
    $b='READY source=TailUhd60 pid=2 width=3840 height=2160 rate=60/1 codec=NV12 formats=4 flags=0'
    $c='EXIT pid=2 ack=True forced=False code=0'
    $d='MODEL_EXIT pid=1 ack=True forced=False code=0'
    $head=@('READY compare',$a,$b,$c,$d)
    foreach($tag in 'SAMPLE','FIXTURE'){
        $line=@(Get-Content "$ev\offline.log" -Encoding utf8|Where-Object {$_.StartsWith("$tag ")})
        if($line.Count -ne 1){throw 'Missing fixture'}
        $payload=$line[0].Substring($tag.Length+1)
        $good=$head+@("SUMMARY $payload",'SHARE','CLOSED')
        if((Read-PairReturn $good) -cne $payload){throw 'Fixture mismatch'}
        foreach($case in @(@(1,$a.Replace('serial','parallel')),@(2,$b.Replace('pid=2','pid=1')),
            @(3,$c.Replace('True','False')),@(4,$d.Replace('False','True')),@(5,'SUMMARY {}'),
            @(6,'DISCARD'),@(7,'SHARE'))){
            $bad=$good.Clone()
            $bad[$case[0]]=$case[1]
            try{$null=Read-PairReturn $bad}catch{continue}
            throw 'Unexpected return accepted'
        }
    }
    if((Read-PairReturn @('READY compare','DISCARD','CLOSED')) -or
        (Read-PairReturn ($head+@('DISCARD','CLOSED')))){throw 'Discard leak'}
    Write-Output 'PASS two opt-in summaries, two discard paths, fourteen rejection tests. No camera.'
    return
}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices|Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1){throw 'One unambiguous Tail 2S required'}

$release="$ev\release.log"
Confirm-ComparisonKit
$info=[Diagnostics.ProcessStartInfo]::new("$live\$name.exe")
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$live
$info.RedirectStandardOutput=$info.RedirectStandardError=$true
$info.ArgumentList.Add('--compare')
$info.Environment['RIGHTPAD_LOCATOR_PAIR']=$Task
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
        if($line -ceq 'READY compare'){Write-Output "READY compare pid=$($child.Id)"}
        if($line -cmatch '^READY source=TailUhd60 '){Write-Output 'READY camera'}
        if($line -cmatch '^(MODEL_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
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
    $result=Read-PairReturn $lines.ToArray()
    if($result){Write-Output ('SHARED '+$result)}else{Write-Output 'DISCARDED'}
    $lines.Clear()
    Write-Output 'CLOSED compare'
} finally {$child.Dispose()}
