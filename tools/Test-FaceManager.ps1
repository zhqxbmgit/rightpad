# Only the explicit model and observation actions load the official model.
param([switch]$Model, [switch]$Vectors, [switch]$Preview, [switch]$Observation)
if (@($Model,$Vectors,$Preview,$Observation | Where-Object { $_ }).Count -gt 1) { throw 'Select exactly one source.' }
$ErrorActionPreference = 'Stop'
$build = Join-Path $root "builds\windows\$Task"
$feed = Join-Path $evidence 'empty-feed'
$fixture = Join-Path $taskDirectory 'candidate\fixture'
foreach ($dir in @($build, $feed, $fixture)) {
    if (Test-Path -LiteralPath $dir) { throw "Use a new task identity: $dir" }
}
$null = New-RightpadDirectory $feed
$null = New-RightpadDirectory $fixture
$old = Join-Path $root 'test-results\20261215-151537-661-face-t08-2'
$manifest = Join-Path $old 'evidence\baseline-r3.json'
if ((Get-FileHash -LiteralPath $manifest).Hash -ne '988ef2aa0263b8ebe158b3618ba4446a1e7876f00f4abe22d30128b46b5bb4ed') {
    throw 'Unexpected T08-2 inventory'
}
$pinned = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
$files = @('python.exe','python314.dll','python314.zip','python314._pth','vcruntime140.dll',
    'vcruntime140_1.dll','_ctypes.pyd','libffi-8.dll','LICENSE.txt')
foreach ($name in $files) {
    $src = Join-Path $old "candidate\runtime\$name"
    $dst = Join-Path $fixture $name
    Copy-Item -LiteralPath $src -Destination $dst
    if ((Get-FileHash -LiteralPath $dst).Hash -ne $pinned."runtime/$name") { throw "Runtime mismatch $name" }
}
$scripts = @('fixture.py')
if ($Vectors -or $Preview) { $scripts += 'vectors.py' }
if ($Preview) { $scripts += 'preview.py' }
foreach ($scriptName in $scripts) {
    $source = Join-Path $repo "tools\Rightpad.Face.Worker\$scriptName"
    Copy-Item -LiteralPath $source -Destination $fixture
    if ((Get-FileHash -LiteralPath $source).Hash -ne (Get-FileHash -LiteralPath (Join-Path $fixture $scriptName)).Hash) {
        throw "Fixture mismatch $scriptName"
    }
}
$projects = @('Rightpad.Face.Core','Rightpad.Face.Stream','Rightpad.Face.Manager','Rightpad.Face.Manager.Tests')
if ($Preview -or $Observation) {
    $projects = @('Rightpad.Face.Core','Rightpad.Face.Stream','Rightpad.Face.Manager','Rightpad.Face.Preview','Rightpad.Face.Preview.Tests')
}
$testName = $projects[-1]
for ($i = 0; $i -lt $projects.Count; $i++) {
    $name = $projects[$i]
    $project = Join-Path $repo "windows\$name\$name.csproj"
    [xml]$xml = Get-Content -LiteralPath $project -Raw -Encoding UTF8
    $refs = $xml.SelectNodes('//ProjectReference')
    $previous = $projects[$i-1]
    $wpf = $xml.SelectSingleNode('//UseWPF')
    if (($Preview -or $Observation) -and $i -ge 3) {
        if ($wpf.InnerText -ne 'true') { throw "Missing WPF in $name" }
    } elseif ($wpf) { throw "Unexpected WPF in $name" }
    if ($xml.Project.Sdk -ne 'Microsoft.NET.Sdk' -or
        $xml.SelectSingleNode('//Import|//Target|//PackageReference|//Reference|//Content|//Compile') -or
        ($i -eq 0 -and $refs.Count) -or
        ($i -gt 0 -and ($refs.Count -ne 1 -or $refs[0].Include -ne "../$previous/$previous.csproj"))) {
        throw "Unexpected dependency in $name"
    }
}
Invoke-Recorded 'dotnet' @('build', $project, '-c', $Configuration, '-m:1',
    "-p:RightpadArtifactsRoot=$root", "-p:RightpadArtifactScope=$Task", "-p:RestoreSources=$feed",
    '-p:NuGetAudit=false', '-p:UseSharedCompilation=false', '-warnaserror') 'manager-build.log'

$graph = foreach ($name in $projects) {
    $assets = Join-Path $build "$name\obj\$Configuration\project.assets.json"
    $restored = Get-Content -LiteralPath $assets -Raw -Encoding UTF8 | ConvertFrom-Json
    $libraries = @($restored.libraries.PSObject.Properties | ForEach-Object { if ($_) { $_.Name } })
    foreach ($library in $libraries) {
        if ($library.Split('/')[0] -notin $projects -or $restored.libraries.$library.type -ne 'project') {
            throw "Unexpected dependency $library"
        }
    }
    [ordered]@{project=$name; libraries=$libraries}
}
$graph | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence 'manager-dependencies.json') -Encoding UTF8
$output = Join-Path $build "$testName\bin\$Configuration\net10.0-windows"
$hashes = foreach ($file in (Get-ChildItem -LiteralPath $output,$fixture -Recurse -File)) {
    if ($file.DirectoryName -eq $fixture -and $file.Name -in ($files + $scripts)) { }
    elseif ($file.DirectoryName -ne $output -or $file.Name -notmatch '^(Rightpad\.Face\.[A-Za-z.]+?)\.(exe|dll|pdb|deps\.json|runtimeconfig\.json)$' -or $Matches[1] -notin $projects) {
        throw "Unexpected test output $file"
    }
    Get-FileHash -LiteralPath $file.FullName
}
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'manager-files.json') -Encoding UTF8
$tests = Join-Path $output "$testName.dll"
if ($Model -or $Observation) {
    & (Join-Path $PSScriptRoot 'Test-FaceModel.ps1') -Observation:$Observation
} elseif ($Preview) {
    Invoke-Recorded 'dotnet' @($tests, $fixture, $evidence) 'preview-tests.log'
} elseif ($Vectors) {
    Invoke-Recorded 'dotnet' @($tests, $fixture, $evidence, '--vectors') 'vector-tests.log'
} else {
    Invoke-Recorded 'dotnet' @($tests, $fixture, $evidence) 'manager-tests.log'
}
foreach ($hash in $hashes) {
    if ((Get-FileHash -LiteralPath $hash.Path).Hash -ne $hash.Hash) { throw 'Test file changed.' }
}
if (@(Get-ChildItem -LiteralPath $fixture -Recurse).Count -ne ($files.Count + $scripts.Count)) { throw 'New runtime files' }
Write-Output 'PASS runtime inventory and hash recheck.'
