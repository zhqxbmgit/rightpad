using Step=Rightpad.Face.Tcn.Phase;
using static Rightpad.Face.EyeActions.Checks;

namespace Rightpad.Face.EyeActions;

internal static class Scenarios
{
    internal static readonly Position Center=new(new(800,500),new(1100,500));
    private static Position Shift(double dx)=>new(new(800+dx,500),new(1100+dx,500));
    private static Plan Pair(TriggerMode mode)=>new(
        Plan.DefaultTaps.LeftEye with {Mode=mode,TapMs=200},
        Plan.DefaultTaps.RightEye with {Mode=mode,TapMs=200},new());

    private sealed class Rig : IDisposable
    {
        internal long Now=1_000_000,N;
        internal readonly Session S;
        private readonly bool control;
        internal View V=>S.Read();
        internal RecoveryInfo Info=>S.ContinuityReport();
        internal Rig(Plan? plan=null,bool legacy=false,bool ready=true)
        {
            S=new Session(()=>Now);
            control=legacy;
            if(!legacy) S.EnableContinuity();
            Assert(S.Apply(V.Version,plan??Plan.DefaultTaps) && S.Resume(V.Version),"setup");
            if(ready) Walk("NNNNN");
        }
        internal Ticket Feed(char ch='N',Loss loss=Loss.None,int dt=20_000,Position? spot=null,long id=1)
        {
            Now+=dt;
            S.Pulse(V.Version);
            var key=new Ticket(1,++N,Now,N,(int)(N%3));
            var f=Examples.Generate(V.Version,key,(Step)"NLRXabm?".IndexOf(ch)) with {Target=id};
            if(control) S.Submit(loss==Loss.None?f:f with { Sight=Sight.Unreliable, Prediction=null });
            else S.Present(f,spot??Center,loss);
            return key;
        }
        internal void Walk(string sequence) { foreach(var c in sequence) Feed(c); }
        internal void Gap(Loss loss=Loss.Crop,int count=1)
        {
            while(count-->0) Feed(loss:loss);
        }
        internal void Pass(long us) { Now+=us; S.Tick(); }
        internal void Manual()
        {
            var shown=V.Confirmation??throw new InvalidOperationException("manual request missing");
            long click=Now;
            var k=Feed(id:1);
            if(control) { Assert(S.Confirm(shown),"old confirmation"); return; }
            Assert(!S.ConfirmFresh(shown,k with { Capture=k.Capture-1 }) &&
                k.ArrivalUs>click && S.ConfirmFresh(shown,k),"manual confirmation");
        }
        public void Dispose()=>S.Dispose();
    }

    private static void Paired()
    {
        using var before=new Rig(legacy:true);
        using var after=new Rig();
        int prompts=0;
        var interruptions=new[]{ (Loss.Crop,1),(Loss.NoFace,4),(Loss.SourceGap,6),(Loss.Crop,12) };
        foreach(var (cause,length) in interruptions)
        {
            foreach(var r in new[]{before,after})
            {
                r.Walk("NNLLLNN");
                r.Gap(cause,length);
                r.Walk("NNNN");
            }
            Assert(before.V.Confirmation!=null && before.V.Target==0,"reproduce old interruption");
            prompts++;
            before.Manual();
            Assert(after.V.Target==1 && !after.V.Any && !after.V.NeedConfirmation,"automatic re-entry");
        }
        var t=after.Info;
        Assert(t.Episodes==4 && t.Failures==23 && t.Automatic==4 && t.Requests==0 &&
            before.S.Summary().Lost==23 && after.S.Summary()==before.S.Summary() &&
            after.S.Summary() is {Complete:true,L.Taps:4},"incident grouping and same actions");
        Console.WriteLine($"PASS matched stream: {t.Failures} failed frames, {t.Episodes} interruptions, prompts {prompts} -> {t.Requests}, {t.Automatic} auto");
    }

