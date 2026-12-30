# Shared by the snapshot and both independent desktop checks. No process control.
$trialStore='C:\rightpad-artifacts\test-results'
$f7Release='C:\rightpad\windows\Rightpad.Receiver\bin\Release\net8.0-windows'
$f7Local=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'rightpad'
$f7Dependencies=[ordered]@{
    'C:\rightpad\windows\tools\RightpadReceiverTask.ps1'='18780CD604CB97AD6D63F3451939A3D8EF6BFC44F7D14549E8D19483AAACA650'
    'C:\rightpad\tools\ArtifactPaths.ps1'='7F9F941A3BD720D12CF1227C67A562B66C4C6871747CF8CF7FA75771C6A7F1FC'
    'C:\rightpad\artifact-root.txt'='38696680C24011C7CFA5E5952620AD2D370EBD74294D7F685B0AF46B1987F852'
}
$f7RestoreHash='5E7680DF0ACE265AD663106EC18727D31B0E920F38B4E2A02E09447C173F2945'
function Assert-LocalItem([string]$Path) {
    if ($Path -notmatch '^C:\\' -or [IO.Path]::GetFullPath($Path) -ine $Path) {throw 'Expected absolute local path'}
    $item=Get-Item -LiteralPath $Path -Force
    while ($item) {
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {throw 'Redirected item'}
        if ($item.PSIsContainer){$item=$item.Parent}else{$item=$item.Directory}
    }
}
function Get-F7Files {
    $source="$trialStore\20261224-m-gain-b\evidence\candidate.json"
    if ((HashOf $source) -cne 'EB4AC8FF5D588930B8EA28B16FCD268F05D435CD59A3DCF99E53937A603A77D5'){throw 'F7 source manifest changed'}
    # Windows PowerShell returns a JSON array as one pipeline object.
    foreach($file in (Get-Content -LiteralPath $source -Raw -Encoding UTF8|ConvertFrom-Json)){
        [pscustomobject]@{name=$file.path;hash=$file.sha256}
    }
}
function Assert-F7Sources {
    foreach($path in @("$f7Local\settings.json","$f7Local\receiver-id",$f7Release)+@($f7Dependencies.Keys)){
        Assert-LocalItem $path
    }
    foreach($pair in $f7Dependencies.GetEnumerator()){
        if ((HashOf $pair.Key) -cne $pair.Value){throw 'F7 launcher or dependency changed'}
    }
    $files=@(Get-F7Files)
    AssertPackage $f7Release $files
    foreach($entry in $files){Assert-LocalItem "$f7Release\$($entry.name)"}
    if ((Get-Item -LiteralPath "$f7Local\settings.json").Length -le 2 -or
        [IO.File]::ReadAllText("$f7Local\receiver-id") -cnotmatch '\A[a-fA-F0-9]{32}\z'){throw 'Empty settings or invalid receiver identity'}
}
function Assert-F7Targets($Manifest,$Receipt,[string]$Parent) {
    if ($Receipt.package -cnotmatch '\Abackup-[0-9]{8}-[0-9]{6}-[0-9]{3}\z' -or
        $Receipt.target -ine "$f7Local\receiver-id" -or $Receipt.root -ine $Parent -or
        $Manifest.releaseTarget -ine $f7Release -or $Manifest.settingsTarget -ine "$f7Local\settings.json" -or
        $Manifest.launcher -ine 'C:\rightpad\windows\tools\RightpadReceiverTask.ps1' -or
        @($Manifest.files).Count -ne 11 -or @($Manifest.externalFiles).Count -ne 3){throw 'Incorrect recovery targets or membership'}
    $expected=@('settings.json','Recovery.ps1')+@(Get-F7Files|ForEach-Object {'release\'+$_.name})
    if ((Compare-Object $expected @($Manifest.files.relative)) -or
        (Compare-Object @($f7Dependencies.Keys) @($Manifest.externalFiles.path))){throw 'Unrecognized backup member'}
}
function Assert-F7Snapshot([string]$Snapshot,[string]$Seal) {
    if ($Snapshot -cnotmatch '\A[0-9]{8}-face-f7-r[1-9][0-9]*\z' -or $Seal -cnotmatch '\A[A-F0-9]{64}\z'){throw 'Unexpected snapshot ID'}
    $parent="$trialStore\$Snapshot\recovery"
    Assert-LocalItem "$parent\receipt.json"
    $acl=Get-Acl -LiteralPath $parent
    $rules=@($acl.GetAccessRules($true,$true,[Security.Principal.SecurityIdentifier]))
    $expected=@([Security.Principal.WindowsIdentity]::GetCurrent().User.Value,'S-1-5-18')
    if (!$acl.AreAccessRulesProtected -or $rules.Count -ne 2 -or
        (Compare-Object $expected @($rules.IdentityReference.Value))){throw 'Unexpected access to F7 backup'}
    if ((HashOf "$parent\receipt.json") -cne $Seal){throw 'Stale backup receipt'}
    $note=Get-Content -LiteralPath "$parent\receipt.json" -Raw -Encoding UTF8|ConvertFrom-Json
    if ($note.package -cnotmatch '\Abackup-[0-9]{8}-[0-9]{6}-[0-9]{3}\z'){throw 'Bad backup name'}
    $package="$parent\$($note.package)"
    Assert-LocalItem $package
    foreach($item in (Get-ChildItem -LiteralPath $package -Force -Recurse)){
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Redirected backup member'}
    }
    if ((HashOf "$package\manifest.json") -cne $note.manifest -or (HashOf "$package\Recovery.ps1") -cne $f7RestoreHash){throw 'Changed recovery files'}
    $manifest=Get-Content -LiteralPath "$package\manifest.json" -Raw -Encoding UTF8|ConvertFrom-Json
    Assert-F7Targets $manifest $note $parent
    Assert-F7Sources
    AssertPackage "$package\release" @(Get-F7Files)
    AssertPackage "$package\dependencies" @($f7Dependencies.GetEnumerator()|ForEach-Object {
        [pscustomobject]@{name=[IO.Path]::GetFileName($_.Key);hash=$_.Value}
    })
    $members=@(Get-ChildItem -Force -LiteralPath $package)
    if ($members.Count -ne 6 -or (HashOf "$package\settings.json") -cne $note.settings -or
        (HashOf "$f7Local\settings.json") -cne $note.settings -or
        (HashOf "$package\receiver-id.copy") -cne $note.identity -or
        (HashOf "$f7Local\receiver-id") -cne $note.identity){throw 'Formal settings, identity or backup changed'}
    $check=& "$package\Recovery.ps1" -Mode Preflight
    if ($check -notlike 'PASS offline recovery paths*'){throw 'Recovery preflight failed'}
    return $package
}
