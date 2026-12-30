# Default preflight only. A new user-authorized session also requires -ShowOnce.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
. "$PSScriptRoot\Rightpad.Face.Ease\Compute.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
$folder="$root\test-results\$Task"
$ev="$folder\evidence"
$once="$folder\candidate\once"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$kit=@('teach.py','model.py','alignment.py','r4_alignment.py','selection.py','Rightpad.Face.Portable.dll','Rightpad.Face.Keep.dll',
    'Rightpad.Face.Keep.deps.json','Rightpad.Face.Keep.runtimeconfig.json','Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$once,"$ev\ready.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$ev\ready.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$expected=@($kit|ForEach-Object{"$once\$_"})+@("$ev\inputs.json","$ev\generated.log","$ev\cold.log",$PSCommandPath,$dotnet)
$manifest=@(Get-Content -LiteralPath "$ev\ready.json" -Raw -Encoding utf8|ConvertFrom-Json)
if((Compare-Object $expected $manifest.Path) -or
    (Compare-Object $kit @(Get-ChildItem -LiteralPath $once -Force | ForEach-Object Name) -CaseSensitive) -or
    (Test-Path -LiteralPath "$ev\claimed")){throw 'Already used or changed kit'}
Assert-GuidedInputs $manifest
Assert-GuidedInputs @(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
foreach($pattern in '^PASS generated onset','^TRAINER_EXIT pid=[0-9]+ ack=True forced=False code=0'){
    if(!(Select-String -LiteralPath "$ev\generated.log" -Pattern $pattern)){throw 'Incomplete checks'}
}
if(!(Select-String -LiteralPath "$ev\cold.log" -Pattern '^PASS cold reload')){throw 'Missing cold proof'}
if(!$ShowOnce){
    Write-Output 'PASS fixed recipe, generated selection and rollback, no personal data or devices opened'
    return
}
Assert-EaseIdle
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Ordinary interactive session required'}
function New-KeepStart([string]$Mode){
    $info=[Diagnostics.ProcessStartInfo]::new($dotnet)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WorkingDirectory=$once
    $info.RedirectStandardOutput=$info.RedirectStandardError=$true
    $info.RedirectStandardInput=$true
    $info.ArgumentList.Add("$once\Rightpad.Face.Keep.dll")
    $info.ArgumentList.Add($Mode)
    $info.Environment['RIGHTPAD_KEEP_ONCE']=$Mode
    $info.Environment['RIGHTPAD_TAIL_INSTANCE']=''
    $info.Environment['CUDA_VISIBLE_DEVICES']='-1'
    $info.Environment['DOTNET_PROCESSOR_COUNT']='2'
    $info.Environment['TEMP']=$info.Environment['TMP']="$folder\scratch"
    [Diagnostics.Process]::Start($info)
}
$release="$ev\release.log"
$child=New-KeepStart '--confirm'
$proof=''
$state=0
$done=$false
try{
    $child.StandardInput.Close()
    $err=$child.StandardError.ReadToEndAsync()
    while($null -ne ($line=$child.StandardOutput.ReadLine())){
        if($state -eq 0 -and $line -cmatch '^TRAINER pid=([1-9][0-9]*)$'){$trainer=$Matches[1];$state=1}
        elseif($state -eq 1 -and $line -ceq "TRAINER_EXIT pid=$trainer ack=True forced=False code=0"){$state=2}
        elseif($state -eq 2 -and $line -ceq 'READY save'){$state=3}
        elseif($state -eq 3 -and $line -ceq 'READY enable'){$state=4}
        elseif($state -eq 4 -and $line -cmatch '^ACTIVE ([A-F0-9]{64})$'){
            $proof=$Matches[1]
            $line='ACTIVE verified'
            $state=5
        }elseif(($state -eq 3 -and $line -ceq 'NO save') -or ($state -in 3,4 -and $line -ceq 'SAVED only')){$state=5}
        elseif($state -eq 5 -and $line -ceq 'CLOSED'){$state=6}
        else{throw 'Unexpected stage'}
        Write-Output $line
        if($line -cmatch '^TRAINER_EXIT '){Add-Content -LiteralPath $release -Value $line -Encoding utf8}
    }
    $child.WaitForExit()
    Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
    if($child.ExitCode -ne 0 -or $err.Result.Length -or $state -ne 6){
        if($err.Result -cmatch '^STOP [a-z]+ [A-Za-z0-9]+[\r\n]*$'){Write-Output $err.Result.Trim()}
        throw "Confirmation stopped, exit $($child.ExitCode)"
    }
}finally{$child.Dispose()}
if(!$proof){return}
Assert-GuidedInputs $manifest
# Pass just the verification digest in memory, never via file or command line.
$next=New-KeepStart '--reload'
try{
    $out=$next.StandardOutput.ReadToEndAsync()
    $err=$next.StandardError.ReadToEndAsync()
    $next.StandardInput.WriteLine($proof)
    $next.StandardInput.Close()
    if(!$next.WaitForExit(30000)){$next.Kill();$next.WaitForExit();throw 'Reload timed out'}
    Add-Content -LiteralPath $release -Value "RELOAD pid=$($next.Id) exited=$($next.HasExited) code=$($next.ExitCode)" -Encoding utf8
    if($next.ExitCode -ne 0 -or $err.Result.Length -or $out.Result.Trim() -cne 'PASS cold selection parent CPU'){throw 'Reload failed'}
    Write-Output $out.Result.Trim()
}finally{$next.Dispose();$proof=''}
