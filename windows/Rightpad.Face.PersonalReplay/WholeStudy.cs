using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// Local, pooled descriptions only. Never print a session, id, sample, timestamp,
// individual response or curve. No search for the best peak or best classifier.
internal static class WholeStudy
{
    internal sealed record Block(int Session,Side Group,EyeCurves Data)
    {
        internal long Start=>Data.Window.Start;
        internal long End=>Data.Window.End;
        internal long Gate=>Data.Begin+T(3000);
        internal bool Ready=>Data.Reviewed.Scan.Rest!=null;
        internal WindowMeasure Read(long width)=>new(Data,Start,Start+width);
    }
    private sealed record Slice(Block Source,WindowMeasure Data);
    internal sealed record Population(Block[] Active,Block[] Quiet,int Unconfirmed,int Skipped,int Damaged)
    {
        internal static Population Collect(PersonalTrial[] trials)
        {
            if(trials.Length!=3 || trials.Any(t=>t.Fixture!=trials[0].Fixture) ||
                trials.Where((t,i)=>t.Skipped==null || (t.Bounds!=null)!=(i==2)).Any())
                throw new InvalidDataException("Need two fixed and one adaptive trial");
            List<Block> active=[],quiet=[];
            int unknown=0,skipped=0,damaged=0;
            for(int k=0;k<trials.Length;k++)
            {
                var trial=trials[k];
                var run=CurveRun.Read(trial);
                for(int i=0;i<8;i++)
                {
                    if((trial.Skipped!.Value&(1<<i))!=0) { skipped++;continue; }
                    if(!run.Result.Included(i)) { damaged++;continue; }
                    var b=run.Blocks.Single(b=>b.Slot==i);
                    if(b.Window.Prompt==Side.None) quiet.Add(new(k,Side.None,b));
                    else if(k!=0 && run.Answer==Review.Followed) active.Add(new(k,b.Window.Prompt,b));
                    else unknown++;
                }
            }
            if(active.Count+quiet.Count+unknown+skipped+damaged!=24) throw new InvalidDataException("Block count");
            return new(active.ToArray(),quiet.ToArray(),unknown,skipped,damaged);
        }
    }

    // Scope labels are used for these comparisons only. Coverage is checked
    // separately per measure, including optional channels and the motion pair.
    private static bool Usable(WindowMeasure w,Measure m)=>w.Coverage(m)>=.70;
    private static bool Match(WindowMeasure x,WindowMeasure y,Measure m)=>
        x.Duration==y.Duration && Usable(x,m) && Usable(y,m) && Math.Abs(x.Coverage(m)-y.Coverage(m))<=.10;

    private static string Contrast(Slice[] active,Slice[] quiet,Slice[] opposite,int eye,Measure m,
        Slice[] challenge,bool absolute=false)
    {
        double Value(Slice s)=>s.Data.Value(m,eye)-(absolute?0:s.Data.Value(m,1-eye));
        var used=active.Where(a=>Usable(a.Data,m)).ToArray();
        int n=used.Length;
        int positive=used.Count(a=>Value(a)>0);
        // Require both sessions with known directions, not a majority over pooled frames.
        bool repeated=used.Select(s=>s.Source.Session).Distinct().Count()==2 &&
            used.GroupBy(s=>s.Source.Session).All(g=>g.Average(Value)>0);
        string Exceeds(Slice[] others,int relationship,bool scheduled=false)
        {
            int wins=0,paired=0;
            foreach(var a in used)
            {
                var controls=others.Where(q=>(!scheduled || q.Source.Data.Slot>=2) && Match(a.Data,q.Data,m) && (relationship==0 ||
                    (a.Source.Session==q.Source.Session)==(relationship==1))).ToArray();
                if(controls.Length==0) continue;
                paired++;
                if(controls.All(c=>Value(a)>Value(c))) wins++;
            }
            return $"{wins}/{paired}";
        }
        return $"{m}{(absolute?"Abs":"")}={positive}/{n},{(repeated?"+":"-")},"+
            $"{Exceeds(quiet,1)},{Exceeds(quiet,2)},{Exceeds(quiet,0)},{Exceeds(opposite,0)},{Exceeds(challenge,0)}"+
            (Core.Contains(m)?$",{Exceeds(quiet,1,true)}":"");
    }

    private static readonly Measure[] Core=[Measure.Joint,Measure.Above,Measure.Longest,Measure.Lead];
    private static readonly Measure[] Support=Enum.GetValues<Measure>().Except(Core).ToArray();

    // Include every matched control. The sliding comparison is a separate
    // challenge over all post-reference time, not a set of independent examples.
    private static IEnumerable<Slice> Rolling(Block q,long width)
    {
        foreach(var t in q.Data.Ticks)
            if(t.At>=q.Gate && t.At+width<=q.End)
                yield return new(q,new(q.Data,t.At,t.At+width));
    }
    private static IEnumerable<Slice> Starts(Block b,long begin)
    {
        foreach(var t in WindowMeasure.Starts(b.Data,begin))
            if(t+T(180)<=b.End) yield return new(b,new(b.Data,t,t+T(180)));
    }

