param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path "$PSScriptRoot\..\..").Path
$dev="$repo\tools\Invoke-Development.ps1"
if($Task -notmatch '^\d{8}-mtrial-r\d+$'){throw 'Use a unique MTrial task'}
$root=& $dev -Action NewTask -Task $Task
$dir=New-Item -ItemType Directory -Path "$root\overlay" -ErrorAction Stop
$src="$repo\windows\Rightpad.Receiver\Motion\ResampledMotion.cs"
function Replace-Once([string]$body,[string]$before,[string]$after) {
    if($body.IndexOf($before) -lt 0 -or $body.IndexOf($before) -ne $body.LastIndexOf($before)){throw "Overlay anchor changed: $before"}
    $body.Replace($before,$after)
}
$body=[IO.File]::ReadAllText($src)
$body=Replace-Once $body 'sealed class ResampledMotion' 'sealed partial class ResampledMotion'
$body=Replace-Once $body 'return profileEnabled && !UsesLongDelay ?' 'return EarnedTrial && trial==TrialGroup.A ? 8 : profileEnabled && !UsesLongDelay ?'
$body=Replace-Once $body 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new();' 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new(); if (directReconstruction) TrialEntry.Attach?.Invoke(this);'
$body=Replace-Once $body 'ActiveAlgorithmLocked() =>' 'ActiveAlgorithmLocked() => EarnedTrial && IsC ? (activeProfile, cinematic.Parameters.TauMs, 0, TrialDescription(trial!.Value)) :'
$body=Replace-Once $body 'if (UsesLongDelay && (session is null || run == h.SenderRunId))' 'if (UsesLongDelay && (session is null || (!EarnedTrial && run == h.SenderRunId)))'
$body=Replace-Once $body 'session = h.SessionId; settling = false; fallback = false;' 'session = h.SessionId; settling = false; fallback = false; if(EarnedTrial) releaseMarker=null;'
$body=Replace-Once $body 'targetX += ((double)s.X - rawX) * sx;' 'if (EarnedTrial && (rawX!=s.X || rawY!=s.Y)) ForgetEnd(); targetX += ((double)s.X - rawX) * sx;'
$body=Replace-Once $body 'settling = true; releaseMarker = lastPointTime;' 'settling = true; releaseMarker = lastPointTime; if (EarnedTrial) earnedEnd ??= lastPointTime;'
$body=Replace-Once $body 'if (releaseMarker is long marker && at >= marker && !cinematic.Gliding)' 'if (EarnedTrial && earnedEnd is long finish && at>=finish) { FinishEarned(at); return; } if (!EarnedTrial && releaseMarker is long marker && at >= marker && !cinematic.Gliding)'
$body=Replace-Once $body 'if (!preserveC) cinematic.Reset();' 'ForgetEnd(); if (!preserveC) cinematic.Reset();'
[IO.File]::WriteAllText("$dir\ResampledMotion.cs",$body)
$dyn="$repo\windows\Rightpad.Receiver\Motion\ZhqTrackpadDynamics.cs"
$dynamicBody=Replace-Once ([IO.File]::ReadAllText($dyn)) 'sealed class ZhqTrackpadDynamics' 'sealed partial class ZhqTrackpadDynamics'
[IO.File]::WriteAllText("$dir\ZhqTrackpadDynamics.cs",$dynamicBody)
$guard=New-Item -ItemType Directory -Path "$root\Safety" -ErrorAction Stop
$protection="$repo\tools\Rightpad.MTrial\Safety"
. ([scriptblock]::Create([IO.File]::ReadAllText("$PSScriptRoot\Prepare-Guard.ps1")))
@($src,$dyn,"$repo\tools\Invoke-Development.ps1") +
    @(Get-ChildItem $dir,$PSScriptRoot,$guard,$protection -File | ForEach-Object FullName) | ForEach-Object {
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
