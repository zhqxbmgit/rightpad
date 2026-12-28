# Read PE files as data using ildasm /text. Never launch, load, copy or alter a
# previous package. Compare disassembled bodies, including offsets and operands.
function Read-FrameMethods([string]$Binary,[string]$Filter) {
    $ild = 'C:\Program Files (x86)\Microsoft SDKs\Windows\v10.0A\bin\NETFX 4.8 Tools\x64\ildasm.exe'
    $lines = & $ild /text /nobar /utf8 $Binary
    if ($LASTEXITCODE -ne 0) { throw 'Static metadata inspection failed' }
    $methods = @{}
    $start = -1
    for ($i=0;$i -lt $lines.Length;$i++) {
        if ($lines[$i] -match '^\s*\.method ') { $start=$i }
        if ($start -lt 0 -or $lines[$i] -notmatch '^\s*} // end of method (.+)$') { continue }
        $name=$Matches[1].Trim()
        if ($name -match $Filter) {
            $body=($lines[$start..$i] -join [Environment]::NewLine)
            # Method numbering can move when a different state machine is
            # emitted. Match by owner/method, keep the original body intact.
            $name=$name -replace '<ReadJointAsync>d__\d+','<ReadJointAsync>'
            $methods[$name]+=$body+[Environment]::NewLine
        }
        $start=-1
    }
    return $methods
}

function Get-FrameSlice([string]$Body,[string]$From,[string]$Until) {
    $first=$Body.LastIndexOf($From,[StringComparison]::Ordinal)
    $last=$Body.IndexOf($Until,$first,[StringComparison]::Ordinal)
    if ($first -lt 0 -or $last -le $first) {throw "Missing interval $From"}
    $start=$Body.LastIndexOf('IL_',$first,[StringComparison]::Ordinal)
    $offset=[Convert]::ToInt32($Body.Substring($start+3,4),16)
    $slice=$Body.Substring($start,$last+$Until.Length-$start)
    [regex]::Replace($slice,'IL_([A-Fa-f0-9]{4})',{
        param($match)
        'IL+'+([Convert]::ToInt32($match.Groups[1].Value,16)-$offset)
    })
}

