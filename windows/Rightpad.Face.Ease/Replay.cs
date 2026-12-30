using Rightpad.Face.PersonalFit;

namespace Rightpad.Face.Ease;

internal readonly record struct Step(long Us,Phase Phase,Decision Output)
{
    internal bool Inside=>Us>=Prompt.LeadMs*1000L && Us<(Prompt.LeadMs+Prompt.ActionMs)*1000L;
    internal char Side=>Output.Start switch {Intent.Left=>'L',Intent.Right=>'R',_=>'-'};
}

internal sealed record Trace(Prompt Prompt, Step[] Steps,Cycle State)
{
    internal static string Expected(Cue cue)=>cue switch
    {
        Cue.Watch or Cue.Blink=>"",Cue.HoldLeft=>"L",Cue.HoldRight=>"R",_=>cue.ToString()
    };
    internal Step[] Starts=>Steps.Where(s=>s.Output.Start!=Intent.None && s.Inside).ToArray();
    internal int Outside=>Steps.Count(s=>s.Output.Start!=Intent.None && !s.Inside);
    internal string Actions=>new(Starts.Select(s=>s.Side).ToArray());
    internal bool Exact=>Outside==0 && Actions==Expected(Prompt.Cue);
    internal int Longest(Func<Step,bool> test)
    {
        int result=0,run=0;
        foreach(var s in Steps)result=Math.Max(result,run=test(s)?run+1:0);
        return result;
    }
    internal int Lit=>Longest(s=>s.Output.Light!=Intent.None);
}

internal static class Replay
{
    private sealed class Reader(CpuReplay.TcnStream network) : IRecognizer
    {
        public bool Empty=>network.Empty;
        public void Reset()=>network.Reset();
        public Prediction Predict(ReadOnlySpan<float> pair,long at)
        {
            var p=network.Observe(pair,at);
            return new(new(p.None,p.Left,p.Right,p.Relax),(Phase)p.Phase);
        }
    }
    internal static Trace[] Current(Lesson lesson,List<Clip> clips)
    {
        using var viewer=lesson.Store.OpenCurrent(Family.Tcn);
        using var network=lesson.Store.OpenTcnStream();
        Require(viewer.Info.Id==lesson.Version && network.Info.Id==lesson.Version &&
            network.Info.PayloadSha256==viewer.Info.PayloadSha256);
        return Run(new Reader(network),clips,viewer);
    }
    internal static Trace[] Run(IRecognizer model,List<Clip> clips,CpuReplay? viewer=null)
    {
        var result=new List<Trace>();
        foreach(var c in clips)
        {
            model.Reset();
            viewer?.Reset();
            Require(model.Empty);
            var state=new Cycle();
            var steps=new List<Step>();
            long previous=0;
            foreach(var row in c.Rows)
            {
                Require(row.Us>previous && row.Us-previous<Ticket.Deadline);
                previous=row.Us;
                var p=model.Predict(row.Pixels,row.Us);
                var d=state.Receive(row.Us,p.Phase);
                if(viewer!=null)
                {
                    var b=p.Baseline;
                    Require(viewer.Replay(row.Pixels,row.Us)==new LampStep((int)d.Light,(int)d.Start,
                        (int)p.Phase,b.None,b.Left,b.Right,b.Relax));
                }
                steps.Add(new(row.Us,p.Phase,d));
            }
            Require(previous<Prompt.SpanMs*1000L && Prompt.SpanMs*1000L-previous<Ticket.Deadline);
            result.Add(new(c.Prompt,steps.ToArray(),state));
        }
        model.Reset();
        Require(model.Empty);
        return result.ToArray();
    }
    internal static string Range(IEnumerable<double> values)
    {
        var x=values.Order().ToArray();
        return x.Length==0?"-":string.Join("/",new[]{.1,.5,.9}.Select(p=>x[(int)((x.Length-1)*p)].ToString("F2")));
    }
    internal static void Diagnose(List<Clip> clips,Trace[] traces)
    {
        var data=clips.SelectMany(c=>c.Rows).ToArray();
        var dt=clips.SelectMany(c=>c.Rows.Zip(c.Rows.Skip(1),(a,b)=>(b.Us-a.Us)/1000.0)).ToArray();
        Console.WriteLine($"frames={data.Length} dt-ms p10/50/90={Range(dt)} max={dt.Max():F1} gaps={dt.Count(a=>a>=100)} parity=all");
        foreach(bool left in new[]{true,false})
        {
            var eyes=data.Select(f=>left?f.Left:f.Right).ToArray();
            Console.WriteLine($"{(left?'L':'R')} intensity={Range(eyes.Select(x=>x.Mean))} sd={Range(eyes.Select(x=>x.Deviation))} edge={Range(eyes.Select(x=>x.Edge))} clip%={Range(eyes.Select(x=>100*x.Clipping))}");
        }
        Console.WriteLine("group cue starts(ms from cue) outside longest-light(frames) L/R longest-evidence L/R block moving uncertain rest rearm denied");
        foreach(var t in traces)
        {
            var st=t.State;
            var inside=t.Steps.Where(x=>x.Inside).ToArray();
            var count=Enum.GetValues<Phase>().Select(p=>inside.Count(x=>x.Phase==p)).ToArray();
            var miss=string.Join(",",Enum.GetValues<Reason>().Where(x=>st.Denied[(int)x]>0).Select(x=>$"{x}={st.Denied[(int)x]}"));
            var times=string.Join(",",t.Starts.Select(x=>$"{x.Side}{x.Us/1000-Prompt.LeadMs}"));
            Console.WriteLine($"{t.Prompt.Group} {t.Prompt.Cue} [{times}] {t.Outside} {t.Lit} {count[1]}/{count[2]} {t.Longest(x=>x.Inside && x.Phase==Phase.Left)}/{t.Longest(x=>x.Inside && x.Phase==Phase.Right)} {count[3]} {count[6]} {count[7]} {count[0]} {st.ByReturn} {miss}");
            if(t.Prompt.Cue is Cue.HoldLeft or Cue.HoldRight)
            {
                int a=0;
                var phases=new List<string>();
                for(int b=1;b<=inside.Length;b++)
                {
                    if(b<inside.Length && inside[a].Phase==inside[b].Phase)continue;
                    phases.Add($"{inside[a].Phase}:{inside[a].Us/1000-Prompt.LeadMs}x{b-a}");
                    a=b;
                }
                Console.WriteLine(string.Join(' ',phases));
            }
        }
    }

