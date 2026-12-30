# Authorized offline analysis only. Results go to the caller, never to build evidence.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-ease-r[1-9][0-9]*$')][string]$Task,
      [Parameter(Mandatory)][ValidateSet('Diagnose','Compare','Final')][string]$Action)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Local PowerShell x64 required'}
Assert-RightpadPathSegment $Task
$base="$root\test-results\$Task"
$dest="$base\candidate\once"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$inputs=@(Get-Content -LiteralPath "$base\evidence\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
$files=@(Get-Content -LiteralPath "$base\evidence\outputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
foreach($p in $root,"$root\test-results",$base,"$base\candidate",$dest,"$base\scratch","$base\evidence"){Assert-GuidedPath $p}
if($inputs.Count -lt 10 -or $PSCommandPath -notin $inputs.Path -or $dotnet -notin $inputs.Path -or
    $files.Count -ne 14 -or @(Compare-Object ($files.Path) (Get-ChildItem -LiteralPath $dest -Force).FullName).Count){throw 'Package mismatch'}
Assert-GuidedInputs $inputs
Assert-GuidedInputs $files
if($Action -ne 'Diagnose'){Assert-EaseIdle}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.WorkingDirectory=$dest
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.RedirectStandardOutput=$true
$info.RedirectStandardError=$true
$info.Environment['CUDA_VISIBLE_DEVICES']='-1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$info.Environment['TEMP']=$info.Environment['TMP']="$base\scratch"
$info.Environment['RIGHTPAD_EASE']='--'+$Action.ToLowerInvariant()
$info.ArgumentList.Add("$dest\Rightpad.Face.Ease.dll")
$info.ArgumentList.Add($info.Environment['RIGHTPAD_EASE'])
$p=[Diagnostics.Process]::Start($info)
try {
    $output=$p.StandardOutput.ReadToEndAsync()
    $errors=$p.StandardError.ReadToEndAsync()
    if(!$p.WaitForExit(420000)){$p.Kill($true);$p.WaitForExit();throw 'Offline timeout'}
    if($p.ExitCode -ne 0 -or $errors.Result.Length -gt 0){
        if($errors.Result -match '^STOP [A-Za-z0-9.]+[\r\n]*$'){Write-Output $errors.Result.Trim()}
        throw "Offline check failed, exit $($p.ExitCode)"
    }
    Assert-GuidedInputs $inputs
    Assert-GuidedInputs $files
    Write-Output $output.Result.TrimEnd()
} finally {$p.Dispose()}
