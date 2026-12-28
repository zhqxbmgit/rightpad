# Isolated synthetic runner. No interactive package or launch branch.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^20261228-face-load-r[1-9][0-9]*$')][string]$Task,
    [ValidateSet('Check','Short','All','Memory','Auto','Pixels','Restart')][string]$Suite='All'
)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
Assert-RightpadPathSegment $Task
$repo=$RightpadSourceRoot
if ($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $PSVersionTable.PSVersion.Major -lt 7) {
    throw 'Local PowerShell 7 and isolated artifact root required'
}
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) { throw 'New task required' }
$name='Rightpad.Face.LoadStudy'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$drawn="$results\20261227-face-binocular-r10\candidate"
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$feed,$drawn) { Assert-GuidedPath $path }
$pinned=[ordered]@{
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    $worker='C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB'
    "$drawn\synthetic.onnx"='2B203C530557AE716DB08C1E4782A8A626904E61229BE9B29580CF22B543B427'
    "$drawn\model.json"='727C46FDD9D578CBA58C9935F1D172A01F6EBB1993D4A89C936874E2C3743AA0'
    "$feed\microsoft.ml.onnxruntime.1.32.0.nupkg"='A9150BC2992CBBB6722070DA9910E1FFA989A8BFC67BDD5BB8E745CA755641DB'
    "$feed\microsoft.ml.onnxruntime.managed.1.32.0.nupkg"='7A353AAE8873BCD621BA959F23DED579C9B116A018ECA7AF6242D05EE3A4E753'
    "$feed\system.memory.4.5.5.nupkg"='10F43DA352A29FB2B3188E4EDD4DCF5100194C8B526E4F61FE2E2B5623775A22'
    "$feed\system.numerics.tensors.9.0.0.nupkg"='B750243C36002A62B28B1AC5D3FBC284AD340BA1494CC36ACA110611A0B1F959'
}
foreach ($entry in $pinned.GetEnumerator()) {
    Assert-GuidedPath $entry.Key
    if ((Get-FileHash -LiteralPath $entry.Key).Hash -cne $entry.Value) {throw 'Unexpected fixture or tool'}
}
Assert-GuidedCore
[xml]$projectXml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
$packages=@($projectXml.SelectNodes('//PackageReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $packages[0].Version -cne '[1.32.0]' -or
    $projectXml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//ProjectReference|//Content|//DefineConstants')) {
    throw 'Unexpected build component'
}
$allowed=@{
    Binocular='EyeCrop Contract CpuModel Lamps Patterns Segments'
    Demonstration='FrameBridge Locator EyeAlignment DrawnFace'
    PersonalFit='Signals'
    Natural='UhdSlots'
    Camera='VideoRotation'
    ExposureStudy='Bridge Readings ExposureReader'
    Manager='LocalWorker'
}
$links=foreach ($key in $allowed.Keys) { foreach ($file in $allowed[$key].Split(' ')) {"../Rightpad.Face.$key/$file.cs"} }
$actual=@($projectXml.SelectNodes('//Compile') | ForEach-Object Include)
if (Compare-Object -ReferenceObject $links -DifferenceObject $actual -CaseSensitive) { throw 'Unexpected source links' }
$sourceFiles=@($PSCommandPath,$spec,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\global.json","$repo\Directory.Build.props","$repo\artifact-root.txt")
$sourceFiles+=@($links | ForEach-Object { [IO.Path]::GetFullPath("$project\$_") })
$sourceFiles+=@(Get-ChildItem -LiteralPath $project -File -Filter '*.cs' | ForEach-Object FullName)
$sourceFiles+=@($pinned.Keys)
$inputs=@(Get-FileHash -LiteralPath $sourceFiles)
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'CUDA_VISIBLE_DEVICES'='-1'
    'RIGHTPAD_AUTOFIT_ONCE'=''; 'RIGHTPAD_AUTOFIT_SCOPE'=''; 'RIGHTPAD_TAIL_INSTANCE'=''
    'RIGHTPAD_FIT_ONCE'=''; 'RIGHTPAD_FIT_LIGHTS'=''
}
function Invoke-LoadStudyStep([string]$Step,[string[]]$Arguments,[int]$Expected=0) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($dotnet)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$repo
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    foreach ($key in $envs.Keys) { $info.Environment[$key]=$envs[$key] }
    foreach ($arg in $Arguments) { $info.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $limit=if ($Step -in 'soak','memory') {365000} elseif ($Step -in 'auto','pixels','restart') {180000} else {90000}
        $timeout=!$child.WaitForExit($limit)
        if ($timeout) { $child.Kill(); $child.WaitForExit() }
        $log=$output.GetAwaiter().GetResult()+$errors.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$evidence\$Step.log",$log)
        Write-Output $log
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timeout } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or !$child.HasExited -or $child.ExitCode -ne $Expected) { throw "Failed step $Step" }
        $required=if ($Step -eq 'checks') {2} elseif ($Step -in 'pixels','restart') {6} elseif ($Step -in 'on','locate','soak','memory','auto') {1} else {0}
        if ([regex]::Matches($log,'MODEL_EXIT pid=\d+ ack=True forced=False code=0').Count -ne $required -or
            [regex]::Matches($log,'MODEL pid=\d+ cpu=1 locator=1').Count -ne $required) {
            throw 'No clean locator exit'
        }
    } finally { $child.Dispose() }
}
try {
    Invoke-LoadStudyStep build @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
        '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
    $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
    foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
        [IO.File]::Copy("$bin\$leaf","$check\$leaf",$false)
    }
    foreach ($file in $worker,"$drawn\model.json","$drawn\synthetic.onnx") {
        [IO.File]::Copy($file,(Join-Path $check (Split-Path $file -Leaf)),$false)
    }
    $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    Assert-GuidedInputs $inputs
    $dll="$check\$name.dll"
    Invoke-LoadStudyStep reject @($dll,'--invalid') 64
    Invoke-LoadStudyStep checks @($dll,'--checks')
    if ($Suite -eq 'Pixels') { Invoke-LoadStudyStep pixels @($dll,'--pixels') }
    if ($Suite -eq 'Restart') { Invoke-LoadStudyStep restart @($dll,'--restart') }
    if ($Suite -eq 'Memory') { Invoke-LoadStudyStep memory @($dll,'--memory') }
    if ($Suite -eq 'Auto') { Invoke-LoadStudyStep auto @($dll,'--auto') }
    if ($Suite -in 'Short','All') {
        foreach ($step in 'off','locate','on') { Invoke-LoadStudyStep $step @($dll,"--$step") }
    }
    if ($Suite -eq 'All') {
        Invoke-LoadStudyStep soak @($dll,'--soak')
        Invoke-LoadStudyStep report @($dll,'--report')
    }
    Assert-GuidedInputs $checked
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
} finally {
    Assert-GuidedInputs $inputs
    Assert-GuidedCore
}
Write-Output "PASS $Suite $Task"
