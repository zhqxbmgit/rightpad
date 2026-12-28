# Default invocation performs inspection only. -Live must refer to a completed
# inspection of this build and this exact daily installation.
param([Parameter(Mandatory)][string]$Candidate,[switch]$Live,[string]$Verified='',[string]$TrialInstall='',[switch]$FreeDesktop)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path "$PSScriptRoot\..\..\..").Path
. "$repo\tools\ArtifactPaths.ps1"
$artifacts=Get-RightpadArtifactRoot
Assert-RightpadPathSegment $Candidate
if($Candidate -notmatch '^\d{8}-mtrial-r\d+$'){throw 'Expected isolated MTrial candidate task'}
$tag='mtrial-'+(Get-Date -Format 'yyyyMMdd-HHmmss-fff')
$root=& "$repo\tools\Invoke-Development.ps1" -Action NewTask -Task $tag -ArtifactRoot $artifacts
$root=[string]$root
Write-Output $root
$release="$repo\windows\Rightpad.Receiver\bin\Release\net8.0-windows"
$storage=Join-Path $env:LOCALAPPDATA 'rightpad'
$settings=Join-Path $storage 'settings.json'
$identity=Join-Path $storage 'receiver-id'
$receiver="$artifacts\test-results\$Candidate"
$testDir="$receiver\candidate\Release"
if($TrialInstall){
    Assert-RightpadPathSegment $TrialInstall
    if($TrialInstall -notmatch '^\d{8}-mtrial-r\d+$'){throw 'Expected temporary installation'}
    $testDir="$artifacts\test-results\$TrialInstall\candidate\Release"
}
foreach($n in 'Guard.ps1','Identity.ps1','Verify.cs'){
    $data=[IO.File]::ReadAllText("$PSScriptRoot\$n",[Text.Encoding]::UTF8)
    [IO.File]::WriteAllText("$root\$n",$data,[Text.UTF8Encoding]::new($true))
}
. "$root\Identity.ps1"
$session=(Get-Process -Id $PID).SessionId
$user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$plan=[ordered]@{
    formal=$release
    exe="$release\Rightpad.Receiver.exe"
    dll="$release\Rightpad.Receiver.dll"
    user=$user
    session=$session
    integritySid='S-1-16-8192'
    desktop='Default'
    settings=$settings
    identity=$identity
    flight="$storage\diagnostics\flight-recorder.log"
    launcher="$repo\windows\tools\RightpadReceiverTask.ps1"
    trialFlight="$root\diagnostics\flight-recorder.log"
    workerFiles=@(foreach($n in 'Guard.ps1','Identity.ps1','Verify.cs'){@{path="$root\$n";hash=(HashOf "$root\$n")}})
    workerSources=@(foreach($n in 'Guard.ps1','Identity.ps1','Verify.cs','GuardChecks.ps1','Start.ps1'){@{name=$n;hash=(HashOf "$PSScriptRoot\$n")}})
    candidate=$Candidate
    testExe="$testDir\Rightpad.Receiver.exe"
    testDll="$testDir\Rightpad.Receiver.dll"
    candidateDir=$testDir
    reserveTask="rightpad-$tag-reserve"
    trialTask="rightpad-$tag-trial"
    live=[bool]$Live
    freeDesktop=[bool]$FreeDesktop
    key=[guid]::NewGuid().ToString('N')
}
$original=Receiver
if(!$original -or $original.Path -ne $plan.exe){throw 'Daily process required'}
$plan.original=$original.Id
$plan.created=$original.StartTime.ToFileTimeUtc().ToString()
$plan.hash=HashOf $plan.dll
$plan.testHash=HashOf $plan.testDll
$plan.watcherHash=HashOf "$release\Rightpad.Recovery.exe"
$plan.settingsHash=HashOf $settings
$plan.identityHash=HashOf $identity
$settingsData=Get-Content -LiteralPath $settings -Raw -Encoding UTF8|ConvertFrom-Json
if($settingsData.touchMode -ne 'C_Z1' -or $settingsData.sensitivityX -ne 10 -or $settingsData.sensitivityY -ne 10 -or $settingsData.autoSwitchSensitivity){throw 'Reference settings changed'}
$health=Health $original $true
if(!$health -or $health.motionMode -notlike 'C-Z1 *12 ms*Tau 20 ms*250 Hz*'){throw 'Daily C-Z1 status mismatch'}
$plan.motion=$health.motionMode
if(!(Select-String -LiteralPath "$receiver\evidence\windows-tests.log" -Pattern '^RESULT total=961 passed=961 failed=0' -Quiet) -or
   !(Select-String -LiteralPath "$receiver\evidence\trial-tests.log" -Pattern '^PASS MTrial isolated checks' -Quiet) -or
   (Get-Content -LiteralPath "$receiver\evidence\passed.txt" -Raw).Trim() -ne $plan.testHash -or
   (HashOf "$receiver\evidence\settings-copy.json") -ne $plan.settingsHash){throw 'Check build, regression or saved settings'}
