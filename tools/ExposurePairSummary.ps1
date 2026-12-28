# Synthetic version only. Keep any candidate in memory until clean exit and
# confirmed restoration. Never append summary lines to the diagnostic logs.
function Test-ExposurePairSummary([string]$Line) {
    if (!$Line -or $Line.Length -gt 1600) { return $false }
    $start=[regex]::Match($Line,'\AAE_PAIR_SIM_V1 first=(auto|manual) fps=60 manualTicks=([1-9][0-9]{0,5}) manualISO=([1-9][0-9]{0,9}) ')
    if (!$start.Success -or [int]$start.Groups[2].Value -gt 166667 -or
        [long]$start.Groups[3].Value -ge [uint32]::MaxValue) { return $false }
    $rows=$Line.Substring($start.Length) -csplit ' \| '
    if ($rows.Count -ne 2) {return $false}
    $decimal='(?:0|[1-9][0-9]{0,3})(?:\.[0-9]{1,2})?'
    $integer='(?:0|[1-9][0-9]{0,3})'
    $eye=$decimal+'(?:/'+$decimal+'){6}'
    $path=$integer+'(?:/'+$integer+'){2}'
    $rule=' hz=('+ $decimal +') fresh=('+ $integer +') ms=(na|'+ $decimal +') iso=(na|[1-9][0-9]{0,9})'+
        ' paired=('+ $integer +') n=('+ $integer +') coverage=('+ $decimal +')'+
        ' (?:eyes=insufficient|L=('+ $eye +') R=('+ $eye +') band=('+ $path +') C=('+ $path +'))\z'
    for ($i=0;$i -lt 2;$i++) {
        $m=[regex]::Match($rows[$i],'\A'+@('auto','manual')[$i]+$rule)
        if (!$m.Success) {return $false}
        $g=$m.Groups
        $frames=[int]$g[2].Value
        $paired=[int]$g[5].Value
        $n=[int]$g[6].Value
        $coverage=[double]$g[7].Value
        if ([double]$g[1].Value -le 0 -or $frames -lt 2 -or $frames -gt 1024 -or
            $paired -gt $frames -or $n -gt $frames -or $coverage -gt 100 -or
            ($g[3].Value -ne 'na' -and [double]$g[3].Value -gt 1000) -or
            ($g[4].Value -ne 'na' -and [long]$g[4].Value -ge [uint32]::MaxValue) -or
            ($paired -gt 0 -and ($g[3].Value -eq 'na' -or $g[4].Value -eq 'na'))) {return $false}
        if (!$g[8].Success) {
            if ($n -ge 20 -and $coverage -gt 70) {return $false}
            continue
        }
        if ($n -lt 20 -or $coverage -lt 70) {return $false}
        foreach ($index in 8,9) {
            $values=[double[]]($g[$index].Value -split '/')
            $limits=255,255,255,100,100,1020,255
            for ($j=0;$j -lt 7;$j++) {if ($values[$j] -gt $limits[$j]) {return $false}}
        }
        foreach ($index in 10,11) {
            $l,$r,$both=[int[]]($g[$index].Value -split '/')
            if ($l -gt $n -or $r -gt $n -or $both -gt $l -or $both -gt $r -or $l+$r-$both -gt $n) {
                return $false
            }
        }
    }
    return $true
}

function Complete-ExposurePairSummary([string[]]$Lines,[bool]$Clean,[bool]$Restored) {
    if ($Clean -and $Restored -and $Lines.Count -eq 1 -and (Test-ExposurePairSummary $Lines[0])) {
        Write-Output $Lines[0]
    }
}
