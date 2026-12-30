#if !DESK_CHECK
#error Detached tests only.
#endif
using Rightpad.Face.Demonstration;
using static Rightpad.Face.EyeActions.Checks;
using Run = Rightpad.Face.EyeActions.ContinuousChecks.Run;
using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

internal static class RecheckCases
{
    // Perturb only one synthetic reply after the blank. All following
    // replies, including the neutral test, go through the normal stream.
    internal static Mesh Shift(Mesh mesh)
    {
        var e=mesh.Eyes;
        var h=mesh.Support!.Value;
        double span=new Position(e.Right.A,e.Left.B).Span;
        Pixel Move(Pixel p,double n)=>new(p.X+n*span,p.Y);
        Corners Eye(Corners x)=>new(Move(x.A,.22),Move(x.B,.22));
        return new(e with {Left=Eye(e.Left),Right=Eye(e.Right)},
            new(Move(h.Right,.17),Move(h.Left,.17),Move(h.Bridge,.17),Move(h.Top,.17)));
    }

    private static void Doubt(Run r,int missing=1)
    {
        r.Break(missing:missing);
        Assert(r.Feed(.22,Step.Left,.17)==Loss.None && r.V.Target==0 && !r.V.Any &&
            r.Info is {Manual:1,Automatic:0},"Expected soft continuity doubt");
    }

    private static void Compare(byte[] texture,Mesh face)
    {
        foreach(bool previous in new[]{true,false})
        {
            using var r=new Run(texture,face);
            if(previous) r.S.UsePreviousWait();
            Doubt(r);
            r.Repeat(3);
            Assert(r.V.Confirmation!=null && r.S.Reviewing!=previous,"Review or hard wait");
            var token=r.V.Confirmation!.Value;
            int count=r.S.Summary().Frames;
            r.Repeat(7);
            Assert(!r.V.Any && r.V.Target==0 && r.S.Summary().Frames==count,"Short review admitted");
            // A stale click is tested separately. Here the only authority is
            // uninterrupted position and new rest, with no panel at all.
            r.Feed();
            Assert(r.S.Summary().Frames==count && r.V.Changes==2,"Neutral frame leaked");
            if(!previous)
            {
                Assert(r.Info is {Manual:1,Automatic:1,Confirmed:0,Requests:1} &&
                    !r.S.Reviewing && r.V.Target==1 && r.V.Confirmation==null &&
                    !r.Lane.Select(token),"Auto lock or stale token");
                Assert(r.S.Times()==new TimespanSummary(540000,540000,220000,160000,240000,1),
                    "Lock is not coverage "+r.S.Times());
            }
            r.Repeat(50);
            var t=r.S.Times();
            if(previous)
            {
                Assert(r.Info.Automatic==0 && r.V.Confirmation==token &&
                    t==new TimespanSummary(1540000,1540000,220000,1160000,1240000,0),"Previous wait "+t);
            }
            else
            {
                Assert(t==new TimespanSummary(1540000,1540000,1200000,160000,260000,1),"New wait "+t);
                r.Repeat(4,0,Step.Right);
                r.Repeat(6);
                Assert(r.S.Summary() is {Complete:true,L.Holds:1,L.Released:1,R.Taps:1,R.Released:1},
                    "Fresh action missing");
            }
            Console.WriteLine($"PASS RECHECK paired previous={previous} active,covered,wait,longest,reviewed={t.Pack()}");
        }
    }

