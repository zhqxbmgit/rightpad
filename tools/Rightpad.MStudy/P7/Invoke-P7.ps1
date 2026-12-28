param(
    [Parameter(Mandatory)][string]$Task,
    [Parameter(Mandatory)][ValidateSet('synthetic','development','confirm')][string]$Stage
)
$ErrorActionPreference = 'Stop'
$dev = Join-Path $PSScriptRoot '..\..\Invoke-Development.ps1'
$previous = $env:DirectoryBuildTargetsPath
try {
    $env:DirectoryBuildTargetsPath = Join-Path $PSScriptRoot 'P7.targets'
    & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
} finally {
    $env:DirectoryBuildTargetsPath = $previous
}
& $dev -Action TestWindows -Task $Task -TestArguments @('--m-study-p7',$Stage)
