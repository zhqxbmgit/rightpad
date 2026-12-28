using System.Diagnostics;
using System.Globalization;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Only short summaries remain after each capture. Blink establishes the
// event boundaries independently of the new squint and distance signals.
internal sealed class JointStudy(bool compareMethods=false,bool historicalFixture=false)
{
    private readonly Aperture.Preparation prep=new();
    internal int PreparationCount => prep.Count;
    private DirectionStudy? study;
    private EarlyStudy? early;
    private ReferenceRecovery? recovery;
    internal BlinkReference? Blink { get; private set; }
    internal bool ReferenceReady=>Blink?.Ready ?? (recovery?.Ready==true);
    internal int Added(int band)=>recovery!.Added(band);
    private readonly Dictionary<string,Block> blocks=new();
    private Block? current;
    private bool preparing;
    private static string N(double v)=>double.IsFinite(v) ? v.ToString("F1",CultureInfo.InvariantCulture) : "?";

    internal void Phase(int step,string? name)
    {
        current?.End(false);
        current=null;
        preparing=step==0;
        if(step==1)
        {
            study=new(prep);
            if(compareMethods)
            {
                early=new(study);
                recovery=new(study,early);
                if(!historicalFixture) Blink=new(prep);
            }
        }
        if(step==2)
        {
            study!.Freeze();
            early?.Freeze();
            recovery?.Finish(Blink!=null);
            if(Blink!=null)
            {
                // Never add the historical counters to the new reference or
                // fall back to them if the score-led calibration was rejected.
                Blink.Freeze();
                study=Blink.Geometry;
                early=Blink.Early;
            }
            if(compareMethods && !ReferenceReady) return;
        }
        if(preparing || name!=null)
        {
            current=new Block(study,step==1,early,step==1 ? recovery : null,Blink);
            blocks.Add(name ?? "rest",current);
        }
    }

    internal void Break(double ms,string reason)=>current?.Reject((long)Math.Round(ms),reason);
    internal bool FullRest(JointReading j)=>study!.Read(new(0,j.Left,j.Right),false).Relaxed;
    internal void PrimeRest()=>current!.PrimeRest();
    internal ParallelStudy? Comparison(string key)=>blocks[key].Comparison;
    internal void Add(double ms,Reading r,JointReading j)
    {
        if(preparing) prep.Add(j.Left,j.Right);
        current?.Observe(new((long)Math.Round(ms),j.Left,j.Right),r,j);
    }
    internal void Report()
    {
        current?.End(false);
        Blink?.Report();
        Console.WriteLine($"JOINT prep={prep.Count} cycles={study?.Cycles(0)},{study?.Cycles(1)} minimum=3 order=LR offlineRulesOnly=true");
        if(early!=null)
            Console.WriteLine($"PARALLEL referenceOriginal={study!.Cycles(0)},{study.Cycles(1)} referenceEarly={early.Support(0)},{early.Support(1)} observationOnly=true");
        foreach(var (key,block) in blocks) block.Report(key);
    }

    private sealed class Sites
    {
        private readonly int[] negative=new int[3], over=new int[3], absent=new int[3];
        private int axis,conflict,noReference;
        public void Record(Quality q,Status status)
        {
            if(!q.Axis) { axis++; return; }
            for(int i=0;i<3;i++)
            {
                if((q.Negative & (1<<i))!=0) negative[i]++;
                if((q.Over & (1<<i))!=0) over[i]++;
                if((q.Missing & (1<<i))!=0) absent[i]++;
            }
            if(status==Status.Disagreement) conflict++;
            if(status==Status.NoReference) noReference++;
        }
        public void Report(string eye)=>Console.WriteLine($"SITES {eye} axisInvalid={axis} negative={string.Join(',',negative)} over={string.Join(',',over)} absent={string.Join(',',absent)} conflict={conflict} noRef={noReference}");
    }

    private readonly record struct Snapshot(long At,double L,double R,double S,double T,double A,double B)
    {
        public bool Squint=>S>=0 && T>=0;
        public bool Geometry=>double.IsFinite(A) && double.IsFinite(B);
        public override string ToString()=>
            $"{At} blink={N(L)},{N(R)} squint={N(S<0 ? double.NaN : S)},{N(T<0 ? double.NaN : T)} closure={N(A)},{N(B)}";
    }

    // Use blink alone to mark a fall, so loss of a gap or squint score
    // cannot move that boundary. Only matched samples enter the means.
    private sealed class Stage
    {
        internal int Frames,Matched,MissingGap,MissingSquint;
        internal double Blink,Squint,Closure;
        public void Add(Snapshot s)
        {
            Frames++;
            if(!s.Geometry) MissingGap++;
            if(!s.Squint) MissingSquint++;
            if(!s.Squint || !s.Geometry) return;
            Matched++;
            Blink+=s.L-s.R;
            Squint+=s.S-s.T;
            Closure+=s.A-s.B;
        }
        public void Report(string name)
        {
            string means=Matched==0 ? "?" : $"{N(Blink/Matched)},{N(Squint/Matched)},{N(Closure/Matched)}";
            Console.WriteLine($"  {name} joint={Matched}/{Frames} missingGap={MissingGap} missingSquint={MissingSquint} meanDiffBlinkSquintClosure={means}");
        }
    }

