# Called only by the two isolated actions in Invoke-Development.ps1.
param(
    [Parameter(Mandatory)][ValidateSet('BuildFaceValidation','TestFaceValidation')][string]$Action,
    [Parameter(Mandatory)][string]$Task,
    [Parameter(Mandatory)][string]$ArtifactRoot,
    [Parameter(Mandatory)][ValidateSet('Debug','Release')][string]$Configuration
)
$ErrorActionPreference = 'Stop'
$app = 'Rightpad.Face.Validation'
$projects = @('Rightpad.Face.Core', $app, "$app.Tests")
$build = Join-Path $ArtifactRoot "builds\windows\$Task"
$output = Join-Path $build "$app\bin\$Configuration\net10.0-windows"
$testOutput = Join-Path $build "$app.Tests\bin\$Configuration\net10.0-windows"
$candidate = Join-Path $taskDirectory "candidate\face-validation\$Configuration"
$manifest = Join-Path $evidence 'face-candidate.json'
$forbidden = 'Rightpad\.(Receiver|Recovery|VirtualHid)|libvirtualhid|BuildVirtualHid|CopyRecoveryHost|PublishRecoveryHost|ViGEm'

if ($Action -eq 'BuildFaceValidation') {
    if ((Test-Path -LiteralPath $candidate) -or (Test-Path -LiteralPath $manifest)) {
        throw 'Use a new task identity for each face validation candidate.'
    }
    # Fail before invoking MSBuild if a project starts pulling in another project or custom targets.
    foreach ($name in $projects) {
        $project = Join-Path $repo "windows\$name\$name.csproj"
        [xml]$xml = Get-Content -LiteralPath $project -Raw -Encoding UTF8
        if ($xml.Project.Sdk -ne 'Microsoft.NET.Sdk' -or $xml.SelectSingleNode('//Import|//Target|//PackageReference|//Reference|//Content')) {
            throw "Unexpected build dependency in $name"
        }
        foreach ($reference in $xml.SelectNodes('//ProjectReference')) {
            if ($reference.Include -notin @('../Rightpad.Face.Core/Rightpad.Face.Core.csproj', "../$app/$app.csproj")) {
                throw "Unexpected project reference in $name"
            }
        }
    }
    $source = New-RightpadDirectory (Join-Path $evidence 'empty-feed')
    $targets = Join-Path $evidence 'face-targets.log'
    $argsBuild = @('build', (Join-Path $repo "windows\$app.Tests\$app.Tests.csproj"), '-c', $Configuration, '-m:1',
        "-p:RightpadArtifactsRoot=$ArtifactRoot", "-p:RightpadArtifactScope=$Task", "-p:RestoreSources=$source",
        '-p:NuGetAudit=false', '-p:UseSharedCompilation=false', "-flp:LogFile=$targets;PerformanceSummary;Verbosity=normal;Encoding=UTF-8")
    Invoke-Recorded 'dotnet' $argsBuild 'face-build.log'
    if (Select-String -LiteralPath $targets -Pattern $forbidden -Quiet) { throw 'Unexpected receiver build step.' }
    $graph = foreach ($name in $projects) {
        $assets = Join-Path $build "$name\obj\$Configuration\project.assets.json"
        $restored = Get-Content -LiteralPath $assets -Raw -Encoding UTF8 | ConvertFrom-Json
        $libraries = @($restored.libraries.PSObject.Properties | ForEach-Object { if ($_) { $_.Name } })
        foreach ($library in $libraries) {
            if ($library.Split('/')[0] -notin $projects -or $restored.libraries.$library.type -ne 'project') {
                throw "Unexpected transitive dependency $library"
            }
        }
        [ordered]@{project=$name; libraries=$libraries; assets=$assets}
    }
    $graph | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $evidence 'face-dependencies.json') -Encoding UTF8
    $files = @(Get-ChildItem -LiteralPath $output -Recurse -File)
    foreach ($file in $files) {
        if ($file.DirectoryName -ne $output -or $file.Name -notmatch '^Rightpad\.Face\.(Core\.(dll|pdb)|Validation\.(exe|dll|pdb|deps\.json|runtimeconfig\.json))$') {
            throw "Unexpected candidate file $file"
        }
    }
    $null = New-RightpadDirectory (Split-Path $candidate -Parent)
    Copy-Item -LiteralPath $output -Destination $candidate -Recurse
    $files | ForEach-Object { [ordered]@{path=$_.Name;bytes=$_.Length;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash} } |
        ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding UTF8
    Write-Output $candidate
    return
}

$test = Join-Path $testOutput "$app.Tests.dll"
if (!(Test-Path -LiteralPath $test) -or !(Test-Path -LiteralPath $manifest)) { throw "BuildFaceValidation first for $Task." }
$expected = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
if (@(Get-ChildItem -LiteralPath $candidate -Recurse -File).Count -ne $expected.Count) { throw 'Candidate file list changed.' }
foreach ($file in $expected) {
    if ((Get-FileHash -LiteralPath (Join-Path $candidate $file.path)).Hash -ne $file.sha256) { throw "Candidate changed: $($file.path)" }
    if ($file.path.EndsWith('.dll') -and (Get-FileHash -LiteralPath (Join-Path $testOutput $file.path)).Hash -ne $file.sha256) {
        throw "Test and candidate assemblies differ: $($file.path)"
    }
}
$previousTemp = $env:TEMP
$previousTmp = $env:TMP
try {
    $env:TEMP = New-RightpadDirectory (Join-Path $evidence 'temporary-fixtures')
    $env:TMP = $env:TEMP
    Invoke-Recorded 'dotnet' @($test, $evidence) 'face-tests.log'
    # Observe only the new, non-activating example process. Never enumerate other processes.
    $process = Start-Process -FilePath (Join-Path $candidate "$app.exe") -ArgumentList '--verify-example' -WorkingDirectory $candidate -WindowStyle Hidden -PassThru
    $modules = @{}
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while (!$process.WaitForExit(500)) {
        if ([DateTime]::UtcNow -gt $deadline) { throw 'Example did not exit in time.' }
        $process.Refresh()
        try {
            foreach ($module in $process.Modules) { $modules[$module.FileName] = $true }
        } catch { if (!$process.HasExited) { throw } }
    }
    $paths = @($modules.Keys | Sort-Object)
    [ordered]@{pid=$process.Id;exitCode=$process.ExitCode;modules=$paths} | ConvertTo-Json |
        Set-Content -LiteralPath (Join-Path $evidence 'face-app-modules.json') -Encoding UTF8
    if ($process.ExitCode -ne 0 -or ($paths -match $forbidden)) {
        throw 'Check face-app-modules.json for startup, simulation or isolation failures.'
    }
    foreach ($name in @("$app.exe", "$app.dll", 'Rightpad.Face.Core.dll')) {
        if ((Join-Path $candidate $name) -notin $paths) { throw "Candidate module was not observed: $name" }
    }
    Write-Output "PASS apphost simulation and exit, $($paths.Count) modules observed."
} finally {
    $env:TEMP = $previousTemp
    $env:TMP = $previousTmp
}