    private static void Release()
    {
        foreach(var mode in new[]{Hold,Tap,Toggle})
        foreach(var failure in new[]{Loss.Crop,Loss.NoFace,Loss.SourceGap})
        {
            using var r=new Rig(Pair(mode));
            r.Walk("LLL");
            Assert(r.V.Any,"precondition");
            var old=r.V.Version;
            r.Gap(failure);
            Assert(!r.V.Any && r.V.Light==None && r.V.Target==0 &&
                r.V.Last is { Down:false } up && up.At==r.Now && r.V.Version!=old,"release on first bad frame");
            r.Walk("LLLLLLLLLLLLLLLLLLLLLLLLLLLLLL");
            Assert(r.Info.State==RecoveryState.Relax && r.V.Confirmation==null && !r.V.Any,"no old hold");
            r.Walk("NN?NNXNNmNNaNNbNNRNNN");
            Assert(r.V.Target==0 && r.V.Changes==2,"motion or three short rests");
            r.Feed();
            Assert(r.V.Target==1 && !r.V.Any && !r.V.NeedConfirmation && r.Info.Automatic==1,"fresh rests");
            r.S.Present(Examples.Generate(old,new(1,900,r.Now,900,1),Step.Left),Center,Loss.None);
            r.Walk("LLL");
            Assert(!r.V.Any && r.V.Changes==2,"cannot borrow prior arming");
            r.Walk("NNRR");
            Assert(!r.V.Any,"no shorter trigger");
            r.Walk("R");
            Assert(r.V.RightOwner!=null && r.V.Changes==3,"new gesture only");
            r.S.Dispose();
            Assert(r.S.Summary().Complete && !r.V.Any,"balanced release");
        }
        using(var r=new Rig(Plan.DefaultTaps.Set(Left,Plan.DefaultTaps.LeftEye with {DelayMs=150})))
        {
            r.Walk("LLLL"); r.Gap(); r.Walk("NNNNLLLLLLLLLLLL");
            Assert(r.V.Changes==0,"delayed press cancelled");
        }
        using(var r=new Rig(Pair(Toggle)))
        {
            r.Walk("LLLNNRRR");
            Assert(r.V.LeftOwner!=null && r.V.RightOwner!=null,"dual ownership");
            r.Gap(); r.Walk("NNNNNN");
            Assert(r.V.Changes==4 && !r.V.Any,"two holders never restored");
        }
        Console.WriteLine("PASS immediate hold, toggle, tap and delay cancellation, no replay, unchanged neutral, veto and new-onset requirements");
    }

    private static void Limits()
    {
        using(var r=new Rig(Pair(Hold)))
        {
            r.Walk("LLL");
            r.Pass(99_999);
            Assert(r.V.Any,"99.999ms");
            r.Pass(1);
            Assert(!r.V.Any && r.V.Reason==Cause.Expired && r.Info.Episodes==1,"100ms");
            r.Walk("NNNN");
            Assert(r.Info.Automatic==1 && r.Info.ByEpisode[(int)Loss.Expired]==1 &&
                r.Info.LastIntervalUs==120_000 && r.Info.LastAgeUs==0,"timeout handoff");
        }
        foreach(int edge in new[]{499999,500000,500001})
        {
            using var r=new Rig();
            r.Gap();
            // Complete the third stable position exactly at edge. At most
            // 100 ms may pass between admitted frames, even while waiting.
            for(int i=0;i<20;i++) r.Gap();
            r.Feed(dt:edge-460_000);
            r.Walk("NNN");
            if(edge<500_000) Assert(r.Info.Automatic==1 && r.V.Confirmation==null,"below limit");
            else Assert(r.V.Confirmation!=null && r.Info.ManualCauses[(int)Recheck.Timeout]==1 && r.Info.Automatic==0,"manual at limit");
        }
        using(var r=new Rig())
        {
            for(int i=0;i<10;i++) {r.Gap();r.Walk("NN");}
            r.Walk("NNNN");
            Assert(r.Info.Manual==1 && r.Info.Automatic==0 && r.V.Confirmation!=null,"no rolling renewal");
        }
        using(var r=new Rig())
        {
            r.Gap(); r.Walk("NNN"); r.Gap(); r.Walk("NNN");
            Assert(r.V.Target==0,"reset neutral age on dropout");
            r.Feed(dt:19_999);
            Assert(r.V.Target==0,"59.999ms");
            r.Feed(dt:1);
            Assert(r.Info.Automatic==1 && r.Info.Episodes==1,"60ms");
        }
        using(var r=new Rig())
        {
            r.Gap(); r.Feed(spot:Shift(24)); r.Feed(spot:Shift(48)); r.Feed(spot:Shift(72));
            r.Walk("NNNNN");
            Assert(r.Info.ManualCauses[(int)Recheck.Continuity]==1 && r.V.Confirmation!=null,"no gradual drift during gap");
        }
        using(var r=new Rig())
        {
            r.Gap();
            r.Feed(spot:new(new(800,500),new(1050,500)));
            r.Walk("NNNN");
            Assert(r.V.Confirmation!=null && r.Info.Automatic==0,"scale discontinuity");
        }
        Console.WriteLine("PASS 100ms expiry, 500ms fixed recovery boundary, interrupted neutral, drift, scale, no rolling renewal");
    }