    private sealed class Pulse(Snapshot first)
    {
        internal readonly Stage Closing=new(),Recovering=new();
        private double peak;
        private bool falling;
        public readonly Snapshot Start=first;
        public Snapshot Blink=first;
        public Snapshot? Squint,Geometry;
        public bool Complete;
        public long Last;
        public int Count,Joint,Partial,Interrupted;
        public void Add(Snapshot s,bool partial)
        {
            Last=s.At;
            Count++;
            double current=Math.Max(s.L,s.R);
            peak=Math.Max(peak,current);
            if(peak-current>5) falling=true;
            (falling ? Recovering : Closing).Add(s);
            if(s.L+s.R>Blink.L+Blink.R) Blink=s;
            if(s.Squint && (Squint is not Snapshot x || s.S+s.T>x.S+x.T)) Squint=s;
            if(s.Geometry && (Geometry is not Snapshot y || s.A+s.B>y.A+y.B)) Geometry=s;
            if(s.Squint && s.Geometry) Joint++;
            if(partial) Partial++;
            if(!s.Geometry) Interrupted++;
        }
        public void Report()
        {
            Console.WriteLine($"JOINT_PULSE startMs={Start.At} spanMs={Last-Start.At} completeBlink={Complete} n={Count} joint={Joint} partial={Partial} invalidGap={Interrupted}");
            Console.WriteLine($"  atBlinkMs={Blink}");
            if(Squint is {} s) Console.WriteLine($"  atSquintMs={s}");
            if(Geometry is {} g) Console.WriteLine($"  atClosureMs={g}");
            Closing.Report("riseOrHold");
            Recovering.Report("fall");
        }
    }

    private sealed class Block(DirectionStudy? study,bool learning,EarlyStudy? early,ReferenceRecovery? recovery,BlinkReference? blink)
    {
        private readonly DirectionStudy.Trial? trial=learning ? null : study?.Start(Method.Personal);
        internal readonly ParallelStudy? Comparison=learning || early==null ? null : new(early,blink?.Geometry);
        private readonly Sites left=new(),right=new();
        private readonly Histogram squintL=new(),squintR=new();
        internal readonly List<(Side Side,Snapshot At)> Votes=[];
        internal readonly List<Pulse> Pulses=[];
        private int overflow,candidates,missingL,missingR,all,fullRaw,fullAccepted;
        internal int Count,Rejected,Partial;
        private long previous=-1;
        private bool armed;
        private Pulse? active;

        internal void PrimeRest()
        {
            trial!.PrimeRest();
            Comparison!.PrimeRest();
        }

        private Observation Measure(Signals signals,string? rejected=null)
        {
            if(study==null) return default;
            var f=signals.Frame;
            if(learning)
            {
                study.Learn(f);
                early?.Learn(signals);
                var pair=study.Read(f,true);
                recovery?.Observe(signals,pair);
                blink?.Observe(signals,pair,rejected);
                return new(pair,default,Side.None);
            }
            var original=trial!.Step(f);
            Comparison?.Record(signals,original,trial.Reason,rejected);
            return original;
        }
        internal void Reject(long ms,string reason)
        {
            Rejected++;
            End(false);
            previous=-1;
            Measure(new(new(ms,default,default),-1,-1,-1,-1),reason);
        }
        internal void End(bool complete)
        {
            if(active!=null)
            {
                active.Complete=complete;
                if(Pulses.Count<64) Pulses.Add(active);
                else overflow++;
            }
            active=null;
            armed=complete;
        }

        internal void Observe(Frame f,Reading r,JointReading j)
        {
            if(previous>=0 && f.Ms-previous>100) End(false);
            previous=f.Ms;
            Count++;
            var obs=Measure(new(f,r.Values[0],r.Values[1],j.SquintL,j.SquintR));
            var pair=obs.Pair;
            var a=f.Left.Inspect();
            var b=f.Right.Inspect();
            left.Record(a,pair.L.Status);
            right.Record(b,pair.R.Status);
            if(a.Mask==7 && b.Mask==7) fullRaw++;
            bool partial=pair.Valid && (a.Mask!=7 || b.Mask!=7);
            if(partial) Partial++;
            else if(pair.Valid) fullAccepted++;
            if(j.SquintL<0) missingL++;
            if(j.SquintR<0) missingR++;
            if(j.HasSquint)
            {
                squintL.Add(j.SquintL);
                squintR.Add(j.SquintR);
                if(pair.Valid) all++;
            }
            var s=new Snapshot(f.Ms,r.Values[0],r.Values[1],j.SquintL,j.SquintR,
                pair.L.Valid ? pair.L.Closure : double.NaN,pair.R.Valid ? pair.R.Closure : double.NaN);
            if(obs.Candidate!=Side.None)
            {
                candidates++;
                if(Votes.Count<64) Votes.Add((obs.Candidate,s));
            }
            double peak=Math.Max(s.L,s.R);
            if(active==null)
            {
                if(peak<30) armed=true;
                if(!armed || peak<35) return;
                active=new(s);
                armed=false;
            }
            active.Add(s,partial);
            if(peak<30) End(true);
        }

