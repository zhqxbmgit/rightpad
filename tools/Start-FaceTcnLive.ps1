# The same launcher owns both lifetimes. Never open the second panel unless
# the first process returned a committed ID and all workers acknowledged exit.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidatePattern('^20261228-face-tcnlibrary-r[1-9][0-9]{2,}$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Receipt,[switch]$ShowOnce)
$ErrorActionPreference='Stop'
. "$PSScriptRoot\ArtifactPaths.ps1"
. "$PSScriptRoot\Rightpad.Face.Demonstration\Guard.ps1"
$root=Get-RightpadArtifactRoot
if($root -cne 'C:\rightpad-artifacts' -or $RightpadSourceRoot -ine 'C:\rightpad' -or $PSVersionTable.PSVersion.Major -lt 7) {throw 'Wrong environment'}
$folder="$root\test-results\$Task"
$evidence="$folder\evidence"
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$next=([int]($Task -split '-r')[-1])+1
$reload="$root\test-results\20261228-face-tcnlibrary-r$next"
$kit=@('TinyVideo.exe','Microsoft.ML.OnnxRuntime.dll','onnxruntime.dll','onnxruntime_providers_shared.dll','System.Numerics.Tensors.dll','locator.py',
    'Rightpad.Face.TcnLive.dll','Rightpad.Face.TcnLive.deps.json','Rightpad.Face.TcnLive.runtimeconfig.json')
