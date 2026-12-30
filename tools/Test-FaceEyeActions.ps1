# Purely synthetic eye-action scenarios, private deadlines, offscreen WPF.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^(20261228-face-eyeactions|20261229-face-tcnactions)-r[1-9][0-9]*$')][string]$Task)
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
$temporal=$Task -clike '20261229-face-tcnactions-r*'
$name=if ($temporal) { 'Rightpad.Face.TcnActions' } else { 'Rightpad.Face.EyeActions' }
$page=if ($temporal) { '../Rightpad.Face.EyeActions/Panel.xaml' } else { 'Panel.xaml' }
$project="$repo\windows\$name"
$spec="$project\$name.csproj"
$dotnet="$results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$core="$repo\windows\Rightpad.Face.Core"
foreach ($path in $root,$results,"$root\builds","$root\builds\windows",$project,$core,$dotnet) { Assert-GuidedPath $path }
if ((Get-FileHash -LiteralPath $dotnet).Hash -cne '0A1B7CA731245DE1F267A9C3C4D1EF8705E0821923FCDD6E0D61C31132F51240') {throw 'Wrong SDK'}
$files=@($PSCommandPath,"$PSScriptRoot\ArtifactPaths.ps1","$PSScriptRoot\Invoke-Development.ps1",
    "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1","$repo\Directory.Build.props","$repo\global.json",
    "$repo\artifact-root.txt",$spec,$dotnet,"$core\Rightpad.Face.Core.csproj")
[xml]$xml=Get-Content -LiteralPath $spec -Raw
[xml]$other=Get-Content -LiteralPath "$core\Rightpad.Face.Core.csproj" -Raw
$refs=@($xml.SelectNodes('//ProjectReference'))
if ($refs.Count -ne 1 -or $refs[0].Include -cne '../Rightpad.Face.Core/Rightpad.Face.Core.csproj' -or
    $xml.SelectSingleNode('//Import|//Reference|//UsingTask|//Target|//PackageReference|//Content') -or
    $other.SelectSingleNode('//ItemGroup|//Import|//Target|//UsingTask') -or
    $xml.Project.PropertyGroup.EnableDefaultCompileItems -cne 'false' -or
    $xml.Project.PropertyGroup.EnableDefaultPageItems -cne 'false' -or
    $xml.SelectNodes('//Page').Count -ne 1 -or $xml.SelectSingleNode('//Page').Include -cne $page) {throw 'Unexpected component'}
$links=@('../Rightpad.Face.Binocular/Contract.cs','../Rightpad.Face.Binocular/EyeCrop.cs',
    '../Rightpad.Face.Binocular/Lamps.cs','../Rightpad.Face.Binocular/Segments.cs',
    '../Rightpad.Face.PersonalFit/Signals.cs','../Rightpad.Face.Manager/DeadlineWake.cs',
    '../Rightpad.Face.Validation/KeyDirectory.cs','Actions.cs','Bindings.cs','Session.cs','Checks.cs',
    'Panel.cs','Panel.Simulation.cs','Panel.Layout.cs','Panel.Editor.cs','PanelChecks.cs','Program.cs')
if ($temporal) {
    $links=@('../Rightpad.Face.Tcn/State.cs','../Rightpad.Face.Binocular/EyeCrop.cs',
        '../Rightpad.Face.Binocular/Segments.cs','../Rightpad.Face.Binocular/Contract.cs',
        '../Rightpad.Face.Manager/DeadlineWake.cs','../Rightpad.Face.Validation/KeyDirectory.cs',
        '../Rightpad.Face.EyeActions/Bindings.cs','../Rightpad.Face.EyeActions/Actions.cs',
        '../Rightpad.Face.EyeActions/Session.cs','../Rightpad.Face.EyeActions/Panel.cs',
        '../Rightpad.Face.EyeActions/Panel.Layout.cs','../Rightpad.Face.EyeActions/Panel.Editor.cs',
        '../Rightpad.Face.EyeActions/Panel.Simulation.cs','../Rightpad.Face.EyeActions/PanelChecks.cs',
        'TemporalActions.cs','Program.cs','Checks.cs')
    if ($xml.Project.PropertyGroup.EnableDefaultItems -cne 'false' -or
        $xml.Project.PropertyGroup.DefineConstants -cne '$(DefineConstants);TCN_ACTIONS' -or
        (Get-FileHash -LiteralPath "$repo\windows\Rightpad.Face.Tcn\State.cs").Hash -cne
        '93B418DCE58741D9558E5752878295B2061688790D6647405A3784536D9A78AF') {throw 'Unexpected temporal decision path'}
}
$common=@('ExampleObservation.cs','ExampleSession.cs','ExampleSession.Facts.cs','ExampleSession.Safety.cs','ExampleSession.Trial.cs',
    'FaceEvaluator.cs','FaceEvaluator.Safety.cs','FacePlan.cs','SimulatedInputs.cs')
