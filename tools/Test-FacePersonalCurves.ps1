# Only WPF and the numeric replay. Never bring in a camera worker or model.
param([switch]$Read,[switch]$Segments)
$ErrorActionPreference = 'Stop'
$bundle = Join-Path $taskDirectory 'candidate\curves'
$program = Join-Path $bundle 'Rightpad.Face.PersonalWindow.dll'
$manifest = Join-Path $evidence 'curves-ready.json'
$log = Join-Path $evidence 'curves-check.log'
$fixtures = Join-Path $evidence 'sample-pattern'
$windowManifest = Join-Path $evidence 'window-files.json'
$launcher = Join-Path $taskDirectory 'candidate\My-Eye-Curves.cmd'
function Assert-CurveFiles($items) {
    foreach ($item in $items) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw 'Changed curve component' }
    }
    $files = @(Get-ChildItem -LiteralPath $bundle -Recurse -Force)
    if ($program -notin $items.Path -or $files.Count -ne 8 -or ($files | Where-Object {
        $_.FullName -notin $items.Path -or $_.Name -notmatch '^Rightpad\.Face\.Personal(Window|Replay)\.(pdb|dll|runtimeconfig\.json|deps\.json)$'
    })) { throw 'Unexpected offline package' }
}
if (!$Read) {
    if ((Test-Path -LiteralPath $bundle) -or (Test-Path -LiteralPath $fixtures) -or
        (Get-Content -LiteralPath (Join-Path $evidence 'window-check.log') -Tail 1) -ne 'PASS P3b synthetic window') {
        throw 'Requires clean numeric and WPF checks'
    }
    $items = @(Get-Content -LiteralPath $windowManifest -Raw -Encoding UTF8 | ConvertFrom-Json)
    $items += @(Get-FileHash -LiteralPath @($PSCommandPath,$windowManifest))
    $bin = Join-Path $root "builds\windows\$Task\Rightpad.Face.PersonalWindow\bin\$Configuration\net10.0-windows"
    $null = New-RightpadDirectory $bundle
    foreach ($file in (Get-ChildItem -LiteralPath $bin -File -Force)) {
        if ($file.FullName -notin $items.Path) { throw 'Unexpected component' }
        $target = Join-Path $bundle $file.Name
        [IO.File]::Copy($file.FullName,$target,$false)
        $proof = Get-FileHash -LiteralPath $target
        if ($proof.Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) { throw 'Copy mismatch' }
        $items += @($proof)
    }
    Assert-CurveFiles $items
    $null = New-RightpadDirectory $fixtures
    try { Invoke-Recorded 'dotnet' @($program,'--check-curves',$fixtures) 'curves-check.log' }
    finally { Assert-CurveFiles $items }
    $lines = Get-Content -LiteralPath $log -Encoding UTF8
    if ($lines[-1] -ne 'PASS P3m synthetic curves only' -or @($lines -match '^PASS curves ').Count -ne 3 -or
        !($lines -match '^PASS P3n independent changes') -or
        @(Get-ChildItem -LiteralPath $fixtures -File -Filter '*.png').Count -ne 5 -or
        (Get-ChildItem -LiteralPath (Join-Path $fixtures 'profile') -Force -Recurse -File)) { throw 'Incomplete curve checks' }
    $items += @(Get-FileHash -LiteralPath $log)
    $items | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding UTF8
    Write-Output "PASS P3m and P3n offline curve package $bundle"
    return
}

# Select only the two named successful observation intervals. Neither raw
# measurements nor identifiers are placed in a shortcut or in evidence.
if ($TestArguments.Count -ne 2 -or $ReuseDeployedNative -or $root -like '\\*') { throw 'Two local observations required' }
$items = @(Get-Content -LiteralPath $manifest -Encoding UTF8 -Raw | ConvertFrom-Json)
Assert-CurveFiles $items
if ($log -notin $items.Path -or $PSCommandPath -notin $items.Path -or
    (Get-Content -LiteralPath $log -Tail 1) -ne 'PASS P3m synthetic curves only') { throw 'Curve proof missing' }
$times = foreach ($name in $TestArguments) {
    Assert-RightpadPathSegment $name
    $src = Join-Path $root "test-results\$name\evidence"
    $view = Get-Item -LiteralPath (Join-Path $src 'sample-view.log')
    $mark = Get-Item -LiteralPath (Join-Path $src 'sample-once\used')
    if ($mark.Length -ne 0 -or (Get-Content -LiteralPath $view.FullName -Tail 1) -notmatch '^PASS P3[klo] released retained=True state=Result$') {
        throw 'Expected a retained segmented trial'
    }
    $mark.CreationTimeUtc.Ticks
    $view.LastWriteTimeUtc.Ticks
}
if ($times.Count -ne 4 -or $times[1] -ge $times[2]) { throw 'Use separate periods, earliest first' }
$hostPath = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
if ($hostPath -notmatch '^[a-zA-Z]:[a-zA-Z0-9\\_. -]+\\dotnet.exe$') { throw 'Local SDK expected' }
# No Invoke-Recorded, redirection or tee on the personal path.
try {
    $action = if ($Segments) { '--segment-summary' } else { '--curve-summary' }
    & $hostPath $program $action @times
    if ($LASTEXITCODE -ne 0) { throw 'Could not read both selected sessions' }
} finally { Assert-CurveFiles $items }
$lines = @('@echo off',('"' + $hostPath + '" "%~dp0curves\Rightpad.Face.PersonalWindow.dll" --eye-curves ' + ($times -join ' ')))
if (!(Test-Path -LiteralPath $launcher)) { $lines | Set-Content -LiteralPath $launcher -Encoding Ascii }
if (Compare-Object $lines @(Get-Content -LiteralPath $launcher)) { throw 'Existing viewer has different scope' }
