# Offline only. Fresh generated clips, two r4 training runs and cold process reloads.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-tcnlibrary-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
Assert-RightpadPathSegment $Task
$repo=$RightpadSourceRoot
$root=Get-RightpadArtifactRoot
if ($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) { throw 'Local x64 shell required' }
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) { throw 'New task required' }
$name='Rightpad.Face.TcnLibrary'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$results\20261227-face-binocular-env-r1\feed"
$train="$PSScriptRoot\Rightpad.Face.Tcn"
$trial="$PSScriptRoot\Rightpad.Face.TcnTrial"
$python='C:\Users\zhq\AppData\Local\Programs\Python\Python314\python.exe'
$envRoot="$results\20261227-face-binocular-env-r1"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$feed,$train,$trial) { Assert-GuidedPath $path }
$pinned=[ordered]@{
    "$train\model.py"='9A5B0D87D719721986F5AD1AFD7FB523F0EA2D45FB5465B3B2E6F3160F86E44F'
    "$trial\teach.py"='6D341384C7004CB5549D43274300A6913C411C2E93C42A0DD168FC9DDE7FE326'
    "$trial\selection.py"='F0B726EDEAF785CA7EE310A0E1B33F43511C23EDCED4D537C9EDFB320ED4FA60'
    "$repo\windows\Rightpad.Face.Tcn\Neural.cs"='F23E045F5CA8CBD05C21ED5F8B84AA1C0719AE549FD22EAC134E8FD6797DF75D'
    "$repo\windows\Rightpad.Face.Library\VersionWindow.cs"='399F601AB30743A6297C1882B4EDFF2C728BB6FDAE9A123F1A0BDE68E21AF6F7'
    "$repo\windows\Rightpad.Face.PersonalFit\Signals.cs"='C50EC54A0D065EF586292D09C4C791D7529567F3A4CAC1B5DB666DECA3F220A5'
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    $python='03168C01B7B7491423350E82C26FEE71F35B43694D1319D3C668BDA6903A0C38'
    'C:\Users\zhq\AppData\Local\Programs\Python\Python314\python314.dll'='FDE89CDB5C2D08AE65DE7EF4ABCA1876C93BA3796002F5AC0BF7E4D4F5A94DA0'
    "$envRoot\evidence\ready.json"='B22BC86BBD564CA9E221129B3EA09E1768481A062DF6423F8E9D5BCC429A7125'
    "$feed\microsoft.ml.onnxruntime.1.32.0.nupkg"='A9150BC2992CBBB6722070DA9910E1FFA989A8BFC67BDD5BB8E745CA755641DB'
    "$feed\microsoft.ml.onnxruntime.managed.1.32.0.nupkg"='7A353AAE8873BCD621BA959F23DED579C9B116A018ECA7AF6242D05EE3A4E753'
    "$feed\system.memory.4.5.5.nupkg"='10F43DA352A29FB2B3188E4EDD4DCF5100194C8B526E4F61FE2E2B5623775A22'
    "$feed\system.numerics.tensors.9.0.0.nupkg"='B750243C36002A62B28B1AC5D3FBC284AD340BA1494CC36ACA110611A0B1F959'
}
foreach ($entry in $pinned.GetEnumerator()) {
    Assert-GuidedPath $entry.Key
    if ((Get-FileHash -LiteralPath $entry.Key).Hash -cne $entry.Value) {throw 'Unexpected fixture or tool'}
}
$draw="$PSScriptRoot\$name\draw.py"
$files=@($PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\Directory.Build.targets","$repo\global.json",
    "$repo\artifact-root.txt",$spec,$draw,"$train\alignment.py","$train\pilot.py","$train\patterns.py")+@($pinned.Keys)
[xml]$xml=Get-Content -LiteralPath $spec -Raw
$packages=@($xml.SelectNodes('//PackageReference'))
if ($packages.Count -ne 1 -or $packages[0].Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $packages[0].Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//Content|//ProjectReference') -or
    $xml.SelectSingleNode('//EnableDefaultCompileItems').InnerText -cne 'false' -or
    $xml.SelectSingleNode('//EnableDefaultPageItems').InnerText -cne 'false') {throw 'Unexpected component'}
