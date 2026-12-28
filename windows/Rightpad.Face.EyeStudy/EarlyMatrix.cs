using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.EarlyChecks;

namespace Rightpad.Face.EyeStudy;

internal static class EarlyMatrix
{
    private enum Disturbance { Clean, ThirdNegative, TwoLost, MissingSquint, ThirdBias, InnerLost }
    private sealed record Shape(string Name,Side Intent,double Left,double Right,double Blink,double Squint,int Hold,
        bool BothLater=false);
    private static readonly Shape[] Shapes =
    [
        new("left",Side.Left,91,59,-5,36,164),
        new("right",Side.Right,57,91,-17,21,164),
        new("leftFollowing",Side.Left,85,86,-5,37,164),
        new("leftOverlap",Side.Left,86,86,-5,24,164),
        new("rightEarly",Side.Right,58,88,-17,21,65),
        new("rightOverlap",Side.Right,69,89,-13,24,164),
        new("ordinary",Side.None,76,90,-12,24,115),
        new("shortLead",Side.None,59,87,-18,20,18,true),
        new("oppositeScore",Side.None,57,91,-6,26,145,true),
        new("squintOnly",Side.None,82,84,-13,40,160),
        new("symmetric",Side.None,95,95,-9,38,150),
        new("reopen",Side.None,75,90,-11,28,18)
    ];

    // Same inputs, including noise, for all methods. The intent label is
    // only used by the scorer, never by the generator or classifier.
    private static Signals[] Generate(Shape shape,int step,int seed,Disturbance fault)
    {
        var rng=new Random(seed);
        double Jitter(double range) => range*(rng.NextDouble()*2-1);
        int rising=90+(seed%3-1)*16, end=rising+shape.Hold;
        var data=new List<Signals>();
        for(int ms=0;ms<=end+310;ms+=step+rng.Next(-2,3))
        {
            double up=Math.Min(1,ms/(double)rising);
            double l=shape.Left*up, r=shape.Right*up;
            int release=end;
            if(shape.BothLater)
            {
                double catchUp=Math.Clamp((ms-end)/40d,0,1);
                l+=(96-l)*catchUp;
                r+=(96-r)*catchUp;
                release+=100;
            }
            l*=Math.Clamp(1-(ms-release)/80d,0,1);
            r*=Math.Clamp(1-(ms-release)/145d,0,1);
            var s=Input(ms,l,r,shape.Blink+Jitter(1.4),shape.Squint+Jitter(2.5));
            Gaps Noise(Gaps g)=>new(g.Width,g.A+Jitter(.035),g.B+Jitter(.035),g.C+Jitter(.035));
            var f=s.Frame with {Left=Noise(s.Frame.Left), Right=Noise(s.Frame.Right)};
            if(Math.Max(l,r)>=60)
            {
                var g=f.Right;
                switch(fault)
                {
                    case Disturbance.ThirdNegative: g=g with { C=-.15 }; break;
                    case Disturbance.TwoLost when ms>=rising && ms<=rising+45:
                        g=g with { B=-.05, C=-.15 }; break;
                    case Disturbance.MissingSquint when ms>=rising && ms<=rising+45:
                        s=s with { SquintR=-1 }; break;
                    case Disturbance.ThirdBias: g=g with { C=g.C+2.4 }; break;
                    case Disturbance.InnerLost: g=g with { A=-.1 }; break;
                }
                f=f with {Right=g};
            }
            data.Add(s with {Frame=f});
        }
        return data.ToArray();
    }

    private sealed class Totals
    {
        public int Left,Right,LeftHit,RightHit,Wrong,Neg,False;
        public readonly List<long> Times=[];
        public void Record(Side expected,Side seen,long ms)
        {
            if(expected==Side.None)
            {
                Neg++;
                if(seen!=Side.None) False++;
                return;
            }
            if(expected==Side.Left) Left++; else Right++;
            if(seen==Side.None) return;
            if(seen!=expected) { Wrong++; return; }
            if(expected==Side.Left) LeftHit++; else RightHit++;
            Times.Add(ms);
        }

        public override string ToString()
        {
            Times.Sort();
            string median=Times.Count==0 ? "-" : Times[Times.Count/2].ToString();
            return $"left={LeftHit}/{Left} right={RightHit}/{Right} wrong={Wrong} abstain={Left+Right-LeftHit-RightHit-Wrong} false={False}/{Neg} medianMs={median}";
        }
    }