    private static void Evidence(byte[] texture,Mesh face)
    {
        using(var r=new Run(texture,face))
        {
            Doubt(r);
            r.Repeat(20,0,Step.Left);
            r.Repeat(4);
            r.Feed(vote:Step.Uncertain);
            r.Repeat(6);
            r.Feed(vote:Step.Block);
            r.Repeat(6);
            Assert(r.V.Confirmation!=null && r.S.Reviewing && r.V.Target==0 && !r.V.Any &&
                r.V.Changes==2 && r.S.Times().CoveredUs==220000,"False rest or new action");
            Assert(r.Lane.Select(r.V.Confirmation!.Value),"Last instant selection");
            r.Feed();
            Assert(r.V.Target!=0 && r.Info is {Confirmed:0,Automatic:1} && r.V.Changes==2,"Double authority");
            r.Repeat(6,0,Step.Left);
            Assert(r.V.Changes==2,"Replayed hold after recheck");
        }
        using(var r=new Run(texture,face))
        {
            Doubt(r);
            r.Repeat(6,0,Step.Right);
            Assert(r.Lane.Select(r.V.Confirmation!.Value),"Explicit review selection");
            r.Feed(vote:Step.Right);
            Assert(r.Info is {Confirmed:1,Automatic:0} && !r.V.Any && r.S.Times().Reviewed==0,
                "Manual choice lost");
        }
        using(var r=new Run(texture,face))
        {
            Doubt(r);
            r.Repeat(8);
            r.Feed(gap:true);
            r.Repeat(10);
            Assert(r.S.Reviewing && r.Info.Automatic==0,"Evidence spliced through another loss");
            r.Feed();
            Assert(r.Info.Automatic==1 && r.S.Times().Reviewed==1,"Fresh retry after brief gap");
        }
        using(var r=new Run(texture,face))
        {
            Doubt(r,20); // fourth return at 480 ms, neutral verification can finish later
            r.Repeat(13);
            Assert(r.Info.Automatic==1 && r.S.Times().Reviewed==1,"In-time geometry");
        }
        Console.WriteLine("PASS RECHECK stable lock before deadline, prolonged closure, uncertain, block, click race, explicit choice and fresh retry");
    }

    private static void Veto(byte[] texture,Mesh face)
    {
        foreach(string fault in new[]{"deadline","head","shape","missing","late drift","pause","clear",
            "rebind","jump","ambiguous","duplicate","changed","stale voter","old epoch"})
        {
            using var r=new Run(texture,face);
            Doubt(r,fault=="deadline"?21:1);
            r.Repeat(5);
            Assert(r.V.Confirmation!=null,"Wait absent "+fault);
            if(fault!="deadline") Assert(r.S.Reviewing,"Early veto "+fault);
            switch(fault)
            {
                case "deadline": break; // third aligned submission exactly at 500 ms
                case "head": r.Feed(.24); break;
                case "shape": r.Feed(.06,head:.09,inconsistent:true); break;
                case "missing": r.Feed(omit:true); break;
                case "late drift": r.Feed(.10); break;
                case "pause":
                    r.S.Interrupt(Cause.Paused);
                    Assert(r.S.Resume(r.V.Version),"Resume");
                    break;
                case "clear": r.S.Interrupt(Cause.ReleasedAll); break;
                case "rebind": Assert(r.S.Apply(r.V.Version,Plan.DefaultTaps),"Rebind"); break;
                case "jump": Assert(r.Feed(.50)==Loss.Jump,"Coarse veto"); break;
                default:
                    var version=r.V.Version;
                    r.now+=20_000;
                    var key=new Ticket(1,22,r.now,22,1); // 14 locked + blank + shift + five returns
                    if(fault=="duplicate") key=key with {Source=21};
                    if(fault=="stale voter") r.now+=110_000;
                    if(fault=="old epoch") version=version with {Revision=version.Revision-1};
                    var f=Examples.Generate(version,key,Step.Rest);
                    if(fault=="changed") f=f with {Target=2};
                    var kind=fault is "ambiguous" or "old epoch"?Loss.Ambiguous:Loss.None;
                    r.S.Present(f,new(face.Eyes.Right.A,face.Eyes.Left.B),kind,face.Support);
                    break;
            }
            Assert(!r.S.Reviewing,"Veto not sticky "+fault);
            r.Repeat(32);
            r.Manual(fault);
            Assert(r.S.Times().Reviewed==0,"Risky return "+fault);
        }
        Console.WriteLine("PASS RECHECK hard vetoes incl 500ms equality, displacement, unsupported shape, drift, pause, clear, rebind, jump, ambiguity, source, id, stale and old epoch");
    }

