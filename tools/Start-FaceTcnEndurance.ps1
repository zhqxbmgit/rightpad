# Ordinary desktop panel. Never starts capture without an explicit button click.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,[switch]$Short,[switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
Assert-RightpadPathSegment $Task
$root=Get-RightpadArtifactRoot
if ($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7) {throw 'Unexpected desktop'}
$folder="$root\test-results\$Task"
$evidence="$folder\evidence"
$check="$folder\candidate\once"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
foreach ($p in $root,"$root\test-results",$folder,$evidence,"$folder\candidate",$check,"$evidence\ready.json") {Assert-GuidedPath $p}
if ((Get-FileHash -LiteralPath "$evidence\ready.json").Hash -cne $Receipt) {throw 'Receipt mismatch'}
foreach($list in 'ready','check','inputs') { Assert-GuidedInputs @(Get-Content -LiteralPath "$evidence\$list.json" -Raw | ConvertFrom-Json) }
$kit=@('Rightpad.Face.Portable.dll','Rightpad.Face.Core.dll','TinyVideo.exe','Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll','locator.py','Rightpad.Face.TcnEndurance.dll',
    'Rightpad.Face.TcnEndurance.deps.json','Rightpad.Face.TcnEndurance.runtimeconfig.json')
if (Compare-Object $kit @(Get-ChildItem -LiteralPath $check -Force | ForEach-Object Name) -CaseSensitive) {throw 'Unexpected kit'}
if (Test-Path -LiteralPath "$evidence\claimed") {throw 'Already claimed'}
Assert-GuidedCore
$log=Get-Content -LiteralPath "$evidence\verify.log" -Encoding utf8
$seconds=if($Short){180}else{1800}
$protocol=@($log|Where-Object {$_ -clike 'PASS protocol *'})
if($protocol.Count -ne 1 -or $protocol[0] -cne "PASS protocol $seconds measured diagnostics"){throw 'Duration mismatch'}
$n='[0-9]{1,8}'
$f=$n+'\.[0-9]{1,3}'
$six=$n+'(?:,'+$n+'){5}'
$side=$six+','+$n
$point=$f+','+$n+'(?:,'+$f+','+$n+'){2}'
$ms='[0-9]{1,10}'
$timing=' timings='+$n+','+$n+','+$n+'(?:/'+$ms+'(?:,'+$ms+'){3}){15} peak=(?:none|'+$ms+'(?:,'+$ms+'){22})'
$schema='^RESULT seconds='+$seconds+' taken='+$six+' valid='+$six+' flow='+$n+','+$n+','+$n+','+$f+','+$f+','+$f+','+$n+','+$f+
    ' cpu='+$f+'(?:,'+$f+'){6} memory='+$f+',-?'+$f+','+$f+','+$n+' points='+$point+'(?:/'+$point+'){7}'+
    ' left='+$side+' right='+$side+' advice=(Complete|Coverage|Review|Actions)'
