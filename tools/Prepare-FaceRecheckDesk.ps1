# Preserve all inputs (including the 13.5 launcher's byte-level checks).
# Called by Test-FaceRecheckDesk only, after checking the r17 input manifest.
function Write-RecheckDeskSources([string]$Target, [hashtable]$Originals, [hashtable]$Hashes) {
    function Write-DeskUnit([string]$Name, [Collections.IDictionary]$Changes) {
        $source=$Originals[$Name]
        if((Get-FileHash -LiteralPath $source).Hash -cne $Hashes[$source]){throw "Source mismatch $Name"}
        $body=[IO.File]::ReadAllText($source).Replace("`r`n","`n")
        foreach($old in $Changes.Keys) {
            $find=$old.Replace("`r`n","`n")
            $at=$body.IndexOf($find,[StringComparison]::Ordinal)
            if($at -lt 0 -or $at -ne $body.LastIndexOf($find,[StringComparison]::Ordinal)){
                throw "Expected one insertion point: $Name $old"
            }
            $body=$body.Replace($find,$Changes[$old].Replace("`r`n","`n"))
        }
        $dest=Join-Path $Target $Name
        if(Test-Path -LiteralPath $dest){throw 'Fresh output required'}
        [IO.File]::WriteAllText($dest,$body)
    }

    Write-DeskUnit 'Session.cs' ([ordered]@{
        '        phase=Phase.Faulted;'=@'
        phase=Phase.Faulted;
        ObserveTiming();
'@
        ("        ObserveTransition();`n        if(timer==null")=@'
        ObserveTiming();
        ObserveTransition();
        if(timer==null
'@
        ("        phase=Phase.Closed;`n            ObserveTransition();")=@'
        phase=Phase.Closed;
            ObserveTiming();
            ObserveTransition();
'@
    })

    Write-DeskUnit 'Tracking.cs' ([ordered]@{
        'internal Location Site'=@'
internal bool Direct {get;private set;}
    internal Location Site
'@
        'out var eye,out _'='out var eye,out bool assisted'
        'position=p; Site=eye;'='position=p; Site=eye; Direct=!assisted;'
        'private VersionTag epoch;'=@'
private VersionTag epoch;
    private bool predicting;
'@
        'if(v.Version!=epoch) { reset(); epoch=v.Version; }'=@'
if(v.Version!=epoch || predicting && !canPredict) { reset(); epoch=v.Version; }
        predicting=canPredict;
'@
        'Loss loss,ReadOnlySpan<float> pair)'='Loss loss,ReadOnlySpan<float> pair,Supports? head=null)'
        'Sight.Visible,phase),spot,loss);'='Sight.Visible,phase),spot,loss,head);'
    })

    Write-DeskUnit 'BlinkGuard.cs' ([ordered]@{
        'private static bool Usable'='internal static bool Usable'
    })

    Write-DeskUnit 'SingleRecovery.cs' ([ordered]@{
        'stream.End(work,key,spot,loss,pixels);'='stream.End(work,key,spot,loss,pixels,loss==Loss.None && crop.Direct ? mesh.Support : null);'
    })

    Write-DeskUnit 'Continuity.cs' ([ordered]@{
        'using Step ='=@'
using Rightpad.Face.Demonstration;
using Step =
'@
        'private sealed class Continuity'='private sealed partial class Continuity'
        '            Blocked=true;'=@'
            CancelReview();
            Blocked=true;
'@
        '            Pending=Blocked=false;'=@'
            CancelReview();
            Pending=Blocked=false;
'@
        'target!=0 || r.Pending && !r.Blocked'='target!=0 || r.Pending && (!r.Blocked || r.Probe)'
        'Present(Frame frame,Position spot,Loss fault)'='Present(Frame frame,Position spot,Loss fault,Supports? head=null)'
        '                // A lost deadline can invalidate the ticket while the locator'=@'
                // Settle may have expired the previous position before we see
                // that this result itself is stale. Revoke review in either order.
                if(phase==Phase.Running && r.Pending && frame.Version.Run==version.Run &&
                    frame.Key.ArrivalUs>r.LastGood && (fault==Loss.Stale || !frame.Key.Current(now)))
                    r.CancelReview();
                // A lost deadline can invalidate the ticket while the locator
'@
        '            r.Spot=spot;'=@'
            r.Spot=spot;
            r.Head=head;
'@
        '                    r.Locked=spot;'=@'
                    r.Locked=spot;
                    r.LockedHead=head;
'@
        'r.Spot=default; r.Fault'='r.Spot=default; r.Head=null; r.Fault'
        '            r.Locked=r.CandidateSpot;'=@'
            r.Locked=r.CandidateSpot;
            r.LockedHead=r.CandidateHead;
            r.CandidateHead=null;
'@
        ("        r.CandidateAt=0;`n        if(!lost")=@'
        r.CandidateAt=0;
        r.CandidateHead=null;
        if(!lost
'@
        '                r.Pending=false;'=@'
                r.Pending=false;
                r.CancelReview();
                r.LockedHead=null;
'@
        '        if(!r.InSubmit && why'=@'
        r.LossBoundary(why,target!=0);
        if(!r.InSubmit && why
'@
        ("            r.Block(Recheck.Continuity);`n            requireConfirmation=true;")=@'
            r.PositionDoubt();
            requireConfirmation=true;
'@
        '        r.CandidateSpot=r.Spot;'=@'
        r.CandidateSpot=r.Spot;
        r.CandidateHead=r.Head;
'@
        ("        if(!requireConfirmation || !r.Pending || r.Blocked) return false;`n        if(r.Fault!=Loss.None || r.LockedId!=id || !r.Spot.Continuous(r.Locked))`n        {`n            r.Block(Recheck.Continuity);`n            return false;`n        }")=@'
        if(!requireConfirmation || !r.Pending) return false;
        if(r.Fault!=Loss.None || r.LockedId!=id) r.Block(Recheck.Continuity);
        else if(!r.Blocked && !r.Spot.Continuous(r.Locked)) r.PositionDoubt();
        if(r.ReviewCandidate(id,now))
        {
            RestoreAutomatic(r);
            return true;
        }
        if(r.Blocked) return false;
'@
        ("        r.Automatic++;`n        r.MaxRecovery=Math.Max(r.MaxRecovery,now-r.LastGood);`n        // Same lock operation as initial acquisition, no fake click. The`n        // accepting neutral frame is consumed here, never passed to Actions.`n        LockTarget();")='        RestoreAutomatic(r);'
    })

    Write-DeskUnit 'Recognition.cs' ([ordered]@{
        'internal volatile bool Lose, Reject;'=@'
internal volatile bool Lose, Reject;
    internal int Disturb;
'@
        'if (Lose || Reject) mesh = new(new(key,-22,false,Reject,false,default,default),null);'=@'
if (Lose || Reject) mesh = new(new(key,-22,false,Reject,false,default,default),null);
                    else if(Interlocked.Exchange(ref Disturb,0)!=0) mesh=RecheckCases.Shift(mesh);
'@
    })

    Write-DeskUnit 'Panel.Desk.cs' ([ordered]@{
        'diagnostic=run.Report(info,notices);'=@'
var time=session.Times();
            diagnostic=run.Report(info,notices)+" "+time.Pack();
'@
        'total.Report(run.Ended - run.First)'='total.Report(time.ElapsedUs)'
        '        var back = Btn("back"'=@'
        var times=session.Times();
        if(times.RunningUs>0) Row(Fitted(Text(times.Line,font-2,"Muted")));
        var back = Btn("back"
'@
        '!running?"已暂停":confirming?'=@'
!running?"已暂停":confirming && session.Reviewing?"正在复核，请自然放松双眼":
                confirming?
'@
    })

    Write-DeskUnit 'ContinuousChecks.cs' ([ordered]@{
        'private sealed class Run : IDisposable'='internal sealed class Run : IDisposable'
        'private long now = 1_000_000, n;'=@'
internal long now = 1_000_000;
        private long n;
'@
    })

    Write-DeskUnit 'Illustrated.cs' ([ordered]@{
        'ContinuousChecks.Verify(raw[0],pattern);'=@'
ContinuousChecks.Verify(raw[0],pattern);
                RecheckCases.Verify(raw[0],pattern);
'@
    })

    Write-DeskUnit 'Checks.cs' ([ordered]@{
        '        run.Reject=true;'=@'
        BackgroundReview(run);
        run.Reject=true;
'@
        'session.ContinuityReport().Manual==1'='session.ContinuityReport().Manual==2'
        'notices==1,"Old press'='notices==2,"Old press'
        '{Automatic:4,Manual:1,Confirmed:1}'='{Automatic:5,Manual:2,Confirmed:1}'
        '!loop.IsEnabled && notices==2'='!loop.IsEnabled && notices==3'
        'four automatic recoveries'='four quick returns and one rechecked recovery'
        'fresh.Light == None && notices == 0'='fresh.Light == None && session.Times()==default && notices == 0'
    })
}
