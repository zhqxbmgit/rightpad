# Invoked only from Invoke-Development.ps1. No WPF, worker, native projects or devices.
$ErrorActionPreference = 'Stop'
$build = Join-Path $root "builds\windows\$Task"
$feed = Join-Path $evidence 'stream-empty-feed'
if ((Test-Path -LiteralPath $build) -or (Test-Path -LiteralPath $feed)) {
    throw 'Use a fresh task identity for each stream test run.'
}
$null = New-RightpadDirectory $feed
$projects = @('Rightpad.Face.Core','Rightpad.Face.Stream','Rightpad.Face.Stream.Tests')
for ($i = 0; $i -lt $projects.Count; $i++) {
    $name = $projects[$i]
    $project = Join-Path $repo "windows\$name\$name.csproj"
    [xml]$xml = Get-Content -LiteralPath $project -Raw -Encoding UTF8
    $refs = $xml.SelectNodes('//ProjectReference')
    $previous = $projects[$i-1]
    if ($xml.Project.Sdk -ne 'Microsoft.NET.Sdk' -or $xml.Project.PropertyGroup.TargetFramework -ne 'net10.0' -or
        $xml.SelectSingleNode('//Import|//Target|//PackageReference|//Reference|//Content|//Compile') -or
        ($i -eq 0 -and $refs.Count) -or
        ($i -gt 0 -and ($refs.Count -ne 1 -or $refs[0].Include -ne "../$previous/$previous.csproj"))) {
        throw "Unexpected project or dependency in $name"
    }
}
Invoke-Recorded 'dotnet' @('build', $project, '-c', $Configuration, '-m:1',
    "-p:RightpadArtifactsRoot=$root", "-p:RightpadArtifactScope=$Task", "-p:RestoreSources=$feed",
    '-p:NuGetAudit=false', '-p:UseSharedCompilation=false', '-warnaserror') 'stream-build.log'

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
$graph | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence 'stream-dependencies.json') -Encoding UTF8
$output = Join-Path $build "Rightpad.Face.Stream.Tests\bin\$Configuration\net10.0"
$hashes = foreach ($file in (Get-ChildItem -LiteralPath $output -Recurse -File)) {
    if ($file.DirectoryName -ne $output -or $file.Name -notmatch '^Rightpad\.Face\.(Core|Stream|Stream\.Tests)\.(dll|pdb|deps\.json|runtimeconfig\.json)$') {
        throw "Unexpected test output $file"
    }
    Get-FileHash -LiteralPath $file.FullName
}
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'stream-files.json') -Encoding UTF8
Invoke-Recorded 'dotnet' @((Join-Path $output 'Rightpad.Face.Stream.Tests.dll')) 'stream-tests.log'
