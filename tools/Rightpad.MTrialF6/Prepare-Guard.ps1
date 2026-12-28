# PowerShell 7. Render a pinned, inspection-only-by-default launcher for this trial.
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\ArtifactPaths.ps1"
$repo=$script:RightpadSourceRoot
$base=Get-RightpadArtifactRoot
$task='20261224-mtrial-r19'
$root="$base\test-results\$task"
$e="$root\evidence"
$pin='20B2BEA074FC95FC3291C5D33487B185AAB537B78BB0483BB6ABE92705F20312'
$check="$base\test-results\20261224-m-f6-check-r19\evidence\passed.txt"
if((Get-FileHash "$root\candidate\Release\Rightpad.Receiver.dll").Hash -ne $pin -or
    (Get-Content $check -Raw).Trim() -ne "PASS $task $pin" -or
    !(Select-String "$e\windows-tests.log" -Pattern '^RESULT total=976 passed=976 failed=0$' -Quiet) -or
    !(Select-String "$e\windows-tests.log" -Pattern '^PASS dual gain: historical observation archive' -Quiet) -or
    !(Select-String "$e\lake-replay.log" -Pattern '^steps=43410 contacts=63 err01=0 err03=0 ' -Quiet) -or
    !(Select-String "$e\upgrade.log" -Pattern '^PASS fields=26 .* legacyMode=C_Z1' -Quiet)){throw 'Regression or binding failed'}
$guard=(New-Item "$root\guard" -ItemType Directory).FullName
$source="$repo\tools\Rightpad.MTrial\Safety"
function Replace-Once([string]$inputText,[string]$anchor,[string]$replacement){
    if($inputText.IndexOf($anchor) -lt 0 -or $inputText.IndexOf($anchor) -ne $inputText.LastIndexOf($anchor)){throw "Check anchor $anchor"}
    return $inputText.Replace($anchor,$replacement)
}
$start=[IO.File]::ReadAllText("$source\Start.ps1")
$start=Replace-Once $start '$repo=(Resolve-Path "$PSScriptRoot\..\..\..").Path' ('$repo='''+$repo+'''')
$start=Replace-Once $start 'Assert-RightpadPathSegment $Candidate' @'
Assert-RightpadPathSegment $Candidate
if(!$FreeDesktop -or $Candidate -ne '20261224-mtrial-r19' -or $TrialInstall -ne '20261224-mtrial-r3'){throw 'Wrong F6 package'}
'@
$start=Replace-Once $start 'formal=$release' 'round=19; formal=$release'
$start=Replace-Once $start '961 passed=961' '976 passed=976'
$start=Replace-Once $start 'PASS MTrial isolated checks' 'PASS F6 lease, startup lock, cold 03/01, custom M 500 switches'
$start=Replace-Once $start 'if($old.live -or' 'if($old.round -ne 19 -or $old.live -or'
$start=Replace-Once $start 'if($Live){' @'
if($plan.testHash -ne '20B2BEA074FC95FC3291C5D33487B185AAB537B78BB0483BB6ABE92705F20312'){throw 'F6 binary changed'}
if($Live){
'@
$worker=[IO.File]::ReadAllText("$source\Guard.ps1")
$worker=Replace-Once $worker '进入甲组前' '进入临时体验前'
$worker=Replace-Once $worker '$s.motionMode -like ''M-R1 *8 ms*Q0-C*1000 Hz*''' '(Test-F6Mode $s (Test-Flag ''go''))'
$worker=Replace-Once $worker 'function Get-StatusFor($p){' @'
function Test-F6Mode($s,[bool]$started){
    if(!$s){return $false}
    if($s.activeTouchMode -eq 'SmoothBrake' -and $s.smoothBrake.IsValid){
        if(!$started){
            return $s.nativeOutputCadence -eq '250 Hz' -and $s.motionMode -eq 'M — 平滑轻刹 · 16 ms · 1.25 · 250 Hz' -and
                $s.smoothBrake.TauMs -eq 16 -and $s.smoothBrake.Brake -eq 1.25
        }
        return $s.nativeOutputCadence -in @('250 Hz','500 Hz') -and $s.motionMode -like ('M — 平滑轻刹 · * · '+$s.nativeOutputCadence)
    }
    if(!$started -or $s.nativeOutputCadence -ne '250 Hz' -or $null -ne $s.smoothBrake){return $false}
    return ($s.activeTouchMode -eq 'SteadyFollow' -and $s.motionMode -eq '03 稳速跟手 · 重建 12 ms · 4 ms / 250 Hz · 有限收尾') -or
        ($s.activeTouchMode -eq 'ReducedInertia' -and $s.motionMode -eq '01 适度减惯性原版 · 重建 12 ms · 4 ms / 250 Hz · 有限收尾')
}
function Get-StatusFor($p){
'@
$worker=Replace-Once $worker 'function Preflight {' @'
function Preflight {
    if($plan.round -ne 19 -or !$plan.freeDesktop){throw 'Wrong trial plan'}
    $samples=@(Get-Content -LiteralPath "$root\f6-samples.jsonl" -Encoding UTF8 | ForEach-Object {$_|ConvertFrom-Json})
    if($samples.Count -ne 5){throw 'Missing F6 snapshots'}
    foreach($item in $samples){
        if(!(Test-F6Mode $item $true) -or (Test-F6Mode $item $false)){throw 'Unexpected motion mode acceptance'}
    }
    $samples[0].motionMode='M — 平滑轻刹 · 16 ms · 1.25 · 250 Hz'
    $samples[0].nativeOutputCadence='250 Hz'
    if(!(Test-F6Mode $samples[0] $false)){throw 'Entry failed'}
    $samples[2].nativeOutputCadence='500 Hz'
    $samples[3].nativeOutputCadence='500 Hz'
    if((Test-F6Mode $samples[2] $true) -or (Test-F6Mode $samples[3] $true)){throw 'Wrong Lake clock accepted'}
'@
$start=$start.Replace("'Guard.ps1','Identity.ps1','Verify.cs'","'Guard.ps1','Identity.ps1','Verify.cs','f6-samples.jsonl'")
$enc=[Text.UTF8Encoding]::new($true)
[IO.File]::WriteAllText("$guard\Start.ps1",$start,$enc)
[IO.File]::WriteAllText("$guard\Guard.ps1",$worker,$enc)
foreach($n in 'Identity.ps1','GuardChecks.ps1','Verify.cs'){
    [IO.File]::WriteAllText("$guard\$n",[IO.File]::ReadAllText("$source\$n"),$enc)
}
Copy-Item "$e\smooth-diagnostics\flight-recorder.log" "$guard\f6-samples.jsonl"
& "$guard\GuardChecks.ps1" | Tee-Object "$e\guard-checks.log"
$pin | Set-Content "$e\passed.txt" -Encoding ascii
$paths=@($check,"$repo\tools\Invoke-Development.ps1","$repo\tools\New-RecoveryBackup.ps1","$repo\tools\Recovery.ps1",
    "$e\candidate.json","$e\windows-tests.log","$e\trial-tests.log","$e\upgrade.log","$e\lake-replay.log") +
    @(Get-ChildItem $guard,$PSScriptRoot,$source -File | ForEach-Object FullName)
$paths | ForEach-Object {Get-FileHash -LiteralPath $_} | ConvertTo-Json | Set-Content "$e\trial-sources.json" -Encoding utf8
Write-Output "F6 guard package verified $guard"
