# Render fresh, reviewable scripts into this task. The P4 files stay unchanged.
$utf8Bom=[Text.UTF8Encoding]::new($true)
$startText=[IO.File]::ReadAllText("$protection\Start.ps1")
$startText=Replace-Once $startText '$repo=(Resolve-Path "$PSScriptRoot\..\..\..").Path' ("`$repo='"+$repo+"'")
$startText=Replace-Once $startText 'Assert-RightpadPathSegment $Candidate' ('Assert-RightpadPathSegment $Candidate'+[Environment]::NewLine+
    'if(!$FreeDesktop -or $Candidate -ne '''+$Task+''' -or $TrialInstall -ne ''20261224-mtrial-r3''){throw ''Wrong Inertia candidate, trial directory or desktop option''}')
$startText=Replace-Once $startText 'formal=$release' 'round=11; formal=$release'
$startText=Replace-Once $startText 'if($old.live -or' 'if($old.round -ne 11 -or $old.live -or'
$startText=Replace-Once $startText 'if($Live){' @'
if(!(Select-String -LiteralPath "$receiver\evidence\trial-tests.log" -Pattern '^PASS Inertia four groups' -Quiet)){throw 'Missing Inertia checks'}
if($Live){
'@
$guardText=[IO.File]::ReadAllText("$protection\Guard.ps1")
$guardText=Replace-Once $guardText '进入甲组前' '进入原版前'
$guardText=Replace-Once $guardText '$s.motionMode -like ''M-R1 *8 ms*Q0-C*1000 Hz*''' '(Test-InertiaMode $s.motionMode (Test-Flag ''go''))'
$guardText=Replace-Once $guardText 'function Get-StatusFor($p){' @'
function Test-InertiaMode([string]$mode,[bool]$started){
    if($mode -eq $plan.motion){return $true}
    return $started -and $mode -in @('Trial light Tau16 earned · 4 ms / 250 Hz nominal',
        'Trial medium Tau12 earned · 4 ms / 250 Hz nominal','Trial strong Tau8 earned · 4 ms / 250 Hz nominal')
}
function Get-StatusFor($p){
'@
$guardText=Replace-Once $guardText 'function Preflight {' @'
function Preflight {
    if($plan.round -ne 11 -or !$plan.freeDesktop){throw 'Inertia desktop plan required'}
'@
$guardText=Replace-Once $guardText 'if($Role -eq ''Inspect''){return}' @'
if(!(Test-InertiaMode $plan.motion $false) -or
       (Test-InertiaMode 'Trial light Tau16 earned · 4 ms / 250 Hz nominal' $false) -or
       !(Test-InertiaMode 'Trial light Tau16 earned · 4 ms / 250 Hz nominal' $true) -or
       !(Test-InertiaMode 'Trial medium Tau12 earned · 4 ms / 250 Hz nominal' $true) -or
       !(Test-InertiaMode 'Trial strong Tau8 earned · 4 ms / 250 Hz nominal' $true) -or
       (Test-InertiaMode 'Trial A 8ms 160000 earned · 4 ms / 250 Hz nominal' $true)){throw 'Mode guard checks failed'}
    if($Role -eq 'Inspect'){return}
'@
[IO.File]::WriteAllText("$guard\Start.ps1",$startText,$utf8Bom)
[IO.File]::WriteAllText("$guard\Guard.ps1",$guardText,$utf8Bom)
foreach($item in 'Identity.ps1','GuardChecks.ps1','Verify.cs'){
    [IO.File]::WriteAllText("$guard\$item",[IO.File]::ReadAllText("$protection\$item"),$utf8Bom)
}
& "$guard\GuardChecks.ps1" | Tee-Object -FilePath "$root\evidence\guard-checks.log"
