# Common, read-only verification for generated runs and one-shot launch.
. "$PSScriptRoot\..\Rightpad.Face.Demonstration\Guard.ps1"
function Assert-FitProtection {
    Assert-GuidedNightBaseline
    Assert-GuidedPrevious
    $base='C:\rightpad-artifacts\test-results'
    $marker="$base\20261227-face-choices-used"
    Assert-GuidedPath $marker
    if ((Get-Item -LiteralPath $marker -Force).Length -ne 0 -or
        (Get-FileHash -LiteralPath "$base\20261227-face-choices-r4\evidence\release.log").Hash -cne
            'F6D319F2DF63A48B13F4941E7FA4112BE7A06150A76FBA2CE2C42499D6AD3C8A') {throw 'Previous trial changed'}
    $list="$base\20261227-face-choices-r4\evidence\ready.json"
    if ((Get-FileHash -LiteralPath $list).Hash -cne 'A14816A57CC5B50CEA9D913A446B390A703F1517CB3E30CFABF0E3E2A63CF4EF') {throw 'Previous receipt'}
    Assert-GuidedInputs @(Get-Content -LiteralPath $list -Encoding utf8 -Raw | ConvertFrom-Json)
    $freeze="$base\20261227-face-binocular-env-r1\evidence\ready.json"
    if ((Get-FileHash -LiteralPath $freeze).Hash -cne 'B22BC86BBD564CA9E221129B3EA09E1768481A062DF6423F8E9D5BCC429A7125') {throw 'Training environment'}
    Assert-GuidedInputs @(Get-Content -LiteralPath $freeze -Encoding utf8 -Raw | ConvertFrom-Json)
    $basePython='C:\Users\zhq\AppData\Local\Programs\Python\Python314'
    if ((Get-FileHash -LiteralPath "$basePython\python.exe").Hash -cne '03168C01B7B7491423350E82C26FEE71F35B43694D1319D3C668BDA6903A0C38' -or
        (Get-FileHash -LiteralPath "$basePython\python314.dll").Hash -cne 'FDE89CDB5C2D08AE65DE7EF4ABCA1876C93BA3796002F5AC0BF7E4D4F5A94DA0') {throw 'Python changed'}
    Assert-GuidedCore
    Write-Output 'PASS six previous trials and frozen runtime inputs'
}
