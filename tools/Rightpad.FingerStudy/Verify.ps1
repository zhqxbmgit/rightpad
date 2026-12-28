param(
    [string]$Task = ((Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '-finger-study'),
    [string]$Dotnet = 'dotnet',
    [string]$ArtifactRoot = '',
    [string]$Fixture = ''
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot $ArtifactRoot
Assert-RightpadPathSegment $Task
if (Test-Path -LiteralPath (Join-Path $root "test-results\$Task")) { throw 'Choose a fresh task name.' }
$dir = & (Join-Path $PSScriptRoot '..\Invoke-Development.ps1') -Action NewTask -Task $Task -ArtifactRoot $root
$evidence = Join-Path $dir 'evidence'
$empty = New-RightpadDirectory (Join-Path $dir 'empty-source')
$project = Join-Path $PSScriptRoot 'Tests\Rightpad.FingerStudy.Tests.csproj'
$bin = Join-Path $root "builds\windows\$Task"
$testExe = Join-Path $bin 'Tests\bin\Release\net10.0-windows\Rightpad.FingerStudy.Tests.exe'
$tool = Join-Path $bin 'Rightpad.FingerStudy\bin\Release\net10.0-windows'
Push-Location $script:RightpadSourceRoot
try {
    & $Dotnet build $project -c Release "-p:RightpadArtifactScope=$Task" "-p:RightpadArtifactsRoot=$root" --source $empty |
        Tee-Object -FilePath (Join-Path $evidence 'build.log')
    if ($LASTEXITCODE) { throw 'Build failed.' }
    $testArgs = @($evidence)
    if ($Fixture) { $testArgs += (Resolve-Path -LiteralPath $Fixture).Path }
    & $testExe @testArgs | Tee-Object -FilePath (Join-Path $evidence 'tests.log')
    if ($LASTEXITCODE) { throw 'Offline tests failed.' }
    $candidate = New-RightpadDirectory (Join-Path $dir 'candidate\Release')
    foreach ($ext in @('exe','dll','pdb','runtimeconfig.json','deps.json')) {
        $file = Join-Path $tool "Rightpad.FingerStudy.$ext"
        Copy-Item -LiteralPath $file -Destination $candidate
    }
    $tested = Join-Path (Split-Path $testExe -Parent) 'Rightpad.FingerStudy.dll'
    $delivered = Join-Path $candidate 'Rightpad.FingerStudy.dll'
    if ((Get-FileHash -LiteralPath $tested).Hash -ne (Get-FileHash -LiteralPath $delivered).Hash) { throw 'Candidate DLL differs from tested DLL.' }
    Get-ChildItem -LiteralPath $candidate -File | Get-FileHash | Select-Object Hash, Path |
        ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $evidence 'files.json')
    Write-Output (Join-Path $candidate 'Rightpad.FingerStudy.exe')
} finally { Pop-Location }
