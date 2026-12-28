# Test builds and exercises the pattern worker only. Hardware actions require the checked build.
param([Parameter(Mandatory)][ValidateSet('TestFaceCamera','ProbeFaceCamera','ViewFaceCamera','ViewFaceAlignment')][string]$Mode,
      [switch]$AfterPattern,[switch]$AfterPersonal)
$ErrorActionPreference = 'Stop'
$app = 'Rightpad.Face.Camera'
$build = Join-Path $root "builds\windows\$Task"
$output = Join-Path $build "$app\bin\$Configuration\net10.0-windows"
$manifest = Join-Path $evidence 'camera-files.json'
$worker = Join-Path $output 'TinyVideo.exe'
$program = Join-Path $output "$app.dll"
$checked = Join-Path $evidence 'camera-offline.log'
if ($Mode -eq 'TestFaceCamera') {
    if ($AfterPattern -and (Get-Content -LiteralPath (Join-Path $evidence 'unprompted-model.log') -Tail 1) -ne 'PASS unprompted model offline') {
        throw 'Expected verified pattern build'
    }
    if ($AfterPersonal -and ($AfterPattern -or $Action -notin 'TestFaceImagingWatch','TestFacePersonalRightWatch','TestFacePersonalPreview','TestFacePersonalCheck','TestFacePersonalSample','TestFacePersonalLocation','TestFacePersonalTrackCheck' -or
        (Get-Content -LiteralPath (Join-Path $evidence 'personal-tail.log') -Tail 1) -ne 'PASS P3c constructed Tail bridge only')) {
        throw 'Expected personal Tail fixture'
    }
    if (((Test-Path -LiteralPath $build) -and !$AfterPattern -and !$AfterPersonal) -or (Test-Path -LiteralPath (Join-Path $build $app)) -or
        (Test-Path -LiteralPath $manifest)) { throw 'Use a new task identity' }
    $feed = New-RightpadDirectory (Join-Path $evidence 'empty-feed')
    $project = Join-Path $repo "windows\$app\$app.csproj"
    [xml]$xml = Get-Content -LiteralPath $project -Encoding UTF8 -Raw
    if ($xml.SelectSingleNode('//Import|//Reference|//ProjectReference|//PackageReference|//Target|//Content') -or
        $xml.SelectNodes('//Compile').Count -ne 1 -or $xml.Project.ItemGroup.Compile.Include -ne '../Rightpad.Face.Manager/LocalWorker.cs') {
        throw 'Unexpected camera project dependency'
    }
    Invoke-Recorded 'dotnet' @('build',$project,'-c',$Configuration,'-m:1',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-warnaserror') 'camera-build.log'
    $assets = Get-Content -LiteralPath (Join-Path $build "$app\obj\$Configuration\project.assets.json") -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($assets.libraries.PSObject.Properties.Name) { throw 'External dependencies in camera build' }

    # The inbox .NET Framework projection can use Windows' local WinRT metadata without NuGet.
    $sdk = Join-Path $env:DOTNET_ROOT 'sdk\10.0.404\Roslyn\bincore\csc.dll'
    $fx = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
    $metadata = Join-Path $env:SystemRoot 'System32\WinMetadata'
    $refs = foreach ($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {
        "/r:$fx\$lib.dll"
    }
    $refs += foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') { "/r:$metadata\Windows.$lib.winmd" }
    $source = Join-Path $repo 'tools\Rightpad.Face.Camera\TinyVideo.cs'
    Invoke-Recorded 'dotnet' (@($sdk,'/nologo','/noconfig','/nostdlib+','/optimize+','/warnaserror+','/platform:x64',
        '/target:exe',"/out:$worker")+$refs+@($source)) 'camera-worker-build.log'
    $files = @(Get-ChildItem -LiteralPath $output -File -Recurse)
    if ($files.Count -ne 5 -or ($files | Where-Object { $_.Name -notin @('TinyVideo.exe',"$app.dll","$app.pdb","$app.deps.json","$app.runtimeconfig.json") })) {
        throw 'Unexpected camera output'
    }
    $sources = @($source,$project,(Join-Path $repo 'windows\Rightpad.Face.Manager\LocalWorker.cs')) + @(Get-ChildItem -LiteralPath (Split-Path $project) -Filter '*.cs' -File | ForEach-Object {$_.FullName})
    Get-FileHash -LiteralPath ($files.FullName+$sources) | ConvertTo-Json | Set-Content -LiteralPath $manifest -Encoding UTF8
} elseif (!(Test-Path -LiteralPath $checked) -or (Get-Content -LiteralPath $checked -Tail 1 -Encoding UTF8) -ne 'PASS offline') {
    throw 'Run TestFaceCamera with this task first'
}
$hashes = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
function Assert-CameraInventory {
    if ($program -notin $hashes.Path -or $worker -notin $hashes.Path) { throw 'Candidate not found' }
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Camera inventory changed: $($item.Path)" }
    }
}
Assert-CameraInventory
$operation = switch ($Mode) { 'TestFaceCamera' { 'offline' } 'ProbeFaceCamera' { 'probe' } 'ViewFaceCamera' { 'view' } 'ViewFaceAlignment' { 'align' } }
$log = "camera-$operation.log"
if (Test-Path -LiteralPath (Join-Path $evidence $log)) { throw 'Existing evidence, choose a new task' }
try { Invoke-Recorded 'dotnet' @($program,$operation) $log }
finally { Assert-CameraInventory }
