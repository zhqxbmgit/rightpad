# Step 10.8. Generated controls only. No live role or device bridge.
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
$name='Rightpad.Face.LocatorStudy'
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$core="$repo\windows\Rightpad.Face.Core"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$ref="$results\20261230-face-continuity-r13\evidence\inputs.json"
$latest="$results\20261230-face-portable-r10\evidence\inputs.json"
foreach($path in $root,$results,"$root\builds","$root\builds\windows",$project,$spec,$core,$ref,$latest){Assert-GuidedPath $path}
if((Get-FileHash $ref).Hash -cne '151DF6AA6DC544B8F6EDFF16758E2ED37AB930ADF489DABA24325EF4F76CF35E' -or
   (Get-FileHash $latest).Hash -cne '6A94EBBC8DAF03A46E9304FAD34ADB17C7652146DA00AB6F0EBFA4DBC807CFA2'){throw 'Changed baseline'}
$pins=@{}
foreach($row in @(Get-Content $ref -Encoding utf8 -Raw|ConvertFrom-Json)){$pins[$row.Path]=$row.Hash}
$timer="$repo\windows\Rightpad.Face.WideReview\Retest.cs"
$pins[$timer]=@(Get-Content $latest -Encoding utf8 -Raw|ConvertFrom-Json|Where-Object Path -EQ $timer)[0].Hash
$shared="$root\builds\windows\20261230-face-continuity-r13\ContinuitySources"
$session="$shared\Session.cs"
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
    if($_.Include -ceq '$(ContinuitySources)/Session.cs'){return}
    if($_.Include -cnotmatch '^(?:[A-Za-z.]+\.cs|\.\./Rightpad\.Face\.[A-Za-z]+/[A-Za-z.]+\.cs)$'){throw 'Source'}
    [IO.Path]::GetFullPath("$project\$($_.Include)")
})
$src+=@(Get-ChildItem -LiteralPath $core -File|Where-Object Extension -in '.cs','.csproj'|ForEach-Object FullName)
$src+=@($session,$worker)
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
# Only technical manifests and the named Python source in historical kits.
# No directory walk, app launch, inference or validation of any other kit file.
$plain='C0707DD1C943FE2CA7DEA6603F5586EC42E66C9527136ECB4DD33EC491D1A4CB'
$probe='F78E2489B2947C9E69569DC66719F386F2747D22B05283623F2016C7D5FED92B'
$review='8DFD07A970E379B87B0A0D5A63C342D0DF72756019F7D700FC024F6C87852A4A'
$history=@(
    '9.8 29-face-archive-r4 once ready','11 29-face-onsetactions-r2 once ready',
    '12.2 29-face-portable-r48 once check','12.5 29-face-portable-r58 once check',
    '12.6 29-face-portable-r59 once check','13.2a 29-face-portable-r67 Live kits',
    '13.2b 29-face-portable-r68 Live kits','13.2probe 29-face-portable-r70 Live kits',
    '10.3 30-face-portable-r2 once kits','10.5 30-face-portable-r3 once kits',
    '10.7 30-face-portable-r10 once kits'
)
$oldInputs=@()
$historyRows=foreach($item in $history){
    $step,$suffix,$role,$list=$item.Split(' ')
    $old="$results\202612$suffix"
    $file="$old\candidate\$role\locator.py"
    $manifest="$old\evidence\$list.json"
    $sources="$old\evidence\inputs.json"
    foreach($path in $file,$manifest,$sources){Assert-GuidedPath $path}
    $oldInputs+=@($file,$manifest,$sources)
    $row=@(Get-Content $manifest -Encoding utf8 -Raw|ConvertFrom-Json|Where-Object Path -EQ $file)
    $expected=if($step -eq '13.2probe'){$probe}elseif($step -in '10.5','10.7'){$review}else{$plain}
    $cap=if($expected -ceq $review){2}else{1}
    $code=[IO.File]::ReadAllText($file)
    if($row.Count -ne 1 -or $row[0].Hash -cne $expected -or (Get-FileHash $file).Hash -cne $expected -or
        !$code.Contains("running_mode=v.RunningMode.VIDEO, num_faces=$cap,")){throw "Historical source mismatch $step"}
    if($step -eq '13.2probe'){$diagnostic=$code}
    if($cap -eq 2 -and $code -cne $diagnostic.Replace('num_faces=1,','num_faces=2,')){throw 'More than one difference'}
    $links=@(Get-Content $sources -Encoding utf8 -Raw|ConvertFrom-Json|Where-Object Path -Match '\\(FrameBridge|EyeAlignment|PixelKernel|EyeCrop|Tracking|Session|Locator|Recognition|Retest)\.cs$')
    [ordered]@{step=$step; cap=$cap; path=$file; hash=$expected; buildInputs=$links}
}
$inputs=@(Get-FileHash -LiteralPath (($fixed+@($spec,$ref,$latest,$PSCommandPath)+$oldInputs)|Sort-Object -Unique))
Assert-GuidedInputs $inputs
if((& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release) -cne $folder){throw 'Wrong task root'}
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\simulation"
$scratch=New-RightpadDirectory "$folder\scratch"
$feed=New-RightpadDirectory "$scratch\empty-feed"
$historyRows|ConvertTo-Json -Depth 6|Set-Content -LiteralPath "$evidence\history.json" -Encoding utf8
function Set-LocatorAnchor([string]$Code,[string]$Find,[string]$Replacement) {
    if([regex]::Matches($Code,[regex]::Escape($Find)).Count -ne 1){throw "Unrecognized code anchor $Find"}
    $Code.Replace($Find,$Replacement)
}
# The same generated worker is run sequentially in two private directories.
# Keep production transport stamps, pin only the offline VIDEO time base.
$py=[IO.File]::ReadAllText($worker)
$py=Set-LocatorAnchor $py 'mode in ("pattern", "once")' 'mode == "pattern"'
$py=Set-LocatorAnchor $py 'num_faces=1,' 'num_faces=cap,'
$py=Set-LocatorAnchor $py 'root = Path(sys.executable).parent' 'root = Path(sys.executable).parent
cap = {"cap1": 1, "cap2": 2}[Path.cwd().name]
counts = bytearray([cap])'
$py=Set-LocatorAnchor $py 'task.detect_for_video(image, stamp)' 'task.detect_for_video(image, num * 20)'
$line='                status, extra, values, support = corners(result.face_landmarks)'
$py=Set-LocatorAnchor $py $line ('                counts.extend(struct.pack("<Bq", len(result.face_landmarks), max(1, (ended-began)*1000000//freq)))'+[char]10+$line)
$py=Set-LocatorAnchor $py '    send(b"DONE")' '    with open("counts.bin", "xb") as out:
        out.write(counts)
    send(b"DONE")'
[IO.File]::WriteAllText("$check\locator.py",$py)
$inputs+=@(Get-FileHash -LiteralPath "$check\locator.py")
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'CUDA_VISIBLE_DEVICES'='-1'; 'RIGHTPAD_TAIL_INSTANCE'=''
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'
}
function Invoke-LocatorStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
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
        Invoke-LocatorStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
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
        Invoke-LocatorStep reject $dotnet @("$check\$name.dll",'--panel') 64
        Invoke-LocatorStep rejectApp "$check\$name.exe" @('--panel') 64
        Invoke-LocatorStep offline "$check\$name.exe" @('--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Encoding utf8 -Raw
        foreach($result in 'stop same','fixed replay','paired inputs','paired CPU locator'){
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
        Set-Content "$evidence\passed" -Value 'LOCATOR-10.8' -Encoding utf8
} finally {
    Get-ChildItem -LiteralPath $evidence -File|Get-FileHash|ConvertTo-Json|Set-Content "$folder\proof.json" -Encoding utf8
}
Write-Output "PASS $Task evidence $((Get-FileHash -LiteralPath "$folder\proof.json").Hash)"
