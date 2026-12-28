param([Parameter(Mandatory)][ValidatePattern('^20261224-m-study-p8-[a-z0-9-]+$')][string]$Task)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
$results = Join-Path $root 'test-results'
$destination = Join-Path $results $Task
if (Test-Path -LiteralPath $destination) { throw "P8 requires a fresh task: $Task" }
$review = Join-Path $PSScriptRoot 'review.py'
python -B -X utf8 $review $results
if ($LASTEXITCODE -ne 0) { throw 'Cannot verify P7' }
$dev = Join-Path $PSScriptRoot '..\Invoke-Development.ps1'
$previous = $env:DirectoryBuildTargetsPath
try {
    $env:DirectoryBuildTargetsPath = Join-Path $PSScriptRoot 'Audit.targets'
    & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
} finally {
    $env:DirectoryBuildTargetsPath = $previous
}
& $dev -Action TestWindows -Task $Task -TestArguments @('--m-study-p8')
python -B -X utf8 $review $results (Join-Path $destination 'evidence')
if ($LASTEXITCODE -ne 0) { throw 'Review mismatch' }
