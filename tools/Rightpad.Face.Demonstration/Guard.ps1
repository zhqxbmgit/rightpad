# Read-only environment checks, shared by preparation and the future opt-in launcher.
function Assert-GuidedPath([string]$Path) {
    $item=Get-Item -LiteralPath $Path -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Redirected path' }
}
function Assert-GuidedInputs($Entries) {
    foreach ($item in $Entries) {
        Assert-GuidedPath $item.Path
        if ($item.Algorithm -cne 'SHA256' -or (Get-FileHash -LiteralPath $item.Path).Hash -cne $item.Hash) {
            throw "Changed input $($item.Path)"
        }
    }
}
function Assert-GuidedPrevious {
    $base='C:\rightpad-artifacts\test-results'
    $marker="$base\20261227-face-guided-used"
    Assert-GuidedPath $marker
    $item=Get-Item -LiteralPath $marker -Force
    if ($item -isnot [IO.FileInfo] -or $item.Length -ne 0 -or
        (Get-FileHash -LiteralPath "$base\20261227-face-guided-r12\evidence\release.log").Hash -cne
        'EAD8FB084DF1DB2D4780FFB22CB76917BE0A56210A1FFAF49B9E4EC5F3E3C3B4') {throw 'Previous guided release changed'}
    $marker="$base\20261227-face-steady-used"
    Assert-GuidedPath $marker
    $item=Get-Item -LiteralPath $marker -Force
    if ($item -isnot [IO.FileInfo] -or $item.Length -ne 0 -or
        (Get-FileHash -LiteralPath "$base\20261227-face-steady-r8\evidence\release.log").Hash -cne
        'DB448ED1B8B00EB88FE3D3AD8D5F13A0BA51986E7DEED84F023F4D6B1F6BD210') {throw 'Previous steady release changed'}
    $marker="$base\20261227-face-steadyagain-used"
    Assert-GuidedPath $marker
    $item=Get-Item -LiteralPath $marker -Force
    if ($item -isnot [IO.FileInfo] -or $item.Length -ne 0 -or
        (Get-FileHash -LiteralPath "$base\20261227-face-steadyagain-r2\evidence\release.log").Hash -cne
        '854B2CA621957E8927AC506D24910C6915AFC17515A24042D579D1D59C6454A8') {throw 'Previous repeat release changed'}
    $marker="$base\20261227-face-events-used"
    Assert-GuidedPath $marker
    $item=Get-Item -LiteralPath $marker -Force
    if ($item -isnot [IO.FileInfo] -or $item.Length -ne 0 -or
        (Get-FileHash -LiteralPath "$base\20261227-face-events-r15\evidence\release.log").Hash -cne
        '146BEEB9F11F50A7F88157887FF5396B57BEC5104A35FC74BA0B8000ACE9033F') {throw 'Previous events release changed'}
    $marker="$base\20261227-face-readback-used"
    Assert-GuidedPath $marker
    $item=Get-Item -LiteralPath $marker -Force
    if ($item -isnot [IO.FileInfo] -or $item.Length -ne 0 -or
        (Get-FileHash -LiteralPath "$base\20261227-face-readback-r1\evidence\release.log").Hash -cne
        'A0714FEADA4F9B7DA6EFB24DD734FAE96E3BA6EECCC6CDC585BEC94472114411') {throw 'Previous readback release changed'}
    Write-Output 'PASS five earlier markers and releases unchanged'
}
function Assert-GuidedNightBaseline {
    $list='C:\rightpad-artifacts\test-results\20261227-face-pairnight-r1\evidence\watch-inputs.json'
    if ((Get-FileHash -LiteralPath $list).Hash -cne '8C9786A4C167A981151327FCC46B4E47883B97F23DAA2B4A62DDF96E5B8DC5BF') {throw 'Night manifest changed'}
    $fixed=@(Get-Content -LiteralPath $list -Encoding UTF8 -Raw | ConvertFrom-Json)
    if ($fixed.Count -ne 129) {throw 'Night input count'}
    Assert-GuidedInputs $fixed
    Write-Output 'PASS original night manifest and 129 SHA-256 entries'
}
function Assert-GuidedCore {
    $dir='C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1'
    $file="$dir\evidence\baseline.json"
    foreach ($path in $dir,"$dir\evidence",$file,"$dir\candidate") {Assert-GuidedPath $path}
    if ((Get-FileHash -LiteralPath $file).Hash -cne 'C0F127778C1C2477074D99E02CB90D7176391C8C198F5B46AC0225CE4E1B3121') {throw 'Unexpected CPU baseline'}
    $hashes=Get-Content -LiteralPath $file -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
    $count=0
    foreach ($entry in Get-ChildItem -LiteralPath "$dir\candidate" -Recurse -Force) {
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {throw 'Redirected runtime'}
        if ($entry.PSIsContainer) {continue}
        $relative=$entry.FullName.Substring("$dir\candidate\".Length).Replace('\','/')
        if (!$hashes.Contains($relative)) {throw 'Unexpected CPU file'}
        $stream=[IO.File]::OpenRead($entry.FullName)
        try {
            if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) -ne $hashes[$relative]) {throw 'CPU digest mismatch'}
        } finally { $stream.Dispose() }
        $count++
    }
    if ($count -ne 3206 -or $count -ne $hashes.Count) {throw 'CPU distribution incomplete'}
    Write-Output 'PASS isolated generic CPU runtime and model unchanged'
}
