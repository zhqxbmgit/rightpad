# Only published technical receipts. Never touch a participant's sample or model paths.
. "$PSScriptRoot\..\Rightpad.Face.Compare\Guard.ps1"
function Assert-AutoFitProtection {
    Assert-CompareProtection
    $base='C:\rightpad-artifacts\test-results'
    $folder="$base\20261227-face-compare-r4\evidence"
    $marker="$base\face-compare-20261227-003-used"
    Assert-GuidedPath $marker
    if ((Get-Item -LiteralPath $marker -Force).Length -ne 0) {throw 'Missing prior marker'}
    $pins=@{
        'release-20261227-003.log'='598FE14D07C3D48742CD5717DECBED9A7A55E6262B1F5058565A2A10B0BC0FC5'
        'inputs.json'='FBD9CD13CC7D009B4AC66C0A09D526AD147C4993A0763D2166B12D6DB1C9A787'
        'ready.json'='1A756B47BC2FB5A2620CD03B617D030DE4D7A11C710EF575E0143C973ABE3BB3'
    }
    foreach ($key in $pins.Keys) {
        $path="$folder\$key"
        Assert-GuidedPath $path
        if ((Get-FileHash -LiteralPath $path).Hash -cne $pins[$key]) {throw "Changed proof $path"}
        if ($key.EndsWith('.json')) {
            $entries=@(Get-Content -LiteralPath $path -Encoding utf8 -Raw | ConvertFrom-Json)
            Assert-GuidedInputs $entries
        }
    }
    Write-Output 'PASS prior comparison receipt, release and immutable inputs'
}
