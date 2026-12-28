# Invoked only after the full generated regression in Test-FacePairWatch.ps1.
# No device discovery, no observation command and no claim of the one-use marker.
$ErrorActionPreference = 'Stop'
if ($args.Count -or !$PrepareObservation -or $MyInvocation.ScriptName -cne (Join-Path $PSScriptRoot 'Test-FacePairWatch.ps1') -or
    $Task -cnotmatch '\A20261227-face-pairnight-r[1-9][0-9]*\z' -or
    $folder -cne "C:\rightpad-artifacts\test-results\$Task" -or $evidence -cne "$folder\evidence" -or
    (Get-ChildItem -LiteralPath "$folder\candidate" -Force)) { throw 'Expected fresh PairWatch preparation' }
Assert-PairWatchUnused
$repo = $RightpadSourceRoot
$taskDirectory = $folder
$checkDir = "$folder\candidate\night-check"
$package = "$folder\candidate\night-once"
$engine = "$folder\candidate\natural"
$work = "$evidence\night-pattern"
$baseFile = "$root\test-results\20261215-155128-434-face-t08-3\evidence\baseline.json"
$commonFiles = @('watch-files.json','watch-inputs.json','watch-check.log','wire-check.log','night-baseline.json') |
    ForEach-Object { Join-Path $evidence $_ }
$managed = @("$watch.dll","$watch.deps.json","$watch.runtimeconfig.json","$natural.dll")
function Copy-PairWatchComponent([string]$Source,[string]$Destination) {
    $original = @($hashes | Where-Object { $_.Path -ceq $Source })
    if ($original.Count -ne 1 -or (Get-FileHash -LiteralPath $Source).Hash -cne $original[0].Hash) {
        throw "Unchecked component $Source"
    }
    [IO.File]::Copy($Source,$Destination,$false)
    if ((Get-FileHash -LiteralPath $Destination).Hash -cne $original[0].Hash) { throw 'Invalid staged component' }
}
function New-PairWatchTicket([string]$Directory,[string]$Ticket,[switch]$Final) {
    Assert-PairWatchInventory
    $members = @(Get-ChildItem -LiteralPath $Directory -Force)
    $names = $managed
    $logs = $commonFiles
    if ($Final) {
        $names += 'TinyVideo.exe'
        $logs += @("$evidence\night-check.json","$evidence\night-pattern.log")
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
if ((Get-Content -LiteralPath "$evidence\watch-check.log" -Tail 1) -cne 'PASS pair watch fixtures') {
    throw 'Generated regression required'
}
Assert-PairWatchInventory
Invoke-PairWatchDotNet 'independent.log' @("$bin\$watch.dll",'--task-test')
$guardLines=@(Get-Content -LiteralPath "$evidence\independent.log" -Encoding UTF8)
if ($guardLines.Count -ne 3 -or $guardLines[0] -cne 'PASS scheduled home close without preview or switch' -or
    $guardLines[1] -cne 'PASS scheduled virtual recovery on release' -or
    $guardLines[2] -cne 'PASS scheduled virtual recovery on disconnect') {throw 'No independent protection proof'}
& $modelTool -Natural | Tee-Object -FilePath "$evidence\model-before.log"
[IO.File]::Copy($baseFile,"$evidence\night-baseline.json",$false)
$null = New-RightpadDirectory $checkDir
$null = New-RightpadDirectory $work
foreach ($name in $managed) { Copy-PairWatchComponent "$bin\$name" "$checkDir\$name" }
New-PairWatchTicket $checkDir "$evidence\night-check.json"
try {
    if ((Test-Path -LiteralPath "$checkDir\TinyVideo.exe") -or (Test-Path -LiteralPath $package)) {
        throw 'Generated host must be isolated from camera'
    }
    Invoke-PairWatchDotNet 'night-pattern.log' @("$checkDir\$watch.dll",'--pattern',$work)
} finally {
    & $modelTool -Natural -VerifyOnly | Tee-Object -FilePath "$evidence\model-after.log"
    Assert-PairWatchInventory
}
$lines = @(Get-Content -LiteralPath "$evidence\night-pattern.log" -Encoding UTF8)
$trials = @('PreviewStop','PendingStop','SourceFault','SwitchStop','Full')
$expectedExit = $null
$finished = 0
$trial = 0
foreach ($line in $lines) {
    if ($line -cmatch '^MODEL ') {
        $started = [regex]::Match($line,'\AMODEL pid=([1-9][0-9]*) official=1\.4\.0 VIDEO=1 CPU=1 ')
        if ($expectedExit -or $trial -ge $trials.Count -or !$started.Success) {
            throw 'Invalid model startup'
        }
        $modelId = [int]$started.Groups[1].Value
        $expectedExit = "MODEL_EXIT pid=$modelId ack=True forced=False code=0"
    } elseif ($line -cmatch '^MODEL_EXIT ') {
        if ($line -cne $expectedExit -or (Get-Process -Id $modelId -ErrorAction SilentlyContinue)) {
            throw 'Model identity or release'
        }
        $finished++
        $expectedExit = $null
    } elseif ($line -cmatch '^PASS night generated ') {
        $required = if ($trial -eq 4) { 2 } else { 1 }
        if ($trial -ge $trials.Count -or $line -cne "PASS night generated $($trials[$trial])" -or
            $expectedExit -or $finished -ne $required) { throw 'Invalid generated case order or exit count' }
        $trial++
        $finished = 0
    }
}
if ($expectedExit -or $finished -or $trial -ne $trials.Count -or
    @($lines -ceq 'PASS source failure preserved and model closed normally').Count -ne 1 -or
    @($lines -ceq 'PASS full 60 60 released without measurements').Count -ne 1 -or
    $lines[-1] -cne 'PASS pair watch pattern only' -or ($lines -match '^(FAIL|READY|EXIT|LOCAL|VIDEO|CAPTURE_ERROR)')) {
    throw 'Incomplete generated runs'
}
foreach ($file in (Get-ChildItem -LiteralPath $work -Force -Recurse)) {
    if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected runtime link' }
    if ($file.PSIsContainer -and $file.FullName -ceq "$work\mpl") { continue }
    if ($file.FullName -cne "$work\mpl\fontlist-v3.11.0.json" -or
        (Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json).__class__ -cne 'FontManager') {
        throw 'Unexpected generated worker output'
    }
}
# Stage the real worker only after all five generated cases and clean exits.
$null = New-RightpadDirectory $package
foreach ($name in $managed) { Copy-PairWatchComponent "$bin\$name" "$package\$name" }
Copy-PairWatchComponent $tiny "$package\TinyVideo.exe"
New-PairWatchTicket $package "$evidence\night-ready.json" -Final
Invoke-PairWatchDotNet 'proof.log' @("$package\$watch.dll",'--proof',$evidence)
& $startTool -Task $Task -VerifyOnly | Tee-Object -FilePath "$evidence\verify-only.log"
Assert-PairWatchUnused
if (Test-Path -LiteralPath "$evidence\night-once") { throw 'Unexpected one-time claim' }
Write-Output "PASS pair watch preparations, six model exits, no camera, no claim. $evidence"