$schema+=$timing+'\z'
function Test-EnduranceSummary([string]$Line,[bool]$Complete,[bool]$Released){
    return $Complete -and $Released -and $Line.Length -lt 2048 -and $Line -cmatch $schema
}
$costs=$ms+'(?:,'+$ms+'){10}'
$partialSchema='\AINTERRUPTED kind=(Gap|Block|Setup) ms=([0-9]{1,7}) valid='+$n+' gapUs=([0-9]{1,10}) lastLoss=(?:Expired|Target|Invalid|Unknown)(?: source='+$ms+' prev='+$costs+' next='+$costs+')?'
$partialSchema+=' counts='+$ms+'(?:,'+$ms+'){5} usage=(?:none|'+$n+'(?:,'+$f+'){6}(?:,'+$n+'){3}) left='+$side+' right='+$side+$timing
$partialSchema+='\z'
function Test-EnduranceCutoff([string]$Line,[bool]$Incomplete,[bool]$Released){
    if(!$Incomplete -or !$Released -or $Line.Length -ge 2048 -or $Line -cnotmatch $partialSchema){return $false}
    $duration=[long]$Matches[2]
    $gap=[long]$Matches[3]
    if($Matches[1] -ceq 'Setup'){return $duration -lt 3000 -and $gap -ge 2500000}
    return $duration -le $seconds*1000 -and $gap -lt ($duration+1)*1000 -and
        (($Matches[1] -ceq 'Gap' -and $gap -ge 2500000) -or
         ($Matches[1] -ceq 'Block' -and $duration -ge $seconds*1000/6 -and $gap -lt 2500000))
}
if (!$ShowOnce) {
    $prefix=if($Short){'DRAWING RESULT *'}else{'VIRTUAL RESULT *'}
    $line=@($log|Where-Object {$_ -clike $prefix})
    if($line.Count -ne 1){throw 'Missing fixture report'}
    $record=$line[0].Substring(8)
    if(!(Test-EnduranceSummary $record $true $true) -or (Test-EnduranceSummary $record $false $true) -or
        (Test-EnduranceSummary $record $true $false) -or (Test-EnduranceSummary ($record+' text') $true $true) -or
        (Test-EnduranceSummary ($record.Replace("seconds=$seconds ","seconds=60 ")) $true $true) -or
        (Test-EnduranceSummary ($record.Replace('right=','extra=')) $true $true)){throw 'Unexpected result format'}
    $partial=@(Get-Content -LiteralPath "$evidence\cutoff.log" -Encoding utf8|Where-Object {$_ -clike 'INTERRUPTED *'})
    if($partial.Count -ne 1 -or !(Test-EnduranceCutoff $partial[0] $true $true) -or
        (Test-EnduranceCutoff $partial[0] $false $true) -or (Test-EnduranceCutoff $partial[0] $true $false) -or
        (Test-EnduranceCutoff ($partial[0]+' data') $true $true) -or (Test-EnduranceSummary $partial[0] $true $true) -or
        (Test-EnduranceCutoff $record $true $true)){throw 'Unexpected interruption format'}
    $setup=@(Get-Content -LiteralPath "$evidence\setup.log" -Encoding utf8|Where-Object {$_ -clike 'INTERRUPTED *'})
    $other=if($Short){1800}else{180}
    if($setup.Count -ne 1 -or !(Test-EnduranceCutoff $setup[0] $true $true) -or
        (Test-EnduranceCutoff $setup[0] $false $true) -or (Test-EnduranceCutoff $setup[0] $true $false) -or
        (Test-EnduranceSummary ($record.Replace("seconds=$seconds ","seconds=$other ")) $true $true) -or
        (Test-EnduranceSummary ($record.Split(' timings=')[0]) $true $true) -or
        (Test-EnduranceCutoff ($partial[0].Replace('peak=','extra=')) $true $true)){throw 'Timing schema'}
    Write-Output 'PASS package, distinct full and interrupted voluntary return, no device or personal data access'
    return
}
if (![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
    throw 'One unambiguous Tail 2S is required'
}
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_TAIL_INSTANCE=''
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$check
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add("$check\Rightpad.Face.TcnEndurance.dll")
$info.ArgumentList.Add('--panel')
$info.Environment['RIGHTPAD_ENDURANCE_ONCE']="OnsetContinuity$seconds"
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['TEMP']="$folder\scratch"
$info.Environment['TMP']="$folder\scratch"
$info.Environment['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$child=[Diagnostics.Process]::Start($info)
try {
    $err=$child.StandardError.ReadToEndAsync()
    $index=0
    $blocks=0
    $order=@('starting','warming','running','releasing','complete')
    $earlySetup=$false
    $closed=$false
    $model=$capture=$null
    $modelDone=$cameraDone=$complete=$incomplete=$false
    $panel=$false
    $release="$evidence\release.log"
    $result=''
    while ($null -ne ($line=$child.StandardOutput.ReadLine())) {
        if($closed -or ($result -and $line -cne 'CLOSED') -or
            ($incomplete -and $line -cne 'CLOSED' -and !$line.StartsWith('INTERRUPTED '))){throw 'Unexpected trailing output'}
        if ($line -ceq 'READY panel=idle' -and !$panel) {
            $panel=$true
            Write-Output "READY panel pid=$($child.Id)"
        }
        elseif ($panel -and $line -cmatch '^STAGE (starting|warming|running|releasing|complete)$') {
            if($index -in 1,2 -and $line -ceq 'STAGE releasing'){
                $earlySetup=$true
                $index=3
            }
            if ($order[$index] -cne $Matches[1]){throw 'Stage order'}
            $index++
            if ($line -ceq 'STAGE complete') {
                if(!$modelDone -or !$cameraDone -or $complete -or $earlySetup -or $blocks -ne 5){throw 'Invalid completion'}
                $complete=$true
            }
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
            Write-Output $line
        }
        elseif ($panel -and $line -ceq 'STAGE incomplete') {
            if($index -ne 4 -or !$modelDone -or !$cameraDone -or $complete){throw 'Invalid cutoff'}
            $incomplete=$true
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
            Write-Output $line
        }
        elseif ($index -eq 3 -and $line -cmatch '^BLOCK ([1-5])$') {
            $blocks++
            if($blocks -ne [int]$Matches[1]){throw 'Block order'}
            Write-Output $line
        }
        elseif ($panel -and $line -cmatch '^STATE (waiting (expired|target)|resumed)$'){Write-Output $line}
        elseif ($panel -and $line -cmatch '^STOP [A-Za-z]{1,16}$') {
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
            Write-Output $line
        }
        elseif ($panel -and !$model -and $line -cmatch '^MODEL pid=(\d+) cpu=1 locator=1$') {$model=$Matches[1];Write-Output 'LOCATOR ready'}
        elseif ($panel -and !$capture -and $line -cmatch '^READY source=TailUhd60 pid=(\d+) width=3840 height=2160 rate=\d+/\d+ codec=[A-Z0-9]+ formats=\d+ flags=\d+$') {$capture=$Matches[1];Write-Output 'CAMERA ready'}
        elseif ($panel -and $line -cmatch '^(MODEL_)?EXIT pid=(\d+) ack=(True|False) forced=(True|False) code=(-?\d+)$') {
            $clean=$Matches[3] -ceq 'True' -and $Matches[4] -ceq 'False' -and $Matches[5] -ceq '0'
            if ($Matches[1]) {$modelDone=$clean -and !$modelDone -and $Matches[2] -ceq $model;Write-Output "LOCATOR released=$modelDone"}
            else {$cameraDone=$clean -and !$cameraDone -and $Matches[2] -ceq $capture;Write-Output "CAMERA released=$cameraDone"}
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
        }
        elseif ($line -ceq 'STOP cancelled pending camera request') {Write-Output 'CAMERA cancelled'}
        elseif ($line -ceq 'CLOSED') {$closed=$true}
        elseif (!$result -and (Test-EnduranceSummary $line $complete ($modelDone -and $cameraDone))) {$result=$line}
        elseif (!$result -and (Test-EnduranceCutoff $line $incomplete ($modelDone -and $cameraDone))) {
            if($earlySetup -and !$line.StartsWith('INTERRUPTED kind=Setup ')){throw 'Unexpected setup data'}
            $result=$line
        }
        else {throw 'Unexpected output'}
    }
    $child.WaitForExit()
    Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
    if (!$panel -or !$closed -or $child.ExitCode -ne 0 -or $err.Result.Length -or !(Test-Path -LiteralPath "$evidence\claimed")) {throw 'Incomplete exit'}
    if ($result) {Write-Output $result}
    Write-Output 'CLOSED'
} finally { $child.Dispose() }
