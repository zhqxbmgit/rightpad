# Runs only after the synthetic integration action in the same fresh task.
$ErrorActionPreference = 'Stop'
$app = 'Rightpad.Face.Natural'
$output = Join-Path $root "builds\windows\$Task\$app\bin\$Configuration\net10.0-windows"
$program = Join-Path $output "$app.dll"
$runtime = Join-Path $taskDirectory 'candidate\natural\runtime'
$work = Join-Path $evidence 'pattern-work'
$log = 'unprompted-model.log'
$prepare = Join-Path $PSScriptRoot 'Test-FaceModel.ps1'
$manifest = Join-Path $evidence 'unprompted-integration-files.json'
if ((Get-Content -LiteralPath (Join-Path $evidence 'integration-offline.log') -Tail 1) -ne 'PASS integration offline' -or
    (Test-Path -LiteralPath $work) -or (Test-Path -LiteralPath (Join-Path $evidence $log))) {
    throw 'Expected a new, synthetic-verified task'
}
$files = @(Get-Content -LiteralPath $manifest -Encoding UTF8 -Raw | ConvertFrom-Json)
if ($program -notin $files.Path) { throw 'Missing observer build' }
$files += @(Get-FileHash -LiteralPath @($prepare,$PSCommandPath,(Join-Path $repo 'tools\Rightpad.Face.Worker\natural.py')))
$files | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'unprompted-model-files.json') -Encoding UTF8
function Assert-PatternFiles {
    $built = @(Get-ChildItem -LiteralPath $output -Force -Recurse -File)
    if ($built.Count -ne 4 -or ($built | Where-Object { $_.FullName -notin $files.Path })) {
        throw 'Unexpected observer files'
    }
    foreach ($item in $files) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
Assert-PatternFiles
& $prepare -Natural | Tee-Object -FilePath (Join-Path $evidence 'model-inventory-before.log')
Assert-PatternFiles
$null = New-RightpadDirectory $work
try {
    Invoke-Recorded 'dotnet' @($program,'--unprompted-model',$runtime,$work) $log
} finally {
    & $prepare -Natural -VerifyOnly | Tee-Object -FilePath (Join-Path $evidence 'model-inventory-after.log')
    Assert-PatternFiles
}
$lines = Get-Content -LiteralPath (Join-Path $evidence $log) -Encoding UTF8
$starts = @($lines -match '^MODEL pid=\d+ official=1\.4\.0 VIDEO=1 CPU=1 ')
$exits = @($lines -match '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$')
if ($starts.Count -ne 2 -or $exits.Count -ne 2 -or $lines[-1] -ne 'PASS unprompted model offline' -or
    @($lines -match '^PATTERN reason=Stopped ').Count -ne 1 -or @($lines -match '^PATTERN reason=Lost ').Count -ne 1) {
    throw 'Incomplete pattern evidence'
}
foreach ($index in 0,1) {
    if ($starts[$index].Split(' ')[1] -ne $exits[$index].Split(' ')[1]) { throw 'Mismatched model process' }
}
Write-Output "PASS verified pattern-only model and $($files.Count) files. $evidence"
