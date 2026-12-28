# No observer/runtime preparation. Historical numeric inputs require a separate action.
param([switch]$Review, [switch]$Personal, [switch]$Reliability, [switch]$Unprompted, [switch]$Coverage, [switch]$Diagnostics, [switch]$Strategies, [switch]$ProfileStudy)
if ($ProfileStudy -and !$Strategies) { throw 'Lid profile requires synthetic strategy checks' }
if ($Strategies -and !$Diagnostics) { throw 'Strategies requires diagnostic checks' }
if ($Diagnostics -and !$Coverage) { throw 'Diagnostics requires synthetic coverage checks' }
if ($Coverage -and !$Unprompted) { throw 'Coverage requires synthetic regression' }
$ErrorActionPreference = 'Stop'
if ($Review -and ($Personal -or $Reliability -or $Unprompted)) { throw 'Synthetic comparison cannot review historical evidence.' }
$app = 'Rightpad.Face.EyeStudy'
$project = Join-Path $repo "windows\$app\$app.csproj"
$build = Join-Path $root "builds\windows\$Task\$app"
$output = Join-Path $build "bin\$Configuration\net10.0"
$program = Join-Path $output "$app.dll"
if ((Test-Path -LiteralPath $build) -or (Get-ChildItem -LiteralPath $evidence -Force)) {
    throw 'Use a fresh study task.'
}
[xml]$spec = Get-Content -LiteralPath $project -Raw -Encoding UTF8
if ($spec.Project.Sdk -ne 'Microsoft.NET.Sdk' -or $spec.SelectSingleNode('//ItemGroup|//Import|//Target')) {
    throw 'Unexpected study dependency'
}
$feed = New-RightpadDirectory (Join-Path $evidence 'empty-feed')
$sources = @($project,$PSCommandPath,(Join-Path $PSScriptRoot 'Invoke-Development.ps1'),
    (Join-Path $repo 'Directory.Build.props'),(Join-Path $repo 'Directory.Build.targets')) +
    @(Get-ChildItem -LiteralPath (Split-Path $project) -Filter '*.cs' -File -Recurse | ForEach-Object { $_.FullName })
$inputs = Get-FileHash -LiteralPath $sources
Invoke-Recorded 'dotnet' @('build',$project,'-c',$Configuration,'-m:1',
    "-p:RightpadArtifactsRoot=$root","-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",
    '-p:NuGetAudit=false','-p:UseSharedCompilation=false','-warnaserror') 'study-build.log'
