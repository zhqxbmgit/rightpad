using System.Diagnostics;

namespace Rightpad.Face.Natural;

internal sealed record Cue(int Seconds, string Label, string Instruction, string Help, string? Sample=null);

internal sealed class EyeStudy(bool motion=false,bool joint=false,bool compareMethods=false,bool historicalFixture=false,
    bool continuous=false)
{
    internal StreamComparison? Stream { get; } = continuous ? new() : null;
    private bool legacyUnavailable;
    private readonly EyeMotion? analysis=motion || joint ? new EyeMotion() : null;
    internal readonly JointStudy? Joint=joint ? new JointStudy(compareMethods,historicalFixture) : null;
    internal bool CompareMethods { get; }=compareMethods;
    private const string CloseHelp="轻轻闭一下就松开。另一眼可以跟着眯，无需坚持到倒计时结束。";
    internal static readonly Cue[] Plan=[
        new(3,"准备","放松双眼","保持平时的姿势，看着屏幕就好。"),
        new(12,"1 / 3    自然观察","自然看屏幕","像平时一样眨眼，无需刻意控制。","natural"),
        new(4,"2 / 3    准备左眼","先休息","稍后提示时，轻闭自己的左眼。"),
        new(4,"2 / 3    左眼  1 / 2","轻闭左眼一次",CloseHelp,"left1"),
        new(4,"2 / 3    放松","休息一下","自然睁眼。稍后还是左眼。"),
        new(4,"2 / 3    左眼  2 / 2","轻闭左眼一次",CloseHelp,"left2"),
        new(5,"3 / 3    准备右眼","先休息","稍后提示时，轻闭自己的右眼。"),
        new(4,"3 / 3    右眼  1 / 2","轻闭右眼一次",CloseHelp,"right1"),
        new(4,"3 / 3    放松","休息一下","自然睁眼。稍后还是右眼。"),
        new(4,"3 / 3    右眼  2 / 2","轻闭右眼一次",CloseHelp,"right2"),
        new(2,"观察结束","放松双眼","辛苦了。窗口即将自动关闭。")
    ];

    private static readonly Cue[] JointPlan=[
        Plan[0], Plan[1],
        new(5,"1 / 3    自然观察","继续看屏幕","保持平时的习惯就好。","watch"),
        new(3,"2 / 3    准备左眼","先休息","下一次提示时，轻闭自己的左眼。"),
        new(4,"2 / 3    左眼  1 / 2","轻闭左眼一次",CloseHelp,"left1"),
        new(3,"2 / 3    准备右眼","休息一下","下一次是右眼。"),
        new(4,"2 / 3    右眼  1 / 2","轻闭右眼一次",CloseHelp,"right1"),
        new(3,"3 / 3    准备左眼","休息一下","下一次是左眼。"),
        new(4,"3 / 3    左眼  2 / 2","轻闭左眼一次",CloseHelp,"left2"),
        new(3,"3 / 3    准备右眼","休息一下","最后一次是右眼。"),
        new(4,"3 / 3    右眼  2 / 2","轻闭右眼一次",CloseHelp,"right2"),
        Plan[^1]
    ];
    internal Cue[] Cues=>joint ? JointPlan : Plan;

    // The UI announces each phase. Attribute by capture time, never by arrival
    // time or nominal timer index. Late replies cannot cross a phase boundary.
    private readonly object gate=new();
    private readonly Dictionary<string,EyeBlock> blocks=new();
    private long onset;
    private int index=-1;
    private EyeBlock? block;
    private bool stopped,resting,action,first;
    private long restOnset,lastRest,firstRest;
    private int restCount;
    internal bool Announce(int step,long now)
    {
        lock(gate)
        {
            if(stopped) return false;
            if (step!=index+1 || now<=onset) throw new InvalidDataException("cue order");
            index=step;
            onset=now;
            block=null;
            if (!legacyUnavailable) Joint?.Phase(step,Cues[step].Sample);
            Stream?.Announce(step,now,Cues[step].Sample,Joint?.Blink);
            if (Stream != null && step==1)
            {
                Console.WriteLine($"Q_BASELINE prep={Joint!.PreparationCount} minimum=45");
                if (Joint.PreparationCount<45) { stopped=true; return false; }
            }
            if(CompareMethods && step==2 && !Joint!.ReferenceReady)
            {
                if (Stream != null) { legacyUnavailable=true; return true; }
                stopped=true;
                return false;
            }
            if (legacyUnavailable) return true;
            analysis?.Phase(step,Cues[step].Sample);
            action=CompareMethods && step>2 && Cues[step].Sample!=null;
            resting=CompareMethods && step>2 && step+1<Cues.Length && Cues[step+1].Sample!=null;
            first=action;
            if(resting)
            {
                restOnset=now;
                restCount=0;
            }
            if (Cues[step].Sample is string key)
            {
                block=new EyeBlock();
                blocks.Add(key,block);
            }
            return true;
        }
    }
    // The last pre-cue capture may arrive after the UI changes. Use only
    // capture timestamps and a relaxed flag. Never run a trial before the cue.
    private void Prepare(Reading r,double age,JointReading? detail)
    {
        if(r.At<restOnset) return;
        if(age is not (>=0 and <=100) || !Pair(r) || Math.Max(r.Values[0],r.Values[1])>=60 ||
            detail is not {} j || !Joint!.FullRest(j))
        {
            restCount=0;
            return;
        }
        if(restCount==0 || r.At<=lastRest || Stopwatch.GetElapsedTime(lastRest,r.At).TotalMilliseconds>50)
        {
            firstRest=r.At;
            restCount=0;
        }
        lastRest=r.At;
        restCount++;
    }
    internal static bool Pair(Reading r) => r.Found && r.Values[0] is >=0 and <=100 && r.Values[1] is >=0 and <=100;
    internal void Record(Reading r,long received,byte[]? geometry=null,JointReading? extra=null,long sequence=0)
    {
        lock(gate)
        {
            if(stopped || index<0) return;
            Stream?.Add(r,received,extra,sequence);
            if (legacyUnavailable) return;
            double age=Stopwatch.GetElapsedTime(r.At,received).TotalMilliseconds;
            if(resting || (first && r.At<onset))
            {
                Prepare(r,age,extra);
                return;
            }
            if (r.At<onset || (block==null && (index!=0 || analysis==null))) return;
            double ms=Stopwatch.GetElapsedTime(onset,r.At).TotalMilliseconds;
            if ((!action && ms<150) || ms>=Cues[index].Seconds*1000) return;
            if(first)
            {
                first=false;
                if(restCount>=3 && Stopwatch.GetElapsedTime(firstRest,lastRest).TotalMilliseconds>=100 &&
                    Stopwatch.GetElapsedTime(lastRest,r.At).TotalMilliseconds<=50 &&
                    age is >=0 and <=100 && Pair(r) && extra!=null)
                    Joint!.PrimeRest();
            }
            if (!(age is >=0 and <=100) || !Pair(r))
            {
                analysis?.Break();
                Joint?.Break(ms,!(age is >=0 and <=100) ? "age" : r.Found ? "blink" : "face");
                block?.Reject();
                return;
            }
            analysis?.Observe(ms,r,geometry ?? throw new InvalidDataException("missing geometry"));
            Joint?.Add(ms,r,extra ?? throw new InvalidDataException("missing joint"));
            block?.Add(r.At,r.Values[0],r.Values[1]);
        }
    }
    internal void Report(bool complete)
    {
        lock(gate)
        {
            bool success=complete && !stopped;
            if (Stream != null)
            {
                Stream.Finish(success);
                stopped=true;
                if (!success) return;
                if (legacyUnavailable) { Console.WriteLine("Q_LEGACY unavailable"); Joint!.Blink!.Report(); return; }
            }
            Console.WriteLine($"GUIDE complete={success} windows={blocks.Count} usable={blocks.Count(b=>b.Value.Count>0)}");
            foreach(var entry in blocks) entry.Value.Report(entry.Key);
            analysis?.Report();
            Joint?.Report();
        }
    }

    internal static void Test()
    {
        static void Check(bool ok) { if(!ok) throw new InvalidDataException("eye test"); }
        static long T(int ms)=>Stopwatch.Frequency*ms/1000;
        var s=new EyeStudy();
        void Feed(int ms,double l,double r,int delay=20,bool found=true) =>
            s.Record(new Reading(T(ms),found,[l,r,0,0,0]),T(ms+delay));
        Check(Plan.Sum(c=>c.Seconds)==50);
        s.Announce(0,T(1000));
        Feed(2000,95,15);
        s.Announce(1,T(4000));
        Feed(3980,95,15); Feed(4120,95,15);
        Feed(4200,75,80); Feed(4233,74,72); Feed(4266,80,75);
        Feed(4300,72,80,101); Feed(4333,70,75); Feed(4366,80,80,20,false);
        Feed(4400,78,-1); Feed(4433,90,64); Feed(4466,85,61); Feed(4500,88,66);
        Feed(4650,99,71); Feed(4683,64,90); Feed(4716,70,98);
        Feed(16000,100,1);
        var b=s.blocks["natural"];
        Check(b.Count==10 && b.Missing==3 && b.Gaps==1);
        Check(b.Both.Longest==67 && b.Left.Longest==67 && b.Right.Longest==33);
        Check(b.Left.Runs==2 && b.Right.Runs==1 && b.LeftPeak==(99,71) && b.RightPeak==(70,98));
        s.Announce(2,T(16000)); Feed(17000,0,100);
        s.Announce(3,T(20000)); Feed(19999,100,0); Feed(20500,82,58);
        Check(s.blocks["left1"].Count==1 && b.Count==10);
        for(int i=4;i<Plan.Length;i++) s.Announce(i,T(20000+i*6000));
        Check(s.blocks.Count==5 && s.blocks["right2"].Count==0);
        Console.WriteLine("PASS guided order, rests, stale and missing pairs, gaps, same-frame peaks, bilateral overlap and elapsed spans");
    }
}

