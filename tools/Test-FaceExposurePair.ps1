# Isolated synthetic inputs only. No capture, model, camera control or real submission.
param([Parameter(Mandatory)][string]$Task)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
. (Join-Path $PSScriptRoot 'ExposurePairSummary.ps1')
$root=Get-RightpadArtifactRoot
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or $Task -cnotmatch '\A20261227-face-aepair-r[1-9][0-9]*\z') {
    throw 'Use the dedicated exposure pair task'
}
$folder="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'Use a fresh task'}
$development=Join-Path $PSScriptRoot 'Invoke-Development.ps1'
$windows="$RightpadSourceRoot\windows"
$name='Rightpad.Face.ExposurePair'
$src="$windows\$name"
$project="$src\$name.csproj"
$sdk="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404"
$dotnet="$sdk\dotnet.exe"
[xml]$spec=Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($spec.SelectSingleNode('//PackageReference|//Import|//ProjectReference|//Reference|//Target|//UsingTask') -or
    $spec.InnerText -match 'WINRT_BRIDGE|PROJECTION_FIXTURE') {throw 'Unexpected dependency'}
$links=foreach ($item in $spec.SelectNodes('//Compile[@Include]')) {
    if ($item.Include -cnotmatch '^\.\./Rightpad\.Face\.(ExposureStudy|JointStudy|LightStudy|Natural)/(ExposureReader|Bridge|Readings|RateStudy|Measurements|EyeMeasure|LightMeter|Baseline|TailMotion|Signals|Eyes|Missing|JointStudy|Pattern)\.cs$') {
        throw 'Unexpected link'
    }
    [IO.Path]::GetFullPath("$src\$($item.Include)")
}
$baseline=Get-Content -LiteralPath "$root\test-results\20261227-face-nightshare-r2\evidence\watch-inputs.json" -Raw | ConvertFrom-Json
foreach ($path in @($links)+@($dotnet)) {
    $item=@($baseline | Where-Object Path -eq $path)
    if ($item.Count -ne 1 -or (Get-FileHash -LiteralPath $path).Hash -ne $item[0].Hash) {throw "Unexpected baseline $path"}
}
$sources=@($PSCommandPath,$project,$dotnet,$development,"$PSScriptRoot\ExposurePairSummary.ps1",
    "$PSScriptRoot\ArtifactPaths.ps1","$RightpadSourceRoot\Directory.Build.props","$RightpadSourceRoot\global.json",
    "$RightpadSourceRoot\artifact-root.txt")+$links+@(Get-ChildItem -LiteralPath $src -File | Select-Object -ExpandProperty FullName)
$hashes=Get-FileHash -LiteralPath ($sources | Sort-Object -Unique)
$created=& $development -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Unexpected task directory'}
$evidence="$folder\evidence"
$feed=New-RightpadDirectory "$evidence\empty-feed"
$scratch=New-RightpadDirectory "$folder\scratch"
$patterns=New-RightpadDirectory "$evidence\patterns"
$hashes | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding UTF8

