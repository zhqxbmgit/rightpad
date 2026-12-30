# Default preflight only. A new user-authorized session also requires -ShowOnce.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-archive-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,
    [ValidateSet('Lesson','Lamps','OnsetLamps')][string]$Mode,[switch]$ChooseFolder,[switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $args.Count -or
    $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess){throw 'Use local x64 PowerShell'}
Assert-RightpadPathSegment $Task
if(($ShowOnce -and !$Mode) -or ($ChooseFolder -and $Mode -ne 'Lamps')){throw 'Choose one authorized purpose'}
$folder="$root\test-results\$Task"
$ev="$folder\evidence"
$once="$folder\candidate\once"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$kit=@('TinyVideo.exe','locator.py','Rightpad.Face.Portable.dll','Rightpad.Face.Archive.dll',
    'Rightpad.Face.Archive.deps.json','Rightpad.Face.Archive.runtimeconfig.json','Microsoft.ML.OnnxRuntime.dll',
    'onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll')
foreach($p in $root,"$root\test-results",$folder,$ev,"$folder\scratch","$folder\candidate",$once,"$ev\ready.json"){Assert-GuidedPath $p}
if((Get-FileHash -LiteralPath "$ev\ready.json").Hash -cne $Receipt){throw 'Wrong receipt'}
$expected=@($kit|ForEach-Object{"$once\$_"})+@("$ev\inputs.json",$PSCommandPath,$dotnet)
$manifest=@(Get-Content -LiteralPath "$ev\ready.json" -Raw -Encoding utf8|ConvertFrom-Json)
if((Compare-Object $expected $manifest.Path) -or
    (Compare-Object $kit @(Get-ChildItem -LiteralPath $once -Force | ForEach-Object Name) -CaseSensitive) -or
    (Test-Path -LiteralPath "$ev\claimed")){throw 'Already used or changed kit'}
