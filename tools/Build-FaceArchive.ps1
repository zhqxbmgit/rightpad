# Package the opt-in lesson only. No process from the package runs here.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-archive-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$CheckedTask,
    [Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$PortableTask)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
$repo=$RightpadSourceRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
foreach($id in $Task,$CheckedTask,$PortableTask){Assert-RightpadPathSegment $id}
$base="$root\test-results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $base) -or (Test-Path -LiteralPath $build)){throw 'Fresh task required'}
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$feed="$root\test-results\20261227-face-binocular-env-r1\feed"
$name='Rightpad.Face.Archive'
$spec="$repo\windows\$name\$name.csproj"
$portable="$root\builds\windows\$PortableTask\Library\Rightpad.Face.Portable\bin\Release\net10.0-windows\win-x64"
$library="$portable\Rightpad.Face.Portable.dll"
$launcher="$PSScriptRoot\Start-FaceArchive.ps1"
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
$parseErrors=$null
$null=[System.Management.Automation.Language.Parser]::ParseFile($launcher,[ref]$null,[ref]$parseErrors)
if($parseErrors.Count){throw $parseErrors[0]}
if((Get-FileHash -LiteralPath $worker).Hash -cne 'C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB'){throw 'Locator changed'}
$prior=@()
foreach($id in $CheckedTask,$PortableTask) {
    $prev="$root\test-results\$id"
    $ev="$prev\evidence"
    foreach($p in $prev,$ev,"$prev\proof.json"){Assert-GuidedPath $p}
    $proof=@(Get-Content -LiteralPath "$prev\proof.json" -Raw -Encoding utf8|ConvertFrom-Json)
    foreach($row in $proof) {
        if([IO.Path]::GetDirectoryName([IO.Path]::GetFullPath($row.Path)) -ine $ev){throw 'Unexpected evidence path'}
    }
    Assert-GuidedInputs $proof
    if("$ev\inputs.json" -notin $proof.Path){throw 'Missing input proof'}
    $items=@(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
    Assert-GuidedInputs $items
    if($id -eq $CheckedTask) {
        if($spec -notin $items.Path -or "$repo\windows\$name\Live.cs" -notin $items.Path -or
            "$ev\legacy-branches.json" -notin $proof.Path){throw 'Unexpected lesson'}
        foreach($step in 'verify','cold') {
            if("$ev\$step.log" -notin $proof.Path -or !(Select-String -LiteralPath "$ev\$step.log" -Pattern '^PASS ')){throw 'Missing isolated check'}
        }
    }elseif("$ev\compile-Library.log" -notin $proof.Path -or "$repo\windows\Rightpad.Face.Portable\PersonalSource.cs" -notin $items.Path){
        throw 'Missing portable library'
    }
    $prior+=@("$ev\inputs.json","$prev\proof.json") + @($items.Path | Where-Object { $_.StartsWith("$repo\",[StringComparison]::OrdinalIgnoreCase) })
}
$bytes=[IO.File]::ReadAllBytes($library)
$strings=[Text.Encoding]::Unicode.GetString($bytes)+[Text.Encoding]::Unicode.GetString($bytes,1,$bytes.Length-1)
if(!$strings.Contains('personal-local') -or $strings.Contains('constructed-only')){throw 'Wrong portable build'}
$compiler=Join-Path (Split-Path $dotnet -Parent) 'sdk\10.0.404\Roslyn\bincore\csc.dll'
$fx="$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Runtime','System.Runtime.InteropServices.WindowsRuntime','System.Threading.Tasks') {"$fx\$lib.dll"}
$refs+=foreach($lib in 'Foundation','Devices','Media','Graphics','Storage') {"$env:SystemRoot\System32\WinMetadata\Windows.$lib.winmd"}
$exposure="$repo\windows\Rightpad.Face.ExposureStudy"
$camera="$PSScriptRoot\Rightpad.Face.Camera"
$wire=@("$camera\JointWire.cs","$exposure\Bridge.cs","$exposure\Readings.cs","$exposure\ExposureReader.cs","$camera\TinyVideo.cs")
$legacy='Rightpad.Face.TcnLive'
$previous="$repo\windows\$legacy\$legacy.csproj"
[xml]$old=Get-Content -LiteralPath $previous -Raw -Encoding utf8
$shared=@($old.SelectNodes('//Compile|//Page')|ForEach-Object{[IO.Path]::GetFullPath("$repo\windows\$legacy\$($_.Include)")})
$paths=@($PSCommandPath,$spec,$launcher,$worker,$dotnet,$compiler,$library,$previous)+$wire+$refs+$prior+$shared
$inputs=@(Get-FileHash -LiteralPath @($paths|Sort-Object -Unique))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $base){throw 'Output path'}
$scratch=New-RightpadDirectory "$base\scratch"
$ev="$base\evidence"
$inputs|ConvertTo-Json|Set-Content -LiteralPath "$ev\inputs.json" -Encoding utf8
$env:TEMP=$env:TMP=$env:DOTNET_CLI_HOME=$scratch
$env:NUGET_PACKAGES="$scratch\packages"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=$env:DOTNET_NOLOGO='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:CUDA_VISIBLE_DEVICES='-1'
foreach($project in $name,$legacy) {
    $params=@('build',"$repo\windows\$project\$project.csproj",'-c','Release','-m:1','-nr:false','--disable-build-servers',
        '-p:EnableSourceControlManagerQueries=false','-p:EnableSourceLink=false',"-p:RestoreSources=$feed",
        '-p:UseSharedCompilation=false','-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false',
        "-p:RightpadArtifactScope=$Task","-p:BaseIntermediateOutputPath=$build\$project\obj/","-p:BaseOutputPath=$build\$project\bin/")
    if($project -eq $name){$params+=@('-p:ArchiveBuild=Lesson',"-p:PortableFolder=$portable")}
    & $dotnet @params 2>&1 | Tee-Object -FilePath "$ev\compile-$project.log"
    if($LASTEXITCODE){throw "Failed $project build"}
}
$once=New-RightpadDirectory "$base\candidate\once"
$bin="$build\$name\bin\Release\net10.0-windows\win-x64"
foreach($leaf in "$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Portable.dll',
    'Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll'){
    [IO.File]::Copy("$bin\$leaf","$once\$leaf",$false)
}
if((Get-FileHash "$once\Rightpad.Face.Portable.dll").Hash -cne (Get-FileHash $library).Hash){throw 'Library mismatch'}
[IO.File]::Copy($worker,"$once\locator.py",$false)
$adapter=@($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/deterministic+',
    '/warnaserror+','/platform:x64','/target:exe','/define:JOINT_WATCH,WINRT_BRIDGE',
    '/main:TinyVideo',"/out:$once\TinyVideo.exe")+@($refs|ForEach-Object {"/r:$_"})+$wire
& $dotnet @adapter 2>&1 | Tee-Object -FilePath "$ev\compile-adapter.log"
if($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath "$once\TinyVideo.exe").Hash -cne
    '2A2A33CCB78AB6A61A953CB5052E102C7DB067726C211454C8C087224E4D11EA'){throw 'Adapter changed'}
Assert-GuidedInputs $inputs
$complete=@(Get-ChildItem -LiteralPath $once -Force -File | ForEach-Object FullName)+@("$ev\inputs.json",$launcher,$dotnet)
Get-FileHash -LiteralPath $complete|ConvertTo-Json|Set-Content -LiteralPath "$ev\ready.json" -Encoding utf8
Write-Output 'PASS compiled lesson and original TcnLive separately, no package or worker launched'
Write-Output (Get-FileHash -LiteralPath "$ev\ready.json").Hash
