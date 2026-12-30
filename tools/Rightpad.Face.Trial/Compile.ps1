param([Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-core-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
$tools=Split-Path $PSScriptRoot -Parent
. "$tools\ArtifactPaths.ps1"
$art=Get-RightpadArtifactRoot
$dir="$art\test-results\$Task"
$build="$art\builds\windows\$Task"
$project="$RightpadSourceRoot\windows\Rightpad.Receiver"
$manifest="$art\test-results\20261230-face-safety-r20\manifest.json"
if ($args.Count -or $art -ine 'C:\rightpad-artifacts' -or (Test-Path -LiteralPath $dir) -or
    (Test-Path -LiteralPath $build) -or
    (Get-FileHash -LiteralPath $manifest).Hash -cne 'B0D8B4EB630F37CF739F4832DA61EC41C45341DDD730A7BDD6636D9D97C440B6') {throw 'Expected a fresh compile with the r20 sources'}
$inputs=@(Get-Content -LiteralPath $manifest -Encoding UTF8 -Raw|ConvertFrom-Json|Where-Object {$_.path.StartsWith("$project\")})
foreach($inputFile in $inputs){
    if ((Get-FileHash -LiteralPath $inputFile.path).Hash -cne $inputFile.sha256){throw "Source changed: $($inputFile.path)"}
}
$null=& "$tools\Invoke-Development.ps1" -Action NewTask -Task $Task
$copy=New-RightpadDirectory "$build\TrialSources"
# A file-local symbol selects only the approved Mode additions. The ordinary
# transport, keyboard imports, discovery, haptics and both phone paths stay intact.
foreach($suffix in @('','.FaceSafety','.FireAndAim','.Reset','.Keyboard','.TrialKeyboard')){
    $name="ModeSession$suffix.cs"
    $body=[IO.File]::ReadAllText("$project\$name")
    if (!$body.Contains('#if FACE_OUTPUT_CHECK')) {throw "Missing hook $name"}
    [IO.File]::WriteAllText("$copy\$name","#define FACE_OUTPUT_CHECK"+[Environment]::NewLine+$body)
}
$runtime=[IO.File]::ReadAllText("$project\Runtime\ReceiverRuntime.cs")
foreach($anchor in @('if (!ok) throw new IOException','// Do not recycle an output owner')){
    $pattern='(?m)^#if FACE_OUTPUT_CHECK(?=\r?\n +'+[regex]::Escape($anchor)+')'
    if ([regex]::Matches($runtime,$pattern).Count -ne 1){throw "Missing hook $anchor"}
    $runtime=$runtime -replace $pattern,'#if true'
}
$pattern='(?m)^#if FACE_OUTPUT_CHECK\r?\n +\{ TrialOnly = true, PhonesOnly = ResumePhones != null,\r?\n +KeyboardUnconfirmed = ResumePhones\?\.KeyboardUnconfirmed == true \}\r?\n#endif'
if ([regex]::Matches($runtime,$pattern).Count -ne 1){throw 'Unexpected receiver initialization'}
[IO.File]::WriteAllText("$copy\ReceiverRuntime.cs",($runtime -replace $pattern,'                { TrialOnly = true }'))
$env:DOTNET_ROOT="$art\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404"
$env:DOTNET_CLI_HOME=New-RightpadDirectory "$build\cli"
$env:TEMP=$env:TMP=New-RightpadDirectory "$build\tmp"
$env:NUGET_PACKAGES=New-RightpadDirectory "$build\packages"
$offline=New-RightpadDirectory "$build\offline"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
& "$env:DOTNET_ROOT\dotnet.exe" build "$project\Rightpad.Receiver.csproj" -c Release -m:1 -nr:false --disable-build-servers --source $offline "-p:RightpadArtifactScope=$Task" "-p:DirectoryBuildTargetsPath=$PSScriptRoot\Receiver.targets" '-p:RightpadReuseNative=true' '-p:UseSharedCompilation=false' '-p:NuGetAudit=false' '-p:EnableSourceControlManagerQueries=false' 2>&1 |
    Tee-Object -FilePath "$dir\evidence\build.log"
if ($LASTEXITCODE) {throw 'Receiver core compilation failed'}
$out="$build\Rightpad.Receiver\bin\Release\net10.0-windows"
$dll="$out\Rightpad.Receiver.dll"
if (Get-ChildItem -LiteralPath $out -Recurse -File|Where-Object {$_.Extension -eq '.exe' -or ($_.Extension -eq '.dll' -and $_.FullName -ne $dll)}){throw 'Unexpected executable or DLL'}
# Inspect metadata only. Never load the receiver assembly.
$stream=[IO.File]::OpenRead($dll)
try {
    $pe=[Reflection.PortableExecutable.PEReader]::new($stream)
    $meta=[Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
    if ($pe.PEHeaders.CorHeader.EntryPointTokenOrRelativeVirtualAddress -ne 0){throw 'Runnable entry not allowed'}
    $names=@{};$imports=@()
    foreach($handle in $meta.MethodDefinitions){
        $method=$meta.GetMethodDefinition($handle)
        $type=$meta.GetString($meta.GetTypeDefinition($method.GetDeclaringType()).Name)
        $names["$type.$($meta.GetString($method.Name))"]=$true
        if ($type -eq 'NativeModeKeyboard' -and $method.Attributes.HasFlag([Reflection.MethodAttributes]::PinvokeImpl)){
            $imports+=$meta.GetString($method.GetImport().Name)
        }
    }
    foreach($member in @('ModeSession.PrepareTrialKeyboard','ModeSession.WriteTrialKey','ModeSession.SettleTrial',
        'ModeSession.WatchFace','FaceStopSignal.Observe','ReceiverRuntime.StartAsync','UdpReceiver.RunAsync')){
        if (!$names[$member]){throw "Missing trial method $member"}
    }
    if ($names['ReceiverRuntime.get_MemoryReceive'] -or $names['IKeyboardFixture.get_Abi'] -or
        (Compare-Object @('rightpad_vhid_keyboard_api_version','rightpad_vhid_keyboard_create','rightpad_vhid_keyboard_set','rightpad_vhid_keyboard_destroy') $imports)){throw 'Incorrect backend compile'}
}finally{if($pe){$pe.Dispose()};$stream.Dispose()}
$items=@(Get-ChildItem -LiteralPath $out,$copy -File
    Get-Item -LiteralPath $PSCommandPath,"$PSScriptRoot\Receiver.targets",$manifest,"$dir\evidence\build.log")
$items|ForEach-Object {[ordered]@{path=$_.FullName;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash}}|
    ConvertTo-Json | Set-Content -LiteralPath "$dir\manifest.json" -Encoding utf8
[ordered]@{inputs=$inputs.Count;receiver=(Get-FileHash -LiteralPath $dll).Hash;keyboardImports=$imports
    entryPoint=$false;deviceOpened=$false;trialMethods=$true;loaded=$false}|ConvertTo-Json |
    Tee-Object -FilePath "$dir\evidence\metadata.json"
