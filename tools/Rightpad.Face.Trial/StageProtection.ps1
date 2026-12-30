# Materialize the reviewed MTrial functions, never dot-source its launcher.
# The desktop workers can load only the checks and offline handshake. Keep
# actual return functions as inert text for mock tests and later authorized use.
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference='Stop'
$base="$PSScriptRoot\..\Rightpad.MTrial\Safety"
$source="$base\Guard.ps1"
if ((Get-FileHash -LiteralPath $source).Hash -cne 'E2A136B2065976BC74B3EB24F628F67BBB4F5C9095B9D9439A0B3C51D24D93C1' -or
    (Get-FileHash -LiteralPath "$base\Identity.ps1").Hash -cne '2B72E66CEA79FE2A18E1061B967574A9600214F5FB26F02803DED5ECBCF8336D' -or
    (Get-FileHash -LiteralPath "$base\Verify.cs").Hash -cne '58A1752C5F7728E0DCEF2944F8423FAE397655BCB9A95DBDD0122DCCE900B9E0' -or
    (Get-FileHash -LiteralPath "$base\GuardChecks.ps1").Hash -cne '00B940FC514FC27A4EFC1EA44FC6917DA186443560E214430B0963F249C656F3'){throw 'Guard source changed'}
if ($Destination -cnotmatch '\AC:\\rightpad-artifacts\\test-results\\[0-9]{8}-face-preflight-r[1-9][0-9]*\\evidence\z' -or
    (Get-ChildItem -LiteralPath $Destination -Force)){throw 'Use an empty preflight folder'}
& "$base\GuardChecks.ps1" | Set-Content -LiteralPath "$Destination\original-checks.log" -Encoding UTF8
if ((Get-Content -LiteralPath "$Destination\original-checks.log" -Tail 1) -cne 'PASS all guard decisions (mock only)'){throw 'Guard regressions failed'}
$tokens=$errors=$null
$tree=[Management.Automation.Language.Parser]::ParseFile($source,[ref]$tokens,[ref]$errors)
if ($errors){throw $errors}
function Read-GuardBody([string]$Method){
    $defs=@($tree.FindAll({param($node) $node -is [Management.Automation.Language.FunctionDefinitionAst] -and $node.Name -ceq $Method},$false))
    if ($defs.Count -ne 1){throw "Expected guard function $Method"}
    $defs[0].Extent.Text
}
$checks=@(foreach($name in 'Write-EventRecord','Read-Flag','Test-Flag','Send-Beat','Get-Age','Assert-Context','Confirm-Original','Test-Rescue','Invoke-OfflineHandshake'){
    (Read-GuardBody $name).Replace('function Test-Rescue(','function Test-MTrialRescue(')
})
$checks|Set-Content -LiteralPath "$Destination\Checks.ps1" -Encoding utf8BOM
# Only a side-by-side return. Neither the launcher nor Recovery.ps1 -Mode
# Recover is appropriate for stopping a temporary receiver in this situation.
$restore=@(foreach($name in 'Wait-Healthy','Confirm-NaturalControl','Open-App','Assert-Trial','Return-Original','Watch-Trial'){
    Read-GuardBody $name
})
$restore+=@'
function Wait-PortsFree {
    $clock=[Diagnostics.Stopwatch]::StartNew()
    do {
        $endpoints=@(Get-NetUDPEndpoint -ErrorAction Stop)
        if ($endpoints.Count -and !@($endpoints|Where-Object LocalPort -in 50000,50001).Count){return}
        Start-Sleep -Milliseconds 150
    }while($clock.Elapsed.TotalSeconds -lt 4)
    throw 'Unable to verify both UDP ports released'
}
function Get-StatusFor($p){
    $s=Health $p $true
    if($s -and !$s.gamepadFailures -and $s.inputDesktopReadSucceeded -and $s.inputDesktopName -eq 'Default' -and
        $s.nativeOutputCadence -eq '250 Hz' -and $s.activeTouchMode -in 'SmoothBrake','SteadyFollow','ReducedInertia'){return $s}
}
'@
# The successful process/port restart marker is distinct from actual control.
# Never issue a restored marker without a complete mouse check.
$restore=($restore -join [Environment]::NewLine).Replace("Write-EventRecord 'restored' @{id=",
    'if(!$ok){throw ''Daily identity or settings changed''}; Write-EventRecord ''restarted'' @{id=')
$restore=$restore.Replace("if(!(Test-Flag 'post-input')){","if(!(Test-Flag 'restored')){").Replace(
    '$null=Confirm-NaturalControl $p $s', '$verified=Confirm-NaturalControl $p $s').Replace(
    "' 'post-input'", "' 'post-input'"+[Environment]::NewLine+
    '        if(!$verified){throw ''Unconfirmed phone control''}; Write-EventRecord ''restored'' @{id=$p.Id;control=$true}')
if (!$restore.Contains('if(!$verified)') -or !$restore.Contains("Write-EventRecord 'restarted'")){throw 'Unexpected return function'}
$restore|Set-Content -LiteralPath "$Destination\ReturnFunctions.txt" -Encoding utf8BOM
foreach($item in @('Identity.ps1','Verify.cs')){
    Copy-Item -LiteralPath "$base\$item" -Destination $Destination
}
foreach($item in @('F7Package.ps1','PhoneProtection.ps1','PreflightWorker.ps1','ProtectionChecks.ps1','StageProtection.ps1','Preflight.ps1')){
    Copy-Item -LiteralPath "$PSScriptRoot\$item" -Destination $Destination
}
