# Default preflight only. Single offline comparison after explicit authorization.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [switch]$Compare)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$folder="$root\test-results\$Task"
$ev="$folder\evidence"
$dest="$folder\candidate\once"
$name='Rightpad.Face.Augment'
$kit=@('Rightpad.Face.Portable.dll',"$name.dll",
    "$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
    'model.py','r4_alignment.py','alignment.py','teach.py','selection.py','enhance.py',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$dest,"$folder\proof.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$folder\proof.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$manifest=@(Get-Content -LiteralPath "$folder\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $manifest
foreach($f in 'inputs.json','kits.json','verify.log','passed'){
    if("$ev\$f" -cnotin $manifest.Path){throw 'Missing evidence'}
}
if((Get-Content -LiteralPath "$ev\passed" -Raw).Trim() -cne 'AUGMENT-10.2' -or (Test-Path -LiteralPath "$ev\claimed")){throw 'Invalid or used session'}
$inputs=@(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
$kits=@(Get-Content -LiteralPath "$ev\kits.json" -Raw -Encoding utf8|ConvertFrom-Json)
if($PSCommandPath -inotIn $inputs.Path){throw 'Launcher not covered'}
function Confirm-AugmentKit {
    if((Compare-Object $kit @(Get-ChildItem -LiteralPath $dest -Force | ForEach-Object Name) -CaseSensitive) -or
       (Compare-Object @($kit|ForEach-Object{"$dest\$_"}) @($kits.Path | Where-Object { $_.StartsWith("$dest\") }))){throw 'Changed kit'}
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $kits
}
Confirm-AugmentKit
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
if($dotnet -notin $inputs.Path -or $kits.Count -ne 28){throw 'Incomplete package'}
function Assert-AugmentResult([string]$Json) {
    if($Json.Length -gt 100000 -or $Json -cnotmatch '^\{[A-Za-z0-9"_. ,:{}+\[\]-]+\}$'){throw 'Invalid report'}
    $r=$Json|ConvertFrom-Json -AsHashtable -Depth 10
    if($r.runs.Count -ne 4 -or $r.names.Count -ne 64 -or $r.ratings.Count -ne 4 -or
       ($r.runs.recipe -join ',') -cne 'current,light,mixed,wide' -or $r.columns.Split(' ').Count -ne 34 -or
       $r.leader -cnotin 'none','light','mixed','wide' -or $r.confirmed -isnot [bool]){throw 'Incomplete results'}
    foreach($item in $r.runs){
        if($item.verified -ne $r.runs[0].verified -or $item.verified -lt 1728 -or $item.verified -gt 6144 -or
           $item.Parity -gt 0.0003 -or $item.per.Count -ne 64 -or $item.rounds.Count -ne 3 -or
           $item.raw.Count -ne 24){throw 'Incomplete ledger'}
        foreach($row in $item.per){if($row.Count -ne 34){throw 'Comparison columns'}}
    }
}
function Read-AugmentReturn([string[]]$Lines) {
    $done=@($Lines|Where-Object {$_ -cmatch '^COMPLETE [a-z]+$'})
    $started=@($Lines|Where-Object {$_ -cmatch '^TRAINER pid=[0-9]+$'})
    $exits=@($Lines|Where-Object {$_ -cmatch '^TRAINER_EXIT pid=[0-9]+ ack=True forced=False code=0$'})
    $summary=@($Lines|Where-Object { $_.StartsWith('SUMMARY ') })
    if(($done -join ',') -cne 'COMPLETE current,COMPLETE light,COMPLETE mixed,COMPLETE wide' -or
       $started.Count -ne 3 -or $exits.Count -ne 3 -or $summary.Count -ne 1){throw 'Training did not finish'}
    foreach($i in 0..2){
        if(($started[$i] -split '=')[1] -ne ($exits[$i] -split '[= ]')[2]){throw 'Trainer identity'}
    }
    $json=$summary[0].Substring(8)
    Assert-AugmentResult $json
    return $json
}
$null=Read-AugmentReturn @(Get-Content -LiteralPath "$ev\verify.log" -Encoding utf8)
if(!$Compare){Write-Output 'PASS preflight only, no personal access';return}
Assert-EaseIdle
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
$info.WorkingDirectory=$dest
$info.RedirectStandardOutput=$info.RedirectStandardError=$true
$info.Environment['CUDA_VISIBLE_DEVICES']='-1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='1'
$info.Environment['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
$info.Environment['DOTNET_EnableDiagnostics']='0'
$info.Environment['TEMP']=$info.Environment['TMP']="$folder\scratch"
$info.Environment['RIGHTPAD_AUGMENT']=$Task
$info.ArgumentList.Add("$dest\$name.dll")
$info.ArgumentList.Add('--compare')
[IO.File]::Open("$ev\claimed",[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None).Dispose()
$p=[Diagnostics.Process]::Start($info)
try {
    $out=$p.StandardOutput.ReadToEndAsync()
    $err=$p.StandardError.ReadToEndAsync()
    $timeout=!$p.WaitForExit(900000)
    if($timeout){$p.Kill($true);$p.WaitForExit()}
    [ordered]@{Step='offline';Pid=$p.Id;Code=$p.ExitCode;Exited=$p.HasExited;TimedOut=$timeout;
        EndUtc=$p.ExitTime.ToUniversalTime()}|ConvertTo-Json -Compress|Set-Content -LiteralPath "$ev\release.log" -Encoding utf8
    if($timeout -or $p.ExitCode -ne 0 -or $err.Result.Length -ne 0){
        if($err.Result -match '^STOP [A-Za-z0-9.]+[\r\n]*$'){Write-Output $err.Result.Trim()}
        throw "Offline comparison stopped, code $($p.ExitCode)"
    }
    Confirm-AugmentKit
    $lines=@($out.Result.Trim() -split '\r?\n')
    $json=Read-AugmentReturn $lines
    $lines | Where-Object {$_ -cmatch '^TRAINER_EXIT pid=[0-9]+ ack=True forced=False code=0$'} |
        Set-Content -LiteralPath "$ev\workers.log" -Encoding utf8
    if(Get-ChildItem -LiteralPath "$folder\scratch\teach" -Recurse -Force -File){throw 'Unexpected training file'}
    Write-Output $json
} finally {$p.Dispose()}
