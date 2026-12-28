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
$dynamicBody=Replace-Once $dynamicBody 'Target = Position = CarryOver;' 'ResetBrakeTail(); Target = Position = CarryOver;'
$dynamicBody=Replace-Once $dynamicBody 'Target = Position = Velocity = LastSent = CarryOver = default;' 'ResetBrakeTail(); Target = Position = Velocity = LastSent = CarryOver = default;'
$dynamicBody=Replace-Once $dynamicBody 'if (target != Target) unchangedTargetSteps = 0;' 'if (target != Target) { ResetBrakeTail(); unchangedTargetSteps = 0; }'
$dynamicBody=Replace-Once $dynamicBody 'var p = Parameters;' 'if (StopProtection && !Gliding && BrakeToRest()) return false; var p = Parameters;'
$dynamicBody=Replace-Once $dynamicBody 'vx += ax * dt; vy += ay * dt;' 'vx += ax * dt; vy += ay * dt; if (StopProtection) ApplyBrake(ref vx,ref vy,dx,dy);'
$dynamicBody=Replace-Once $dynamicBody 'Position = (px, py); Velocity = (vx, vy);' @'
if (StopProtection && !Gliding)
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
# The tested light brake and protection-only paths share every statement.
# Protection is selected independently of extra deceleration. C still bypasses both.
$prior="$repo\tools\Rightpad.MTrialBrake"
$brake=[IO.File]::ReadAllText("$prior\Brake.cs")
$brake=Replace-Once $brake 'C, A, B, D' 'C, P, A'
$brake=Replace-Once $brake 'trial is TrialGroup.A or TrialGroup.B or TrialGroup.D' 'trial is TrialGroup.P or TrialGroup.A'
$brake=Replace-Once $brake 'TrialGroup.C => 1,' 'TrialGroup.C or TrialGroup.P => 1,'
$brake=Replace-Once $brake '        TrialGroup.B => 1.75,' ''
$brake=Replace-Once $brake '        TrialGroup.D => 2.4,' ''
$brake=Replace-Once $brake 'internal void SelectBrake(TrialGroup group) => Brake=ResampledMotion.BrakeFor(group);' @'
internal bool StopProtection { get; private set; }
    internal void SelectBrake(TrialGroup group)
    {
        Brake=ResampledMotion.BrakeFor(group);
        StopProtection=group is TrialGroup.P or TrialGroup.A;
    }
'@
$brake=Replace-Once $brake 'cinematic.Brake==BrakeFor(group) &&' 'cinematic.Brake==BrakeFor(group) && cinematic.StopProtection==EarnedTrial &&'
$brake=Replace-Once $brake 'if(along>0 && along<old2)' 'if(Brake>1 && along>0 && along<old2)'
$brake=Replace-Once $brake 'shared by all three arms' 'shared by both protected arms'
[IO.File]::WriteAllText("$dir\Brake.cs",$brake)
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
$entry=Replace-Once $entry 'GetInt32()!=10' 'GetInt32()!=14'
[IO.File]::WriteAllText("$dir\TrialEntry.cs",$entry)
$panel=[IO.File]::ReadAllText("$common\DesktopTrial.cs")
$panel=Replace-Once $panel 'TrialGroup.A=>"8ms",TrialGroup.B=>"240k",TrialGroup.D=>"320k"' 'TrialGroup.P=>"Protection",TrialGroup.A=>"Brake125"'
$panel=Replace-Once $panel 'TrialGroup.A=>"8 ms",TrialGroup.B=>"24 万",TrialGroup.D=>"32 万"' 'TrialGroup.P=>"仅保护",TrialGroup.A=>"轻刹"'
$panel=Replace-Once $panel '"正在用   "+Title(group)+"     15 / 15"' '"正在用   "+Title(group)+"     平滑 20 ms     15 / 15"'
$panel=Replace-Once $panel '(s.Width-6*pad)/5' '(s.Width-5*pad)/4'
$panel=$panel.Replace('i<5;i++','i<4;i++').Replace('i==4','i==3')
if($panel.Contains('TrialGroup.D') -or $panel.Contains('TrialGroup.B') -or !$panel.Contains('if(i==3){Finish("user");return;}')){throw 'Check button indices'}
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
$suite=Replace-Once $suite 'CheckMappings(dir);' 'CheckBrakePresets(dir);'
$suite=Replace-Once $suite 'm.CinematicDynamics.Parameters==ResampledMotion.ParametersFor(b)' 'm.CinematicDynamics.Parameters==ResampledMotion.ReferenceC && m.CinematicDynamics.Brake==ResampledMotion.BrakeFor(b) && m.ActiveAlgorithm.TauMs==20'
$suite=Replace-Once $suite 'm.ReconstructionDelayMs==(b==TrialGroup.A?8:12)' 'm.ReconstructionDelayMs==12'
$suite=Replace-Once $suite 'PASS A10 four groups' 'PASS Protection three groups'
$suite=Replace-Once $suite 'TrialGroup.B,TrialGroup.C,TrialGroup.A,TrialGroup.D,TrialGroup.B,TrialGroup.A' 'TrialGroup.P,TrialGroup.C,TrialGroup.A,TrialGroup.P,TrialGroup.A,TrialGroup.C'
$suite=Replace-Once $suite 'TrialGroup.A,TrialGroup.B,TrialGroup.D' 'TrialGroup.P,TrialGroup.A'
$suite=Replace-Once $suite 'Stop(ok,TrialGroup.A)=="group"' 'Stop(ok,TrialGroup.P)=="group"'
$suite=$suite.Replace('TrialGroup.B','TrialGroup.P').Replace('TrialGroup.D','TrialGroup.A')
$suite=Replace-Once $suite 'm.TrySelectTrial(TrialGroup.A),"switched before UP"' 'm.TrySelectTrial(b==TrialGroup.C ? TrialGroup.P : TrialGroup.C),"switched before UP"'
$suite=$suite.Replace(')==4 && native.Events',')==3 && native.Events').Replace(')==4,"click release"',')==3,"click release"')
$suite=Replace-Once $suite 'A/B/D 165 counts, C native motion, 4 left pairs' 'P/A 165 counts, C native motion, 3 left pairs'
$suite=Replace-Once $suite 'for(int i=0;i<5;i++)' 'for(int i=0;i<4;i++)'
$suite=Replace-Once $suite '(i%4),i==4?' '(i%3),i==3?'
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
