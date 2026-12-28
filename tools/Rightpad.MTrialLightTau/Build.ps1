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
$body=Replace-Once $body 'ActiveAlgorithmLocked() =>' 'ActiveAlgorithmLocked() => EarnedTrial && IsC ? (activeProfile, cinematic.ActiveTau, 0, TrialDescription(trial!.Value)) :'
$body=Replace-Once $body 'if (UsesLongDelay && (session is null || run == h.SenderRunId))' 'if (UsesLongDelay && (session is null || (!EarnedTrial && run == h.SenderRunId)))'
$body=Replace-Once $body 'session = h.SessionId; settling = false; fallback = false;' 'session = h.SessionId; settling = false; fallback = false; if(EarnedTrial) releaseMarker=null;'
$body=Replace-Once $body 'targetX += ((double)s.X - rawX) * sx;' 'if (EarnedTrial && (rawX!=s.X || rawY!=s.Y)) ForgetEnd(); targetX += ((double)s.X - rawX) * sx;'
$body=Replace-Once $body 'settling = true; releaseMarker = lastPointTime;' 'settling = true; releaseMarker = lastPointTime; if (EarnedTrial) earnedEnd ??= lastPointTime;'
$body=Replace-Once $body 'if (releaseMarker is long marker && at >= marker && !cinematic.Gliding)' 'if (EarnedTrial && earnedEnd is long finish && at>=finish) { FinishEarned(at); return; } if (!EarnedTrial && releaseMarker is long marker && at >= marker && !cinematic.Gliding)'
$body=Replace-Once $body 'if (!preserveC) cinematic.Reset();' 'ForgetEnd(); if (!preserveC) cinematic.Reset();'
[IO.File]::WriteAllText("$dir\ResampledMotion.cs",$body)
$dyn="$repo\windows\Rightpad.Receiver\Motion\ZhqTrackpadDynamics.cs"
$dynamicBody=Replace-Once ([IO.File]::ReadAllText($dyn)) 'sealed class ZhqTrackpadDynamics' 'sealed partial class ZhqTrackpadDynamics'
$dynamicBody=Replace-Once $dynamicBody 'Target = Position = CarryOver;' 'ResetBrakeTail(); Target = Position = CarryOver;'
$dynamicBody=Replace-Once $dynamicBody 'Target = Position = Velocity = LastSent = CarryOver = default;' 'ResetBrakeTail(); Target = Position = Velocity = LastSent = CarryOver = default;'
$dynamicBody=Replace-Once $dynamicBody 'if (target != Target) unchangedTargetSteps = 0;' 'if (target != Target) { ResetBrakeTail(); unchangedTargetSteps = 0; }'
$dynamicBody=Replace-Once $dynamicBody 'double omega = 1.0 / p.TauSeconds;' 'double omega = trialTau is int ms && ms!=20 ? 1000.0/ms : 1.0/p.TauSeconds;'
$dynamicBody=Replace-Once $dynamicBody 'var p = Parameters;' 'if (Brake>1 && !Gliding && BrakeToRest()) return false; var p = Parameters;'
$dynamicBody=Replace-Once $dynamicBody 'vx += ax * dt; vy += ay * dt;' 'vx += ax * dt; vy += ay * dt; if (Brake>1) ApplyBrake(ref vx,ref vy,dx,dy);'
$dynamicBody=Replace-Once $dynamicBody 'Position = (px, py); Velocity = (vx, vy);' @'
if (Brake>1 && !Gliding)
        {
            StopAt(Position.X,Target.X,ref px,ref vx);
            StopAt(Position.Y,Target.Y,ref py,ref vy);
        }
        Position = (px, py); Velocity = (vx, vy);
'@
[IO.File]::WriteAllText("$dir\ZhqTrackpadDynamics.cs",$dynamicBody)

# Reuse the previous desktop panel, startup gates and shared tests without
# changing any of the old task's pinned inputs. Never compile its presets.
$common="$repo\tools\Rightpad.MTrialA"
# All four arms share the r13 light brake without editing its source.
$prior="$repo\tools\Rightpad.MTrialBrake"
$brake=[IO.File]::ReadAllText("$prior\Brake.cs")
$offset=$brake.IndexOf('    private int stillSteps, taper;')
if($offset -lt 0 -or $offset -ne $brake.LastIndexOf('    private int stillSteps, taper;')){throw 'Review shared brake'}
$light="namespace Rightpad.Receiver; internal sealed partial class ZhqTrackpadDynamics {"+[Environment]::NewLine+$brake.Substring($offset)
[IO.File]::WriteAllText("$dir\BrakeTail.cs",$light)
# Share only the verified UP/recontact code. Do not compile the old
# acceleration, reconstruction delay or smoothing variations.
$motion=[IO.File]::ReadAllText("$common\TrialMotion.cs")
$begin=$motion.IndexOf('    // UP freezes the earned endpoint.')
if($begin -lt 0 -or $begin -ne $motion.LastIndexOf('    // UP freezes the earned endpoint.')){throw 'Review shared release'}
$releaseBody="namespace Rightpad.Receiver; internal sealed partial class ResampledMotion {"+[Environment]::NewLine+$motion.Substring($begin)
$releaseBody=Replace-Once $releaseBody 'cinematic.FinishEarned(targetX,targetY,ref remaining)' 'cinematic.FinishRelease(targetX,targetY,ref remaining)'
$releaseBody=Replace-Once $releaseBody '16,15,...,1.' 'N,...,1 for the shared release and held-stop paths.'
[IO.File]::WriteAllText("$dir\EarnedRelease.cs",$releaseBody)

