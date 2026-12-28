# New task only. Render WPF to memory. Never pass the interactive --demo switch.
$ErrorActionPreference = 'Stop'
$projectName = 'Rightpad.Face.PersonalWindow'
$src = Join-Path $repo "windows\$projectName"
$project = Join-Path $src "$projectName.csproj"
$build = Join-Path $root "builds\windows\$Task\$projectName"
$bin = Join-Path $build "bin\$Configuration\net10.0-windows"
$dest = Join-Path $evidence 'window'
if ((Test-Path -LiteralPath $build) -or (Test-Path -LiteralPath $dest)) { throw 'New window task required' }
[xml]$spec = Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($spec.Project.Sdk -ne 'Microsoft.NET.Sdk' -or
    $spec.SelectSingleNode('//Import|//Reference|//PackageReference|//Target|//Content') -or
    $spec.SelectNodes('//ProjectReference').Count -ne 1 -or
    $spec.Project.ItemGroup.ProjectReference.Include -ne '../Rightpad.Face.PersonalReplay/Rightpad.Face.PersonalReplay.csproj') {
    throw 'Unexpected window dependency'
}
$feed = Join-Path $evidence 'empty-feed'
$prior = @(Get-Content -LiteralPath (Join-Path $evidence 'replay-files.json') -Raw -Encoding UTF8 | ConvertFrom-Json)
$hashes = $prior + @(Get-FileHash -LiteralPath (@($PSCommandPath) + @(Get-ChildItem -LiteralPath $src -File -Recurse | ForEach-Object FullName)))
function Assert-WindowFiles {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
Assert-WindowFiles
Invoke-Recorded 'dotnet' @('build',$project,'-c',$Configuration,'-m:1',
    "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
    '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:BuildProjectReferences=false','-warnaserror') 'window-build.log'
$files = Get-ChildItem -LiteralPath $bin -File -Recurse
$replay = $prior | Where-Object { $_.Path.EndsWith('\Rightpad.Face.PersonalReplay.dll') }
if (!$replay -or $replay.Hash -ne (Get-FileHash -LiteralPath (Join-Path $bin 'Rightpad.Face.PersonalReplay.dll')).Hash -or
    ($files | Where-Object { $_.Name -notmatch '^Rightpad\.Face\.Personal(Replay|Window)\.(dll|pdb|deps\.json|runtimeconfig\.json)$' })) {
    throw 'Unexpected window output'
}
$hashes += @(Get-FileHash -LiteralPath $files.FullName)
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'window-files.json') -Encoding UTF8
$dest = New-RightpadDirectory $dest
foreach ($mode in 'seed','check') {
    Assert-WindowFiles
    try {
        Invoke-Recorded 'dotnet' @((Join-Path $bin "$projectName.dll"),"--$mode",$dest) "window-$mode.log"
    } finally { Assert-WindowFiles }
}
$log = Get-Content -LiteralPath (Join-Path $evidence 'window-check.log') -Encoding UTF8
if ($log[-1] -ne 'PASS P3b synthetic window' -or !($log -match '^PASS restart') -or
    !($log -match '^PASS controls') -or @(Get-ChildItem -LiteralPath $dest -File -Filter '*.png').Count -ne 10 -or
    (Get-ChildItem -LiteralPath (Join-Path $dest 'profile') -Recurse -File -Force)) {
    throw 'Incomplete window checks or residual samples'
}
Write-Output "PASS P3b offscreen. $($hashes.Count) files verified. $dest"
