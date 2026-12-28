using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// Fan out immutable observations synchronously. One capture clock, no worker
// queues. The existing JointStudy trial supplies the original result exactly once.
internal sealed class ParallelStudy(EarlyStudy model,DirectionStudy? geometry=null)
{
    private static readonly string[] Names=["Original","Gap","BlinkGuard","SquintAssist"];
    private readonly EarlyStudy.Trial gap=model.Start(Variant.Gap);
    private readonly EarlyStudy.Trial blink=model.Start(Variant.BlinkGuard);
    private readonly EarlyStudy.Trial squint=model.Start(Variant.SquintAssist);
    private readonly List<Attempt> attempts=[];
    private readonly int[] totals=new int[4];
    private readonly Dictionary<string,int> rejects=new();
    private Attempt? current;
    private long previous=-1;
    private int rows,rest,discarded;
    private bool ready;
    internal bool Primed { get; private set; }
    internal IReadOnlyList<int> Totals=>totals;
    internal RightComparison? Right { get; }=geometry==null ? null : new(geometry,model);

    internal void PrimeRest()
    {
        if(rows!=0) throw new InvalidOperationException("Late preparation");
        gap.PrimeRest();
        blink.PrimeRest();
        squint.PrimeRest();
        Right?.PrimeRest();
        ready=Primed=true;
    }

    private static string Time(long t)=>t<0 ? "?" : t.ToString();

    private sealed class Outcome
    {
        private readonly int[] reasons=new int[Enum.GetValues<Gate>().Length];
        private long run=-1;
        internal long Longest,At=-1;
        internal Side Side;
        internal Gate? Stop;
        private long stoppedAt=-1;
        internal int Count(Gate gate)=>reasons[(int)gate];

        internal void Add(Decision d,long ms)
        {
            if(At>=0)
            {
                if(d.Candidate!=Side.None) throw new InvalidDataException("duplicate candidate");
                return;
            }
            reasons[(int)d.Reason]++;
            if(d.Reason is Gate.Accumulating or Gate.WeakAverage or Gate.Left or Gate.Right)
            {
                if(run<0) run=ms;
                Longest=Math.Max(Longest,ms-run);
            }
            else run=-1;
            if(d.Candidate!=Side.None)
            {
                Side=d.Candidate;
                At=ms;
            }
            else if(Stop==null && d.Reason is Gate.NoRest or Gate.Gap or Gate.Missing or Gate.Conflict
                or Gate.NoBaseline or Gate.InvalidBlink or Gate.BothClosed or Gate.Reopening or Gate.Expired or Gate.Reversal)
            {
                Stop=d.Reason;
                stoppedAt=ms;
            }
        }

        internal void Report(string name,long first60)
        {
            string gates=string.Join(',',Enum.GetValues<Gate>().Where(g=>Count(g)>0).Select(g=>$"{g}:{Count(g)}"));
            long delay=At<0 || first60<0 ? -1 : At-first60;
            Console.WriteLine($"  METHOD {name} vote={Side} atMs={Time(At)} from60Ms={Time(delay)} longestMs={Longest} firstStop={Stop?.ToString() ?? "-"} stopMs={Time(stoppedAt)} gates={gates}");
        }
    }

    // Boundaries depend only on the shared measurements. A dropout stays
    // in the same summary until reliable rest, but breaks all four trials.
    private sealed class Attempt(long start,bool armed)
    {
        internal readonly Outcome[] Methods=[new(),new(),new(),new()];
        internal long First60=-1,RestAt=-1,Last=-1;
        private int n,invalid,partial,absentSquint,thirdNegative,thirdRecovered;
        private long firstLoss=-1,fall=-1;
        internal string Loss { get; private set; }="-";

        internal void Observe(Signals s,Observation original,bool gap,string? rejected)
        {
            var pair=original.Pair;
            Last=s.Frame.Ms;
            n++;
            if(rejected==null && !s.SquintValid) absentSquint++;
            if(!pair.Valid) invalid++;
            if(firstLoss<0 && (!pair.Valid || gap))
            {
                firstLoss=Last;
                Loss=rejected ?? (gap ? "gap" : $"{pair.L.Status}/{pair.R.Status}");
            }
            if(pair.Valid && (pair.L.Status==Status.Partial || pair.R.Status==Status.Partial)) partial++;
            if((pair.R.Quality.Negative & 4)!=0)
            {
                thirdNegative++;
                if(pair.Valid) thirdRecovered++;
            }
            if(pair.Valid && pair.Peak>=60 && First60<0) First60=Last;
            if(original.Phase==Phase.Recovering && fall<0) fall=Last;
        }

        internal void Report(int index)
        {
            Console.WriteLine($"ATTEMPT {index} startMs={start} armed={armed} first60Ms={Time(First60)} firstLossMs={Time(firstLoss)} loss={Loss} fallMs={Time(fall)} lastMs={Last} restMs={Time(RestAt)} n={n} invalid={invalid} partial={partial} squintMissing={absentSquint} thirdRecovered={thirdRecovered}/{thirdNegative}");
            for(int i=0;i<4;i++) Methods[i].Report(Names[i],First60);
        }
    }