    private static string Reasons(EarlyStudy.Trial trial) =>
        string.Join(',',Enum.GetValues<Gate>().Where(g=>g!=Gate.Rest && trial.Counts[(int)g]>0)
            .Select(g=>$"{g}:{trial.Counts[(int)g]}"));

    private static (Side Seen,long Delay) Score(Signals[] data,Side label,DirectionStudy old,EarlyStudy model,
        Variant? variant,int wait,Totals totals,string? diagnostic=null,bool omitThird=false)
    {
        var original=variant==null ? old.Start(Method.Personal,wait) : null;
        var trial=variant==null ? null : model.Start(variant.Value,wait);
        long first=-1,delay=-1;
        Side seen=Side.None;
        foreach(var input in data)
        {
            var frame=input.Frame;
            if(omitThird) frame=frame with {Right=frame.Right with {C=double.NaN}};
            var p=old.Read(frame,true);
            if(p.Valid && p.Peak>=60 && first<0) first=frame.Ms;
            Side result=trial!=null ? trial.Step(input with {Frame=frame}).Candidate : original!.Step(frame).Candidate;
            if(result==Side.None) continue;
            Require(first>=0 && seen==Side.None,"candidate without start or repeated");
            delay=frame.Ms-first;
            Require(delay>=wait && (trial==null || delay<=180),"bounded time");
            seen=result;
        }
        if(trial!=null)
        {
            Require(trial.Counts.Sum()==data.Length,"account for every frame");
            if(diagnostic!=null && seen!=label)
                Console.WriteLine($"MISS {diagnostic} expected={label} seen={seen} longestMs={trial.LongestMs} thirdRecovered={trial.RightThirdRecovered}/{trial.RightThirdNegative} gates={Reasons(trial)}");
        }
        totals.Record(label,seen,delay);
        return (seen,delay);
    }

    private static IEnumerable<(Signals[] Data, string Name)> Examples(Shape shape)
    {
        foreach (int step in new[] { 10, 17, 33 })
        foreach (var fault in new[] { Disturbance.Clean, Disturbance.ThirdNegative })
        for (int seed = 0; seed < 10; seed++)
            yield return (Generate(shape, step, seed, fault), $"{shape.Name}/{step}/{fault}/{seed}");
    }

    internal static IEnumerable<(Signals[] Stream, Side Label)> ComparisonTraces() =>
        Shapes.SelectMany(shape => Examples(shape).Select(x => (x.Data, shape.Intent)));

    private static void MainComparison(DirectionStudy baseline,EarlyStudy model)
    {
        Variant?[] methods=[null,Variant.Gap,Variant.BlinkGuard,Variant.SquintAssist];
        Totals[] totals=methods.Select(_=>new Totals()).ToArray();
        foreach(var shape in Shapes)
        {
            Totals[] subtotal=methods.Select(_=>new Totals()).ToArray();
            foreach(var (data, name) in Examples(shape))
            {
                for(int i=0;i<methods.Length;i++)
                {
                    var evaluated=Score(data,shape.Intent,baseline,model,methods[i],70,totals[i],
                        i==3 ? name : null);
                    subtotal[i].Record(shape.Intent,evaluated.Seen,evaluated.Delay);
                }
            }
            for(int i=0;i<methods.Length;i++)
            {
                string name=methods[i]?.ToString() ?? "Original";
                Console.WriteLine($"CASE {shape.Name} {name} {subtotal[i]}");
                if(i!=0 && shape.Intent==Side.None) Require(subtotal[i].False==0 || shape.Name=="oppositeScore",
                    "unexpected control direction "+shape.Name);
            }
        }
        for(int i=0;i<methods.Length;i++)
        {
            var t=totals[i];
            Require(t.Left==180 && t.Right==180 && t.Neg==360 && t.Wrong==0,"balanced controls");
            Console.WriteLine($"COMPARE {methods[i]?.ToString() ?? "Original"} {t}");
        }
    }