    internal static Trace Fixture(Cue cue,params Phase[] sequence)
    {
        var state=new Cycle();
        var steps=sequence.Select((p,i)=>{
            long at=600000L+i*33000L;
            return new Step(at,p,state.Receive(at,p));
        }).ToArray();
        return new(new Prompt(0,0,cue,false),steps,state);
    }
    internal static void Test()
    {
        var plan=Recorder.Plan;
        Require(plan.Length==24 && plan.Select((p,i)=>p.Group==i && p.Check==(i>=16)).All(x=>x));
        foreach(var g in plan.GroupBy(p=>p.Pass))
            Require(g.Select(x=>x.Cue).Distinct().Count()==8 && g.Sum(p=>Trace.Expected(p.Cue).Length)==10);
        var n=Phase.Rest;var l=Phase.Left;var r=Phase.Right;
        var hold=Fixture(Cue.HoldLeft,n,n,l,l,l,l,l,n);
        Require(hold.Exact && hold.Lit==3 && hold.Starts.Single().Us==732000);
        Require(Fixture(Cue.Blink,n,n,l,l,Phase.Block,r,r,r,n,n).Exact);
        Require(Fixture(Cue.LR,n,n,l,l,l,n,n,r,r,r).Exact);
        Require(!Fixture(Cue.RR,n,n,r,r,r,r,r,r).Exact);
        var gap=new Cycle();
        gap.Receive(10,n);gap.Receive(30,n);gap.Receive(50,l);gap.Receive(60,l);
        Require(gap.Receive(100060,l)==default);
        Require(!new Step(599999,l,default).Inside && new Step(600000,l,default).Inside &&
            new Step(2899999,r,default).Inside && !new Step(2900000,r,default).Inside);
        Console.WriteLine("PASS synthetic split, cue count, hold, veto, rapid switch, missing repeat, stale reset and time bounds");
    }
}
