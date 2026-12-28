# Default and -VerifyOnly are offline. Each separately approved interactive
# session must have a fresh id. No catch-all or automatic capture on startup.
[CmdletBinding(DefaultParameterSetName='Verify')]
param(
    [Parameter(Mandatory)][ValidatePattern('^20261227-face-autofit-r[1-9][0-9]*$')][string]$Task,
    [Parameter(ParameterSetName='Verify')][switch]$VerifyOnly,
    [Parameter(ParameterSetName='Train',Mandatory)][switch]$TrainOnce,
    [Parameter(ParameterSetName='Train')][ValidateRange(1,6)][int]$Rounds=1,
    [Parameter(ParameterSetName='Train')][switch]$AllowCurrent,
    [Parameter(ParameterSetName='Train')][switch]$AllowLights,
    [Parameter(ParameterSetName='Train')][switch]$AllowValidation,
    [Parameter(ParameterSetName='Train')][switch]$AllowSave,
    [Parameter(ParameterSetName='Lamps',Mandatory)][switch]$LampOnce,
    [Parameter(ParameterSetName='Manage',Mandatory)][switch]$ManageOnce,
    [Parameter(ParameterSetName='Train',Mandatory)]
    [Parameter(ParameterSetName='Lamps',Mandatory)]
    [Parameter(ParameterSetName='Manage',Mandatory)]
    [ValidatePattern('\A[0-9]{8}-[0-9]{3}\z')][string]$Session
)
$mode=$PSCmdlet.ParameterSetName
$training=$mode -in 'Train','Verify'
if (($mode -ceq 'Train' -and (!$TrainOnce -or !$AllowLights -or !$AllowValidation -or !$AllowCurrent)) -or
    ($mode -ceq 'Lamps' -and !$LampOnce) -or ($mode -ceq 'Manage' -and !$ManageOnce)) {throw 'Incomplete request'}
$enableLights=$LampOnce.IsPresent -or $AllowLights.IsPresent
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.AutoFit\Guard.ps1"
$root=Get-RightpadArtifactRoot
Assert-RightpadPathSegment $Task
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7 -or
    $Task -cnotmatch '\A20261227-face-autofit-r[1-9][0-9]*\z') {throw 'Unexpected host or revision'}
$folder="$root\test-results\$Task"
$evidence="$folder\evidence"
$once="$folder\candidate\once"
$ticket="$evidence\ready.json"
$marker="$root\test-results\face-autofit-$Session-used"
$log="$evidence\release-$Session.log"
$scratch="$folder\scratch"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$program="$once\Rightpad.Face.AutoFit.dll"
function Assert-FreshSession {
    if ((Test-Path -LiteralPath $marker) -or (Test-Path -LiteralPath $log) -or
        (Test-Path -LiteralPath "$scratch\$Session")) {throw 'This session cannot restart'}
}
if ($mode -cne 'Verify') { Assert-FreshSession }
if ($training) { Assert-AutoFitProtection }
foreach ($path in $root,"$root\test-results",$folder,"$folder\candidate",$once,"$folder\scratch",
    $evidence,$ticket,"$evidence\proof.log") { Assert-GuidedPath $path }
