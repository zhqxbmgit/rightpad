# Local synthetic pipeline only. No device, external image or user-supplied model arguments.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-binocular-r[1-9][0-9]*$')][string]$Task,
    [ValidatePattern('^[0-9]{8}-face-binocular-env-r[1-9][0-9]*$')][string]$EnvironmentTask='20261227-face-binocular-env-r1',
    [ValidateSet('Patterns','Export','Replay','Full')][string]$Suite='Full'
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
Assert-RightpadPathSegment $Task
Assert-RightpadPathSegment $EnvironmentTask
$root=Get-RightpadArtifactRoot
$repo=Split-Path $PSScriptRoot -Parent
$folder="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
$lab="$root\test-results\$EnvironmentTask"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$python="$lab\venv\Scripts\python.exe"
$name='Rightpad.Face.Binocular'
$project="$repo\windows\$name"
$source="$PSScriptRoot\$name"
$night="$root\test-results\20261227-face-pairnight-r1\evidence\watch-inputs.json"
$freeze="$lab\evidence\ready.json"
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7) { throw 'Local PowerShell 7 required' }
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) { throw 'Use a fresh task' }

function Assert-BinocularInputs($Inventory) {
    foreach ($item in $Inventory) {
        if ($item.Algorithm -cne 'SHA256' -or $item.Hash -cne (Get-FileHash -LiteralPath $item.Path).Hash) {
            throw "Input changed $($item.Path)"
        }
    }
}
function Assert-NightManifest {
    # Read the signed-off list only. Never call the night launcher or touch its use flags.
    if ((Get-FileHash -LiteralPath $night).Hash -cne '8C9786A4C167A981151327FCC46B4E47883B97F23DAA2B4A62DDF96E5B8DC5BF') {throw 'Night manifest changed'}
    $fixed=@(Get-Content -LiteralPath $night -Encoding UTF8 -Raw | ConvertFrom-Json)
    if ($fixed.Count -ne 129) {throw 'Night inventory size'}
    Assert-BinocularInputs $fixed
    Write-Output 'PASS night manifest and all 129 inputs unchanged'
}
Assert-NightManifest
$tools=@(Get-Content -LiteralPath $freeze -Encoding UTF8 -Raw | ConvertFrom-Json)
if ($tools.Count -ne 8 -or $tools[0].Path -cne $python) { throw 'Incomplete isolated environment' }
foreach ($entry in $tools) {
    if (![IO.Path]::GetFullPath($entry.Path).StartsWith("$lab\",[StringComparison]::Ordinal)) {throw 'Environment location'}
}
Assert-BinocularInputs $tools
$installed = (Get-Content -LiteralPath "$lab\evidence\install.json" -Raw -Encoding utf8 | ConvertFrom-Json).install
$recorded = @($installed | ForEach-Object {
    "$($_.metadata.name)==$($_.metadata.version) --hash=sha256:$($_.download_info.archive_info.hashes.sha256)"
})
$locked = @(Get-Content -LiteralPath "$source\requirements.lock" -Encoding utf8)
if ($locked.Count -ne 17 -or (Compare-Object $locked $recorded)) {throw 'Training packages differ from the frozen environment'}
$files=@($PSCommandPath, "$repo\Directory.Build.props", "$repo\global.json", "$repo\artifact-root.txt",
    "$PSScriptRoot\Invoke-Development.ps1", "$PSScriptRoot\ArtifactPaths.ps1", $freeze, $dotnet)
$files+=@(Get-ChildItem -LiteralPath $project,$source -File | ForEach-Object FullName)
$inputs=@(Get-FileHash -LiteralPath $files)
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Incorrect task location' }
$evidence="$folder\evidence"
$candidate="$folder\candidate"
$scratch=New-RightpadDirectory "$folder\scratch"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$settings=@{
    TEMP=$scratch; TMP=$scratch; DOTNET_CLI_HOME=$scratch; NUGET_PACKAGES="$lab\packages"
    NUGET_HTTP_CACHE_PATH="$scratch\http"; NUGET_PLUGINS_CACHE_PATH="$scratch\plugins"
    DOTNET_CLI_TELEMETRY_OPTOUT='1'; DOTNET_NOLOGO='1'; DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
    DOTNET_GENERATE_ASPNET_CERTIFICATE='false'; DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
    DOTNET_PROCESSOR_COUNT='1'; MSBUILDDISABLENODEREUSE='1'; DOTNET_MULTILEVEL_LOOKUP='0'
    OMP_NUM_THREADS='1'; OPENBLAS_NUM_THREADS='1'; MKL_NUM_THREADS='1'; CUDA_CACHE_PATH="$scratch\cuda"
    TORCH_HOME="$scratch\torch"; XDG_CACHE_HOME="$scratch\cache"; TORCHINDUCTOR_CACHE_DIR="$scratch\inductor"
    CUDA_VISIBLE_DEVICES='-1'
}
function Assert-BinocularExited([int]$ProcessId) {
    if ($ProcessId -le 0) { throw 'Missing process ID' }
    if (Get-Process -Id $ProcessId -ErrorAction SilentlyContinue) {throw "Task process still present $ProcessId"}
}
function Invoke-BinocularProcess([string]$NameOfStep,[string]$Executable,[string[]]$Arguments) {
    Write-Output "Starting $NameOfStep"
    $info=[Diagnostics.ProcessStartInfo]::new($Executable)
    $info.UseShellExecute=$false
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.CreateNoWindow=$true
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    $info.WorkingDirectory=$repo
    foreach ($key in $settings.Keys) { $info.Environment[$key]=$settings[$key] }
    if ($NameOfStep -ceq 'cuda') {
        $info.Environment['CUDA_VISIBLE_DEVICES']='0'
        $info.Environment['NVIDIA_TF32_OVERRIDE']='0'
        $info.Environment['CUBLAS_WORKSPACE_CONFIG']=':4096:8'
    }
    foreach ($entry in $Arguments) { $info.ArgumentList.Add($entry) }
    $child=[Diagnostics.Process]::Start($info)
    try {
        $output=$child.StandardOutput.ReadToEndAsync()
        $errors=$child.StandardError.ReadToEndAsync()
        $timedOut=!$child.WaitForExit(240000)
        if ($timedOut) { $child.Kill($true); $child.WaitForExit() }
        $log=$output.GetAwaiter().GetResult()+$errors.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$evidence\$NameOfStep.log",$log)
        Write-Output $log
        [ordered]@{ Step=$NameOfStep; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timedOut } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timedOut -or $child.ExitCode -ne 0) { throw "Failed $NameOfStep" }
    } finally { $child.Dispose() }
}
try {
    $config="$scratch\NuGet.Config"
    [IO.File]::WriteAllText($config,"<configuration><packageSources><clear/><add key='offline' value='$lab\feed'/></packageSources></configuration>")
    $base=@("$project\$name.csproj", "-p:RightpadArtifactScope=$Task",'-p:Configuration=Release',
        '-p:UseSharedCompilation=false','-m:1','-nr:false','--disable-build-servers')
    Invoke-BinocularProcess restore $dotnet (@('restore')+$base+@('--configfile',$config))
    Invoke-BinocularProcess build $dotnet (@('build')+$base+@('--no-restore'))
    $out="$build\$name\bin\Release\net10.0-windows\win-x64"
    $dll="$out\$name.dll"
    Assert-BinocularInputs $inputs
    Invoke-BinocularProcess generate $dotnet @($dll,'--generate',$Task)
    if ($Suite -in 'Export','Full') {
        Invoke-BinocularProcess cuda $python @('-I','-B','-u',"$source\train.py",$Task)
        # A Windows venv may have a launcher PID in addition to the interpreter.
        $training=Get-Content -LiteralPath "$evidence\training.json" -Encoding utf8 -Raw | ConvertFrom-Json
        Assert-BinocularExited $training.PID
        if ($training.Fit.Device -cne 'cuda:0' -or $training.Hash -cne (Get-FileHash -LiteralPath "$candidate\synthetic.onnx").Hash) {
            throw 'Unexpected training report'
        }
    }
    if ($Suite -eq 'Replay') {
        # Reuse only the frozen, program-generated r3 export. No training during UI work.
        $reference="$root\test-results\20261227-face-binocular-r3"
        $hashes=[ordered]@{
            'candidate\synthetic.onnx'='2B203C530557AE716DB08C1E4782A8A626904E61229BE9B29580CF22B543B427'
            'candidate\model.json'='727C46FDD9D578CBA58C9935F1D172A01F6EBB1993D4A89C936874E2C3743AA0'
            'evidence\reference.json'='A0FF0FB16B4F478B2BFE01B380A58D58935C5DF72F8EFA50C234D548684FDBC3'
            'evidence\wrong-version.onnx'='ACF2587306E0348393FA1D4FD41BE5D622C4A6028C2CAF7B2366CBB964FE8605'
            'evidence\wrong-shape.onnx'='FB0E71FE290D8A8FAFBF317E7036578B1B0D028109A629406DAF1DA6568D1F6A'
        }
        foreach ($relative in $hashes.Keys) {
            if ((Get-FileHash -LiteralPath "$reference\$relative").Hash -cne $hashes[$relative]) {throw 'Frozen synthetic export changed'}
            [IO.File]::Copy("$reference\$relative","$folder\$relative",$false)
        }
    }
    if ($Suite -in 'Replay','Full') {
        # WaitForExit has completed before the first CPU-only replay can start.
        foreach ($file in "$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json",
            'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
            [IO.File]::Copy("$out\$file","$candidate\$file",$false)
        }
        $bundle=@(Get-ChildItem -LiteralPath $candidate -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $bundle | ConvertTo-Json | Set-Content -LiteralPath "$evidence\candidate.json" -Encoding utf8
        Invoke-BinocularProcess cpu "$candidate\$name.exe" @('--verify',$Task)
        Invoke-BinocularProcess window "$candidate\$name.exe" @('--offscreen',$Task)
        Invoke-BinocularProcess timed "$candidate\$name.exe" @('--timed',$Task)
        Assert-BinocularInputs $bundle
    }
    $runs=@(Get-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8 | ForEach-Object {ConvertFrom-Json $_})
    foreach ($record in $runs) {
        if (!$record.Exited -or $record.Code -ne 0 -or $record.TimedOut) { throw 'Unclean task process' }
        Assert-BinocularExited $record.Pid
    }
    if ($Suite -eq 'Full' -and ($runs | Where-Object Step -eq cuda).EndUtc -gt ($runs | Where-Object Step -eq cpu).BeginUtc) {
        throw 'Training and replay overlapped'
    }
} finally {
    Assert-NightManifest
    Assert-BinocularInputs $inputs
    Assert-BinocularInputs $tools
}
[ordered]@{ Task=$Task; Suite=$Suite; InputsUnchanged=$true; NightManifestUnchanged=$true;
    NightInputs=129; EnvironmentTask=$EnvironmentTask; AllExited=$true; Processes=@($runs | ForEach-Object Step)
    TrainerPid=if ($Suite -in 'Export','Full') {$training.PID} else {$null}
} | ConvertTo-Json | Set-Content -LiteralPath "$evidence\result.json" -Encoding utf8
Write-Output "PASS $Suite $folder"
