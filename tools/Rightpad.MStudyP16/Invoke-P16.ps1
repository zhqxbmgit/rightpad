param([Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-m-study-p16-[a-z0-9-]+$')][string]$Task,
      [string]$ReplayTask)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\ArtifactPaths.ps1')
$root = Join-Path (Get-RightpadArtifactRoot) 'test-results'
$dir = Join-Path $root "$Task\evidence"
if (Test-Path -LiteralPath (Join-Path $root $Task)) { throw 'Fresh P16 task required' }
$dev = Join-Path $PSScriptRoot '..\Invoke-Development.ps1'
if ($ReplayTask) {
    if ($ReplayTask -notmatch '^[0-9]{8}-m-study-p16-[a-z0-9-]+$') { throw 'Invalid replay task' }
    & $dev -Action NewTask -Task $Task
} else {
    $ReplayTask = $Task
    $previous = $env:DirectoryBuildTargetsPath
    try {
        $env:DirectoryBuildTargetsPath = Join-Path $PSScriptRoot 'P16.targets'
        & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
    } finally {
        $env:DirectoryBuildTargetsPath = $previous
    }
    & $dev -Action TestWindows -Task $Task -TestArguments @('--m-study-p16')
}
$replay = Join-Path $root "$ReplayTask\evidence"
if ((Get-FileHash -LiteralPath (Join-Path $replay 'p14.json')).Hash -ne
    'FEDB416F50F031A2E1E5D329F73F5A7A3D1A56D3680A06664F2451DC668C3A4F') { throw 'P14 baseline changed' }
$old = $env:OPENBLAS_NUM_THREADS
try {
    $env:OPENBLAS_NUM_THREADS = '1'
    python -B -X utf8 (Join-Path $PSScriptRoot 'audit.py') $root $Task $ReplayTask
    if ($LASTEXITCODE -ne 0) { throw 'P16 independent calculations failed' }
} finally {
    $env:OPENBLAS_NUM_THREADS = $old
}
