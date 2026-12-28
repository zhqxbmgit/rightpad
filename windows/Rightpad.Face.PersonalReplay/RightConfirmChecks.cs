using Side=Rightpad.Face.EyeStudy.Side;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

internal static class RightConfirmChecks
{
    private const int Onset=3500;
    private static long At(int relative)=>T(5000+Onset+relative);
    private readonly record struct Eye(double Joint,double Center,double Flank);
    private static Eye Narrow(double d)=>new(d,3*d,3*d);
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("P3r right "+reason);
    }

    private static EyeCurves Block(Func<int,(Eye L,Eye R)> movement,int step=25,int stop=550,
        bool mirror=false,bool alternate=false,string cut="")
    {
        var frames=new List<TrialFrame>();
        static EyeData Main(Eye x)=>Fixtures.Eye(15+18*x.Joint,21-3*x.Joint,mask:0);
        static Supplement Gaps(Eye x)=>new(null,100,10-x.Flank,12-x.Center,9-x.Flank);
        for(int ms=step-Onset;ms<=stop;ms+=step)
        {
            var (l,r)=ms is >=0 and <300?movement(ms):(default(Eye),default(Eye));
            if(mirror) (l,r)=(r,l);
            if(cut=="gap" && ms is 75 or 100) continue;
            var left=Main(l);
            var extra=Gaps(l);
            if(ms==75 && cut=="geometry") extra=extra with {B=null};
            if(ms==75 && cut=="band") left=left with {BandPct=null};
            long t=At(ms);
            var prior=frames.LastOrDefault()?.Frame;
            long measured=Math.Max(t+T(9),prior?.Received??0);
            long age=ms==75 && cut=="late"?T(100):T(20);
            long seq=frames.Count+1+(cut=="seq" && ms>=75?1:0);
            var f=new Sample(seq,t,measured,Math.Max(measured,t+age),left,Main(r));
            Samples.ValidateFrame(f,prior);
            frames.Add(new(f,extra,Gaps(r),BreakReason.None));
        }
        var window=new Pair(At(alternate?125:-250),At(650),alternate?Side.Left:Side.None,
            PairState.Missing,0,null,null);
        return new EyeCurves(alternate?3:0,window,frames.ToArray(),Replay.Run(frames.Select(f=>f.Frame)),
            alternate?Review.Followed:Review.Uncertain,T(5000));
    }

    internal static void Run()
    {
        static (Eye,Eye) Steady(int ms)=>(Narrow(1.25),Narrow(2));
        var baseline=Block(Steady);
        var values=RightConfirm.Extract(baseline);
        int Slot(int ms)=>Array.FindIndex(baseline.Ticks,t=>t.At==At(ms));
        Need(values.Length==baseline.Ticks.Length && values[Slot(-425)]==null &&
            values[Slot(-400)]==0 && values[Slot(0)]==-2.25 && values[Slot(100)]==-2.25 &&
            values[Slot(300)]==0,"opening, steady following and recovery");
        Need(values.Select(x=>-x).SequenceEqual(RightConfirm.Extract(Block(Steady,mirror:true))),
            "sign reversal");
        Need(values.SequenceEqual(RightConfirm.Extract(Block(Steady,alternate:true))),"no cue or answer");
        foreach(int stop in new[]{-125,0,50,100,250})
        {
            var prefix=RightConfirm.Extract(Block(Steady,stop:stop));
            Need(prefix.SequenceEqual(values.Take(prefix.Length)),"prefix invariance");
        }
        foreach(int step in new[]{16,25,33,50})
        {
            var b=Block(Steady,step);
            var old=CandidateScan.Run(b)[Candidate.Aperture].Reports.Single();
            var next=RightConfirm.Extract(b);
            Need(old.Side==Side.Right && next[old.Index]==CandidateScan.Aperture(b,old.Index),
                "no extra delay on a steady lead");
        }

        // A 30% fall leaves the companion above the P3q 65% return line.
        // An eye opening first must not create a lead on the other side.
        var opening=Block(ms=>(Narrow(ms<100?2:1.4),Narrow(2)));
        Need(CandidateScan.Run(opening)[Candidate.Aperture].Reports is [{Side:Side.Right}] &&
            RightConfirm.Extract(opening).Skip(Slot(0)).All(x=>x==0),"asymmetric reopening");

        // Isolate each protection at the exact capture on which the old
        // 90 ms hold first qualifies. The companion continues to catch up.
        static double Pursuit(int ms)=>ms<100?1:ms<125?1.5:2;
        var geometry=Block(ms=>(Narrow(Pursuit(ms)) with {Joint=1},Narrow(2)));
        var joint=Block(ms=>(Narrow(1) with {Joint=Pursuit(ms)},Narrow(2)));
        foreach(var b in new[]{geometry,joint})
        {
            var old=CandidateScan.Run(b)[Candidate.Aperture].Reports.Single();
            var now=RightConfirm.Extract(b);
            Need(old.Side==Side.Right && old.Index==Slot(100) && now.Skip(old.Index).All(x=>x==0),
                "measured catch-up blocks early evidence and persistent bias");
        }
        var parallel=Block(_=>(Narrow(1) with {Joint=2},Narrow(2)));
        Need(RightConfirm.Extract(parallel)[Slot(100)]==-3,"stable simultaneous squint");
        var renewed=Block(ms=>(Narrow(1) with {Joint=Pursuit(ms)},Narrow(ms<200?2:2.5)));
        var fresh=RightConfirm.Extract(renewed);
        Need(fresh[Slot(175)]==0 && fresh[Slot(200)]<=-1,"fresh joint lead after catch-up");
        var stopped=Block(ms=>(Narrow(ms<100?1:1.5),Narrow(2)));
        var paused=RightConfirm.Extract(stopped);
        Need(paused[Slot(100)]==0 && paused[Slot(125)]==-1.5,"steady companion can support again");
        var disagree=Block(_=>(new Eye(1.25,4,7),Narrow(2)));
        Need(RightConfirm.Extract(disagree)[Slot(100)]==0,"center versus flank disagreement");
        foreach(var cut in new[]{"geometry","band","gap","seq","late"})
        {
            var b=Block(Steady,cut:cut);
            var broken=RightConfirm.Extract(b);
            int end=Array.FindIndex(b.Ticks,t=>t.At==At(400));
            Need(broken[Slot(75)..end].All(x=>x==null) && broken[end]==0,"fresh rest after "+cut);
        }

        // A future, abrupt bilateral catch-up has no observable precursor.
        // The earlier right support remains, even on this negative example.
        var late=RightConfirm.Extract(Block(ms=>ms<150?Steady(ms):(Narrow(2),Narrow(2))));
        Need(late.Take(Slot(150)).SequenceEqual(values.Take(Slot(150))) &&
            late[Slot(125)]<=-1 && late[Slot(150)]==0,"identical prefix cannot predict later closure");
        Console.WriteLine("PASS P3r right: aperture, following, catch-up, reopening, interruptions, unresolved prefix");
    }
}
