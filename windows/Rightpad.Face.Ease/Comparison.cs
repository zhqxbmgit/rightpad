using Rightpad.Face.PersonalFit;

namespace Rightpad.Face.Ease;

// Only the scorer knows the prompts. Neither training nor model selection
// receives the last eight clips, their scores or the saved check.
internal sealed class Score
{
    internal readonly Trace[] Rows;
    internal readonly Review Report;
    internal readonly int NoRest,ShortHold,Interrupted;
    internal int Hits=>Report.Left.Correct+Report.Right.Correct;
    internal int Exact=>Rows.Count(t=>t.Exact);
    internal int Unsafe=>Report.Unexpected+Report.Repeated+Report.Left.WrongSide+
        Report.Right.WrongSide+NoRest+Interrupted;
    internal int Controls=>Rows.Where(t=>t.Prompt.Cue is Cue.Watch or Cue.Blink)
        .Sum(t=>t.Starts.Length+t.Outside);

    internal Score(Trace[] rows,Guid session=default,Guid version=default)
    {
        Rows=rows;
        var tally=new Assessment();
        foreach(var t in rows)
        {
            tally.Add(t.Prompt.Cue,t.Actions,t.Outside);
            if(!t.Steps.Any(x=>x.Output.Start!=Intent.None))continue;
            int last=Array.FindLastIndex(t.Steps,s=>s.Output.Start!=Intent.None);
            if(t.Steps[^1].Output.Light!=Intent.None ||
                !Enumerable.Range(last+1,t.Steps.Length-last-1).Any(i=>
                    t.Steps[i-1].Phase==Phase.Rest && t.Steps[i].Phase==Phase.Rest))NoRest++;
            if(t.Prompt.Cue is not (Cue.HoldLeft or Cue.HoldRight))continue;
            // A second start is already counted by the archive. A separate
            // strong patch after the light goes dark is an interruption risk,
            // even if anti-repeat suppresses the second start.
            if(t.Lit<3)ShortHold++;
            var action=t.Prompt.Cue==Cue.HoldLeft?Phase.Left:Phase.Right;
            bool dark=false;
            int run=0;
            foreach(var s in t.Steps.Skip(last+1))
            {
                if(s.Output.Light==Intent.None)dark=true;
                run=dark && s.Phase==action?run+1:0;
                if(run==3){Interrupted++;break;}
            }
        }
        Report=tally.Report(version,rows.Where(x=>x.Prompt.Check).Select(x=>
            new CheckClip(session,x.Prompt.Group,Partition.Independent)).ToArray());
    }

    internal bool Matches(Review saved)=>saved.Version==Report.Version && saved.Family==Family.Tcn &&
        saved.Checked.SequenceEqual(Report.Checked) && saved.Left==Report.Left && saved.Right==Report.Right &&
        saved.Unexpected==Report.Unexpected && saved.Repeated==Report.Repeated && saved.BrokenHolds==Report.BrokenHolds;

    internal bool BetterThan(Score old)
    {
        Require(Rows.Select(x=>x.Prompt).SequenceEqual(old.Rows.Select(x=>x.Prompt)));
        Require(Rows.Zip(old.Rows).All(p=>p.First.Steps.Select(x=>x.Us).SequenceEqual(p.Second.Steps.Select(x=>x.Us))));
        var a=Report;var b=old.Report;
        return Unsafe==0 && ShortHold==0 && a.Left.Unclear+a.Right.Unclear==0 &&
            a.Left.Correct>=b.Left.Correct && a.Right.Correct>=b.Right.Correct &&
            Hits>old.Hits && Exact>old.Exact && Hits*10>=9*(a.Left.Prompts+a.Right.Prompts) &&
            Rows.Zip(old.Rows).All(p=>!p.Second.Exact || p.First.Exact);
    }
    internal void Show(string title)
    {
        static string Side(SideResults x)=>$"{x.Correct}/{x.Prompts} missed={x.Missed} wrong={x.WrongSide} unclear={x.Unclear}";
        var holds=Rows.Where(t=>t.Prompt.Cue is Cue.HoldLeft or Cue.HoldRight)
            .Select(t=>$"{t.Prompt.Cue}={t.Lit}");
        Console.WriteLine($"{title} exact={Exact}/{Rows.Length} L={Side(Report.Left)} R={Side(Report.Right)} " +
            $"control={Controls} outside={Rows.Sum(t=>t.Outside)} extra={Report.Unexpected} repeat={Report.Repeated} " +
            $"hold-restart={Report.BrokenHolds} hold-interrupt={Interrupted} no-rest={NoRest} short={ShortHold} lit-frames={string.Join(',',holds)}");
    }
}

