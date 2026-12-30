# Only called on the just-assembled local package. The real workers never
# load this script or the text containing the return path.
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
. "$root\Identity.ps1"
. "$root\F7Package.ps1"
. "$root\Checks.ps1"
. "$root\PhoneProtection.ps1"
$plan=Get-Content -LiteralPath "$root\plan.json" -Raw -Encoding UTF8|ConvertFrom-Json
if ($plan.live -isnot [bool] -or $plan.live){throw 'Checks require an offline plan'}
Assert-PhonePaths
$manifest=Get-Content -LiteralPath "$($plan.backup)\manifest.json" -Raw -Encoding UTF8|ConvertFrom-Json
$parent=Split-Path $plan.backup -Parent
$receipt=Get-Content -LiteralPath "$parent\receipt.json" -Raw -Encoding UTF8|ConvertFrom-Json
function Confirm-Case([bool]$ok,[string]$label){
    if (!$ok){throw "Failed $label"}
    Write-Output "PASS $label"
}
function Confirm-Refused([scriptblock]$probe,[string]$reason){
    $denied=$false
    try { $null=& $probe }catch{$denied=$_.Exception.Message -ceq $reason}
    Confirm-Case $denied $reason
}
foreach($target in 'settingsTarget','releaseTarget','launcher','target'){
    $record=if($target -eq 'target'){$receipt}else{$manifest}
    $saved=$record.$target
    $record.$target="$saved.wrong"
    Confirm-Refused {Assert-F7Targets $manifest $receipt $parent} 'Incorrect recovery targets or membership'
    $record.$target=$saved
}
Confirm-Refused {Assert-F7Snapshot $plan.snapshot ('0'*64)} 'Stale backup receipt'
Confirm-Refused {Assert-PhoneBuild $plan.build ('0'*64)} 'Unverified build'
$plan.faceOutput=$true
Confirm-Refused {Assert-PhonePaths} 'Plan does not match this exact rollback pair'
$plan.faceOutput=$false
Confirm-Case (!(Test-Rescue $false $false $true 25 1 0 5)) 'normal heartbeat'
Confirm-Case (Test-Rescue $true $false $false 2 0 0) 'owner gone'
Confirm-Case (Test-Rescue $false $false $false 81 0 0) 'start deadline'
Confirm-Case (Test-Rescue $false $false $true 40 10 0 11) 'stale heartbeat'
Confirm-Case (Test-Rescue $false $false $true 75 1 0 35) 'post-check deadline despite heartbeats'
Confirm-Case (Test-Rescue $false $false $true 120 1 0 3) 'absolute deadline despite heartbeats'
Confirm-Case (Test-Rescue $false $false $true 25 -1 0 3) 'future heartbeat'
Confirm-Case (!(Test-Rescue $false $true $true 130 2 4 38)) 'return in progress'
Confirm-Case (Test-Rescue $false $true $true 135 2 49 43) 'return stalled'
Confirm-Case (Test-Rescue $true $true $true 25 1 1 3) 'lost during return'

$tokens=$errors=$null
$tree=[Management.Automation.Language.Parser]::ParseFile("$root\ReturnFunctions.txt",[ref]$tokens,[ref]$errors)
if ($errors){throw $errors}
function Get-ReturnBody([string]$method){
    $fn=$tree.Find({param($x) $x -is [Management.Automation.Language.FunctionDefinitionAst] -and $x.Name -ceq $method},$false)
    if (!$fn){throw "No function $method"}
    return $fn.Extent.Text
}
# Replace the entire process-interaction prefix with a fake observation.
# Only the post-exit restore sequence and readiness check can run in this fixture.
$body=Get-ReturnBody 'Return-Original'
$index=$body.IndexOf('    if(!$p){')
if($index -lt 0){throw 'Return sequence changed'}
$body='function Return-Original { $p=$null; '+$body.Substring($index)
if ($body -match 'Kill|EventWaitHandle|Process\]|Stop-Process|Start-Process|Copy-Item'){throw 'Process control in fake'}
. ([scriptblock]::Create($body))
. ([scriptblock]::Create((Get-ReturnBody 'Get-StatusFor')))
function Health {return $script:status}
$status=@{inputDesktopReadSucceeded=$true;inputDesktopName='Default';nativeOutputCadence='250 Hz';activeTouchMode='SmoothBrake';gamepadFailures=0}
Confirm-Case ([bool](Get-StatusFor $null)) 'cold F7 ready'
$status.gamepadFailures=1
Confirm-Case (!(Get-StatusFor $null)) 'device failure'
$status.gamepadFailures=0
$status.inputDesktopName='Other'
Confirm-Case (!(Get-StatusFor $null)) 'wrong input desktop'
$status.inputDesktopName='Default'
$status.activeTouchMode='SteadyFollow'
Confirm-Case ([bool](Get-StatusFor $null)) 'cold 03 ready'
$status.activeTouchMode='ReducedInertia'
Confirm-Case ([bool](Get-StatusFor $null)) 'cold 01 ready'
$plan=@{formal='mock';exe='mock.exe';old='mock';settings='fake';identity='fake';settingsHash='same';identityHash='same';hash='mock'}
function AssertPackage { $script:steps+='package' }
function Wait-PortsFree { $script:steps+='ports'; if($case -eq 'busy'){throw 'busy'} }
function Open-App($path,$arguments,[bool]$channel) {
    if ($path -cne 'mock.exe' -or $arguments -or $channel){throw 'Wrong launch'}
    $script:steps+='bare'
    return @{Id=99;StartTime=[datetime]::UtcNow}
}
function Wait-Healthy { $script:steps+='health';return @{} }
function Confirm-Original { $script:steps+='watcher';return @{Id=88} }
function HashOf { if ($case -eq 'changed'){return 'other'};return 'same' }
function Test-Flag {return $false}
function Confirm-NaturalControl { $script:steps+='move-click';return ($case -eq 'ok') }
function Write-EventRecord([string]$name,$data){$script:steps+=$name}
foreach($case in 'busy','changed','missing-up','ok'){
    $script:steps=@()
    $message=''
    try { Return-Original }catch{$message=$_.Exception.Message}
    $sequence=$steps -join ','
    $begin='package,ports,bare,health,watcher'
    $expected=switch($case){
        'busy' { $message -eq 'busy' -and $sequence -eq 'package,ports' }
        'changed' { $message -eq 'Daily identity or settings changed' -and $sequence -eq $begin }
        'missing-up' { $message -eq 'Unconfirmed phone control' -and $sequence -eq "$begin,restarted,move-click" }
        'ok' { !$message -and $sequence -eq "$begin,restarted,move-click,restored" }
    }
    Confirm-Case $expected "mock F7 return $case $sequence"
}
