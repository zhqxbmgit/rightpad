# Local verification only. There is intentionally no live argument or switch action.
param([Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-preflight-r[1-9][0-9]*$')][string]$Task,
      [Parameter(Mandatory)][string]$Build,[Parameter(Mandatory)][string]$BuildSeal,
      [Parameter(Mandatory)][string]$Snapshot,[Parameter(Mandatory)][string]$Receipt)
$ErrorActionPreference='Stop'
$tools=Split-Path $PSScriptRoot -Parent
. "$tools\Rightpad.MTrial\Safety\Identity.ps1"
. "$PSScriptRoot\F7Package.ps1"
. "$PSScriptRoot\PhoneProtection.ps1"
$dir="$trialStore\$Task"
if ($args.Count -or (Test-Path -LiteralPath $dir) -or
    (HashOf "$PSScriptRoot\Inspect.ps1") -cne '70EF34731922DC422B35352D632D33900BD707B484EE8BC19C2726EE8A5953AC'){throw 'Use a fresh inspection and the reviewed F7 probe'}
$backup=Assert-F7Snapshot $Snapshot $Receipt
$stage=Assert-PhoneBuild $Build $BuildSeal
$null=& "$tools\Invoke-Development.ps1" -Action NewTask -Task $Task
$root="$dir\evidence"
& "$PSScriptRoot\StageProtection.ps1" -Destination $root
$pins=@(Get-ChildItem -LiteralPath $root -File|ForEach-Object {[ordered]@{name=$_.Name;hash=HashOf $_.FullName}})
$before=Get-Content -LiteralPath "$trialStore\$Snapshot\evidence\before.json" -Encoding UTF8 -Raw|ConvertFrom-Json
if ($before.pid -le 0 -or $before.watcher -le 0 -or $before.session -ne [Diagnostics.Process]::GetCurrentProcess().SessionId){throw 'Original user session changed'}
$plan=[ordered]@{
    purpose='face-phone-check-v1';live=$false;faceOutput=$false;freeDesktop=$false;root=$root
    key=[guid]::NewGuid().ToString('N');session=$before.session;desktop='Default';integritySid='S-1-16-8192'
    original=$before.pid;created=$before.born;watcher=$before.watcher;watcherBorn=$before.watcherBorn
    formal=$f7Release;exe="$f7Release\Rightpad.Receiver.exe";dll="$f7Release\Rightpad.Receiver.dll"
    hash=$before.loadedReceiver;watcherHash=HashOf "$f7Release\Rightpad.Recovery.exe"
    settings="$f7Local\settings.json";identity="$f7Local\receiver-id";launcher='C:\rightpad\windows\tools\RightpadReceiverTask.ps1'
    old=@(Get-F7Files);new=(Get-Content -LiteralPath "$trialStore\$Build\evidence\candidate.json" -Raw -Encoding UTF8|ConvertFrom-Json)
    snapshot=$Snapshot;receipt=$Receipt;backup=$backup;build=$Build;buildSeal=$BuildSeal
    candidateDir=$stage;testExe="$stage\Rightpad.Receiver.exe";testDll="$stage\Rightpad.Receiver.dll"
    testHash=HashOf "$stage\Rightpad.Receiver.dll";pins=$pins
}
Save 'plan.json' $plan
$seal=HashOf "$root\plan.json"
& "$root\ProtectionChecks.ps1" | Tee-Object -FilePath "$root\checks.log"
$tests=@(Get-Content -LiteralPath "$root\checks.log")
if ($tests.Count -ne 26 -or @($tests|Where-Object {$_ -notlike 'PASS *'}).Count){throw "Unexpected offline check count $($tests.Count)"}
# Scheduler environment is the inbox Windows PowerShell, independent of this shell.
$hostExe=Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$principal=New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$options=New-ScheduledTaskSettingsSet -ExecutionTimeLimit (New-TimeSpan -Seconds 95) -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$registered=@{}
$passed=$false
try{
    foreach($role in @('Reserve','Trial')){
        $name="Rightpad-FacePreflight-$($plan.key)-$role"
        if (Get-ScheduledTask -TaskName $name -TaskPath '\' -ErrorAction SilentlyContinue){throw 'Task name already used'}
        $arguments='-NoProfile -STA -NonInteractive -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "'+$root+'\PreflightWorker.ps1" -Role '+$role+' -Seal '+$seal
        $action=New-ScheduledTaskAction -Execute $hostExe -WorkingDirectory $root -Argument $arguments
        $null=Register-ScheduledTask -TaskName $name -TaskPath '\' -Principal $principal -Action $action -Settings $options
        $registered[$name]=$arguments
        Start-ScheduledTask -TaskName $name -TaskPath '\'
    }
    $timer=[Diagnostics.Stopwatch]::StartNew()
    foreach($step in @('Reserve-ready','Trial-ready','probe-timeout','probe-confirmed','Reserve-checked','Trial-checked')){
        while(!(Test-Path -LiteralPath "$root\$step.json")){
            foreach($role in @('Reserve','Trial')){
                if(Test-Path -LiteralPath "$root\$role-error.txt"){throw (Get-Content -LiteralPath "$root\$role-error.txt" -Raw)}
            }
            if($timer.Elapsed.TotalSeconds -gt 80){throw "Timeout $step"}
            Start-Sleep -Milliseconds 200
        }
        Write-Output "PASS desktop $step"
    }
    function Read-Record([string]$label){Get-Content -LiteralPath "$root\$label.json" -Encoding UTF8 -Raw|ConvertFrom-Json}
    $timeout=(Read-Record 'probe-timeout').data
    if (!$timeout.observationOnly -or $timeout.ageSeconds -le 9 -or $timeout.trialPid -eq $timeout.reservePid -or
        !(Read-Record 'probe-confirmed').data){throw 'Missing observed trigger'}
    foreach($role in @('Reserve','Trial')){
        $ready=Read-Record "$role-ready"
        $finish=Read-Record "$role-checked"
        $id=if($role -eq 'Reserve'){$timeout.reservePid}else{$timeout.trialPid}
        if ($ready.owner -ne $id -or $finish.owner -ne $id -or $ready.data.context.pid -ne $id -or
            $ready.data.key -cne $plan.key -or $finish.data.key -cne $plan.key -or $ready.data.seal -cne $seal -or
            $finish.data.seal -cne $seal -or $ready.data.backup -ine $backup -or
            $ready.data.testHash -cne $plan.testHash -or !$ready.data.checkedTargets -or !$finish.data.rechecked -or
            $ready.data.live -ne $false -or $finish.data.live -ne $false -or $finish.data.armed -ne $false){throw 'Inconsistent guard evidence'}
    }
    foreach($flag in @('switch','candidate','guarding','go','recovering','restarted','restored')){
        if(Test-Path -LiteralPath "$root\$flag.json"){throw 'Unexpected live marker'}
    }
    $passed=$true
}finally{
    if(!$passed){[IO.File]::WriteAllText("$root\abort",'inspection ended')}
    $cleanup=@()
    foreach($name in $registered.Keys){
        $wait=[Diagnostics.Stopwatch]::StartNew()
        do{
            $current=Get-ScheduledTask -TaskPath '\' -TaskName $name
            if($current.State -notin 'Running','Queued'){break}
            Start-Sleep -Milliseconds 300
        }while($wait.Elapsed.TotalSeconds -lt 97)
        if ($current.Actions.Count -ne 1 -or $current.Actions[0].Execute -ine $hostExe -or
            $current.Actions[0].WorkingDirectory -ine $root -or $current.Actions[0].Arguments -cne $registered[$name]){throw 'Unrelated task'}
        $code=(Get-ScheduledTaskInfo -TaskPath '\' -TaskName $name).LastTaskResult
        Unregister-ScheduledTask -TaskPath '\' -TaskName $name -Confirm:$false
        $left=Get-ScheduledTask -TaskPath '\' -TaskName $name -ErrorAction SilentlyContinue
        $cleanup+=@([ordered]@{task=$name;state=$current.State.ToString();code=$code;removed=(!$left)})
    }
    Save 'cleanup.json' $cleanup
    $after=& "$PSScriptRoot\Inspect.ps1"
    Save 'after.json' $after
    foreach($field in @('pid','born','watcher','watcherBorn','session','loadedReceiver','loadedBridge','brokerPid','launcher')){
        if($before.$field -cne $after.$field){throw "F7 changed $field"}
    }
    if(@($cleanup|Where-Object {!$_.removed -or $_.state -in 'Running','Queued' -or ($passed -and $_.code -ne 0)}).Count){throw 'Review temporary task results'}
}
Assert-PhonePaths
if ((HashOf "$root\plan.json") -cne $seal){throw 'Changed plan'}
Save 'pass.json' ([ordered]@{live=$false;armed=$false;restored=$false;receiverStarted=$false;beforeAfterSame=$true
    original=$after.pid;watcher=$after.watcher;verifiedFiles=$after.verifiedFiles;seal=$seal;backup=$backup
    checks=$tests.Count;heartbeatAgeSeconds=$timeout.ageSeconds;tasksRemoved=$cleanup.Count;trialDll=$plan.testHash})
Write-Output "PASS bounded inspection only, F7=$($after.pid) watcher=$($after.watcher) stale=$($timeout.ageSeconds)s removed=$($cleanup.Count)"