        public void Report(string key)
        {
            Comparison?.Report(key);
            Console.WriteLine($"JOINT_BLOCK {key} n={Count} rejected={Rejected} missingSquintLR={missingL},{missingR} raw3={fullRaw} accepted3={fullAccepted} accepted2={Partial} allChannels={all} candidates={candidates} pulses={Pulses.Count} overflow={overflow}");
            left.Report("L"); right.Report("R");
            squintL.Report("squintL"); squintR.Report("squintR");
            foreach(var pulse in Pulses) pulse.Report();
            foreach(var (side,at) in Votes)
                Console.WriteLine($"SHADOW geometry={side} atMs={at} squintDiff={(at.Squint ? N(at.S-at.T) : "?")}");
        }
    }

    internal static void Test()
    {
        static void Check(bool pass,string why)
        {
            if(!pass) throw new InvalidDataException("joint study "+why);
        }
        static long Time(int ms)=>Stopwatch.Frequency*ms/1000;
        var guide=new EyeStudy(true,true);
        var joint=guide.Joint!;
        Check(guide.Cues.Sum(c=>c.Seconds)==50 && guide.Cues.Where(c=>c.Sample!=null)
            .Select(c=>c.Sample).SequenceEqual(["natural","watch","left1","right1","left2","right2"]),"cue order");
        int t=1000;
        void Next(int i)
        {
            if(i>0) t+=guide.Cues[i-1].Seconds*1000;
            guide.Announce(i,Time(t));
        }
        void Feed(int offset,double l=0,double r=0,double sl=0,double sr=0,bool bad=false,int delay=10)
        {
            double x=10*(1-l/100),y=10*(1-r/100);
            var data=new JointReading(sl,sr,new(50,x,bad ? -1 : x,x),new(50,y,y,y));
            var reading=new Reading(Time(t+offset),true,[l,r,0,0,0]);
            var packet=new byte[23*8];
            foreach(int site in new[]{7,8,14,15})
                BitConverter.TryWriteBytes(packet.AsSpan(site*8),site==8 ? (bad ? -1 : x) : site==15 ? y : 50d);
            guide.Record(reading,Time(t+offset+delay),packet,data);
        }
        Next(0);
        for(int i=0;i<50;i++) Feed(200+i*20);
        Next(1);
        for(int i=0;i<4;i++)
        {
            int a=200+i*100;
            Feed(a); Feed(a+20,65,70); Feed(a+40,75,91); Feed(a+60,36,44); Feed(a+80);
        }
        Next(2);
        Feed(-10); Feed(100); Feed(200); Feed(220,88,73,60,32,true);
        Feed(240,91,75,35,28); Feed(260,80,60,-1,31); Feed(280); Feed(300,85,71,delay:101);
        Feed(320,89,55); Feed(340); Feed(360,82,80); Feed(480);
        var watch=joint.blocks["watch"];
        Check(joint.prep.Count==50 && joint.study!.Cycles(0)==4 && joint.study.Cycles(1)==4,"reference");
        Check(watch.Count==9 && watch.Rejected==1 && watch.Partial==1 && watch.Pulses.Count==2,"quality");
        var first=watch.Pulses[0];
        Check(first.Complete && first.Blink.At==240 && first.Blink.S==35 && first.Squint?.At==220 &&
              first.Geometry?.At==240 && first.Joint==3 && !watch.Pulses[1].Complete,"same-frame peaks");
        Check(first.Closing.Matched==2 && first.Closing.Squint==35 && first.Recovering.Frames==2 &&
              first.Recovering.MissingSquint==1 && first.Recovering.Matched==1,"aligned phases");
        Next(3); Feed(220);
        Next(4); Feed(200);
        for(int i=1;i<=8;i++) Feed(200+i*20,91,56,72,41,true);
        Feed(380);
        for(int i=5;i<guide.Cues.Length;i++) Next(i);
        var left=joint.blocks["left1"];
        Check(left.Partial==8 && left.Pulses.Single().Complete && left.Votes.Count==1 &&
              left.Votes[0].Side==Side.Left && left.Votes[0].At.At==300,"shadow");
        Check(joint.study!.Cycles(0)==4 && joint.study.Cycles(1)==4,"frozen");
        Console.WriteLine("FIXTURE synthetic only");
        watch.Report("fixture-watch");
        left.Report("fixture-left");
        Console.WriteLine("END FIXTURE");
        Console.WriteLine("PASS joint guide: rest, natural, independent watch, alternating LRLR, signed gaps, late data, missing squint, paired peaks, frozen shadow");
    }
}
