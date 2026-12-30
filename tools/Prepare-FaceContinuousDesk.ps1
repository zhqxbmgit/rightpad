# Preserve all inputs (including the 13.3 launcher's byte-level checks).
# Called by Test-FaceContinuousDesk only, after checking the r15 input manifest.
function Write-ContinuousDeskSources([string]$Target, [hashtable]$Originals, [hashtable]$Hashes) {
    function Write-DeskUnit([string]$Name, [Collections.IDictionary]$Changes) {
        $source=$Originals[$Name]
        if((Get-FileHash -LiteralPath $source).Hash -cne $Hashes[$source]){throw "Source mismatch $Name"}
        $body=[IO.File]::ReadAllText($source).Replace("`r`n","`n")
        foreach($old in $Changes.Keys) {
            $at=$body.IndexOf($old,[StringComparison]::Ordinal)
            if($at -lt 0 -or $at -ne $body.LastIndexOf($old,[StringComparison]::Ordinal)){
                throw "Expected one insertion point: $Name $old"
            }
            $body=$body.Replace($old,$Changes[$old])
        }
        $dest=Join-Path $Target $Name
        if(Test-Path -LiteralPath $dest){throw 'Fresh output required'}
        [IO.File]::WriteAllText($dest,$body)
    }

    Write-DeskUnit 'Tracking.cs' ([ordered]@{
        'var p=new Position(eye.Right.A,eye.Left.B);'=@'
if(Single!=null) Guard!.RefreshRange(frame.Key,ref first);
            var p=new Position(eye.Right.A,eye.Left.B);
'@
    })
    Write-DeskUnit 'BlinkGuard.cs' ([ordered]@{
        'internal sealed class BlinkGuard('='internal sealed partial class BlinkGuard('
        '{ HeadMoved++; return false; }'=@'
{
            if(!s.Pending || atLock || !MovingEyeOutlier(s.Locked,eyes,earlier,now))
            { HeadMoved++; return false; }
        }
'@
        'internal void Clear()=>offered=reference=default;'='internal void Clear() { offered=reference=default; ResetRange(); }'
    })

    Write-DeskUnit 'Recognition.cs' ([ordered]@{
        'internal const long Limit = 300_000_000;'='internal const long Limit = DeskLifetime.TrialUs; private readonly bool supervised;'
        'internal Recognition(Session session, Func<bool> desktop)'='internal Recognition(Session session, Func<bool> desktop, bool supervised)'
        'this.desktop = desktop;'='this.desktop = desktop; this.supervised = supervised;'
        'start > 0 && now - start >= Limit'='DeskLifetime.TrialEnded(supervised,start,now)'
        'Camera.Program.TailCaptureLimit,'='DeskLifetime.CaptureSeconds(supervised),'
    })
    Write-DeskUnit 'Panel.Desk.cs' ([ordered]@{
        'new Recognition(session,desktop)'='new Recognition(session,desktop,supervised)'
        'source.First > 0 && clock() - source.First >= Recognition.Limit'='DeskLifetime.TrialEnded(supervised,source.First,clock())'
        'Text("每轮最长 5 分钟",'='Text(supervised ? "陪同体验最长 5 分钟" : "可最小化持续运行",'
        'DeviceLabel.Text = stage == Stage.Active ?'='DeviceLabel.Text = supervised && stage == Stage.Active ?'
    })
    # Only the joint, cancellable Tail path in this isolated build permits 0.
    Write-DeskUnit 'Capture.cs' ([ordered]@{
        'seconds==(mode=="TailUhd60" && link==null ? 25 : TailCaptureLimit)'=@'
(seconds==(mode=="TailUhd60" && link==null ? 25 : TailCaptureLimit) ||
                 seconds==0 && joint && mode=="TailUhd60" && stop.CanBeCanceled)
'@
        'var absoluteLimit = TimeSpan.FromSeconds(seconds+5);'='Require(seconds>0 || seconds==0 && joint && tail && stop.CanBeCanceled,"unbounded source");'
        'duration.Elapsed < absoluteLimit'='DeskLifetime.WithinCapture(seconds,duration.Elapsed.TotalSeconds,0)'
        'Stopwatch.GetElapsedTime(first,prior).TotalSeconds>=seconds'='!DeskLifetime.WithinCapture(seconds,0,Stopwatch.GetElapsedTime(first,prior).TotalSeconds)'
    })
    # JOINT_WATCH only accepts TailUhd60, command 15. Tie continued operation
    # to valid fresh slot requests. A stuck parent may leave a blocking read.
    Write-DeskUnit 'TinyVideo.cs' ([ordered]@{
        'var live = Stopwatch.StartNew();'='using (var demand = new DeskLifetime.Demand(() => Environment.Exit(71)))'
        'while (live.Elapsed.TotalSeconds < (tail ? 380 : mode=="Rate60Lights" ? 210 : 60))'='while (true)'
        'int request=RequestFrame(pipe,wire);'="int request=RequestFrame(pipe,wire);`n                        if(request==1) demand.Requested();"
    })

    Write-DeskUnit 'Illustrated.cs' ([ordered]@{
        'SingleChecks.VerifyLane(raw[0],pattern);'="SingleChecks.VerifyLane(raw[0],pattern);`n                ContinuousChecks.Verify(raw[0],pattern);"
    })
    Write-DeskUnit 'Checks.cs' ([ordered]@{
        '            p.Click("stop");'=@'
            p.displayOffset = Recognition.Limit;
            p.Step();
            Expect(p.stage == Stage.Ending,"Supervised limit");
            p.displayOffset = 0;
'@
        "displayOffset = Recognition.Limit;`n        Step();"=@'
displayOffset = 8L*3600*1_000_000;
        Step();
        Expect(stage==Stage.Active && session.Read().Any && !source.Closing,"Ordinary run expired");
        Snapshot("13-continuous",780,510);
        Click("stop");
'@
        'Stop at display deadline'='Manual stop after virtual eight hours'
        'Time limit'='Manual stop'
        'Timed cleanup'='Manual cleanup'
        '13-timeout'='13-stopped'
        'virtual limit'='virtual eight hours'
    })
}
