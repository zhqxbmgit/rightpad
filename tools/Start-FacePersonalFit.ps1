# Default and -VerifyOnly are offline. A future session needs new permission
# for this capture, memory-only learning and, separately, the optional lamps.
[CmdletBinding(DefaultParameterSetName='Verify')]
param(
    [Parameter(Mandatory)][ValidatePattern('^20261227-face-fit-r[1-9][0-9]*$')][string]$Task,
    [Parameter(ParameterSetName='Verify')][switch]$VerifyOnly,
    [Parameter(ParameterSetName='Train',Mandatory)][switch]$TrainOnce,
    [Parameter(ParameterSetName='Train')][switch]$AllowLights
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.PersonalFit\Guard.ps1"
$root=Get-RightpadArtifactRoot
Assert-RightpadPathSegment $Task
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7 -or
    $Task -cnotmatch '\A20261227-face-fit-r[1-9][0-9]*\z') {throw 'Unexpected host or revision'}
$folder="$root\test-results\$Task"
$evidence="$folder\evidence"
$once="$folder\candidate\once"
$ticket="$evidence\ready.json"
$marker="$root\test-results\20261227-face-fit-used"
$log="$evidence\release.log"
$scratch="$folder\scratch"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$program="$once\Rightpad.Face.PersonalFit.dll"
if ((Test-Path -LiteralPath $marker) -or (Test-Path -LiteralPath $log) -or (Test-Path -LiteralPath "$scratch\session") -or
    (Test-Path -LiteralPath "$scratch\lighting") -or (Test-Path -LiteralPath "$scratch\fit")) {
    throw 'This trial has been used or interrupted. No retry.'
}
Assert-FitProtection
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
$names=@('Rightpad.Face.PersonalFit.dll','Rightpad.Face.PersonalFit.deps.json',
    'Rightpad.Face.PersonalFit.runtimeconfig.json','fit.py','locator.py','TinyVideo.exe',
    'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
if (Compare-Object $names @(Get-ChildItem -LiteralPath $once -Force | ForEach-Object Name) -CaseSensitive) {
    throw 'Unexpected package'
}
foreach ($name in $names) {Assert-FitFile $ready "$once\$name"}
Assert-FitFile $ready "$evidence\inputs.json"
$inputs=@(Get-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8 -Raw | ConvertFrom-Json)
foreach ($path in $PSCommandPath,$dotnet,"$PSScriptRoot\Test-FacePersonalFit.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.PersonalFit\Guard.ps1") {
    Assert-FitFile $inputs $path
}
foreach ($area in "$PSScriptRoot\Rightpad.Face.PersonalFit","$RightpadSourceRoot\windows\Rightpad.Face.PersonalFit") {
    Assert-GuidedPath $area
    foreach ($source in Get-ChildItem -LiteralPath $area -Force -File) {
        Assert-FitFile $inputs $source.FullName
    }
}
$verified=@(& $dotnet $program --proof 2>&1)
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
# Accept only ordered, complete lifetimes. An interrupted trainer can be
# reaped by its job. That path can never emit a result or open a second camera.
function Get-FitRelease([string[]]$Lines, [bool]$Lights) {
    $n=$Lines.Count-1
    if ($n -notin 0,2,4,6,8,10 -or $Lines[-1] -cne 'PASS fit shutdown') {return 'Invalid'}
    foreach ($line in $Lines) { if (!(Test-FitLine $line)) {return 'Invalid'} }
    if ($n -eq 0) {return 'Idle'}
    foreach ($i in 0,6) {
        if ($Lines[$i] -cnotmatch '\AMODEL pid=(\d+) ') {return 'Invalid'}
        $modelId=$Matches[1]
        $mx="MODEL_EXIT pid=$modelId ack=True forced=False code=0"
        if ($n -eq ($i+2)) {
            if ($Lines[$i+1] -cne $mx) {return 'Invalid'}
            return 'Starting'
        }
        if ($Lines[$i+1] -cnotmatch '\ACAMERA pid=(\d+)\z') {return 'Invalid'}
        $cameraId=$Matches[1]
        if ($cameraId -eq $modelId -or $Lines[$i+2] -cne "EXIT pid=$cameraId ack=True forced=False code=0" -or
            $Lines[$i+3] -cne $mx) {return 'Invalid'}
        if ($i -eq 6) {return 'Second'}
        if ($n -eq 4) {return 'First'}
        if ($Lines[4] -cnotmatch '\ATRAINER pid=(\d+)\z') {return 'Invalid'}
        $trainerId=$Matches[1]
        if ($Lines[5] -cne "TRAINER_EXIT pid=$trainerId ack=True forced=False code=0") {
            if ($n -eq 6 -and $Lines[5].StartsWith("TRAINER_EXIT pid=$trainerId ack=False ",[StringComparison]::Ordinal)) {return 'Cancelled'}
            return 'Invalid'
        }
        if ($n -eq 6) {return 'Trained'}
        if (!$Lights) {return 'Invalid'}
    }
    return 'Invalid'
}
function Test-FitResult([string]$Line, [string[]]$Released, [bool]$AlreadySeen, [bool]$Lights) {
    if ($AlreadySeen) {return $false}
    $state=Get-FitRelease $Released $Lights
    if ($state -ceq 'First') {return $Line -cmatch '\ARESULT SHORT=(L|R|N|LR|LN|RN|LRN)\z'}
    if ($state -ceq 'Trained' -and !$Lights) {return $Line -cmatch '\ARESULT SCREEN=(Ready|Mixed|Weak) LIGHTS=Off\z'}
    if ($state -ceq 'Second' -and $Lights) {return $Line -cmatch '\ARESULT SCREEN=(Ready|Mixed|Weak) LIGHTS=Finished\z'}
    return $false
}

if (!$TrainOnce -or $VerifyOnly) {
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
    $training=$first+@($t,$tx)
    $stopped=$first+@($t,$cancel,$ok)
    $second=$training+@($m.Replace('7','11'),$c.Replace('8','12'),$cx.Replace('8','12'),$mx.Replace('7','11'))
    $sample='RESULT SCREEN=Mixed LIGHTS=Finished'
    if ((Get-FitRelease @($ok) $false) -cne 'Idle' -or
        (Get-FitRelease @($m,$mx,$ok) $false) -cne 'Starting' -or
        (Get-FitRelease ($first+$ok) $false) -cne 'First' -or
        (Get-FitRelease ($training+$ok) $false) -cne 'Trained' -or
        (Get-FitRelease $stopped $true) -cne 'Cancelled' -or
        (Get-FitRelease ($training+@($m,$mx,$ok)) $true) -cne 'Starting' -or
        (Get-FitRelease ($second+$ok) $true) -cne 'Second' -or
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
        !(Test-FitResult 'RESULT SHORT=LRN' ($first+$ok) $false $true) -or
        !(Test-FitResult 'RESULT SCREEN=Ready LIGHTS=Off' ($training+$ok) $false $false) -or
        (Test-FitResult $sample ($second+$ok) $true $true) -or
        (Test-FitResult $sample ($training+$ok) $false $true) -or
        (Test-FitResult $sample ($second+$ok) $false $false) -or
        (Test-FitResult $sample $stopped $false $true) -or
        (Test-FitResult 'RESULT SHORT=R' ($training+$ok) $false $true) -or
        (Test-FitResult 'RESULT SHORT=RL' ($first+$ok) $false $true) -or
        (Test-FitResult 'RESULT SCREEN=Ready LIGHTS=Off' $stopped $false $false) -or
        (Test-FitResult ($sample+" extra") ($second+$ok) $false $true) -or
        (Test-FitResult ($sample.Replace('Mixed','0.25')) ($second+$ok) $false $true)) {throw 'Result test failed'}
    Write-Output $receipt
    Write-Output 'PASS offline verification only, simulated lifetimes and results, no discovery or claim'
    return
}

if (![Environment]::UserInteractive -or
    (Get-Process -Id $PID).SessionId -notin @(Get-Process -Name explorer | ForEach-Object SessionId)) {
    throw 'Interactive desktop required'
}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
    throw 'One unambiguous Tail 2S is required'
}
if ((Test-Path -LiteralPath $marker) -or (Test-Path -LiteralPath "$scratch\session") -or
    (Test-Path -LiteralPath "$scratch\lighting") -or (Test-Path -LiteralPath "$scratch\fit")) {throw 'This session cannot restart'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$once
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add($program)
$info.ArgumentList.Add('--once')
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['RIGHTPAD_FIT_ONCE']=$receipt
$info.Environment['RIGHTPAD_FIT_LIGHTS']=if ($AllowLights) {'1'} else {'0'}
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
                if ($valid -and (Test-FitResult $line $accepted.ToArray() ($null -ne $shared) $AllowLights.IsPresent)) {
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
    if (!$valid -or (Get-Item -LiteralPath $marker).Length -ne 0 -or (Get-FitRelease $accepted.ToArray() $AllowLights.IsPresent) -ceq 'Invalid' -or
        $receipt -cne ('PASS fit offline '+(Get-FileHash -LiteralPath $ticket).Hash)) {
        throw 'One-use session ended without verified release. Do not retry.'
    }
} finally {
    $stream.Dispose()
    Assert-FitProtection
}
# Only a deliberate final click can produce this fixed, text-only result.
if ($null -ne $shared) { Write-Output $shared }
