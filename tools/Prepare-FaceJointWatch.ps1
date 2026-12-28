# Invoked only after the full generated regression in Test-FaceJointWatch.ps1.
# No device discovery, no observation command and no claim of the one-use marker.
$ErrorActionPreference = 'Stop'
if ($args.Count -or !$PrepareObservation -or $MyInvocation.ScriptName -cne (Join-Path $PSScriptRoot 'Test-FaceJointWatch.ps1') -or
    $Task -cnotmatch '\A20261227-face-lamplids-r[1-9][0-9]*\z' -or
    $folder -cne "C:\rightpad-artifacts\test-results\$Task" -or $evidence -cne "$folder\evidence" -or
    (Get-ChildItem -LiteralPath "$folder\candidate" -Force)) { throw 'Expected fresh lamp trial preparation' }
Assert-LampTrial
$repo = $RightpadSourceRoot
$taskDirectory = $folder
$checkDir = "$folder\candidate\joint-check"
$package = "$folder\candidate\joint-once"
$engine = "$folder\candidate\natural"
$work = "$evidence\joint-pattern"
$baseFile = "$root\test-results\20261215-155128-434-face-t08-3\evidence\baseline.json"
$commonFiles = @('watch-files.json','watch-inputs.json','watch-check.log','wire-check.log','joint-baseline.json') |
    ForEach-Object { Join-Path $evidence $_ }
$managed = @("$watch.dll","$watch.deps.json","$watch.runtimeconfig.json","$natural.dll")
function Copy-JointWatchComponent([string]$Source,[string]$Destination) {
    $original = @($hashes | Where-Object { $_.Path -ceq $Source })
    if ($original.Count -ne 1 -or (Get-FileHash -LiteralPath $Source).Hash -cne $original[0].Hash) {
        throw "Unchecked component $Source"
    }
    [IO.File]::Copy($Source,$Destination,$false)
    if ((Get-FileHash -LiteralPath $Destination).Hash -cne $original[0].Hash) { throw 'Invalid staged component' }
}
function New-JointWatchTicket([string]$Directory,[string]$Ticket,[switch]$Final) {
    Assert-JointWatchInventory
    $members = @(Get-ChildItem -LiteralPath $Directory -Force)
    $names = $managed
    $logs = $commonFiles
    if ($Final) {
        $names += 'TinyVideo.exe'
        $logs += @("$evidence\joint-check.json","$evidence\joint-pattern.log")
    }
    if ((Test-Path -LiteralPath $Ticket) -or (Compare-Object $names $members.Name -CaseSensitive) -or
        ($members | Where-Object { $_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) })) {
        throw 'Unexpected staged watch files'
    }
    $runtimeFiles = @(Get-ChildItem -LiteralPath $engine -File -Recurse -Force)
    if ($runtimeFiles.Count -ne 3207) { throw 'Incomplete official CPU runtime' }
    $entries = @(Get-FileHash -LiteralPath ($members.FullName + $runtimeFiles.FullName + $logs) -Algorithm SHA256)
    if ($entries.Count -ne (3207+$names.Count+$logs.Count)) { throw 'Incomplete watch ticket' }
    $entries | ConvertTo-Json | Set-Content -LiteralPath $Ticket -Encoding UTF8
    Write-Output "PASS inventory $($entries.Count) $Ticket"
}
if ((Get-Content -LiteralPath "$evidence\watch-check.log" -Tail 1) -cne 'PASS joint watch fixtures') {
    throw 'Generated regression required'
}
Assert-JointWatchInventory
& $modelTool -Natural | Tee-Object -FilePath "$evidence\model-before.log"
[IO.File]::Copy($baseFile,"$evidence\joint-baseline.json",$false)
$null = New-RightpadDirectory $checkDir
$null = New-RightpadDirectory $work
foreach ($name in $managed) { Copy-JointWatchComponent "$bin\$name" "$checkDir\$name" }
New-JointWatchTicket $checkDir "$evidence\joint-check.json"
try {
    if ((Test-Path -LiteralPath "$checkDir\TinyVideo.exe") -or (Test-Path -LiteralPath $package)) {
        throw 'Generated host must be isolated from camera'
    }
    Invoke-JointWatchDotNet 'joint-pattern.log' @("$checkDir\$watch.dll",'--pattern',$work)
} finally {
    & $modelTool -Natural -VerifyOnly | Tee-Object -FilePath "$evidence\model-after.log"
    Assert-JointWatchInventory
}
$lines = @(Get-Content -LiteralPath "$evidence\joint-pattern.log" -Encoding UTF8)
$models = @($lines -cmatch '^MODEL pid=\d+ official=1\.4\.0 VIDEO=1 CPU=1 ')
$exits = @($lines -cmatch '^MODEL_EXIT pid=\d+ ack=True forced=False code=0$')
$cases = @($lines -cmatch '^PASS joint generated ')
$trials = @('PreviewStop','PendingStop','Full','SourceFault')
if ($models.Count -ne $trials.Count -or $exits.Count -ne $trials.Count -or $cases.Count -ne $trials.Count -or
    @($lines -cmatch '^MODEL_EXIT ').Count -ne $trials.Count -or
    @($lines -ceq 'PASS source failure preserved and model closed normally').Count -ne 1 -or
    @($lines -cmatch '^GENERATED full .*practice=60 pairs=0$').Count -ne 1 -or
    $lines[-1] -cne 'PASS joint watch pattern only' -or ($lines -match '^(FAIL|READY|EXIT|LOCAL|VIDEO|CAPTURE_ERROR)')) {
    throw 'Incomplete generated runs'
}
for ($i=0; $i -lt $trials.Count; $i++) {
    $trial = $trials[$i]
    $modelId = $models[$i].Split(' ')[1]
    if ($modelId -cne $exits[$i].Split(' ')[1] -or $cases[$i].Split(' ')[3] -cne $trial -or
        (Get-Process -Id ([int]$modelId.Substring(4)) -ErrorAction SilentlyContinue)) { throw 'Model identity or release' }
}
foreach ($file in (Get-ChildItem -LiteralPath $work -Force -Recurse)) {
    if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected runtime link' }
    if ($file.PSIsContainer -and $file.FullName -ceq "$work\mpl") { continue }
    if ($file.FullName -cne "$work\mpl\fontlist-v3.11.0.json" -or
        (Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json).__class__ -cne 'FontManager') {
        throw 'Unexpected generated worker output'
    }
}
# Stage the real worker only after all four generated runs and clean exits.
$null = New-RightpadDirectory $package
foreach ($name in $managed) { Copy-JointWatchComponent "$bin\$name" "$package\$name" }
Copy-JointWatchComponent $tiny "$package\TinyVideo.exe"
New-JointWatchTicket $package "$evidence\joint-ready.json" -Final
Invoke-JointWatchDotNet 'proof.log' @("$package\$watch.dll",'--proof',$evidence)
& $startTool -Task $Task -VerifyOnly | Tee-Object -FilePath "$evidence\verify-only.log"
Assert-LampTrial
if (Test-Path -LiteralPath "$evidence\joint-once") { throw 'Unexpected one-time claim' }
Write-Output "PASS lamp trial preparations, four model exits, no camera, no claim. $evidence"
