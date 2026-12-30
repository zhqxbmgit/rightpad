using System.Text.Json;
using Rightpad.Face.PersonalFit;
using static Rightpad.Face.Binocular.EyeCrop;

namespace Rightpad.Face.Adapt;

internal sealed class Comparison
{
    private readonly Challenge[] challenges = Condition.Plan.Select(c=>new Challenge(c)).ToArray();
    private readonly List<SegmentScore>[] results = Condition.Plan.Select(_=>new List<SegmentScore>()).ToArray();
    private readonly List<double> gaps = [];
    private readonly Optics[] eyes = [new(),new()];
    private readonly Optics[] unequal = [new(),new()];
    private readonly List<object> holds = [];
    private readonly int[] changed = new int[Condition.Plan.Length];
    private int frames,verified;
    private double maxControlDelta;

    internal void Compare(CpuReplay model, Prompt prompt, EyeFrame[] rows)
    {
        Require(prompt == Prompt.Plan()[results[0].Count] && rows.Length is >=72 and <=256);
        var pair = new float[Pair];
        var raw = new double[Pair];
        var tmp = new double[Size];
        var source = new float[Pair];
        var original = new LampStep[rows.Length];
        var steps = new LampStep[rows.Length];
        try
        {
            long previous=0;
            foreach (var row in rows)
            {
                Require(row.Encoding==Pixels.AlignedGrayFloat && row.RelativeUs>previous &&
                    row.RelativeUs-previous<Ticket.Deadline);
                if (previous>0) gaps.Add((row.RelativeUs-previous)/1000d);
                previous=row.RelativeUs;
                for (int e=0;e<2;e++) eyes[e].Read(row.Values.Span.Slice(e*Size,Size));
            }
            Require(previous<Prompt.SpanMs*1000L && Prompt.SpanMs*1000L-previous<Ticket.Deadline);
            frames+=rows.Length;

            // Repeat the unmodified input at the end of *each* segment. Check
            // all four image outputs, phase, lamp and start, not just counts.
            for (int k=0;k<=challenges.Length;k++)
            {
                model.Reset();
                var cycle=new Cycle();
                bool repeat=k==challenges.Length;
                for (int i=0;i<rows.Length;i++)
                {
                    var row=rows[i];
                    if (k==0 || repeat) row.ToNetwork(pair);
                    else
                    {
                        var transform=challenges[k];
                        transform.Render(row.Values.Span,raw,tmp);
                        using var variant=EyeFrame.Aligned(row.RelativeUs,raw);
                        variant.ToNetwork(pair);
                        if (transform.Test.Name=="lowL")
                            for (int e=0;e<2;e++) unequal[e].Read(variant.Values.Span.Slice(e*Size,Size));
                        if (transform.Test.Side>=0)
                        {
                            // Even sub-ULP differences in the restored moments
                            // must not change the eye used as an untouched control.
                            row.ToNetwork(source);
                            int other=(1-transform.Test.Side)*Size;
                            source.AsSpan(other,Size).CopyTo(pair.AsSpan(other));
                        }
                        if (transform.Test.Name is "dim" or "dimL" or "dimR")
                        {
                            row.ToNetwork(source);
                            for (int j=0;j<Pair;j++)
                                maxControlDelta=Math.Max(maxControlDelta,Math.Abs(pair[j]-source[j]));
                        }
                    }
                    var s=model.Replay(pair,row.RelativeUs);
                    var same=cycle.Receive(row.RelativeUs,(Phase)s.Phase);
                    Require((int)same.Light==s.Light && (int)same.Start==s.Start);
                    if (repeat) { Require(s==original[i]); verified++; }
                    else
                    {
                        steps[i]=s;
                        if (k==0) original[i]=s;
                        else if (s.Phase!=original[i].Phase || s.Light!=original[i].Light ||
                            s.Start!=original[i].Start) changed[k]++;
                    }
                }
                if (!repeat) results[k].Add(SegmentScore.Measure(prompt,rows,steps,cycle.Denied.Sum()));
                if (k==0 && prompt.Cue is Cue.HoldLeft or Cue.HoldRight)
                    holds.Add(HoldProfile.Measure(prompt,rows,original));
            }
        }
        finally
        {
            model.Reset();
            Array.Clear(raw); Array.Clear(tmp); Array.Clear(pair); Array.Clear(source);
            Array.Clear(original); Array.Clear(steps);
        }
    }

