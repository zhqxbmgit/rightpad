# Offline managed eye diagnostics. No device, runtime worker, model or sample library.
$ErrorActionPreference = 'Stop'
if ($Action -cne 'TestFaceImaging' -or $Configuration -cne 'Release' -or
    $root -cne 'C:\rightpad-artifacts' -or $Task -cnotmatch '^20261226-face-imaging-p3u-r[1-9][0-9]*$') {
    throw 'Use Invoke-Development with TestFaceImaging'
}
$name = 'Rightpad.Face.Imaging'
$project = Join-Path $repo "windows\$name"
$file = Join-Path $project "$name.csproj"
$bin = Join-Path $root "builds\windows\$Task\$name\bin\Release\net10.0-windows"
$patterns = Join-Path $evidence 'patterns'
foreach ($path in $bin,$patterns) { if (Test-Path -LiteralPath $path) { throw 'Fresh task required' } }
[xml]$xml = Get-Content -LiteralPath $file -Raw -Encoding UTF8
if ($xml.SelectSingleNode('//ProjectReference|//PackageReference|//Import|//Target|//Reference|//Content')) {
    throw 'Unexpected project dependency'
}
$inputs = @($PSCommandPath,(Join-Path $PSScriptRoot 'Invoke-Development.ps1'),(Join-Path $repo 'Directory.Build.props'))
$inputs += @(Get-ChildItem -LiteralPath $project -File | ForEach-Object FullName)
foreach ($link in $xml.SelectNodes('//Compile')) {
    if ($link.Include -cnotmatch '^\.\./Rightpad\.Face\.Natural/(Reading|TailEyeFeed|Optics)\.cs$') { throw 'Unexpected shared code' }
    $inputs += (Resolve-Path -LiteralPath (Join-Path $project $link.Include)).Path
}
$inventory = @(Get-FileHash -LiteralPath $inputs)
function Assert-ImagingInventory {
    foreach ($item in $inventory) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
$feed = New-RightpadDirectory (Join-Path $evidence 'empty-feed')
Invoke-Recorded 'dotnet' @('build',$file,'-c','Release','-m:1','-warnaserror',
    "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
    '-p:NuGetAudit=false','-p:UseSharedCompilation=false') 'imaging-build.log'
$compiled = @(Get-ChildItem -LiteralPath $bin -File -Recurse)
if ($compiled.Count -ne 4 -or ($compiled | Where-Object { $_.Name -cnotmatch '^Rightpad\.Face\.Imaging\.(dll|deps\.json|runtimeconfig\.json|pdb)$' })) {
    throw 'Unexpected output in isolated build'
}
$inventory += @(Get-FileHash -LiteralPath $compiled.FullName)
$inventory | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'imaging-files.json') -Encoding UTF8
Assert-ImagingInventory
$patterns = New-RightpadDirectory $patterns
$program = Join-Path $bin "$name.dll"
try {
    Invoke-Recorded 'dotnet' @($program,'--fixture',$patterns) 'imaging-check.log'
} finally { Assert-ImagingInventory }
$lines = @(Get-Content -LiteralPath (Join-Path $evidence 'imaging-check.log') -Encoding UTF8)
foreach ($prefix in 'RFE1','pixels','receipt','five groups','WPF') {
    if (@($lines -cmatch "^PASS $prefix").Count -ne 1) { throw "Missing check $prefix" }
}
if ($lines[-1] -cne 'PASS P3u generated eyes only, no camera, model, personal storage or input' -or
    @(Get-ChildItem -LiteralPath $patterns -Force).Count -ne 5) { throw 'Incomplete imaging verification' }
foreach ($scene in 'home','live','lost','compare','texture') {
    if (@($lines -ceq "RENDER $scene").Count -ne 1 -or !(Get-Item -LiteralPath (Join-Path $patterns "$scene.png")).Length) {
        throw "Missing generated screen $scene"
    }
}
$hostPath = (Get-Command dotnet.exe -CommandType Application | Select-Object -First 1).Source
if ($hostPath -ine (Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe')) {
    throw 'Expected portable SDK'
}
$demo = Join-Path $taskDirectory 'candidate\Imaging-Demo.cmd'
@('@echo off',('"' + $hostPath + '" "' + $program + '" --demo')) | Set-Content -LiteralPath $demo -Encoding ASCII
Write-Output "PASS P3u verified $($inventory.Count) files, five generated views. $evidence"