    private static void Unsafe()
    {
        foreach(var cause in new[]{Loss.Ambiguous,Loss.Invalid,Loss.Jump,Loss.Changed})
        {
            using var r=new Rig(Pair(Hold));
            r.Walk("LLL");
            r.Gap(cause); r.Gap(); r.Walk("NNNNLLL");
            Assert(!r.V.Any && r.Info.Automatic==0 && r.Info.Manual==1 && r.V.Confirmation!=null,"sticky manual "+cause);
            var stale=r.V.Confirmation!.Value;
            r.Gap(); r.Walk("NNN");
            Assert(r.V.Confirmation!=stale && !r.S.Confirm(stale),"stale request");
            r.Manual();
            Assert(r.Info.Confirmed==1 && !r.V.Any,"fresh confirmation");
            r.Walk("NNRRR");
            Assert(r.V.RightOwner!=null,"restart after manual");
        }
        using(var r=new Rig(ready:false))
        {
            r.Gap(Loss.Ambiguous); r.Walk("NNNNN");
            Assert(r.V.Confirmation!=null && r.V.Target==0,"ambiguous startup");
        }
        using(var r=new Rig())
        {
            r.Gap();
            for(int i=0;i<5;i++) r.Feed(id:2);
            Assert(r.V.Confirmation!=null && r.Info.Automatic==0,"different tracked id");
        }
        using(var r=new Rig())
        {
            r.Gap(); r.Walk("NN");
            r.S.Interrupt(Cause.Paused);
            r.Walk("NNNNNN");
            Assert(r.V.Phase==Phase.Paused && !r.V.Any && r.Info.Automatic==0,"pause wins");
            Assert(r.S.Resume(r.V.Version),"resume");
            r.Walk("NNNNNN");
            Assert(r.V.Confirmation!=null && r.Info.Automatic==0,"intentional pause remains manual");
            r.Manual();
            r.Gap(); r.S.Apply(r.V.Version,Pair(Hold)); r.Walk("NNNNNN");
            Assert(r.V.Confirmation!=null,"rebind remains manual");
        }
        using(var r=new Rig())
        {
            r.Gap(); r.S.Interrupt(Cause.ReleasedAll); r.Walk("NNNN");
            Assert(r.V.Confirmation!=null,"explicit release cancels automatic restart");
        }
        using(var r=new Rig())
        {
            r.Gap(); r.Pass(Session.Heartbeat);
            Assert(r.V.Phase==Phase.Faulted && r.V.Reason==Cause.Heartbeat,"UI timeout");
        }
        using(var r=new Rig())
        {
            r.Gap();
            for(int i=0;i<25;i++) {r.Now+=100000;r.S.Pulse(r.V.Version);}
            Assert(r.V.Phase==Phase.Faulted && r.V.Reason==Cause.NoProgress,"source timeout");
        }
        using(var r=new Rig())
        {
            r.Gap(); r.S.Interrupt(Cause.Device); r.Walk("NNNNNN");
            Assert(r.V.Phase==Phase.Faulted && r.V.Reason==Cause.Device && !r.V.Any,"device fault");
        }
        Console.WriteLine("PASS manual on ambiguity, changed target, bad order, pause, rebind, explicit release, stale requests, heartbeat and device failures");
    }

    private static void Stream()
    {
        using var r=new Rig(Pair(Hold));
        var pixels=new float[EyeCrop.Pair];
        for(int i=0;i<pixels.Length;i++) pixels[i]=i%2;
        int history=0;
        Step next=Step.Rest;
        Step Predict(ReadOnlySpan<float> image,long at) {history++;return next;}
        using var track=new Tracking(r.S,Predict,()=>history=0,()=>r.Now);
        Ticket Frame(Loss issue=Loss.None,int skip=0)
        {
            r.Now+=20_000;
            r.S.Pulse(r.V.Version);
            var w=track.Begin();
            var k=new Ticket(1,++r.N,r.Now,r.N,0);
            r.Now+=skip;
            track.End(w,k,Center,issue,pixels);
            return k;
        }
        Frame(); next=Step.Left; Frame(); Frame(); Frame();
        Assert(r.V.Any && history>0,"direct source");
        Frame(skip:80_000);
        Assert(!r.V.Any && history==0 && r.Info.LastIntervalUs==20000 && r.Info.LastAgeUs==80000 &&
            r.Info.MaxHandoffUs==100000,"frame age alone is insufficient");
        next=Step.Rest;
        Frame(); Frame(); Frame(); Frame();
        Assert(r.Info.Automatic==1 && history==0,"clean restart");
        var slow=track.Begin();
        var late=new Ticket(1,++r.N,r.Now+10000,r.N,0);
        r.Pass(100_000);
        track.End(slow,late,Center,Loss.Ambiguous,pixels);
        Frame(); Frame(); Frame();
        Assert(r.V.Confirmation!=null,"ambiguity despite timer race");
        var request=r.V.Confirmation!.Value;
        long click=r.Now;
        var key=Frame();
        Assert(!track.Confirm(request,key.ArrivalUs,key) && !track.Confirm(request,click-100_000,key) &&
            track.Confirm(request,click,key) && !track.Confirm(request,click,key),"same candidate fresh confirmation only");
        Frame(); Frame(); Frame(); next=Step.Right; Frame(); Frame(); Frame();
        Assert(r.V.RightOwner!=null,"right hold");
        Array.Clear(pixels);
        Frame();
        Assert(!r.V.Any && history==0 && r.Info.ByEpisode[(int)Loss.Crop]==1,"invalid crop fails closed");
        track.Dispose();
        Assert(r.V.Phase==Phase.Closed && !r.V.Any && r.S.Summary().Complete,"clean shutdown");
        Console.WriteLine("PASS input adapter, fresh confirmation, 20ms interval + 80ms frame age, timer race, clean history");
    }