    internal static double[] Range(List<double> values)
    {
        var ordered=values.Order().ToArray();
        return new[]{values.Average(),ordered[ordered.Length/10],ordered[ordered.Length/2],
            ordered[ordered.Length*9/10],ordered[^1]}.Select(x=>Math.Round(x,5)).ToArray();
    }

    private sealed class Optics
    {
        private readonly List<double> level=[],sd=[],edge=[],clip=[];
        // Same grid spacing and channel order as the field report. These
        // values use aligned gray instead of the locator's rounded preview.
        internal void Read(ReadOnlySpan<float> eye)
        {
            double sum=0,squares=0,diff=0,clipped=0;
            for (int y=1;y<Height;y+=2)
            for (int x=1;x<Width;x+=2)
            {
                int i=y*Width+x;
                double a=eye[i];
                sum+=a; squares+=a*a;
                if (x>1) diff+=Math.Abs(a-eye[i-2]);
                if (a is <=5 or >=250) clipped++;
            }
            const int n=Size/4;
            level.Add(sum/n);
            sd.Add(Math.Sqrt(Math.Max(0,squares/n-sum/n*(sum/n))));
            edge.Add(diff/(n-Height/2));
            clip.Add(clipped/n);
        }
        internal object Summary()=>new{level=Range(level),sd=Range(sd),edge=Range(edge),clip=Range(clip)};
    }

    internal string Summary()
    {
        Require(verified==frames && gaps.Count==frames-24 && results.All(x=>
            x.Select(t=>t.Cue).SequenceEqual(Prompt.Plan()) && x.Sum(t=>t.Frames)==frames));
        var baseline=results[0];
        var scores=results.Select((row,index)=>new {
            name=challenges[index].Test.Name, changed=changed[index],
            lost=baseline.Zip(row).Count(p=>p.First.Exact && !p.Second.Exact),
            gained=baseline.Zip(row).Count(p=>!p.First.Exact && p.Second.Exact),
            stats=SegmentScore.Totals(row)
        }).ToArray();
        Require(scores.Select(s=>s.name).Distinct().Count()==scores.Length);
        var variants=scores.Skip(1).ToArray();
        int total=baseline.Count(s=>s.Exact);
        string[] labels=SegmentScore.Columns.Split(' ');
        int Value(int[] stats,string field)=>stats[Array.IndexOf(labels,field)];
        Require(scores.All(s=>s.stats.Length==labels.Length && total-s.lost+s.gained==Value(s.stats,"exact")) &&
            holds.Count==6);
        var ranked=variants.OrderByDescending(s=>s.lost).ThenBy(s=>Value(s.stats,"l")+Value(s.stats,"r"));
        return JsonSerializer.Serialize(new {
            frames,verified,conditions=scores.Length,controlError=maxControlDelta,
            gap=Range(gaps),eyes=eyes.Select(e=>e.Summary()),
            unequal=unequal.Select(e=>e.Summary()), holds,
            mostLost=ranked.Take(5).Select(s=>s.name),
            allRest=variants.Where(s=>Value(s.stats,"rest")==frames).Select(s=>s.name),
            fewestStarts=variants.Min(s=>Value(s.stats,"starts")),
            columns=SegmentScore.Columns,
            rounds=baseline.GroupBy(r=>r.Cue.Pass).Select(g=>SegmentScore.Totals(g.ToList())),
            original=baseline.Select(s=>new {cue=s.Cue.Cue.ToString(),s.Starts,s.Outside,s.Lit,s.Denied}),
            scores
        }).Replace(@"\u002B","+");
    }
}

