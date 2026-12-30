param([Parameter(Mandatory)][ValidateSet('Reserve','Trial')][string]$Role,
      [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Seal)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$dir=Split-Path $root -Parent
if ($args.Count -or $root -notmatch '^C:\\rightpad-artifacts\\test-results\\[0-9]{8}-face-guard-r[1-9][0-9]*\\evidence$') {throw 'Wrong rehearsal root'}
$timer=[Diagnostics.Stopwatch]::StartNew()
function Wait-Marker([string]$Marker) {
    while (!(Test-Path -LiteralPath "$root\$Marker.json")) {
        if ($timer.Elapsed.TotalSeconds -gt 54 -or (Test-Path -LiteralPath "$root\abort") -or
            (Test-Path -LiteralPath "$root\Reserve-error.txt") -or (Test-Path -LiteralPath "$root\Trial-error.txt")){throw "Timeout or stop: $Marker"}
        Start-Sleep -Milliseconds 60
    }
    Get-Content -LiteralPath "$root\$Marker.json" -Raw -Encoding UTF8|ConvertFrom-Json
}
function Invoke-ReceiverProbe([string]$Scenario,$Peer){
    Assert-DrillPackage $dir $fixture
    $token=[guid]::NewGuid().ToString('N')
    $app="$dir\candidate\Rightpad.Face.SafetyCheck.exe"
    $start=New-Object Diagnostics.ProcessStartInfo
    $start.FileName=$app
    $start.WorkingDirectory="$dir\candidate"
    $start.Arguments="--trial-receiver $($fixture.task)"
    $start.CreateNoWindow=$true
    $start.UseShellExecute=$false
    $start.RedirectStandardInput=$start.RedirectStandardOutput=$start.RedirectStandardError=$true
    $start.EnvironmentVariables['RIGHTPAD_FACE_DRILL']=$token
    $start.EnvironmentVariables['DOTNET_ROOT']='C:\rightpad-artifacts\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
    $start.EnvironmentVariables['DOTNET_PROCESSOR_COUNT']='2'
    $child=[Diagnostics.Process]::Start($start)
    try {
        $null=$child.Handle
        $errors=$child.StandardError.ReadToEndAsync()
        $ready=$child.StandardOutput.ReadLineAsync()
        if (!$ready.Wait(5000) -or $ready.Result -cne "READY $token $($child.Id) memory movement click M keyboard=0" -or
            $child.HasExited -or $child.Path -ine $app -or $child.SessionId -ne $plan.session){throw 'Temporary receiver not ready'}
        $dll=@($child.Modules | Where-Object ModuleName -eq 'Rightpad.Receiver.dll')
        if ($dll.Count -ne 1 -or $dll[0].FileName -ine "$dir\candidate\Rightpad.Receiver.dll" -or
            @($child.Modules | Where-Object ModuleName -eq 'Rightpad.VirtualHid.dll').Count){throw 'Wrong receiver DLL'}
        $birth=$child.StartTime.ToFileTimeUtc().ToString()
        $tail=$child.StandardOutput.ReadToEndAsync()
        [IO.File]::WriteAllText("$dir\fixture\release\Rightpad.Receiver.dll",'inert replacement')
        [IO.File]::WriteAllText("$dir\fixture\synthetic.json",'{"fixture":false}')
        Save "$Scenario-start.json" @{id=$child.Id;created=$birth;key=$plan.key}
        $seen=Wait-Marker "$Scenario-ack"
        if ($seen.pid -ne $Peer.Id -or $seen.key -ne $plan.key){throw 'Stale peer acknowledgment'}
        $clock=[Diagnostics.Stopwatch]::StartNew()
        $last=$count=0
        $beat=[IO.File]::GetLastWriteTimeUtc("$root\$Scenario-beat").Ticks
        if ($Scenario -eq 'owner-lost') { $child.StandardInput.Close() }
        while ($true) {
            $elapsed=$clock.ElapsedMilliseconds
            $stamp=[IO.File]::GetLastWriteTimeUtc("$root\$Scenario-beat").Ticks
            if ($stamp -gt $beat) {$last=$elapsed;$beat=$stamp;$count++}
            if ($Peer.HasExited) { $cause='peer-exit';break }
            if ($child.HasExited) { $cause='owner-lost';break }
            if ($elapsed-$last -ge 1000) { $cause='stale-heartbeat';break }
            if ($elapsed -ge 2100) { $cause='absolute-timeout';break }
            if (Test-Path -LiteralPath "$root\abort") {throw 'Inspection aborted'}
            Start-Sleep -Milliseconds 40
        }
        if (!$child.HasExited) { $child.StandardInput.WriteLine("stop $token"); $child.StandardInput.Close() }
        $expected=if($Scenario -eq 'owner-lost'){'owner-lost'}else{'stop'}
        if (!$child.WaitForExit(4500) -or $child.ExitCode -ne 0 -or $errors.Result -or
            $tail.Result.Trim() -cne "CLOSED $token $expected"){throw 'Candidate did not close as expected'}
        # Never invoke recovery until this exact test process has exited.
        Invoke-DrillRestore $dir $fixture
        if ($cause -ne $Scenario -or ($cause -eq 'absolute-timeout' -and $count -lt 2)){throw "Unexpected cause $cause"}
        Save "$Scenario-done.json" ([ordered]@{case=$cause;elapsedMs=$elapsed;heartbeatChanges=$count
            peerAlive=!$Peer.HasExited;child=$child.Id;birth=$birth;receiverExit=$child.ExitCode
            keyboardOpens=0;memoryControl=$true;restoredSyntheticPackage=$true;restoredSyntheticSettings=$true
            backup=$fixture.backup;live=$false;observer=$PID})
    }finally{
        if (!$child.HasExited) { $child.StandardInput.Close();$null=$child.WaitForExit(10000) }
        $child.Dispose()
    }
}
try {
    if ((Get-FileHash -LiteralPath "$root\run.json").Hash -cne $Seal){throw 'Wrong round'}
    $plan=Get-Content -LiteralPath "$root\run.json" -Raw -Encoding UTF8|ConvertFrom-Json
    foreach($file in $plan.pinned){
        if ([IO.Path]::GetFileName($file.name) -ne $file.name -or
            (Get-FileHash -LiteralPath "$root\$($file.name)").Hash -cne $file.hash){throw 'Changed guard'}
    }
    . "$root\Identity.ps1"
    . "$root\Fixture.ps1"
    $fixture=Get-Content -LiteralPath "$root\fixture.json" -Raw -Encoding UTF8 |ConvertFrom-Json
    if ($plan.key -cne $fixture.key -or $fixture.task -cne (Split-Path $dir -Leaf) -or
        $fixture.live -ne $false -or (Test-Path -LiteralPath "$root\$Role-ready.json")){throw 'Duplicate or live trial'}
    $plan | Add-Member -NotePropertyName user -NotePropertyValue ([Security.Principal.WindowsIdentity]::GetCurrent().Name)
    $ctx=Get-OwnContext
    if ($ctx.explorerSessions -notcontains $plan.session){throw 'Not interactive user'}
    $ctx.Remove('user')
    Assert-DrillPackage $dir $fixture
    Save "$Role-ready.json" @{key=$plan.key;context=$ctx;birth=([Diagnostics.Process]::GetCurrentProcess().StartTime.ToFileTimeUtc().ToString())}
    $cases=@('owner-lost','absolute-timeout','stale-heartbeat','peer-exit')
    if ($Role -eq 'Reserve') {
        $trial=Wait-Marker 'Trial-ready'
        $other=Get-Process -Id $trial.context.pid -ErrorAction Stop
        $null=$other.Handle
        if ($trial.key -cne $plan.key -or $other.Id -eq $PID -or $other.SessionId -ne $plan.session -or
            $other.StartTime.ToFileTimeUtc().ToString() -ne $trial.birth -or $other.Path -ine (Get-Process -Id $PID).Path) {
            throw 'Incorrect primary guard'
        }
        foreach ($case in $cases) { Invoke-ReceiverProbe $case $other }
        Save 'complete.json' @{key=$plan.key;observer=$PID;peer=$other.Id;cases=$cases.Count;live=$false}
    }else{
        $reserve=Wait-Marker 'Reserve-ready'
        if ($reserve.key -cne $plan.key -or $reserve.context.pid -eq $PID) {throw 'Wrong observer'}
        foreach ($case in $cases) {
            $start=Wait-Marker "$case-start"
            if ($start.key -cne $plan.key) {throw 'Stale request'}
            [IO.File]::WriteAllText("$root\$case-beat",'1')
            Save "$case-ack.json" @{pid=$PID;key=$plan.key}
            if ($case -eq 'peer-exit') {return}
            if ($case -eq 'stale-heartbeat') { $null=Wait-Marker "$case-done";continue }
            while (!(Test-Path -LiteralPath "$root\$case-done.json")){
                if ($timer.Elapsed.TotalSeconds -gt 54 -or (Test-Path -LiteralPath "$root\abort") -or
                    (Test-Path -LiteralPath "$root\Reserve-error.txt")){throw 'Reserve lost'}
                [IO.File]::WriteAllText("$root\$case-beat",$timer.ElapsedMilliseconds.ToString())
                Start-Sleep -Milliseconds 120
            }
        }
    }
}catch{
    [IO.File]::WriteAllText("$root\$Role-error.txt",($_.Exception.Message+' '+$_.ScriptStackTrace))
    exit 1
}
