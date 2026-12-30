# Default preflight only. Single offline comparison after explicit authorization.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [switch]$Analyze)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$folder="$root\test-results\$Task"
$ev="$folder\evidence"
$dest="$folder\candidate\Analysis"
$name='Rightpad.Face.Adapt'
$kit=@('Rightpad.Face.Portable.dll',"$name.dll",
    "$name.deps.json","$name.runtimeconfig.json",'Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$dest,"$folder\proof.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$folder\proof.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$manifest=@(Get-Content -LiteralPath "$folder\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $manifest
foreach($f in 'inputs.json','kits.json','verify.log','passed'){
    if("$ev\$f" -cnotin $manifest.Path){throw 'Missing evidence'}
}
if((Get-Content -LiteralPath "$ev\passed" -Raw).Trim() -cne 'ADAPT-10.1' -or (Test-Path -LiteralPath "$ev\claimed")){throw 'Invalid or used session'}
$inputs=@(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
$kits=@(Get-Content -LiteralPath "$ev\kits.json" -Raw -Encoding utf8|ConvertFrom-Json)
if($PSCommandPath -inotIn $inputs.Path){throw 'Launcher not covered'}
function Confirm-AdaptKit {
    if((Compare-Object $kit @(Get-ChildItem -LiteralPath $dest -Force | ForEach-Object Name) -CaseSensitive) -or
       (Compare-Object @($kit|ForEach-Object{"$dest\$_"}) @($kits.Path | Where-Object { $_.StartsWith("$dest\") }))){throw 'Changed kit'}
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $kits
}
Confirm-AdaptKit
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
if($dotnet -notin $inputs.Path -or $kits.Count -ne 16){throw 'Incomplete package'}
function Assert-AdaptResult([string]$Json) {
    if($Json.Length -gt 64000 -or $Json -cnotmatch '^\{[A-Za-z0-9"_. ,:{}+\[\]-]+\}$'){throw 'Invalid report'}
    $r=$Json|ConvertFrom-Json -AsHashtable -Depth 10
    if($r.frames -ne $r.verified -or $r.frames -lt 1728 -or $r.frames -gt 6144 -or
       $r.conditions -ne 52 -or $r.scores.Count -ne $r.conditions -or $r.rounds.Count -ne 3 -or
       $r.original.Count -ne 24 -or $r.scores[0].name -cne 'original' -or
       $r.holds.Count -ne 6 -or $r.eyes.Count -ne 2 -or $r.unequal.Count -ne 2){throw 'Incomplete ledger'}
    foreach($row in $r.scores){
        if($row.stats.Count -ne $r.columns.Split(' ').Count){throw 'Comparison columns'}
    }
}
$fixture=@(Get-Content -LiteralPath "$ev\verify.log" -Encoding utf8|Where-Object { $_.StartsWith('GENERATED ') })
if($fixture.Count -ne 1){throw 'No verification record'}
Assert-AdaptResult $fixture[0].Substring(10)
if(!$Analyze){Write-Output 'PASS preflight only, no personal access';return}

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
$info.Environment['RIGHTPAD_ADAPT']=$Task
$info.ArgumentList.Add("$dest\$name.dll")
$info.ArgumentList.Add('--analyze')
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
    Confirm-AdaptKit
    # No results, sample identifiers, model identifiers or file digests in the evidence.
    $json=$out.Result.Trim()
    Assert-AdaptResult $json
    Write-Output $json
} finally {$p.Dispose()}
