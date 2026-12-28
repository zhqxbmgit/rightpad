param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-m-study-p15-[a-z0-9-]+$')][string]$Task,
    [Parameter(Mandatory)][ValidateSet('synthetic','development','confirm')][string]$Stage
)
# Supplemental recorders only. Use the frozen sources, save instrumented copies in a fresh
# artifact scope, then require the entire original stage manifest to be byte-identical.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\..\ArtifactPaths.ps1')
$results = Join-Path (Get-RightpadArtifactRoot) 'test-results'
$scope = Join-Path $results $Task
if (Test-Path -LiteralPath $scope) { throw 'Fresh task required' }
$reference = @{ synthetic='s1'; development='d1'; confirm='c1' }[$Stage]
$earlier = Join-Path $results "20261224-m-study-p15-$reference\evidence"
$manifest = Get-Content -LiteralPath (Join-Path $earlier 'p15.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$observed = New-Item -ItemType Directory -Path (Join-Path $scope 'observed')
function Add-TraceObservation([string]$marker, [string]$call) {
    if ($script:content.Split([string[]]@($marker),[StringSplitOptions]::None).Count -ne 2) {
        throw "Expected one insertion site for $marker"
    }
    $script:content = $script:content.Replace($marker, $call + [Environment]::NewLine + '                    ' + $marker)
}
foreach ($name in 'Bench15.cs','Targets15.cs') {
    $source = Join-Path $PSScriptRoot "..\$name"
    $key = "tools/Rightpad.MStudyP15/$name"
    if ((Get-FileHash -LiteralPath $source).Hash -ne $manifest.sources.$key) { throw "Changed $name" }
    $script:content = [IO.File]::ReadAllText($source)
    if ($name -eq 'Bench15.cs') {
        Add-TraceObservation 'var m=TimingScores(' 'Capture("hold",v,hold,h); if(l!=null) Capture("lift",v,lift,l); Capture("brake",v,brake,b); Capture("skew",v,skew,s);'
        Add-TraceObservation 'rows.Add(new {gain,type,' 'Capture("corners",v,path,t);'
        Add-TraceObservation 'var deviation=Sample(' 'Capture("corridors",v,inputs,t);'
        Add-TraceObservation 'var line=Timeline(' 'Capture("tasks",v,path,trace);'
    } else {
        Add-TraceObservation 'double before=Project()' 'Capture("corrections",v,input,trace);'
        Add-TraceObservation 'var overlap=trace.Events' 'Capture("clicks",v,input,trace); Capture("plain",v,move.ToArray(),plain);'
        Add-TraceObservation 'faults.Add(new {' 'Capture("interruptions",v,input,t,missed);'
    }
    [IO.File]::WriteAllText((Join-Path $observed.FullName $name), $script:content)
}
$dev = Join-Path $PSScriptRoot '..\..\Invoke-Development.ps1'
$previous = $env:DirectoryBuildTargetsPath
try {
    $env:DirectoryBuildTargetsPath = Join-Path $PSScriptRoot 'Trace.targets'
    & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
} finally {
    $env:DirectoryBuildTargetsPath = $previous
}
$testArgs = @('--m-study-p15',$Stage)
if ($Stage -eq 'development') { $testArgs += '20261224-m-study-p15-s1' }
& $dev -Action TestWindows -Task $Task -TestArguments $testArgs
$dir = Join-Path $scope 'evidence'
if ((Get-FileHash -LiteralPath (Join-Path $earlier 'p15.json')).Hash -ne
    (Get-FileHash -LiteralPath (Join-Path $dir 'p15.json')).Hash) { throw 'Original P15 results changed' }
$files = @('p15.json','recordings.jsonl.gz','frames.bin.gz','counts.json')
$hashes = foreach ($name in $files) { Get-FileHash -LiteralPath (Join-Path $dir $name) }
$hashes += Get-ChildItem -LiteralPath $PSScriptRoot,$observed.FullName -File | Get-FileHash
$hashes | Select-Object Path,Hash | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dir 'capture.json') -Encoding UTF8
Write-Output "PASS $Task matched original $reference manifest and all measured rows"
