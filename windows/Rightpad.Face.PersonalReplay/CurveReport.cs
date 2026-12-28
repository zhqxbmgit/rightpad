using System.Globalization;
using Side=Rightpad.Face.EyeStudy.Side;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// Session and event aggregates only. Caller must not direct personal results
// to a report, test artifact, log or sample file.
internal static class CurveReport
{
    private static string F(double? n)=>n?.ToString("0.0",CultureInfo.InvariantCulture)??"-";
    private static string S(Side s)=>s==Side.Left?"L":s==Side.Right?"R":"-";
    private static string[] Methods=>["A4","L3","V5"];
    private static string Both(Func<int,string> format)=>format(0)+"/"+format(1);
    internal static IEnumerable<string> Summaries(CurveRun run,bool detail)
    {
        var quiet=run.Blocks.Where(c=>c.Window.Prompt==Side.None).ToArray();
        string coverage=string.Join("/",Enumerable.Range(0,3).Select(i=>F(quiet.Sum(q=>q.Covered(i)))));
        yield return $"SESSION {run.Answer} blocks={run.Blocks.Length} frames={run.Result.Trace.Length} candidates={run.Result.Candidates} "+
            $"reports={run.Result.Totals(false)} quiet={run.Result.Totals(true)} controlMs={F(quiet.Sum(q=>Ms(q.Window.End-q.Window.Start)))} "+
            $"coveredMs={coverage} commonMs={F(quiet.Sum(q=>q.Covered(-1)))}";
        foreach(var b in run.Blocks)
        {
            int[] post=b.Post.ToArray();
            if(post.Length==0) throw new InvalidDataException("No post-cue data");
            string spans=string.Join(",",b.Changes.Where(x=>x.Recovery>=b.Window.Start)
                .Select(x=>$"{b.Relative(x.Start):F0}..{(x.Recovery==long.MaxValue?"?":b.Relative(x.Recovery).ToString("F0"))}{(x.Broken?"!":"")}"));
            string thresholds(Signal signal)=>Both(e=>F(b.Crossing(signal,e)));
            string peak(Signal signal)=>Both(e=>{
                var s=b.Line(signal,e);
                var best=post.MaxBy(i=>s.Delta(i)??double.NegativeInfinity);
                return s.Delta(best) is {} d?$"{F(d)}@{b.At(best):F0}":"-";
            });
            yield return $"BLOCK {b.Slot+1} prompt={S(b.Window.Prompt)} marker={b.Window.State} spans={spans} frames={post.Length} "+
                $"motion={post.Count(i=>b.Ticks[i].Motion!=null)} minScore={thresholds(Signal.Score)} maxBand={thresholds(Signal.Band)} impossible={b.Unreachable} "+
                $"maxRise={peak(Signal.Score)} maxDrop={peak(Signal.Band)}";
            for(int row=0;row<3;row++)
            {
                var edges=b.Edges(row).ToArray();
                var states=post.GroupBy(i=>b.Ticks[i].Row(row).Probe.State).Select(g=>$"{g.Key}={g.Count()}");
                string pulse(int i)
                {
                    var x=b.Ticks[i];
                    var r=x.Row(row);
                    var end=post.FirstOrDefault(k=>k>i && b.Ticks[k].Row(row).End,-1);
                    var rearm=post.FirstOrDefault(k=>k>i && b.Ticks[k].Row(row).Rearmed,-1);
                    string when(int k)=>k<0?"?":b.Relative(b.Ticks[k].Delivered).ToString("F0");
                    return $"{(b.After(i)?"":"outside-")}{S(r.Report)}@{b.At(i):F0}>{when(i)} end={when(end)} ready={when(rearm)}";
                }
                var valid=post.Count(i=>b.Ticks[i].Row(row).Probe.Available);
                if(edges.Length!=0 || detail && b.Window.Prompt!=Side.None)
                    yield return $" {Methods[row]} valid={valid} {string.Join(" | ",edges.Select(pulse))} {string.Join(" ",states)}";
            }
            string paired(Signal signal,int k)=>Both(e=>F(b.Line(signal,e).Median3(k)));
            if(b.Strongest(post) is {} j)
            {
                string cross(int eye)
                {
                    int first=post.FirstOrDefault(i=>i<=j && i>=2 && b.After(i-2) && b.Joint(i,eye)>=.5,-1);
                    return first<0?"-":b.At(first).ToString("F0");
                }
                yield return $" JOINT at={b.At(j):F0} rise={paired(Signal.Score,j)} drop={paired(Signal.Band,j)} "+
                    $"firstHalf={Both(cross)} upper={paired(Signal.Upper,j)} lower={paired(Signal.Lower,j)} "+
                    $"center={paired(Signal.Center,j)} inner={paired(Signal.Inner,j)} outer={paired(Signal.Outer,j)} "+
                    $"squint={paired(Signal.Squint,j)} A={paired(Signal.GapA,j)} B={paired(Signal.GapB,j)} C={paired(Signal.GapC,j)}";
            }
            if(!detail && b.Window.Prompt!=Side.None) continue;
            if(b.Window.Prompt!=Side.None)
            {
                var target=post.Where(i=>b.At(i)>=200 && b.At(i)<=2000).ToArray();
                if(target.Length==0) continue;
                string bins(int ms)
                {
                    var range=post.Where(i=>b.At(i)>=ms && b.At(i)<ms+500).ToArray();
                    if(b.Strongest(range) is not {} k) return "-";
                    return $"{b.At(k):F0}ms {paired(Signal.Score,k)} {paired(Signal.Band,k)}";
                }
                yield return " BINS rise drop "+string.Join("; ",Enumerable.Range(0,6).Select(i=>bins(500*i)));
            }
            foreach(int k in Enumerable.Range(0,3).SelectMany(b.Edges).Distinct().Order())
            {
                var x=b.Ticks[k];
                var p=x.A4.Probe;
                var lamp=b.Lamps[k];
                var lampStart=lamp.Start>0?F(b.Relative(lamp.Start)):"-";
                string raw(Signal signal)=>Both(e=>F(b.Line(signal,e).Raw[k]));
                yield return $" EDGE at={b.At(k):F0} reports={S(x.A4.Report)}{S(x.L3.Report)}{S(x.V5.Report)} "+
                    $"score={raw(Signal.Score)} baseA={F(p.BaseL)}/{F(p.BaseR)} baseL3={F(x.L3.Probe.BaseL)}/{F(x.L3.Probe.BaseR)} "+
                    $"band={raw(Signal.Band)} wide={F(lamp.WideL)}/{F(lamp.WideR)} lead={F(lamp.Lead)} vFrom={lampStart} "+
                    $"near={paired(Signal.Center,k)} upper={paired(Signal.Upper,k)} lower={paired(Signal.Lower,k)}";
                if(x.V5.Report==Side.None) continue;
                // Compare equal windows on both sides of every V5 pulse, including
                // natural controls. An interrupted observation has no duration estimate.
                int stop=post.FirstOrDefault(i=>i>k && (b.Ticks[i].V5.Reset || b.Lamps[i].Lit!=x.V5.Report),-1);
                string lit=stop<0 || b.Ticks[stop].V5.Reset?"?":F(Ms(b.Ticks[stop].At-x.At));
                string during(int lo,int hi)
                {
                    var ids=post.Where(i=>b.Ticks[i].At-x.At>=T(lo) && b.Ticks[i].At-x.At<T(hi)).ToArray();
                    if(ids.Length<3 || b.Ticks[ids[0]].At-x.At>T(lo)+T(50) ||
                        b.Ticks[ids[^1]].At-x.At<T(hi)-T(50) ||
                        ids.Any(i=>i>0 && b.Ticks[i].At-b.Ticks[i-1].At>T(50))) return "?";
                    string difference(Signal s)
                    {
                        var diffs=ids.Select(i=>b.Line(s,0).Delta(i)-b.Line(s,1).Delta(i)).OfType<double>().Order().ToArray();
                        return diffs.Length>=3 && diffs.Length*4>=ids.Length*3?F(diffs[diffs.Length/2]):"-";
                    }
                    return string.Join("/",new[]{Signal.Score,Signal.Band,Signal.Center,Signal.GapB,Signal.Squint}.Select(difference));
                }
                yield return $" PHASE litMs={lit} diff(score/band/mid/gapB/squint) before150={during(-150,0)} "+
                    $"after150={during(0,150)} later={during(150,300)}";
            }
        }
    }
}
