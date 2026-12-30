param([Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-guard-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
$tools=Split-Path $PSScriptRoot -Parent
. "$tools\Rightpad.MTrial\Safety\Identity.ps1"
. "$PSScriptRoot\Fixture.ps1"
$art='C:\rightpad-artifacts'
$directory="$art\test-results\$Task"
$kit='20261230-face-safety-r20'
$result="$art\test-results\$kit"
$bin="$art\builds\windows\$kit\Rightpad.Face.SafetyCheck\bin\Release\net10.0-windows"
$pin='B0D8B4EB630F37CF739F4832DA61EC41C45341DDD730A7BDD6636D9D97C440B6'
if ($args.Count -or (Test-Path -LiteralPath $directory) -or (HashOf "$result\manifest.json") -cne $pin -or
    (HashOf "$tools\New-RecoveryBackup.ps1") -cne 'FFDDA22D3072C6A92B95D685B5ABF803B9E60774FD9BF5E5E044B92567415D73' -or
    (HashOf "$tools\Recovery.ps1") -cne '5E7680DF0ACE265AD663106EC18727D31B0E920F38B4E2A02E09447C173F2945') {throw 'New, pinned drill required'}
$hashes=@{}
foreach ($item in (Get-Content -LiteralPath "$result\manifest.json" -Encoding UTF8 -Raw | ConvertFrom-Json)){
    $hashes.Add($item.path,$item.sha256)
}
if ((HashOf "$result\evidence\check.log") -cne $hashes["$result\evidence\check.log"] -or
    (Get-Content -LiteralPath "$result\evidence\check.log" -Tail 1) -cne 'PASS receiver runtime 259, combined 4912'){throw 'Missing baseline'}
$null=& "$tools\Invoke-Development.ps1" -Action NewTask -Task $Task
$root="$directory\evidence"
$mock="$directory\fixture"
New-Item -Path "$mock\release" -ItemType Directory -Force | Out-Null
Assert-DrillDirectory $directory
$names=@('Rightpad.Face.Core.dll','Rightpad.Face.Core.pdb','Rightpad.Receiver.dll','Rightpad.Receiver.pdb',
    'Rightpad.Face.SafetyCheck.dll','Rightpad.Face.SafetyCheck.exe','Rightpad.Face.SafetyCheck.pdb',
    'Rightpad.Face.SafetyCheck.runtimeconfig.json','Rightpad.Face.SafetyCheck.deps.json')
if (Compare-Object $names @(Get-ChildItem -LiteralPath $bin -Name -Force)){throw 'Unexpected payload'}
$files=@(foreach($name in ($names+@('phone-frames.txt'))){
    $src=if($name -eq 'phone-frames.txt'){"$result\evidence\$name"}else{"$bin\$name"}
    if ((HashOf $src) -cne $hashes[$src]) {throw 'Changed binary'}
    Copy-Item -LiteralPath $src -Destination "$directory\candidate"
    [ordered]@{name=$name;hash=$hashes[$src]}
})
foreach($name in $script:mockFiles){[IO.File]::WriteAllText("$mock\release\$name","inert drill file $name")}
[IO.File]::WriteAllText("$mock\synthetic.json",'{"fixture":true}')
[IO.File]::WriteAllText("$mock\actions.txt",'')
Copy-Item -LiteralPath "$PSScriptRoot\FixtureLauncher.ps1" -Destination $mock
# All three overrides are mandatory here. Nothing defaults to the daily installation.
$output=@(& "$tools\New-RecoveryBackup.ps1" -TaskDirectory $directory -Release "$mock\release" -Settings "$mock\synthetic.json" -Launcher "$mock\FixtureLauncher.ps1")
$pkg=$output[-1]
if ((Split-Path $pkg -Parent) -ine "$directory\recovery"){throw 'Unexpected backup parent'}
$plan=[ordered]@{task=$Task;key=[guid]::NewGuid().ToString('N');live=$false;kit=$kit;source=$pin;files=$files
    manifest=HashOf "$pkg\manifest.json";backup=Split-Path $pkg -Leaf;launcher=HashOf "$mock\FixtureLauncher.ps1"}
Assert-DrillPackage $directory $plan
$bad=Get-Content -LiteralPath "$pkg\manifest.json" -Raw -Encoding utf8|ConvertFrom-Json
$bad.settingsTarget="$mock\wrong-target.json"
$refused=$false
try { Assert-DrillTargets $bad $directory } catch {$refused=$_.Exception.Message -eq 'Only mock paths allowed'}
if (!$refused){throw 'Wrong target accepted'}
$badPlan=$plan | ConvertTo-Json -Depth 5 | ConvertFrom-Json
$badPlan.manifest='stale'
$rejected=$false
try { Assert-DrillPackage $directory $badPlan } catch {$rejected=$_.Exception.Message -eq 'Changed recovery inputs'}
if (!$rejected){throw 'Stale manifest accepted'}
Save 'fixture.json' $plan
Write-Output "PASS isolated 10-file receiver, synthetic recovery preflight, wrong target and stale manifest refused $Task"