internal static class Comparison
{
    private sealed record Entry(string Recipe,Score Normal,int Unsafe,int StressExact);
    private static Entry? Choose(Score baseline,List<Entry> choices)=>
        choices.Where(x=>x.Unsafe==0 && x.Normal.BetterThan(baseline))
            .OrderByDescending(x=>x.Normal.Exact).ThenByDescending(x=>x.Normal.Hits)
            .ThenByDescending(x=>x.StressExact).FirstOrDefault();

    internal static void Test(List<Clip> clips,Neural net,Trace[] test)
    {
        var n=Phase.Rest;var l=Phase.Left;var r=Phase.Right;
        Trace Hold(params Phase[] states)=>Replay.Fixture(Cue.HoldLeft,states);
        var missed=Hold(n,n,n,n,n,n,n,n,n,n,n,n);
        var hit=Hold(n,n,l,l,l,l,l,n,n,n,n,n);
        var wrong=Hold(n,n,r,r,r,r,r,n,n,n,n,n);
        var repeat=Hold(n,n,l,l,l,n,n,l,l,l,n,n);
        var broken=Hold(n,n,l,l,l,Phase.Uncertain,l,l,l,n,n,n);
        var blink=Replay.Fixture(Cue.Blink,n,n,l,l,l,n,n);
        Require(new Score([blink]).Controls==1 && new Score([wrong]).Report.Left.WrongSide==1);
        Require(new Score([repeat]).Report.BrokenHolds==1 && new Score([broken]).Interrupted==1);
        Require(new Score([Hold(n,n,l,l,l,l,l)]).NoRest==1);
        Require(new Score([Replay.Fixture(Cue.LR,n,n,r,r,r,n,n)]).Report.Left.Unclear==1);
        var baseline=new Score([missed]);
        var good=new Entry("OK",new Score([hit]),0,2);
        var bad=new Entry("BAD",new Score([wrong]),0,2);
        Require(Choose(baseline,[bad,good])==good && Choose(baseline,[bad,good with{Unsafe=1}])==null &&
            Choose(good.Normal,[good])==null && Choose(baseline,[good with{Normal=new Score([repeat])}])==null);
        var report=new Score(test,Guid.NewGuid(),Guid.NewGuid());
        Require(report.Matches(report.Report) && !report.Matches(report.Report with{Unexpected=1}) &&
            !report.Matches(report.Report with{Version=Guid.NewGuid()}) &&
            !report.Matches(report.Report with{Checked=report.Report.Checked.Reverse().ToArray()}));
        var stress=Offset(net,clips.Take(1).ToList(),-1);
        Require(stress.Single().Prompt==clips[0].Prompt && net.Empty);
        var again=Replay.Run(net,clips.Skip(16).ToList());
        Require(again.Zip(test).All(p=>p.First.Steps.SequenceEqual(p.Second.Steps)));
        Console.WriteLine("PASS no regression, blink, wrong, repeated, interrupted, mixed ambiguity, stuck, abstention, archive binding, offset isolation");
    }

    // Fixed per clip, replicated boundaries, no mixing or swapping of eyes.
    // Development-only sensitivity screen, not a separate day of evaluation.
    private static Trace[] Offset(IRecognizer net,List<Clip> clips,int d)
    {
        Require(d is -1 or 1 && clips.All(c=>!c.Prompt.Check));
        var traces=new List<Trace>();
        int w=EyeCrop.Width,h=EyeCrop.Height;
        var offsets=new int[EyeCrop.Pair];
        for(int j=0;j<offsets.Length;j++)
        {
            int b=j/EyeCrop.Size*EyeCrop.Size;
            offsets[j]=b+w*Math.Clamp((j-b)/w+d,0,h-1)+Math.Clamp(j%w+2*d,0,w-1);
        }
        foreach(var c in clips)
        {
            using var shifted=new Clip(c.Prompt);
            foreach(var f in c.Rows)
            {
                var x=new float[offsets.Length];
                for(int j=0;j<x.Length;j++)x[j]=f.Pixels[offsets[j]];
                shifted.Rows.Add(new(f.Us,x,default,default));
            }
            traces.Add(Replay.Run(net,[shifted]).Single());
        }
        return traces.ToArray();
    }

