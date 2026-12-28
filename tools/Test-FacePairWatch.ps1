# By default, run just the wire and offscreen fixtures. Explicit preparation
# adds the official worker with generated bars and stages a verified package.
# Neither mode starts the camera executable or enters the observation window.
param([Parameter(Mandatory)][string]$Task,[switch]$PrepareObservation)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root = Get-RightpadArtifactRoot
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or
    $Task -cnotmatch '\A20261227-face-pairnight-r[1-9][0-9]*\z') {
    throw 'Use the dedicated local PairWatch task'
}
function Assert-PairWatchUnused {
    foreach ($name in '20261226-face-nightwatch-used','20261227-face-pairwatch-used') {
        $old=Get-Item -LiteralPath "$root\test-results\$name" -Force
        if ($old -isnot [IO.FileInfo] -or $old.Length -ne 0 -or
            ($old.Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Expected consumed previous package' }
    }
    if (Test-Path -LiteralPath "$root\test-results\20261227-face-pairnight-used") {
        throw 'Single observation already used'
    }
}
Assert-PairWatchUnused
$folder = Join-Path $root "test-results\$Task"
$build = Join-Path $root "builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) { throw 'Fresh task required' }
$development = Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$sdk = Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
$dotnet = Join-Path $sdk 'dotnet.exe'
$compiler = Join-Path $sdk 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$windows = Join-Path $RightpadSourceRoot 'windows'
$watch = 'Rightpad.Face.PairWatch'
$natural = 'Rightpad.Face.Natural'
$project = "$windows\$watch\$watch.csproj"
$camera = Join-Path $PSScriptRoot 'Rightpad.Face.Camera'
$adapter = "$camera\TinyVideo.cs"
$wireTest = "$camera\NightWireCheck.cs"
$exposure = "$windows\Rightpad.Face.ExposureStudy"
$wireSources = @("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs")
$fx = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319'
$metadata = Join-Path $env:SystemRoot 'System32\WinMetadata'
$basicRefs = foreach ($lib in 'mscorlib','System','System.Core','System.Runtime') { "$fx\$lib.dll" }
$winrtRefs = @("$fx\System.Runtime.InteropServices.WindowsRuntime.dll","$fx\System.Threading.Tasks.dll")
$winrtRefs += foreach ($lib in 'Foundation','Devices','Media','Graphics','Storage') { "$metadata\Windows.$lib.winmd" }

function Get-PairWatchSources {
    foreach ($name in $watch,$natural) {
        $src = Join-Path $windows $name
        [xml]$spec = Get-Content -LiteralPath "$src\$name.csproj" -Raw -Encoding UTF8
        $references = $spec.SelectNodes('//ProjectReference')
        if ($spec.Project.Sdk -cne 'Microsoft.NET.Sdk' -or
            $spec.Project.PropertyGroup.TargetFramework -cne 'net10.0-windows' -or
            $spec.Project.PropertyGroup.UseAppHost -ne 'false' -or
            $spec.SelectSingleNode('//PackageReference|//Import|//Reference|//Target|//UsingTask|//Content') -or
            $spec.InnerText -match 'WINRT_BRIDGE|PROJECTION_FIXTURE') {
            throw "Unexpected project settings in $name"
        }
        if ($name -eq $watch) {
            if ($references.Count -ne 1 -or $references[0].Include -cne "../$natural/$natural.csproj" -or
                $references[0].Aliases -cne 'capture') { throw 'Expected only the Natural capture alias' }
            $allowed = '\A\.\./Rightpad\.Face\.(ExposurePair|JointStudy|ExposureStudy|LightStudy|Natural)/[A-Za-z0-9_]+\.cs\z'
        } else {
            if ($references.Count) { throw 'Unexpected Natural project reference' }
            $allowed = '\A\.\./Rightpad\.Face\.(Camera|Manager|EyeStudy)/[A-Za-z0-9_]+\.cs\z'
        }
        foreach ($link in $spec.SelectNodes('//Compile')) {
            if ($link.Include -cnotmatch $allowed) { throw "Unexpected source link in $name" }
            $sourceFile = Get-Item -LiteralPath ([IO.Path]::GetFullPath((Join-Path $src $link.Include))) -Force
            if ($sourceFile.PSIsContainer -or ($sourceFile.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw 'Unexpected source link target'
            }
            $sourceFile.FullName
        }
        foreach ($item in Get-ChildItem -LiteralPath $src -Force) {
            if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
                ($item.Name -cne "$name.csproj" -and $item.Extension -cnotin '.cs','.xaml')) {
                throw "Unexpected source item in $name"
            }
            $item.FullName
        }
    }
}
$sources = @(Get-PairWatchSources | Sort-Object -Unique)
$summaryTool=Join-Path $PSScriptRoot 'PairWatchSummary.ps1'
$startTool=Join-Path $PSScriptRoot 'Start-FacePairWatch.ps1'
$inputs = @($PSCommandPath,$development,$dotnet,$compiler,$adapter,$wireTest,$summaryTool,$startTool,
    (Join-Path $PSScriptRoot 'Invoke-PairWatchGuard.ps1'),
    (Join-Path $PSScriptRoot 'Rightpad.Face.Worker\natural.py'),
    (Join-Path $PSScriptRoot 'ArtifactPaths.ps1'),(Join-Path $RightpadSourceRoot 'global.json'),
    (Join-Path $RightpadSourceRoot 'Directory.Build.props'),(Join-Path $RightpadSourceRoot 'artifact-root.txt')) +
    $wireSources + $basicRefs + $winrtRefs + $sources
$hashes = @(Get-FileHash -LiteralPath ($inputs | Sort-Object -Unique) -Algorithm SHA256)
if ($PrepareObservation) {
    $stage = Join-Path $PSScriptRoot 'Prepare-FacePairWatch.ps1'
    $modelTool = Join-Path $PSScriptRoot 'Test-FaceModel.ps1'
    $hashes += @(Get-FileHash -LiteralPath @($stage,$modelTool))
}
. $summaryTool
foreach ($script in $startTool,$summaryTool,(Join-Path $PSScriptRoot 'Prepare-FacePairWatch.ps1')) {
    $tokens=$null
    $errors=$null
    $null=[System.Management.Automation.Language.Parser]::ParseFile($script,[ref]$tokens,[ref]$errors)
    if ($errors.Count) { throw 'Invalid launcher script' }
}
function Assert-PairWatchInventory {
    Assert-PairWatchUnused
    if (Compare-Object $sources @(Get-PairWatchSources | Sort-Object -Unique) -CaseSensitive) {
        throw 'PairWatch source set changed'
    }
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}

$created = & $development -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Unexpected task directory' }
$evidence = Join-Path $folder 'evidence'
$feed = New-RightpadDirectory "$evidence\empty-feed"
$patterns = New-RightpadDirectory "$evidence\patterns"
$scratch = New-RightpadDirectory "$folder\scratch"
$captureDir = New-RightpadDirectory "$build\NightCapture"
$testDir = New-RightpadDirectory "$build\NightWireTest"
$tiny = "$captureDir\TinyVideo.exe"
$single = "$captureDir\JointCompileOnly.exe"
$standard = "$captureDir\StandardCompileOnly.exe"
$fixture = "$testDir\NightWireCheck.exe"
$bin = "$build\$watch\bin\Release\net10.0-windows"
$naturalBin = "$build\$natural\bin\Release\net10.0-windows"
$hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\watch-inputs.json" -Encoding UTF8
function Invoke-PairWatchDotNet([string]$Log,[string[]]$Arguments) {
    & $dotnet @Arguments 2>&1 | Tee-Object -FilePath (Join-Path $evidence $Log)
    if ($LASTEXITCODE -ne 0) { throw "$Log failed with exit code $LASTEXITCODE" }
}
function Get-PairWatchOutput {
    foreach ($dir in $bin,$naturalBin,$captureDir,$testDir) {
        foreach ($file in Get-ChildItem -LiteralPath $dir -Force) {
            if ($file.PSIsContainer -or !$file.Length -or ($file.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
                throw "Unexpected output $($file.Name)"
            }
            if ($dir -in $bin,$naturalBin) {
                if ($file.Name -cnotmatch '\ARightpad\.Face\.(PairWatch|Natural)\.(dll|pdb|deps\.json|runtimeconfig\.json)\z' -or
                    ($dir -eq $naturalBin -and $file.Name -cnotlike "$natural.*")) { throw 'Unexpected managed output' }
            } elseif ($file.FullName -cnotin $tiny,$single,$standard,$fixture) { throw 'Unexpected Framework output' }
            $file.FullName
        }
    }
}
$saved = @{}
$localEnv = @{
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='1'; 'MSBUILDDISABLENODEREUSE'='1'
}
Push-Location -LiteralPath $RightpadSourceRoot
try {
    foreach ($key in $localEnv.Keys) {
        $saved[$key] = [Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    $version = & $dotnet --version
    if ($LASTEXITCODE -ne 0 -or $version -cne '10.0.404') { throw 'Expected SDK 10.0.404' }
    Assert-PairWatchInventory
    $common = @($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
        '/warnaserror+','/platform:x64','/target:exe') + @($basicRefs | ForEach-Object { "/r:$_" })
    # The real adapter is compile-only. The wire test has no TinyVideo source or WinRT references.
    Invoke-PairWatchDotNet 'capture-build.log' ($common + @('/define:JOINT_WATCH,NIGHT_WATCH,WINRT_BRIDGE',
        '/main:TinyVideo',"/out:$tiny") + @($winrtRefs | ForEach-Object { "/r:$_" }) + $wireSources + @($adapter))
    Invoke-PairWatchDotNet 'joint-compile.log' ($common + @('/define:JOINT_WATCH,WINRT_BRIDGE',
        '/main:TinyVideo',"/out:$single") + @($winrtRefs | ForEach-Object { "/r:$_" }) + $wireSources + @($adapter))
    Invoke-PairWatchDotNet 'standard-compile.log' ($common + @('/main:TinyVideo',"/out:$standard") +
        @($winrtRefs | ForEach-Object { "/r:$_" }) + @($adapter))
    Invoke-PairWatchDotNet 'wire-build.log' ($common + @('/define:JOINT_WATCH,NIGHT_WATCH','/main:NightWireCheck',
        "/out:$fixture") + $wireSources + @($wireTest))
    Invoke-PairWatchDotNet 'watch-build.log' @('build',$project,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false')
    $outputs = @(Get-PairWatchOutput)
    foreach ($required in $tiny,$single,$standard,$fixture,"$bin\$natural.dll","$bin\$watch.dll","$bin\$watch.pdb",
        "$bin\$watch.deps.json","$bin\$watch.runtimeconfig.json","$naturalBin\$natural.dll") {
        if ($required -cnotin $outputs) { throw "Missing output $required" }
    }
    if ((Get-FileHash -LiteralPath "$bin\$natural.dll").Hash -ne
        (Get-FileHash -LiteralPath "$naturalBin\$natural.dll").Hash) { throw 'Natural assembly mismatch' }
    $hashes += @(Get-FileHash -LiteralPath $outputs)
    $hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\watch-files.json" -Encoding UTF8
    Assert-PairWatchInventory
    Set-Location -LiteralPath $evidence
    try {
        $wire = @(& $fixture 2>&1)
        if ($LASTEXITCODE -ne 0 -or $wire.Count -ne 2 -or
            $wire[0] -cnotmatch '\A[A-Za-z0-9+/]{684}\z' -or
            $wire[1] -cne 'PASS night wire generated only') { throw 'Wire fixture failed' }
        $wire[1] | Tee-Object -FilePath "$evidence\wire-check.log"
        $proof = @(Get-Content -LiteralPath "$evidence\wire-check.log" -Encoding UTF8)
        if ($proof.Count -ne 1 -or $proof[0] -cne 'PASS night wire generated only') { throw 'Incomplete wire test' }
        Assert-PairWatchInventory
        if (Get-ChildItem -LiteralPath $patterns -Force) { throw 'Expected empty pattern directory' }
        # Exercise the same handoff parser the launcher uses. Keep even the two
        # synthetic payloads out of watch-check.log, and never run --once here.
        $summaries=[Collections.Generic.List[string]]::new()
        & $dotnet "$bin\$watch.dll" --fixture $patterns $wire[0] 2>&1 | ForEach-Object {
            if ("$_".StartsWith('AE_PAIR',[StringComparison]::Ordinal)) {
                $summaries.Add("$_")
            } else { $_ }
        } | Tee-Object -FilePath "$evidence\watch-check.log"
        if ($LASTEXITCODE -ne 0 -or $summaries.Count -ne 2) { throw 'Generated consent checks failed' }
        foreach ($sample in $summaries) {
            $pending=@{}
            if ((Receive-PairWatchSummary $pending 'PASS Night released complete') -or
                !(Receive-PairWatchSummary $pending $sample) -or
                (Complete-PairWatchSummary $pending 'Complete') -cne $sample -or $pending.Count) {
                throw 'Generated handoff validation failed'
            }
            foreach ($status in 'Stopped','Failed') {
                $null=Receive-PairWatchSummary $pending $sample
                if (Complete-PairWatchSummary $pending $status) { throw 'Sent incomplete result' }
            }
            foreach ($bad in $sample,($sample+' extra'),$sample.Replace('fps=60','fps=50'),'JOINT stage=Preview') {
                $null=Receive-PairWatchSummary $pending $sample
                $null=Receive-PairWatchSummary $pending $bad
                if (Complete-PairWatchSummary $pending 'Complete') { throw 'Sent repeated result' }
            }
            foreach ($bad in ($sample+' extra'),$sample.Replace('fps=60','fps=50'),$sample.Replace('iso=','raw=')) {
                if (Test-PairWatchSummary $bad) { throw 'Accepted unexpected summary field' }
            }
        }
        $summaries.Clear()
        'PASS explicit one-click consent, declined, expired, missing data, ordering, failure and duplicate checks' |
            Tee-Object -FilePath "$evidence\summary-check.log"
    } finally {
        Assert-PairWatchInventory
        if (Compare-Object $outputs @(Get-PairWatchOutput) -CaseSensitive) { throw 'Output set changed' }
    }
    $log = @(Get-Content -LiteralPath "$evidence\watch-check.log" -Encoding UTF8)
    if ($log[-1] -cne 'PASS pair watch fixtures' -or ($log -match '^(READY|MODEL|MODEL_EXIT|FAIL|LOCAL) ') -or
        (Get-ChildItem -LiteralPath "$folder\candidate" -Force)) { throw 'Incomplete offline watch evidence' }
    $views = @('home.png','preview.png','timing.png','switching.png','result.png','stopped.png','detail.png')
    $items = @(Get-ChildItem -LiteralPath $patterns -Force)
    if ($items.Count -ne $views.Count+1 -or (Compare-Object ($views + 'guard-test') $items.Name -CaseSensitive) -or
        ($items | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint })) {
        throw 'Unexpected PairWatch evidence set'
    }
    $guard = "$patterns\guard-test"
    if (!(Test-Path -LiteralPath $guard -PathType Container)) { throw 'Missing simulated guard' }
    $markers = @(Get-ChildItem -LiteralPath $guard -Force)
    if ($markers.Count -ne 2 -or ($markers | Where-Object {
        $_.PSIsContainer -or $_.Length -ne 0 -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint)
    })) { throw 'Expected two empty simulated markers' }
    $images = @($items | Where-Object { $_.Name -cin $views })
    foreach ($image in $images) {
        if ($image.PSIsContainer -or $image.Length -lt 24 -or
            [BitConverter]::ToString([IO.File]::ReadAllBytes($image.FullName),0,8) -cne '89-50-4E-47-0D-0A-1A-0A') {
            throw "Invalid generated PNG $($image.Name)"
        }
    }
    Get-FileHash -LiteralPath $images.FullName | ConvertTo-Json |
        Set-Content -LiteralPath "$evidence\generated-files.json" -Encoding UTF8
    Write-Output "PASS $($hashes.Count) files verified, seven generated views, capture compile only. $evidence"
    if ($PrepareObservation) {
        Assert-PairWatchInventory
        & $stage
        Assert-PairWatchInventory
    }
}
catch {
    $_ | Out-String | Set-Content -LiteralPath "$evidence\failure.txt" -Encoding UTF8
    throw
}
finally {
    Pop-Location
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key,$saved[$key],'Process') }
}
