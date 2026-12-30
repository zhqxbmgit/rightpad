# The independent workers use this same file. No listener, switch or recovery command.
function Assert-PhoneBuild([string]$Build,[string]$Seal) {
    if ($Build -cnotmatch '\A[0-9]{8}-face-phone-r[1-9][0-9]*\z' -or $Seal -cnotmatch '\A[A-F0-9]{64}\z'){throw 'Wrong phone task'}
    $target="$trialStore\$Build"
    $listing="$target\manifest.json"
    Assert-LocalItem $listing
    if ((HashOf $listing) -cne $Seal){throw 'Unverified build'}
    $pins=Get-Content -LiteralPath $listing -Raw -Encoding UTF8|ConvertFrom-Json
    foreach($pin in $pins){
        if ((HashOf $pin.path) -cne $pin.sha256){throw 'Phone build changed'}
    }
    $members=Get-Content -LiteralPath "$target\evidence\candidate.json" -Raw -Encoding UTF8|ConvertFrom-Json
    $stage="$target\candidate\Release"
    AssertPackage $stage $members
    if ($members.Count -ne 8 -or 'Rightpad.Recovery.exe' -in $members.name -or
        (Get-Content -LiteralPath "$target\evidence\checks.log" -Encoding UTF8 -Tail 1) -cne 'PASS phone preflight 83' -or
        (HashOf "$stage\Rightpad.Receiver.dll") -cne (HashOf "C:\rightpad-artifacts\builds\windows\$Build\Rightpad.Receiver.Tests\bin\Release\net10.0-windows\Rightpad.Receiver.dll") -or
        (HashOf "$stage\Rightpad.Receiver.dll") -ceq (HashOf "$f7Release\Rightpad.Receiver.dll")){throw 'Unexpected managed assembly or test result'}
    foreach($file in $members){
        Assert-LocalItem "$stage\$($file.name)"
        if ($file.name -notin 'Rightpad.Receiver.dll','Rightpad.Receiver.pdb' -and
            (HashOf "$f7Release\$($file.name)") -cne $file.hash){throw 'Apphost, native or runtime file changed'}
    }
    return $stage
}

# Preserve MTrial's handling of a missing owner, 80 s startup, 9 s stale heartbeat
# and 48 s recovery stall. A phone test has no free-desktop or keep-trial option.
function Test-Rescue([bool]$lost,[bool]$recovering,[bool]$started,[double]$age,[double]$beat,[double]$restoringFor,[double]$elapsedSinceGo=0){
    if (!$recovering -and ($age -ge 120 -or $age -lt 0 -or ($started -and
        ($elapsedSinceGo -ge 35 -or $beat -lt 0 -or $elapsedSinceGo -lt 0)))){return $true}
    return Test-MTrialRescue $lost $recovering $started $age $beat $restoringFor $elapsedSinceGo
}
function Assert-PhoneInstance {
    $owner=Receiver
    $watcher=Confirm-Original $owner $true
    if($watcher.Id -ne $plan.watcher -or $watcher.StartTime.ToFileTimeUtc().ToString() -cne $plan.watcherBorn){
        throw 'Daily recovery instance changed'
    }
    $ports=@(Get-NetUDPEndpoint -LocalPort 50000,50001 -ErrorAction Stop)
    if($ports.Count -ne 2 -or ($ports.LocalPort|Sort-Object) -join ',' -ne '50000,50001' -or
        @($ports|Where-Object OwningProcess -ne $owner.Id).Count -or $owner.HasExited -or $watcher.HasExited){
        throw 'Daily instance or port ownership changed'
    }
}
function Assert-PhonePaths {
    $backup=Assert-F7Snapshot $plan.snapshot $plan.receipt
    $stage=Assert-PhoneBuild $plan.build $plan.buildSeal
    if ($plan.formal -ine $f7Release -or $plan.exe -ine "$f7Release\Rightpad.Receiver.exe" -or
        $plan.dll -ine "$f7Release\Rightpad.Receiver.dll" -or $plan.backup -ine $backup -or
        $plan.hash -cne (HashOf "$backup\release\Rightpad.Receiver.dll") -or
        $plan.watcherHash -cne (HashOf "$backup\release\Rightpad.Recovery.exe") -or
        $plan.candidateDir -ine $stage -or $plan.testExe -ine "$stage\Rightpad.Receiver.exe" -or
        $plan.testDll -ine "$stage\Rightpad.Receiver.dll" -or $plan.testHash -cne (HashOf $plan.testDll) -or
        $plan.settings -ine "$f7Local\settings.json" -or $plan.identity -ine "$f7Local\receiver-id" -or
        $plan.launcher -ine 'C:\rightpad\windows\tools\RightpadReceiverTask.ps1' -or
        $plan.purpose -cne 'face-phone-check-v1' -or $plan.freeDesktop -isnot [bool] -or $plan.freeDesktop -or
        $plan.faceOutput -isnot [bool] -or $plan.faceOutput){throw 'Plan does not match this exact rollback pair'}
    AssertPackage $plan.formal $plan.old
    AssertPackage $plan.candidateDir $plan.new
}
