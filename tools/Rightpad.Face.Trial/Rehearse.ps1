param([Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-guard-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
$directory="C:\rightpad-artifacts\test-results\$Task"
$root="$directory\evidence"
$identity=Join-Path $PSScriptRoot '..\Rightpad.MTrial\Safety\Identity.ps1'
. $identity
. "$PSScriptRoot\Fixture.ps1"
if ($args.Count -or (Test-Path -LiteralPath "$root\run.json") -or
    (HashOf $identity) -cne '2B72E66CEA79FE2A18E1061B967574A9600214F5FB26F02803DED5ECBCF8336D'){throw 'Use a fresh rehearsal'}
Assert-DrillDirectory $directory
$fixture=Get-Content -LiteralPath "$root\fixture.json" -Encoding UTF8 -Raw | ConvertFrom-Json
$source='C:\rightpad-artifacts\test-results\20261230-face-safety-r20\manifest.json'
if ($fixture.key -cnotmatch '^[a-f0-9]{32}$' -or $fixture.task -cne $Task -or
    (HashOf $source) -cne 'B0D8B4EB630F37CF739F4832DA61EC41C45341DDD730A7BDD6636D9D97C440B6' -or
    $fixture.launcher -cne (HashOf "$PSScriptRoot\FixtureLauncher.ps1")){throw 'Invalid rehearsal inputs'}
$kit=Get-Content -LiteralPath $source -Encoding UTF8 -Raw | ConvertFrom-Json
$expected=@($kit|Where-Object {
    $_.path -like 'C:\rightpad-artifacts\builds\windows\20261230-face-safety-r20\Rightpad.Face.SafetyCheck\bin\Release\net10.0-windows\*' -or
    $_.path -eq 'C:\rightpad-artifacts\test-results\20261230-face-safety-r20\evidence\phone-frames.txt'
} | ForEach-Object {[pscustomobject]@{name=Split-Path $_.path -Leaf;hash=$_.sha256}})
if ($expected.Count -ne 10){throw 'Unexpected candidate manifest'}
AssertPackage "$directory\candidate" $expected
Assert-DrillPackage $directory $fixture
foreach($name in @('Guard.ps1','Fixture.ps1','Inspect.ps1','Prepare.ps1','Rehearse.ps1')){
    Copy-Item -LiteralPath "$PSScriptRoot\$name" -Destination $root
}
Copy-Item -LiteralPath $identity -Destination $root
$before=& "$PSScriptRoot\Inspect.ps1"
Save 'before.json' $before
$pins=@(foreach($name in @('Identity.ps1','Guard.ps1','Fixture.ps1','fixture.json','Inspect.ps1','Prepare.ps1','Rehearse.ps1')){
    [ordered]@{name=$name;hash=HashOf "$root\$name"}
})
Save 'run.json' ([ordered]@{key=$fixture.key;session=$before.session;integritySid='S-1-16-8192';desktop='Default';pinned=$pins})
$seal=HashOf "$root\run.json"
$hostExe=Join-Path $env:WINDIR 'System32\WindowsPowerShell\v1.0\powershell.exe'
$user=[Security.Principal.WindowsIdentity]::GetCurrent().Name
$principal=New-ScheduledTaskPrincipal -UserId $user -LogonType Interactive -RunLevel Limited
$options=New-ScheduledTaskSettingsSet -ExecutionTimeLimit (New-TimeSpan -Seconds 85) -MultipleInstances IgnoreNew -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
$registered=@{}
$passed=$false
try {
    foreach($role in @('Reserve','Trial')){
        $name="Rightpad-FaceDrill-$($fixture.key)-$role"
        if (Get-ScheduledTask -TaskName $name -TaskPath '\' -ErrorAction SilentlyContinue) {throw 'Name in use'}
        $arguments='-NoProfile -STA -NonInteractive -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "'+$root+'\Guard.ps1" -Role '+$role+' -Seal '+$seal
        $action=New-ScheduledTaskAction -Execute $hostExe -WorkingDirectory $root -Argument $arguments
        $null=Register-ScheduledTask -TaskName $name -TaskPath '\' -Principal $principal -Action $action -Settings $options
        $registered[$name]=$arguments
        Start-ScheduledTask -TaskName $name -TaskPath '\'
    }
    $clock=[Diagnostics.Stopwatch]::StartNew()
    while (!(Test-Path -LiteralPath "$root\complete.json")) {
        foreach($role in @('Reserve','Trial')){
            if (Test-Path -LiteralPath "$root\$role-error.txt"){throw (Get-Content -LiteralPath "$root\$role-error.txt" -Raw)}
        }
        if ($clock.Elapsed.TotalSeconds -gt 65){throw 'Observer timeout'}
        Start-Sleep -Milliseconds 250
    }
    $result=Get-Content -LiteralPath "$root\complete.json" -Raw -Encoding utf8|ConvertFrom-Json
    if ($result.live -ne $false -or $result.key -cne $fixture.key -or $result.cases -ne 4 -or $result.observer -eq $result.peer){throw 'Invalid handoff'}
    foreach($check in @('owner-lost','absolute-timeout','stale-heartbeat','peer-exit')){
        $proof=Get-Content -LiteralPath "$root\$check-done.json" -Raw -Encoding utf8|ConvertFrom-Json
        if ($proof.case -ne $check -or $proof.live -ne $false -or !$proof.restoredSyntheticPackage -or
            !$proof.restoredSyntheticSettings -or $proof.observer -ne $result.observer -or
            $proof.backup -cne $fixture.backup -or $proof.receiverExit -ne 0 -or $proof.keyboardOpens -ne 0 -or
            !$proof.memoryControl){throw "Failed $check"}
        Write-Output "PASS $check detected=$($proof.elapsedMs)ms heartbeats=$($proof.heartbeatChanges) peerAlive=$($proof.peerAlive) candidateExited=true restored=fixture"
    }
    $passed=$true
} finally {
    if (!$passed){[IO.File]::WriteAllText("$root\abort",'end')}
    $cleanup=@()
    foreach($name in $registered.Keys){
        $until=[datetime]::UtcNow.AddSeconds(24)
        do {
            $current=Get-ScheduledTask -TaskPath '\' -TaskName $name
            if ($current.State -notin 'Running','Queued'){break}
            Start-Sleep -Milliseconds 250
        } while ([datetime]::UtcNow -lt $until)
        if ($current.Actions.Count -ne 1 -or $current.Actions[0].Execute -ine $hostExe -or
            $current.Actions[0].Arguments -cne $registered[$name]){throw 'Task identity mismatch'}
        $code=(Get-ScheduledTaskInfo -TaskPath '\' -TaskName $name).LastTaskResult
        Unregister-ScheduledTask -TaskPath '\' -TaskName $name -Confirm:$false
        $left=Get-ScheduledTask -TaskPath '\' -TaskName $name -ErrorAction SilentlyContinue
        $cleanup+=@([ordered]@{task=$name;state=$current.State.ToString();code=$code;removed=(!$left)})
    }
    Save 'cleanup.json' $cleanup
    $after=& "$PSScriptRoot\Inspect.ps1"
    Save 'after.json' $after
    foreach($field in @('pid','born','watcher','watcherBorn','session','loadedReceiver','loadedBridge','brokerPid','launcher')){
        if ($before.$field -cne $after.$field){throw "Daily context changed: $field"}
    }
    if (@($cleanup|Where-Object {!$_.removed -or $_.state -in 'Running','Queued' -or ($passed -and $_.code -ne 0)}).Count) {throw 'Check temporary task cleanup'}
}
Save 'pass.json' @{live=$false;beforeAfterSame=$true;pid=$after.pid;watcher=$after.watcher
    verifiedFiles=$after.verifiedFiles;tasksRemoved=$cleanup.Count;cases=$result.cases;seal=$seal}
Write-Output "PASS independent guards cleaned, F7=$($after.pid) watcher=$($after.watcher), loaded package and UDP unchanged"