if (Compare-Object $links @($xml.SelectNodes('//Compile') | ForEach-Object Include) -CaseSensitive) {throw 'Source list'}
if (Compare-Object $common @(Get-ChildItem -LiteralPath $core -File -Filter *.cs | ForEach-Object Name) -CaseSensitive) {throw 'Unexpected shared code'}
$sources=@($links | ForEach-Object {[IO.Path]::GetFullPath("$project\$_")})+@($common | ForEach-Object {"$core\$_"})+@([IO.Path]::GetFullPath("$project\$page"))
$forbidden='SendInput|SetCursorPos|mouse_event|keybd_event|GetAsyncKeyState|SetWindowsHookEx|VirtualHid|ViGEm|UdpClient|Socket\(|HttpClient|NamedPipe|MediaCapture|TinyVideo|PersonalModel|CurrentB|OnnxRuntime|Process\.Start|Clipboard\.|Rightpad\.Receiver'
if (Select-String -LiteralPath $sources -Pattern $forbidden) {throw 'Unexpected input, capture, model or output path'}
if (Select-String -LiteralPath @($sources | Where-Object {$_ -notlike '*\DeadlineWake.cs'}) -Pattern 'DllImport|LibraryImport') {throw 'Unexpected interop'}
if ($temporal -and (Select-String -LiteralPath $sources -Pattern 'rightpad-personal|LocalStore|OpenTcnStream|Environment\.GetFolderPath|File\.Read|LoadLibrary|GetProcAddress')) {
    throw 'Unexpected external source'
}
$inputs=@(Get-FileHash -LiteralPath ($files+$sources))
Assert-GuidedInputs $inputs
$created=& "$PSScriptRoot\Invoke-Development.ps1" -Action NewTask -Task $Task -Configuration Release
if ($created -cne $folder) {throw 'Wrong task root'}
$evidence="$folder\evidence"
$check=New-RightpadDirectory "$folder\candidate\simulation"
$scratch=New-RightpadDirectory "$folder\scratch"
$feed=New-RightpadDirectory "$scratch\empty-feed"
$inputs | ConvertTo-Json | Set-Content -LiteralPath "$evidence\inputs.json" -Encoding utf8
$envs=@{
    'TEMP'=$scratch; 'TMP'=$scratch; 'DOTNET_CLI_HOME'=$scratch; 'NUGET_PACKAGES'="$scratch\packages"
    'DOTNET_CLI_TELEMETRY_OPTOUT'='1'; 'DOTNET_NOLOGO'='1'; 'DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE'='1'
    'DOTNET_GENERATE_ASPNET_CERTIFICATE'='false'; 'DOTNET_ADD_GLOBAL_TOOLS_TO_PATH'='false'
    'DOTNET_PROCESSOR_COUNT'='2'; 'MSBUILDDISABLENODEREUSE'='1'
}
function Invoke-EyeActionsStep([string]$Step,[string]$Tool,[string[]]$Arguments,[int[]]$Expected=@(0)) {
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
        Invoke-EyeActionsStep build $dotnet @('build',$spec,'-c','Release','-m:1','-nr:false','--disable-build-servers',
            "-p:RightpadArtifactScope=$Task","-p:RestoreSources=$feed",'-p:UseSharedCompilation=false',
            '-p:RestoreDisableParallel=true','-p:BuildInParallel=false','-p:NuGetAudit=false')
        $bin="$build\$name\bin\Release\net10.0-windows\win-x64"
        $kit=@("$name.exe","$name.dll","$name.deps.json","$name.runtimeconfig.json",'Rightpad.Face.Core.dll')
        foreach ($leaf in $kit) { [IO.File]::Copy("$bin\$leaf","$check\$leaf",$false) }
        $checked=@(Get-ChildItem -LiteralPath $check -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName})
        $checked | ConvertTo-Json | Set-Content -LiteralPath "$evidence\check.json" -Encoding utf8
        $deps=Get-Content -LiteralPath "$check\$name.deps.json" -Raw | ConvertFrom-Json -AsHashtable
        if (Compare-Object @("$name/1.0.0",'Rightpad.Face.Core/1.0.0') @($deps.libraries.Keys) -CaseSensitive) {throw 'Unexpected dependency'}
        Assert-GuidedInputs $inputs
        Invoke-EyeActionsStep reject $dotnet @("$check\$name.dll",'--panel') 64
        Invoke-EyeActionsStep rejectApp "$check\$name.exe" @('--panel') 64
        Invoke-EyeActionsStep offline "$check\$name.exe" @('--verify')
        $proof=Get-Content -LiteralPath "$evidence\offline.log" -Raw
        $renders=if ($temporal) {14} else {12}
        if ($temporal) {
            if ($proof -notmatch 'PASS TCN actions, generated inputs and memory only' -or
                $proof -notmatch 'PASS temporal parity' -or $proof -notmatch 'PASS safety and holders') {throw 'Incomplete TCN simulation'}
        } elseif ($proof -notmatch 'PASS complete, artificial scores only' -or
            $proof -notmatch '93750 free-light comparisons') {throw 'Incomplete original simulation'}
        if ($proof -notmatch "PASS split panel $renders renders" -or $proof -notmatch 'PASS live dispatcher' -or
            @((Get-ChildItem -LiteralPath $evidence -File -Filter *.png)).Count -ne $renders -or
            [regex]::Matches($proof,'(?m)^TIMER ').Count -ne 4) {throw 'Incomplete simulation'}
        Assert-GuidedInputs $checked
        if (Compare-Object $kit @(Get-ChildItem -LiteralPath $check -Force | ForEach-Object Name) -CaseSensitive) {throw 'Unexpected kit'}
} finally {
    Get-ChildItem -LiteralPath $evidence -File | ForEach-Object {Get-FileHash -LiteralPath $_.FullName} |
        ConvertTo-Json | Set-Content -LiteralPath "$folder\evidence.json" -Encoding utf8
    Assert-GuidedInputs $inputs
}
Write-Output "Completed isolated simulation $Task"
