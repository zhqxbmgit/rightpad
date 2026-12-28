using Rightpad.Face.LightStudy;
using static Rightpad.Face.MotionStudyNext.Program;

namespace Rightpad.Face.MotionStudyNext;

internal sealed record Point(int I,int Ms,Clock Time,Pair Pair,Stop Cut,Output[] Outputs, double L,double R)
{
    public int Seen=>(int)((Time.Receipt-1_000_000)/1000);
    public int Until=>(int)((Time.Until-1_000_000)/1000);
    public Output Get(Route t)=>Outputs[(int)t];
}
internal readonly record struct Episode(int Direction,int Capture,int Seen,int End,int Index,bool Original);
internal sealed class Evaluation(string name)
{
    internal static readonly Route[] Routes=Enum.GetValues<Route>();
    private readonly Dictionary<(string,Route),List<int[]>> totals=new();
    private readonly Dictionary<string,List<Point>> twins=new();
    private const string Columns="units,positive,noWindow,eligible,reject,hit,miss,clean,fast100,wrong,duplicate,early,reopen,post,lateStop,falseStarts,falseCases,starts,frames,pairs,ready,linksMs,longestMs,breaks,activeMs,oldFrames,direct,correctDir,badDir,noOldStart,premature";
    private int comparisons,interruptions;

    internal void Run(bool unseen)
    {
        var source=new Surfaces(unseen);
        using var samples=Csv(name+"-frames","id,group,i,ms,seq,capture,source,receipt,cut,truthL,truthR,maskL,maskR,window,leading,bandL,bandR,cL,cR,fL,fR,cMaskL,cMaskR,"+
            string.Join(",",Routes.Select(t=>$"{t}Availability,{t}Direction,{t}State")));
        using var cases=Csv(name+"-events","id,group,level,lightL,lightR,effect,unit,side,on,open,end,path,"+Columns+
            ",firstSide,delayCaptureMs,delaySeenMs,stopRelMs,episodes");
        int count=0,scenes=0;
        foreach(var s in Scene.Set(unseen))
        {
            var reader=new Reader();
            var direct=Routes.Select(t=>new Decision(t)).ToArray();
            var reverse=Routes.Select(t=>new Decision(t)).ToArray();
            var points=new List<Point>();
            int prev=-1;
            foreach(var (i,ms,time) in source.Times(s))
            {
                bool fault=s.FaultAt>0&&ms>=s.FaultAt&&prev<s.FaultAt;
                var (l,r,tl,tr)=source.Paint(s,i,ms,fault);
                var (pair,cut)=reader.Read(source.Raw,time,l,r);
                var output=new Output[Routes.Length];
                foreach(var t in Routes)
                {
                    int j=(int)t;
                    var v=output[j]=direct[j].Step(pair,time.Capture,time.Until,cut);
                    var other=reverse[j].Step(pair.Flip(),time.Capture,time.Until,cut);
                    Require(other==v with {Direction=-v.Direction},"side symmetry");
                    Require(v.Direction==0||v.Ready&&v.Pair&&v.At(time.Receipt)==v.Direction&&v.At(time.Until)==0,"expiry");
                    if(cut!=Stop.None||!v.Pair)Require(v.Direction==0,"stale state");
                    comparisons++;
                }
                if(fault)
                {
                    Require(output.All(v=>v.Direction==0&&!v.Pair),"interruption");
                    Require(cut==(s.Effect switch
                    {
                        Effect.Drop=>Stop.Geometry, Effect.Blank=>Stop.None,
                        Effect.LongGap or Effect.Seq=>Stop.Jump,Effect.Pause=>Stop.Timeout,
                        Effect.Old=>Stop.Age,_=>Stop.Clock
                    }),"fault category");
                    interruptions++;
                }
                var p=new Point(i,ms,time,pair,cut,output,tl,tr);
                points.Add(p);
                samples.Write($"{s.Id},{s.Group},{i},{ms},{time.Seq},{time.Capture},{time.Source},{time.Receipt},{cut},{F(tl)},{F(tr)},"+
                    $"{pair.MaskL},{pair.MaskR},{(pair.Window?1:0)},{pair.Lead},{F(pair.L.Band)},{F(pair.R.Band)},{F(pair.L.Center?.Height)},{F(pair.R.Center?.Height)},"+
                    $"{F(pair.L.F?.Height)},{F(pair.R.F?.Height)},{pair.L.Mask},{pair.R.Mask}");
                foreach(var v in output)samples.Write($",{(v.Ready?2:v.Pair?1:0)},{v.Direction},{v.State}");
                samples.WriteLine();
                count++;
                prev=ms;
                if(i%6==5)Thread.Sleep(3);
            }
            if(s.Id.StartsWith("target",StringComparison.Ordinal))twins.Add(s.Id,points);
            if(s.Link!="")
            {
                var origin=twins[s.Link];
                int shared=0;
                foreach(var p in points)
                {
                    if(s.Group=="LateBlink" && p.Ms>s.Pulses[0].On+s.Pulses[0].Offset)break;
                    var q=origin[p.I];
                    Require(p.Time==q.Time&&p.Pair==q.Pair&&p.Outputs.SequenceEqual(q.Outputs),"identical observations");
                    shared++;
                }
                Require(s.Group=="Projection"?shared==origin.Count&&shared==points.Count:shared>=10,"prefix");
            }
            foreach(var t in Routes)Score(cases,s,source.Light(s.Level),points,t);
            scenes++;
        }
        using var summary=Csv(name+"-summary","group,path,"+Columns);
        foreach(var (key,rows) in totals)
        {
            int[] sum=new int[rows[0].Length];
            for(int j=0;j<sum.Length;j++)sum[j]=j==22?rows.Max(x=>x[j]):rows.Sum(x=>x[j]);
            summary.WriteLine($"{key.Item1},{key.Item2},{string.Join(',',sum)}");
        }
        Require(interruptions==16&&twins.Count==2,"fixture inventory");
        Console.WriteLine($"PASS {name} scenes={scenes} frames={count} swapped decisions={comparisons} interruptions={interruptions} identical sequences=2 prefixes=2");
    }

