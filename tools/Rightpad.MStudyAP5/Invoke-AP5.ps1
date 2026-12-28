param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-m-study-a-p5-[a-z0-9-]+$')][string]$Task,
    [string]$SdkRoot
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\ArtifactPaths.ps1')
$dev = Join-Path $PSScriptRoot '..\Invoke-Development.ps1'
$scope = Join-Path (Get-RightpadArtifactRoot) "test-results\$Task"
if (Test-Path -LiteralPath $scope) { throw "Fresh A-P5 task required: $scope" }
$oldPath=$env:Path
$oldRoot=$env:DOTNET_ROOT
$oldTargets=$env:DirectoryBuildTargetsPath
try {
    if ($SdkRoot) {
        $env:DOTNET_ROOT=(Resolve-Path -LiteralPath $SdkRoot).Path
        $env:Path="$env:DOTNET_ROOT;$oldPath"
    }
    $sdk = dotnet --version
    if ($LASTEXITCODE -ne 0 -or $sdk -ne '10.0.404') { throw 'A-P5 requires the pinned SDK, use -SdkRoot' }
    & $dev -Action NewTask -Task $Task | Out-Null
    python -B -X utf8 (Join-Path $PSScriptRoot 'prepare.py') $scope
    if ($LASTEXITCODE -ne 0) { throw 'A-P5 source or archive preflight failed' }
    $env:DirectoryBuildTargetsPath=Join-Path $PSScriptRoot 'AP5.targets'
    & $dev -Action BuildWindows -Task $Task -ReuseDeployedNative
    $env:DirectoryBuildTargetsPath=$oldTargets
    & $dev -Action TestWindows -Task $Task -TestArguments @('--m-study-a-p5')
    python -B -X utf8 (Join-Path $PSScriptRoot 'verify.py') $scope
    if ($LASTEXITCODE -ne 0) { throw 'A-P5 independent audit failed' }
} finally {
    $env:DirectoryBuildTargetsPath=$oldTargets
    $env:DOTNET_ROOT=$oldRoot
    $env:Path=$oldPath
}
