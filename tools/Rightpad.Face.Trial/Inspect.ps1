# Read-only. No flight logs, settings, device calls or communication with the receiver.
$ErrorActionPreference='Stop'
$helpers=Join-Path $PSScriptRoot '..\Rightpad.MTrial\Safety\Identity.ps1'
. $helpers
$formal='C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows'
$baseline='C:\rightpad-artifacts\test-results\20261224-m-gain-b\evidence\candidate.json'
if ((HashOf $baseline) -cne 'EB4AC8FF5D588930B8EA28B16FCD268F05D435CD59A3DCF99E53937A603A77D5') {throw 'F7 baseline changed'}
$entries=@(Get-Content -LiteralPath $baseline -Raw -Encoding UTF8 | ConvertFrom-Json | ForEach-Object {
    [pscustomobject]@{name=$_.path;hash=$_.sha256}
})
AssertPackage $formal $entries
$plan=@{formal=$formal;dll="$formal\Rightpad.Receiver.dll";exe="$formal\Rightpad.Receiver.exe"
    session=[Diagnostics.Process]::GetCurrentProcess().SessionId;user=[Security.Principal.WindowsIdentity]::GetCurrent().Name}
$p=Receiver
if (!$p -or !$plan.session) { throw 'Daily owner absent from this session' }
AssertBare $p
AssertLoaded $p (HashOf $plan.dll)
$w=WaitProductWatcher $p (HashOf "$formal\Rightpad.Recovery.exe")
foreach($current in @($p,$w)){
    $ctx=Get-DesktopIdentity $current
    if ($ctx.User -ne $plan.user -or $ctx.SessionId -ne $plan.session -or
        $ctx.ExplorerSessionIds -notcontains $plan.session -or $ctx.Desktop -ne 'Default' -or
        $ctx.IntegritySid -ne 'S-1-16-8192'){throw 'Owner, desktop or integrity changed'}
}
$ports=@(Get-NetUDPEndpoint -LocalPort 50000,50001)
if ($ports.Count -ne 2 -or ($ports.LocalPort|Sort-Object) -join ',' -ne '50000,50001' -or
    @($ports|Where-Object OwningProcess -ne $p.Id).Count){ throw 'Wrong UDP owner' }
$broker=Get-CimInstance Win32_Service -Filter "Name='libvirtualhid_broker'"
$nodes=@(Get-CimInstance Win32_PnPEntity -Filter "Name LIKE 'libvirtualhid%'" |
    Where-Object Name -in 'libvirtualhid Xbox 360 Controller','libvirtualhid Virtual HID Control Device' |
    Select-Object Name,Status,ConfigManagerErrorCode)
$drivers=@(Get-CimInstance Win32_PnPSignedDriver -Filter "DeviceName LIKE 'libvirtualhid%'" |
    Where-Object DeviceName -in 'libvirtualhid Xbox 360 Controller','libvirtualhid Virtual HID Control Device' |
    Select-Object DeviceName,DriverVersion,InfName,IsSigned)
$catalog='C:\Windows\System32\DriverStore\FileRepository\libvirtualhid.inf_amd64_64dd16b1b713557f\libvirtualhid.cat'
$signature=Get-AuthenticodeSignature -LiteralPath $catalog
$store=Split-Path $catalog
$signtool='C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\signtool.exe'
$bound=@(foreach($file in @('libvirtualhid.inf','libvirtualhid_umdf.dll','libvirtualhid_xbox360_umdf.dll')){
    $member=Join-Path $store $file
    $null=& $signtool verify /pa /c $catalog $member
    if ($LASTEXITCODE -ne 0){throw "Catalog verification failed for $file"}
    [pscustomobject]@{name=$file;catalogVerified=$true;sha256=HashOf $member}
})
if ($signature.Status.ToString() -ne 'Valid' -or (HashOf "$store\libvirtualhid.inf") -ne (HashOf 'C:\Windows\INF\oem57.inf') -or
    $broker.State -ne 'Running' -or $nodes.Count -ne 2 -or $drivers.Count -ne 2 -or
    @($nodes|Where-Object {$_.Status -ne 'OK' -or $_.ConfigManagerErrorCode -ne 0}).Count -or
    @($drivers|Where-Object InfName -ne 'oem57.inf').Count) { throw 'F7 dependency baseline needs review' }
$launcher='C:\rightpad\windows\tools\RightpadReceiverTask.ps1'
$framework=@($p.Modules | Where-Object ModuleName -in 'coreclr.dll','PresentationFramework.dll' | ForEach-Object {Split-Path (Split-Path $_.FileName) -Leaf})
if ($p.HasExited -or $w.HasExited) {throw 'Daily instance changed'}
[pscustomobject][ordered]@{
    utc=[datetime]::UtcNow.ToString('o');pid=$p.Id;born=$p.StartTime.ToFileTimeUtc().ToString()
    watcher=$w.Id;watcherBorn=$w.StartTime.ToFileTimeUtc().ToString();watcherArmed=$true
    session=$plan.session;matchesExplorerAndUser=$true;desktop=$ctx.Desktop;integrity='Medium'
    ports=@($ports.LocalPort|Sort-Object);verifiedFiles=$entries.Count
    loadedReceiver=HashOf $plan.dll;loadedBridge=HashOf "$formal\Rightpad.VirtualHid.dll"
    runtime=$framework;broker=$broker.State;brokerPid=$broker.ProcessId;nodes=$nodes;drivers=$drivers
    catalogStatus=$signature.Status.ToString();catalogMembers=$bound;launcher=HashOf $launcher
    scheduler=(Get-Service -Name Schedule).Status.ToString()
}
