param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference = 'Stop'
$dev = Join-Path $PSScriptRoot '..\Invoke-Development.ps1'
$previous = $env:DirectoryBuildTargetsPath
try {
    $env:DirectoryBuildTargetsPath = Join-Path $PSScriptRoot 'P14.targets'
    & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
} finally {
    $env:DirectoryBuildTargetsPath = $previous
}
& $dev -Action TestWindows -Task $Task -TestArguments @('--m-study-p14')
