param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path "$PSScriptRoot\..\..").Path
$dev="$repo\tools\Invoke-Development.ps1"
if($Task -notmatch '^\d{8}-mtrial-r\d+$'){throw 'Use a unique MTrial task'}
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
$body=Replace-Once $body 'var delta = canonicalQuantizer is null' 'if (IsZ) { playedX=x; playedY=y; return; } var delta = canonicalQuantizer is null'
$body=Replace-Once $body 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new();' 'if (activeConfiguration.UsesCanonicalQuantizer) canonicalQuantizer = new(); originalKernel=finiteCritical; if (directReconstruction) TrialEntry.Attach?.Invoke(this);'
$body=Replace-Once $body 'public void Reset() { lock (gate) Clear(now(), aborted: true); }' 'public void Reset() { lock (gate) { ClearTrial(); Clear(now(), aborted: true); } }'
$body=Replace-Once $body 'if (disposed) return; Clear(now(), aborted: true); disposed = true;' 'if (disposed) return; ClearTrial(); Clear(now(), aborted: true); disposed = true;'
$body=Replace-Once $body 'private readonly CausalFiniteCritical? finiteCritical;' 'private CausalFiniteCritical? finiteCritical;'
$body=Replace-Once $body 'private readonly bool waitsForPlayout, directReconstruction, keepsCausalHistory;' 'private readonly bool waitsForPlayout, keepsCausalHistory; private bool directReconstruction;'
$body=Replace-Once $body 'directReconstruction ? MotionModes.Mr1Algorithm :' 'trial==TrialGroup.A ? MDescription : IsZ ? ZDescription : directReconstruction ? MotionModes.Mr1Algorithm :'
[IO.File]::WriteAllText("$dir\ResampledMotion.cs",$body)
$runtime="$repo\windows\Rightpad.Receiver\Runtime\ReceiverRuntime.cs"
$snapshot=Replace-Once ([IO.File]::ReadAllText($runtime)) 'MotionModeName = kernel.Active.IsLake()' 'MotionModeName = kernel.Algorithm is ResampledMotion.MDescription or ResampledMotion.ZDescription ? kernel.Algorithm : kernel.Active.IsLake()'
[IO.File]::WriteAllText("$dir\ReceiverRuntime.cs",$snapshot)
$selection="$repo\docs\M_MODE_P8_SELECTION.json"
$choice=Get-Content -LiteralPath $selection -Raw -Encoding UTF8|ConvertFrom-Json
$results=Split-Path -Parent $root
$audit="$results\$($choice.Task)\evidence"
if((Get-FileHash "$audit\audit.json").Hash -ne $choice.AuditSHA256 -or
   (Get-FileHash "$audit\decision.json").Hash -ne $choice.DecisionSHA256 -or
   (Get-FileHash "$repo\$($choice.P7Freeze)").Hash -ne $choice.P7FreezeSHA256){throw 'Changed evidence'}
$sourceMap=(Get-Content "$results\20261224-m-study-p7-s1\evidence\p7.json" -Raw -Encoding UTF8|ConvertFrom-Json).sources
foreach($item in $sourceMap.PSObject.Properties){
    if((Get-FileHash -LiteralPath "$repo\$($item.Name)").Hash -ne $item.Value){throw "Changed study input: $($item.Name)"}
}
$kernel=[IO.File]::ReadAllText("$study\Kernels.cs")
$math=Replace-Once $kernel.Substring(0,$kernel.IndexOf('internal enum Shape')) 'namespace Rightpad.Receiver.Tests.MStudy;' 'namespace Rightpad.Receiver.TrialMath;'
$damping="$repo\tools\Rightpad.MStudy\Damping.cs"
$filter=Replace-Once ([IO.File]::ReadAllText($damping)) 'namespace Rightpad.Receiver.Tests.MStudy;' ''
$filter=Replace-Once $filter 'Replay.Reference' 'ResampledMotion.ReferenceC'
[IO.File]::WriteAllText("$dir\TrialMath.cs",$math+[Environment]::NewLine+$filter)
$guard=New-Item -ItemType Directory -Path "$root\Safety" -ErrorAction Stop
$protection="$repo\tools\Rightpad.MTrial\Safety"
. ([scriptblock]::Create([IO.File]::ReadAllText("$PSScriptRoot\Prepare-Guard.ps1")))
@($src,$runtime,$selection,$damping,"$study\Kernels.cs","$study\Replay.cs","$repo\tools\Rightpad.MStudy\RoundTwoReplay.cs") +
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