$sources=@($xml.SelectNodes('//Compile|//Page') | ForEach-Object {
    $item=$_.Include
    if($item -cnotmatch '^(?:[A-Za-z.]+\.cs|\.\./Rightpad\.Face\.(?:Tcn|TcnTrial|Binocular|PersonalFit|AutoFit|Library|Manager)/[A-Za-z.]+\.(?:cs|xaml))$'){
        throw 'Unexpected linked item'
    }
    [IO.Path]::GetFullPath("$project\$item")
})
if (Select-String -LiteralPath $sources -Pattern 'SendInput|SetCursorPos|mouse_event|keybd_event|GetAsyncKeyState|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Clipboard\.|Rightpad\.Receiver|Rightpad\.EyeModels|CurrentB\.|MediaCapture|VideoCapture|Process\.Start') {throw 'Unexpected source'}
$frozen=@(Get-Content -LiteralPath "$envRoot\evidence\ready.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedInputs $frozen
$files+=@($sources | Where-Object { !$pinned.Contains($_) })
$inputs=@(Get-FileHash -LiteralPath $files)
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\check"
$scratch=New-RightpadDirectory "$folder\scratch"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
}
function Invoke-TcnLibraryStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$(if($Step -eq 'draw'){$scratch}else{$repo})
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    foreach ($key in $envs.Keys) { $info.Environment[$key]=$envs[$key] }
    foreach ($arg in $Arguments) { $info.ArgumentList.Add($arg) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit(180000)
        if ($timeout) { $child.Kill($true); $child.WaitForExit() }
        $log=$output.GetAwaiter().GetResult()+$errors.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$evidence\$Step.log",$log)
        if ($Step -notlike 'imports*') {Write-Output $log}
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timeout } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or !$child.HasExited -or $child.ExitCode -notin $Expected) { throw "Failed step $Step" }
    } finally { $child.Dispose() }
}
try {
    $buildArgs=@('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        '-p:EnableSourceControlManagerQueries=false',"-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
        '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
    foreach ($flavor in 'library','fixture') {
        Invoke-TcnLibraryStep $flavor $dotnet ($buildArgs+@("-p:RightpadArtifactScope=$Task",
            "-p:BaseIntermediateOutputPath=$build\$flavor\$name\obj/",
            "-p:BaseOutputPath=$build\$flavor\$name\bin/","-p:TcnFixture=$($flavor -eq 'fixture')"))
    }
    $bin="$build\fixture\$name\bin\Release\net10.0-windows\win-x64"
    $dll="$check\$name.dll"
    foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
        [IO.File]::Copy("$bin\$leaf","$check\$leaf",$false)
    }
    foreach ($src in "$train\model.py","$train\alignment.py","$trial\selection.py","$trial\teach.py") {
        [IO.File]::Copy($src,"$check\$([IO.Path]::GetFileName($src))",$false)
    }
    Invoke-TcnLibraryStep reject $dotnet @($dll,'--panel') 64
    Invoke-TcnLibraryStep draw $python @('-I','-B','-S',$draw)
    $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
    $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
    foreach ($step in 'first','reload-first','second','reload-second','rollback','reload-rollback','faults','final') {
        Assert-GuidedInputs $checked
        Invoke-TcnLibraryStep $step $dotnet @($dll,"--$step")
        $proof=Get-Content -LiteralPath "$evidence\$step.log" -Raw -Encoding UTF8
        $trainCount=if ($step -in 'first','second') {1} else {0}
        if(!$proof.Contains("PASS isolated $step") -or
            [regex]::Matches($proof,'TRAINER pid=').Count -ne $trainCount -or
            [regex]::Matches($proof,'TRAINER_EXIT pid=\d+ ack=True forced=False code=0').Count -ne $trainCount -or
            $proof -match 'READY source=|MODEL_EXIT|(?m)^TCN[01] ') { throw "Bad evidence $step" }
    }
    Assert-GuidedInputs $frozen
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $checked
    Get-FileHash -LiteralPath "$evidence\inputs.json","$evidence\check.json","$evidence\processes.jsonl",
        "$build\library\$name\bin\Release\net10.0-windows\win-x64\$name.dll" |
        ConvertTo-Json | Set-Content -LiteralPath "$evidence\ready.json" -Encoding utf8
    Write-Output (Get-FileHash -LiteralPath "$evidence\ready.json").Hash
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "Completed generated TCN verification $Task"