foreach($entry in (Get-Content -LiteralPath "$receiver\evidence\trial-sources.json" -Raw -Encoding UTF8 | ConvertFrom-Json)){
    if((HashOf $entry.Path) -ne $entry.Hash){throw "Candidate source changed: $($entry.Path)"}
}
if($Live){
    Assert-RightpadPathSegment $Verified
    if($Verified -notmatch '^mtrial-\d{8}-\d{6}-\d{3}$'){throw 'Expected earlier inspection ID'}
    $inspectPath="$artifacts\test-results\$Verified"
    if(!(Test-Path -LiteralPath "$inspectPath\inspected.json")){throw 'Inspection has not completed'}
    $old=Get-Content -LiteralPath "$inspectPath\plan.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    if($old.live -or [bool]$old.freeDesktop -ne [bool]$FreeDesktop -or $old.candidate -ne $Candidate -or $old.testHash -ne $plan.testHash -or $old.candidateDir -ne $testDir -or
       $old.hash -ne $plan.hash -or $old.settingsHash -ne $plan.settingsHash -or $old.identityHash -ne $plan.identityHash -or
       $old.motion -ne $plan.motion -or $old.original -ne $plan.original -or $old.created -ne $plan.created -or
       $old.user -ne $plan.user -or $old.session -ne $plan.session -or
       (Compare-Object @($old.workerSources.hash) @($plan.workerSources | ForEach-Object { $_.hash }))){throw 'Repeat inspection before live use'}
    AssertPackage $release $old.old
    $plan.verified=$Verified
}
$plan.old=@(Get-ChildItem -LiteralPath $release -File | ForEach-Object {@{name=$_.Name;hash=(HashOf $_.FullName)}})
if($FreeDesktop -and !(Select-String -LiteralPath "$receiver\evidence\trial-tests.log" -Pattern '^PASS desktop controls' -Quiet)){throw 'Desktop checks required'}
$entries=Get-Content -LiteralPath "$receiver\evidence\candidate.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$plan.new=@($entries | ForEach-Object {@{name=$_.path;hash=$_.sha256}})
if((HashOf "$release\Rightpad.VirtualHid.dll") -ne (HashOf "$testDir\Rightpad.VirtualHid.dll")){throw 'Different native bridge'}
AssertPackage $testDir $plan.new
if($TrialInstall){AssertPackage "$receiver\candidate\Release" $plan.new}
if((HashOf "$artifacts\builds\windows\$Candidate\Rightpad.Receiver.Tests\bin\Release\net10.0-windows\Rightpad.Receiver.dll") -ne $plan.testHash){throw 'Untested assembly'}
$backup=@(& "$repo\tools\New-RecoveryBackup.ps1" -TaskDirectory $root -Settings $settings)
$plan.backup=$backup[-1]
$plan.manifestHash=HashOf "$($plan.backup)\manifest.json"
$plan.recoveryHash=HashOf "$($plan.backup)\Recovery.ps1"
Copy-Item -LiteralPath "$($plan.backup)\settings.json" -Destination "$root\trial-settings.json"
Copy-Item -LiteralPath $identity -Destination "$($plan.backup)\receiver-id.copy"
if((HashOf "$($plan.backup)\receiver-id.copy") -ne $plan.identityHash){throw 'Bad identity backup'}
Save 'plan.json' $plan
& "$PSScriptRoot\GuardChecks.ps1" | Tee-Object -FilePath "$root\evidence\guard-tests.log"
if(!(Select-String -LiteralPath "$root\evidence\guard-tests.log" -Pattern '^PASS all guard decisions' -Quiet)){throw 'Missing guard checks'}
$principal=New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$options=New-ScheduledTaskSettingsSet -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable
$exe=Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
function Start-TrialWorker([string]$name,[string]$role){
    if(Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue){throw 'Temporary task name in use'}
    $action=New-ScheduledTaskAction -Execute $exe -WorkingDirectory $root -Argument ('-NoProfile -STA -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "'+$root+'\Guard.ps1" -Role '+$role)
    if($Live -and $role -eq 'Reserve'){
        $repeat=New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 1) -RepetitionDuration (New-TimeSpan -Minutes 20)
        Register-ScheduledTask -TaskName $name -Action $action -Principal $principal -Settings $options -Trigger $repeat|Out-Null
    }else{
        Register-ScheduledTask -TaskName $name -Action $action -Principal $principal -Settings $options|Out-Null
    }
    Start-ScheduledTask -TaskName $name
}
function Wait-TrialMarker([string]$prefix,[string]$expected){
    $end=[datetime]::UtcNow.AddSeconds(45)
    do{
        if(Test-Path -LiteralPath "$root\$prefix-error.json"){throw (Get-Content -LiteralPath "$root\$prefix-error.json" -Raw -Encoding UTF8)}
        if(Test-Path -LiteralPath "$root\$expected.json"){return}
        Start-Sleep -Milliseconds 240
    }while([datetime]::UtcNow -lt $end)
    throw "No confirmation from $prefix"
}
function Invoke-Inspection([string]$name,[string]$role,[switch]$Handshake){
    try{
        Start-TrialWorker $name $role
        Wait-TrialMarker $role ($role+'-ready')
        if($Handshake){
            Wait-TrialMarker 'Reserve' 'probe-ready'
            Invoke-Inspection $plan.trialTask 'Trial'
            Wait-TrialMarker 'Reserve' 'probe-timeout'
            Wait-TrialMarker 'Trial' 'probe-confirmed'
            Write-Output 'PASS independent two-process drill, stale heartbeat recognized without a recovery action'
        }
        $until=[datetime]::UtcNow.AddSeconds(12)
        if($role -eq 'Trial'){$until=[datetime]::UtcNow.AddSeconds(25)}
        while((Get-ScheduledTask -TaskName $name).State -eq 'Running' -and [datetime]::UtcNow -lt $until){Start-Sleep -Milliseconds 125}
        $info=Get-ScheduledTaskInfo -TaskName $name
        if($info.LastTaskResult -ne 0){throw "Inspection result $($info.LastTaskResult)"}
    }finally{
        $existing=Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue
        if($existing -and $existing.Actions.WorkingDirectory -eq $root){
            Unregister-ScheduledTask -TaskName $name -Confirm:$false
        }
    }
    if(Get-ScheduledTask -TaskName $name -ErrorAction SilentlyContinue){throw "Unfinished cleanup: $name"}
}
Invoke-Inspection "rightpad-$tag-inspect" 'Inspect'
Write-Output 'PASS interactive recovery preflight, package, running DLL, watcher, settings, receiver health and both UDP ports'
if(!$Live){
    Invoke-Inspection $plan.reserveTask 'Reserve' -Handshake
    foreach($n in 'switch','guarding','candidate','recovering','go'){
        if(Test-Path -LiteralPath "$root\$n.json"){throw "Unexpected live marker: $n"}
    }
    $end=Receiver
    if(!$end -or $end.Id -ne $plan.original -or $end.StartTime.ToFileTimeUtc().ToString() -ne $plan.created){throw 'Original instance changed'}
    $watcher=WaitProductWatcher $end $plan.watcherHash
    AssertLoaded $end $plan.hash
    $status=Health $end $true
    if(!$status -or $status.motionMode -ne $plan.motion -or (HashOf $settings) -ne $plan.settingsHash){throw 'Health or saved settings changed'}
    Save 'inspected.json' @{id=$tag;pid=$end.Id;watcher=$watcher.Id;motion=$status.motionMode;when=[datetimeoffset]::Now.ToString('o');live=$false;temporaryTasksRemoved=$true}
    Write-Output "INSPECTION ONLY daily PID $($end.Id) unchanged, watcher $($watcher.Id), no workers left armed"
    return
}
Start-TrialWorker $plan.reserveTask 'Reserve'
Wait-TrialMarker 'Reserve' 'guarding'
Start-TrialWorker $plan.trialTask 'Trial'
Wait-TrialMarker 'Trial' 'Trial-ready'
Write-Output 'Protection confirmed. Trial worker owns the temporary receiver until restoration.'
