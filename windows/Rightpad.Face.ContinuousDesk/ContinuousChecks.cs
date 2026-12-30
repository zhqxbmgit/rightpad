#if !DESK_CHECK
#error Never compile synthetic input into the local program.
#endif
using Rightpad.Face.Demonstration;
using static Rightpad.Face.EyeActions.Checks;
using Step = Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

internal static class ContinuousChecks
{
    // The same CPU landmark reply and controlled geometry are sent to both
    // versions. Only the isolated check can select the historical branches.
    private sealed class Run : IDisposable
    {
        internal readonly Session S;
        internal readonly SingleRecovery Lane;
        internal View V => S.Read();
        internal RecoveryInfo Info => S.ContinuityReport();
        private readonly byte[] raster;
        private readonly Mesh mesh;
        private readonly double unit;
        private Step phase;
        private long now = 1_000_000, n;
        internal int Predictions;
        internal Run(byte[] raw, Mesh face, bool old = false)
        {
            raster=raw;
            mesh=face;
            unit=new Position(face.Eyes.Right.A,face.Eyes.Left.B).Span;
            S=new Session(()=>now);
            Lane=new SingleRecovery(S,(_,_)=>{ Predictions++; return phase; },()=>{},()=>now);
            Lane.Guard.Baseline=old;
            var plan = new Plan(Plan.DefaultTaps.LeftEye with {Mode=Hold},Plan.DefaultTaps.RightEye,new());
            Assert(S.Apply(V.Version,plan) && S.Resume(V.Version),"Setup");
            Repeat(10);
            Assert(V.Target!=0 && !V.Any,"Initial target");
        }

        internal Loss Feed(double x=0, Step vote=Step.Rest, double? head=null, bool gap=false,
            bool omit=false, bool inconsistent=false)
        {
            now+=20_000;
            S.Pulse(V.Version);
            var job=Lane.Begin();
            var key=new Ticket(1,++n,now,n,(int)(n%3));
            phase=vote;
            Pixel Shift(Pixel p,double offset)=>new(p.X + unit*offset,p.Y);
            Corners Move(Corners c)=>new(Shift(c.A,x),Shift(c.B,x));
            var e=mesh.Eyes;
            var h=mesh.Support!.Value;
            double d=head??x;
            var marks=new Supports(Shift(h.Right,d),Shift(h.Left,d),Shift(h.Bridge,d),Shift(h.Top,inconsistent?0:d));
            var face=gap ? new Mesh(new(key,-22,false,false,false,default,default),null) :
                new Mesh(e with {Key=key,Left=Move(e.Left),Right=Move(e.Right)},omit?null:marks);
            int before=Predictions;
            var loss=Lane.Complete(job,new HeldFrame(key,gap?[]:raster,false),true,face);
            Assert(Lane.Empty,"Pixels retained");
            if (loss!=Loss.None)
                Assert(!V.Any && V.Light==None && before==Predictions,"Invalid frame admitted");
            return loss;
        }

        internal void Repeat(int frames,double x=0,Step vote=Step.Rest)
        {
            for(int i=0;i<frames;i++) Feed(x,vote);
        }
        internal void Break(double offset=0,int missing=1)
        {
            Repeat(4,offset,Step.Left);
            Assert(V.LeftOwner?.Mode==Hold,"Missing hold");
            Assert(Feed(gap:true)==Loss.NoFace && !V.Any && V.Last is {Down:false} up &&
                up.At==now && V.Target==0,"Release on first blank");
            for(int i=1;i<missing;i++) Feed(gap:true);
        }
        internal void Recovered(double x=0)
        {
            Assert(Info is {Episodes:1,Manual:0,Automatic:1,Requests:0} &&
                   V.Target!=0 && !V.Any && V.Changes==2,"Did not reacquire without replay");
            Repeat(5,x);
            Repeat(4,x,Step.Right);
            Repeat(6,x);
            Assert(S.Summary() is {Complete:true,L.Holds:1,L.Released:1,R.Taps:1,R.Released:1},"New gesture");
        }
        internal void Manual(string name)
        {
            Repeat(10);
            Assert(Info is {Automatic:0,Manual:1} && V.Confirmation!=null && !V.Any,name);
            Repeat(5,0,Step.Left);
            Assert(!V.Any && V.Changes==2,"Blocked target triggered");
        }
        public void Dispose()=>Lane.Dispose();
    }

