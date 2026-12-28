# P3c. Compile existing managed adapters. No runtime copy, device probe,
# model startup, viewing ticket, deployment or real-data command.
$ErrorActionPreference = 'Stop'
$source = Join-Path $repo 'windows'
$build = Join-Path $root "builds\windows\$Task"
$feed = Join-Path $evidence 'empty-feed'
$dest = Join-Path $evidence 'tail'
$natural = 'Rightpad.Face.Natural'
$bridge = 'Rightpad.Face.PersonalTail'
if ((Test-Path -LiteralPath $dest) -or (Test-Path -LiteralPath (Join-Path $build $natural)) -or
    (Test-Path -LiteralPath (Join-Path $build $bridge))) { throw 'Fresh task required' }
$prior = @(Get-Content -LiteralPath (Join-Path $evidence 'window-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json)
$inputs = @($PSCommandPath)
foreach ($name in @($natural,$bridge)) {
    $dir = Join-Path $source $name
    [xml]$proj = Get-Content -LiteralPath (Join-Path $dir "$name.csproj") -Raw -Encoding UTF8
    if ($proj.SelectSingleNode('//Import|//PackageReference|//Target|//Content|//Reference')) { throw 'Unexpected Tail dependency' }
    $inputs += @(Get-ChildItem -LiteralPath $dir -File | ForEach-Object FullName)
    foreach ($link in $proj.SelectNodes('//Compile')) { $inputs += (Resolve-Path -LiteralPath (Join-Path $dir $link.Include)).Path }
}
$hashes = $prior + @(Get-FileHash -LiteralPath $inputs)
function Assert-PersonalTailFiles {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
foreach ($name in @($natural,$bridge)) {
    Assert-PersonalTailFiles
    Invoke-Recorded 'dotnet' @('build',(Join-Path $source "$name\$name.csproj"),'-c',$Configuration,'-m:1',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:BuildProjectReferences=false','-warnaserror') "$name-build.log"
}
$bin = Join-Path $build "$bridge\bin\$Configuration\net10.0-windows"
$files = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
if ($files | Where-Object { $_.Name -notmatch '^Rightpad\.Face\.(Natural|PersonalReplay|PersonalWindow|PersonalTail)\.(dll|pdb|deps\.json|runtimeconfig\.json)$' }) { throw 'Unexpected runtime' }
foreach ($name in @($natural,'Rightpad.Face.PersonalReplay','Rightpad.Face.PersonalWindow')) {
    $framework = if ($name -eq 'Rightpad.Face.PersonalReplay') { 'net10.0' } else { 'net10.0-windows' }
    if ((Get-FileHash -LiteralPath (Join-Path $bin "$name.dll")).Hash -ne
        (Get-FileHash -LiteralPath (Join-Path $build "$name\bin\$Configuration\$framework\$name.dll")).Hash) { throw 'Mismatched dependency' }
}
$hashes += @(Get-FileHash -LiteralPath $files.FullName)
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'tail-files.json') -Encoding UTF8
$dest = New-RightpadDirectory $dest
Assert-PersonalTailFiles
try {
    Invoke-Recorded 'dotnet' @((Join-Path $bin "$bridge.dll"),'--fixture',$dest) 'personal-tail.log'
} finally { Assert-PersonalTailFiles }
$log = Get-Content -LiteralPath (Join-Path $evidence 'personal-tail.log') -Encoding UTF8
if ($log[-1] -ne 'PASS P3c constructed Tail bridge only' -or !($log -match '^PASS native') -or
    !($log -match '^PASS invalid proof') -or @($log -match '^PASS timeline').Count -ne 3 -or
    @(Get-ChildItem -LiteralPath $dest -Force).Count -ne 2 -or
    !(Get-Item -LiteralPath (Join-Path $dest 'native-fixture.png')).Length -or
    !(Get-Item -LiteralPath (Join-Path $dest 'cue-fixture.png')).Length) { throw 'Incomplete Tail test' }
Write-Output "PASS P3c fixture only. $($hashes.Count) files verified. $dest"
if ($Action -eq 'TestFaceImagingWatch' -or
    ($Action -eq 'TestFacePersonalTail' -and $Task -cmatch '^20261226-face-personal-p3v-r[1-9][0-9]*$')) {
    $scenes = New-RightpadDirectory (Join-Path $evidence 'imaging')
    Assert-PersonalTailFiles
    try {
        Invoke-Recorded 'dotnet' @((Join-Path $bin "$bridge.dll"),'--imaging-fixture',$scenes) 'imaging-check.log'
    } finally { Assert-PersonalTailFiles }
    $checks = Get-Content -LiteralPath (Join-Path $evidence 'imaging-check.log') -Encoding UTF8
    if ($checks[-1] -cne 'PASS P3v imaging fixtures' -or ($checks -match '^(MODEL|READY|FAIL) ') -or
        @(Get-ChildItem -LiteralPath $scenes -File).Count -ne 6) { throw 'Incomplete imaging fixtures' }
    foreach ($case in 'complete','missing','focus','stop','stalled','fault','close','preview','result-focus',
        'repeat','no-receipt','release-focus','deadline','worker','heartbeat','preview-limit') {
        if (@($checks -ceq "PASS baseline $case").Count -ne 1) { throw "Missing imaging case $case" }
    }
}
if ($Action -in 'TestFacePersonalRight','TestFacePersonalRightWatch') {
    $right = Join-Path $evidence 'right'
    $null = New-Item -ItemType Directory -Path $right
    Assert-PersonalTailFiles
    try {
        Invoke-Recorded 'dotnet' @((Join-Path $bin "$bridge.dll"),'--right-fixture',$right) 'right-check.log'
    } finally { Assert-PersonalTailFiles }
    $checks = @(Get-Content -LiteralPath (Join-Path $evidence 'right-check.log') -Encoding UTF8)
    if ($checks[-1] -cne 'PASS P3s constructed only' -or !($checks -cmatch '^PASS P3s live\b') -or
        !($checks -cmatch '^PASS P3s left\b') -or !($checks -cmatch '^PASS P3s course\b') -or
        !($checks -cmatch '^PASS P3s isolation\b') -or ($checks -match '^(READY|MODEL|FAIL|LOCAL) ')) {
        throw 'Incomplete P3s fixture checks'
    }
    $expected = @('home.png','right.png','pulse.png','left.png','skipped.png','review.png','result.png')
    $images = @(Get-ChildItem -LiteralPath $right -Force)
    if ($images.Count -ne $expected.Count) { throw 'Unexpected P3s fixture output count' }
    foreach ($image in $images) {
        if ($image.Name -cnotin $expected -or $image.PSIsContainer -or
            ($image.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $image.Length -lt 8 -or
            [BitConverter]::ToString([IO.File]::ReadAllBytes($image.FullName),0,8) -cne '89-50-4E-47-0D-0A-1A-0A') {
            throw 'Unexpected P3s fixture image'
        }
    }
    Write-Output "PASS P3s constructed only. $($hashes.Count) files verified. $right"
}
if ($Action -in 'TestFacePersonalTracking','TestFacePersonalTrackCheck') {
    Assert-PersonalTailFiles
    try {
        Invoke-Recorded 'dotnet' @((Join-Path $bin "$bridge.dll"),'--tracking-fixture') 'tracking-pattern.log'
    } finally { Assert-PersonalTailFiles }
    $checks = Get-Content -LiteralPath (Join-Path $evidence 'tracking-pattern.log') -Encoding UTF8
    if ($checks[-1] -ne 'PASS P3i constructed UHD tracking only' -or
        @($checks -match '^PASS track motion ').Count -ne 2 -or
        !($checks -match '^PASS track stationary ') -or
        @($checks -match '^PASS track refuse ').Count -ne 15 -or
        !($checks -match '^PASS track tickets ') -or !($checks -match '^TRACK_COST constructedPairs=600 ') -or
        ($checks -match '^(READY|MODEL|FAIL|LOCAL) ') -or (Test-Path -LiteralPath (Join-Path $taskDirectory 'candidate\personal-preview'))) {
        throw 'Incomplete offline tracking checks'
    }
    Write-Output "PASS P3i no devices, no models. $evidence"
}
