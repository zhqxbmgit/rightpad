$ErrorActionPreference='Stop'
$repo='C:\rightpad'
$source='C:\rightpad-artifacts\test-results\20261108-vhid-startup-deploy-r1'
$task='20261108-vhid-startup-deploy-r2'
$round='C:\rightpad-artifacts\test-results\'+$task
function Hash($path){(Get-FileHash -LiteralPath $path).Hash}
function Read($path){Get-Content -LiteralPath $path -Raw|ConvertFrom-Json}
function Json($data,$path){$data|ConvertTo-Json -Depth 16|Set-Content -LiteralPath $path -Encoding UTF8}
$gate=Read (Join-Path $source 'evidence\isolated-protection-validation.json')
$audit=Read (Join-Path $source 'evidence\candidate-audit.json')
$regression=Read (Join-Path $source 'evidence\regression-identity.json')
$profile=Read (Join-Path $source 'recovery\profile.json')
$cancel=Read (Join-Path $source 'evidence\cancelled-before-arm.json')
if($cancel.deploymentExecuted -or $cancel.armed -or !$cancel.guardTaskRemoved -or
 (Test-Path -LiteralPath (Join-Path $source 'evidence\deployment-armed.json'))){throw 'Previous task was not canceled before arming'}
if(!$gate.passed -or $gate.results.Count -ne 2 -or
 @($gate.results|Where-Object {$_.seconds -lt 60 -or !$_.cleanup}).Count -or
 $gate.results[0].outcome -ne 'deployed' -or $gate.results[1].outcome -ne 'recovered' -or
 $gate.engineSha256 -ne (Hash (Join-Path $source 'recovery\ProtectedRedeploy.ps1')) -or
 $gate.hostSha256 -ne (Hash (Join-Path $source 'recovery\GuardHost.exe')) -or
 $gate.launcherSha256 -ne (Hash $profile.launcher)){throw 'Previous isolation gate/tooling no longer matches'}
if((Hash $profile.candidateManifest) -ne $audit.candidateManifestSha256 -or
 (Hash $regression.testLog) -ne $regression.testLogSha256 -or
 (Get-Content -LiteralPath $regression.testLog -Tail 1) -ne 'RESULT total=829 passed=829 failed=0' -or
 (Hash $regression.testReceiverDll) -ne $profile.expectedDll){throw 'Validated candidate/regression identity changed'}
foreach($pair in @(@($profile.formal,$audit.old),@($profile.candidate,$audit.candidate))){
 $dir=$pair[0];$entries=@($pair[1]);$files=@(Get-ChildItem -LiteralPath $dir -Force)
 if($files.Count -ne 8 -or $entries.Count -ne 8 -or (($files.Name|Sort-Object)-join '|') -ne (($entries.path|Sort-Object)-join '|')){throw 'Package set changed'}
 foreach($entry in $entries){$file=Get-Item -LiteralPath (Join-Path $dir $entry.path);if($file.PSIsContainer -or $file.Length -ne $entry.bytes -or (Hash $file.FullName) -ne $entry.sha256){throw 'Package file changed'}}
}
if(Test-Path -LiteralPath $round){throw 'New deployment task exists'}
& (Join-Path $repo 'tools\Invoke-Development.ps1') -Action NewTask -Task $task|Out-Null
$recovery=Join-Path $round 'recovery';$evidence=Join-Path $round 'evidence'
Copy-Item -LiteralPath (Join-Path $source 'recovery\ProtectedRedeploy.ps1'),(Join-Path $source 'recovery\GuardHost.exe'),(Join-Path $source 'recovery\GuardHost.cs') -Destination $recovery
foreach($name in @('candidate-audit.json','regression-identity.json')){Copy-Item -LiteralPath (Join-Path $source ('evidence\'+$name)) -Destination $evidence}
$gate|Add-Member -NotePropertyName reusedFrom -NotePropertyValue (Join-Path $source 'evidence\isolated-protection-validation.json')
$gate|Add-Member -NotePropertyName reuseCheckedAt -NotePropertyValue ([DateTimeOffset]::Now.ToString('o'))
Json $gate (Join-Path $evidence 'isolated-protection-validation.json')
$profile.task=$task;$profile.guardName='Rightpad VHID Startup Guard 20261108 r2'
Json $profile (Join-Path $recovery 'profile.json')
$startup=(Get-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'rightpad Receiver').'rightpad Receiver'
Json ([ordered]@{at=[DateTimeOffset]::Now.ToString('o');valueName='rightpad Receiver';value=$startup}) (Join-Path $evidence 'startup-before.json')
Json ([ordered]@{at=[DateTimeOffset]::Now.ToString('o');userAuthorization='确认部署本轮启动重试修复';previousTask=$source;newTask=$round;toolingReusedWithoutChanges=$true}) (Join-Path $evidence 'confirmed-preparation.json')
$round
