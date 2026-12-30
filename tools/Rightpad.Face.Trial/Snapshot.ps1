param([Parameter(Mandatory)][ValidatePattern('^[0-9]{8}-face-f7-r[1-9][0-9]*$')][string]$Task)
$ErrorActionPreference='Stop'
$tools=Split-Path $PSScriptRoot -Parent
. "$tools\Rightpad.MTrial\Safety\Identity.ps1"
. "$PSScriptRoot\F7Package.ps1"
$dir="$trialStore\$Task"
if ($args.Count -or (Test-Path -LiteralPath $dir) -or
    (HashOf "$tools\New-RecoveryBackup.ps1") -cne 'FFDDA22D3072C6A92B95D685B5ABF803B9E60774FD9BF5E5E044B92567415D73' -or
    (HashOf "$tools\Recovery.ps1") -cne $f7RestoreHash -or
    (HashOf "$PSScriptRoot\Inspect.ps1") -cne '70EF34731922DC422B35352D632D33900BD707B484EE8BC19C2726EE8A5953AC'){throw 'Fresh task with reviewed backup tools required'}
Assert-LocalItem $trialStore
Assert-F7Sources
$before=& "$PSScriptRoot\Inspect.ps1"
if ($before.verifiedFiles -ne 9 -or $before.scheduler -ne 'Running'){throw 'Daily verification incomplete'}
$null=& "$tools\Invoke-Development.ps1" -Action NewTask -Task $Task
$root="$dir\evidence"
Save 'before.json' $before
$parent="$dir\recovery"
Assert-LocalItem $parent
# Only the new, still empty backup folder. Never adjust ACLs on original files.
if (Get-ChildItem -LiteralPath $parent -Force){throw 'Backup destination not empty'}
$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User
$acl=[Security.AccessControl.DirectorySecurity]::new()
$acl.SetAccessRuleProtection($true,$false)
foreach($principal in @($sid,[Security.Principal.SecurityIdentifier]::new('S-1-5-18'))){
    $acl.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new($principal,'FullControl','ContainerInherit,ObjectInherit','None','Allow'))
}
Set-Acl -LiteralPath $parent -AclObject $acl
$owner=Get-Acl -LiteralPath $parent
$rules=@($owner.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier]))
if (!$owner.AreAccessRulesProtected -or $rules.Count -ne 2 -or
    (Compare-Object @($sid.Value,'S-1-5-18') @($rules.IdentityReference.Value))){throw 'Unexpected backup access'}
$settings=HashOf "$f7Local\settings.json"
$identity=HashOf "$f7Local\receiver-id"
$backup=@(& "$tools\New-RecoveryBackup.ps1" -TaskDirectory $dir)[-1]
if ((Split-Path $backup -Parent) -ine $parent){throw 'Unexpected destination'}
Copy-Item -LiteralPath "$f7Local\receiver-id" -Destination "$backup\receiver-id.copy"
$null=New-Item -ItemType Directory -Path "$backup\dependencies"
foreach($inputPath in $f7Dependencies.Keys){Copy-Item -LiteralPath $inputPath -Destination "$backup\dependencies"}
$receipt=[ordered]@{root=$parent;package=(Split-Path $backup -Leaf);manifest=(HashOf "$backup\manifest.json")
    target="$f7Local\receiver-id";settings=$settings;identity=$identity}
$receipt|ConvertTo-Json|Set-Content -LiteralPath "$parent\receipt.json" -Encoding utf8
$seal=HashOf "$parent\receipt.json"
if ((Assert-F7Snapshot $Task $seal) -ine $backup){throw 'Snapshot mismatch'}
Save 'backup.json' ([ordered]@{snapshot=$Task;seal=$seal;backup=$receipt.package;files=9;dependencies=3
    settingsVerified=$true;identityVerified=$true;private=$true;preflightOnly=$true;pid=$before.pid;watcher=$before.watcher})
Write-Output "PASS $Task $($receipt.package) release=9 dependencies=3 settings+identity verified, preflight only, F7=$($before.pid) watcher=$($before.watcher)"
Write-Output "Receipt SHA256 $seal"