    private static void Compare(byte[] texture,Mesh face)
    {
        foreach(bool old in new[]{true,false})
        {
            using var r=new Run(texture,face,old);
            // Settle in small steps without leaving the historical range.
            for(int i=1;i<=10;i++) r.Repeat(6,i*.04);
            r.Break(.40,10);
            for(int i=0;i<3;i++)
                Assert(r.Feed(.48)==(old?Loss.Jump:Loss.None),"Coarse range comparison");
            r.Repeat(9,.40);
            if(old)
                Assert(r.Info is {Episodes:1,Manual:1,Automatic:0,Failures:13} &&
                       r.Info.ByEpisode[(int)Loss.NoFace]==1 && r.Info.ByReason[(int)Loss.Jump]==3 &&
                       r.Info.ManualCauses[(int)Recheck.Continuity]==1 && r.V.Confirmation!=null,"Baseline failure");
            else
            {
                Assert(r.Lane.Guard.Rebased>0 && r.Info.Failures==10,"Settled reference not used");
                r.Recovered(.40);
            }
        }
        Console.WriteLine("PASS CONTINUOUS paired gradual relocation then blank and 3 returns beyond initial range: 1 manual -> 1 automatic, release first, new action only");
        foreach(bool old in new[]{true,false})
        {
            using var r=new Run(texture,face,old);
            r.Break();
            for(int i=0;i<3;i++)
            {
                int before=r.Predictions;
                var loss=r.Feed(.24,Step.Left,.11);
                if(!old) Assert(loss==Loss.Crop && before==r.Predictions && r.V.Target==0,"Outlier fed to model");
            }
            r.Repeat(4,.11,Step.Left);
            Assert(!r.V.Any && r.Info.Automatic==0,"Closure counted as rest");
            r.Repeat(3,.11);
            Assert(r.V.Target==0 && !r.V.Any,"Insufficient neutral");
            r.Repeat(4,.11);
            if(old) Assert(r.Info.Manual==1 && r.V.Confirmation!=null,"Baseline moved eyes");
            else
            {
                Assert(r.Lane.Guard.Discarded==3,"Wrong outlier count");
                r.Recovered(.11);
            }
        }
        Console.WriteLine("PASS CONTINUOUS paired small common head motion with eye outliers: 1 manual -> 1 automatic; 3 rejected crops, no prediction; require new neutral");
    }

    private static void Safety(byte[] texture,Mesh face)
    {
        foreach(string scenario in new[]{"moved","unsupported","disagree","large","persistent","deadline","drift","stale"})
        {
            using var r=new Run(texture,face);
            r.Break();
            int before=r.Lane.Guard.Rebased;
            switch(scenario)
            {
                case "moved": r.Feed(.24); break;
                case "unsupported": r.Feed(.24,head:.11,omit:true); break;
                case "disagree": r.Feed(.24,head:.11,inconsistent:true); break;
                case "large": r.Feed(.32,head:.13); break;
                case "persistent":
                case "deadline":
                    // 20ms blank + 23 * 20ms rejected crops. At 500ms the
                    // eye filter is ineligible. A remaining jump vetoes before
                    // the timeout branch, even if the head still agrees.
                    for(int i=0;i<23;i++)
                        Assert(r.Feed(.24,Step.Left,.11)==Loss.Crop,"Suspicious input before deadline");
                    Assert(r.Info.Manual==0 && r.Info.Automatic==0 && !r.V.Any,"Pending while in range");
                    bool stillMoved=scenario=="persistent";
                    r.Feed(stillMoved ? .24 : .11,Step.Rest,.11);
                    var cause=stillMoved?Recheck.Continuity:Recheck.Timeout;
                    Assert(r.Info.ManualCauses[(int)cause]==1 && r.Info.Automatic==0,"Deadline veto "+scenario);
                    break;
                case "drift":
                    for(int i=1;i<=9;i++) r.Feed(.03*i,Step.Left);
                    break;
                case "stale":
                    r.Feed(.24,head:.11);
                    r.S.Interrupt(Cause.Paused);
                    Assert(r.S.Resume(r.V.Version),"Manual resume");
                    break;
            }
            r.Manual(scenario);
            Assert(r.Lane.Guard.Rebased==before,"Unconfirmed observation moved range");
        }
        using(var r=new Run(texture,face))
        {
            r.Repeat(4,0,Step.Left);
            Assert(r.Feed(.24,Step.Left,.11)==Loss.Jump,"Direct jump softened");
            r.Manual("direct");
        }
        using(var r=new Run(texture,face))
        {
            for(int i=1;i<=15;i++) r.Repeat(8,i*.04);
            Assert(r.Info.Episodes==0 && r.V.Target!=0,"Gradual stable movement");
            r.Break(.60);
            Assert(r.Feed(.60+.28)==Loss.Jump || r.Info.Manual==1,"Real jump after rebase");
            r.Repeat(8,.60);
            Assert(r.V.Confirmation!=null && r.Info.Automatic==0,"Unsafe after range change");
        }
        Console.WriteLine("PASS CONTINUOUS direct and returning jumps, missing or inconsistent landmarks, large anomaly, expiry, unconfirmed drift, pause and jump after range change");
    }

