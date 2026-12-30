# NewTask only. No live executable or live directory parameter.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
$repo=$RightpadSourceRoot
Assert-RightpadPathSegment $Task
if ($args.Count -or $root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) { throw 'Use the isolated x64 workflow' }
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if ((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)) {throw 'New task required'}
$name='Rightpad.Face.Portable'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$py="$PSScriptRoot\$name\fixtures.py"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$base="$results\20261227-face-binocular-env-r1"
$feed="$base\feed"
$python='C:\Users\zhq\AppData\Local\Programs\Python\Python314\python.exe'
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$feed,"$PSScriptRoot\$name") {Assert-GuidedPath $path}
$pins=@{
    $dotnet='0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240'
    $python='03168C01B7B7491423350E82C26FEE71F35B43694D1319D3C668BDA6903A0C38'
    'C:\Users\zhq\AppData\Local\Programs\Python\Python314\python314.dll'='FDE89CDB5C2D08AE65DE7EF4ABCA1876C93BA3796002F5AC0BF7E4D4F5A94DA0'
    "$feed\microsoft.ml.onnxruntime.1.32.0.nupkg"='A9150BC2992CBBB6722070DA9910E1FFA989A8BFC67BDD5BB8E745CA755641DB'
    "$feed\microsoft.ml.onnxruntime.managed.1.32.0.nupkg"='7A353AAE8873BCD621BA959F23DED579C9B116A018ECA7AF6242D05EE3A4E753'
    "$feed\system.memory.4.5.5.nupkg"='10F43DA352A29FB2B3188E4EDD4DCF5100194C8B526E4F61FE2E2B5623775A22'
    "$feed\system.numerics.tensors.9.0.0.nupkg"='B750243C36002A62B28B1AC5D3FBC284AD340BA1494CC36ACA110611A0B1F959'
    "$repo\windows\Rightpad.Face.TcnLibrary\Vault.cs"='CF2F64CE0BC3E2F32AB33BD1CEFBE43126750D1BCBCAC3E8C16911579C1B5956'
    "$repo\windows\Rightpad.Face.Library\Vault.cs"='B5866FEA9EBD171CAF4CFF78C97347A75B6EC1E05C3216521EC4A5CF91FE84BD'
}
foreach ($item in $pins.GetEnumerator()) {
    Assert-GuidedPath $item.Key
    if ((Get-FileHash -LiteralPath $item.Key).Hash -cne $item.Value) { throw "Unexpected dependency $($item.Key)" }
}
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
if ($xml.SelectSingleNode("//Compile[@Include='PersonalSource.cs']").Condition -cne "'`$(PortableBuild)' != 'Check'" -or
    $xml.SelectSingleNode("//Compile[@Include='GeneratedSource.cs']").Condition -cne "'`$(PortableBuild)' == 'Check'" -or
    $xml.SelectSingleNode("//Compile[@Include='LocalProgram.cs']").Condition -cne "'`$(PortableBuild)' == 'Manager'") { throw 'Fixture source selection changed' }
$sources=@($xml.SelectNodes('//Compile') | ForEach-Object {
    $src=$_.Include
    if ($src -cnotmatch '^(?:[A-Za-z.]+\.cs|\.\./Rightpad\.Face\.(?:Tcn|Binocular|PersonalFit|Library|TcnLibrary)/[A-Za-z.]+\.cs)$') {throw 'Unexpected source'}
    [IO.Path]::GetFullPath("$project\$src")
})
if (($xml.SelectNodes('//PackageReference')).Count -ne 1 -or $xml.SelectSingleNode('//PackageReference').Include -cne 'Microsoft.ML.OnnxRuntime' -or
    $xml.SelectSingleNode('//PackageReference').Version -cne '[1.32.0]' -or $xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//Content|//ProjectReference') -or
    $xml.SelectSingleNode('//EnableDefaultItems').InnerText -cne 'false' -or
    (Select-String -LiteralPath $sources -Pattern 'SendInput|SetCursorPos|mouse_event|keybd_event|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|Clipboard\.|Rightpad\.Receiver|MediaCapture|VideoCapture|Process\.Start')) {throw 'Unexpected component'}
$inputs=@(Get-FileHash -LiteralPath (@($PSCommandPath,$py,$spec,"$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1",
    "$repo\Directory.Build.props","$repo\Directory.Build.targets","$repo\artifact-root.txt","$repo\global.json") + $sources + @($pins.Keys) | Sort-Object -Unique))
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) { throw 'Wrong task root' }
$evidence="$folder\evidence"
$scratch=New-RightpadDirectory "$folder\scratch"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$environment=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch
    'NUGET_PACKAGES'="$scratch\packages"; 'NUGET_HTTP_CACHE_PATH'="$scratch\cache"; 'OPENBLAS_NUM_THREADS'='1'
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'; 'VSCMD_SKIP_SENDTELEMETRY'='1'
}
function Invoke-PortableStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int]$Expected=0) {
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=if ($Step -like 'compile-*') {$repo} else {$scratch}
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    foreach ($key in $environment.Keys) { $info.Environment[$key]=$environment[$key] }
    foreach ($arg in $Arguments) {$info.ArgumentList.Add($arg)}
    Write-Output "Starting $Step"
    $child=[Diagnostics.Process]::Start($info)
    try {
        try { $child.PriorityClass=[Diagnostics.ProcessPriorityClass]::BelowNormal } catch { }
        $output=$child.StandardOutput.ReadToEndAsync()
        $errorText=$child.StandardError.ReadToEndAsync()
        $timeout=!$child.WaitForExit(180000)
        if ($timeout) { $child.Kill($true); $child.WaitForExit() }
        $log=$output.GetAwaiter().GetResult()+$errorText.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$evidence\$Step.log",$log)
        Write-Output $log
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Code=$child.ExitCode; TimedOut=$timeout } |
            ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or $child.ExitCode -ne $Expected -or
            ($Expected -eq 0 -and $Step -notlike 'compile-*' -and $log -notmatch 'PASS ')) {throw "Failed step $Step"}
    } finally { $child.Dispose() }
}

