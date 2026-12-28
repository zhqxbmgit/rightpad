# Render fresh, reviewable scripts into this task. The P4 files stay unchanged.
$utf8Bom=[Text.UTF8Encoding]::new($true)
$startText=[IO.File]::ReadAllText("$protection\Start.ps1")
$startText=Replace-Once $startText '$repo=(Resolve-Path "$PSScriptRoot\..\..\..").Path' ("`$repo='"+$repo+"'")
$startText=Replace-Once $startText 'Assert-RightpadPathSegment $Candidate' ('Assert-RightpadPathSegment $Candidate'+[Environment]::NewLine+
    'if(!$FreeDesktop -or $Candidate -ne '''+$Task+''' -or $TrialInstall -ne ''20261224-mtrial-r3''){throw ''Wrong P9 candidate, trial directory or desktop option''}')
$startText=Replace-Once $startText 'formal=$release' 'round=9; formal=$release'
$startText=Replace-Once $startText 'if($old.live -or' 'if($old.round -ne 9 -or $old.live -or'
$startText=Replace-Once $startText 'if($Live){' @'
if(!(Select-String -LiteralPath "$receiver\evidence\trial-tests.log" -Pattern '^PASS P9 three groups' -Quiet)){throw 'Missing P9 checks'}
if($Live){
'@
$guardText=[IO.File]::ReadAllText("$protection\Guard.ps1")
$guardText=Replace-Once $guardText '$s.motionMode -like ''M-R1 *8 ms*Q0-C*1000 Hz*''' '(Test-P9Mode $s.motionMode (Test-Flag ''go''))'
$guardText=Replace-Once $guardText 'function Get-StatusFor($p){' @'
function Test-P9Mode([string]$mode,[bool]$started){
    if($mode -eq 'P9 M-C · M8 · Tau 12 ms · 60 ms · Q0-C · 1000 Hz'){return $true}
    return $started -and ($mode -eq 'P9 Z-16 · M8 · Tau 16 ms · 64 ms · Q0-C · 1000 Hz' -or $mode -eq $plan.motion)
}
function Get-StatusFor($p){
'@
$guardText=Replace-Once $guardText 'function Preflight {' @'
function Preflight {
    if($plan.round -ne 9 -or !$plan.freeDesktop){throw 'P9 desktop plan required'}
'@
$guardText=Replace-Once $guardText 'if($Role -eq ''Inspect''){return}' @'
if(!(Test-P9Mode 'P9 M-C · M8 · Tau 12 ms · 60 ms · Q0-C · 1000 Hz' $false) -or
       (Test-P9Mode $plan.motion $false) -or !(Test-P9Mode $plan.motion $true) -or
       !(Test-P9Mode 'P9 Z-16 · M8 · Tau 16 ms · 64 ms · Q0-C · 1000 Hz' $true) -or
       (Test-P9Mode 'P9 M-C · bad' $true)){throw 'Mode guard checks failed'}
    if($Role -eq 'Inspect'){return}
'@
[IO.File]::WriteAllText("$guard\Start.ps1",$startText,$utf8Bom)
[IO.File]::WriteAllText("$guard\Guard.ps1",$guardText,$utf8Bom)
foreach($item in 'Identity.ps1','GuardChecks.ps1','Verify.cs'){
    [IO.File]::WriteAllText("$guard\$item",[IO.File]::ReadAllText("$protection\$item"),$utf8Bom)
}
& "$guard\GuardChecks.ps1" | Tee-Object -FilePath "$root\evidence\guard-checks.log"
