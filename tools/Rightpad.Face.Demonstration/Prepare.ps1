# Reuse only the local, generic T08-3 distribution. No installer, camera or user data.
[CmdletBinding()]
param()
$ErrorActionPreference='Stop'
. "$PSScriptRoot\..\ArtifactPaths.ps1"
$root=Get-RightpadArtifactRoot
if ($root -cne 'C:\rightpad-artifacts' -or $PSVersionTable.PSVersion.Major -lt 7) {throw 'Local PowerShell 7 required'}
$task='20261227-face-guided-core-r1'
$directory="$root\test-results\$task"
$original="$root\test-results\20261215-155128-434-face-t08-3"
$manifest="$original\evidence\baseline.json"
if ((Get-FileHash -LiteralPath $manifest).Hash -cne 'C0F127778C1C2477074D99E02CB90D7176391C8C198F5B46AC0225CE4E1B3121') {throw 'Generic model baseline'}
if (Test-Path -LiteralPath $directory) {throw 'Already staged'}
foreach ($path in $root,"$root\test-results",$original,"$original\candidate","$original\evidence",$manifest) {
    if ((Get-Item -LiteralPath $path -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {throw 'Unexpected link'}
}
$entries=(Get-Content -LiteralPath $manifest -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable)
if ($entries.Count -ne 3206) {throw 'Incomplete runtime'}
$created=& "$PSScriptRoot\..\Invoke-Development.ps1" -Action NewTask -Task $task -Configuration Release
if ($created -cne $directory) {throw 'Unexpected task'}
$source="$original\candidate"
$target="$directory\candidate"
foreach ($relative in $entries.Keys) {
    if ($relative -cnotmatch '^(runtime/|model/face_landmarker\.task$)' -or $relative -match 'sounddevice|portaudio|(\.\.)|:|\\') {throw 'Invalid runtime name'}
    $file=Join-Path $source $relative
    $destination=Join-Path $target $relative
    if ((Get-Item -LiteralPath $file -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {throw 'Unexpected link'}
    $stream=[IO.File]::OpenRead($file)
    try {
        if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($stream)) -ne $entries[$relative]) {throw 'Generic source mismatch'}
        $stream.Position=0
        $null=[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        $copy=[IO.File]::Open($destination,'CreateNew','ReadWrite','None')
        try {
            $stream.CopyTo($copy)
            $copy.Position=0
            if ([Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($copy)) -ne $entries[$relative]) {throw 'Copy mismatch'}
        } finally { $copy.Dispose() }
    } finally { $stream.Dispose() }
}
[IO.File]::Copy($manifest,"$directory\evidence\baseline.json",$false)
Write-Output 'PASS isolated generic CPU runtime and model. 3206 SHA-256 matches.'