    private static void LongRun()
    {
        const long start=1000000, span=8L*3600*1000000;
        long time=start;
        using var s=new Session(()=>time);
        s.EnableContinuity();
        Assert(s.Apply(s.Read().Version,Plan.DefaultTaps) && s.Resume(s.Read().Version),"Long run setup");
        int expiries=0;
        using var lease=new DeskLifetime.Demand(()=>expiries++);
        for(long n=1;n<=span/20000;n++)
        {
            time+=20000;
            var version=s.Read().Version;
            s.Pulse(version);
            var key=new Ticket(1,n,time,n,(int)(n%3));
            long j=n%3000;
            var phase=j is >=20 and <=24 ? Step.Left : j is >=40 and <=44 ? Step.Right : Step.Rest;
            s.Present(Examples.Generate(version,key,phase),Scenarios.Center,j==60?Loss.NoFace:Loss.None);
            if (n%50==0)
            {
                long ms=(time-start)/1000;
                lease.Touch(ms);
                Assert(expiries==0 && !DeskLifetime.TrialEnded(false,start,time) &&
                    DeskLifetime.WithinCapture(DeskLifetime.CaptureSeconds(false),ms/1000d,ms/1000d),
                    "Unexpected ordinary stop");
            }
        }
        var info=s.ContinuityReport();
        s.Dispose();
        Assert(time-start==span && !s.Read().Any &&
            s.Summary() is {Complete:true,L.Taps:480,L.Released:480,R.Taps:480,R.Released:480} &&
            info is {Automatic:480,Manual:0,Requests:0},"8h session");
        lease.Check(span/1000+14999);
        Assert(expiries==0,"Early watchdog");
        lease.Check(span/1000+15000);
        lease.Touch(span/1000+20000);
        Assert(expiries==1,"Demand timeout");
        Assert(!DeskLifetime.TrialEnded(true,start,start+299999999) &&
               DeskLifetime.TrialEnded(true,start,start+300000000) &&
               !DeskLifetime.WithinCapture(DeskLifetime.CaptureSeconds(true),360,360) &&
               !DeskLifetime.WithinCapture(DeskLifetime.CaptureSeconds(true),365,0),"Supervised limits");
        Console.WriteLine("PASS CONTINUOUS virtual 8h, 1440000 session frames, 960 taps and releases, 480 recoveries, 0 prompts, watchdog at 15s, supervised 300s/360s limits");
    }

    internal static void Verify(byte[] drawing, Mesh face)
    {
        // Keep test texture at every shifted position. Real drawing pixels
        // and the CPU model are tested separately by Illustrated/DirectImages.
        var texture=new byte[drawing.Length];
        try
        {
            new Random(135).NextBytes(texture);
            Compare(texture,face);
            Safety(texture,face);
        }
        finally { Array.Clear(texture); }
        LongRun();
        Console.WriteLine("PASS CONTINUOUS complete");
    }
}
