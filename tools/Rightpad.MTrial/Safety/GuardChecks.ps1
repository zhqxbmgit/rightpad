# Only extract decisions under test. Do not run any scheduled or recovery action.
$ErrorActionPreference='Stop'
foreach($file in 'Start.ps1','Identity.ps1','Guard.ps1'){
    $tokens=$errors=$null
    $parsed=[Management.Automation.Language.Parser]::ParseFile("$PSScriptRoot\$file",[ref]$tokens,[ref]$errors)
    if($errors){throw $errors}
}
foreach($name in 'Test-Rescue','Wait-Idle','Wait-PortsFree','Assert-Trial','Watch-Trial'){
    $fn=$parsed.Find({param($x) $x -is [Management.Automation.Language.FunctionDefinitionAst] -and $x.Name -eq $name},$false)
    if(!$fn){throw $name}
    . ([scriptblock]::Create($fn.Extent.Text))
}
$plan=@{testExe='mock.exe';session=42;testDll='none'}
$root='test'
$birth=[datetime]::UtcNow.AddSeconds(-80)
$process=[pscustomobject]@{HasExited=$false;Id=5;Path='mock.exe';StartTime=$birth;SessionId=42}
$agent=[pscustomobject]@{HasExited=$false;Id=7;StartTime=$birth}
function Get-Process([int]$Id,$ErrorAction){if($Id -eq 7){return $agent};throw 'Unidentified task'}
function Read-Flag($name){
    switch($name){
        'Trial-ready' {return @{context=@{pid=7};birth=$birth.ToFileTimeUtc().ToString()}}
        'candidate' {return @{id=5;created=$birth.ToFileTimeUtc().ToString()}}
    }
    throw "Unexpected flag $name"
}
function Test-Flag($n){
    switch($n){
        'switch' {return $true}
        'candidate' {return $true}
        'go' {return $case -ne 'start-timeout'}
        'recovering' {return $case -in 'restoring','restore-hang'}
        'restored' {return $script:checks -gt 1}
    }
    return $false
}
function Write-EventRecord($name,$value){if($name -ne 'guarding'){throw $name}}
function Send-Beat($name){if($name -ne 'reserve-heartbeat'){throw $name}}
function Get-Age($name){
    switch($name){
        'switch.json' {return $script:age}
        'trial-heartbeat' {return $script:lag}
        'go.json' {if($plan.freeDesktop){return $script:goAge};return 12}
        'recovering.json' {if($case -eq 'restore-hang'){return 50};return 10}
    }
    throw "Unexpected age: $name"
}
function Start-Sleep($Seconds,$Milliseconds){$script:checks++;if($script:checks -gt 6){throw 'Unexpected loop'}}
function Return-Original{$script:rescues++}
function ArgsOf($p){return 'mock.exe --dev-settings-path "test\trial-settings.json"'}
function Get-NetUDPEndpoint($LocalPort,$ErrorAction){$script:ports++;if($script:ports -eq 1){return @{Occupied=$true}}}
function Test-ButtonsReleased{return $script:polls -gt 2}
function Get-StatusFor($p){
    $script:polls++
    if($script:polls -eq 1){return @{activeTouchSessionId=99;lastAcceptedTouchAgeMs=5000;lastMotionOutputAgeMs=2500}}
    return @{activeTouchSessionId=$null;lastAcceptedTouchAgeMs=850;lastMotionOutputAgeMs=900}
}
foreach($case in 'ok','worker-reuse','worker-exit','stale-worker','start-timeout','limit','restoring','restore-hang'){
    $script:checks=0;$script:rescues=0
    $script:age=if($case -eq 'start-timeout'){85}elseif($case -eq 'limit'){621}else{24}
    $script:lag=if($case -in 'stale-worker','restoring'){10}else{1}
    $agent.HasExited=$case -eq 'worker-exit'
    $agent.StartTime=if($case -eq 'worker-reuse'){$birth.AddSeconds(5)}else{$birth}
    Watch-Trial
    if($script:rescues -ne [int]($case -notin 'ok','restoring')){throw "Unexpected decision $case"}
    Write-Output "PASS $case"
}
$script:checks=$script:polls=$script:ports=0
Wait-Idle $process
if($script:polls -ne 3){throw 'Must preserve stationary contact and button hold'}
Wait-PortsFree
if($script:ports -ne 2){throw 'Must wait for both ports'}
Assert-Trial $process
$process.StartTime=$birth.AddMilliseconds(500)
$rejected=$false
try{Assert-Trial $process}catch{$rejected=$_.Exception.Message -eq 'Candidate instance changed'}
if(!$rejected){throw 'Reused instance not rejected'}
Write-Output 'PASS stationary contact, held button, ports, PID reuse'
$plan.freeDesktop=$true
$script:goAge=899
if(Test-Rescue $false $false $true 945 1 0 $script:goAge){throw 'Free desktop cut short'}
if(!(Test-Rescue $false $false $true 945 10 0 $script:goAge)){throw 'No free desktop heartbeat protection'}
$script:goAge=911
if(!(Test-Rescue $false $false $true 921 1 0 $script:goAge)){throw 'No free desktop deadline'}
if(Test-Rescue $false $false $true 2 1 0){throw 'Offline drill used live start marker'}
Write-Output 'PASS 15 minute desktop limit and heartbeat'
Write-Output 'PASS all guard decisions (mock only)'