$receipt='PASS fit offline '+(Get-FileHash -LiteralPath $ticket).Hash
$proof=@(Get-Content -LiteralPath "$evidence\proof.log" -Encoding utf8)
if ($proof.Count -ne 1 -or $proof[0] -cne $receipt) { throw 'Missing offline receipt' }
$ready=@(Get-Content -LiteralPath $ticket -Encoding utf8 -Raw | ConvertFrom-Json)
function Assert-FitFile($List,[string]$File) {
    $found=@($List | Where-Object { $_.Path -ceq $File })
    if ($found.Count -ne 1) {throw 'Expected one matching entry'}
    Assert-GuidedInputs $found
}
$names=@('Rightpad.Face.AutoFit.dll','Rightpad.Face.AutoFit.deps.json',
    'Rightpad.Face.AutoFit.runtimeconfig.json','fit.py','engine.py','locator.py','TinyVideo.exe',
    'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
if (Compare-Object $names @(Get-ChildItem -LiteralPath $once -Force | ForEach-Object Name) -CaseSensitive) {
    throw 'Unexpected package'
}
foreach ($name in $names) {Assert-FitFile $ready "$once\$name"}
Assert-FitFile $ready "$evidence\inputs.json"
$inputs=@(Get-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8 -Raw | ConvertFrom-Json)
foreach ($path in $PSCommandPath,$dotnet,"$PSScriptRoot\Test-FaceAutoFit.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.AutoFit\Guard.ps1","$PSScriptRoot\Rightpad.Face.Compare\Guard.ps1","$PSScriptRoot\Rightpad.Face.Compare\fit.py","$PSScriptRoot\Rightpad.Face.Library\Guard.ps1","$PSScriptRoot\Rightpad.Face.PersonalFit\Guard.ps1") {
    Assert-FitFile $inputs $path
}
foreach ($area in "$PSScriptRoot\Rightpad.Face.AutoFit","$RightpadSourceRoot\windows\Rightpad.Face.AutoFit") {
    Assert-GuidedPath $area
    foreach ($source in Get-ChildItem -LiteralPath $area -Force -File) {
        Assert-FitFile $inputs $source.FullName
    }
}
$verifyMode=if ($training) {'--proof'} else {'--proof-cpu'}
$verified=@(& $dotnet $program $verifyMode 2>&1)
if ($LASTEXITCODE -ne 0 -or $verified.Count -ne 1 -or $verified[0] -cne $receipt) { throw 'Offline verification failed' }

function Test-FitLine([string]$Line) {
    if ($Line -ceq 'PASS fit shutdown' -or $Line -ceq 'FAIL fit shutdown') {return $true}
    if ($Line -cnotmatch '\A(?:MODEL pid=(?<m>[1-9][0-9]{0,9}) cpu=1 locator=1|(?:CAMERA|TRAINER) pid=(?<c>[1-9][0-9]{0,9})|(?:MODEL_|TRAINER_)?EXIT pid=(?<w>[1-9][0-9]{0,9}) ack=(?:True|False) forced=(?:True|False) code=(?<code>0|-?[1-9][0-9]{0,9}))\z') {return $false}
    $number=0
    foreach ($key in 'm','c','w','code') {
        if ($Matches.ContainsKey($key) -and ![int]::TryParse($Matches[$key],[ref]$number)) {return $false}
    }
    return $true
}
# Every capture is an ordered, clean locator/camera lifetime. A new
# demonstration may only precede training. Two consecutive fits precede validation and a single lamp session.
function Get-FitRelease([string[]]$Lines, [bool]$Lights, [int]$Maximum=1) {
    $n=$Lines.Count-1
    if ($n -lt 0 -or $Lines[-1] -cne 'PASS fit shutdown' -or $Maximum -notin 1,2,3,4,5,6) {return 'Invalid'}
    foreach ($line in $Lines) { if (!(Test-FitLine $line)) {return 'Invalid'} }
    if ($n -eq 0) {return 'Idle'}
    $before=0; $fit=0; $after=0; $i=0
    while ($i -lt $n) {
        if ($Lines[$i] -cmatch '\ATRAINER pid=(\d+)\z') {
            if (!$Lights -or $fit -ge 2 -or $before -eq 0 -or $n-$i -lt 2) {return 'Invalid'}
            $trainerId=$Matches[1]
            if ($Lines[$i+1] -cne "TRAINER_EXIT pid=$trainerId ack=True forced=False code=0") {
                if ($n -eq ($i+2) -and $Lines[$i+1].StartsWith("TRAINER_EXIT pid=$trainerId ack=False ",[StringComparison]::Ordinal)) {return 'Cancelled'}
                return 'Invalid'
            }
            $fit++
            $i+=2
            if ($i -eq $n) {if ($fit -eq 2) {return 'Trained'}; return 'Partial'}
            continue
        }
        if (($fit -and ($fit -ne 2 -or $after -ge 2)) -or (!$fit -and $before -ge $Maximum) -or
            $Lines[$i] -cnotmatch '\AMODEL pid=(\d+) ') {return 'Invalid'}
        $modelId=$Matches[1]
        $mx="MODEL_EXIT pid=$modelId ack=True forced=False code=0"
        if ($n -eq ($i+2) -and $Lines[$i+1] -ceq $mx) {return 'Starting'}
        if ($n-$i -lt 4 -or $Lines[$i+1] -cnotmatch '\ACAMERA pid=(\d+)\z') {return 'Invalid'}
        $cameraId=$Matches[1]
        if ($cameraId -eq $modelId -or $Lines[$i+2] -cne "EXIT pid=$cameraId ack=True forced=False code=0" -or
            $Lines[$i+3] -cne $mx) {return 'Invalid'}
        $i+=4
        if ($fit) {
            $after++
            if ($i -eq $n) {if ($after -eq 1) {return 'Validation'}; return 'Lamps'}
            continue
        }
        $before++
        if ($i -eq $n) {return 'First'}
    }
    return 'Invalid'
}
function Test-FitResult([string]$Line, [string[]]$Released, [bool]$AlreadySeen, [bool]$Lights, [int]$Maximum=1) {
    if ($AlreadySeen) {return $false}
    $state=Get-FitRelease $Released $Lights $Maximum
    if ($Lights -and $state -ceq 'Validation') {
        return $Line -cmatch '\ARESULT PICK=None OLD=(Neither|Unknown) SINGLE=(Neither|Unknown)\z'
    }
    if ($Lights -and $state -ceq 'Lamps') {
        return $Line -cmatch '\ARESULT PICK=(Original|Automatic|Neighbours) OLD=(Better|Close|Worse|Neither|Unknown) SINGLE=(Better|Close|Worse|Neither|Unknown)\z'
    }
    return $false
}

if ($mode -ceq 'Verify') {
    # Only simulated strings. No marker write, discovery, process lookup,
    # Python runtime, WPF session, camera or model execution.
    $m='MODEL pid=7 cpu=1 locator=1'
    $c='CAMERA pid=8'
    $mx='MODEL_EXIT pid=7 ack=True forced=False code=0'
    $cx='EXIT pid=8 ack=True forced=False code=0'
    $t='TRAINER pid=9'
    $tx='TRAINER_EXIT pid=9 ack=True forced=False code=0'
    $cancel='TRAINER_EXIT pid=9 ack=False forced=True code=-1'
    $ok='PASS fit shutdown'
    $first=@($m,$c,$cx,$mx)
    $pair=@($t,$tx)
    $training=$first+($pair*2)
    $stopped=$first+@($t,$cancel,$ok)
    $validation=$training+$first
    $second=$validation+@($m.Replace('7','11'),$c.Replace('8','12'),$cx.Replace('8','12'),$mx.Replace('7','11'))
    $sample='RESULT PICK=Original OLD=Close SINGLE=Close'
    if ((Get-FitRelease @($ok) $false) -cne 'Idle' -or
        (Get-FitRelease @($m,$mx,$ok) $false) -cne 'Starting' -or
        (Get-FitRelease ($first+$ok) $false) -cne 'First' -or
        (Get-FitRelease ($training+$ok) $true) -cne 'Trained' -or
        (Get-FitRelease $stopped $true) -cne 'Cancelled' -or
        (Get-FitRelease ($training+@($m,$mx,$ok)) $true) -cne 'Starting' -or
        (Get-FitRelease ($second+$ok) $true) -cne 'Lamps' -or
        (Get-FitRelease ($second+$ok) $false) -cne 'Invalid' -or
        (Get-FitRelease ($first+$first+$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease ($first+@($t,$cancel)+$first+$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease ($first+@($t,$tx.Replace('9','5'),$ok)) $true) -cne 'Invalid' -or
        (Get-FitRelease ($first+@($t,$tx.Replace('forced=False','forced=True'),$ok)) $true) -cne 'Invalid' -or
        (Get-FitRelease @($m,$c,$mx,$cx,$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease @($m,$c,$cx,$mx.Replace('7','6'),$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease @($m,$c,$cx.Replace('ack=True','ack=False'),$mx,$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease ($second+'FAIL fit shutdown') $true) -cne 'Invalid' -or
        (Test-FitLine 'CAMERA pid=9999999999') -or (Test-FitLine "$cx trailing") -or (Test-FitLine $sample)) {
        throw 'Release test failed'
    }
    if (!(Test-FitResult $sample ($second+$ok) $false $true) -or
        !(Test-FitResult 'RESULT PICK=None OLD=Unknown SINGLE=Unknown' ($validation+$ok) $false $true) -or
        (Test-FitResult 'RESULT PICK=None OLD=Unknown SINGLE=Unknown' ($second+$ok) $false $true) -or
        (Test-FitResult $sample ($validation+$ok) $false $true) -or
        (Test-FitResult $sample ($second+$ok) $true $true) -or
        (Test-FitResult $sample ($training+$ok) $false $true) -or
        (Test-FitResult $sample ($second+$ok) $false $false) -or
        (Test-FitResult $sample $stopped $false $true) -or
        (Test-FitResult 'RESULT SHORT=R' ($training+$ok) $false $true) -or
        (Test-FitResult 'RESULT SHORT=RL' ($first+$ok) $false $true) -or
        (Test-FitResult 'RESULT SCREEN=Ready LIGHTS=Off' $stopped $false $false) -or
        (Test-FitResult 'RESULT PICK=Manual' ($second+$ok) $false $true) -or
        (Test-FitResult 'RESULT PICK=Neighbours OLD=Better SINGLE=0.3' ($second+$ok) $false $true) -or
        (Test-FitResult ($sample+" extra") ($second+$ok) $false $true) -or
        (Test-FitResult ($sample.Replace('Original','0.25')) ($second+$ok) $false $true)) {throw 'Result test failed'}
    $three=$first+$first+$second
    if ((Get-FitRelease ($three+$ok) $true 3) -cne 'Lamps' -or
        (Get-FitRelease ($three+$ok) $true 2) -cne 'Invalid' -or
        (Get-FitRelease ($three+$first+$ok) $true 3) -cne 'Invalid' -or
        (Get-FitRelease ($first+$first+$ok) $false 2) -cne 'First' -or
        (Get-FitRelease ($first+$training+$ok) $true 2) -cne 'Trained' -or
        (Get-FitRelease ($first+$second+$ok) $false 2) -cne 'Invalid' -or
        !(Test-FitResult $sample ($three+$ok) $false $true 3)) { throw 'Multi-round release gate' }
    $six=($first*5)+$second+$ok
    if ((Get-FitRelease $six $true 6) -cne 'Lamps' -or
        (Get-FitRelease $six $true 5) -cne 'Invalid' -or
        (Get-FitRelease ($training+$pair+$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease ($first+$pair+$first+$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease ($validation+$pair+$ok) $true) -cne 'Invalid' -or
        (Get-FitRelease ($first+$pair+$ok) $true) -cne 'Partial' -or
        !(Test-FitResult 'RESULT PICK=Neighbours OLD=Better SINGLE=Better' $six $false $true 6)) {throw 'Comparison lifetimes'}
    $cpu=@(& $dotnet $program --proof-cpu 2>&1)
    if ($LASTEXITCODE -ne 0 -or $cpu.Count -ne 1 -or $cpu[0] -cne $receipt) {throw 'CPU proof'}
    Write-Output $receipt
    Write-Output 'PASS offline verification only, simulated lifetimes and results, no discovery or claim'
    return
}

if (![Environment]::UserInteractive -or
    (Get-Process -Id $PID).SessionId -notin @(Get-Process -Name explorer | ForEach-Object SessionId)) {
    throw 'Interactive desktop required'
}
if ($mode -cne 'Manage') {
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
    throw 'One unambiguous Tail 2S is required'
}
}
Assert-FreshSession
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$once
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add($program)
$info.ArgumentList.Add('--once')
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=if ($mode -ceq 'Manage') {''} else {$tail[0].Matches[0].Groups[1].Value}
$info.Environment['RIGHTPAD_AUTOFIT_ONCE']=$receipt
$info.Environment['RIGHTPAD_AUTOFIT_SCOPE']="$mode/$Session/$Rounds/$([int]$enableLights)/$([int]$AllowSave.IsPresent)/$([int]$AllowValidation.IsPresent)/$([int]$AllowCurrent.IsPresent)"
$info.Environment['CUDA_VISIBLE_DEVICES']='-1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$info.Environment['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
$stream=[IO.File]::Open($log,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::Read)
try {
    $writer=[IO.StreamWriter]::new($stream,[Text.UTF8Encoding]::new($false))
    $writer.AutoFlush=$true
    $accepted=[Collections.Generic.List[string]]::new()
    $valid=$true
    $shared=$null
    $child=[Diagnostics.Process]::Start($info)
    try {
        $errors=$child.StandardError.ReadToEndAsync()
        while ($null -ne ($line=$child.StandardOutput.ReadLine())) {
            # Never send results to the technical file, even on failure.
            if ($line.StartsWith('RESULT ',[StringComparison]::Ordinal)) {
                if ($mode -ceq 'Train' -and $valid -and (Test-FitResult $line $accepted.ToArray() ($null -ne $shared) $enableLights $Rounds)) {
                    $shared=$line
                } else { $valid=$false }
                continue
            }
            if ($null -ne $shared -or !(Test-FitLine $line)) { $valid=$false; continue }
            if ($line -cmatch '\A(?:MODEL_|TRAINER_)?EXIT pid=(\d+) ') {
                if (Get-Process -Id ([int]$Matches[1]) -ErrorAction SilentlyContinue) { $valid=$false }
            }
            $accepted.Add($line)
            try { $writer.WriteLine($line) } catch { $valid=$false }
            Write-Output $line
        }
        $child.WaitForExit()
        if ($child.ExitCode -ne 0 -or $errors.GetAwaiter().GetResult().Length -ne 0) { $valid=$false }
    } finally { $child.Dispose() }
    Assert-GuidedPath $marker
    $state=Get-FitRelease $accepted.ToArray() $enableLights $Rounds
    if (!$valid -or (Get-Item -LiteralPath $marker).Length -ne 0 -or $state -ceq 'Invalid' -or
        ($mode -ceq 'Lamps' -and $state -cnotin 'Idle','Starting','First') -or
        ($mode -ceq 'Manage' -and $state -cne 'Idle') -or
        $receipt -cne ('PASS fit offline '+(Get-FileHash -LiteralPath $ticket).Hash)) {
        throw 'One-use session ended without verified release. Do not retry.'
    }
} finally {
    $stream.Dispose()
    if ($training) { Assert-AutoFitProtection }
}
# Only a deliberate final click can produce this fixed, text-only result.
if ($null -ne $shared) { Write-Output $shared }
