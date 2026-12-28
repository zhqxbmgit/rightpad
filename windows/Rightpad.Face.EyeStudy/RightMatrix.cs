using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.EarlyChecks;
using static Rightpad.Face.EyeStudy.RightChecks;

namespace Rightpad.Face.EyeStudy;

internal static class RightMatrix
{
    internal enum Fault { None, Negative, Third, Face, Gap, PartialRise, ScoreLoss, Conflict }
    internal sealed record Shape(string Name,double Left,double Right,int Lag,int Loss=145,
        Fault Fault=Fault.Negative,int CatchUp=0,double BlinkBias=0,int FollowMs=0);
    internal static readonly Shape Typical=new("short",55,96,12);
    internal static ReadOnlySpan<(Shape Shape,Side Label)> ComparisonCases => Cases;
    private static readonly (Shape Shape,Side Label)[] Cases=
    [
        (Typical,Side.Right),
        (Typical with {Name="veryShort",Loss=124},Side.Right),
        (Typical with {Name="lateLoss",Loss=160},Side.Right),
        (Typical with {Name="full",Fault=Fault.None},Side.Right),
        (Typical with {Name="partial",Fault=Fault.Third},Side.Right),
        (Typical with {Name="smaller",Left=65,Lag=0},Side.Right),
        (new("left",96,59,0,Fault:Fault.None),Side.Left),
        (new("ordinary",83,93,0,126),Side.None),
        (new("unequal",72,92,3,130),Side.None),
        (new("symmetric",95,95,0,Fault:Fault.None),Side.None),
        (new("quickFollow",59,96,8,130,CatchUp:95),Side.None),
        (new("geometryOnly",54,96,12,145,BlinkBias:-20),Side.None),
        (new("scoreOnly",82,89,0,145,BlinkBias:16),Side.None)
    ];

    // Vary only the suffix after CatchUp. Same sample times and perturbations
    // for both possible endings. Neither label nor later samples reach Step.
    internal static Signals[] Generate(Shape c,int step,int offset,int seed)
    {
        var rng=new Random(seed);
        double Noise(double amplitude)=>seed==0 ? 0 : (rng.NextDouble()*2-1)*amplitude;
        List<Signals> rows=[];
        for(int ms=offset;ms<=480;ms+=step+(seed==0 ? 0 : rng.Next(-2,3)))
        {
            double release=Math.Clamp((390-ms)/100d,0,1);
            double r=c.Right*Math.Clamp((ms-20)/100d,0,1);
            double l=c.Left*Math.Clamp((ms-20-c.Lag)/100d,0,1);
            // Deliberate closure with a gradual companion squint. The blink
            // difference falls with it. No user trace is available to replay.
            if(c.FollowMs>0) l+=(83-l)*Math.Clamp((ms-c.Loss)/(double)c.FollowMs,0,1);
            if(c.CatchUp>0) l+=(96-l)*Math.Clamp((ms-c.CatchUp)/36d,0,1);
            l*=release;
            r*=release;
            double bl=15+.60*l+Noise(1.5),br=15+.60*r+Noise(1.5)+c.BlinkBias*Math.Min(1,r/60);
            var s=Sample(ms,l,r,bl,br);
            Gaps Perturb(Gaps g)=>new(g.Width,g.A+Noise(.035),g.B+Noise(.035),g.C+Noise(.035));
            var f=new Frame(ms,Perturb(s.Frame.Left),Perturb(s.Frame.Right));
            if(ms>=c.Loss && ms<305)
            {
                switch(c.Fault)
                {
                    case Fault.Face: f=new(ms,default,default); s=s with { BlinkL=-1,BlinkR=-1 }; break;
                    case Fault.Gap: continue;
                    case Fault.Third: f=f with {Right=f.Right with {C=-.1}}; break;
                    case Fault.Conflict: f=f with {Right=f.Right with {B=f.Right.B+4}}; break;
                    case Fault.ScoreLoss:
                        s=s with {BlinkR=-1};
                        goto case Fault.Negative;
                    case Fault.PartialRise:
                    case Fault.Negative: f=f with {Right=new(80,-.1,-.1,-.1)}; break;
                }
            }
            else if(c.Fault==Fault.PartialRise && ms>=65 && ms<c.Loss)
                f=f with {Right=f.Right with {C=-.1}};
            rows.Add(s with {Frame=f});
        }
        return rows.ToArray();
    }

