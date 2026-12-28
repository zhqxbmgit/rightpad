param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-m-study-p15-[a-z0-9-]+$')][string]$Task,
    [Parameter(Mandatory)][ValidateSet('synthetic','development','confirm')][string]$Stage,
    [ValidatePattern('^[0-9]{8}-m-study-p15-[a-z0-9-]+$')][string]$Synthetic
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\ArtifactPaths.ps1')
$results = Join-Path (Get-RightpadArtifactRoot) 'test-results'
if (Test-Path -LiteralPath (Join-Path $results $Task)) { throw 'Use a fresh P15 task' }
if (($Stage -eq 'development') -ne [bool]$Synthetic) { throw 'Development requires -Synthetic' }
$dev = Join-Path $PSScriptRoot '..\Invoke-Development.ps1'
$previous = $env:DirectoryBuildTargetsPath
try {
    $env:DirectoryBuildTargetsPath = Join-Path $PSScriptRoot 'P15.targets'
    & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
} finally {
    $env:DirectoryBuildTargetsPath = $previous
}
$testArgs=@('--m-study-p15',$Stage)
if ($Synthetic) { $testArgs+=$Synthetic }
& $dev -Action TestWindows -Task $Task -TestArguments $testArgs
python -B -X utf8 (Join-Path $PSScriptRoot 'analyze.py') $results $Task
if ($LASTEXITCODE -ne 0) { throw 'P15 analysis failed' }