function Assert-LivePackage([string]$Dir,[string]$Role) {
    foreach($p in $root,"$root\test-results",$folder,$evidence,$Dir,"$Dir\scratch","$Dir\evidence","$Dir\candidate","$Dir\candidate\once","$evidence\ready.json") {Assert-GuidedPath $p}
    if ((Get-FileHash -LiteralPath "$evidence\ready.json").Hash -cne $Receipt) {throw 'Receipt mismatch'}
    foreach($list in 'ready','check','inputs') {Assert-GuidedInputs @(Get-Content -LiteralPath "$evidence\$list.json" -Raw -Encoding utf8 | ConvertFrom-Json)}
    $files=$kit
    if ($Role -ceq 'Train') {$files+=@('teach.py','model.py','alignment.py','selection.py')}
    if (Compare-Object $files @(Get-ChildItem -LiteralPath "$Dir\candidate\once" -Force | ForEach-Object Name) -CaseSensitive) {throw 'Unexpected kit'}
    if ((Test-Path -LiteralPath "$Dir\evidence\claimed") -or !(Test-Path -LiteralPath "$Dir\evidence\$Role.role")) {throw 'Already claimed or wrong purpose'}
}
Assert-LivePackage $folder 'Train'
Assert-LivePackage $reload 'Lamps'
Assert-GuidedCore
$frozen=Get-Content -LiteralPath "$root\test-results\20261227-face-binocular-env-r1\evidence\ready.json" -Raw -Encoding UTF8 | ConvertFrom-Json
Assert-GuidedInputs $frozen
if(!$ShowOnce){Write-Output 'PASS train and load preflight only, no device, no model';return}
if (![Environment]::UserInteractive -or [Diagnostics.Process]::GetCurrentProcess().SessionId -eq 0 -or
    [Security.Principal.WindowsPrincipal]::new([Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [Security.Principal.WindowsBuiltInRole]::Administrator)) {throw 'Ordinary interactive session required'}
$env:CUDA_VISIBLE_DEVICES='-1'
$env:RIGHTPAD_TCNLIBRARY_ONCE=''
$env:RIGHTPAD_EXPECTED_TCN=''
$env:RIGHTPAD_TAIL_INSTANCE=''
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$commit=''
$original=''
foreach($role in 'Train','Lamps') {
    $train=$role -ceq 'Train'
    if(!$train -and !$commit){break}
    $dir=if($train){$folder}else{$reload}
    if(!$train){Assert-LivePackage $dir 'Lamps';Assert-GuidedCore}
    $check="$dir\candidate\once"
    $dll="$check\Rightpad.Face.TcnLive.dll"
    $devices=@(& "$env:SystemRoot\System32\pnputil.exe" /enum-devices /connected /class Camera)
    $tail=@($devices | Select-String -Pattern 'USB\\VID_3564&PID_FEFD&MI_00\\([a-z0-9&_\.%-]+)\s*$')
    if ($LASTEXITCODE -ne 0 -or $tail.Count -ne 1 -or @($devices -match 'OBSBOT Tail 2S Camera\s*$').Count -ne 1) {
        throw 'One unambiguous Tail 2S is required'
    }
    $instance=$tail[0].Matches[0].Groups[1].Value
    if($original -and $original -cne $instance){throw 'Camera changed'}
    $original=$instance
    $env:TEMP="$dir\scratch"
    $env:TMP="$dir\scratch"
    & $dotnet $dll --control
    if ($LASTEXITCODE -ne 0){throw 'Receiver health could not be confirmed'}
    $info=[Diagnostics.ProcessStartInfo]::new($dotnet)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WorkingDirectory=$check
    $info.RedirectStandardOutput=$true
    $info.RedirectStandardError=$true
    $info.ArgumentList.Add($dll)
    $info.ArgumentList.Add($(if($train){'--train'}else{'--reload'}))
    $info.Environment['RIGHTPAD_TCNLIBRARY_ONCE']="TCN_$role"
    $info.Environment['RIGHTPAD_EXPECTED_TCN']=$commit
    $info.Environment['RIGHTPAD_TAIL_INSTANCE']=$instance
    $info.Environment['DOTNET_PROCESSOR_COUNT']='2'
    $child=[Diagnostics.Process]::Start($info)
    try {
        $err=$child.StandardError.ReadToEndAsync()
        $unexpected=$offered=$closed=$trial=$confirmed=$false
        $model=$capture=$trainer=$result=''
        $modelDone=$cameraDone=$trainingDone=0
        $release="$dir\evidence\release.log"
        while($null -ne ($line=$child.StandardOutput.ReadLine())) {
            if ($closed){$unexpected=$true;continue}
            if ($line -ceq 'READY panel=idle' -and !$offered -and $train){$offered=$true;Write-Output $line}
            elseif($line -ceq 'READY panel=reloaded' -and !$offered -and !$train){$offered=$trial=$true;Write-Output $line}
            elseif($line -ceq 'READY panel=trial' -and $offered -and $train -and !$trial){$trial=$true;Write-Output $line}
            elseif($line -cmatch '^GUIDE (Preview|Prepare|Demo|Releasing|Train|Insufficient|Ready|Stopping|Failed)$' -and $train){Write-Output $line}
            elseif($line -cmatch '^PANEL (Ready|Preview|Lights|Releasing|Offer|Confirm|Saving|Done|Stopped|Failed)$'){
                if($line -ceq 'PANEL Confirm'){$confirmed=$true}
                Write-Output $line
            }
            elseif ($offered -and !$model -and $line -cmatch '^MODEL pid=(\d+) cpu=1 locator=1$'){
                $model=$Matches[1];Write-Output 'LOCATOR ready'
            }
            elseif ($offered -and !$capture -and $line -cmatch '^READY source=TailUhd60 pid=(\d+) width=3840 height=2160 rate=\d+/\d+ codec=[A-Z0-9]+ formats=\d+ flags=\d+$'){
                $capture=$Matches[1];Write-Output 'CAMERA ready'
            }
            elseif ($offered -and !$trainer -and $line -cmatch '^TRAINER pid=(\d+)$'){
                if(!$train -or $modelDone -ne 1 -or $cameraDone -ne 1 -or $trainingDone -ne 0){$unexpected=$true}
                $trainer=$Matches[1];Write-Output 'TEACH ready'
            }
            elseif ($line -cmatch '^(MODEL_|TRAINER_)?EXIT pid=(\d+) ack=(True|False) forced=(True|False) code=(-?\d+)$'){
                $ok=$Matches[3] -ceq 'True' -and $Matches[4] -ceq 'False' -and $Matches[5] -ceq '0'
                if ($Matches[1] -ceq 'MODEL_'){
                    $ok=$ok -and $model -ceq $Matches[2];$model='';if($ok){$modelDone++};Write-Output "LOCATOR released=$ok"
                }elseif ($Matches[1] -ceq 'TRAINER_'){
                    $ok=$ok -and $trainer -ceq $Matches[2];$trainer='';if($ok){$trainingDone++};Write-Output "TEACH released=$ok"
                }else{
                    $ok=$ok -and $capture -ceq $Matches[2];$capture='';if($ok){$cameraDone++};Write-Output "CAMERA released=$ok"
                }
                Add-Content -LiteralPath $release -Value $line -Encoding UTF8
            }
            elseif ($line -ceq 'STOP cancelled pending camera request'){Write-Output 'CAMERA cancelled'}
            elseif ($line -ceq 'STOP panel'){Write-Output $line}
            elseif ($line -ceq 'CLOSED'){$closed=$true}
            elseif ($train -and !$commit -and $confirmed -and $line -cmatch '^COMMIT ([0-9a-f]{32})$'){$commit=$Matches[1]}
            elseif (!$result -and $line -cmatch '^COUNTS [0-9]{1,5}(,[0-9]{1,5}){3},[0-8],[0-8]$'){$result=$line}
            elseif (!$result -and $train -and !$trial -and $line -cmatch '^SHORT [\p{IsCJKUnifiedIdeographs}，。、]{1,50}$'){$result=$line}
            else {$unexpected=$true}
        }
        $child.WaitForExit()
        Add-Content -LiteralPath $release -Value "PANEL pid=$($child.Id) exited=$($child.HasExited) code=$($child.ExitCode) closed=$closed" -Encoding UTF8
        if ($unexpected -or !$offered -or !$closed -or $child.ExitCode -ne 0 -or $err.Result.Length -or
            !(Test-Path -LiteralPath "$dir\evidence\claimed")) {throw "Incomplete exit $role"}
        if($result -or ($train -and $commit)){
            $expected=if($trial -and $train){2}else{1}
            if($model -or $capture -or $trainer -or $modelDone -ne $expected -or
                $cameraDone -ne $expected -or $trainingDone -ne [int]$train){throw 'Incomplete release'}
            if($result){Write-Output "$role $result"}
        }
        Write-Output "CLOSED $role"
        if($train -and $commit){Write-Output 'SAVED starting separate read-only reload'}
    } finally {$child.Dispose()}
}