$assets = Get-Content -LiteralPath (Join-Path $build "obj\$Configuration\project.assets.json") -Raw -Encoding UTF8 | ConvertFrom-Json
$files = @(Get-ChildItem -LiteralPath $output -File -Recurse)
if ($assets.libraries.PSObject.Properties.Name -or $files.Count -ne 4 -or
    ($files | Where-Object { $_.Name -notin @("$app.dll","$app.pdb","$app.deps.json","$app.runtimeconfig.json") })) {
    throw 'Expected framework-only study'
}
$hashes = @($inputs) + @(Get-FileHash -LiteralPath $files.FullName)
$hashes | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $evidence 'study-files.json') -Encoding UTF8
function Assert-StudyFiles {
    foreach ($item in $hashes) {
        if ((Get-FileHash -LiteralPath $item.Path).Hash -ne $item.Hash) { throw "Changed file $($item.Path)" }
    }
}
Assert-StudyFiles
Invoke-Recorded 'dotnet' @($program) 'study-offline.log'
Assert-StudyFiles
if ((Get-Content -LiteralPath (Join-Path $evidence 'study-offline.log') -Tail 1) -ne 'PASS offline') {
    throw 'Study incomplete'
}
if ($Personal -or $Reliability -or $Unprompted) {
    Invoke-Recorded 'dotnet' @($program,'--personal') 'study-personal.log'
    Assert-StudyFiles
    $log = Get-Content -LiteralPath (Join-Path $evidence 'study-personal.log')
    if ($log[-1] -ne 'PASS personal') { throw 'Synthetic comparison incomplete' }
    function Export-PersonalStudyTable([string]$Tag, [string]$Total, [string]$FileName) {
        $table = @($log -cmatch "^$Tag," | ForEach-Object { $_.Substring($Tag.Length + 1) })
        if ($table.Count -lt 2 -or $log -cnotcontains "$Total $($table.Count - 1)") { throw "Incomplete $FileName" }
        $table | Set-Content -LiteralPath (Join-Path $evidence $FileName) -Encoding UTF8
    }
    Export-PersonalStudyTable 'EVENT' 'ROWS' 'personal-events.csv'
    Export-PersonalStudyTable 'FRAME' 'FRAMES' 'personal-timeline.csv'
    Export-PersonalStudyTable 'PAIR' 'PAIRS' 'personal-prefixes.csv'
    if ($Reliability -or $Unprompted) {
        Invoke-Recorded 'dotnet' @($program,'--reliability') 'study-reliability.log'
        Assert-StudyFiles
        $log = Get-Content -LiteralPath (Join-Path $evidence 'study-reliability.log')
        if ($log[-1] -ne 'PASS reliability') { throw 'Reliability study incomplete' }
        Export-PersonalStudyTable 'TRIAL' 'TRIALS' 'reliability-events.csv'
        Export-PersonalStudyTable 'GROUP' 'GROUPS' 'reliability-groups.csv'
        Export-PersonalStudyTable 'TRACE' 'TRACES' 'reliability-examples.csv'
    }
    if ($Unprompted) {
        Invoke-Recorded 'dotnet' @($program,'--unprompted') 'study-unprompted.log'
        Assert-StudyFiles
        $log = Get-Content -LiteralPath (Join-Path $evidence 'study-unprompted.log')
        if ($log[-1] -ne 'PASS unprompted') { throw 'Unprompted study incomplete' }
        Export-PersonalStudyTable 'SESSION' 'SESSIONS' 'unprompted-sessions.csv'
        Export-PersonalStudyTable 'CHANGE' 'CHANGES' 'unprompted-changes.csv'
        Export-PersonalStudyTable 'METHOD' 'METHODS' 'unprompted-methods.csv'
        if ($Coverage) {
            Invoke-Recorded 'dotnet' @($program,'--early-coverage') 'study-coverage.log'
            Assert-StudyFiles
            $log = Get-Content -LiteralPath (Join-Path $evidence 'study-coverage.log')
            if ($log[-1] -ne 'PASS early coverage') { throw 'Early coverage incomplete' }
            Export-PersonalStudyTable 'CASE' 'CASES' 'coverage-cases.csv'
            Export-PersonalStudyTable 'BUDGET' 'BUDGETS' 'coverage-budgets.csv'
            if ($Diagnostics) {
                Invoke-Recorded 'dotnet' @($program,'--early-diagnostics') 'study-diagnostics.log'
                Assert-StudyFiles
                $log = Get-Content -LiteralPath (Join-Path $evidence 'study-diagnostics.log')
                if ($log[-1] -ne 'PASS early diagnostics') { throw 'Early diagnostics incomplete' }
                Export-PersonalStudyTable 'REASON' 'REASONS' 'early-reasons.csv'
                Export-PersonalStudyTable 'ORDER' 'ORDERS' 'early-orders.csv'
                if ($Strategies) {
                    Invoke-Recorded 'dotnet' @($program,'--early-strategies') 'study-strategies.log'
                    Assert-StudyFiles
                    $log = Get-Content -LiteralPath (Join-Path $evidence 'study-strategies.log')
                    if ($log[-1] -ne 'PASS early strategies') { throw 'Strategy comparison incomplete' }
                    Export-PersonalStudyTable 'POLICY' 'POLICIES' 'strategy-groups.csv'
                    Export-PersonalStudyTable 'DELTA' 'DELTAS' 'strategy-paired.csv'
                    Export-PersonalStudyTable 'REF' 'REFS' 'strategy-reference.csv'
                    if ($ProfileStudy) {
                        Invoke-Recorded 'dotnet' @($program,'--lid-profile') 'study-profile.log'
                        Assert-StudyFiles
                        $log = Get-Content -LiteralPath (Join-Path $evidence 'study-profile.log')
                        if ($log[-1] -ne 'PASS lid profile') { throw 'Incomplete lid profile' }
                        Export-PersonalStudyTable 'PROFILE' 'PROFILES' 'profile-groups.csv'
                        Export-PersonalStudyTable 'LIMIT' 'LIMITS' 'profile-stops.csv'
                    }
                }
            }
        }
    }
}
if ($Review) {
    Invoke-Recorded 'dotnet' @($program,'--evidence',$root) 'study-evidence.log'
    Assert-StudyFiles
    if ((Get-Content -LiteralPath (Join-Path $evidence 'study-evidence.log') -Tail 1) -ne 'PASS evidence') {
        throw 'Evidence review incomplete'
    }
}
Write-Output "PASS offline study $($hashes.Count) files verified. $evidence"