    private readonly record struct Outcome(Side Seen,RightPath Path,long At,long From60);
    private sealed class Stats
    {
        internal int Right,Left,Miss,Wrong,False,Quiet,Extra;
        internal readonly List<long> Delays=[];
        internal void Add(Outcome o,Side label)
        {
            if(label==Side.None)
            {
                if(o.Seen==Side.None) Quiet++; else False++;
                return;
            }
            if(o.Seen==Side.None) { Miss++; return; }
            if(o.Seen!=label) { Wrong++; return; }
            if(label==Side.Right)
            {
                Right++;
                Delays.Add(o.From60);
                if(o.Path!=RightPath.Standard) Extra++;
            }
            else Left++;
        }
        public override string ToString()
        {
            Delays.Sort();
            string timing=Delays.Count==0 ? "-" : $"{Delays[(Delays.Count-1)/2]}/{Delays[(int)Math.Ceiling(.95*Delays.Count)-1]}";
            return $"right={Right} left={Left} missed={Miss} wrong={Wrong} false={False} quiet={Quiet} rightAltPath={Extra} rightMs50/95={timing}";
        }
    }

    private sealed class Study(DirectionStudy geometry,EarlyStudy model)
    {
        internal Outcome Run(Signals[] data,RightPlan plan,int wait=35,int lead=20,int checkMs=15)
        {
            var trial=new RightStudy(geometry,model,plan,wait,lead,checkMs);
            long first=-1;
            Outcome outcome=new(Side.None,RightPath.None,-1,-1);
            foreach(var row in data)
            {
                var p=geometry.Read(row.Frame,true);
                if(first<0 && p.Valid && p.Peak>=60) first=row.Frame.Ms;
                var side=trial.Step(row);
                if(side==Side.None) continue;
                Require(outcome.Seen==Side.None && first>=0 && row.Frame.Ms>=first,"matrix vote time");
                if(trial.Path==RightPath.Confirm)
                    Require(!p.Valid && trial.StrongSpan>=15 && trial.CheckSpan>=checkMs && trial.ConfirmSamples>=2,
                        "check separated from geometry");
                else Require(p.Valid,"direct candidate on missing input");
                outcome=new(side,trial.Path,row.Frame.Ms,row.Frame.Ms-first);
            }
            return outcome;
        }
    }

    internal static IEnumerable<(int Step,int Offset,int Seed)> Samples()
    {
        foreach(int step in new[]{10,17,33})
        for(int offset=0;offset<step;offset++)
        foreach(int seed in new[]{0,11,23}) yield return (step,offset,seed);
    }
    private static readonly RightPlan[] Plans=Enum.GetValues<RightPlan>();

    private static void Ordinary(Study study)
    {
        var totals=Plans.Select(_=>new Stats()).ToArray();
        var match=Plans.Select(_=>new int[3]).ToArray();
        foreach(var (shape,label) in Cases)
        {
            var stats=Plans.Select(_=>new Stats()).ToArray();
            foreach(var (step,offset,seed) in Samples())
            {
                var data=Generate(shape,step,offset,seed);
                Outcome baseline=default;
                foreach(var plan in Plans)
                {
                    int i=(int)plan;
                    var o=study.Run(data,plan);
                    if(i==0) baseline=o;
                    if(label==Side.Left) Require(o==baseline,"preserve left trial");
                    if(label==Side.Right)
                    {
                        if(baseline.Seen==Side.Right && o.Seen==Side.Right) match[i][0]++;
                        if(baseline.Seen!=Side.Right && o.Seen==Side.Right) match[i][1]++;
                        if(baseline.Seen==Side.Right && o.Seen!=Side.Right) match[i][2]++;
                    }
                    stats[i].Add(o,label);
                    totals[i].Add(o,label);
                }
            }
            foreach(var plan in Plans) Console.WriteLine($"J_CASE {shape.Name} {plan} {stats[(int)plan]}");
        }
        foreach(var plan in Plans)
        {
            var t=totals[(int)plan];
            Require(t.Wrong==0 && t.Left==180 && t.Right+t.Miss==1080 && t.False+t.Quiet==1080,"ordinary accounting");
            Console.WriteLine($"J_TOTAL {plan} {t} shared/gained/lost={string.Join('/',match[(int)plan])}");
        }
    }

    private static void Ambiguous(Study study)
    {
        var totals=Plans.Select(_=>new Stats()).ToArray();
        foreach(int split in new[]{95,110,125,140,155,170,185,200,230})
        {
            var counts=new int[4];
            foreach(var (step,offset,seed) in Samples())
            {
                var positive=Generate(Typical,step,offset,seed);
                var negative=Generate(Typical with {CatchUp=split},step,offset,seed);
                Require(positive.Where(x=>x.Frame.Ms<=split).SequenceEqual(negative.Where(x=>x.Frame.Ms<=split)),
                    "same prefix");
                foreach(var plan in Plans)
                {
                    var hit=study.Run(positive,plan);
                    var other=study.Run(negative,plan);
                    if(hit.Seen!=Side.None && hit.At<=split) Require(other==hit,"future leak");
                    if(other.Seen!=Side.None && other.At<=split) Require(hit==other,"future leak negative");
                    if(other.Seen!=Side.None) counts[(int)plan]++;
                    totals[(int)plan].Add(other,Side.None);
                }
            }
            Console.WriteLine($"J_FOLLOW splitMs={split} n=180 false70/short/joint/confirm={string.Join('/',counts)}");
        }
        foreach(var plan in Plans)
        {
            var t=totals[(int)plan];
            Require(t.False+t.Quiet==1620,"challenge count");
            Console.WriteLine($"J_DELAYED {plan} false={t.False}/1620");
        }
        Require(totals[2].False>0 && totals[3].False>0,"ambiguous prefix must stay visible");
    }

