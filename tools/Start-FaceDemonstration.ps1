# Default and -VerifyOnly are strictly offline. Use the separate -ObserveOnce
# action only after the user has agreed to this specific memory-only trial.
[CmdletBinding(DefaultParameterSetName='Verify')]
param(
    [Parameter(Mandatory)][ValidatePattern('^20261227-face-choices-r[1-9][0-9]*$')][string]$Task,
    [Parameter(ParameterSetName='Verify')][switch]$VerifyOnly,
    [Parameter(ParameterSetName='Observe',Mandatory)][switch]$ObserveOnce
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
Assert-RightpadPathSegment $Task
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7 -or
    $Task -cnotmatch '\A20261227-face-choices-r[1-9][0-9]*\z') {throw 'Unexpected host or revision'}
$folder="$root\test-results\$Task"
$evidence="$folder\evidence"
$once="$folder\candidate\once"
$ticket="$evidence\ready.json"
$marker="$root\test-results\20261227-face-choices-used"
$log="$evidence\release.log"
$scratch="$folder\scratch\session"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$program="$once\Rightpad.Face.Demonstration.dll"
if ((Test-Path -LiteralPath $marker) -or (Test-Path -LiteralPath $log) -or (Test-Path -LiteralPath $scratch)) {
    throw 'This trial has been used or interrupted. No retry.'
}
Assert-GuidedNightBaseline
Assert-GuidedPrevious
foreach ($path in $root,"$root\test-results",$folder,"$folder\candidate",$once,"$folder\scratch",
    $evidence,$ticket,"$evidence\proof.log") { Assert-GuidedPath $path }
$receipt='PASS guided offline '+(Get-FileHash -LiteralPath $ticket).Hash
$proof=@(Get-Content -LiteralPath "$evidence\proof.log" -Encoding utf8)
if ($proof.Count -ne 1 -or $proof[0] -cne $receipt) { throw 'Missing offline receipt' }
$ready=@(Get-Content -LiteralPath $ticket -Encoding utf8 -Raw | ConvertFrom-Json)
function Assert-GuidedFile($List,[string]$File) {
    $found=@($List | Where-Object { $_.Path -ceq $File })
    if ($found.Count -ne 1) {throw 'Expected one matching entry'}
    Assert-GuidedInputs $found
}
$names=@('Rightpad.Face.Demonstration.dll','Rightpad.Face.Demonstration.deps.json',
    'Rightpad.Face.Demonstration.runtimeconfig.json','locator.py','TinyVideo.exe')
if (Compare-Object $names @(Get-ChildItem -LiteralPath $once -Force | ForEach-Object Name) -CaseSensitive) {
    throw 'Unexpected package'
}
foreach ($name in $names) {Assert-GuidedFile $ready "$once\$name"}
Assert-GuidedFile $ready "$evidence\inputs.json"
$inputs=@(Get-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8 -Raw | ConvertFrom-Json)
foreach ($path in $PSCommandPath,$dotnet,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1") {
    Assert-GuidedFile $inputs $path
}
foreach ($area in "$PSScriptRoot\Rightpad.Face.Demonstration","$RightpadSourceRoot\windows\Rightpad.Face.Demonstration") {
    Assert-GuidedPath $area
    foreach ($source in Get-ChildItem -LiteralPath $area -Force -File) {
        Assert-GuidedFile $inputs $source.FullName
    }
}
$verified=@(& $dotnet $program --proof 2>&1)
if ($LASTEXITCODE -ne 0 -or $verified.Count -ne 1 -or $verified[0] -cne $receipt) { throw 'Offline verification failed' }

function Test-GuidedLine([string]$Line) {
    if ($Line -ceq 'PASS guided shutdown' -or $Line -ceq 'FAIL guided shutdown') {return $true}
    if ($Line -cnotmatch '\A(?:MODEL pid=(?<m>[1-9]\d{0,9}) cpu=1 locator=1|CAMERA pid=(?<c>[1-9]\d{0,9})|(?:MODEL_)?EXIT pid=(?<w>[1-9]\d{0,9}) ack=(?:True|False) forced=(?:True|False) code=(?<code>0|-?[1-9]\d{0,9}))\z') {return $false}
    $number=0
    foreach ($key in 'm','c','w','code') {
        if ($Matches.ContainsKey($key) -and ![int]::TryParse($Matches[$key],[ref]$number)) {return $false}
    }
    return $true
}
function Test-GuidedExit([string[]]$Lines) {
    if ($Lines.Count -notin 1,3,5 -or $Lines[-1] -cne 'PASS guided shutdown') { return $false }
    foreach ($line in $Lines) { if (!(Test-GuidedLine $line)) { return $false } }
    if ($Lines.Count -eq 1) {return $true}
    if ($Lines[0] -cnotmatch '\AMODEL pid=(\d+) ') {return $false}
    $modelId=$Matches[1]
    if ($Lines[-2] -cne "MODEL_EXIT pid=$modelId ack=True forced=False code=0") {return $false}
    if ($Lines.Count -eq 3) {return $true}
    if ($Lines[1] -cnotmatch '\ACAMERA pid=(\d+)\z') {return $false}
    $cameraId=$Matches[1]
    return $cameraId -ne $modelId -and $Lines[2] -ceq "EXIT pid=$cameraId ack=True forced=False code=0"
}