    private static void RepeatedSources()
    {
        // New delivery with a repeated exposure (or a break observed by
        // FrameBridge) differs from a repeated delivery or a clock rollback.
        foreach(int delta in new[]{-1,0,1})
        {
            using var r=new Rig(Pair(Hold));
            r.Walk("LLL");
            int before=r.S.Summary().Frames;
            long delivery=r.N,source=r.N;
            for(int i=0;i<2;i++)
            {
                r.Now+=16_666;
                var k=new Ticket(1,++r.N,r.Now,source+delta,1);
                r.S.Present(Examples.Generate(r.V.Version,k,Step.Rest),Center,Loss.SourceGap);
                Assert(!r.V.Any && r.V.Target==0 && r.S.Summary().Frames==before,"reject invalid source");
            }
            r.Walk("NNN");
            Assert(r.V.Target==0 && r.N>delivery,"no credit for a rejected exposure");
            r.Feed();
            if(delta<0)
                Assert(r.V.Confirmation!=null && r.Info.ManualCauses[(int)Recheck.Invalid]==1,"clock rollback");
            else
                Assert(r.V.Target==1 && r.Info.ByEpisode[(int)Loss.SourceGap]==1 &&
                    r.Info.Requests==0 && r.Info.Automatic==1,"repeated source and skipped break");
        }
        Console.WriteLine("PASS fresh delivery with repeated exposure, skipped break, rollback and no invalid votes");
    }

    private static void Handoffs()
    {
        // Existing r52 generated trace, not a personal run. Compare the two
        // adjacent deadlines using the same source interval and fresh frame.
        const long gap=49_923,wait=4_487,processing=46_879;
        foreach(bool timer in new[]{false,true})
        foreach(long span in new[]{99_999L,100_000L,gap+wait+processing})
        {
            using var r=new Rig(Pair(Hold));
            r.Walk("LLL");
            long start=r.Now;
            var k=new Ticket(1,++r.N,start+gap,r.N,0);
            var f=Examples.Generate(r.V.Version,k,Step.Left);
            if(timer && span>=Ticket.Deadline) r.Pass(Ticket.Deadline);
            r.Now=start+span;
            Assert(k.Current(r.Now),"second frame still fresh");
            r.S.Present(f,Center,Loss.None);
            var t=r.Info;
            if(span<Ticket.Deadline)
            {
                Assert(r.V.Any && t.Episodes==0,"below original deadline");
                continue;
            }
            Assert(!r.V.Any && t.Episodes==1 && t.ByEpisode[(int)Loss.Expired]==1 &&
                t.LastIntervalUs==gap && t.LastAgeUs==span-gap && t.MaxHandoffUs==span,"deadline attribution");
            r.Walk("LLLLNNNN");
            Assert(!r.V.Any && r.V.Changes==2 && r.Info.Automatic==1 && r.Info.Requests==0,"r52 release then neutral");
        }
        Console.WriteLine("PASS r52 reproduction, 49923 + 4487 + 46879 = 101289us, submission and timer, both sides of 100ms");
    }

