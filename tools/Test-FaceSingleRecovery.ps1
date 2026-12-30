# Step 10.10. Generated controls only. No live role or device bridge.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-continuity-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$repo=$RightpadSourceRoot
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $repo -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Local x64 shell required'}
Assert-RightpadPathSegment $Task
$results="$root\test-results"
$folder="$results\$Task"
$build="$root\builds\windows\$Task"
if((Test-Path -LiteralPath $folder) -or (Test-Path -LiteralPath $build)){throw 'Fresh job required'}
$name='Rightpad.Face.SingleRecovery'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$core="$repo\windows\Rightpad.Face.Core"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$ref="$results\20261230-face-continuity-r13\evidence\inputs.json"
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$core,$ref){Assert-GuidedPath $path}
if((Get-FileHash $ref).Hash -cne '151DF6AA6DC544B8F6EDFF16758E2ED37AB930ADF489DABA24325EF4F76CF35E'){throw 'Changed 10.6 baseline'}
$pins=@{}
foreach($row in @(Get-Content $ref -Encoding utf8 -Raw|ConvertFrom-Json)){$pins[$row.Path]=$row.Hash}
$session="$repo\windows\Rightpad.Face.EyeActions\Session.cs"
$worker="$PSScriptRoot\Rightpad.Face.Demonstration\locator.py"
[xml]$xml=Get-Content -LiteralPath $spec -Raw -Encoding utf8
if($xml.SelectSingleNode('//Import|//UsingTask|//Content|//Target|//PackageReference|//Reference|//Page') -or
   $xml.SelectSingleNode('//EnableDefaultItems').InnerText -cne 'false' -or
   $xml.SelectSingleNode('//EnableDefaultCompileItems').InnerText -cne 'false' -or
   $xml.SelectNodes('//ProjectReference').Count -ne 1 -or
   $xml.SelectSingleNode('//ProjectReference').Include -cne '../Rightpad.Face.Core/Rightpad.Face.Core.csproj'){
    throw 'Unexpected dependency'
}
$src=@($xml.SelectNodes('//Compile')|ForEach-Object {
    if($_.Include -cin '$(ContinuitySources)/Session.cs','$(ContinuitySources)/Tracking.cs'){return}
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.cs|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.cs)$'){throw 'Source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$src+=@(Get-ChildItem -LiteralPath $core -File|Where-Object Extension -in '.cs','.csproj'|ForEach-Object FullName)
$tracking="$repo\windows\Rightpad.Face.Continuity\Tracking.cs"
$src+=@($session,$worker,$tracking)
$fixed=$src+@($dotnet,"$repo\artifact-root.txt","$repo\global.json","$repo\Directory.Build.props",
    "$repo\Directory.Build.targets","$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1")
foreach($file in $fixed){
    Assert-GuidedPath $file
    if(!$file.StartsWith("$project\") -and (Get-FileHash -LiteralPath $file).Hash -cne $pins[$file]){
        throw "Unexpected shared source $file"
    }
}
$no='SendInput|SetCursorPos|mouse_event|keybd_event|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|HttpClient|MediaCapture|TinyVideo|OnnxRuntime|LocalStore|OpenTcnStream|rightpad-personal|Rightpad\.Receiver|Rightpad\.Face\.Camera|torch\.|RIGHTPAD_TAIL_INSTANCE'
if(Select-String -LiteralPath $src -Pattern $no){throw 'Non-fixture path'}
Assert-GuidedCore
$inputs=@(Get-FileHash -LiteralPath ($fixed+@($spec,$ref,$PSCommandPath)))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $folder){throw 'Wrong task root'}
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\simulation"
$scratch=New-RightpadDirectory "$folder\scratch"
$feed=New-RightpadDirectory "$scratch\empty-feed"
$shared=New-RightpadDirectory "$build\ContinuitySources"
function Set-SingleAnchor([string]$Code,[string]$Find,[string]$Replacement) {
    if([regex]::Matches($Code,[regex]::Escape($Find)).Count -ne 1){throw "Unrecognized code anchor $Find"}
    $Code.Replace($Find,$Replacement)
}
# Two observation points in a private copy. The old session still runs in the
# same binary with recovery disabled for the paired test and full regression.
$code=[IO.File]::ReadAllText($session)
$line='        actions.Clear(version,now,cause);'
$code=Set-SingleAnchor $code $line ('        ObserveBoundary(cause,loseTarget);'+[char]10+$line)
$line='        if(stable<3) return;'
$code=Set-SingleAnchor $code $line ('        if(RecoverBeforeManual(id)) return;'+[char]10+$line)
[IO.File]::WriteAllText("$shared\Session.cs",$code)
# The observer is after all original rejection paths but before committing
# either the eye position or the pixels. The control case has no observer.
$adapter=[IO.File]::ReadAllText($tracking)
$line='    private readonly EyeAlignment alignment=new();'
$adapter=Set-SingleAnchor $adapter $line ($line+[char]10+'    internal BlinkGuard? Guard {get;init;}
    internal Location Site {get;private set;}')
$line='                loss=Loss.Jump;'
$adapter=Set-SingleAnchor $adapter $line ($line+[char]10+'            else if(Guard?.Withhold(frame.Key,p,mesh.Support)==true)
                loss=Loss.Crop;')
$adapter=Set-SingleAnchor $adapter '                position=p;' '                position=p; Site=eye;'
$adapter=Set-SingleAnchor $adapter 'first=recent=null;' 'first=recent=null; Site=default; Guard?.Clear();'
# Keep the paired regression unmodified. The single lane opts into a
# continuity veto on an unbroken jump, before committing the new position.
if((Get-FileHash "$shared\Session.cs").Hash -cne 'C66B2D103C0B395E3B19B371B6012BAD8F68FF2D7DA0A0AB662DFA433BC697C5'){
    throw 'Session differs from 10.7'
}
if([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($adapter))) -cne
    '34EAEC727B54D4B0FA938C5E1B4504BF70B3BAF8DC413F5B76490E24B8273B04'){throw 'Changed blink adapter'}
$line='    internal BlinkGuard? Guard {get;init;}'
$adapter=Set-SingleAnchor $adapter $line ($line+[char]10+'    internal SingleRecovery? Single {get;init;}')
$line='                loss=Loss.Crop;'
$adapter=Set-SingleAnchor $adapter $line ($line+[char]10+'            else if(Single?.Discontinuous(frame.Key,p)==true)
                loss=Loss.Jump;')
# A constructed ticket and its crop use the same session clock. No
# deadline is bypassed, including during deterministic boundary tests.
if([regex]::Matches($adapter,'Time\.Now').Count -ne 3){throw 'Unexpected clock sites'}
$adapter=$adapter.Replace('Time.Now','(Single?.Now??Time.Now)')
[IO.File]::WriteAllText("$shared\Tracking.cs",$adapter)
# The exact 9.8/11/12.6/10.3 worker with only the live role disabled.
if((Get-FileHash $worker).Hash -cne 'C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB'){
    throw 'Expected historical single-face source'
}
$py=[IO.File]::ReadAllText($worker)
if(!$py.Contains('running_mode=v.RunningMode.VIDEO, num_faces=1,')){throw 'Wrong cap'}
$py=Set-SingleAnchor $py 'mode in ("pattern", "once")' 'mode == "pattern"'
[IO.File]::WriteAllText("$check\locator.py",$py)
$inputs+=@(Get-FileHash -LiteralPath "$shared\Session.cs","$shared\Tracking.cs","$check\locator.py")
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'
}
function Invoke-SingleStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
    Write-Output "Starting $Step"
    $info=[Diagnostics.ProcessStartInfo]::new($Tool)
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
        $timeout=!$child.WaitForExit($(if($Step -eq "offline"){205000}else{60000}))
        if ($timeout) { $child.Kill($true); $child.WaitForExit() }
        $log=$output.GetAwaiter().GetResult()+$errors.GetAwaiter().GetResult()
        [IO.File]::WriteAllText("$evidence\$Step.log",$log)
        Write-Output $log
        [ordered]@{ Step=$Step; Pid=$child.Id; BeginUtc=$child.StartTime.ToUniversalTime()
            EndUtc=$child.ExitTime.ToUniversalTime(); Exited=$child.HasExited; Code=$child.ExitCode
            TimedOut=$timeout } | ConvertTo-Json -Compress | Add-Content -LiteralPath "$evidence\processes.jsonl" -Encoding utf8
        if ($timeout -or !$child.HasExited -or $child.ExitCode -notin $Expected) { throw "Failed step $Step" }
    } finally { $child.Dispose() }
}
try {
        Invoke-SingleStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            "-p:RightpadArtifactScope=$Task","-p:ContinuitySources=$shared","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
            '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        $kit=@("$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Core.dll')
        foreach ($leaf in $kit) { [IO.File]::Copy("$bin\$leaf","$check\$leaf",$false) }
        $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
        $deps=Get-Content -LiteralPath "$check\$name.deps.json" -Raw | ConvertFrom-Json -AsHashtable
        if (Compare-Object @("$name/1.0.0",'Rightpad.Face.Core/1.0.0') @($deps.libraries.Keys) -CaseSensitive) {throw 'Unexpected dependency'}
        Assert-GuidedInputs $inputs
        Invoke-SingleStep reject $dotnet @("$check\$name.dll",'--panel') 64
        Invoke-SingleStep rejectApp "$check\$name.exe" @('--panel') 64
        Invoke-SingleStep offline "$check\$name.exe" @('--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Encoding utf8 -Raw
        foreach($result in 'temporal parity','safety and holders','matched stream','immediate hold','100ms expiry',
            'manual on ambiguity','input adapter','fresh delivery','r52 reproduction','independent wake','96 pause',
            'virtual 30min','BLINK matched','BLINK anchor','BLINK virtual','BLINK real CPU mesh',
            'SINGLE release','SINGLE notice','SINGLE jump','SINGLE CPU','SINGLE shifted','SINGLE pause','SINGLE limits','SINGLE complete'){
            if($proof -notmatch ("(?m)^PASS "+$result)){throw "Missing verification $result"}
        }
        $locators=[regex]::Matches($proof,'(?m)^MODEL pid=([0-9]+) cpu=1 locator=1\r?$')
        if($locators.Count -ne 1){throw 'Locator count'}
        foreach($match in $locators){
            if(!$proof.Contains("MODEL_EXIT pid=$($match.Groups[1].Value) ack=True forced=False code=0")){throw 'Locator exit'}
        }
        Assert-GuidedCore
        Assert-GuidedInputs $checked
        Assert-GuidedInputs $inputs
        Set-Content "$evidence\passed" -Value 'SINGLE-10.10' -Encoding utf8
} finally {
    Get-ChildItem -LiteralPath $evidence -File|Get-FileHash|ConvertTo-Json|Set-Content "$folder\proof.json" -Encoding utf8
}
Write-Output "PASS $Task evidence $((Get-FileHash -LiteralPath "$folder\proof.json").Hash)"