    private static void Timing(Score a,Score b)
    {
        var pairs=a.Rows.Zip(b.Rows).Where(x=>x.First.Exact && x.Second.Exact)
            .SelectMany(p=>p.First.Starts.Zip(p.Second.Starts)).ToArray();
        var diff=pairs.Select(p=>(p.First.Us-p.Second.Us)/1000.0).Order().ToArray();
        if(diff.Length==0)return;
        Console.WriteLine($"common exact cues, events={diff.Length} earlier={diff.Count(x=>x>0)} later={diff.Count(x=>x<0)} "+
            $"median gain ms={(diff[(diff.Length-1)/2]+diff[diff.Length/2])/2:F1}");
    }

    private static void ExplainOffset(Score result,int direction)
    {
        foreach(var t in result.Rows)
        {
            var one=new Score([t]);
            if(t.Exact && one.Unsafe==0 && one.ShortHold==0)continue;
            Console.WriteLine($"offset={direction} cue={t.Prompt.Cue} starts=[{t.Actions}] " +
                $"outside={t.Outside} interrupted={one.Interrupted} no-rest={one.NoRest} " +
                $"short={one.ShortHold} last-lit={t.Steps[^1].Output.Light!=Intent.None}");
        }
    }

    private static void CheckHeld(Lesson lesson,Trial winner,string name)
    {
        // One locked candidate, exact timestamps, no selection on this pass.
        lesson.Load(true);
        var clips=lesson.Held;
        var current=new Score(Replay.Current(lesson,clips),lesson.Info.Id,lesson.Version);
        var previous=lesson.Store.ReadReview(lesson.Store.Reviews().Single());
        Require(current.Matches(previous),"Archived check mismatch");
        var revised=new Score(Replay.Run(winner.Model.Cpu,clips),lesson.Info.Id);
        current.Show("CHECK current");
        revised.Show("CHECK "+name);
        Console.WriteLine($"archive-equivalent=true held-frames={clips.Sum(c=>c.Rows.Count)}");
        foreach(var (s,t) in current.Rows.Zip(revised.Rows))
            Console.WriteLine($"{s.Prompt.Cue} [{s.Actions}]->[{t.Actions}]");
        Console.WriteLine(revised.BetterThan(current)?"TRIAL_ONLY "+name:"ABSTAIN check");
    }

    internal static void Run(Lesson lesson,Trace[] current,bool final)
    {
        var data=lesson.Development;
        var baseline=new Score(current);
        baseline.Show("DEV current");
        var entries=new List<Entry>();
        Trial? best=null;
        try
        {
            foreach(string name in new[]{"paired","onset","quiet"})
            {
                Require(lesson.Held.Count==0);
                var trial=Coach.Train(data,name);
                if(trial==null)continue;
                try
                {
                    var cpu=trial.Model.Cpu;
                    var raw=new Score(Replay.Run(cpu,data));
                    raw.Show("DEV "+name);
                    var a=new Score(Offset(cpu,data,1));var b=new Score(Offset(cpu,data,-1));
                    int risk=a.Unsafe+b.Unsafe, exact=a.Exact+b.Exact;
                    Console.WriteLine($"DEV offset exact={exact}/{2*data.Count} risk={risk} controls={a.Controls+b.Controls}");
                    ExplainOffset(a,1);
                    ExplainOffset(b,-1);
                    var entry=new Entry(name,raw,risk,exact);
                    entries.Add(entry);
                    if(Choose(baseline,entries)==entry)
                    {
                        best?.Dispose();
                        best=trial;
                        trial=null;
                    }
                }
                finally {trial?.Dispose();}
            }
            var chosen=Choose(baseline,entries);
            if(chosen==null){Console.WriteLine("ABSTAIN development");return;}
            Console.WriteLine("LOCKED "+chosen.Recipe);
            Timing(entries[0].Normal,chosen.Normal);
            if(!final)return;
            CheckHeld(lesson,best??throw new InvalidDataException(),chosen.Recipe);
        }
        finally {best?.Dispose();}
    }
}
