# No UAC or lookup on launch. Human confirmation in the ordinary desktop panel only.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-gamecheck-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,[switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
Assert-RightpadPathSegment $Task
$root=Get-RightpadArtifactRoot
if ($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or
    $PSVersionTable.PSVersion.Major -lt 7) {throw 'Unexpected desktop'}
$folder="$root\test-results\$Task"
$evidence="$folder\evidence"
$check="$folder\candidate\check"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
foreach ($p in $root,"$root\test-results",$folder,$evidence,"$folder\candidate",$check,"$evidence\ready.json") {Assert-GuidedPath $p}
if ((Get-FileHash -LiteralPath "$evidence\ready.json").Hash -cne $Receipt) {throw 'Receipt mismatch'}
foreach($list in 'ready','check','inputs') { Assert-GuidedInputs @(Get-Content -LiteralPath "$evidence\$list.json" -Raw | ConvertFrom-Json) }
$kit=@('CheckFrames.exe','FrameAccess.exe','FrameSimulation.exe','Rightpad.Face.GameCheck.dll',
    'Rightpad.Face.GameCheck.deps.json','Rightpad.Face.GameCheck.runtimeconfig.json')
if (Compare-Object $kit @(Get-ChildItem -LiteralPath $check -Force | ForEach-Object Name) -CaseSensitive) {throw 'Unexpected kit'}
if (Test-Path -LiteralPath "$evidence\claimed") {throw 'Already claimed'}
if (!$ShowOnce) {Write-Output 'PASS preflight package only, no launch';return}
if (![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {throw 'Ordinary interactive session required'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$check
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.ArgumentList.Add("$check\Rightpad.Face.GameCheck.dll")
$info.ArgumentList.Add('--panel')
$info.Environment['RIGHTPAD_GAME_ONCE']='PANEL'
$info.Environment['RIGHTPAD_GAME_FRAME_HASH']=(@(Get-Content -LiteralPath "$evidence\check.json" -Raw | ConvertFrom-Json) |
    Where-Object { $_.Path -ceq "$check\FrameAccess.exe" }).Hash
$info.Environment['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$child=[Diagnostics.Process]::Start($info)
try {
    $err=$child.StandardError.ReadToEndAsync()
    $offered=$false
    $closed=$false
    $result=''
    while ($null -ne ($line=$child.StandardOutput.ReadLine())) {
        if ($line -ceq 'READY guard=closed frames=120' -and !$offered) {$offered=$true;Write-Output $line}
        elseif ($line -cmatch '^BLOCK preflight -?[0-9]{1,10}$' -and !$offered) {Write-Output $line}
        elseif ($offered -and $line -cmatch '^STAGE (select|unavailable|armed|front|warm|recording|drain|released|complete)$') {Write-Output $line}
        elseif ($offered -and $line -cmatch '^STOP (ready|select|unavailable|armed|front|warm|recording|drain|released|complete) -?[0-9]{1,10}$') {Write-Output $line}
        elseif ($line -ceq 'CLOSED') {$closed=$true}
        elseif ($offered -and !$result -and $line -cmatch '^RESULT intervals=[0-9]{1,6} rate=[0-9]{1,6}\.[0-9]{2} p99ms=[0-9]{1,6}\.[0-9]{3} cue=[01]$') {$result=$line}
        else {throw 'Unexpected output'}
    }
    $child.WaitForExit()
    if (!$closed -or $child.ExitCode -ne 0 -or $err.Result.Length -or !(Test-Path -LiteralPath "$evidence\claimed")) {throw 'Incomplete exit'}
    if ($result) {Write-Output $result}
    Write-Output 'CLOSED'
} finally { $child.Dispose() }
