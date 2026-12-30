param([Parameter(Mandatory)][ValidateSet('Reserve','Trial')][string]$Role,
      [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Seal)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
if ($args.Count -or $root -cnotmatch '\AC:\\rightpad-artifacts\\test-results\\[0-9]{8}-face-preflight-r[1-9][0-9]*\\evidence\z'){throw 'Not a private inspection task'}
try{
    if ((Get-FileHash -LiteralPath "$root\plan.json").Hash -cne $Seal){throw 'Changed plan'}
    $plan=Get-Content -LiteralPath "$root\plan.json" -Raw -Encoding UTF8|ConvertFrom-Json
    if ($plan.live -isnot [bool] -or $plan.live -or $plan.root -cne $root -or $plan.key -cnotmatch '\A[a-f0-9]{32}\z' -or
        (Test-Path -LiteralPath "$root\$Role-ready.json") -or (Test-Path -LiteralPath "$root\abort")){throw 'Refusing live or reused plan'}
    foreach($marker in 'switch','candidate','guarding','go','recovering','restarted','restored'){
        if (Test-Path -LiteralPath "$root\$marker.json"){throw 'Unexpected live marker'}
    }
    foreach($pin in $plan.pins){
        if ([IO.Path]::GetFileName($pin.name) -cne $pin.name -or (Get-FileHash -LiteralPath "$root\$($pin.name)").Hash -cne $pin.hash){throw 'Guard pin failed'}
    }
    . "$root\Identity.ps1"
    . "$root\F7Package.ps1"
    . "$root\Checks.ps1"
    . "$root\PhoneProtection.ps1"
    $plan|Add-Member -NotePropertyName user -NotePropertyValue ([Security.Principal.WindowsIdentity]::GetCurrent().Name)
    $ctx=Get-OwnContext
    if ($ctx.explorerSessions -notcontains $plan.session){throw 'Explorer user/session mismatch'}
    $ctx.Remove('user')
    Assert-PhonePaths
    Assert-PhoneInstance
    $birth=[Diagnostics.Process]::GetCurrentProcess().StartTime.ToFileTimeUtc().ToString()
    Write-EventRecord "$Role-ready" @{context=$ctx;birth=$birth;original=$plan.original;watcher=$plan.watcher
        checkedTargets=$true;key=$plan.key;live=$false;backup=$plan.backup;testHash=$plan.testHash;seal=$Seal}
    if($Role -eq 'Trial'){
        $wait=[Diagnostics.Stopwatch]::StartNew()
        while(!(Test-Flag 'probe-ready')){
            if($wait.Elapsed.TotalSeconds -gt 30 -or (Test-Path -LiteralPath "$root\abort")){throw 'No reserve'}
            Start-Sleep -Milliseconds 100
        }
        $other=Read-Flag 'Reserve-ready'
        $peer=Get-Process -Id $other.context.pid -ErrorAction Stop
        if($other.key -cne $plan.key -or $peer.HasExited -or $peer.SessionId -ne $plan.session -or
            $peer.Id -eq $PID -or $peer.StartTime.ToFileTimeUtc().ToString() -cne $other.birth){throw 'Wrong reserve'}
    }
    # Only an ephemeral event, one heartbeat file and the original stale decision.
    Invoke-OfflineHandshake
    Assert-PhonePaths
    Assert-PhoneInstance
    Write-EventRecord "$Role-checked" @{key=$plan.key;seal=$Seal;live=$false;rechecked=$true;armed=$false}
}catch{
    [IO.File]::WriteAllText("$root\$Role-error.txt","$($_.Exception.Message) at $($_.InvocationInfo.ScriptName) line $($_.InvocationInfo.ScriptLineNumber)")
    throw
}
