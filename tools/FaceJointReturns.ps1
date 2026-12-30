# Retain the tested result and release contract of the two-minute desk.
function Read-DeskReturn([string[]]$Lines) {
    if($Lines.Count -lt 3 -or $Lines[0] -cne 'READY desk' -or $Lines[-1] -cne 'CLOSED'){throw 'Missing close'}
    $model=$camera=$flow=''
    $released=0
    $complete=$false
    $reports=[Collections.Generic.List[string]]::new()
    $decision=$Lines[-2]
    for($i=1;$i -lt $Lines.Count-2;$i++){
        $line=$Lines[$i]
        if($flow){throw 'Trailing result'}
        if(!$model -and !$camera -and !$reports.Count -and $line -cmatch '^MODEL pid=([1-9][0-9]*) cpu=1 locator=1$'){
            $model=$Matches[1]
            $complete=$false
        }elseif($model -and !$camera -and $line -cmatch '^READY source=TailUhd60 pid=([1-9][0-9]*) width=3840 height=2160 rate=[0-9]+/[0-9]+ codec=[A-Z0-9]+ formats=[0-9]+ flags=[0-9]+$'){
            $camera=$Matches[1]
            if($model -ceq $camera){throw 'Invalid worker identity'}
        }elseif($line -cmatch '^EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $camera -ceq $Matches[1]){
            $camera=''
            $released++
            $complete=$true
        }elseif($line -cmatch '^MODEL_EXIT pid=([1-9][0-9]*) ack=True forced=False code=0$' -and $model -ceq $Matches[1] -and !$camera){
            $model=''
        }elseif($line -ceq 'STOP cancelled pending camera request' -and $model){
            continue
        }elseif(!$model -and !$camera -and $line -cmatch '^RESULT ([0-9]{1,7}(?:,[0-9]{1,7}){3}) ([0-9]{1,7}(?:,[0-9]{1,7}){13}) ([0-9]{1,7}(?:,[0-9]{1,7}){13}) ([0-9]{1,7}(?:,[0-9]{1,7}){2}) ([0-9]{1,7}(?:,[0-9]{1,7}){20})$'){
            $total=[int[]]($Matches[1] -split ',')
            $checks=[int[]]($Matches[4] -split ',')
            $observed=[int[]]($Matches[5] -split ',')
            if(($observed[0..7] | Measure-Object -Sum).Sum -ne $total[1]){throw 'Phase counts'}
            foreach($j in 0,1,2){if($observed[$j+8] -gt $observed[$j]){throw 'Phase lengths'}}
            if($total[0] -lt 1 -or $total[0] -gt 120000 -or $total[1] -lt 1 -or
               $checks[0] -gt $total[1] -or $checks[1] -gt $total[3]){throw 'Invalid duration or background'}
            $lights=0
            foreach($index in 2,3){
                $x=[int[]]($Matches[$index] -split ',')
                $lights+=$x[0]
                $matched=$x[1]+$x[2]
                $presses=$x[8]+$x[9]+$x[10]
                if($matched+$x[3]+$x[4]+$x[5]+$x[6] -ne $x[0] -or $matched+$x[7] -ne $presses+$x[11] -or
                    $x[11] -gt $x[10] -or $x[12] -ne $presses -or $x[13] -gt $total[0]+500){throw 'Invalid actions'}
            }
            if($lights -gt $total[1] -or $reports.Count -or !$complete){throw 'Invalid lamp totals or missing release'}
            if($observed[19]+$observed[20] -ne $lights){throw 'Trigger counts'}
            $reports.Add($line)
        }elseif($reports.Count -eq 1 -and $line -cmatch '^FLOW ([0-9]{1,7}(?:,[0-9]{1,7}){10}) ([0-9]{1,7}(?:,[0-9]{1,7}){9}) ([0-9]{1,7}(?:,[0-9]{1,7}){9}) ([0-9]{1,7}(?:,[0-9]{1,7}){4}) ([0-9]{1,9}(?:,[0-9]{1,9}){4})$'){
            $f=[int[]]($Matches[1] -split ',')
            $episodes=[int[]]($Matches[2] -split ',')
            $faults=[int[]]($Matches[3] -split ',')
            $manual=[int[]]($Matches[4] -split ',')
            $active,$covered,$waiting,$longest,$reviewed=[long[]]($Matches[5] -split ',')
            # Microseconds on one session clock. RESULT rounds elapsed down to ms.
            # Reviewed recoveries enter the wait AND count as automatic, exactly once.
            if($active -ge ($total[0]+1)*1000 -or $active -lt 1 -or
                $covered+$waiting -gt $active -or $longest -gt $active-$covered -or
                $reviewed -gt $manual[1] -or $reviewed -gt $f[5] -or
                $reviewed+$f[7] -gt $f[6]){throw 'Invalid timing or review totals'}
            if($f[1]+$f[2]+$total[1] -gt $f[0] -or $f[5]+$f[6]-$reviewed -gt $f[3] -or
                $f[7] -gt $f[6] -or $f[7] -ne $checks[2] -or $f[7] -gt $f[8] -or
                $episodes[0] -or $faults[0] -or
                ($episodes|Measure-Object -Sum).Sum -ne $f[3] -or
                ($faults|Measure-Object -Sum).Sum -ne $f[4] -or
                ($manual|Measure-Object -Sum).Sum -ne $f[6]){throw 'Invalid recovery summary'}
            foreach($j in 0..9){if($episodes[$j] -gt $faults[$j]){throw 'Invalid reason'}}
            $flow=$line
        }else{throw 'Unexpected desk output'}
    }
    if($camera -or $model){throw 'Missing worker exit'}
    if($decision -ceq 'DISCARD'){
        if($reports.Count -or $flow){throw 'Unrequested report'}
    }elseif($decision -cne 'SHARE' -or !$flow -or $released -lt 1 -or !$complete){throw 'Missing report or release'}
    return [pscustomobject]@{Reports=$reports.ToArray();Flow=$flow;Share=$decision -ceq 'SHARE'}
}

