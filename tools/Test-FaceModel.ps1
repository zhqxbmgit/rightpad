# Called from Test-FaceManager.ps1 after the isolated build checks.
param([switch]$Observation, [switch]$Natural, [switch]$VerifyOnly)
$ErrorActionPreference = 'Stop'
$source = Join-Path $root 'test-results\20261215-155128-434-face-t08-3'
$baseline = Join-Path $source 'evidence\baseline.json'
if ((Get-FileHash -LiteralPath $baseline).Hash -ne 'c0f127778c1c2477074d99e02cb90d7176391c8c198f5b46ac0225ce4e1b3121') {
    throw 'T08-3 baseline changed'
}
$source = Join-Path $source 'candidate'
$target = Join-Path $taskDirectory 'candidate\synthetic'
if ($Natural) { $target = Join-Path $taskDirectory 'candidate\natural' }
if (!$VerifyOnly) {
    if (Test-Path -LiteralPath $target) { throw 'Use a fresh task identity.' }
    $null = New-RightpadDirectory $target
} elseif (!$Natural) { throw 'VerifyOnly requires Natural' }
$items = (Get-Content -LiteralPath $baseline -Raw -Encoding UTF8 | ConvertFrom-Json).PSObject.Properties
$expected = @{}
foreach ($entry in $items) {
    $name = $entry.Name
    if ($name -notmatch '^(runtime/|model/face_landmarker\.task$)' -or
        $name -match 'sounddevice|portaudio|(\.\.)|:|\\|RP4FAKE|MPtest') { throw "Invalid file $name" }
    $expected[$name] = $entry.Value
}
if ($expected.Count -ne 3206) { throw 'Incomplete manifest' }

function Test-SyntheticInventory([string]$directory, [hashtable]$inventory) {
    $count = 0
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($path in [IO.Directory]::EnumerateFiles($directory,'*',[IO.SearchOption]::AllDirectories)) {
            $relative = $path.Substring($directory.Length+1).Replace('\','/')
            $inputFile = [IO.File]::OpenRead($path)
            try { $digest = [BitConverter]::ToString($sha.ComputeHash($inputFile)).Replace('-','') }
            finally { $inputFile.Dispose() }
            if ($digest -ne $inventory[$relative]) { throw "Unexpected content $relative" }
            $count++
        }
        if ($count -ne $inventory.Count) { throw "File count $count differs from inventory" }
        return $count
    } finally { $sha.Dispose() }
}

$before = Test-SyntheticInventory $source $expected
if ($Natural) {
    $entryPoint = Join-Path $repo 'tools\Rightpad.Face.Worker\natural.py'
    if (!$VerifyOnly) {
        foreach ($name in $expected.Keys) {
            $dest = [IO.Path]::Combine($target,$name)
            $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
            [IO.File]::Copy([IO.Path]::Combine($source,$name),$dest,$false)
        }
        [IO.File]::Copy($entryPoint,(Join-Path $target 'runtime\natural.py'),$false)
    }
    $expected['runtime/natural.py'] = (Get-FileHash -LiteralPath $entryPoint).Hash
    $prepared = Test-SyntheticInventory $target $expected
    Write-Output "PASS source $before and natural $prepared SHA-256 inventories"
    return
}
foreach ($name in $expected.Keys) {
    $dest = [IO.Path]::Combine($target,$name)
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
    [IO.File]::Copy([IO.Path]::Combine($source,$name),$dest,$false)
}
$workers = @('synthetic.py')
if ($Observation) { $workers += 'vectors.py','preview.py' }
foreach ($worker in $workers) {
    $entryPoint = Join-Path $repo "tools\Rightpad.Face.Worker\$worker"
    $expected["runtime/$worker"] = (Get-FileHash -LiteralPath $entryPoint).Hash
    [IO.File]::Copy($entryPoint,(Join-Path $target "runtime\$worker"),$false)
}
$prepared = Test-SyntheticInventory $target $expected
$expected | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'synthetic-files.json') -Encoding UTF8
try {
    if ($Observation) {
        Invoke-Recorded 'dotnet' @($tests,(Join-Path $target 'runtime'),$evidence,'--observation') 'observation-tests.log'
    } else {
        Invoke-Recorded 'dotnet' @($tests,(Join-Path $target 'runtime'),$evidence,'--synthetic-model') 'model-tests.log'
    }
} finally {
    $after = Test-SyntheticInventory $target $expected
    foreach ($worker in $workers) { $expected.Remove("runtime/$worker") }
    $original = Test-SyntheticInventory $source $expected
    [ordered]@{before=$before;prepared=$prepared;after=$after;original=$original} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'inventory.json') -Encoding UTF8
}
Write-Output "PASS T08-3 source ($before) and synthetic worker ($after) SHA-256 inventories."