function Test-GuidedResult([string]$Line, [string[]]$Released, [bool]$AlreadySeen) {
    if ($AlreadySeen -or $Released.Count -ne 5 -or !(Test-GuidedExit $Released)) {return $false}
    $reason='(?:Interrupted|Still|Isolated|Together|Multiple|Opposite|Timing|Return|Omitted)'
    $status="(?:Paired|(?:Check|Excluded):$reason,$reason)"
    return $Line -cmatch "\ARESULT LEFT=$status RIGHT=$status NATURAL=$status\z"
}

if (!$ObserveOnce -or $VerifyOnly) {
    # Strings only. No marker write, device discovery, process lookup or WPF window.
    $m='MODEL pid=7 cpu=1 locator=1'
    $c='CAMERA pid=8'
    $mx='MODEL_EXIT pid=7 ack=True forced=False code=0'
    $cx='EXIT pid=8 ack=True forced=False code=0'
    $ok='PASS guided shutdown'
    if (!(Test-GuidedExit @($m,$c,$cx,$mx,$ok)) -or !(Test-GuidedExit @($m,$mx,$ok)) -or
        !(Test-GuidedExit @($ok)) -or (Test-GuidedExit @($cx,$mx,$ok)) -or
        (Test-GuidedExit @($m,$c,$mx,$cx,$ok)) -or (Test-GuidedExit @($m,$m,$mx,$mx,$ok)) -or
        (Test-GuidedExit @($m,$c,$cx,$mx.Replace('7','6'),$ok)) -or
        (Test-GuidedExit @($m,$c,$cx.Replace('forced=False','forced=True'),$mx,$ok)) -or
        (Test-GuidedExit @($m,$c,$cx,$mx.Replace('ack=True','ack=False'),$ok)) -or
        (Test-GuidedExit @($m,$c,$cx,$mx,'FAIL guided shutdown')) -or
        (Test-GuidedLine 'CAMERA pid=9999999999') -or (Test-GuidedLine "$cx trailing")) {throw 'Release test failed'}
    $complete=@($m,$c,$cx,$mx,$ok)
    $sample='RESULT LEFT=Check:Opposite,Multiple RIGHT=Check:Together,Still NATURAL=Paired'
    if (!(Test-GuidedResult $sample $complete $false) -or (Test-GuidedLine $sample) -or
        !(Test-GuidedResult 'RESULT LEFT=Paired RIGHT=Paired NATURAL=Paired' $complete $false) -or
        !(Test-GuidedResult 'RESULT LEFT=Excluded:Omitted,Interrupted RIGHT=Paired NATURAL=Paired' $complete $false) -or
        (Test-GuidedResult $sample $complete $true) -or (Test-GuidedResult $sample @($m,$mx,$ok) $false) -or
        (Test-GuidedResult $sample @($m,$c,$cx,$mx,'FAIL guided shutdown') $false) -or
        (Test-GuidedResult ($sample+" extra") $complete $false) -or
        (Test-GuidedResult ($sample.Replace('Still','0.25')) $complete $false)) {throw 'Result test failed'}
    Write-Output $receipt
    Write-Output 'PASS offline verification only, simulated statuses, no discovery, claim or observation'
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
if ((Test-Path -LiteralPath $marker) -or (Test-Path -LiteralPath $scratch)) {throw 'This session cannot restart'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$once
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add($program)
$info.ArgumentList.Add('--once')
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['RIGHTPAD_GUIDED_ONCE']=$receipt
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
                if ($valid -and (Test-GuidedResult $line $accepted.ToArray() ($null -ne $shared))) {
                    $shared=$line
                } else { $valid=$false }
                continue
            }
            if (!(Test-GuidedLine $line)) { $valid=$false; continue }
            if ($line -cmatch '\A(?:MODEL_)?EXIT pid=(\d+) ') {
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
    if (!$valid -or (Get-Item -LiteralPath $marker).Length -ne 0 -or !(Test-GuidedExit $accepted.ToArray()) -or
        $receipt -cne ('PASS guided offline '+(Get-FileHash -LiteralPath $ticket).Hash)) {
        throw 'One-use session ended without verified release. Do not retry.'
    }
} finally {
    $stream.Dispose()
    Assert-GuidedNightBaseline
    Assert-GuidedPrevious
}
# Only a deliberate final click can produce this fixed, text-only result.
if ($null -ne $shared) { Write-Output $shared }
