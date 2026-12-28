# Download only into a dedicated task. No activation, system pip, driver, CUDA
# toolkit, existing worker, camera or device commands. Use PowerShell 7 x64.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^\d{8}-face-binocular-env-r[1-9]\d*$')][string]$Task)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot '..\ArtifactPaths.ps1')
$root=Get-RightpadArtifactRoot
$folder=Join-Path $root "test-results\$Task"
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7) { throw 'Local PowerShell 7 required' }
$base=(Get-Command python.exe -CommandType Application | Select-Object -First 1).Source
& $base -I -S -B -c 'import sys; print(sys.version); sys.exit(0 if sys.version_info[:2] == (3,14) and sys.maxsize > 2**32 else 1)'
if ($LASTEXITCODE -ne 0) {throw 'CPython 3.14 x64 required'}
if (!(Test-Path -LiteralPath $folder)) {
    $created=& "$PSScriptRoot\..\Invoke-Development.ps1" -Action NewTask -Task $Task
    if ($created -cne $folder) {throw 'Unexpected task location'}
}
$evidence="$folder\evidence"
if (Test-Path -LiteralPath "$evidence\ready.json") {throw 'Environment already prepared'}
foreach ($path in $root,"$root\test-results",$folder,$evidence,"$folder\wheels","$folder\feed","$folder\scratch") {
    if (!(Test-Path -LiteralPath $path)) { $null=New-RightpadDirectory $path }
    $item=Get-Item -LiteralPath $path -Force
    if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw 'Invalid task directory'}
}
function Get-LockedDownload([string]$Url,[string]$Target,[string]$Digest,[string]$Algorithm='SHA256') {
    if (Test-Path -LiteralPath $Target) {
        $item=Get-Item -LiteralPath $Target -Force
        if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {throw 'Invalid download path'}
    }
    function Test-Digest {
        if (!(Test-Path -LiteralPath $Target)) {return $false}
        $hash=(Get-FileHash -Algorithm $Algorithm -LiteralPath $Target).Hash
        if ($Algorithm -eq 'SHA512') { $hash=[Convert]::ToBase64String([Convert]::FromHexString($hash)) }
        return $hash -ceq $Digest
    }
    if (!(Test-Digest)) {
        Write-Output "Fetching $Target"
        & curl.exe -q --proto '=https' --fail --show-error --silent --location --continue-at - --retry 3 --connect-timeout 25 --speed-limit 1024 --speed-time 75 --output $Target $Url
        if ($LASTEXITCODE -ne 0 -or !(Test-Digest)) {throw "Unverified download $Target"}
    }
    Write-Output "Verified $Target"
}
$wheel='torch-2.14.1+cu130-cp314-cp314-win_amd64.whl'
Get-LockedDownload ('https://download-r2.pytorch.org/whl/cu130/'+$wheel.Replace('+','%2B')) "$folder\wheels\$wheel" 'E25757E423BE3C107A36D7495FA5AEB021B9AB506457CD7C7E068505F0283AE0'
$packages=[ordered]@{
    'microsoft.ml.onnxruntime/1.32.0'='fj2P9s5o2s5MvwwdDiCF4frwXUJed1gLh1wb0igCUnonbrvfoHMmAFtaj9atgYbBflcQtE3FQ6zGv/s75FQEsQ=='
    'microsoft.ml.onnxruntime.managed/1.32.0'='GdoOd9TOONvV5biTd3KLf5PLJHyjB3gh15rrDpxhGQjT+qJl8Yd5C1tN2lqrYW3f+ZNlbZbGMauPfZPid+mNKQ=='
    'system.memory/4.5.5'='6MjlNsl7lKw0Q8lAsw2tQ89ul9x6jD2Yk3EEj+dOFoYGOE9eAUO9wNhvd4O/n97oQXlkyzqKXXUnE+kLElFy3A=='
    'system.numerics.tensors/9.0.0'='razlju7UgILQ/Vb7BoW1RR/xIEBDc8Ynq0sRk74KpLBHay3QMZJfgK8ly4IEzlJlbFYlCOxpdPa7DNBUYaYtIw=='
}
foreach ($key in $packages.Keys) {
    $name,$v=$key.Split('/')
    $pkg="$name.$v.nupkg"
    Get-LockedDownload "https://api.nuget.org/v3-flatcontainer/$key/$pkg" "$folder\feed\$pkg" $packages[$key] SHA512
}
$local=@{TEMP="$folder\scratch";TMP="$folder\scratch";PIP_CONFIG_FILE='nul'}
$saved=@{}
try {
    foreach ($key in $local.Keys) {
        $saved[$key]=[Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$local[$key],'Process')
    }
    $venv="$folder\venv"
    if (Test-Path -LiteralPath $venv) {throw 'Use a fresh environment task'}
    & $base -I -S -B -m venv --without-pip $venv
    if ($LASTEXITCODE) {throw 'venv'}
    $python="$venv\Scripts\python.exe"
    & $python -I -B -m ensurepip
    if ($LASTEXITCODE) {throw 'ensurepip'}
    & $python -I -B -m pip --isolated --disable-pip-version-check --no-cache-dir --require-virtualenv install --no-compile --progress-bar off --timeout 60 --only-binary=:all: --index-url 'https://pypi.org/simple' --find-links "$folder\wheels" --require-hashes --requirement "$PSScriptRoot\requirements.lock" --report "$evidence\install.json" 2>&1 |
        Tee-Object -FilePath "$evidence\install.log"
    if ($LASTEXITCODE) {throw 'Python packages'}
    & $python -I -B -m pip --isolated --disable-pip-version-check --no-cache-dir --require-virtualenv check
    if ($LASTEXITCODE) {throw 'Dependency conflict'}
    & $python -I -B -m pip --isolated --disable-pip-version-check --no-cache-dir --require-virtualenv freeze | Set-Content -LiteralPath "$evidence\freeze.txt" -Encoding utf8
    if ($LASTEXITCODE) {throw 'Record versions'}
    $files=@($python,"$venv\pyvenv.cfg","$evidence\freeze.txt","$evidence\install.json") + @(Get-ChildItem -LiteralPath "$folder\feed" -File | ForEach-Object FullName)
    Get-FileHash -LiteralPath $files | ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
    Write-Output "PASS isolated toolchain $folder"
} finally {
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key,$saved[$key],'Process') }
}
