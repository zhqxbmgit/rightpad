param([ValidateSet('Inspect','Trial','Reserve')][string]$Role='Inspect')
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$plan=Get-Content -LiteralPath "$root\plan.json" -Raw -Encoding UTF8 | ConvertFrom-Json
. "$root\Identity.ps1"
function Write-EventRecord([string]$Name,$Value){
    Save ($Name+'.json') @{at=[datetimeoffset]::Now.ToString('o');data=$Value;owner=$PID}
}
function Test-Flag([string]$Name){Test-Path -LiteralPath "$root\$Name.json"}
function Read-Flag([string]$Name){(Get-Content -LiteralPath "$root\$Name.json" -Raw -Encoding UTF8 | ConvertFrom-Json).data}
function Assert-Context($p){
    if(!$p -or $p.HasExited){throw 'Missing process'}
    $d=Get-DesktopIdentity $p
    if($d.User -ne $plan.user -or $d.SessionId -ne $plan.session -or
        $d.IntegritySid -ne $plan.integritySid -or $d.Desktop -ne $plan.desktop -or
        $d.ExplorerSessionIds -notcontains $plan.session){throw 'Unexpected user, desktop, integrity or explorer session'}
}
function Confirm-Original($p,[bool]$Initial){
    Assert-Context $p
    AssertBare $p
    AssertLoaded $p $plan.hash
    if($Initial -and ($p.Id -ne $plan.original -or $p.StartTime.ToFileTimeUtc().ToString() -ne $plan.created)){throw 'Daily instance changed'}
    $w=WaitProductWatcher $p $plan.watcherHash
    Assert-Context $w
    return $w
}
function Confirm-Files {
    if((HashOf "$($plan.backup)\Recovery.ps1") -ne $plan.recoveryHash -or
       (HashOf "$($plan.backup)\manifest.json") -ne $plan.manifestHash){throw 'Recovery files changed'}
    $null=& "$($plan.backup)\Recovery.ps1" -Mode Preflight
    AssertPackage $plan.formal $plan.old
    AssertPackage "$($plan.backup)\release" $plan.old
    AssertPackage $plan.candidateDir $plan.new
    if((HashOf $plan.settings) -ne $plan.settingsHash -or (HashOf "$root\trial-settings.json") -ne $plan.settingsHash -or
        (HashOf "$($plan.backup)\settings.json") -ne $plan.settingsHash -or
        (HashOf $plan.identity) -ne $plan.identityHash){throw 'Settings or identity changed'}
    if((HashOf "$($plan.backup)\receiver-id.copy") -ne $plan.identityHash){throw 'Bad identity backup'}
    $m=Get-Content -LiteralPath "$($plan.backup)\manifest.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    if($m.releaseTarget -ne $plan.formal -or $m.settingsTarget -ne $plan.settings -or $m.launcher -ne $plan.launcher){throw 'Wrong restore target'}
    foreach($entry in $plan.workerFiles){if((HashOf $entry.path) -ne $entry.hash){throw 'Guard package changed'}}
}
function Get-StatusFor($p){
    $s=Health $p $true
    $rightMode=if($p.Path -eq $plan.testExe){$s.motionMode -like 'M-R1 *8 ms*Q0-C*1000 Hz*'}else{$s.motionMode -eq $plan.motion}
    if($s -and !$s.gamepadFailures -and $rightMode -and $s.inputDesktopReadSucceeded -and $s.inputDesktopName -eq 'Default'){return $s}
}
function Wait-Healthy($p,[int]$Seconds){
    $clock=[Diagnostics.Stopwatch]::StartNew()
    do{
        if(!$p -or $p.HasExited){throw 'Receiver exited'}
        $s=Get-StatusFor $p
        if($s){return $s}
        Start-Sleep -Milliseconds 240
    }while($clock.Elapsed.TotalSeconds -lt $Seconds)
    throw 'Receiver did not regain both ports and healthy connected status'
}
function Test-ButtonsReleased {
    [Windows.Forms.Control]::MouseButtons -eq [Windows.Forms.MouseButtons]::None
}
function Wait-Idle($p){
    $end=[datetime]::UtcNow.AddSeconds(35)
    do{
        $s=Get-StatusFor $p
        if($s -and $null -eq $s.activeTouchSessionId -and ($null -eq $s.lastAcceptedTouchAgeMs -or $s.lastAcceptedTouchAgeMs -gt 800) -and
            (Test-ButtonsReleased) -and
            ($null -eq $s.lastMotionOutputAgeMs -or $s.lastMotionOutputAgeMs -gt 500)){return}
        Start-Sleep -Milliseconds 350
    }while([datetime]::UtcNow -lt $end)
    throw 'Waiting for an idle gap timed out, no switch'
}
function Confirm-NaturalControl($p,$s,[string]$Title,[string]$Marker){
    $controlCheck=@{after=$null;ok=$false}
    $check=[Func[bool]]{
        $status=Get-StatusFor $p
        $controlCheck.after=$status
        $controlCheck.ok=[bool]($status -and $status.senderRunId -eq $s.senderRunId -and
            $null -eq $status.activeTouchSessionId -and
            ($status.mouseOutputSuccesses-$s.mouseOutputSuccesses) -ge ($status.motionOutputEvents-$s.motionOutputEvents+2) -and
            $status.acceptedSamples -gt $s.acceptedSamples -and $status.motionOutputEvents -gt $s.motionOutputEvents)
        return $controlCheck.ok
    }
    $result=[MTrialCheck]::Check($Title,$root,($Marker -eq 'input'),$p,$check)
    $after=$controlCheck.after
    $blank=$result -eq 'move-down-up'
    Write-EventRecord ($Marker+'-window') $result
    $ok=$blank -and $controlCheck.ok
    Write-EventRecord $Marker @{moveDownUp=$blank;receiverOutputAndTouchAdvanced=$ok;originalPid=$p.Id;beforeSamples=$s.acceptedSamples;afterSamples=$after.acceptedSamples;beforeMouse=$s.mouseOutputSuccesses;afterMouse=$after.mouseOutputSuccesses;beforeMotion=$s.motionOutputEvents;afterMotion=$after.motionOutputEvents}
    return $ok
}
function Wait-PortsFree {
    $end=[datetime]::UtcNow.AddSeconds(4)
    do{
        if(!@(Get-NetUDPEndpoint -LocalPort 50000,50001 -ErrorAction SilentlyContinue).Count){return}
        Start-Sleep -Milliseconds 150
    }while([datetime]::UtcNow -lt $end)
    throw 'Unable to verify both ports released'
}
function Open-App([string]$Path,[string]$Arguments,[bool]$WithChannel){
    $si=New-Object Diagnostics.ProcessStartInfo
    $si.FileName=$Path
    $si.WorkingDirectory=Split-Path -Parent $Path
    $si.UseShellExecute=$false
    $si.CreateNoWindow=$true
    $si.WindowStyle=if($WithChannel){[Diagnostics.ProcessWindowStyle]::Normal}else{[Diagnostics.ProcessWindowStyle]::Hidden}
    $si.Arguments=$Arguments
    if($WithChannel){
        if(Test-Flag 'recovering'){throw 'Recovery in progress'}
        $si.EnvironmentVariables['RIGHTPAD_MTRIAL_TICKET']=$plan.key
    }
    $p=[Diagnostics.Process]::Start($si)
    $null=$p.Handle
    return $p
}
function Assert-Trial($p,[switch]$Loaded){
    if(!$p -or $p.HasExited -or $p.SessionId -ne $plan.session -or $p.Path -ne $plan.testExe){throw 'Unexpected candidate path or session'}
    $line=ArgsOf $p
    if(!$line.Contains('--dev-settings-path') -or !$line.Contains("$root\trial-settings.json")){throw 'Unexpected trial arguments'}
    if(Test-Flag 'candidate'){
        $c=Read-Flag 'candidate'
        if($c.id -ne $p.Id -or $c.created -ne $p.StartTime.ToFileTimeUtc().ToString()){throw 'Candidate instance changed'}
    }
    if($Loaded){
        Assert-Context $p
        $p.Refresh()
        $dll=@($p.Modules | Where-Object ModuleName -eq 'Rightpad.Receiver.dll')
        if($dll.Count -ne 1 -or $dll[0].FileName -ne $plan.testDll -or (HashOf $plan.testDll) -ne $plan.testHash){throw 'Candidate assembly mismatch'}
        $bridge=@($p.Modules | Where-Object ModuleName -eq 'Rightpad.VirtualHid.dll')
        if($bridge.Count -ne 1 -or $bridge[0].FileName -ne "$($plan.candidateDir)\Rightpad.VirtualHid.dll" -or
           (HashOf $bridge[0].FileName) -ne (HashOf "$($plan.formal)\Rightpad.VirtualHid.dll")){throw 'Candidate bridge mismatch'}
    }
}
function Return-Original {
    Write-EventRecord 'recovering' $Role
    $p=Receiver
    if($p -and $p.Path -eq $plan.testExe){
        $null=$p.Handle
        Assert-Trial $p
        $event=$null
        if([Threading.EventWaitHandle]::TryOpenExisting(('Local\rightpad.MTrial.Stop.'+$plan.key),[ref]$event)){
            try{$null=$event.Set()}finally{$event.Dispose()}
            $null=$p.WaitForExit(4500)
        }
        if(!$p.HasExited){Assert-Trial $p;$p.Kill();if(!$p.WaitForExit(4500)){throw 'Test receiver failed to stop'}}
        Wait-PortsFree
        $p=$null
    }
    if($p -and $p.Id -eq $plan.original -and $p.StartTime.ToFileTimeUtc().ToString() -eq $plan.created){
        $event=$null
        if([Threading.EventWaitHandle]::TryOpenExisting(('Local\rightpad.Receiver.PlannedExit.'+$plan.original+'.'+$plan.created),[ref]$event)){
            try{if($event.WaitOne(0)){$null=$event.Reset()}}finally{$event.Dispose()}
        }
    }
    if(!$p){
        AssertPackage $plan.formal $plan.old
        Wait-PortsFree
        $p=Open-App $plan.exe '' $false
    }
    $s=Wait-Healthy $p 20
    $w=Confirm-Original $p $false
    $ok=(HashOf $plan.settings) -eq $plan.settingsHash -and (HashOf $plan.identity) -eq $plan.identityHash
    Write-EventRecord 'restored' @{id=$p.Id;created=$p.StartTime.ToFileTimeUtc().ToString();watcher=$w.Id;connected=$true;ports=$true;settingsAndIdentityMatch=$ok;hash=$plan.hash}
    if(!(Test-Flag 'post-input')){
        $null=Confirm-NaturalControl $p $s '已回到日常接收器   ·   确认鼠标' 'post-input'
    }
}
function Preflight {
    $ctx=Get-OwnContext
    if($ctx.explorerSessions -notcontains $plan.session){throw 'Explorer mismatch'}
    Confirm-Files
    $p=Receiver
    $w=Confirm-Original $p $true
    $s=Wait-Healthy $p 7
    $screen=[Windows.Forms.Screen]::FromPoint([Windows.Forms.Cursor]::Position).Bounds
    if($screen.Width -lt 900 -or $screen.Height -lt 600){throw 'Screen too small'}
    if([Windows.Forms.Screen]::AllScreens.Count -eq 1){
        $display=[Windows.Forms.Screen]::PrimaryScreen.DeviceName
        foreach($x in @($screen.Left,($screen.Right-1),$screen.Right)){
            foreach($y in @($screen.Top,($screen.Bottom-1),$screen.Bottom)){
                $point=[Drawing.Point]::new($x,$y)
                if(![MTrialCheck]::SameDisplay($display,$point) -or [MTrialCheck]::SameDisplay('mock-other',$point)){throw 'Monitor identity check failed'}
            }
        }
        Write-EventRecord ($Role+'-edges') @{display=$display;points=9;changedDisplayRejected=$true;synthetic=$true}
    }
    if(!(Test-Path -LiteralPath "$root\trial-settings.json")){throw 'No isolated settings'}
    $name='Local\rightpad.MTrial.Stop.'+$plan.key
    if($Role -eq 'Inspect'){
        $probe=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::ManualReset,($name+'.probe'))
        try{
            $second=[Threading.EventWaitHandle]::OpenExisting($name+'.probe')
            try{if(!$second.Set() -or !$probe.WaitOne(1000)){throw 'Stop signal check failed'}}finally{$second.Dispose()}
        }finally{$probe.Dispose()}
    }
    Write-EventRecord ($Role+'-ready') @{context=$ctx;birth=(Get-Process -Id $PID).StartTime.ToFileTimeUtc().ToString();watcher=$w.Id;original=$p.Id;backup=$plan.backup;hash=$plan.hash;healthy=$true;trial=$plan.live;motion=$s.motionMode;screen="$($screen.Width)x$($screen.Height)";backupTargetsChecked=$true;settingsHash=$plan.settingsHash;testHash=$plan.testHash;releaseFiles=@($plan.old).Count;trialFiles=@($plan.new).Count}
}
function Start-Trial {
    if(!(Test-Flag 'Reserve-ready') -or !(Test-Flag 'Trial-ready') -or !$plan.live){throw 'Both protections required'}
    $p=Receiver
    $watch=Confirm-Original $p $true
    $null=$p.Handle
    Confirm-Files
    Wait-Idle $p
    if((HashOf $plan.settings) -ne $plan.settingsHash -or (HashOf $plan.dll) -ne $plan.hash -or $watch.HasExited -or $p.HasExited){throw 'Daily instance changed before switch'}
    $armed=Read-Flag 'Reserve-ready'
    $r=Get-Process -Id $armed.context.pid -ErrorAction Stop
    if(!$r -or $r.HasExited -or $r.SessionId -ne $plan.session -or $r.StartTime.ToFileTimeUtc().ToString() -ne $armed.birth -or !(Test-Flag 'guarding')){throw 'Reserve missing'}
    if((Test-Path -LiteralPath "$root\stop") -or (Test-Flag 'recovering') -or (Get-Age 'reserve-heartbeat') -gt 3){throw 'Stop requested or no live reserve'}
    $event=[Threading.EventWaitHandle]::OpenExisting(('Local\rightpad.Receiver.PlannedExit.'+$plan.original+'.'+$plan.created))
    try{
        if($event.WaitOne(0)){throw 'Already disarmed'}
        Write-EventRecord 'switch' $p.Id
        if(!$event.Set()){throw 'Could not disarm'}
        $p.Kill()
        if(!$p.WaitForExit(4800) -or !$watch.WaitForExit(5000)){throw 'Old instance or watcher not released'}
    }finally{$event.Dispose()}
    Wait-PortsFree
    if((Test-Path -LiteralPath "$root\stop") -or (Get-Age 'reserve-heartbeat') -gt 4){throw 'Lost reserve before candidate launch'}
    $p=Open-App $plan.testExe ('--dev-settings-path "'+$root+'\trial-settings.json"') $true
    Write-EventRecord 'candidate' @{id=$p.Id;created=$p.StartTime.ToFileTimeUtc().ToString()}
    $s=Wait-Healthy $p 12
    Assert-Trial $p -Loaded
    Write-EventRecord 'loaded' @{pid=$p.Id;dll=$plan.testDll;hash=$plan.testHash;motion=$s.motionMode;ports=$true;connected=$true}
    if(!(Confirm-NaturalControl $p $s '进入甲组前   ·   先确认鼠标' 'input')){throw 'No natural movement, left down and up confirmation'}
    if((Test-Path -LiteralPath "$root\stop") -or (Test-Flag 'recovering')){throw 'Stopped before comparison'}
    Write-EventRecord 'go' @{freeDesktop=[bool]$plan.freeDesktop}
    $timeout=[Diagnostics.Stopwatch]::StartNew()
    $since=[Diagnostics.Stopwatch]::StartNew()
    while(!$p.WaitForExit(700)){
        if((Test-Path -LiteralPath "$root\stop") -or (Test-Flag 'recovering')){break}
        $expired=if($plan.freeDesktop){$timeout.Elapsed.TotalSeconds -gt 905}else{(Get-Age 'switch.json') -gt 615}
        if((Get-Age 'reserve-heartbeat') -gt 5 -or $expired){throw 'Trial expired or protection interrupted'}
        if($timeout.Elapsed.TotalSeconds -gt 5 -and (Get-Age 'window-heartbeat') -gt 4){throw 'Window stalled'}
        if(Get-StatusFor $p){$since.Restart()}
        Send-Beat 'trial-heartbeat'
        if($since.Elapsed.TotalSeconds -gt 5){throw 'Lost healthy right-hand connection'}
    }
    if($p.HasExited){Write-EventRecord 'trial-exit' $p.ExitCode}
}
function Send-Beat([string]$name){
    [IO.File]::WriteAllText("$root\$name",([datetime]::UtcNow.Ticks).ToString())
}
function Get-Age([string]$name){
    ([datetime]::UtcNow-[IO.File]::GetLastWriteTimeUtc("$root\$name")).TotalSeconds
}
function Test-Rescue([bool]$lost,[bool]$recovering,[bool]$started,[double]$age,[double]$beat,[double]$restoringFor,[double]$elapsedSinceGo=0){
    if($recovering){return ($lost -or $restoringFor -gt 48)}
    if($lost -or $age -gt $(if($plan.freeDesktop){995}else{620})){return $true}
    if($plan.freeDesktop -and $started -and $elapsedSinceGo -gt 910){return $true}
    if(!$started){return ($age -gt 80)}
    return ($beat -gt 9)
}
function Invoke-OfflineHandshake {
    # Only a test-specific event and a deliberately aging file. There is no
    # stop handle, no planned-exit access and no executable recovery callback.
    if($plan.live -or (Test-Flag 'switch')){throw 'Inspection only'}
    $name='Local\rightpad.MTrial.Drill.'+$plan.key
    if($Role -eq 'Reserve'){
        $probe=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::ManualReset,$name)
        try{
            Write-EventRecord 'probe-ready' @{reserved=$true}
            if(!$probe.WaitOne(55000)){throw 'Missing drill signal'}
            $other=Read-Flag 'Trial-ready'
            $peer=Get-Process -Id $other.context.pid -ErrorAction Stop
            if($peer.Id -eq $PID -or $peer.SessionId -ne $plan.session -or $peer.StartTime.ToFileTimeUtc().ToString() -ne $other.birth){throw 'Invalid drill peer'}
            $clock=[Diagnostics.Stopwatch]::StartNew()
            $initial=Get-Age 'probe-once'
            if($initial -gt 2 -or (Test-Rescue $false $false $true 2 $initial 0)){throw 'Early rescue decision'}
            do{
                Start-Sleep -Milliseconds 150
                $lag=Get-Age 'probe-once'
                if($clock.Elapsed.TotalSeconds -gt 15){throw 'Exceeded drill deadline'}
            }while(!(Test-Rescue $false $false $true 20 $lag 0))
            if($peer.HasExited -or $lag -le 9){throw 'Incomplete heartbeat drill'}
            Write-EventRecord 'probe-timeout' @{trialPid=$peer.Id;reservePid=$PID;ageSeconds=$lag;observationOnly=$true}
        }finally{$probe.Dispose()}
    }elseif($Role -eq 'Trial'){
        $probe=[Threading.EventWaitHandle]::OpenExisting($name)
        try{
            Send-Beat 'probe-once'
            if(!$probe.Set()){throw 'Drill signal failed'}
            $clock=[Diagnostics.Stopwatch]::StartNew()
            while(!(Test-Flag 'probe-timeout')){
                if($clock.Elapsed.TotalSeconds -gt 18){throw 'No drill response'}
                Start-Sleep -Milliseconds 150
            }
            $record=Read-Flag 'probe-timeout'
            if(!$record.observationOnly -or $record.trialPid -ne $PID -or $record.reservePid -eq $PID){throw 'Wrong drill response'}
            Write-EventRecord 'probe-confirmed' $true
        }finally{$probe.Dispose()}
    }
}
function Watch-Trial {
    $watch=[Diagnostics.Stopwatch]::StartNew()
    Send-Beat 'reserve-heartbeat'
    Write-EventRecord 'guarding' $true
    while(!(Test-Flag 'restored')){
        Send-Beat 'reserve-heartbeat'
        if(Test-Flag 'switch'){
            $owner=Read-Flag 'Trial-ready'
            $worker=Get-Process -Id $owner.context.pid -ErrorAction SilentlyContinue
            $lost=!$worker -or $worker.HasExited -or $worker.StartTime.ToFileTimeUtc().ToString() -ne $owner.birth
            $age=Get-Age 'switch.json'
            $lag=[Math]::Min((Get-Age 'trial-heartbeat'),(Get-Age 'go.json'))
            $started=Test-Flag 'go'
            $elapsedSinceGo=if($started){Get-Age 'go.json'}else{0}
            if(Test-Rescue $lost (Test-Flag 'recovering') $started $age $lag (Get-Age 'recovering.json') $elapsedSinceGo){
                Return-Original
                break
            }
        }elseif((Test-Flag 'Trial-error') -or $watch.Elapsed.TotalSeconds -gt 105){break}
        Start-Sleep -Milliseconds 400
    }
}
try {
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -Path "$root\Verify.cs" -ReferencedAssemblies System.Windows.Forms,System.Drawing
    if($Role -eq 'Inspect' -or !(Test-Flag 'switch')){Preflight}
    elseif($Role -ne 'Reserve'){throw 'Trial cannot restart'}
    else{$null=Get-OwnContext}
    if($Role -eq 'Inspect'){return}
    if(!$plan.live){Invoke-OfflineHandshake;return}
    if($Role -eq 'Reserve'){Watch-Trial;return}
    $lease=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::ManualReset,('Local\rightpad.MTrial.Stop.'+$plan.key))
    try{Start-Trial}finally{
        try{if((Test-Flag 'switch') -and !(Test-Flag 'restored') -and !(Test-Flag 'recovering')){Return-Original}}finally{$lease.Dispose()}
    }
}catch{
    Write-EventRecord ($Role+'-error') @{message=$_.Exception.Message;line=$_.InvocationInfo.ScriptLineNumber}
    throw
}finally{
    if($plan.live -and $Role -eq 'Reserve' -and ((Test-Flag 'restored') -or !(Test-Flag 'switch'))){
        if(Test-Flag 'restored'){
            $last=[datetime]::UtcNow.AddSeconds(55)
            while(!(Test-Flag 'post-input') -and [datetime]::UtcNow -lt $last){Start-Sleep -Milliseconds 450}
        }
        foreach($task in @($plan.reserveTask,$plan.trialTask)){
            if($task -and (Get-ScheduledTask -TaskName $task -ErrorAction SilentlyContinue)){Unregister-ScheduledTask -TaskName $task -Confirm:$false -ErrorAction SilentlyContinue}
        }
    }
}