    private static void Intervals()
    {
        long now=1_000_000,n=0;
        using var s=new Session(()=>now);
        s.EnableContinuity();
        Assert(s.Apply(s.Read().Version,Plan.DefaultTaps) && s.Resume(s.Read().Version),"Time setup");
        void Send(long ms,Loss loss=Loss.None)
        {
            now=1_000_000+ms*1000;
            s.Pulse(s.Read().Version);
            var key=new Ticket(1,++n,now,n,0);
            s.Present(Examples.Generate(s.Read().Version,key,Step.Rest),Scenarios.Center,loss);
        }
        Send(20); Send(40); Send(60); Send(80);
        now=1_250_000;
        var late=new TimespanSummary(250000,250000,100000,0,70000,0);
        Assert(s.Times()==late && s.Times()==late && s.Read().Target!=0,"Read advanced state");
        s.Tick();
        Assert(s.Times()==late && s.Read().Target==0,"Late expiry coverage");
        Send(270); Send(290); Send(310); Send(330);
        Assert(s.Read().Target==1 && s.Times().CoveredUs==100000,"Fast recovery changed");
        Send(350);
        now=1_390_000;
        s.Interrupt(Cause.Paused);
        now=2_390_000;
        Assert(s.Resume(s.Read().Version),"Explicit pause");
        Send(1410); Send(1430); Send(1450);
        Assert(s.Read().Confirmation!=null,"Resumed without confirmation");
        Send(1470,Loss.NoFace); Send(1490); Send(1510); Send(1530);
        now=2_610_000;
        s.Dispose();
        now+=1000000;
        var t=s.Times();
        Assert(t==new TimespanSummary(1610000,610000,140000,160000,170000,0),"Timing "+t);
        Console.WriteLine($"PASS RECHECK late expiry, first new decision, pause excluded, token churn, stop while waiting: {t.Pack()}");
    }

    internal static void Verify(byte[] drawing,Mesh face)
    {
        var texture=new byte[drawing.Length];
        try
        {
            new Random(137).NextBytes(texture);
            Compare(texture,face);
            Evidence(texture,face);
            Veto(texture,face);
            Intervals();
        }
        finally { Array.Clear(texture); }
        Console.WriteLine("PASS RECHECK complete");
    }
}

internal sealed partial class Panel
{
    private void BackgroundReview(Recognition run)
    {
        Deactivate();
        run.Lose=true;
        WaitFor(()=>session.ContinuityReport().Episodes==5,"Background gap");
        run.Pose=Left;
        Interlocked.Exchange(ref run.Disturb,1);
        run.Lose=false;
        WaitFor(()=>confirming && session.Reviewing,"Review mounted");
        var token=session.Read().Confirmation;
        int frames=session.Summary().Frames;
        var before=session.Times();
        WaitFor(()=>session.Times().WaitingUs-before.WaitingUs>=250000,"Neutral withheld");
        Snapshot("11-review",780,510);
        Expect(session.Read() is {Target:0,Any:false} && session.Summary().Frames==frames &&
            session.Times().CoveredUs==before.CoveredUs && notices==1,"Review counted as effective");
        run.Pose=None;
        WaitFor(()=>session.Times().Reviewed==1 && !confirming,"Auto return in background");
        More(15);
        RecordBackground(false);
        var after=session.Times();
        Expect(token!=null && session.Read() is {Target:1,Confirmation:null,Any:false} &&
            !buttons.ContainsKey("confirm") && session.ContinuityReport() is {Confirmed:0,Automatic:5} &&
            background>=15 && after.WaitingUs>0 && after.CoveredUs>before.CoveredUs &&
            after.LongestUs>=after.WaitingUs && session.Summary().L.Lights==1,"Background recheck");
        Console.WriteLine($"PASS RECHECK background, no click, effective after new frame, no replay: {after.Pack()}");
    }
}
