# Separate from all generated tests. Run only the action explicitly authorised
# for this session. Never copy weights, source hashes or IDs into evidence.
[CmdletBinding()]
param(
 [Parameter(Mandatory)][ValidatePattern('^20[0-9]{6}-face-portable-r[1-9][0-9]*$')][string]$Task,
 [Parameter(Mandatory)][ValidateSet('Preflight','ExportCurrent','CompareCurrent','CheckCopy','Manage','Choose')][string]$Action
)
$ErrorActionPreference='Stop'
if ($args.Count -or $PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {throw 'Use x64 PowerShell'}
$root='C:\rightpad-artifacts\test-results'
$job="$root\$Task"
$bin="$job\candidate\Manager"
$ev="$job\evidence"
$dotnet="$root\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$dll="$bin\Rightpad.Face.Portable.dll"
$destination='C:\rightpad-personal\face'
function Assert-PortableItem([string]$Path) {
    for($node=Get-Item -LiteralPath $Path -Force; $null -ne $node; $node=$(if($node -is [IO.FileInfo]){$node.Directory}else{$node.Parent})) {
        if($node.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Redirected location'}
    }
}
function Assert-PortableDigest($Entry) {
    Assert-PortableItem $Entry.Path
    if($Entry.Algorithm -cne 'SHA256' -or (Get-FileHash -LiteralPath $Entry.Path).Hash -cne $Entry.Hash) {throw 'Changed executable input'}
}
foreach ($p in "$job\proof.json",$ev,$bin,$dotnet,$dll) {Assert-PortableItem $p}
$proof=@(Get-Content -LiteralPath "$job\proof.json" -Raw -Encoding utf8 | ConvertFrom-Json)
foreach ($leaf in 'inputs.json','manager.json') {
    $entry=@($proof|Where-Object {$_.Path -ieq "$ev\$leaf"})
    if($entry.Count -ne 1){throw 'Missing receipt'}
    Assert-PortableDigest $entry[0]
}
$hostFiles=@(Get-Content -LiteralPath "$ev\inputs.json" -Raw -Encoding utf8|ConvertFrom-Json)
foreach($path in $PSCommandPath,$dotnet){
    $entry=@($hostFiles|Where-Object {$_.Path -ieq $path})
    if($entry.Count -ne 1){throw 'Runner not bound'}
    Assert-PortableDigest $entry[0]
}
$contents=@(Get-Content -LiteralPath "$ev\manager.json" -Raw -Encoding utf8 | ConvertFrom-Json)
$actual=@(Get-ChildItem -LiteralPath $bin -Force | Select-Object -ExpandProperty FullName)
if ($contents.Count -ne 7 -or (Compare-Object $actual $contents.Path)){throw 'Unexpected package'}
foreach ($item in $contents) {Assert-PortableDigest $item}
if ($Action -in 'Manage','Choose') {
    $mode=if($Action -eq 'Choose'){'--choose'}else{'--manage'}
    & $dotnet $dll $mode
    if($LASTEXITCODE) {throw 'Management window stopped'}
    return
}
$records=[System.Collections.Generic.List[object]]::new()
function Invoke-PortableWorker([string]$Step) {
    $info=[Diagnostics.ProcessStartInfo]::new($dotnet)
    $info.UseShellExecute=$false
    $info.CreateNoWindow=$true
    $info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
    $info.WorkingDirectory=$bin
    $info.RedirectStandardOutput=$info.RedirectStandardError=$true
    $info.Environment['CUDA_VISIBLE_DEVICES']='-1'
    $info.Environment['RIGHTPAD_PORTABLE_ACTION']="--$Step"
    $info.Environment['DOTNET_CLI_TELEMETRY_OPTOUT']='1'
    $info.Environment['DOTNET_PROCESSOR_COUNT']='2'
    $info.ArgumentList.Add($dll)
    $info.ArgumentList.Add("--$Step")
    $child=[Diagnostics.Process]::Start($info)
    try {
        try {$child.PriorityClass=[Diagnostics.ProcessPriorityClass]::BelowNormal} catch {}
        $out=$child.StandardOutput.ReadToEndAsync()
        $err=$child.StandardError.ReadToEndAsync()
        if(!$child.WaitForExit(90000)){$child.Kill($true);$child.WaitForExit();throw "Timeout $Step"}
        $msg=$out.GetAwaiter().GetResult().Trim()
        $reason=$err.GetAwaiter().GetResult().Trim()
        if($child.ExitCode -ne 0 -or $msg -cne "PASS $Step") {
            if ($reason -cnotmatch '^STOP [a-zA-Z0-9]+Exception$') {$reason='Validation stopped'}
            throw "Step $Step failed. $reason"
        }
        $records.Add([ordered]@{Step=$Step;Pid=$child.Id;Exit=$child.ExitCode;EndUtc=$child.ExitTime.ToUniversalTime()})
        Write-Output $msg
    } finally {$child.Dispose()}
}

$held=[Collections.Generic.List[IO.FileStream]]::new()
$before=@()
$usesSource=$Action -ne 'CheckCopy'
$ok=$false
try {
    if ($Action -eq 'ExportCurrent' -and (Test-Path -LiteralPath $destination)) {throw 'Existing destination, no export'}
    if($usesSource) {
        $local=[Environment]::GetFolderPath('LocalApplicationData')
        if($local -ine 'C:\Users\zhq\AppData\Local'){throw 'Use the original Windows account'}
        foreach($leaf in 'Rightpad.EyeModels\models.rpe','Rightpad.EyeTcn\tcn.rpt') {
            $path=Join-Path $local $leaf
            Assert-PortableItem $path
            $file=[IO.File]::Open($path,'Open','Read','Read')
            $held.Add($file)
            $before+=([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($file)))
        }
    }
    switch($Action) {
        Preflight { Invoke-PortableWorker 'source-check' }
        ExportCurrent {
            Invoke-PortableWorker 'source-check'
            $once=[IO.File]::Open("$ev\export.claimed",'CreateNew','Write','None')
            $once.Dispose()
            Invoke-PortableWorker 'write-current'
            Invoke-PortableWorker 'compare-current'
            Invoke-PortableWorker 'cold-copy'
        }
        CompareCurrent {Invoke-PortableWorker 'compare-current'; Invoke-PortableWorker 'cold-copy'}
        CheckCopy {Invoke-PortableWorker 'cold-copy'}
    }
    $ok=$true
}
finally {
    try {
        for($i=0;$i -lt $held.Count;$i++){
            $held[$i].Position=0
            if([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($held[$i])) -cne $before[$i]){throw 'Source changed'}
        }
    } finally {foreach($stream in $held){$stream.Dispose()}}
}
if ($ok) {
    $record=[ordered]@{Action=$Action;ReadOnlySourcesCompared=$held.Count;Steps=$records.ToArray();Success=$true}
    $leaf=$Action+'-'+[DateTime]::UtcNow.ToString('yyyyMMddHHmmssfff')+'.json'
    $file=[IO.File]::Open("$ev\$leaf",'CreateNew','Write','None')
    try {$file.Write([Text.Encoding]::UTF8.GetBytes(($record|ConvertTo-Json -Depth 5)));$file.Flush($true)} finally {$file.Dispose()}
    if($usesSource){Write-Output 'PASS both original files unchanged'}
    Write-Output "PASS technical receipt $leaf"
}