// Same central projection as the 13.2 diagnostic. Here the reference comes
// from the lead-in of each hold, so magnitudes are only roughly comparable.
internal static class HoldProfile
{
    private static readonly byte[] Map=CreateMap();
    private static byte[] CreateMap()
    {
        var bytes=new byte[Size];
        new Random(731).NextBytes(bytes);
        return bytes;
    }
    internal static object Measure(Prompt prompt,EyeFrame[] rows,LampStep[] steps)
    {
        var pair=new float[Pair];
        var center=new double[128];
        var delta=new double[64];
        List<double>[] movement=[[],[]];
        int reference=0,frames=0,top=0,rest=0;
        double peak=0;
        int side=prompt.Cue==Cue.HoldLeft?0:1;
        try
        {
            for (int i=0;i<rows.Length;i++)
            {
                long us=rows[i].RelativeUs;
                bool lead=us<Prompt.LeadMs*1000L;
                if (!lead && !SegmentScore.Inside(us)) continue;
                if (!lead)
                {
                    var s=steps[i];
                    frames++;
                    double score=side==0?s.Left:s.Right;
                    if (score>Math.Max(s.Rest,side==0?s.Right:s.Left)) top++;
                    peak=Math.Max(peak,score);
                    if (s.Phase==0) rest++;
                    if (us<Prompt.LeadMs*1000L+180000 || reference<8) continue;
                }
                rows[i].ToNetwork(pair);
                for (int e=0;e<2;e++)
                {
                    Array.Clear(delta);
                    for (int y=13;y<51;y++)
                    for (int x=17;x<111;x++)
                    {
                        int j=y*Width+x;
                        byte h=Map[j];
                        delta[h&63]+=((h&64)==0?1:-1)*pair[e*Size+j];
                    }
                    double ss=0;
                    for (int j=0;j<64;j++)
                    {
                        int slot=e*64+j;
                        double d=delta[j]-center[slot];
                        if (lead) center[slot]+=d/(reference+1);
                        ss+=d*d;
                    }
                    if (!lead) movement[e].Add(Math.Sqrt(ss/(38*94)));
                }
                if (lead) reference++;
            }
            return new {side,frames,top,rest,peak=Math.Round(peak,7),
                move=movement.Select(x=>x.Count>0?Comparison.Range(x)[2..4]:Array.Empty<double>()).ToArray()};
        }
        finally { Array.Clear(center); Array.Clear(delta); Array.Clear(pair); }
    }
}