    internal void Record(Signals s,Observation original,Gate originalReason,string? rejected)
    {
        long ms=s.Frame.Ms;
        if(ms<=previous) throw new InvalidDataException("parallel order");
        bool interrupted=previous>=0 && ms-previous>50;
        previous=ms;
        rows++;
        if(rejected!=null) rejects[rejected]=rejects.GetValueOrDefault(rejected)+1;
        Span<Decision> d=stackalloc Decision[4];
        d[0]=new(originalReason,original.Candidate);
        d[1]=gap.Step(s);
        d[2]=blink.Step(s);
        d[3]=squint.Step(s);
        Right?.Record(s,original.Pair,d[3],interrupted,rejected);
        bool relaxed=original.Pair.Relaxed;
        for(int i=0;i<4;i++)
        {
            if((d[i].Reason==Gate.Rest)!=relaxed) throw new InvalidDataException("rest disagreement");
            if(d[i].Candidate!=Side.None) totals[i]++;
        }
        if(relaxed)
        {
            if(current!=null) current.RestAt=ms;
            current=null;
            ready=true;
            rest++;
            return;
        }
        if(current==null)
        {
            current=new(ms,ready && !interrupted);
            if(attempts.Count<64) attempts.Add(current);
            else discarded++;
        }
        current.Observe(s,original,interrupted,rejected);
        for(int i=0;i<4;i++) current.Methods[i].Add(d[i],ms);
    }

    internal void Report(string key)
    {
        Right?.Report(key,rows,attempts.Count,discarded);
        Console.WriteLine($"PREPARE {key} priorRest={Primed}");
        if(gap.Counts.Sum()!=rows || blink.Counts.Sum()!=rows || squint.Counts.Sum()!=rows)
            throw new InvalidDataException("parallel sample count");
        Console.WriteLine($"PARALLEL_BLOCK {key} rowsEach={rows} rest={rest} rejectedAgeFaceBlink={rejects.GetValueOrDefault("age")},{rejects.GetValueOrDefault("face")},{rejects.GetValueOrDefault("blink")} attempts={attempts.Count} overflow={discarded} votesOriginalGapBlinkSquint={string.Join(',',totals)}");
        for(int i=0;i<attempts.Count;i++) attempts[i].Report(i+1);
    }

