# Only the known ASCII fields of a user-approved aggregate are permitted.
# The pending line must never be added to the technical log or exit report.
function Test-NightWatchSummary([string]$Line) {
    if (!$Line -or $Line.Length -gt 1500 -or !$Line.StartsWith('NIGHT_SUMMARY_V1 ',[StringComparison]::Ordinal)) {
        return $false
    }
    $rows = $Line.Substring('NIGHT_SUMMARY_V1 '.Length) -csplit ' \| '
    if ($rows.Count -ne 3) { return $false }
    $number = '(?:na|[0-9]{1,10}\.[0-9])'
    $row = ' deliveredHz=' + $number + ' mode=(?:auto|manual|changed|conflict|unknown)' +
        ' exposure=(?:insufficient|overPeriod|nearHighIso|nearPeriod|uncertain|notMajority)' +
        ' ms=(?:na|[0-9]{1,4}\.[0-9]{2}) ISO=(?:na|[0-9]{1,10}) paired=([0-9]{1,4})/([1-9][0-9]{0,3})' +
        ' nearHighIso=([0-9]{1,4}) over=([0-9]{1,4}) coveragePct=([0-9]{1,3}\.[0-9])' +
        ' eyes=(?:insufficient|(?:leftDarker|rightDarker|noFixedSide) lightLR=' + $number + '/' + $number +
        ' contrastLR=' + $number + '/' + $number +
        ' availability=(?:equal|originalMore|CMore) original=([0-9]{1,4})/([1-9][0-9]{0,3}) C=([0-9]{1,4})/\7)\z'
    for ($i=0;$i -lt 3;$i++) {
        $match = [regex]::Match($rows[$i],'\Afps=' + @(60,50,30)[$i] + $row)
        if (!$match.Success) { return $false }
        $g = $match.Groups
        if ([int]$g[2].Value -gt 1024 -or [int]$g[1].Value -gt [int]$g[2].Value -or
            [int]$g[3].Value -gt [int]$g[1].Value -or [int]$g[4].Value -gt [int]$g[2].Value -or
            [double]$g[5].Value -gt 100) { return $false }
        if ($g[7].Success -and ([int]$g[7].Value -lt 20 -or [int]$g[7].Value -gt [int]$g[2].Value -or
            [int]$g[6].Value -gt [int]$g[7].Value -or [int]$g[8].Value -gt [int]$g[7].Value -or
            [double]$g[5].Value -lt 70)) { return $false }
    }
    return $true
}

function Receive-NightWatchSummary([hashtable]$Pending,[string]$Line) {
    # Once the terminal summary arrives, nothing else may follow it.
    if ($Pending.Value -or $Pending.Invalid) { $Pending.Invalid=$true; return $true }
    if (!$Line.StartsWith('NIGHT_SUMMARY',[StringComparison]::Ordinal)) { return $false }
    if (!(Test-NightWatchSummary $Line)) { $Pending.Invalid=$true; return $true }
    $Pending.Value=$Line
    return $true
}

function Complete-NightWatchSummary([hashtable]$Pending,[string]$Status) {
    try {
        if (!$Pending.Invalid -and $Status -ceq 'Complete' -and $Pending.Value -and
            (Test-NightWatchSummary $Pending.Value)) { Write-Output $Pending.Value }
    } finally { $Pending.Clear() }
}
