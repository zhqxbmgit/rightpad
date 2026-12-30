param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-output-r[1-9][0-9]*$')][string]$Task,
    [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
if ($root -ine 'C:\rightpad-artifacts' -or $args.Count) { throw 'Local fixture only.' }
$directory = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $directory) -or (Test-Path -LiteralPath $build)) { throw 'Use a fresh task.' }
$dotnet = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe'
$flow = Join-Path $root 'builds\windows\20261230-face-portable-r20\DeskSources'
$pins = @{
    'Session.cs' = '2E919E1E1EDC579B480EE0DB80709C6358661B7AB1B7E83C5009657C1EC9FD66'
    'TemporalActions.cs' = 'A3C342D3C56185CEE174DBA2B8B18B20AB397DDEC2BC00EE4F629BC2356EC6DD'
    'Continuity.cs' = '038276BA722A7833DC9E2280D0115FD701E8A121BED33DC29261EA15E49CCCF6'
    'BlinkGuard.cs' = '784FD1E505D8ECB824C158F41D0A32E285CBBF3929A90E32FE5A135E0FD38AF0'
}
foreach ($name in $pins.Keys) {
    if ((Get-FileHash -LiteralPath (Join-Path $flow $name)).Hash -cne $pins[$name]) { throw "Changed r20 $name" }
}
$null = & (Join-Path $PSScriptRoot 'Invoke-Development.ps1') -Action NewTask -Task $Task
$evidence = Join-Path $directory 'evidence'
$project = Join-Path $script:RightpadSourceRoot 'windows\Rightpad.Face.OutputCheck\Rightpad.Face.OutputCheck.csproj'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_ROOT = Split-Path $dotnet -Parent
$env:DOTNET_CLI_HOME = New-RightpadDirectory (Join-Path $build 'cli')
$env:TEMP = New-RightpadDirectory (Join-Path $build 'tmp')
$env:TMP = $env:TEMP
$offline = New-RightpadDirectory (Join-Path $build 'offline')
# Compile the pinned session with one additive, non-blocking observer. Keep
# the timing and comparison observers, including the direct fault path.
$session = [IO.File]::ReadAllText((Join-Path $flow 'Session.cs'))
if ([regex]::Matches($session, 'ObserveTiming\(\);').Count -ne 3) { throw 'Unexpected r20 observation sites.' }
$session = $session.Replace('ObserveTiming();', 'ObserveTiming(); ExportOwners();')
[IO.File]::WriteAllText((Join-Path $build 'OutputSession.cs'), $session)
& $dotnet build $project -c Release -m:1 --disable-build-servers --source $offline "-p:RightpadArtifactScope=$Task" '-p:RightpadFaceSimulation=true' '-p:NuGetAudit=false' '-p:EnableSourceControlManagerQueries=false' 2>&1 |
    Tee-Object -FilePath (Join-Path $evidence 'build.log')
if ($LASTEXITCODE) { throw 'Isolated build failed.' }
$out = Join-Path $build 'Rightpad.Face.OutputCheck\bin\Release\net10.0-windows'
if (Get-ChildItem -LiteralPath $out -Recurse -File | Where-Object Name -Match 'VirtualHid|Receiver.exe|Recovery.exe|onnx|Camera') {
    throw 'Unexpected payload in offline fixture.'
}
if ($BuildOnly) { return }
& (Join-Path $out 'Rightpad.Face.OutputCheck.exe') --check $evidence 2>&1 |
    Tee-Object -FilePath (Join-Path $evidence 'check.log')
if ($LASTEXITCODE) { throw 'Isolated checks failed.' }
$items = @(
    Get-ChildItem -LiteralPath $out -File
    Get-ChildItem -LiteralPath $evidence -File
    Get-Item -LiteralPath "$build\OutputSession.cs"
    Get-Item -LiteralPath $PSCommandPath
    Get-ChildItem -LiteralPath (Split-Path $project -Parent) -File
)
$items | Sort-Object FullName | ForEach-Object {
    [ordered]@{path=$_.FullName; bytes=$_.Length; sha256=(Get-FileHash -LiteralPath $_.FullName).Hash}
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $directory 'manifest.json') -Encoding UTF8