    private static List<Episode> Split(List<Point> points,Route t)
    {
        var a=new List<Episode>();
        for(int i=0;i<points.Count;i++)
        {
            var q=points[i];
            int dir=q.Get(t).Direction;
            if(dir==0)continue;
            int end=i+1<points.Count?Math.Min(q.Until,points[i+1].Seen):q.Until;
            if(a.Count>0&&a[^1].End==q.Seen&&a[^1].Direction==dir)
                a[^1]=a[^1] with {End=end};
            else a.Add(new(dir,q.Ms,q.Seen,end,i,q.Pair.Window));
        }
        return a;
    }

    private void Score(StreamWriter file,Scene s,(double L,double R) levels,List<Point> points,Route t)
    {
        var all=Split(points,t);
        int units=s.Positive?s.Pulses.Length:1;
        for(int k=0;k<units;k++)
        {
            Pulse target=s.Positive?s.Pulses[k]:default;
            int from=k==0?0:s.Pulses[k-1].End;
            int to=k==units-1?int.MaxValue:target.End;
            int on=s.Positive?target.On:0,open=s.Positive?target.Open:int.MaxValue;
            var frames=points.Where(p=>p.Seen>=from&&p.Seen<to).ToArray();
            var section=frames.Where(p=>p.Seen>=on&&p.Seen<open).ToArray();
            var starts=all.Where(e=>e.Seen>=from&&e.Seen<to).ToArray();
            var actions=starts.Where(e=>e.Seen>=on&&e.Seen<open).ToArray();
            bool noWindow=!points.Any(p=>p.Pair.Window&&
                ((p.Ms>=on&&p.Ms<open)||(p.Seen>=on&&p.Seen<open)));
            int eligible=section.Any(p=>p.Get(t).Ready)?1:0;
            var first=actions.FirstOrDefault();
            int pos=s.Positive?1:0;
            int hit=pos==1&&first.Direction==target.Side?1:0;
            int wrong=pos*actions.Count(e=>e.Direction!=target.Side);
            int dup=pos*Math.Max(0,actions.Count(e=>e.Direction==target.Side)-1);
            int early=starts.Count(e=>e.Seen<on);
            int reopen=pos*starts.Count(e=>e.Seen>=open&&e.Seen<target.End);
            int post=pos*starts.Count(e=>e.Seen>=target.End);
            int late=pos*actions.Count(e=>e.End>open+50);
            int premature=hit==1&&first.End<open?1:0;
            int clean=hit==1&&wrong+dup+early+reopen+post+late+premature==0?1:0;
            int fp=pos==0?starts.Length:0;
            int links=0,longest=0,breaks=0,run=0;
            for(int j=1;j<frames.Length;j++)
            {
                var a=frames[j-1];var b=frames[j];
                if(!a.Get(t).Pair)continue;
                if(!b.Get(t).Pair){breaks++;run=0;continue;}
                int delta=b.Ms-a.Ms;
                links+=delta;
                run+=delta;
                longest=Math.Max(longest,run);
            }
            int[] stats=[1,pos,noWindow?1:0,eligible,1-eligible,hit,pos-hit,clean,
                hit==1&&first.Seen-on<=100?1:0,wrong,dup,early,reopen,post,late,fp,fp>0?1:0,starts.Length,
                frames.Length,frames.Count(p=>p.Get(t).Pair),frames.Count(p=>p.Get(t).Ready),links,longest,breaks,
                starts.Sum(e=>e.End-e.Seen),frames.Count(p=>p.Pair.Window),section.Count(p=>p.Get(t).Direction!=0),
                pos*section.Count(p=>p.Get(t).Direction==target.Side),pos*section.Count(p=>p.Get(t).Direction==-target.Side),
                starts.Count(e=>!e.Original),premature];
            Require(stats.Length==Columns.Split(',').Length&&stats[19]>=stats[20],"metric inventory");
            var key=(s.Group,t);
            if(!totals.TryGetValue(key,out var bucket))totals[key]=bucket=new();
            bucket.Add(stats);
            file.Write($"{s.Id},{s.Group},{s.Level},{levels.L},{levels.R},{s.Effect},{k},{target.Side},{target.On},{target.Open},{target.End},{t},{string.Join(',',stats)},"+
                $"{first.Direction},{F(hit==1?first.Capture-on:null)},{F(hit==1?first.Seen-on:null)},{F(hit==1?first.End-open:null)},");
            file.WriteLine(string.Join("|",starts.Select(e=>$"{e.Direction}@{e.Seen}-{e.End}")));
        }
    }
}
