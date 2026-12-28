# Private task directory only. No downloads, capture, audio or input service.
param([switch]$Replay,[switch]$Guide,[switch]$VerifyOnly)
$ErrorActionPreference = 'Stop'
$inputs = Join-Path $root 'test-results\20261216-140346-790-face-t10-3m-r1\evidence'
$base = Join-Path $root 'test-results\20261215-155128-434-face-t08-3'
$manifest = Join-Path $base 'evidence\baseline.json'
if ((Get-FileHash -LiteralPath $manifest).Hash -ne 'c0f127778c1c2477074d99e02cb90d7176391c8c198f5b46ac0225ce4e1b3121') { throw 'Invalid T08 baseline' }
$dest = Join-Path $taskDirectory 'candidate\eyes'
if ($VerifyOnly) {
    if (!$Guide) { throw 'Guide only' }
    $saved = Get-Content -LiteralPath "$evidence\inventory.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    $list = @($saved.PSObject.Properties)
    if ($list.Count -ne 3600 -or @(Get-ChildItem -LiteralPath $dest -Force -Recurse -File).Count -ne $list.Count) { throw 'Guide inventory size' }
    foreach ($entry in $list) {
        if ($entry.Name -match '\.\.|:|\\' -or (Get-FileHash -LiteralPath (Join-Path $dest $entry.Name)).Hash -ne $entry.Value) { throw 'Guide inventory mismatch' }
    }
    Write-Output "Verified $($list.Count) guide files"
    return
}
if ((Test-Path -LiteralPath $dest) -or !(Test-Path -LiteralPath $inputs)) { throw 'Need fresh task and pinned T10-3M inputs' }
$null = New-RightpadDirectory $dest
$files = @{}
$entries = (Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties
foreach ($entry in $entries) {
    $name = $entry.Name
    if ($name -notmatch '^(runtime/|model/face_landmarker\.task$)' -or $name -match 'sounddevice|portaudio|\.\.|:|\\') { throw "Unexpected path $name" }
    $files[$name] = $entry.Value
    $path = Join-Path $dest $name
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
    [IO.File]::Copy((Join-Path "$base\candidate" $name),$path,$false)
}
if ($files.Count -ne 3206) { throw 'Incomplete baseline' }
$entrypoint = Join-Path $PSScriptRoot 'Rightpad.Face.EyeScreen\screen.py'
$files['screen.py'] = (Get-FileHash -LiteralPath $entrypoint).Hash
[IO.File]::Copy($entrypoint,"$dest\screen.py",$false)
$runner = 'screen.py'
if ($Replay -or $Guide) {
    $runner = 'replay.py'
    foreach ($item in 'Rightpad.Face.EyeScreen\replay.py','Rightpad.Face.Worker\natural.py') {
        $path = Join-Path $PSScriptRoot $item
        $name = Split-Path $path -Leaf
        $files[$name] = (Get-FileHash -LiteralPath $path).Hash
        [IO.File]::Copy($path,(Join-Path $dest $name),$false)
    }
}
if ($Guide) {
    $file = Join-Path $PSScriptRoot 'Rightpad.Face.EyeScreen\guide.py'
    $files['guide.py'] = (Get-FileHash -LiteralPath $file).Hash
    [IO.File]::Copy($file,"$dest\guide.py",$false)
    $files['blinkcnn.onnx'] = '6ae7083ad1883c5ab512d559764a9db14a45df441f189a32fd5269bf538a56b4'
    $files['intel.onnx'] = '4daa100034482525a26c9afb9297c16580a531189e66e3d2b2ac7d32becfd593'
    foreach ($name in 'blinkcnn.onnx','intel.onnx') {
        [IO.File]::Copy((Join-Path $inputs $name),(Join-Path $dest $name),$false)
    }
}
$wheels = @{
    'onnxruntime-1.32.0-cp314-cp314-win_amd64.whl' = '2b08ee990d00ab2ee129c5e039f7339963335a4d76f5bd22bfb4f896ae1cec0a'
    'protobuf-7.37.0-cp310-abi3-win_amd64.whl' = 'ede61b5c93df06bbb412067ea5b07cd150e1eddafe368a4434186947a4ae4522'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
foreach ($wheel in $wheels.Keys) {
    $path = Join-Path $inputs $wheel
    if ((Get-FileHash -LiteralPath $path).Hash -ne $wheels[$wheel]) { throw "Wrong wheel $wheel" }
    $archive = [IO.Compression.ZipFile]::OpenRead($path)
    try {
        foreach ($member in $archive.Entries) {
            $name = $member.FullName
            if ($name.EndsWith('/')) { continue }
            if ($name -notmatch '^(onnxruntime/|google/|(?:protobuf|onnxruntime)-[\d.]+\.dist-info/)' -or $name -match '\.\.|:|\\|\.pth$') { throw "Invalid wheel path $name" }
            $relative = 'runtime/packages/' + $name
            $out = Join-Path $dest $relative
            $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($member,$out,$false)
            $files[$relative] = (Get-FileHash -LiteralPath $out).Hash
        }
    } finally { $archive.Dispose() }
}
function Confirm-EyeInventory {
    $count = 0
    foreach ($path in [IO.Directory]::EnumerateFiles($dest,'*',[IO.SearchOption]::AllDirectories)) {
        $name = $path.Substring($dest.Length+1).Replace('\','/')
        if ((Get-FileHash -LiteralPath $path).Hash -ne $files[$name]) { throw "Invalid file $name" }
        $count++
    }
    if ($count -ne $files.Count) { throw 'Incomplete candidate' }
    Write-Output "Verified $count files"
}
Confirm-EyeInventory
$files | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inventory.json" -Encoding UTF8
if ($Guide) {
    if ($files.Count -ne 3600) { throw 'Unexpected guide setup' }
    return
}
function Invoke-EyeProcess([string]$mode, [int]$expectedCode = 0) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    $info = [Diagnostics.ProcessStartInfo]::new()
    $info.FileName = "$dest\runtime\python.exe"
    $info.WorkingDirectory = $evidence
    $info.Arguments = '-I -B -S -u "' + (Join-Path $dest $runner) + '" "' + $inputs + '" ' + $mode
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $process = [Diagnostics.Process]::Start($info)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (!$process.WaitForExit(120000)) {
            $process.Kill()
            $process.WaitForExit()
            throw "Timeout $mode"
        }
        $stdout.Result | Set-Content -LiteralPath "$evidence\$mode.log" -Encoding UTF8
        $stderr.Result | Set-Content -LiteralPath "$evidence\$mode.err" -Encoding UTF8
        "$mode pid=$($process.Id) exited=$($process.HasExited) code=$($process.ExitCode) expected=$expectedCode elapsedMs=$($watch.ElapsedMilliseconds)" |
            Tee-Object -FilePath (Join-Path $evidence 'processes.log') -Append
        if ($process.ExitCode -ne $expectedCode) { throw "Unexpected exit for $mode $($stderr.Result)" }
    } finally { $process.Dispose() }
}
try {
    if ($Replay) {
        Invoke-EyeProcess 'boundaries'
        Invoke-EyeProcess 'compare'
        Invoke-EyeProcess 'interrupt'
        Invoke-EyeProcess 'fault' 24
        Invoke-EyeProcess 'restart'
        return
    }
    Invoke-EyeProcess 'evaluate'
    Invoke-EyeProcess 'reject' 23
    Invoke-EyeProcess 'cancel'
    Invoke-EyeProcess 'reopen'
} finally { Confirm-EyeInventory }