    private static void Faults(DirectionStudy baseline,EarlyStudy model)
    {
        foreach(var fault in Enum.GetValues<Disturbance>())
        foreach(bool omit in new[]{false,true})
        {
            Totals t=new();
            foreach(var shape in Shapes.Take(3))
            foreach(int step in new[]{10,17,33})
            for(int seed=0;seed<10;seed++)
                Score(Generate(shape,step,seed,fault),shape.Intent,baseline,model,Variant.SquintAssist,70,t,
                    omitThird:omit);
            Console.WriteLine($"SITE {fault} alwaysOmitThird={omit} {t}");
            Require(t.Wrong==0,"site fault wrong direction");
        }
    }

    private static void Challenge(DirectionStudy baseline,EarlyStudy model)
    {
        // These negatives really do have the same prefix as the positives.
        // Do not remove them from the evidence when a method misclassifies one.
        foreach(int wait in new[]{50,70,100,130})
        foreach(Variant method in Enum.GetValues<Variant>())
        {
            Totals t=new();
            foreach(var template in new[]{Shapes[1],Shapes[2]})
            foreach(int hold in Enumerable.Range(0,9).Select(i=>20*i))
            foreach(int step in new[]{10,17,33})
            for(int seed=0;seed<6;seed++)
            foreach(bool later in new[]{false,true})
            {
                var shape=template with { Hold=hold,BothLater=later };
                var data=Generate(shape,step,seed,seed%2==0 ? Disturbance.Clean : Disturbance.ThirdNegative);
                Score(data,later ? Side.None : shape.Intent,baseline,model,method,wait,t);
            }
            Require(t.Wrong==0 && t.False>0,"expected ambiguous prefix");
            Console.WriteLine($"FOLLOW wait={wait} {method} {t}");
        }

        // Shift the two scores separately and together on the same near-symmetric
        // closure. A falsely reassuring correlation is a real failure mode.
        foreach(Variant method in Enum.GetValues<Variant>())
        foreach(bool blinkShift in new[]{false,true})
        foreach(bool squintShift in new[]{false,true})
        {
            Totals t=new();
            var shape=new Shape("shift",Side.None,85,86,blinkShift ? -5 : -12,squintShift ? 36 : 23,156);
            foreach(int step in new[]{10,17,33})
            for(int seed=0;seed<10;seed++)
                Score(Generate(shape,step,seed,Disturbance.Clean),shape.Intent,baseline,model,method,70,t);
            Console.WriteLine($"SHIFT {method} blink={blinkShift} squint={squintShift} false={t.False}/{t.Neg}");
            if(!blinkShift || !squintShift) Require(t.False==0,"one score sufficient");
        }
    }

    // Shift the start of the companion eye while keeping the early right ramp,
    // blink difference and score evidence identical for both possible endings.
    private static Signals[] Delayed(int lag,int step,int offset,bool bilateral)
    {
        List<Signals> data=[];
        for(int ms=offset;ms<=490;ms+=step)
        {
            double r=91*Math.Min(1,ms/100d);
            double l=58*Math.Clamp((ms-lag)/100d,0,1);
            if(bilateral) l+=(96-l)*Math.Clamp((ms-210)/45d,0,1);
            double release=Math.Clamp(1-(ms-(bilateral ? 330 : 210))/100d,0,1);
            data.Add(Input(ms,l*release,r*release,-17,22));
        }
        return data.ToArray();
    }

    private static void LeadSweep(DirectionStudy baseline,EarlyStudy model)
    {
        foreach(int lag in new[]{0,15,30,50,80})
        foreach(Variant method in new[]{Variant.BlinkGuard,Variant.RightLead})
        {
            Totals t=new();
            foreach(int step in new[]{10,17,33})
            for(int offset=0;offset<step;offset++)
            foreach(bool bilateral in new[]{false,true})
                Score(Delayed(lag,step,offset,bilateral),bilateral ? Side.None : Side.Right,
                      baseline,model,method,70,t);
            Require(t.Wrong==0 && t.Right==60 && t.Neg==60,"lead comparison");
            Console.WriteLine($"LAG startMs={lag} {method} {t}");
        }
    }

    internal static void Run()
    {
        var (baseline,model)=Fit();
        MainComparison(baseline,model);
        Faults(baseline,model);
        Challenge(baseline,model);
        LeadSweep(baseline,model);
        Console.WriteLine("PASS early comparison and separate ambiguity/shift stress, synthetic data only");
    }
}
