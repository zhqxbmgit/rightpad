# P3d. Only after P3c in a fresh task. The verified T08-3 copy contains
# the model and Python runtime. Never build or copy a video executable.
$ErrorActionPreference = 'Stop'
$bridge = 'Rightpad.Face.PersonalTail'
$bin = Join-Path $root "builds\windows\$Task\$bridge\bin\$Configuration\net10.0-windows"
$program = Join-Path $bin "$bridge.dll"
$work = Join-Path $evidence 'worker-work'
$log = 'personal-worker.log'
$prepare = Join-Path $PSScriptRoot 'Test-FaceModel.ps1'
$source = Join-Path $repo 'tools\Rightpad.Face.Worker\natural.py'
$manifest = Join-Path $evidence 'tail-files.json'
$files = @(Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json)
if ($Action -notin 'TestFaceImagingWatch','TestFacePersonalRightWatch','TestFacePersonalWorker','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck' -or $program -notin $files.Path -or
    (Get-Content -LiteralPath (Join-Path $evidence 'personal-tail.log') -Tail 1) -ne 'PASS P3c constructed Tail bridge only' -or
    (Test-Path -LiteralPath $work) -or (Test-Path -LiteralPath (Join-Path $evidence $log))) {
    throw 'New task and passing P3c required'
}
$files += @(Get-FileHash -LiteralPath @($prepare,$PSCommandPath,$source))
$files | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'worker-files.json') -Encoding UTF8
function Assert-PersonalWorkerFiles {
    $built = @(Get-ChildItem -LiteralPath $bin -Force -Recurse -File)
    if ($built | Where-Object { $_.FullName -notin $files.Path -or
        $_.Name -notmatch '^Rightpad\.Face\.(PersonalTail|PersonalWindow|PersonalReplay|Natural)\.(dll|pdb|deps\.json|runtimeconfig\.json)$' }) {
        throw 'Unexpected worker host file'
    }
    foreach ($item in $files) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
Assert-PersonalWorkerFiles
& $prepare -Natural | Tee-Object -FilePath (Join-Path $evidence 'model-inventory-before.log')
Assert-PersonalWorkerFiles
$null = New-RightpadDirectory $work
try {
    Invoke-Recorded 'dotnet' @($program,'--worker-fixture',$work) $log
} finally {
    & $prepare -Natural -VerifyOnly | Tee-Object -FilePath (Join-Path $evidence 'model-inventory-after.log')
    Assert-PersonalWorkerFiles
}
$lines = Get-Content -LiteralPath (Join-Path $evidence $log) -Encoding UTF8
$starts = @($lines -match '^MODEL pid=\d+ official=1\.4\.0 VIDEO=1 CPU=1 ')
$exits = @($lines -match '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$')
$cases = @($lines -match '^PASS worker ')
# The local Matplotlib dependency can build its font index on import.
foreach ($file in (Get-ChildItem -LiteralPath $work -Force -Recurse -File)) {
    if ($file.FullName -ne (Join-Path $work 'mpl\fontlist-v3.11.0.json') -or
        (Get-Content -LiteralPath $file.FullName -Encoding UTF8 -Raw | ConvertFrom-Json).__class__ -ne 'FontManager') {
        throw 'Unexpected worker output'
    }
    Write-Output "Verified runtime font cache $($file.Name)"
}
if ($starts.Count -ne 3 -or $exits.Count -ne 3 -or $cases.Count -ne 3 -or
    @($lines -match '^EMPTY RFE1 source=generated held=2 request=1 digest=ok joints=empty optics=empty centers=empty ').Count -ne 2 -or
    $lines[-1] -ne 'PASS P3d local model generated frames only' -or
    ($lines -match '^(FAIL|CAMERA)')) {
    throw 'Incomplete generated worker evidence'
}
$expected = 'PreviewStop preview=1 empty=0 lost=False','NoFace preview=1 empty=1 lost=True','PendingStop preview=1 empty=1 lost=False'
foreach ($i in 0,1,2) {
    if ($starts[$i].Split(' ')[1] -ne $exits[$i].Split(' ')[1] -or
        $cases[$i] -ne "PASS worker $($expected[$i]) samples=0 cues=0 released=True") { throw 'Wrong model process or outcome' }
}
Write-Output "PASS P3d generated inputs, 3 clean model exits. $($files.Count) files checked. $evidence"