    private static void Sensitivity(Study study)
    {
        foreach(var fault in Enum.GetValues<Fault>())
        {
            var votes=new int[4];
            foreach(var (step,offset,seed) in Samples())
            {
                var data=Generate(Typical with {Fault=fault,Loss=120},step,offset,seed);
                foreach(var plan in Plans)
                {
                    var o=study.Run(data,plan);
                    if(o.Seen==Side.None) continue;
                    if(fault is Fault.Gap or Fault.Face or Fault.ScoreLoss or Fault.Conflict)
                        Require(o.At<120,"vote during or after invalid data");
                    votes[(int)plan]++;
                }
            }
            Console.WriteLine($"J_FAULT {fault} atMs=120 n=180 votes70/short/joint/confirm={string.Join('/',votes)}");
        }
        foreach(int wait in new[]{17,35,50,70})
        {
            int hit=0,wrong=0;
            foreach(var (step,offset,seed) in Samples())
            {
                if(study.Run(Generate(Typical,step,offset,seed),RightPlan.Short,wait).Seen==Side.Right) hit++;
                if(study.Run(Generate(Typical with {CatchUp=110},step,offset,seed),RightPlan.Short,wait).Seen!=Side.None) wrong++;
            }
            Console.WriteLine($"J_WAIT ms={wait} n=180 hit={hit} earlyFollowFalse={wrong}");
        }
        foreach(int lead in new[]{10,20,30,40})
        {
            int hit=0, simultaneous=0,follow=0;
            foreach(var (step,offset,seed) in Samples())
            {
                bool Vote(Shape c)=>study.Run(Generate(c,step,offset,seed),RightPlan.Confirm,lead:lead).Seen==Side.Right;
                if(Vote(Typical)) hit++;
                if(Vote(Typical with {Lag=0,CatchUp=230})) simultaneous++;
                if(Vote(Typical with {CatchUp=155})) follow++;
            }
            Console.WriteLine($"J_LEAD ms={lead} n=180 hit={hit} simultaneousFalse={simultaneous} followFalse={follow}");
        }
    }

    private static void FollowAndTiming(Study study)
    {
        // Check whether a longer confirmation protects or simply forfeits
        // usable observations when the companion eye starts following.
        foreach(int duration in new[]{0,45,90,180,360})
        {
            var count=new int[6];
            foreach(var (step,offset,seed) in Samples())
            {
                var data=Generate(Typical with {FollowMs=duration},step,offset,seed);
                foreach(var plan in Plans)
                    if(study.Run(data,plan).Seen==Side.Right) count[(int)plan]++;
                if(study.Run(data,RightPlan.Confirm,checkMs:32).Seen==Side.Right) count[4]++;
                if(study.Run(data,RightPlan.Confirm,checkMs:50).Seen==Side.Right) count[5]++;
            }
            Require(count[3]>=count[4] && count[4]>=count[5],"confirmation duration order");
            Console.WriteLine($"J_SQUINT rampMs={duration} n=180 hit70/short/joint/check15/32/50={string.Join('/',count)}");
        }

        foreach(var fault in new[]{Fault.None,Fault.Negative})
        {
            var counts=new int[6];
            foreach(int split in new[]{95,110,125,140,155,170,185,200,230})
            foreach(var (step,offset,seed) in Samples())
            {
                var data=Generate(Typical with {Fault=fault,CatchUp=split},step,offset,seed);
                foreach(var plan in Plans)
                    if(study.Run(data,plan).Seen!=Side.None) counts[(int)plan]++;
                if(study.Run(data,RightPlan.Confirm,checkMs:32).Seen!=Side.None) counts[4]++;
                if(study.Run(data,RightPlan.Confirm,checkMs:50).Seen!=Side.None) counts[5]++;
            }
            if(fault==Fault.None) Require(counts[0]>0 && counts[0]==counts[3],"intact ambiguity");
            Require(counts[3]>=counts[4] && counts[4]>=counts[5],"confirmation false ordering");
            Console.WriteLine($"J_CHALLENGE fault={fault} n=1620 false70/short/joint/check15/32/50={string.Join('/',counts)}");
        }
    }

    internal static void Run()
    {
        var (g,m)=Fit();
        var study=new Study(g,m);
        Ordinary(study);
        Ambiguous(study);
        Sensitivity(study);
        FollowAndTiming(study);
        Console.WriteLine("PASS right comparison, independent labels, shared prefixes, phase sweep, faults and ambiguity");
    }
}
