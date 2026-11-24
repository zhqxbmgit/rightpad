$ErrorActionPreference='Stop'
$round='C:\rightpad-artifacts\test-results\20261108-vhid-startup-deploy-r1'
$evidence=Join-Path $round 'evidence'
$plan=Get-Content -LiteralPath (Join-Path $round 'recovery\guard-plan.json') -Raw|ConvertFrom-Json
$ready=Get-Content -LiteralPath (Join-Path $evidence 'guard-ready.json') -Raw|ConvertFrom-Json
function Hash($path){(Get-FileHash -LiteralPath $path).Hash}
function AssertUnarmed {
 foreach($name in @('deployment-armed.json','guard-armed.json','deployment-transition.json','deploy-old-stopped.json')) {
  if(Test-Path -LiteralPath (Join-Path $evidence $name)){throw 'Guard may be armed; refusing cancellation'}
 }
 if($ready.nonce -ne $plan.nonce -or $ready.planSha256 -ne (Hash (Join-Path $round 'recovery\guard-plan.json'))){throw 'Plan identity mismatch'}
 $old=Get-Process -Id $plan.oldIdentity.pid -ErrorAction Stop
 if($old.StartTime.ToUniversalTime().ToString('o') -ne $plan.oldIdentity.createdUtc -or $old.Path -ne $plan.oldIdentity.exe){throw 'Old formal identity changed'}
 if((Hash (Join-Path $plan.formal 'Rightpad.Receiver.dll')) -ne '73C97D0D12190E2CF7C262588EC818902F2697A9EE1D186F5F4E52A33FD97F6E' -or
    (Hash $plan.settings.path) -ne $plan.settings.sha256){throw 'Formal package/settings changed'}
}
AssertUnarmed
$service=New-Object -ComObject Schedule.Service;$service.Connect();$folder=$service.GetFolder('\')
$scheduled=$folder.GetTask($plan.guardTask)
$hostPath=Join-Path $round 'recovery\GuardHost.exe'
if($scheduled.Definition.Actions.Count -ne 1 -or $scheduled.Definition.Actions.Item(1).Path -ne $hostPath -or $scheduled.Definition.Triggers.Count -ne 0){throw 'Temporary guard task differs'}
$guard=Get-Process -Id $ready.guard.pid -ErrorAction Stop
$cim=Get-CimInstance Win32_Process -Filter "ProcessId=$($guard.Id)"
if($guard.StartTime.ToUniversalTime().ToString('o') -ne $ready.guard.createdUtc -or $cim.ParentProcessId -ne $ready.guard.host.pid -or
 !$cim.CommandLine.Contains((Join-Path $round 'recovery\ProtectedRedeploy.ps1')) -or $cim.CommandLine -notmatch '-Mode Guard$'){throw 'Guard process differs'}
$hostProcess=Get-Process -Id $ready.guard.host.pid -ErrorAction Stop
if($hostProcess.StartTime.ToUniversalTime().ToString('o') -ne $ready.guard.host.createdUtc -or $hostProcess.Path -ne $hostPath){throw 'Guard host differs'}
AssertUnarmed
$guard.Kill();if(!$guard.WaitForExit(6000)){throw 'Unarmed guard did not exit'}
if(!$hostProcess.WaitForExit(6000)){throw 'Guard host did not exit; task retained'}
$until=[DateTime]::UtcNow.AddSeconds(8)
while($folder.GetTask($plan.guardTask).State -eq 4){if([DateTime]::UtcNow -ge $until){throw 'Guard task still active'};Start-Sleep -Milliseconds 200}
$lastTaskResult=$folder.GetTask($plan.guardTask).LastTaskResult
$folder.DeleteTask($plan.guardTask,0)
AssertUnarmed
$startup=(Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'rightpad Receiver').'rightpad Receiver'
$startupBefore=Get-Content -LiteralPath (Join-Path $evidence 'startup-before.json') -Raw|ConvertFrom-Json
if($startup -cne $startupBefore.value){throw 'Startup command changed'}
[ordered]@{at=[DateTimeOffset]::Now.ToString('o');reason='Automatic approval rejected formal deployment; user must explicitly confirm this deployment';deploymentExecuted=$false;armed=$false;guardPid=$ready.guard.pid;guardHostPid=$ready.guard.host.pid;guardStopped=$true;guardTaskRemoved=$true;guardLastTaskResult=$lastTaskResult;formalPid=$plan.oldIdentity.pid;formalDll=(Hash (Join-Path $plan.formal 'Rightpad.Receiver.dll'));settingsSha256=(Hash $plan.settings.path);startupValue=$startup;startupUnchanged=$true} |
 ConvertTo-Json -Depth 5|Set-Content -LiteralPath (Join-Path $evidence 'cancelled-before-arm.json') -Encoding UTF8
Get-Content -LiteralPath (Join-Path $evidence 'cancelled-before-arm.json') -Raw
