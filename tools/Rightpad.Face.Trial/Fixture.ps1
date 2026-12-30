# Shared only by the drill preparation and observer. Never accept a production target.
function Assert-DrillDirectory([string]$Directory) {
    if ($Directory -notmatch '^C:\\rightpad-artifacts\\test-results\\[0-9]{8}-face-guard-r[1-9][0-9]*$') {throw 'Invalid task'}
    $item=Get-Item -LiteralPath $Directory -Force
    while ($item) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked directory'}
        $item=$item.Parent
    }
    foreach($part in @('candidate','fixture','recovery','evidence')){
        $base=Join-Path $Directory $part
        if ((Get-Item -LiteralPath $base -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {throw 'Linked root'}
        foreach($f in Get-ChildItem -LiteralPath $base -Recurse -Force){
            if ($f.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected link' }
        }
    }
}
function Assert-DrillTargets($m,[string]$Directory){
    $fixture="$Directory\fixture"
    if ($m.releaseTarget -ine "$fixture\release" -or $m.settingsTarget -ine "$fixture\synthetic.json" -or
        $m.launcher -ine "$fixture\FixtureLauncher.ps1" -or @($m.externalFiles).Count -ne 1 -or
        $m.externalFiles[0].path -ine $m.launcher){throw 'Only mock paths allowed'}
    $expected=@('Recovery.ps1','settings.json')+@($script:mockFiles|ForEach-Object {"release\$_"})
    if (Compare-Object $expected @($m.files.relative)){throw 'Unexpected fixture inventory'}
}
$script:mockFiles=@('Rightpad.Receiver.exe','Rightpad.Recovery.exe','Rightpad.Receiver.dll',
    'Rightpad.Receiver.deps.json','Rightpad.Receiver.runtimeconfig.json','Rightpad.VirtualHid.dll')
function Assert-DrillPackage([string]$Directory,$Map) {
    Assert-DrillDirectory $Directory
    if ($Map.live -ne $false -or $Map.backup -notmatch '^backup-[0-9]{8}-[0-9]{6}-[0-9]{3}$') {throw 'Not a fixture'}
    $pkg="$Directory\recovery\$($Map.backup)"
    if ((HashOf "$pkg\manifest.json") -cne $Map.manifest -or
        (HashOf "$pkg\Recovery.ps1") -cne '5E7680DF0ACE265AD663106EC18727D31B0E920F38B4E2A02E09447C173F2945' -or
        (HashOf "$Directory\fixture\FixtureLauncher.ps1") -cne $Map.launcher) {throw 'Changed recovery inputs'}
    $m=Get-Content -LiteralPath "$pkg\manifest.json" -Raw -Encoding UTF8 | ConvertFrom-Json
    Assert-DrillTargets $m $Directory
    if (Compare-Object $script:mockFiles @(Get-ChildItem -LiteralPath "$pkg\release" -Force -Name)) {throw 'Extra file in backup'}
    if (Compare-Object $script:mockFiles @(Get-ChildItem -LiteralPath "$Directory\fixture\release" -Force -Name)) {throw 'Extra target'}
    foreach($f in $script:mockFiles){
        if ([IO.File]::ReadAllText("$pkg\release\$f") -cne "inert drill file $f") {throw 'Not an inert file'}
    }
    if ([IO.File]::ReadAllText("$pkg\settings.json") -cne '{"fixture":true}') {throw 'Not synthetic'}
    $null=& "$pkg\Recovery.ps1" -Mode Preflight
    AssertPackage "$Directory\candidate" $Map.files
}
function Invoke-DrillRestore([string]$Directory,$Map) {
    Assert-DrillPackage $Directory $Map
    $pkg="$Directory\recovery\$($Map.backup)"
    $mock="$Directory\fixture"
    if ([IO.File]::ReadAllText("$mock\synthetic.json") -cne '{"fixture":false}' -or
        [IO.File]::ReadAllText("$mock\release\Rightpad.Receiver.dll") -cne 'inert replacement') {throw 'No fixture change'}
    $length=([IO.File]::ReadAllLines("$mock\actions.txt")).Length
    $null=& "$pkg\Recovery.ps1" -Mode Recover
    $actions=[IO.File]::ReadAllLines("$mock\actions.txt")
    if ($actions.Length -ne $length+2 -or $actions[-2].Trim() -cne 'Stop' -or $actions[-1].Trim() -cne 'Start' -or
        (HashOf "$mock\synthetic.json") -cne (HashOf "$pkg\settings.json")){throw 'Fixture recovery failed'}
    foreach ($f in $script:mockFiles) {
        if ((HashOf "$mock\release\$f") -cne (HashOf "$pkg\release\$f")) {throw 'Release mismatch'}
    }
}
