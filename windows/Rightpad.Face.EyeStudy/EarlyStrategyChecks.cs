using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.PersonalFixtures;

namespace Rightpad.Face.EyeStudy;

internal static class EarlyStrategyChecks
{
    private static readonly PersonalReference Prepared=new();
    private static readonly EarlyPolicy[] Policies=Enum.GetValues<EarlyPolicy>();
    private static readonly ShadowVote None=new(Evaluation.NoScore);
    private static int frameCount, originalVotes, forks;
    private static readonly Dictionary<string,Group> Groups=new();

    private sealed class Group
    {
        internal readonly Totals[] Rows=Policies.Select(_=>new Totals()).ToArray();
        internal int ReferenceHit,ReferenceWrong,ReferenceFalse;
        internal void Record(Side expected,StrategyTick? decision,Side original)
        {
            if (original!=Side.None)
            {
                if (expected==Side.None) ReferenceFalse++;
                else if (expected==original) ReferenceHit++;
                else ReferenceWrong++;
            }
            var baseline=decision?.Votes[0]??None;
            foreach (var policy in Policies)
                Rows[(int)policy].Record(expected,baseline,decision?.Votes[(int)policy]??None,decision);
        }
    }

    private sealed class Totals
    {
        private int trials,hit,wrong,miss,noScore,refused,negative,falseVote,conflict,weak,noPrefix,unsupported;
        private int gain,lost,newFalse,savedFalse,newWrong,savedWrong,commonHits,commonWrong,commonFalse,common;
        private readonly int[] histogram=new int[301];
        private long maxUs;

        internal void Record(Side expected,ShadowVote baseline,ShadowVote vote,StrategyTick? decision)
        {
            trials++;
            bool actual=vote.Side!=Side.None;
            bool before=baseline.Side!=Side.None;
            bool positive=expected!=Side.None;
            bool match=positive && expected==vote.Side;
            bool previous=positive && expected==baseline.Side;
            bool comparable=decision?.LiveArrival!=null;
            if (comparable) common++;
            switch (vote.State)
            {
                case Evaluation.NoScore: noScore++; break;
                case Evaluation.NoPrefix: noPrefix++; break;
                case Evaluation.Conflict: conflict++; break;
                case Evaluation.Weak: weak++; break;
                case Evaluation.Unsupported: unsupported++; break;
            }
            if (!positive)
            {
                negative++;
                if (actual)
                {
                    falseVote++;
                    if (comparable) commonFalse++;
                    if (!before) newFalse++;
                }
                else if (before) savedFalse++;
            }
            else
            {
                if (match)
                {
                    hit++;
                    if (comparable) commonHits++;
                    if (!previous) gain++;
                    long us=decision!.Arrival-decision.Start;
                    Require(us is >=80_000 and <=300_000,"score time");
                    histogram[(us+999)/1000]++;
                    maxUs=Math.Max(maxUs,us);
                }
                else if (actual)
                {
                    wrong++;
                    if (comparable) commonWrong++;
                    if (!before || previous) newWrong++;
                }
                else
                {
                    miss++;
                    if (decision!=null) refused++;
                }
                if (previous && !match) lost++;
                if (before && !previous && (!actual || match)) savedWrong++;
            }
            Require(actual==(vote.State==Evaluation.Candidate),"state parity");
        }

        private string Percentile(double p)
        {
            if (hit==0) return "";
            int rank=(int)Math.Ceiling(hit*p);
            for (int i=0;i<histogram.Length;i++) if ((rank-=histogram[i])<=0) return i.ToString();
            throw new InvalidDataException("latency");
        }

        internal void Print(string group,EarlyPolicy policy,Totals baseline)
        {
            Require(negative+hit+wrong+miss==trials && hit-baseline.hit==gain-lost &&
                wrong-baseline.wrong==newWrong-savedWrong && falseVote-baseline.falseVote==newFalse-savedFalse &&
                hit+wrong+falseVote+noScore+noPrefix+conflict+weak+unsupported==trials,"partition "+group);
            Console.WriteLine($"POLICY,{group},{policy},{trials},{trials-negative},{negative},{hit},{wrong},{miss},{refused},"+
                $"{falseVote},{noScore},{noPrefix},{conflict},{weak},{unsupported},{common},{commonHits},{commonWrong},{commonFalse},"+
                $"{Percentile(.5)},{Percentile(.95)},{(hit>0 ? maxUs.ToString() : "")}");
            Console.WriteLine($"DELTA,{group},{policy},{gain},{lost},{newFalse},{savedFalse},{newWrong},{savedWrong}");
        }
    }