// Reference cuts for describing observed samples only. No action decision,
// configuration change, tracking identity, or per-frame history.
internal sealed class SampleSpan
{
    private long? start;
    public int Runs {get;private set;}
    public int Longest {get;private set;}
    public int Samples {get;private set;}
    internal void Break() => start=null;
    internal void Record(long at,bool hit)
    {
        if(!hit) { Break(); return; }
        Samples++;
        if (start==null) { start=at; Runs++; }
        Longest=Math.Max(Longest,(int)Math.Round(Stopwatch.GetElapsedTime(start.Value,at).TotalMilliseconds));
    }
    public override string ToString() => $"{Samples}/{Runs}/{Longest}";
}

internal sealed class EyeBlock
{
    private readonly Histogram l=new(),r=new(),absolute=new();
    internal readonly SampleSpan Both=new(),Left=new(),Right=new(),HighLeft=new(),HighRight=new();
    private long last;
    internal int Count {get;private set;}
    internal int Missing {get;private set;}
    internal int Gaps {get;private set;}
    internal (double L,double R) LeftPeak {get;private set;}
    internal (double L,double R) RightPeak {get;private set;}
    private double sumDiff;
    private void Break()
    {
        Both.Break(); Left.Break(); Right.Break(); HighLeft.Break(); HighRight.Break();
        last=0;
    }
    internal void Reject() { Missing++; Break(); }
    internal void Add(long at,double a,double b)
    {
        if (last!=0 && at<=last) throw new InvalidDataException("eye order");
        if (last!=0 && Stopwatch.GetElapsedTime(last,at).TotalMilliseconds>100) { Gaps++; Break(); }
        last=at;
        l.Add(a); r.Add(b); absolute.Add(Math.Abs(a-b)); sumDiff+=a-b;
        if (Count==0 || a-b>LeftPeak.L-LeftPeak.R) LeftPeak=(a,b);
        if (Count==0 || b-a>RightPeak.R-RightPeak.L) RightPeak=(a,b);
        Count++;
        Both.Record(at,a>=60 && b>=60);
        Left.Record(at,a>=60 && a-b>=20);
        Right.Record(at,b>=60 && b-a>=20);
        HighLeft.Record(at,a>=60);
        HighRight.Record(at,b>=60);
    }
    internal void Report(string key)
    {
        Console.WriteLine($"BLOCK {key} n={Count} invalid={Missing} gaps={Gaps}");
        if (Count==0) return;
        l.Report("left"); r.Report("right"); absolute.Report("absDiff");
        Console.WriteLine(FormattableString.Invariant($"PAIR meanLminusR={sumDiff/Count:F1} atMaxLminusR={LeftPeak.L:F1},{LeftPeak.R:F1} atMaxRminusL={RightPeak.L:F1},{RightPeak.R:F1}"));
        Console.WriteLine($"SPANS samples/runs/longestMs left60={HighLeft} right60={HighRight} both60={Both} left60lead20={Left} right60lead20={Right}");
    }
}
