param([Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-phone-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
$tools=Split-Path $PSScriptRoot -Parent
. "$tools\ArtifactPaths.ps1"
. "$tools\Rightpad.MTrial\Safety\Identity.ps1"
. "$PSScriptRoot\F7Package.ps1"
$art=Get-RightpadArtifactRoot
$dir="$trialStore\$Task"
$build="$art\builds\windows\$Task"
$native="$art\builds\native\$Task"
$core="$trialStore\20261230-face-core-r1\manifest.json"
$safety="$trialStore\20261230-face-safety-r20\manifest.json"
if ($args.Count -or $art -ine 'C:\rightpad-artifacts' -or (Test-Path -LiteralPath $dir) -or
    (Test-Path -LiteralPath $build) -or (Test-Path -LiteralPath $native) -or
    (HashOf $core) -cne 'F648421B98B4857DED909529D69C11109855555F291B392BDD013E83B03F5451' -or
    (HashOf $safety) -cne 'B0D8B4EB630F37CF739F4832DA61EC41C45341DDD730A7BDD6636D9D97C440B6'){throw 'Need original verified inputs and fresh isolated task'}
$files=@(Get-F7Files)
AssertPackage $f7Release $files
$source=@(Get-Content -LiteralPath $core -Encoding UTF8 -Raw | ConvertFrom-Json |
    Where-Object {$_.path -like "$art\builds\windows\20261230-face-core-r1\TrialSources\*.cs"})
$receiver=@(Get-Content -LiteralPath $safety -Encoding UTF8 -Raw | ConvertFrom-Json |
    Where-Object {$_.path.StartsWith("$RightpadSourceRoot\windows\Rightpad.Receiver\")})
if ($source.Count -ne 7 -or $receiver.Count -ne 132){throw 'Receiver source set changed'}
foreach($item in $source+$receiver){if ((HashOf $item.path) -cne $item.sha256){throw "Stale source $($item.path)"}}
$null=& "$tools\Invoke-Development.ps1" -Action NewTask -Task $Task
$copy=New-RightpadDirectory "$build\TrialSources"
foreach($item in $source){Copy-Item -LiteralPath $item.path -Destination $copy}
$runtime="$copy\ReceiverRuntime.cs"
$body=[IO.File]::ReadAllText($runtime)
$hook='{ TrialOnly = true }'
if ($body.IndexOf($hook) -lt 0 -or $body.IndexOf($hook) -ne $body.LastIndexOf($hook)){throw 'Unexpected trial mode initialization'}
[IO.File]::WriteAllText($runtime,$body.Replace($hook,'{ TrialOnly = true, PhonesOnly = true }'))
$bridge=New-RightpadDirectory "$native\Release\bin"
foreach($entry in ($files|Where-Object {$_.name -eq 'Rightpad.VirtualHid.dll' -or $_.name.EndsWith('-LICENSE.txt')})){
    Copy-Item -LiteralPath "$f7Release\$($entry.name)" -Destination $bridge
}
$env:DOTNET_ROOT="$trialStore\20261118-windows-installer-rc2\tools\dotnet-10.0.404"
$env:DOTNET_CLI_HOME=New-RightpadDirectory "$build\cli"
$env:TEMP=$env:TMP=New-RightpadDirectory "$build\tmp"
$env:NUGET_PACKAGES=New-RightpadDirectory "$build\packages"
$offline=New-RightpadDirectory "$build\offline"
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_NOLOGO='1'
$env:DOTNET_PROCESSOR_COUNT='2'
$env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE=$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH='false'
& "$env:DOTNET_ROOT\dotnet.exe" build "$RightpadSourceRoot\windows\Rightpad.Receiver.Tests\Rightpad.Receiver.Tests.csproj" -c Release -m:1 -nr:false --disable-build-servers --source $offline "-p:RightpadArtifactScope=$Task" "-p:DirectoryBuildTargetsPath=$PSScriptRoot\Phone.targets" '-p:RightpadReuseNative=true' '-p:UseSharedCompilation=false' '-p:NuGetAudit=false' '-p:EnableSourceControlManagerQueries=false' 2>&1 |
    Tee-Object -FilePath "$dir\evidence\build.log"
if ($LASTEXITCODE) {throw 'Phone candidate build failed'}
$out="$build\Rightpad.Receiver\bin\Release\net10.0-windows"
$checks="$build\Rightpad.Receiver.Tests\bin\Release\net10.0-windows"
$tested=HashOf "$checks\Rightpad.Receiver.dll"
if ($tested -cne (HashOf "$out\Rightpad.Receiver.dll") -or $tested -ceq (HashOf "$f7Release\Rightpad.Receiver.dll")){throw 'Wrong test assembly'}
# Only run the inspected mock-only test entry, never the candidate app or the general test CLI.
foreach($target in @('Rightpad.Receiver','Rightpad.Receiver.Tests')){
    $pe=[Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead("$checks\$target.dll"))
    try {
        $meta=[Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
        $token=$pe.PEHeaders.CorHeader.EntryPointTokenOrRelativeVirtualAddress
        $handle=[Reflection.Metadata.Ecma335.MetadataTokens]::MethodDefinitionHandle($token -band 0xffffff)
        $member=$meta.GetMethodDefinition($handle)
        $entryName=$meta.GetString($meta.GetTypeDefinition($member.GetDeclaringType()).Name)
        $expected=if($target.EndsWith('.Tests')){'PhoneChecks'}else{'PhoneEntry'}
        if($entryName -cne $expected){throw "Unexpected entry $entryName"}
    }finally{$pe.Dispose()}
}
& "$env:DOTNET_ROOT\dotnet.exe" "$checks\Rightpad.Receiver.Tests.dll" 2>&1 |
    Set-Content -LiteralPath "$dir\evidence\checks.log" -Encoding utf8
$last=Get-Content -LiteralPath "$dir\evidence\checks.log" -Encoding UTF8 -Tail 1
if ($LASTEXITCODE -or $last -notmatch '^PASS phone preflight ([0-9]+)$' -or [int]$Matches[1] -lt 70){throw "Offline trial failed $last"}
$dest=New-RightpadDirectory "$dir\candidate\Release"
# With source control queries off the SDK omits the commit suffix from VERSIONINFO.
# Check loader code and embedded assembly target before reusing F7's exact apphost.
function Get-LoaderSections([string]$Path){
    $data=[IO.File]::ReadAllBytes($Path)
    $pe=[Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new($data))
    try {
        foreach($s in $pe.PEHeaders.SectionHeaders){
            if ($s.Name -eq '.rsrc'){continue}
            $part=[byte[]]$data[$s.PointerToRawData..($s.PointerToRawData+$s.SizeOfRawData-1)]
            if ($s.Name -eq '.data' -and ![Text.Encoding]::ASCII.GetString($part).Contains("Rightpad.Receiver.dll"+[char]0)){throw 'Unexpected apphost target'}
            "$($s.Name) $([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($part)))"
        }
    }finally{$pe.Dispose()}
}
$formalSections=@(Get-LoaderSections "$f7Release\Rightpad.Receiver.exe")
$compiledSections=@(Get-LoaderSections "$out\Rightpad.Receiver.exe")
if ($formalSections.Count -ne 5 -or (Compare-Object $formalSections $compiledSections)){throw 'Apphost mismatch'}
$formalSections|Set-Content -LiteralPath "$dir\evidence\loader.log" -Encoding ascii
# No product watcher in a temporary phone trial. Only the independent guards may own its lifecycle.
$entries=@(foreach($item in $files){
    if ($item.name -eq 'Rightpad.Recovery.exe'){continue}
    $path=if ($item.name -eq 'Rightpad.Receiver.exe'){"$f7Release\$($item.name)"}else{"$out\$($item.name)"}
    $hash=HashOf $path
    if ($item.name -notin 'Rightpad.Receiver.dll','Rightpad.Receiver.pdb' -and $hash -cne $item.hash){throw "Changed F7 dependency $($item.name)"}
    Copy-Item -LiteralPath $path -Destination $dest
    [pscustomobject]@{name=$item.name;hash=$hash}
})
AssertPackage $dest $entries
if ((HashOf "$dest\Rightpad.Receiver.dll") -cne $tested){throw 'Staging mismatch'}
$entries|ConvertTo-Json|Set-Content -LiteralPath "$dir\evidence\candidate.json" -Encoding utf8
$items=@(Get-ChildItem -LiteralPath $dest,$copy,"$dir\evidence" -File
    Get-Item -LiteralPath "$checks\Rightpad.Receiver.Tests.dll","$checks\Rightpad.Receiver.dll",$safety,$core,$PSCommandPath,
        "$PSScriptRoot\PhoneEntry.cs","$PSScriptRoot\PhoneChecks.cs","$PSScriptRoot\Phone.targets","$PSScriptRoot\F7Package.ps1")
$items|ForEach-Object {[ordered]@{path=$_.FullName;sha256=HashOf $_.FullName}}|ConvertTo-Json|Set-Content -LiteralPath "$dir\manifest.json" -Encoding utf8
Write-Output "$last receiver=$tested files=$($entries.Count) manifest=$(HashOf "$dir\manifest.json")"
