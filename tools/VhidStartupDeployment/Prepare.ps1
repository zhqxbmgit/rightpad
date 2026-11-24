$ErrorActionPreference='Stop'
$repo='C:\rightpad'
$root='C:\rightpad-artifacts'
$task='20261108-vhid-startup-deploy-r1'
$round=Join-Path $root "test-results\$task"
$sourceRound=Join-Path $root 'test-results\20261106-udp-receive-deadline-deploy-r1'
$validated=Join-Path $root 'test-results\20261108-vhid-startup-retry-r2'
$formal=Join-Path $repo 'windows\Rightpad.Receiver\bin\Release\net8.0-windows'
$launcher=Join-Path $repo 'windows\tools\RightpadReceiverTask.ps1'
$candidate=Join-Path $validated 'candidate\Release'
$candidateManifest=Join-Path $validated 'evidence\candidate.json'
$newExpected='478653F2DF4CD6993D5E4E25AF75CB15DAD316E5905A9B225CC11571E1CD409C'
$oldExpected='73C97D0D12190E2CF7C262588EC818902F2697A9EE1D186F5F4E52A33FD97F6E'
$expectedResult='RESULT total=829 passed=829 failed=0'
function Hash($path){(Get-FileHash -LiteralPath $path).Hash}
function Json($data,$path){$data|ConvertTo-Json -Depth 14|Set-Content -LiteralPath $path -Encoding UTF8}
function Manifest($dir){@(Get-ChildItem -LiteralPath $dir -File|ForEach-Object {[ordered]@{path=$_.Name;bytes=$_.Length;sha256=(Hash $_.FullName)}})}
$old=Manifest $formal
$new=Get-Content -LiteralPath $candidateManifest -Raw|ConvertFrom-Json
if($old.Count -ne 8 -or $new.Count -ne 8 -or (Hash (Join-Path $formal 'Rightpad.Receiver.dll')) -ne $oldExpected){throw 'Formal package identity differs'}
foreach($entry in $new){$file=Get-Item -LiteralPath (Join-Path $candidate $entry.path);if($entry.path -ne $file.Name -or $file.Length -ne $entry.bytes -or (Hash $file.FullName) -ne $entry.sha256){throw 'Candidate manifest mismatch'}}
foreach($entry in $old|Where-Object path -NotIn 'Rightpad.Receiver.dll','Rightpad.Receiver.pdb'){if((Hash (Join-Path $candidate $entry.path)) -ne $entry.sha256){throw 'Dependent file changed'}}
$testReceiver='C:\Users\zhq\AppData\Local\Temp\rightpad-artifacts\builds\windows\20261108-vhid-startup-retry-r2\Rightpad.Receiver.Tests\bin\Release\net8.0-windows\Rightpad.Receiver.dll'
$testLog=Join-Path $validated 'evidence\windows-tests.log'
if((Hash $testReceiver) -ne $newExpected -or (Hash (Join-Path $candidate 'Rightpad.Receiver.dll')) -ne $newExpected -or (Get-Content -LiteralPath $testLog -Tail 1) -ne $expectedResult){throw 'Regression/candidate provenance differs'}
if(Test-Path -LiteralPath $round){throw 'Deployment task already exists'}
& (Join-Path $repo 'tools\Invoke-Development.ps1') -Action NewTask -Task $task|Out-Null
$recovery=Join-Path $round 'recovery';$evidence=Join-Path $round 'evidence'
$utf8=[Text.UTF8Encoding]::new($false)
$enginePath=Join-Path $recovery 'ProtectedRedeploy.ps1';$hostExe=Join-Path $recovery 'GuardHost.exe';$fakeExe=Join-Path $evidence 'FixtureReceiver.exe'
$priorPlan=Get-Content -LiteralPath (Join-Path $sourceRound 'recovery\guard-plan.json') -Raw|ConvertFrom-Json
foreach($pair in @(@('ProtectedRedeploy.ps1','scriptSha256'),@('GuardHost.exe','guardHostSha256'))){if((Hash (Join-Path $sourceRound ('recovery\'+$pair[0]))) -ne $priorPlan.($pair[1])){throw 'Reviewed protection tool identity differs'}}
$engine=(Get-Content -LiteralPath (Join-Path $sourceRound 'recovery\ProtectedRedeploy.ps1') -Raw).Replace('RESULT total=819 passed=819 failed=0',$expectedResult)
[IO.File]::WriteAllText($enginePath,$engine,$utf8)
Copy-Item -LiteralPath (Join-Path $sourceRound 'recovery\GuardHost.exe'),(Join-Path $sourceRound 'recovery\GuardHost.cs') -Destination $recovery
$fixtureSource=Join-Path $evidence 'FixtureReceiver.cs'
Copy-Item -LiteralPath 'C:\rightpad-artifacts\test-results\20261105-mode-ring-size-redeploy-r1\evidence\RedeployFixtureReceiver.cs' -Destination $fixtureSource
& "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe "/out:$fakeExe" $fixtureSource
if($LASTEXITCODE){throw 'Fixture compilation failed'}
Json ([ordered]@{old=$old;candidate=$new;oldDll=$oldExpected;newDll=$newExpected;candidateManifestSha256=(Hash $candidateManifest);engineSha256=(Hash $enginePath);hostSha256=(Hash $hostExe);launcherSha256=(Hash $launcher)}) (Join-Path $evidence 'candidate-audit.json')
Json ([ordered]@{testLog=$testLog;testLogSha256=(Hash $testLog);testReceiverDll=$testReceiver;loadedReceiverSha256=(Hash $testReceiver);identityEvidence='Receiver file in regression execution directory equals candidate; no separate module witness';result=$expectedResult}) (Join-Path $evidence 'regression-identity.json')
Json ([ordered]@{task=$task;fixture=$false;formal=$formal;launcher=$launcher;settings=(Join-Path $env:LOCALAPPDATA 'rightpad\settings.json');diagnostics=(Join-Path $env:LOCALAPPDATA 'rightpad\diagnostics');runtimeRoot=(Join-Path $root 'receiver-runtime');candidate=$candidate;candidateManifest=$candidateManifest;expectedDll=$newExpected;oldDll=$oldExpected;guardName='Rightpad VHID Startup Guard 20261108 r1';launcherName='Rightpad Receiver Dev';touchPort=50000;discoveryPort=50001;localAddress='0.0.0.0'}) (Join-Path $recovery 'profile.json')
$body=(Get-Content -LiteralPath (Join-Path $sourceRound 'evidence\PrepareFixtureBodies.ps1') -Raw).Replace('20261106 UDP','20261108 VHID').Replace('42810','42910').Replace('42811','42911').Replace('42812','42912').Replace('42813','42913').Replace('RESULT total=819 passed=819 failed=0',$expectedResult)
$bodyPath=Join-Path $evidence 'PrepareFixtureBodies.ps1';[IO.File]::WriteAllText($bodyPath,$body,$utf8)
$FixtureSuffix='-r1'
. $bodyPath
$fixtureTest=(Get-Content -LiteralPath (Join-Path $sourceRound 'evidence\TestDeployIsolation.ps1') -Raw).Replace('20261106-udp-receive-deadline-deploy-r1',$task)
[IO.File]::WriteAllText((Join-Path $evidence 'TestDeployIsolation.ps1'),$fixtureTest,$utf8)
foreach($file in Get-ChildItem -LiteralPath $round -Recurse -Filter '*.ps1'){$tokens=$null;$errors=$null;$null=[Management.Automation.Language.Parser]::ParseFile($file.FullName,[ref]$tokens,[ref]$errors);if($errors.Count){throw ($errors|Out-String)}}
'Prepared isolated protection fixtures and deployment profile; formal process untouched.'