Assert-GuidedInputs $manifest
Assert-GuidedInputs @(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
Assert-GuidedCore

# Hold any consented result until both workers and the window are closed.
function Read-ArchiveSummary([string[]]$Lines,[bool]$Lights=$false) {
    $first=if($Lights){'READY lamps'}else{'READY lesson'}
    if($Lines.Count -lt 2 -or $Lines[0] -cne $first -or $Lines[-1] -cne 'CLOSED'){throw 'Missing close'}
    $model=$camera=$result=''
    $modelDone=$cameraDone=$ready=$short=$checking=$stopped=$false
    for($i=1;$i -lt $Lines.Count-1;$i++){
        $line=$Lines[$i]
        if($result){throw 'Trailing output'}
        if(!$Lights -and $line -cmatch '^GUIDE (Preview|Prepare|Demo|Releasing|Checking|Insufficient|Ready|Stopping|Failed)$'){
            if($Matches[1] -ceq 'Checking'){$checking=$true}
            if($Matches[1] -ceq 'Ready'){$ready=$true}
            if($Matches[1] -ceq 'Insufficient'){$short=$true}
            if($Matches[1] -in 'Stopping','Failed'){$stopped=$true}
        }elseif(!$model -and !$modelDone -and $line -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 locator=1$'){
            $model=$Matches[1]
        }elseif(!$camera -and !$cameraDone -and $line -cmatch '^READY source=TailUhd60 pid=([1-9][0-9]*) width=3840 height=2160 rate=[0-9]+/[0-9]+ codec=[A-Z0-9]+ formats=[0-9]+ flags=[0-9]+$'){
            $camera=$Matches[1]
        }elseif($line -cmatch '^MODEL_EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $model -ceq $Matches[1]){
            $modelDone=$true;$model=''
        }elseif($line -cmatch '^EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $camera -ceq $Matches[1]){
            $cameraDone=$true;$camera=''
        }elseif($line -ceq 'STOP cancelled pending camera request'){$stopped=$true}
        elseif($Lights -and $line -cmatch '^LIGHTS ([0-9]{1,5}),([0-9]{1,5}),([1-9][0-9]{0,4}),([0-9]{1,5})$'){
            if(([int]$Matches[1]+[int]$Matches[2]) -gt [int]$Matches[3]){throw 'Invalid events'}
            $result=$line
        }elseif($ready -and !$short -and $line -cmatch '^SAVED ([0-9]|1[0-6]),([0-8]),([01])$'){
            if(([int]$Matches[1]+[int]$Matches[2]) -lt 1 -or [int]$Matches[3] -gt [int]$Matches[2]){throw 'Invalid counts'}
            $result=$line
        }elseif($short -and !$ready -and $line -ceq 'SHORT'){$result=$line}
        else{throw 'Unexpected lesson output'}
    }
    if($model -or $camera -or ($result -and (!$modelDone -or !$cameraDone -or (!$Lights -and !$checking) -or $stopped))){throw 'Incomplete release'}
    if($result){return $result}
}
if(!$ShowOnce){
    $prefix=@('READY lesson','GUIDE Preview','MODEL pid=10 cpu=1 locator=1',
        'READY source=TailUhd60 pid=11 width=3840 height=2160 rate=60/1 codec=NV12 formats=1 flags=0',
        'GUIDE Prepare','GUIDE Demo','GUIDE Releasing','EXIT pid=11 ack=True forced=False code=0',
        'MODEL_EXIT pid=10 ack=True forced=False code=0','GUIDE Checking')
    $good=$prefix+@('GUIDE Ready','SAVED 15,8,1','CLOSED')
    if((Read-ArchiveSummary $good) -cne 'SAVED 15,8,1' -or (Read-ArchiveSummary ($prefix+@('GUIDE Ready','CLOSED'))) -or
        (Read-ArchiveSummary @('READY lesson','GUIDE Stopping','CLOSED')) -or
        (Read-ArchiveSummary ($prefix+@('GUIDE Insufficient','SHORT','CLOSED'))) -cne 'SHORT'){throw 'Return test'}
    foreach($test in @(@(7,'EXIT pid=12 ack=True forced=False code=0'),@(8,'MODEL_EXIT pid=10 ack=True forced=True code=0'),
        @(10,'GUIDE Stopping'),@(11,'SAVED 16,0,1'),@(11,'SAVED 0,0,0'),@(11,'UNKNOWN'),@(12,'SAVED 1,0,0'))){
        $bad=$good.Clone()
        $bad[$test[0]]=$test[1]
        try{$null=Read-ArchiveSummary $bad}catch{continue}
        throw 'Invalid return accepted'
    }
    $lamps=@('READY lamps')+$prefix[2,3,7,8]+@('LIGHTS 1,1,80,0','CLOSED')
    if((Read-ArchiveSummary $lamps $true) -cne 'LIGHTS 1,1,80,0' -or
        (Read-ArchiveSummary @('READY lamps','CLOSED') $true)){throw 'Read-only return test'}
    foreach($badResult in 'LIGHTS 10,2,1,0','SAVED 16,8,1','SHORT'){
        $bad=$lamps.Clone()
        $bad[5]=$badResult
        try{$null=Read-ArchiveSummary $bad $true}catch{continue}
        throw 'Invalid read-only return accepted'
    }
    Write-Output 'PASS preflight, 6 valid and 10 invalid synthetic returns, no device or personal data access'
    return
}
if(![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Ordinary interactive session required'}
$devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
$tail=@($devices|Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
if($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1){throw 'One unambiguous Tail 2S required'}
$info=[Diagnostics.ProcessStartInfo]::new($dotnet)
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WorkingDirectory=$once
$info.RedirectStandardOutput=$info.RedirectStandardError=$true
$info.ArgumentList.Add("$once\Rightpad.Face.Archive.dll")
$onset=$Mode -eq 'OnsetLamps'
$lighting=$onset -or $Mode -eq 'Lamps'
$info.ArgumentList.Add($(if($onset){'--onset-lamps'}elseif($lighting){'--lamps'}else{'--lesson'}))
$info.Environment['RIGHTPAD_LESSON_ONCE']=if($onset){'OnsetLampsOnly'}elseif($lighting){'LampsOnly'}else{'ArchiveOnly'}
$info.Environment['RIGHTPAD_PICK_PORTABLE']=if($ChooseFolder){'1'}else{'0'}
$info.Environment['RIGHTPAD_TAIL_INSTANCE']=$tail[0].Matches[0].Groups[1].Value
$info.Environment['CUDA_VISIBLE_DEVICES']='-1'
$info.Environment['DOTNET_PROCESSOR_COUNT']='2'
$info.Environment['TEMP']=$info.Environment['TMP']="$folder\scratch"
$child=[Diagnostics.Process]::Start($info)
try{
    $err=$child.StandardError.ReadToEndAsync()
    $lines=[Collections.Generic.List[string]]::new()
    $release="$ev\release.log"
    while($null -ne ($line=$child.StandardOutput.ReadLine())){
        $lines.Add($line)
        if($line -in 'READY lesson','READY lamps' -or $line -cmatch '^GUIDE (Preview|Prepare|Demo|Releasing|Checking|Stopping|Failed)$'){Write-Output $line}
        if($line -cmatch '^(MODEL_)?EXIT pid=[0-9]+ ack=(True|False) forced=(True|False) code=-?[0-9]+$'){
            Add-Content -LiteralPath $release -Value $line -Encoding utf8
        }
    }
    $child.WaitForExit()
    Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode)" -Encoding utf8
    if($child.ExitCode -ne 0 -or $err.Result.Length){throw 'Incomplete session'}
    if($ChooseFolder -and $lines.Count -eq 1 -and $lines[0] -ceq 'CANCEL folder'){Write-Output 'CLOSED folder cancelled';return}
    if(!(Test-Path -LiteralPath "$ev\claimed")){throw 'Unclaimed session'}
    Read-ArchiveSummary $lines.ToArray() $lighting
    Write-Output "CLOSED $Mode"
}finally{$child.Dispose()}
