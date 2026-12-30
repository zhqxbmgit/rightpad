# Explicit, short interactive rehearsal only. Never invoked by the build or offline regression.
param(
    [Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-safety-r[1-9][0-9]*$')][string]$Task,
    [ValidateRange(1,9)][int]$Attempt=1
)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'ArtifactPaths.ps1')
$root=Get-RightpadArtifactRoot
if ($root -ine 'C:\rightpad-artifacts' -or $args.Count -or ![Environment]::UserInteractive) {throw 'Local desktop only'}
$folder=Join-Path $root "test-results\$Task"
$proof=Join-Path $folder 'evidence'
$log=Join-Path $proof "desktop-$Attempt.log"
$out=Join-Path $root "builds\windows\$Task\Rightpad.Face.SafetyCheck\bin\Release\net10.0-windows"
$manifest=Join-Path $folder 'manifest.json'
if (Test-Path -LiteralPath $log) {throw 'This attempt is already used'}
$saved=@{}
foreach ($entry in (Get-Content -LiteralPath $manifest -Raw -Encoding utf8 | ConvertFrom-Json)) {
    $saved.Add($entry.path,$entry.sha256)
}
$names='Rightpad.Face.Core.dll','Rightpad.Face.Core.pdb','Rightpad.Receiver.dll','Rightpad.Receiver.pdb',
    'Rightpad.Face.SafetyCheck.dll','Rightpad.Face.SafetyCheck.exe','Rightpad.Face.SafetyCheck.pdb',
    'Rightpad.Face.SafetyCheck.runtimeconfig.json','Rightpad.Face.SafetyCheck.deps.json'
if (Compare-Object $names @(Get-ChildItem -LiteralPath $out -Force | Select-Object -ExpandProperty Name)) {
    throw 'Unexpected rehearsal payload'
}
foreach($file in @($names | ForEach-Object {Join-Path $out $_}) + @("$proof\check.log","$proof\phone-frames.txt",$PSCommandPath)) {
    if ((Get-FileHash -LiteralPath $file).Hash -cne $saved[$file]) {throw 'Changed or missing fixture'}
}
if ((Get-Content -LiteralPath "$proof\check.log" -Tail 1) -notmatch '^PASS receiver runtime [0-9]+, combined [0-9]+$') {
    throw 'Complete offline regression required'
}
$start=[Diagnostics.ProcessStartInfo]::new((Join-Path $out 'Rightpad.Face.SafetyCheck.exe'))
$start.WorkingDirectory=$out
$start.CreateNoWindow=$true
$start.UseShellExecute=$false
$start.RedirectStandardOutput=$start.RedirectStandardError=$true
$start.ArgumentList.Add('--desktop-check')
$start.ArgumentList.Add($Task)
$start.Environment['DOTNET_ROOT']=Join-Path $root 'test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404'
$start.Environment['TEMP']=$start.Environment['TMP']=Join-Path $root "builds\windows\$Task\tmp"
$start.Environment['DOTNET_PROCESSOR_COUNT']='2'
@("task=$Task attempt=$Attempt","kit=$((Get-FileHash -LiteralPath $manifest).Hash)",
    "launcher=$((Get-FileHash -LiteralPath $PSCommandPath).Hash)") | Set-Content -LiteralPath $log -Encoding utf8
$child=[Diagnostics.Process]::Start($start)
try {
    $stdout=$child.StandardOutput.ReadToEndAsync()
    $stderr=$child.StandardError.ReadToEndAsync()
    if (!$child.WaitForExit(22000)) {
        # Only this freshly created child handle. Its private jobs close on exit.
        $child.Kill()
        $child.WaitForExit(3000) | Out-Null
        Add-Content -LiteralPath $log -Value 'STOP interactive rehearsal watchdog'
    }
    if (!$child.HasExited) {throw 'The rehearsal did not finish'}
    $text=$stdout.Result
    @($text,$stderr.Result,"CLOSED pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)") |
        Add-Content -LiteralPath $log -Encoding utf8
    Get-Content -LiteralPath $log -Encoding utf8
    if ($child.ExitCode -ne 0 -or $stderr.Result.Length -or $text -notmatch '(?m)^PASS interactive desktop ') {
        throw 'Desktop rehearsal incomplete'
    }
} finally { $child.Dispose() }