// Cues only reach the scoring code AFTER prediction. No frame is assumed
// to be a labeled closure. Exact sequence and per-side event totals differ.
internal sealed record SegmentScore(Prompt Cue,string Starts,int Outside,int Lit,int Denied,
    int Frames,int Rest,int Active,int ActiveRest,int TopLeft,int TopRight,int Strong,
    bool Interrupted,bool NoRest,bool Short)
{
    internal static string Expected(Cue cue)=>cue switch {
        Tcn.Cue.Watch or Tcn.Cue.Blink=>"", Tcn.Cue.HoldLeft=>"L", Tcn.Cue.HoldRight=>"R", _=>cue.ToString()
    };
    internal bool Exact=>Outside==0 && Starts==Expected(Cue.Cue);
    internal static bool Inside(long us)=>us>=Prompt.LeadMs*1000L && us<(Prompt.LeadMs+Prompt.ActionMs)*1000L;

    internal static SegmentScore Measure(Prompt prompt, EyeFrame[] rows, LampStep[] steps, int denied)
    {
        string starts="";
        int outside=0,lit=0,longest=0,rest=0,action=0,activeRest=0,left=0,right=0,strong=0;
        int last=Array.FindLastIndex(steps,x=>x.Start!=0);
        bool hold=prompt.Cue is Tcn.Cue.HoldLeft or Tcn.Cue.HoldRight;
        var target=prompt.Cue==Tcn.Cue.HoldLeft?Phase.Left:Phase.Right;
        bool recovered=false,dark=false,interrupted=false;
        int run=0;
        for (int i=0;i<steps.Length;i++)
        {
            var s=steps[i];
            bool inside=Inside(rows[i].RelativeUs);
            if (s.Start!=0)
            {
                if (!inside) outside++;
                else starts+=s.Start==(int)Intent.Left?'L':'R';
            }
            if (s.Phase==(int)Phase.Rest) rest++;
            if (inside && Expected(prompt.Cue).Length>0)
            {
                action++;
                if (s.Phase==(int)Phase.Rest) activeRest++;
                if (s.Left>Math.Max(s.Rest,s.Right)) left++;
                if (s.Right>Math.Max(s.Rest,s.Left)) right++;
                if ((Phase)s.Phase is Phase.Left or Phase.Right) strong++;
            }
            longest=Math.Max(longest,lit=s.Light==0?0:lit+1);
            if (last<0 || i<=last) continue;
            if (s.Phase==0 && steps[i-1].Phase==0) recovered=true;
            if (!hold) continue;
            if (s.Light==0) dark=true;
            run=dark && s.Phase==(int)target?run+1:0;
            if (run>=3) interrupted=true;
        }
        return new(prompt,starts,outside,longest,denied,steps.Length,rest,action,activeRest,left,right,strong,
            interrupted,last>=0 && (!recovered || steps[^1].Light!=0),hold && last>=0 && longest<3);
    }

    internal const string Columns="l r devL devR regL regR exact devExact regExact hold twice switch watch blink wrong unclear extra repeat outside interrupt short stuck denied rest active activeRest topL topR strong starts silent";
    internal static int[] Totals(List<SegmentScore> parts)
    {
        var a=new Assessment();
        var b=new Assessment();
        foreach (var t in parts) (t.Cue.Check?b:a).Add(t.Cue.Cue,t.Starts,t.Outside);
        var d=a.Report(default,[]);
        var r=b.Report(default,[]);
        var xs=new[]{d,r};
        int Exact(Tcn.Cue first,Tcn.Cue second)=>parts.Count(t=>t.Exact && (t.Cue.Cue==first || t.Cue.Cue==second));
        int Count(Tcn.Cue cue)=>parts.Where(t=>t.Cue.Cue==cue).Sum(t=>t.Starts.Length+t.Outside);
        return [
            d.Left.Correct+r.Left.Correct,d.Right.Correct+r.Right.Correct,
            d.Left.Correct,d.Right.Correct,r.Left.Correct,r.Right.Correct,
            parts.Count(t=>t.Exact),parts.Count(t=>!t.Cue.Check && t.Exact),parts.Count(t=>t.Cue.Check && t.Exact),
            Exact(Tcn.Cue.HoldLeft,Tcn.Cue.HoldRight),Exact(Tcn.Cue.LL,Tcn.Cue.RR),Exact(Tcn.Cue.LR,Tcn.Cue.RL),
            Count(Tcn.Cue.Watch), Count(Tcn.Cue.Blink),xs.Sum(s=>s.Left.WrongSide+s.Right.WrongSide),
            xs.Sum(s=>s.Left.Unclear+s.Right.Unclear),xs.Sum(s=>s.Unexpected),xs.Sum(s=>s.Repeated),
            parts.Sum(t=>t.Outside),parts.Count(t=>t.Interrupted),parts.Count(t=>t.Short),parts.Count(t=>t.NoRest),
            parts.Sum(t=>t.Denied),parts.Sum(t=>t.Rest),parts.Sum(t=>t.Active),parts.Sum(t=>t.ActiveRest),
            parts.Sum(t=>t.TopLeft),parts.Sum(t=>t.TopRight),parts.Sum(t=>t.Strong),
            parts.Sum(t=>t.Starts.Length+t.Outside),parts.Count(t=>t.Active>0 && t.Active==t.ActiveRest)
        ];
    }
}
