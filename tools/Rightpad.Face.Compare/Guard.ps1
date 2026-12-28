# Read technical evidence only. Never open the user model store.
. "$PSScriptRoot\..\Rightpad.Face.Library\Guard.ps1"
function Assert-CompareProtection {
    Assert-LibraryProtection
    $base='C:\rightpad-artifacts\test-results'
    $folder="$base\20261227-face-library-r4\evidence"
    foreach ($id in '20261227-001','20261227-002') {
        $marker="$base\face-library-$id-used"
        Assert-GuidedPath $marker
        if ((Get-Item -LiteralPath $marker -Force).Length -ne 0) {throw 'Missing prior marker'}
    }
    $pins=@{
        'release-20261227-001.log'='70D82828477D21D63F3694E71B9AE3437056AC72AF0B907A2BD762302A02EE58'
        'release-20261227-002.log'='A83536BE644EAA2D69C761B1236F58EE40FB9E05AC5AB16641BD5C6B00C502D2'
        'inputs.json'='4987EF3A58F0B979BC677AC3DB9222C17FC4546D2C94BB7956FA6EEF681B54EB'
        'ready.json'='9ACA3C8AE5C3836C78382DB854AE46E68BD41386009CDDA908E14B50B5BE518A'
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
    Write-Output 'PASS both prior library releases, inputs and packages'
}
