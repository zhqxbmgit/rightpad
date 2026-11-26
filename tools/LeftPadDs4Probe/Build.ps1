param([string]$NativeBuild = 'local')
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$artifacts = (Get-Content -LiteralPath (Join-Path $repo 'artifact-root.txt') -Raw).Trim()
$native = Join-Path $artifacts 'builds/native'
$objects = Join-Path $native "$NativeBuild/Release/obj"
$source = Join-Path $native 'dependencies/libvirtualhid'
$compilerLine = Get-Content (Join-Path $objects 'CMakeCache.txt') |
    Where-Object { $_ -match '^CMAKE_CXX_COMPILER:[^=]+=' } | Select-Object -First 1
if (!$compilerLine) { throw "No configured native build in $objects" }
$compiler = $compilerLine.Split('=',2)[1]
$outDir = Join-Path $artifacts 'builds/LeftPadDs4Probe'
$null = New-Item -ItemType Directory -Force -Path $outDir
$binary = Join-Path $outDir 'LeftPadDs4Probe.exe'
$oldPath = $env:PATH
try {
    $env:PATH = (Split-Path $compiler) + ';' + $oldPath
    & $compiler '-std=gnu++23' '-O2' '-Wall' '-Wextra' '-static' "-I$source/src/include" (Join-Path $PSScriptRoot 'probe.cpp') (Join-Path $objects '_deps/libvirtualhid-build/src/libvirtualhid.a') '-lws2_32' '-ladvapi32' '-lsetupapi' '-lole32' '-luuid' '-luser32' '-o' $binary
    if ($LASTEXITCODE) { throw "Build failed ($LASTEXITCODE)" }
    & $binary --self-test
    if ($LASTEXITCODE) { throw "Self-test failed ($LASTEXITCODE)" }
    Write-Output $binary
} finally { $env:PATH = $oldPath }