function Test-FrameHistory([string]$Root,[string]$Evidence) {
    $sets=@{}
    $files=foreach ($name in 'joint','night') {
        $id=if($name -eq 'joint'){'20261226-face-jointwatch-recheck-r1'}else{'20261227-face-nightshare-r2'}
        $past="$Root\test-results\$id\evidence"
        $list=Get-Content -Raw -LiteralPath "$past\watch-files.json" | ConvertFrom-Json
        $ready=Get-Content -Raw -LiteralPath "$past\$name-ready.json" | ConvertFrom-Json
        $exitProof=Get-Content -Raw -LiteralPath "$past\$name-exit.json" | ConvertFrom-Json
        if ($exitProof.Status -cne 'Complete' -or !$exitProof.ReleaseConfirmed -or !$exitProof.TicketUnchanged) {
            throw "Incomplete historical record $id"
        }
        foreach ($entry in $list) {
            $path=$entry.Path
            $file=Split-Path $path -Leaf
            if ($path -like "$RightpadSourceRoot\*" -and $file -match '^(TinyVideo|JointWire|ExposureReader|Readings|Bridge|RateStudy|Measurements|JointStudy|WatchFeed|Program|Panel|PersonalIngress|NightResult|AssistantSummary)\.cs$|^(Test-Face(Joint|Night)Watch|NightWatchSummary)\.ps1$|^Rightpad.Face.(Joint|Night)Watch.csproj$') {
                [pscustomobject]@{Task=$id;File=$path;Hash=$entry.Hash;Current=((Get-FileHash -LiteralPath $path).Hash -eq $entry.Hash)}
            }
        }
        $sets[$name]=@{}
        foreach ($kind in 'worker','watch','host') {
            $binary=switch ($kind) {
                worker { 'TinyVideo.exe' }
                watch { "Rightpad.Face.$($name.Substring(0,1).ToUpper()+$name.Substring(1))Watch.dll" }
                host { 'Rightpad.Face.Natural.dll' }
            }
            $build=@($list | Where-Object { $_.Path -like "$Root\builds\windows\$id\*\$binary" -and
                $_.Path -notlike "*\Rightpad.Face.Natural\bin\*" })
            $release=@($ready | Where-Object Path -eq "$Root\test-results\$id\candidate\$name-once\$binary")
            if ($build.Count -ne 1 -or $release.Count -ne 1 -or $release[0].Hash -cne $build[0].Hash -or
                (Get-FileHash -LiteralPath $build[0].Path).Hash -cne $build[0].Hash) {throw "Build identity $binary"}
            [pscustomobject]@{Task=$id;File=$build[0].Path;Hash=$build[0].Hash;Current=$true}
            $filter=switch ($kind) {
                worker { '^(ExposureReader|Readings)::|^JointWire::(RequestSlot|CheckFormat|Write|MatchesRate|Accepts)|^TinyVideo::(Rate|Encoding|ConvertedFormat)|<Open>.*(MoveNext|b__)' }
                watch { '^(WatchFeed::(Confirm|Source)|JointStudy::(Capture|Complete|Poll)|Samples::(Read|Add)|RateStudy::Add|Readings::Unpack)' }
                host { '::SlotCommand$|<ReadJointAsync>.*MoveNext' }
            }
            $methods=Read-FrameMethods $build[0].Path $filter
            if (!$methods.Count) {throw "No IL for $kind"}
            $sets[$name][$kind]=$methods
            if ($kind -eq 'worker') {
                $open=@($methods.Keys | Where-Object {$_ -match '<Open>.*MoveNext'})
                if ($open.Count -ne 1 -or $methods[$open[0]] -notmatch '(?s)::get_Bgra8.*::CreateFrameReaderAsync.*::TryAcquireLatestFrame.*::get_Measuring.*::ReadFrame.*::get_SoftwareBitmap.*::get_Measuring.*::TryReadControls.*::Emit') {
                    throw "Unexpected read order in $id"
                }
                $sets[$name]['frame']=Get-FrameSlice $methods[$open[0]] 'JointWire::CheckFormat(' 'TinyVideo::StageBitmap('
            }
            if ($kind -eq 'watch') {
                $sets[$name]['statistics']=Get-FrameSlice $methods['JointStudy::Capture'] 'RateStudy::Add(' 'FieldMeter::Add('
            }
        }
    }
    $files | Export-Csv -NoTypeInformation -Encoding UTF8 -LiteralPath "$Evidence\history.csv"
    $rows=foreach ($kind in 'worker','watch','host') {
        $old=$sets.joint[$kind]
        $new=$sets.night[$kind]
        foreach ($method in ($old.Keys | Sort-Object)) {
            if (!$new.ContainsKey($method)) {throw "Unmatched method $method"}
            [pscustomobject]@{Component=$kind;Method=$method;SameIL=($old[$method] -ceq $new[$method])}
        }
    }
    foreach ($slice in 'frame','statistics') {
        if (!$sets.joint[$slice] -or $sets.joint[$slice] -cne $sets.night[$slice]) {throw "Changed block $slice"}
        $rows+=[pscustomobject]@{Component='relative-offset block';Method=$slice;SameIL=$true}
    }
    foreach ($target in 'ExposureReader::ReadFrame','ExposureReader::ReadMetadata','ExposureReader::Lookup',
        'ExposureReader::TryReadControls','Readings::Pack','JointWire::RequestSlot') {
        if (!$sets.joint.worker[$target] -or $sets.joint.worker[$target] -cne $sets.night.worker[$target]) {
            throw "Check worker IL $target"
        }
    }
    $rows | Export-Csv -NoTypeInformation -Encoding UTF8 -LiteralPath "$Evidence\method-comparison.csv"
    Write-Output "PASS static comparison of six build files against both historical inventories"
}
