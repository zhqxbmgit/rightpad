param([Parameter(Mandatory)][ValidateSet('Stop','Start')][string]$Mode)
# Replacement for the real launcher in this isolated package. No process operations.
if ($PSScriptRoot -notmatch '^C:\\rightpad-artifacts\\test-results\\[0-9]{8}-face-guard-r[1-9][0-9]*\\fixture$') {
    throw 'Not a rehearsal'
}
[IO.File]::AppendAllText("$PSScriptRoot\actions.txt",$Mode+" "+[Environment]::NewLine)