$entry=[IO.File]::ReadAllText("$common\TrialEntry.cs")
$entry=Replace-Once $entry 'GetInt32()!=10' 'GetInt32()!=15'
$entry=Replace-Once $entry 'bool reference=group==TrialGroup.C;' ''
$start=$entry.IndexOf('s.ActiveMotionTauMs==20')
$end=$entry.IndexOf('    // Neither double-clicking')
if($start -lt 0 -or $end -le $start){throw 'Review runtime gate'}
$entry=$entry.Substring(0,$start)+@'
s.ActiveMotionTauMs==ResampledMotion.TauFor(group) &&
            s.MotionModeName==ResampledMotion.TrialDescription(group)+" · 4 ms / 250 Hz nominal";
    }
'@ + [Environment]::NewLine + $entry.Substring($end)
[IO.File]::WriteAllText("$dir\TrialEntry.cs",$entry)
$panel=[IO.File]::ReadAllText("$common\DesktopTrial.cs")
$panel=Replace-Once $panel 'TrialGroup.C=>"C-Z1",TrialGroup.A=>"8ms",TrialGroup.B=>"240k",TrialGroup.D=>"320k"' 'TrialGroup.C=>"Light20",TrialGroup.A=>"Light16",TrialGroup.B=>"Light12",TrialGroup.D=>"Light8"'
$panel=Replace-Once $panel 'TrialGroup.C=>"原版",TrialGroup.A=>"8 ms",TrialGroup.B=>"24 万",TrialGroup.D=>"32 万"' 'TrialGroup.C=>"20 ms",TrialGroup.A=>"16 ms",TrialGroup.B=>"12 ms",TrialGroup.D=>"8 ms"'
$panel=Replace-Once $panel '"正在用   "+Title(group)+"     15 / 15"' '"轻刹 1.25     平滑 "+Title(group)+"     15 / 15"'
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
$suite=Replace-Once $suite 'CheckMappings(dir);' 'CheckLightTau(dir);'
$suite=Replace-Once $suite 'm.CinematicDynamics.Parameters==ResampledMotion.ParametersFor(b)' 'm.CinematicDynamics.Parameters==ResampledMotion.ReferenceC && m.CinematicDynamics.Brake==1.25 && m.ActiveAlgorithm.TauMs==ResampledMotion.TauFor(b)'
$suite=Replace-Once $suite 'm.ReconstructionDelayMs==(b==TrialGroup.A?8:12)' 'm.ReconstructionDelayMs==12'
$suite=Replace-Once $suite 'PASS A10 four groups' 'PASS LightTau four groups'
# Every trial arm, including the first button, uses earned release.
$suite=Replace-Once $suite 'var reference=b==TrialGroup.C ? Replay.Play(path,15,cinematic:true,missedUs:missed) : null;' ''
$start=$suite.IndexOf('            if(reference!=null)')
$end=$suite.IndexOf('                double x=0,y=0;')
if($start -lt 0 -or $end -le $start){throw 'Review shared comparisons'}
$suite=$suite.Substring(0,$start)+'            {'+[Environment]::NewLine+$suite.Substring($end)
$suite=Replace-Once $suite 'if(b!=TrialGroup.C)Expect(!m.CinematicDynamics.Gliding' 'Expect(!m.CinematicDynamics.Gliding'
$suite=Replace-Once $suite 'new[]{TrialGroup.A,TrialGroup.B,TrialGroup.D}' 'Enum.GetValues<TrialGroup>()'
$suite=Replace-Once $suite '(b==TrialGroup.C?m.TotalDx>start:m.TotalDx-start==165)' '(m.TotalDx-start==165)'
$suite=Replace-Once $suite 'A/B/D 165 counts, C native motion' 'all four 165 counts'
$suite=Replace-Once $suite 'Confirm actual movement before releasing the C glide.' 'Confirm actual movement before release.'
[IO.File]::WriteAllText("$tests\TrialSuite.cs",$suite)

$guard=New-Item -ItemType Directory -Path "$root\Safety" -ErrorAction Stop
$protection="$repo\tools\Rightpad.MTrial\Safety"
. ([scriptblock]::Create([IO.File]::ReadAllText("$PSScriptRoot\Prepare-Guard.ps1")))
@($src,$dyn,"$repo\tools\Invoke-Development.ps1") +
    @(Get-ChildItem $dir,$tests,$PSScriptRoot,$guard,$protection,$common,$prior -File | ForEach-Object FullName) | ForEach-Object {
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