    private static StrategyTick? Replay(PersonalFrame[] frames,out Side original,int limit=int.MaxValue)
    {
        original=Side.None;
        var old=new PersonalComparison(Prepared);
        var current=new PersonalComparison(Prepared);
        var shadow=new EarlyStrategies(Prepared);
        StrategyTick? result=null;
        foreach (var f in frames.Take(limit))
        {
            var expected=old.Step(f);
            var tick=current.Step(f);
            var decision=shadow.Observe(f,tick);
            Require(expected.Us==tick.Us && expected.ArrivalUs==tick.ArrivalUs && expected.Seq==tick.Seq &&
                expected.OnsetUs==tick.OnsetUs && expected.Features==tick.Features &&
                expected.Recovered==tick.Recovered && expected.Readings.SequenceEqual(tick.Readings),"original intact");
            if (limit==int.MaxValue)
            {
                frameCount++;
                originalVotes+=tick.Readings.Count(x=>x.Vote!=Side.None);
            }
            Require((decision!=null)==(tick.Features!=null),"same opportunity");
            if (expected[StudyMethod.LinearLocal].Vote!=Side.None)
            {
                Require(decision!=null && original==Side.None,"original outside scoring tick");
                original=expected[StudyMethod.LinearLocal].Vote;
            }
            if (decision==null) continue;
            Require(result==null && decision.Arrival==f.ArrivalUs && decision.Capture==f.Us,"repeat or extra delay");
            var votes=decision.Votes;
            if (decision.LiveArrival!=null) Require(votes[0]==votes[1],"fill overwrote live");
            else Require(votes[0].State==Evaluation.NoPrefix,"live borrowed");
            Require(votes[2]==votes[1] || votes[2].State==Evaluation.Conflict,"veto created vote");
            result=decision;
        }
        old.Stop(); current.Stop(); shadow.Stop();
        Require(shadow.Released,"release");
        return result;
    }

    private static StrategyTick? Add(string group,Side expected,PersonalFrame[] frames)
    {
        var tick=Replay(frames,out var original);
        foreach (string key in new[]{"All",group,expected.ToString()})
        {
            if (!Groups.TryGetValue(key,out var g)) Groups.Add(key,g=new());
            g.Record(expected,tick,original);
        }
        return tick;
    }

    private static void OriginalInputs()
    {
        foreach (var (name,path,frames) in EarlyCoverage.DiagnosticInputs().Concat(EarlyDiagnosticChecks.DirectedControls()))
        {
            var parts=name.Split('-');
            string group=parts[0] switch
            {
                "Clean"=>path==0 ? "Symmetric" : "CleanOrder",
                "Directed"=>"Order"+parts[1],
                "XY01" or "XY02" or "XY04"=>"Coordinates",
                "Opposed"=>"Opposed",
                _=>"Guard-"+parts[0]
            };
            Add(group,path>0 ? Side.Left : path<0 ? Side.Right : Side.None,frames);
        }
    }

    // Identical starts. One path holds, one lets the other eye follow
    // naturally, one is an unintended staggered bilateral closure.
    internal static PersonalFrame[] Fork(int sign,int phase,int age,int delay,int tail)
    {
        List<PersonalFrame> result=[];
        for (int i=-5;i<=17;i++)
        {
            long t=(long)Math.Floor((i+phase/16d)*1_000_000/60);
            var p=Open;
            if (t>=0 && t<220_000)
            {
                p=sign>0 ? Left : Right;
                if (t>=delay && tail==1)
                    p=sign>0 ? Point(89,72,14,18) : Point(72,89,-14,-18);
                if (t>=delay && tail==2) p=Both;
                if (tail==3) p=t<40_000 ? Point(68,38,25,48) : Both;
            }
            var s=p.Value;
            result.Add(new(result.Count+1,250_000+t,age,s.Frame.Left,s.Frame.Right,
                new(s.BlinkL,s.BlinkR),new(s.SquintL,s.SquintR)));
        }
        return result.ToArray();
    }