    private static IEnumerable<string> Compare(string name,Slice[] actions,Slice[] quiet,Slice[] challenge,bool more)
    {
        foreach(int eye in new[]{0,1})
        {
            var side=eye==0?Side.Left:Side.Right;
            var group=actions.Where(x=>x.Source.Group==side).ToArray();
            var other=actions.Where(x=>x.Source.Group!=side).ToArray();
            string Result(Measure m)=>Contrast(group,quiet,other,eye,m,challenge);
            yield return $"{name} {side} n={group.Length} "+string.Join(" ",Core.Select(Result))+" "+
                Contrast(group,quiet,other,eye,Measure.Above,challenge,true);
            if(more) yield return $"{name} {side} support "+string.Join(" ",Support.Select(Result));
        }
    }

    private static string Shapes(string name,IEnumerable<Block> group)
    {
        var available=group.Where(b=>b.Ready).ToArray();
        var full=available.Select(b=>b.Read(b.End-b.Start)).ToArray();
        int both=full.Count(x=>x.Together>0);
        int repeated=available.Count(b=>b.Data.Reviewed.Overlap.Any(s=>s.Kind==Shape.Reclosed));
        int many=available.Count(b=>b.Data.Reviewed.Overlap.Count(s=>s.Kind is not (Shape.Initial or Shape.Cut))>1);
        int complex=available.Count(b=>b.Data.Reviewed.Overlap.Any(s=>s.Settled==long.MaxValue ||
            s.Kind is Shape.Cut or Shape.Unsettled or Shape.Initial));
        var starts=available.SelectMany(b=>WindowMeasure.Starts(b.Data,b.Start)).Count();
        string row(int i)=>available.Count(b=>b.Data.InWindow(i).Any()).ToString();
        return $"{name} ready={available.Length}/{group.Count()} commonHigh={both} multiple={many} "+
            $"reclosed={repeated} incomplete={complex} starts={starts} anyOldReports={row(0)}/{row(1)}/{row(2)}";
    }

    internal static string[] Describe(PersonalTrial[] trials)
    {
        var p=Population.Collect(trials);
        var a=p.Active.Where(b=>b.Ready).ToArray();
        var q=p.Quiet.Where(b=>b.Ready).ToArray();
        var natural=q.Select(b=>new WindowMeasure(b.Data,b.Data.Begin,b.End)).ToArray();
        var available=q.Select(b=>new WindowMeasure(b.Data,b.Gate,b.End)).ToArray();
        string Exposure(WindowMeasure[] windows)=>$"{Ms(windows.Sum(w=>w.Covered(Measure.Joint))):F0}/"+
            $"{Ms(windows.Sum(w=>w.Duration)):F0}";
        List<string> lines=[
            $"pooled left={p.Active.Count(b=>b.Group==Side.Left)} right={p.Active.Count(b=>b.Group==Side.Right)} "+
            $"quietInitial={p.Quiet.Count(b=>b.Data.Slot<2)} quietScheduled={p.Quiet.Count(b=>b.Data.Slot>=2)} "+
            $"uncertain={p.Unconfirmed} skipped={p.Skipped} damaged={p.Damaged}",
            Shapes("active",p.Active),Shapes("natural",p.Quiet),
            $"controlMs rawDuration={Ms(p.Quiet.Sum(b=>b.End-b.Data.Begin)):F0} withRest={Exposure(natural)} "+
            $"afterReference={Exposure(available)} anyJointAfterRef={Ms(available.Sum(w=>w.Together)):F0} "+
            $"allOldReports={string.Join("/",Enumerable.Range(0,3).Select(i=>p.Quiet.Sum(b=>b.Data.Edges(i).Count())))}",
            "formats: positive/usable,bothMeansPositive,strictlyAboveAll/paired sameRun,otherRun,allNatural,opposite,rolling[,sameScheduled]"
        ];
        foreach(int ms in new[]{800,1500,2500,0})
        {
            // Full post-cue spans can have few or no equal-length controls.
            // Never pad, stretch or convert a missing comparison into a win.
            var actions=a.Select(b=>new Slice(b,b.Read(ms==0?b.End-b.Start:T(ms)))).ToArray();
            var widths=actions.Select(s=>s.Data.Duration).Distinct().ToArray();
            var controls=widths.SelectMany(w=>q.Where(b=>b.End-b.Start>=w).Select(b=>new Slice(b,b.Read(w)))).ToArray();
            var challenge=widths.SelectMany(w=>q.SelectMany(b=>Rolling(b,w))).ToArray();
            lines.AddRange(Compare(ms==0?"full":$"cue{ms}",actions,controls,challenge,ms is 800 or 2500));
        }
        var early=a.SelectMany(b=>Starts(b,b.Start)).ToArray();
        var control=q.SelectMany(b=>Starts(b,b.Start)).ToArray();
        var every=q.SelectMany(b=>Starts(b,b.Gate)).ToArray();
        lines.Add($"allStarts180 active={early.Length} natural={control.Length} afterReference={every.Length}");
        lines.AddRange(Compare("rise180",early,control,every,true));
        return lines.ToArray();
    }
}
