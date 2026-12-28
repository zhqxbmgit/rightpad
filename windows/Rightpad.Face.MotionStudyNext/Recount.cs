using static Rightpad.Face.MotionStudyNext.Program;

namespace Rightpad.Face.MotionStudyNext;

// Independent pass over the emitted CSVs. This code never calls the surface
// generator, feature extractor, state machine or in-memory event segmenter.
internal static class Recount
{
    private sealed class Row(Dictionary<string,int> keys,string[] fields)
    {
        public string this[string key]=>fields[keys[key]];
        public int N(string key)=>int.Parse(this[key]);
        public int Seen=>(N("receipt")-1_000_000)/1000;
        public int Expires=>Math.Min(Seen+50,(N("capture")-1_000_000)/1000+100);
    }
    private static IEnumerable<Row> Rows(string path)
    {
        using var reader=File.OpenText(path+".csv");
        var keys=reader.ReadLine()!.Split(',').Select((key,i)=>(key,i)).ToDictionary(t=>t.key,t=>t.i);
        while(reader.ReadLine() is {} line)
        {
            var f=line.Split(',');
            Require(f.Length==keys.Count,"CSV schema");
            yield return new(keys,f);
        }
    }
    private readonly record struct Start(int Dir,int Seen,int Capture,int Stop);
    internal static void Verify(string label)
    {
        var frames=Rows(label+"-frames").ToLookup(r=>r["id"]);
        var rows=Rows(label+"-events").ToArray();
        int matched=0;
        foreach(var trial in rows.GroupBy(r=>(r["id"],r["path"])))
        {
            var (id,t)=trial.Key;
            var f=frames[id].ToArray();
            var events=trial.ToArray();
            var edges=new List<Start>();
            int dir=0,started=0;
            for(int i=0;i<=f.Length;i++)
            {
                int current=i==f.Length?0:f[i].N(t+"Direction");
                if(i<f.Length)
                {
                    Require(f[i].N("i")==i && (current==0||
                        f[i].N(t+"Availability")==2&&f[i]["cut"]=="None"),"raw availability");
                    if(current!=0 && t=="Original")Require(f[i].N("window")==1,"old mask");
                }
                bool expired=i>0&&i<f.Length&&f[i].Seen>=f[i-1].Expires;
                if(current==dir&&!expired)continue;
                if(dir!=0)
                {
                    int stop=i<f.Length?Math.Min(f[i].Seen,f[i-1].Expires):f[^1].Expires;
                    edges.Add(new(dir,f[started].Seen,f[started].N("ms"),stop));
                }
                dir=current;started=i;
            }
            for(int k=0;k<events.Length;k++)
            {
                var e=events[k];
                int side=e.N("side"),on=e.N("on"),open=e.N("open"),end=e.N("end");
                int lower=k==0?0:events[k-1].N("end"),upper=k+1==events.Length?int.MaxValue:end;
                bool Phase(int ms)=>side==0||ms>=on&&ms<open;
                var starts=edges.Where(x=>x.Seen>=lower&&x.Seen<upper).ToArray();
                var decision=starts.Where(x=>Phase(x.Seen)).ToArray();
                var first=decision.FirstOrDefault();
                bool right=side!=0&&first.Dir==side;
                int hit=right?1:0;
                void Test(string field,int? expected)
                {
                    Require(e[field]==expected?.ToString() || (expected==null && e[field]==""),
                        $"Recount {id}/{t}/{k}/{field}");
                    matched++;
                }
                Test("starts",starts.Length);
                Test("positive",side==0?0:1);
                Test("noWindow",f.Any(p=>p.N("window")==1&&(Phase(p.Seen)||Phase(p.N("ms"))))?0:1);
                Test("reject",f.Any(p=>Phase(p.Seen)&&p.N(t+"Availability")==2)?0:1);
                Test("falseStarts",side==0?starts.Length:0);
                Test("falseCases",side==0&&starts.Length>0?1:0);
                Test("hit",hit);
                Test("miss",side!=0&&!right?1:0);
                Test("firstSide",first.Dir);
                Test("wrong",decision.Count(x=>x.Dir==-side));
                Test("duplicate",decision.Where(x=>x.Dir==side).Skip(1).Count());
                Test("early",starts.Count(x=>x.Seen<on));
                Test("reopen",starts.Count(x=>x.Seen>=open&&x.Seen<end));
                Test("post",side==0?0:starts.Count(x=>x.Seen>=end));
                Test("delayCaptureMs",right?first.Capture-on:null);
                Test("delaySeenMs",right?first.Seen-on:null);
                Test("fast100",right&&first.Seen<=on+100?1:0);
                Test("premature",right&&first.Stop<open?1:0);
                Test("lateStop",side==0?0:decision.Count(x=>x.Stop>open+50));
                Test("stopRelMs",right?first.Stop-open:null);
                Test("clean",right&&starts.Length==1&&first.Stop>=open&&first.Stop<=open+50?1:0);
                Test("activeMs",starts.Sum(x=>x.Stop-x.Seen));
                Test("direct",f.Count(p=>Phase(p.Seen)&&p.N(t+"Direction")!=0));
                Test("correctDir",side==0?0:f.Count(p=>Phase(p.Seen)&&p.N(t+"Direction")==side));
                Test("badDir",side==0?0:f.Count(p=>Phase(p.Seen)&&p.N(t+"Direction")==-side));
                Require(e["episodes"]==string.Join("|",starts.Select(x=>$"{x.Dir}@{x.Seen}-{x.Stop}")),"episode parity");
            }
        }
        using var report=Csv(label+"-strata","path,stratum,side,n,eligible,hit,clean,miss,wrong,dup,early,reopen,post,premature,lateStop,fast100,delayN,p50Capture,p50Seen,p95Seen,p95Stop,falseStarts,falseCases,addedRiskUnits");
        var baseline=rows.Where(r=>r["path"]=="Original").ToDictionary(r=>(r["id"],r["unit"]));
        foreach(var stratum in new[]{"Positive","NoWindow","HasWindow","Ordinary","Projection","LateBlink"})
        {
            bool Positive(Row x)=>x.N("side")!=0;
            var selected=rows.Where(r=>stratum switch
            {
                "Positive"=>Positive(r),"NoWindow"=>Positive(r)&&r.N("noWindow")==1,
                "HasWindow"=>Positive(r)&&r.N("noWindow")==0,
                "Ordinary"=>!Positive(r)&&r["group"] is not ("Projection" or "LateBlink"),
                _=>r["group"]==stratum
            });
            foreach(var cell in selected.GroupBy(r=>(r["path"],r["side"])))
            {
                string Q(string key,double q)
                {
                    int[] a=cell.Where(r=>r["hit"]=="1").Select(r=>r.N(key)).Order().ToArray();
                    return a.Length==0?"":a[(int)Math.Ceiling(q*a.Length)-1].ToString();
                }
                var names=new[]{"eligible","hit","clean","miss","wrong","duplicate","early","reopen","post","premature","lateStop","fast100","hit"};
                string[] risks=["wrong","duplicate","early","reopen","post","lateStop","falseStarts"];
                int added=cell.Count(r=>risks.Any(key=>r.N(key)>baseline[(r["id"],r["unit"])].N(key)));
                report.WriteLine($"{cell.Key.Item1},{stratum},{cell.Key.Item2},{cell.Count()},{string.Join(',',names.Select(k=>cell.Sum(r=>r.N(k))))},"+
                    $"{Q("delayCaptureMs",.5)},{Q("delaySeenMs",.5)},{Q("delaySeenMs",.95)},{Q("stopRelMs",.95)},"+
                    $"{cell.Sum(r=>r.N("falseStarts"))},{cell.Sum(r=>r.N("falseCases"))},{added}");
            }
        }
        Console.WriteLine($"PASS independent CSV recount {label}: rows={rows.Length} checks={matched} plus exact episode boundaries");
    }
}
