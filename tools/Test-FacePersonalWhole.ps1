# P3p, P3q and P3r have separate task names, proofs and consumption markers.
param([switch]$Read,[switch]$Candidates,[switch]$Sides)
$ErrorActionPreference = 'Stop'
if ($Candidates -and $Sides) { throw 'Select one comparison only.' }
$stage = if ($Sides) { 'P3r' } elseif ($Candidates) { 'P3q' } else { 'P3p' }
$operation = if ($Sides) { 'sides' } elseif ($Candidates) { 'candidates' } else { 'whole' }
$verb = if ($Read) { 'Read' } else { 'Test' }
$used = if ($Sides) { Join-Path $root 'test-results\20261226-face-personal-p3r-used' }
    elseif ($Candidates) { Join-Path $root 'test-results\20261226-face-personal-p3q-used' }
    else { Join-Path $evidence 'whole-used' }
$bundle = Join-Path $taskDirectory 'candidate\curves'
$program = Join-Path $bundle 'Rightpad.Face.PersonalWindow.dll'
$prior = Join-Path $evidence 'curves-ready.json'
$manifest = Join-Path $evidence "$operation-ready.json"
$log = Join-Path $evidence "$operation-check.log"
$profile = Join-Path $evidence 'sample-pattern\profile'
$hostPath = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
if ($hostPath -ne (Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe') -or
    $root -ne 'C:\rightpad-artifacts' -or $Task -cnotmatch "^20261226-face-personal-$($stage.ToLowerInvariant())-r[1-9][0-9]*$" -or
    $Action -ne "$($verb)FacePersonal$operation" -or ($Read -and (Test-Path -LiteralPath $used))) {
    throw 'Expected unused local task and existing SDK'
}
$technical = foreach ($sourceTask in 'p3k-r1','p3l-r2','p3o-r1') {
    $source = Join-Path $root "test-results\20261226-face-personal-$sourceTask\evidence"
    Join-Path $source 'sample-once\used'
    Join-Path $source 'sample-view.log'
}
function Assert-WholePackage($files) {
    $all = @(Get-ChildItem -LiteralPath $bundle -Force -Recurse)
    if ($files.Count -lt 20 -or $program -notin $files.Path -or $PSCommandPath -notin $files.Path -or
        $prior -notin $files.Path -or $all.Count -ne 8 -or ($all | Where-Object {
            $_.FullName -notin $files.Path -or $_.Name -notmatch '^Rightpad\.Face\.Personal(Window|Replay)\.(pdb|dll|runtimeconfig\.json|deps\.json)$'
        })) { throw 'Unexpected component' }
    foreach ($item in $files) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw 'Changed offline input' }
    }
}
if (!$Read) {
    $files = @(Get-Content -LiteralPath $prior -Raw -Encoding UTF8 | ConvertFrom-Json)
    $files += @(Get-FileHash -LiteralPath (@($hostPath,$prior,$PSCommandPath,(Join-Path $PSScriptRoot 'ArtifactPaths.ps1')) + $technical))
    Assert-WholePackage $files
    try { Invoke-Recorded $hostPath @($program,"--check-$operation",$profile) "$operation-check.log" }
    finally { Assert-WholePackage $files }
    $lines = Get-Content -LiteralPath $log -Encoding UTF8
    if ($lines[-1] -ne "PASS $stage constructed only" -or !($lines -match '^PASS pooled ') -or
        (($Candidates -or $Sides) -and (!($lines -match '^PASS local shape') -or !($lines -match '^PASS P3q temporal') -or
            !($lines -match '^PASS P3q comparative') -or !($lines -match '^PASS P3q protected'))) -or
        ($Sides -and (!($lines -match '^PASS P3p constructed only$') -or !($lines -match '^PASS P3q constructed only$') -or
            !($lines -match '^PASS P3r integrated') -or !($lines -match '^PASS P3r paired') -or
            !($lines -match '^PASS P3r protected'))) -or
        !($lines -match '^PASS windows ') -or !($lines -match '^PASS protected ') -or
        (Get-ChildItem -LiteralPath $profile -Recurse -File -Force)) { throw 'Incomplete whole-window checks' }
    $files += @(Get-FileHash -LiteralPath $log)
    $files | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding UTF8
    Invoke-Recorded $hostPath @($program,"--$operation-scope") "$operation-scope.log"
    Assert-WholePackage $files
    Write-Output "PASS $stage offline package verified"
    return
}

$files = @(Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json)
Assert-WholePackage $files
if ($log -notin $files.Path -or ($technical | Where-Object { $_ -notin $files.Path }) -or
    (Get-Content -LiteralPath (Join-Path $evidence "$operation-scope.log") -Tail 1) -ne "PASS $stage technical bounds only") {
    throw 'Incomplete proof'
}
# One direct local invocation. No tee, transcript, redirect, viewer or exported result.
try {
    & $hostPath $program "--$operation-once"
    if ($LASTEXITCODE -ne 0) { throw "$stage comparison unavailable" }
} finally { Assert-WholePackage $files }