function Invoke-ExposurePairTool([string]$Exe,[string[]]$Parameters,[string]$Log) {
    & $Exe @Parameters 2>&1 | Tee-Object -FilePath "$evidence\$Log"
    if ($LASTEXITCODE -ne 0) {throw "Failure in $Log ($LASTEXITCODE)"}
}
$localEnv=@{
    'TEMP'=$scratch;'TMP'=$scratch;'DOTNET_CLI_HOME'=$scratch;'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1';'DOTNET_NOLOGO'='1';'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false';'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='1';'MSBUILDDISABLENODEREUSE'='1'
}
$saved=@{}
Push-Location -LiteralPath $RightpadSourceRoot
try {
    foreach ($key in $localEnv.Keys) {
        $saved[$key]=[Environment]::GetEnvironmentVariable($key,'Process')
        [Environment]::SetEnvironmentVariable($key,$localEnv[$key],'Process')
    }
    Invoke-ExposurePairTool $dotnet @('build',$project,'-c','Release','-m:1','-warnaserror',
        "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
        '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false') 'build.log'
    $bin="$build\$name\bin\Release\net10.0-windows"
    $main="$bin\$name.dll"
    $compiled=@(Get-ChildItem -LiteralPath $bin -File -Recurse)
    if ($compiled.Count -ne 4 -or ($compiled | Where-Object Name -cnotmatch '^Rightpad\.Face\.ExposurePair\.(dll|pdb|deps\.json|runtimeconfig\.json)$')) {
        throw 'Unexpected runtime content'
    }
    Invoke-ExposurePairTool $dotnet @($main,'--fixture',$patterns) 'checks.log'
    $log=Get-Content -LiteralPath "$evidence\checks.log" -Encoding UTF8
    if ($log.Count -ne 5 -or $log[-1] -cne 'PASS isolated exposure pair' -or
        (Get-ChildItem -LiteralPath $patterns -File).Count -ne 10) {throw 'Incomplete verification'}
    foreach ($png in 'home','running','Lift','Dim','Glare','Lost','Equal','counts-Lift','counts-Lost','counts-Equal') {
        if (!(Get-Item -LiteralPath "$patterns\$png.png").Length) {throw "Missing demo view $png"}
    }
    # The child owns only an in-memory device. No live controller is linked.
    foreach($case in 'ok','disconnect','deadline') {
        $psi=[Diagnostics.ProcessStartInfo]::new()
        $psi.FileName=$dotnet
        $psi.Arguments='"'+$main+'" --virtual-guard'
        $psi.UseShellExecute=$false
        $psi.CreateNoWindow=$true
        $psi.RedirectStandardInput=$true
        $psi.RedirectStandardOutput=$true
        $child=[Diagnostics.Process]::Start($psi)
        try {
            $ready=$child.StandardOutput.ReadLineAsync()
            if (!$ready.Wait(7000) -or $ready.Result -cne 'ARMED') {throw 'Guard not armed'}
            $child.StandardInput.WriteLine('switch')
            $changed=$child.StandardOutput.ReadLineAsync()
            if (!$changed.Wait(5000) -or $changed.Result -cne 'SWITCHED') {throw 'Switch not acknowledged'}
            if ($case -eq 'ok') {$child.StandardInput.WriteLine('finish')}
            if ($case -eq 'disconnect') {$child.StandardInput.Close()}
            if (!$child.WaitForExit(7000) -or $child.ExitCode -ne 0 -or
                $child.StandardOutput.ReadToEnd().Trim() -cne "RESTORED $case") {throw "No restoration for $case"}
            "PASS virtual guard $case" | Tee-Object -FilePath "$evidence\guard.log" -Append
        } finally {
            if (!$child.HasExited) {$child.StandardInput.Close(); [void]$child.WaitForExit(7500)}
            $child.Dispose()
        }
    }
    foreach ($choice in 'full','lost','skip') {
        $lines=@(& $dotnet $main --summary-fixture $choice)
        if ($LASTEXITCODE -ne 0) {throw 'Summary fixture exit'}
        if ($choice -ceq 'skip') {
            if ($lines.Count -ne 0) {throw 'Unexpected declined summary'}
            continue
        }
        $approved=Complete-ExposurePairSummary $lines $true $true
        if (!$approved -or $approved -cne $lines[0] -or
            ($choice -ceq 'lost') -ne $approved.Contains('eyes=insufficient') -or
            (Complete-ExposurePairSummary $lines $false $true) -or
            (Complete-ExposurePairSummary $lines $true $false) -or
            (Complete-ExposurePairSummary ($lines+$lines) $true $true)) {
            throw 'Unexpected summary acceptance'
        }
        $bad=@(($approved+' external'),($approved.Replace(' | manual ',' | auto ')),
            ($approved.Replace('fps=60','fps=30')),($approved -creplace 'band=[0-9/]+','band=117/117/0'),
            ($approved -creplace 'coverage=[0-9.]+','coverage=120'),($approved -creplace 'paired=[0-9]+','paired=999'))
        foreach ($variant in $bad) {
            if (Test-ExposurePairSummary $variant) {throw 'Unexpected malformed summary'}
        }
        $lines=$approved=$bad=$variant=$null
    }
    "PASS synthetic summary, missing eyes, refusal, exit, restoration, duplicate and malformed lines" |
        Tee-Object -FilePath "$evidence\summary.log"
    $demo="$folder\candidate\Exposure-Pair-Demo.cmd"
    @('@echo off','set DOTNET_CLI_TELEMETRY_OPTOUT=1','set DOTNET_NOLOGO=1',
        ('"'+$dotnet+'" "'+$main+'" --demo')) | Set-Content -LiteralPath $demo -Encoding ASCII
    if (Select-String -LiteralPath "$evidence\checks.log","$evidence\guard.log","$evidence\summary.log" -SimpleMatch 'AE_PAIR_SIM_V1') {
        throw 'Unexpected summary in technical output'
    }
    $outputs=@($demo)+$compiled.FullName+@(Get-ChildItem -LiteralPath $patterns -File | Select-Object -ExpandProperty FullName)
    Get-FileHash -LiteralPath $outputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\outputs.json" -Encoding UTF8
    Write-Output "PASS offline only. $evidence"
} catch {
    $_ | Out-String | Set-Content -LiteralPath "$evidence\failure.txt" -Encoding UTF8
    throw
} finally {
    Pop-Location
    foreach ($key in $saved.Keys) {[Environment]::SetEnvironmentVariable($key,$saved[$key],'Process')}
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -cne $item.Hash) {throw "Changed input $($item.Path)"}
    }
}
