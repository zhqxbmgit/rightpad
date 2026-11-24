param(
    [Parameter(Mandatory)][string]$CandidateDirectory,
    [Parameter(Mandatory)][string]$SevenZip
)

$ErrorActionPreference = 'Stop'
$candidate = (Resolve-Path -LiteralPath $CandidateDirectory).ProviderPath
$sevenZipPath = (Resolve-Path -LiteralPath $SevenZip).ProviderPath
$task = Split-Path (Split-Path $candidate -Parent) -Parent
$evidence = Join-Path $task 'evidence'
$manifest = Get-Content -LiteralPath (Join-Path $candidate 'manifest.json') -Raw | ConvertFrom-Json
$setup = Join-Path $candidate $manifest.installer.path
if ((Get-FileHash -LiteralPath $setup).Hash -ne $manifest.installer.sha256) { throw 'Setup SHA-256 mismatch' }

$extracted = Join-Path $evidence 'setup-extracted'
if (Test-Path -LiteralPath $extracted) { throw "Extraction destination exists: $extracted" }
& $sevenZipPath x -tNsis -y "-o$extracted" $setup | Tee-Object -FilePath (Join-Path $evidence 'setup-extract.log')
if ($LASTEXITCODE -ne 0) { throw 'NSIS archive extraction failed' }
$receiver = @(Get-ChildItem -LiteralPath $extracted -File -Recurse -Filter 'Rightpad.Receiver.exe')
if ($receiver.Count -ne 1) { throw 'Expected a unique Receiver apphost in Setup' }
$setupBytes = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($setup))
$receiverBytes = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($receiver[0].FullName))
if ($setupBytes -notmatch '<requestedExecutionLevel\s+level="requireAdministrator"' -or
    $receiverBytes -notmatch '<requestedExecutionLevel\s+level="asInvoker"\s+uiAccess="false"') {
    throw 'Unexpected setup or Receiver elevation manifest.'
}
$payload = $receiver[0].DirectoryName
foreach ($entry in $manifest.payload) {
    $file = Get-Item -LiteralPath (Join-Path $payload $entry.path)
    if ($file.Length -ne $entry.bytes -or (Get-FileHash -LiteralPath $file.FullName).Hash -ne $entry.sha256) {
        throw "Extracted payload mismatch: $($entry.path)"
    }
}
$extra = @(Get-ChildItem -LiteralPath $payload -Recurse -File | Where-Object {
    $relative = $_.FullName.Substring($payload.Length + 1).Replace('\', '/')
    $relative -notin $manifest.payload.path
})
if ($extra.Count) { throw "Unexpected files in application payload: $($extra.Name -join ', ')" }

$relativeReceiver = $receiver[0].FullName.Substring($extracted.Length + 1)
[ordered]@{
    version = $manifest.version
    installerSha256 = $manifest.installer.sha256
    installerAuthenticode = (Get-AuthenticodeSignature -LiteralPath $setup).Status.ToString()
    setupExecutionLevel = 'requireAdministrator'
    receiverExecutionLevel = 'asInvoker (uiAccess=false)'
    sevenZipSha256 = (Get-FileHash -LiteralPath $sevenZipPath).Hash
    extractedReceiver = $relativeReceiver
    matchingPayloadFiles = $manifest.payload.Count
    checked = 'Read and extracted setup archive without executing the installer.'
} | ConvertTo-Json | ForEach-Object { $_; Set-Content -LiteralPath (Join-Path $evidence 'setup-verification.json') -Value $_ -Encoding UTF8 }
