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
$body=Replace-Once $body 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new();' 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new(); if (directReconstruction) TrialEntry.Attach?.Invoke(this);'
$body=Replace-Once $body 'ActiveAlgorithmLocked() =>' 'ActiveAlgorithmLocked() => EarnedTrial && IsC ? (activeProfile, cinematic.EffectiveTauMs, 0, TrialDescription(trial!.Value)) :'
$body=Replace-Once $body 'if (UsesLongDelay && (session is null || run == h.SenderRunId))' 'if (UsesLongDelay && (session is null || (!EarnedTrial && run == h.SenderRunId)))'
$body=Replace-Once $body 'session = h.SessionId; settling = false; fallback = false;' 'session = h.SessionId; settling = false; fallback = false; if(EarnedTrial) releaseMarker=null;'
$body=Replace-Once $body 'targetX += ((double)s.X - rawX) * sx;' 'if (EarnedTrial && (rawX!=s.X || rawY!=s.Y)) ForgetEnd(); targetX += ((double)s.X - rawX) * sx;'
$body=Replace-Once $body 'settling = true; releaseMarker = lastPointTime;' 'settling = true; releaseMarker = lastPointTime; if (EarnedTrial) earnedEnd ??= lastPointTime;'
$body=Replace-Once $body 'if (releaseMarker is long marker && at >= marker && !cinematic.Gliding)' 'if (EarnedTrial && earnedEnd is long finish && at>=finish) { FinishEarned(at); return; } if (!EarnedTrial && releaseMarker is long marker && at >= marker && !cinematic.Gliding)'
$body=Replace-Once $body 'if (!preserveC) cinematic.Reset();' 'ForgetEnd(); if (!preserveC) cinematic.Reset();'
[IO.File]::WriteAllText("$dir\ResampledMotion.cs",$body)
$dyn="$repo\windows\Rightpad.Receiver\Motion\ZhqTrackpadDynamics.cs"
$dynamicBody=Replace-Once ([IO.File]::ReadAllText($dyn)) 'sealed class ZhqTrackpadDynamics' 'sealed partial class ZhqTrackpadDynamics'
$dynamicBody=Replace-Once $dynamicBody 'double omega = 1.0 / p.TauSeconds;' 'double omega = trialTau is int t ? 1000.0 / t : 1.0 / p.TauSeconds;'
[IO.File]::WriteAllText("$dir\ZhqTrackpadDynamics.cs",$dynamicBody)

# Reuse the previous desktop panel, startup gates and shared tests without
# changing any of the old task's pinned inputs. Never compile its presets.
$common="$repo\tools\Rightpad.MTrialA"
$entry=[IO.File]::ReadAllText("$common\TrialEntry.cs")
$entry=Replace-Once $entry 's.ActiveMotionTauMs==20' 's.ActiveMotionTauMs==ResampledMotion.TauFor(group)'
$entry=Replace-Once $entry 'GetInt32()!=10' 'GetInt32()!=11'
[IO.File]::WriteAllText("$dir\TrialEntry.cs",$entry)
$panel=[IO.File]::ReadAllText("$common\DesktopTrial.cs")
$panel=Replace-Once $panel 'TrialGroup.A=>"8ms",TrialGroup.B=>"240k",TrialGroup.D=>"320k"' 'TrialGroup.A=>"Tau16",TrialGroup.B=>"Tau12",TrialGroup.D=>"Tau8"'
$panel=Replace-Once $panel 'TrialGroup.A=>"8 ms",TrialGroup.B=>"24 万",TrialGroup.D=>"32 万"' 'TrialGroup.A=>"轻度",TrialGroup.B=>"中度",TrialGroup.D=>"强力"'
$panel=Replace-Once $panel '"正在用   "+Title(group)+"     15 / 15"' '"正在用   "+Title(group)+"     平滑 "+ResampledMotion.TauFor(group)+" ms     15 / 15"'
[IO.File]::WriteAllText("$dir\DesktopTrial.cs",$panel)

$tests=New-Item -ItemType Directory -Path "$root\test-overlay" -ErrorAction Stop
$suite=[IO.File]::ReadAllText("$common\TrialSuite.cs")
# Replace the previous experiment's fixture comparisons, retaining all
# common checks for release, recovery, reconnection, clicks and timeouts.
$from=$suite.IndexOf('        private sealed record Run(')
$to=$suite.IndexOf('        private static void CheckRelease()')
if($from -lt 0 -or $to -le $from){throw 'Review shared suite'}
$suite=$suite.Remove($from,$to-$from)
$suite=Replace-Once $suite 'internal static class TrialSuite' 'internal static partial class TrialSuite'
$suite=Replace-Once $suite 'CheckMappings(dir);' 'CheckInertiaPresets();'
$suite=Replace-Once $suite 'm.CinematicDynamics.Parameters==ResampledMotion.ParametersFor(b)' 'm.CinematicDynamics.Parameters==ResampledMotion.ReferenceC && m.CinematicDynamics.EffectiveTauMs==ResampledMotion.TauFor(b)'
$suite=Replace-Once $suite 'm.ReconstructionDelayMs==(b==TrialGroup.A?8:12)' 'm.ReconstructionDelayMs==12'
$suite=Replace-Once $suite 'PASS A10 four groups' 'PASS Inertia four groups'
[IO.File]::WriteAllText("$tests\TrialSuite.cs",$suite)

$guard=New-Item -ItemType Directory -Path "$root\Safety" -ErrorAction Stop
$protection="$repo\tools\Rightpad.MTrial\Safety"
. ([scriptblock]::Create([IO.File]::ReadAllText("$PSScriptRoot\Prepare-Guard.ps1")))
@($src,$dyn,"$repo\tools\Invoke-Development.ps1") +
    @(Get-ChildItem $dir,$tests,$PSScriptRoot,$guard,$protection,$common -File | ForEach-Object FullName) | ForEach-Object {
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
