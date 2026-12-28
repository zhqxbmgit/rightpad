# Release receipts only. Never enumerate a participant's observations or storage.
. "$PSScriptRoot\..\Rightpad.Face.PersonalFit\Guard.ps1"
function Assert-LibraryProtection {
    Assert-FitProtection
    $base='C:\rightpad-artifacts\test-results'
    $previous=@(
        @{Id='fit'; Revision=14; Release='A846D37B8AADFF007E3D7BD1B84FF3B75CC98BA92D18EB0970B49DDAF727582C'
          Receipt='713399C0DC6EA84124327C8B050E9CA25A3D4E4E0975804D513D7CED65D35923'
          Source='121807EF1AC08BD5EF40A25F42431F87039A24C4A20AA2A3F3186C919CD2580F'}
        @{Id='fitagain'; Revision=1; Release='20A044723746E65B1271DADEE01EC2ED4A57A2A3C610DDFB389AEE187A6AE1F2'
          Receipt='4DCE21822BE2806258164D6A81B2FA3DA264E9D396EEDEA76A5C553CCCAB104A'
          Source='1A249A5C7DBECDD6F55A4808AE314E2BE1557CE55B47AFD0A19894072FCCC2F7'}
    )
    foreach ($old in $previous) {
        $root="$base\20261227-face-$($old.Id)"
        $marker="$root-used"
        $folder="$root-r$($old.Revision)\evidence"
        Assert-GuidedPath $marker
        if ((Get-Item -LiteralPath $marker -Force).Length -ne 0) {throw 'Missing prior marker'}
        foreach ($entry in @(@('release.log',$old.Release),@('ready.json',$old.Receipt),@('inputs.json',$old.Source))) {
            $path="$folder\$($entry[0])"
            Assert-GuidedPath $path
            if ((Get-FileHash -LiteralPath $path).Hash -cne $entry[1]) {throw "Changed proof $path"}
            if ($entry[0] -ne 'release.log') {
                $records=@(Get-Content -LiteralPath $path -Encoding utf8 -Raw | ConvertFrom-Json)
                Assert-GuidedInputs $records
            }
        }
    }
    Write-Output 'PASS both completed fits, receipts, inputs and markers'
}
