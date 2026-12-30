# Step 10.6. Generated controls only. No live role or device bridge.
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
$name='Rightpad.Face.Blink'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$core="$repo\windows\Rightpad.Face.Core"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$ref="$results\20261230-face-portable-r2\evidence\inputs.json"
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$core,$ref){Assert-GuidedPath $path}
if((Get-FileHash $ref).Hash -cne '653EF4FEB87A1E8AAE5BA38AA4E91604ADC6E39F4CE83C3140E271C6FAEFFE9C'){throw 'Changed 10.3 baseline'}
$pins=@{}
foreach($row in @(Get-Content $ref -Encoding utf8 -Raw|ConvertFrom-Json)){$pins[$row.Path]=$row.Hash}
$pins["$repo\windows\Rightpad.Face.TcnActions\Checks.cs"]='86150EFD3A09701406A56F409D45B3B32A2C275FACC3EF98C56F5545CB428C19'
$previous="$results\20261230-face-continuity-r5\evidence\inputs.json"
Assert-GuidedPath $previous
if((Get-FileHash $previous).Hash -cne 'B79BA844482D5227AC9CED3FB77B0B6CA8290059220BFE51DE577489F06C2F0E'){throw 'Changed recovery baseline'}
foreach($row in @(Get-Content $previous -Encoding utf8 -Raw|ConvertFrom-Json)){$pins[$row.Path]=$row.Hash}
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
$inputs=@(Get-FileHash -LiteralPath ($fixed+@($spec,$ref,$previous,$PSCommandPath)))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $folder){throw 'Wrong task root'}
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\simulation"
$scratch=New-RightpadDirectory "$folder\scratch"
$feed=New-RightpadDirectory "$scratch\empty-feed"
$shared=New-RightpadDirectory "$build\ContinuitySources"
function Set-ContinuityAnchor([string]$Code,[string]$Find,[string]$Replacement) {
    if([regex]::Matches($Code,[regex]::Escape($Find)).Count -ne 1){throw "Unrecognized code anchor $Find"}
    $Code.Replace($Find,$Replacement)
}
# Two observation points in a private copy. The old session still runs in the
# same binary with recovery disabled for the paired test and full regression.
$code=[IO.File]::ReadAllText($session)
$line='        actions.Clear(version,now,cause);'
$code=Set-ContinuityAnchor $code $line ('        ObserveBoundary(cause,loseTarget);'+[char]10+$line)
$line='        if(stable<3) return;'
$code=Set-ContinuityAnchor $code $line ('        if(RecoverBeforeManual(id)) return;'+[char]10+$line)
[IO.File]::WriteAllText("$shared\Session.cs",$code)
# The observer is after all original rejection paths but before committing
# either the eye position or the pixels. The control case has no observer.
$adapter=[IO.File]::ReadAllText($tracking)
$line='    private readonly EyeAlignment alignment=new();'
$adapter=Set-ContinuityAnchor $adapter $line ($line+[char]10+'    internal BlinkGuard? Guard {get;init;}
    internal Location Site {get;private set;}')
$line='                loss=Loss.Jump;'
$adapter=Set-ContinuityAnchor $adapter $line ($line+[char]10+'            else if(Guard?.Withhold(frame.Key,p,mesh.Support)==true)
                loss=Loss.Crop;')
$adapter=Set-ContinuityAnchor $adapter '                position=p;' '                position=p; Site=eye;'
$adapter=Set-ContinuityAnchor $adapter 'first=recent=null;' 'first=recent=null; Site=default; Guard?.Clear();'
[IO.File]::WriteAllText("$shared\Tracking.cs",$adapter)
# A one-result cap cannot establish that there wasn't a second face.
# Keep the same CPU task, corner adapter and wire. Status 1 vetoes recovery.
$py=[IO.File]::ReadAllText($worker)
$py=Set-ContinuityAnchor $py 'num_faces=1,' 'num_faces=2,'
$py=Set-ContinuityAnchor $py 'mode in ("pattern", "once")' 'mode == "pattern"'
# Only for the fixed illustrations. A rejected single mesh cannot stand
# in for an actual two-face detection in the comparison.
$line='                status, extra, values, support = corners(result.face_landmarks)'
$py=Set-ContinuityAnchor $py $line ($line+[char]10+'                if status == 1: require(len(result.face_landmarks) == 2)')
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
function Invoke-ContinuityStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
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
        Invoke-ContinuityStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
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
        Invoke-ContinuityStep reject $dotnet @("$check\$name.dll",'--panel') 64
        Invoke-ContinuityStep rejectApp "$check\$name.exe" @('--panel') 64
        Invoke-ContinuityStep offline "$check\$name.exe" @('--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Encoding utf8 -Raw
        foreach($result in 'temporal parity','safety and holders','matched stream','immediate hold','100ms expiry',
            'manual on ambiguity','input adapter','fresh delivery','r52 reproduction','independent wake','96 pause',
            'virtual 30min','real CPU locator','continuity, constructed','BLINK matched',
            'BLINK anchor','BLINK virtual','BLINK real CPU mesh'){
            if($proof -notmatch ("(?m)^PASS "+$result)){throw "Missing verification $result"}
        }
        $locators=[regex]::Matches($proof,'(?m)^MODEL pid=([0-9]+) cpu=1 locator=1\r?$')
        if($locators.Count -ne 2){throw 'Locator count'}
        foreach($match in $locators){
            if(!$proof.Contains("MODEL_EXIT pid=$($match.Groups[1].Value) ack=True forced=False code=0")){throw 'Locator exit'}
        }
        Assert-GuidedCore
        Assert-GuidedInputs $checked
        Assert-GuidedInputs $inputs
        Set-Content "$evidence\passed" -Value 'BLINK-10.6' -Encoding utf8
} finally {
    Get-ChildItem -LiteralPath $evidence -File|Get-FileHash|ConvertTo-Json|Set-Content "$folder\proof.json" -Encoding utf8
}
Write-Output "PASS $Task evidence $((Get-FileHash -LiteralPath "$folder\proof.json").Hash)"