    internal static void Test()
    {
        static void Check(bool ok,string label)
        {
            if(!ok) throw new InvalidDataException("parallel "+label);
        }
        var guide=new EyeStudy(true,true,true,historicalFixture:true);
        var joint=guide.Joint!;
        int t=1000;
        static long T(int ms)=>Stopwatch.Frequency*ms/1000;
        void Next(int i)
        {
            if(i>0) t+=1000*guide.Cues[i-1].Seconds;
            guide.Announce(i,T(t));
        }
        void Feed(int ms,double l=0,double r=0,double b=-12,double q=22,
            bool third=false,bool missing=false,int age=20,bool found=true)
        {
            double x=10*(1-l/100),y=10*(1-r/100);
            var detail=new JointReading(50+q/2,missing ? -1 : 50-q/2,
                new(50,x,x,x),new(50,y,y,third ? -.1 : y));
            var read=new Reading(T(t+ms),found,[48+b/2,48-b/2,0,0,0]);
            byte[] packet=new byte[23*8];
            foreach(int site in new[]{7,8,14,15})
                BitConverter.TryWriteBytes(packet.AsSpan(site*8),site==8 ? x : site==15 ? (third ? -1d : y) : 50d);
            guide.Record(read,T(t+ms+age),packet,detail);
        }
        Next(0);
        for(int i=0;i<50;i++) Feed(200+i*20);
        Next(1);
        for(int i=0;i<5;i++)
        {
            int a=200+120*i;
            Feed(a);
            Feed(a+20,63-i,70,-10-i,18+2*i);
            Feed(a+40,81-2*i,90,-10-i,18+2*i);
            Feed(a+60,35,78);
            Feed(a+80);
        }
        Check(joint.Comparison("rest")==null && joint.Comparison("natural")==null,"learning isolation");
        Next(2);
        Feed(-1); Feed(100); Feed(200);
        for(int i=1;i<=6;i++) Feed(200+20*i,76,90);
        Feed(340);
        for(int i=1;i<=6;i++) Feed(340+20*i,57,91,-6);
        Feed(480);
        var watch=joint.Comparison("watch")!;
        Check(watch.rows==15 && watch.attempts.Count==2 && watch.totals.SequenceEqual([1,1,0,0]),"natural control");
        Next(3); Feed(200,85,86,-5,37);
        Next(4); Feed(200);
        for(int i=1;i<=8;i++) Feed(200+i*20,85,86,-5,37,true);
        Feed(380,45,65); Feed(400);
        var left=joint.Comparison("left1")!;
        var first=left.attempts.Single();
        Check(left.totals.SequenceEqual([0,0,0,1]) && first.First60==220 && first.RestAt==400 &&
              first.Methods[3].At==300 && first.Methods[3].Longest==80 &&
              first.Methods[0].Count(Gate.Natural)==8,"assist only and timing");
        Next(5); Next(6);
        for(int i=1;i<=6;i++) Feed(200+i*20,58,91,-17);
        Feed(340);
        for(int i=1;i<=6;i++) Feed(340+i*20,58,91,-17);
        Feed(480);
        var right=joint.Comparison("right1")!;
        Check(right.totals.All(n=>n==1) && right.attempts[0].Methods.All(m=>m.Stop==Gate.NoRest) &&
              right.attempts[1].Methods.All(m=>m.At==440),"fresh rest and same capture");
        Next(7); Next(8);
        Feed(200); Feed(220,85,86,-5,37); Feed(240,85,86,-5,37,missing:true);
        Feed(260,85,86,-5,37); Feed(280,85,86,-5,37,age:101);
        for(int i=1;i<=6;i++) Feed(280+20*i,85,86,-5,37);
        Feed(420); Feed(440,found:false); Feed(460);
        var lost=joint.Comparison("left2")!;
        Check(lost.totals.All(n=>n==0) && lost.rejects["age"]==1 && lost.rejects["face"]==1 &&
            lost.attempts[0].Loss=="age" && lost.attempts[1].Loss=="face" &&
            lost.attempts[0].Methods[3].Count(Gate.MissingSquint)==1 &&
            lost.attempts[0].Methods.All(m=>m.Stop==Gate.Missing),"interruptions");
        Next(9); Next(10);
        Feed(200); Feed(220,58,91,-17); Feed(254,58,91,-17); Feed(289,58,91,-17);
        Feed(310,95,96); Feed(330,88,34); Feed(350);
        Feed(370,58,91,-17); Feed(421,58,91,-17);
        Next(11);
        var brief=joint.Comparison("right2")!;
        Check(brief.totals.All(n=>n==0) && brief.attempts[0].Methods.All(m=>m.Longest==69 && m.Stop==Gate.BothClosed)
              && brief.attempts[1].RestAt<0 && brief.attempts[1].Methods.All(m=>m.Stop==Gate.Gap),"short, bilateral, gap, cut");
        TestLimits();
        Console.WriteLine("PARALLEL_FIXTURE synthetic");
        foreach(string key in new[]{"watch","left1","right1","left2","right2"}) joint.Comparison(key)!.Report(key);
        Console.WriteLine("PASS four methods, synchronized capture, independent reference, natural control, LRLR, partial sites, stale, missing, early stop and rearm");
    }

    private static void TestLimits()
    {
        var prep=new Aperture.Preparation();
        static Gaps G(double px)=>new(50,px,px,px);
        for(int i=0;i<50;i++) prep.Add(G(10),G(10));
        var geometry=new DirectionStudy(prep);
        var early=new EarlyStudy(geometry);
        bool blocked=false;
        try { early.Start(Variant.Gap); }
        catch(InvalidOperationException) { blocked=true; }
        if(!blocked) throw new InvalidDataException("evaluation during calibration");
        long time=0;
        Signals Sample(double l,double r,double squint=40)=>
            new(new(time+=20,G(l),G(r)),45,58,squint,20);
        for(int i=0;i<3;i++)
        {
            foreach(var s in new[]{Sample(10,10),Sample(3.5,3),Sample(2,1,i==2 ? -1 : 40),Sample(10,10)})
            {
                geometry.Learn(s.Frame);
                early.Learn(s);
            }
        }
        geometry.Freeze();
        early.Freeze();
        blocked=false;
        try { early.Learn(Sample(10,10)); }
        catch(InvalidOperationException) { blocked=true; }
        if(!blocked || geometry.Cycles(1)!=3 || early.Support(1)!=2)
            throw new InvalidDataException("independent reference quality");
        var test=new ParallelStudy(early);
        var trial=geometry.Start(Method.Personal);
        void Add(Signals s)
        {
            var observation=trial.Step(s.Frame);
            test.Record(s,observation,trial.Reason,null);
        }
        for(int i=0;i<65;i++)
        {
            Add(Sample(10,10));
            for(int k=0;k<6;k++) Add(Sample(4.5,1));
        }
        if(test.attempts.Count!=64 || test.discarded!=1 || test.totals[0]!=65 ||
            test.totals.Skip(1).Any(n=>n!=0) || test.attempts[0].Methods[3].Count(Gate.NoReference)!=6)
            throw new InvalidDataException("bounded attempts and insufficient calibration");
        Console.WriteLine("PASS calibration freeze, low support, bounded summaries, overflow and retained totals");
    }
}