$branches=[ordered]@{OldB='check';OldTcn='OldTcn';Check='Verify'}
foreach ($kind in $branches.Keys) {
    Invoke-PortableStep "compile-$kind" $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
        '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',
        "-p:RestoreSources=$feed",'-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true',
        '-p:BuildInParallel=false','-p:NuGetAudit=false',"-p:RightpadArtifactScope=$Task","-p:PortableBuild=$kind",
        "-p:BaseIntermediateOutputPath=$build\$kind\$name\obj/","-p:BaseOutputPath=$build\$kind\$name\bin/")
    if (!$branches[$kind]) {continue}
    $bin="$build\$kind\$name\bin\Release\net10.0-windows\win-x64"
    $dest=New-RightpadDirectory "$folder\candidate\$($branches[$kind])"
    foreach ($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",
        'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll') {
        [IO.File]::Copy("$bin\$leaf","$dest\$leaf",$false)
    }
    if($kind -eq 'Check'){
        $bytes=[IO.File]::ReadAllBytes("$dest\$name.dll")
        foreach($encoding in [Text.Encoding]::ASCII,[Text.Encoding]::Unicode){
            foreach ($offset in 0,1) {
                $text=$encoding.GetString($bytes,$offset,$bytes.Length-$offset)
                if ($text -match 'Rightpad\.EyeModels|Rightpad\.EyeTcn|Rightpad\.Eyes\.1\|local|LocalApplicationData|rightpad-personal|personal-local|--write-current') {
                    throw 'Constructed verification code contains a personal access path'
                }
            }
        }
        Write-Output 'Verified that the generated reader contains no personal source, output or live command'
    }
    Invoke-PortableStep "reject-$kind" $dotnet @("$dest\$name.dll",'--live') 64
}
Invoke-PortableStep graphs $python @('-I','-B','-S',$py)
foreach($kind in 'OldB','OldTcn') {
    Invoke-PortableStep "write-$kind" $dotnet @("$folder\candidate\$($branches[$kind])\$name.dll",'--generate')
}
$originals=@(Get-FileHash -LiteralPath "$scratch\generated-vault\models.rpe","$scratch\generated-tcn\tcn.rpt")
$originals | ConvertTo-Json | Set-Content -LiteralPath "$evidence\generated-originals.json" -Encoding utf8
foreach($stage in 'export','verify','relocated','faults','pair-preflight','pair-write','pair-compare','pair-restore','final') {
    # The new process must work without either generated DPAPI source or the
    # first portable copy. Only the two separate restored trees are available.
    $locks=[System.Collections.Generic.List[System.IO.FileStream]]::new()
    try {
        if ($stage -in 'relocated','pair-restore') {
            $initial=if($stage -eq 'relocated'){'portable'}else{'first backup\face'}
            $blocked=@("$scratch\generated-vault\models.rpe","$scratch\generated-tcn\tcn.rpt") +
                @(Get-ChildItem -LiteralPath "$scratch\copies\$initial" -File -Recurse | Select-Object -ExpandProperty FullName)
            foreach ($path in $blocked) {
                Assert-GuidedPath $path
                $locks.Add([IO.File]::Open($path,'Open','Read','None'))
            }
            if(($stage -eq 'relocated' -and $locks.Count -lt 40) -or
               ($stage -eq 'pair-restore' -and $locks.Count -ne 9)){throw 'Expected the complete constructed source'}
        }
        Invoke-PortableStep $stage $dotnet @("$folder\candidate\Verify\$name.dll","--$stage")
        if($locks.Count) {
            $proof=if($stage -eq 'relocated'){'locked-restore'}else{'locked-pair'}
            [ordered]@{ExclusiveLocks=$locks.Count;OriginalVaults=2;InitialCopy=$locks.Count-2;ColdRestore='Passed'} |
                ConvertTo-Json | Set-Content -LiteralPath "$evidence\$proof.json" -Encoding utf8
        }
    } finally { foreach($stream in $locks) { $stream.Dispose() } }
    Assert-GuidedInputs $originals
}
Assert-GuidedInputs $inputs
Get-ChildItem -LiteralPath $evidence -File | Get-FileHash | ConvertTo-Json | Set-Content -LiteralPath "$folder\proof.json" -Encoding utf8
Write-Output 'PASS isolated portable, cold checks and unchanged synthetic sources'