    private static void LiveClock()
    {
        using var s=new Session();
        s.EnableContinuity();
        Assert(s.Apply(s.Read().Version,Pair(Hold)) && s.Resume(s.Read().Version),"real clock");
        long n=0;
        void Emit(Step step,int delay=6)
        {
            var version=s.Read().Version;
            s.Pulse(version);
            Thread.Sleep(delay);
            var key=new Ticket(1,++n,Session.Micros(),n,0);
            s.Present(Examples.Generate(version,key,step),Center,Loss.None);
        }
        for(int i=0;i<5;i++) Emit(Step.Rest);
        for(int i=0;i<3;i++) Emit(Step.Left);
        var pressed=s.History(1)??throw new Exception("no real clock hold");
        // Stop only the producer. No artificial tick, UI call or prediction
        // should be required to withdraw a held action.
        while(s.History(2)==null && Session.Micros()<pressed.At+250_000) Thread.Sleep(3);
        var released=s.History(2)??throw new Exception("no independent release");
        Assert(!released.Down && released.Cause==Cause.Expired && released.Holder==pressed.Holder &&
            !s.Read().Any && s.ContinuityReport().Episodes==1,"real timer fence");
        for(int i=0;i<3;i++) Emit(Step.Left);
        for(int i=0;i<8;i++) Emit(Step.Rest,18);
        Assert(s.ContinuityReport() is {Automatic:1,Requests:0} && s.Read() is {Any:false,Target:1,Changes:2},
            "timed neutral");
        for(int i=0;i<3;i++) Emit(Step.Right);
        Assert(s.Read().RightOwner!=null,"real restart");
        s.Dispose();
        Assert(s.Summary().Complete,"real shutdown");
        Console.WriteLine($"PASS independent wake, release after {released.At-pressed.At}us from press, neutral only, new right hold");
    }

    private static void Races()
    {
        for(int i=0;i<96;i++)
        {
            using var r=new Rig(Pair(Hold));
            r.Walk("LLL"); r.Gap(); r.Walk("NNN");
            r.Now+=20_000;
            var f=Examples.Generate(r.V.Version,new(1,++r.N,r.Now,r.N,0),Step.Rest);
            var cause=i%3==0?Cause.Paused:i%3==1?Cause.Device:Cause.Closed;
            Parallel.Invoke(()=>r.S.Present(f,Center,Loss.None),
                ()=>{if(cause==Cause.Closed) r.S.Dispose();else r.S.Interrupt(cause);});
            Assert(r.V.Phase==(cause==Cause.Paused?Phase.Paused:cause==Cause.Closed?Phase.Closed:Phase.Faulted) &&
                r.V.Target==0 && !r.V.Any && r.V.Changes==2,"stop wins race");
            r.S.Present(f,Center,Loss.None);
            Assert(!r.V.Any && r.V.Changes==2,"no resurrection after race");
        }
        using(var r=new Rig())
        {
            r.Gap();
            r.Walk("NN");
            r.Now+=20_000;
            var f=Examples.Generate(r.V.Version,new(1,r.N,r.Now,r.N,0),Step.Rest);
            r.S.Present(f,Center,Loss.None);
            r.Walk("NNNNN");
            Assert(r.Info.ManualCauses[(int)Recheck.Invalid]==1 && r.V.Confirmation!=null,"duplicate capture");
        }
        Console.WriteLine("PASS 96 pause, device or close races against automatic re-entry, duplicate capture");
    }

    private static void LongRun()
    {
        using var r=new Rig(Pair(Hold));
        var origin=r.Now;
        for(int i=0;i<1800;i++)
        {
            var pose=(i%2==0?'L':'R');
            for(int n=0;n<50;n++)
            {
                char signal=n is >=4 and <16 ? pose : 'N';
                var loss=n>=9 && n<10+i%6 ? (Loss)(1+i%3) : Loss.None;
                r.Feed(signal,loss);
                Assert(r.V.Confirmation==null && r.V.Phase==Phase.Running,"unexpected prompt");
                if(n==9) Assert(!r.V.Any,"long release");
            }
        }
        var total=r.S.Summary();
        var info=r.Info;
        Assert(r.Now-origin==1_800_000_000 && total is {Complete:true,L.Holds:900,R.Holds:900} &&
            info is {Episodes:1800,Failures:6300,Automatic:1800,Manual:0,Requests:0} &&
            info.ByEpisode[(int)Loss.Crop]==600 && info.ByEpisode[(int)Loss.SourceGap]==600,"virtual duration counts");
        Console.WriteLine($"PASS virtual 30min / 90000 frames / {info.Failures} failed frames / {info.Episodes} episodes / {info.Automatic} auto / {info.Requests} prompts / 1800 releases");
    }

    internal static void Verify()
    {
        Paired();
        Release();
        Limits();
        Unsafe();
        Stream();
        RepeatedSources();
        Handoffs();
        LiveClock();
        Races();
        LongRun();
    }
}