    private static void Forks()
    {
        foreach (int sign in new[]{1,-1})
        foreach (int phase in Enumerable.Range(0,16))
        foreach (int age in new[]{6000,25000,35000})
        {
            Side intent=sign>0 ? Side.Left : Side.Right;
            var hold=Fork(sign,phase,age,0,0);
            var initial=Add("Held",intent,hold);
            if (sign>0) Add("BlinkSkew",Side.None,Fork(sign,phase,age,0,3));
            foreach (int ms in new[]{40,60,80,100,120})
            {
                var follow=Fork(sign,phase,age,ms*1000,1);
                var stagger=Fork(sign,phase,age,ms*1000,2);
                var a=Add("Follow"+ms,intent,follow);
                var b=Add("Stagger"+ms,Side.None,stagger);
                int common=Array.FindIndex(stagger,f=>f.Us>=250_000+ms*1000);
                Require(hold.Take(common).SequenceEqual(follow.Take(common)) &&
                    hold.Take(common).SequenceEqual(stagger.Take(common)),"same prefix");
                var prefix=Replay(hold,out _,common);
                if (prefix!=null)
                {
                    foreach (var full in new[]{initial,a,b})
                        Require(full!=null && full.Arrival==prefix.Arrival && full.Capture==prefix.Capture &&
                            full.Votes.SequenceEqual(prefix.Votes),"later tail changed decision");
                    forks++;
                }
                else Require(a==null && b==null,"guard failed before score");
            }
        }
    }

    private static void Safety()
    {
        // Out-of-matrix positive control: local order flips even though the
        // overall lead is strong. Veto must actually block a would-be vote.
        foreach (var sign in new[]{1,-1})
        {
            var conflict=Fork(sign,0,25000,0,0);
            double[] wave=[0,.3,-.1,-.3,4,0];
            for (int i=0;i<wave.Length;i++)
            {
                double shift=sign*wave[i];
                conflict[5+i]=conflict[5+i] with
                {
                    Left=ReliabilityInputs.Eye(true,54,sign>0?89:42,shift),
                    Right=ReliabilityInputs.Eye(false,54,sign>0?42:89,shift)
                };
            }
            var v=Replay(conflict,out _,conflict.Length)!.Votes;
            Require(v[0].State==Evaluation.Candidate && v[1]==v[0] &&
                v[2].State==Evaluation.Conflict && v[3].State==Evaluation.Conflict,"active conflict veto");
        }
        var samples=Fork(1,0,25000,0,0);
        var evaluator=new PersonalComparison(Prepared);
        var shadow=new EarlyStrategies(Prepared);
        foreach (var f in samples.Take(8)) Require(shadow.Observe(f,evaluator.Step(f))==null,"early release");
        shadow.Stop();
        Require(shadow.Released,"cancelled");
        try { shadow.Observe(samples[8],evaluator.Step(samples[8])); throw new Exception("late tick"); }
        catch (InvalidOperationException) { }
        var invalid=new EarlyStrategies(Prepared);
        try { invalid.Observe(samples[1],new PersonalComparison(Prepared).Step(samples[0])); throw new Exception("receipt mismatch"); }
        catch (InvalidDataException) { Require(invalid.Released,"invalid release"); }
        var stream=new EarlyStrategies(Prepared);
        var method=new PersonalComparison(Prepared);
        var open=Enumerable.Repeat(Open,3);
        var sequence=new StudySession(0,"test",[new("events",Side.None,
            [..open,..Hold(Left,100),Open,..Hold(Right),..open,..Hold(Right),..open])]).Stream();
        int n=0;
        foreach (var f in sequence) if (stream.Observe(f,method.Step(f))!=null) n++;
        stream.Stop();
        Require(n==2 && stream.Released,"one rest must not rearm, two must");
        Console.WriteLine("PASS active conflict veto on both sides, single rest, sustained hold, rearm, cancel, invalid ticket and late response");
    }

    internal static int Run()
    {
        Safety();
        OriginalInputs();
        Forks();
        Require(forks>0,"fork coverage");
        Console.WriteLine("POLICY,Group,Policy,Trials,Intent,Neutral,Hit,Wrong,Miss,RefusedIntent,False,NoScore,NoPrefix,"+
            "Conflict,Weak,Unsupported,Common,CommonHit,CommonWrong,CommonFalse,HitMedianMs,HitP95Ms,HitMaxUs");
        Console.WriteLine("DELTA,Group,Policy,Gain,Lost,NewFalse,SavedFalse,NewWrong,SavedWrong");
        Console.WriteLine("REF,Group,OriginalHit,OriginalWrong,OriginalFalse");
        foreach (var (name,g) in Groups)
        {
            Console.WriteLine($"REF,{name},{g.ReferenceHit},{g.ReferenceWrong},{g.ReferenceFalse}");
            foreach (var policy in Policies) g.Rows[(int)policy].Print(name,policy,g.Rows[0]);
        }
        Console.WriteLine($"REFS {Groups.Count}");
        Console.WriteLine($"POLICIES {Groups.Count*Policies.Length}");
        Console.WriteLine($"DELTAS {Groups.Count*Policies.Length}");
        Console.WriteLine($"PASS forks={forks} frames={frameCount} originalCandidates={originalVotes}");
        Console.WriteLine("PASS early strategies");
        return 0;
    }
}