function Test-JointReturns {
    $source=@('MODEL pid=10 cpu=1 locator=1',
        'READY source=TailUhd60 pid=11 width=3840 height=2160 rate=60/1 codec=NV12 formats=1 flags=0',
        'EXIT pid=11 ack=True forced=False code=0','MODEL_EXIT pid=10 ack=True forced=False code=0')
    $head=@('READY desk')+$source
    $l='1,1,0,0,0,0,0,0,1,0,0,0,1,25'
    $r='2,2,0,0,0,0,0,0,0,0,1,1,1,300'
    $phases='65,5,10,0,0,0,0,0,20,5,5,0,0,0,0,0,0,0,0,3,0'
    $summary="RESULT 2500,80,0,1 $l $r 10,1,1 $phases"
    $flow='FLOW 95,2,1,2,3,1,1,1,1,1,128 0,1,0,0,0,0,0,1,0,0 0,2,0,0,0,0,0,1,0,0 1,0,0,0,0 2500000,1900000,200000,400000,0'
    $again=$flow.Replace('2,3,1,1,1,1,1,128','2,3,2,1,0,1,1,128').Replace(' 1,0,0,0,0 ',' 0,1,0,0,0 ').Replace('400000,0','400000,1')
    $auto=$summary.Replace(' 10,1,1 ',' 10,1,0 ')
    if(!(Read-DeskReturn ($head+@($auto,$again,'SHARE','CLOSED'))).Share){throw 'Rechecked return'}
    foreach($invalid in @($again.Replace(' 0,1,0,0,0 ',' 1,0,0,0,0 '),$again.Replace('400000,1','400000,2'),
        $again.Replace('2,3,2,1,0','2,3,0,1,0'))){
        try {$null=Read-DeskReturn ($head+@($auto,$invalid,'SHARE','CLOSED'))} catch {continue}
        throw 'Invalid automatic recovery'
    }
    $good=$head+@($summary,$flow,'SHARE','CLOSED')
    if(!(Read-DeskReturn $good).Share -or (Read-DeskReturn ($head+@('DISCARD','CLOSED'))).Share -or
       (Read-DeskReturn @('READY desk','DISCARD','CLOSED')).Share){throw 'Return check'}
    if(!(Read-DeskReturn ($head+$source+@($summary,$flow,'SHARE','CLOSED'))).Share){throw 'Repeated round trip'}
    foreach($bad in @(
        ($head+@($summary,$summary,$flow,'SHARE','CLOSED')),
        ($head+@($source[0],$source[3],$summary,$flow,'SHARE','CLOSED')),
        ($head+@($source[0],$source[1],$summary,$flow,'SHARE','CLOSED')))){
        try {$null=Read-DeskReturn $bad} catch {continue}
        throw 'Incomplete or repeated result accepted'
    }
    # Actual detached result + injected device handshake (no camera in Verify).
    $lines=@(Get-Content -LiteralPath "$ev\joined.log" -Encoding utf8 | Where-Object {$_ -cmatch '^(RESULT |FLOW |SHARE$)'})
    if(!(Read-DeskReturn ($head+$lines+@('CLOSED'))).Share){throw 'Constructed round trip'}
    foreach($case in @(@(0,'READY lamps'),@(1,'MODEL pid=11 cpu=1 locator=1'),@(3,'EXIT pid=12 ack=True forced=False code=0'),
        @(4,'MODEL_EXIT pid=10 ack=True forced=True code=0'),@(5,'LIGHTS 1,1,2,0'),@(5,"RESULT 2500,2,0,1 $l $r 0,0,0 $phases"),
        @(5,"RESULT 2500,80,0,1 $l 2,2,0,0,0,0,0,0,0,0,1,1,0,300 0,0,0 $phases"),@(6,$summary),@(7,'DISCARD'),
        @(7,'REOPEN bad'),@(8,'SHARE'),@(5,"RESULT 2500,80,0,1 $l $r 81,1,1 $phases"),
        @(5,$summary.Replace('65,5,10','66,5,10')),@(5,$summary.Replace('20,5,5','20,6,5')),
        @(5,$summary.Replace('0,3,0','0,2,0')),@(6,$flow.Replace('95,','80,')),@(6,$flow.Replace('1,128','1,-1')),
        @(5,$summary.Replace('2500,80','120001,80')),
        @(6,$flow.Replace(' 2500000,1900000,200000,400000,0','')),
        @(6,$flow.Replace('2500000','2501000')),@(6,$flow.Replace('1900000','2350000')),
        @(6,$flow.Replace('400000,0','600001,0')),@(6,$flow.Replace('400000,0','400000,1')),
        @(6,$flow.Replace('200000,400000','-1,400000')),
        @(6,$flow.Replace('2,3,1,1','2,3,2,1')),@(6,$flow.Replace(' 1,0,0,0,0',' 0,0,0,0,0')))){
        $bad=$good.Clone()
        $bad[$case[0]]=$case[1]
        try {$null=Read-DeskReturn $bad} catch {continue}
        throw 'Invalid return accepted'
    }
    Write-Output 'PASS preflight, detached return, timing and review checks, 32 invalid controls, no device or personal access'
    return
}
