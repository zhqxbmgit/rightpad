# One limited current-user task. It receives no arbitrary paths or commands.
param(
    [Parameter(Mandatory)][ValidatePattern('^20261227-face-pairnight-r[1-9][0-9]*$')][string]$Task,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{32}$')][string]$Lease,
    [Parameter(Mandatory)][ValidateSet('Fixture','Observe','Inspect')][string]$Mode,
    [Parameter(Mandatory)][ValidatePattern('^[A-F0-9]{64}$')][string]$Digest
)
$ErrorActionPreference='Stop'
$root='C:\rightpad-artifacts'
$name='Rightpad.Face.PairWatch'
$dotnet="$root\test-results\20261118-windows-installer-rc2\tools\dotnet-10.0.404\dotnet.exe"
$dll=if ($Mode -ceq 'Fixture') {
    "$root\builds\windows\$Task\$name\bin\Release\net10.0-windows\$name.dll"
} else {
    "$root\test-results\$Task\candidate\night-once\$name.dll"
}
if ($args.Count -or (Get-FileHash -LiteralPath $dll).Hash -cne $Digest) { throw 'Wrong protection host' }
& $dotnet $dll --scheduled $Lease $Mode
exit $LASTEXITCODE
