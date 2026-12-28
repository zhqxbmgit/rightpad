param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path "$PSScriptRoot\..\..").Path
$dev="$repo\tools\Invoke-Development.ps1"
$root=& $dev -Action NewTask -Task $Task
$dir=New-Item -ItemType Directory -Path "$root\overlay" -ErrorAction Stop
$src="$repo\windows\Rightpad.Receiver\Motion\ResampledMotion.cs"
$study="$repo\windows\Rightpad.Receiver.Tests\MStudy"
function Replace-Once([string]$body,[string]$before,[string]$after) {
    if($body.IndexOf($before) -lt 0 -or $body.IndexOf($before) -ne $body.LastIndexOf($before)){throw "Overlay anchor changed: $before"}
    $body.Replace($before,$after)
}
$body=[IO.File]::ReadAllText($src)
$body=Replace-Once $body 'sealed class ResampledMotion' 'sealed partial class ResampledMotion'
$body=Replace-Once $body 'long? Deadline) Schedule {' 'long? Deadline) CoreSchedule {'
$body=Replace-Once $body 'private void Enqueue(' 'private void EnqueueCore('
$body=Replace-Once $body 'public void Tick(' 'private void TickCore('
$body=Replace-Once $body 'var delta = canonicalQuantizer is null' 'if (trialB) { playedX=x; playedY=y; return; } var delta = canonicalQuantizer is null'
$body=Replace-Once $body 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new();' 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new(); if (directReconstruction) TrialEntry.Attach?.Invoke(this);'
$body=Replace-Once $body 'public void Reset() { lock (gate) Clear(now(), aborted: true); }' 'public void Reset() { lock (gate) { ClearTrial(); Clear(now(), aborted: true); } }'
$body=Replace-Once $body 'if (disposed) return; Clear(now(), aborted: true); disposed = true;' 'if (disposed) return; ClearTrial(); Clear(now(), aborted: true); disposed = true;'
[IO.File]::WriteAllText("$dir\ResampledMotion.cs",$body)
$math=Replace-Once ([IO.File]::ReadAllText("$study\Kernels.cs")) 'namespace Rightpad.Receiver.Tests.MStudy;' 'namespace Rightpad.Receiver.TrialMath;'
$replay=[IO.File]::ReadAllText("$study\Replay.cs")
$stage=$replay.Substring($replay.IndexOf('internal sealed class FilterStage('))
[IO.File]::WriteAllText("$dir\TrialMath.cs",$math+[Environment]::NewLine+$stage)
@($src,"$study\Kernels.cs","$study\Replay.cs","$repo\docs\M_MODE_P3_FREEZE.json") + @(Get-ChildItem $dir,$PSScriptRoot -File | ForEach-Object FullName) | ForEach-Object {
    Get-FileHash -LiteralPath $_
} | ConvertTo-Json | Set-Content "$root\evidence\trial-sources.json" -Encoding UTF8
$prev=$env:DirectoryBuildTargetsPath
$oldDir=$env:MTrialOverlay
try {
    $env:DirectoryBuildTargetsPath="$PSScriptRoot\Trial.targets"
    $env:MTrialOverlay=$dir.FullName
    & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
} finally {
    $env:DirectoryBuildTargetsPath=$prev
    $env:MTrialOverlay=$oldDir
}
& $dev -Action TestWindows -Task $Task -TestArguments @('--mtrial-check',"$root\evidence")
Copy-Item "$root\evidence\windows-tests.log" "$root\evidence\trial-tests.log"
& $dev -Action TestWindows -Task $Task
[IO.File]::WriteAllText("$root\evidence\passed.txt",(Get-FileHash "$root\candidate\Release\Rightpad.Receiver.dll").Hash)
