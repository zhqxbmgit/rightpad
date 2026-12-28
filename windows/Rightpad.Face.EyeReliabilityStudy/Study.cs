using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using Light=Rightpad.Face.LightStudy;
using static Rightpad.Face.EyeReliabilityStudy.Program;

namespace Rightpad.Face.EyeReliabilityStudy;

internal sealed class Study(bool hold)
{
    private readonly Patterns generator=new(hold);
    private readonly record struct Outcome(double? Band,double? C,string BandScore,string CScore,string BandPlace,
        string CPlace,string Stage,int Good,int Trimmed,string Reasons);
    private readonly record struct Entry(long At,Outcome L,Outcome R);
    private static string Grade(Surface s,double? value) =>
        !value.HasValue?"Missing":!s.Target?"False":Math.Abs(value.Value-100*s.Extent)>2?"Wrong":"Correct";
    private static string Place(Surface s,int n,int bad) =>
        n==0?"Missing":!s.Target?"False":bad==0?"Aligned":bad==n?"Displaced":"Ambiguous";

    private static Outcome Diagnose(StreamWriter frames,StreamWriter witnesses,StreamWriter columns,
        string id,string side,int i,byte[] raw,EyeSite eye,Light.Axis axis,Surface s,SignalEye m,EyeQuality q,bool accepted)
    {
        var band=new BandTrace();
        double? value=band.Measure(raw,eye.X,eye.Y,axis.X,axis.Y,eye.Width);
        var c=new CTrace();
        var location=new Light.EyeSite(eye.X,eye.Y,eye.Width,side=="L");
        var traced=c.Measure(raw,location,axis);
        var original=Light.LightMeter.Measure(raw,location,axis,Light.Method.CenterAgreement);
        Check(traced==original && value==m.Band && traced.Height==m.C && traced.Status==m.Status,"trace parity");
        Check((band.Winners.Count!=0)==value.HasValue,"band witness");
        var codes=c.First[8..17];
        Check(codes.Count(r=>r==Reason.Good)==c.Before && (c.After>=7)==m.C.HasValue,"central support");
        string stage=c.Before<5?"Before5":c.After<5?"TrimBelow5":c.After<7?"FinalBelow7":"Pass";
        string reasons=string.Join("|",codes);
        if(!accepted)return new(value,m.C,"","","","",stage,c.Before,c.After,reasons);

        string key=$"{id},{side},{i}";
        int bad=0;
        foreach(var w in band.Winners.Values)
        {
            double error=s.EdgeError(w.U,w.Top,w.Bottom);
            if(error>2)bad++;
            var truth=s.Truth(w.U/s.Width+s.Spec.X);
            witnesses.WriteLine($"{key},{w.Column},{F(w.U)},{F(w.Top)},{F(w.Bottom)},"+
                $"{F(s.Target?truth.Top*100:null)},{F(s.Target?truth.Bottom*100:null)},"+
                $"{F(100*(w.Top/s.Width+s.Spec.Y))},{F(100*(w.Bottom/s.Width+s.Spec.Y))},{F(s.Target?error:null)}");
        }
        double? cTop=null,cBottom=null;
        int cBad=0;
        if(traced.Height!=null && traced.Center is {} center)
        {
            double t=center.Top*eye.Width/100,b=center.Bottom*eye.Width/100;
            cTop=100*(t/s.Width+s.Spec.Y);cBottom=100*(b/s.Width+s.Spec.Y);
            if(s.EdgeError(0,t,b)>2)cBad=1;
        }
        string gp=Grade(s,value),gc=Grade(s,m.C);
        string bp=Place(s,band.Winners.Count,bad),cp=Place(s,m.C!=null?1:0,cBad);
        var mid=s.Truth(s.Spec.X);
        string bg=band.Low<22?(band.Low+band.Faint<22?"Shape":"Contrast"):"Reference";
        frames.WriteLine($"{key},{F(s.Spec.Level)},{F(s.Spec.Depth)},{F(s.Width)},{F(eye.Width)},{F(s.Spec.X)},{F(s.Spec.Y)},"+
            $"{F(q.Light)},{F(q.Contrast)},{F(s.Target?s.Extent*100:null)},{F(s.Target?mid.Top*100:null)},{F(s.Target?mid.Bottom*100:null)},"+
            $"{F(value)},{gp},{bp},{(value.HasValue?"Pass":bg)},{band.Low},{band.Faint},{band.Winners.Count},{bad},"+
            $"{F(m.C)},{gc},{cp},{F(cTop)},{F(cBottom)},{m.Status},{stage},{c.Before},{F(c.After<0?null:c.After)},"+
            $"{traced.Supported},{F(traced.Center?.Height)},{reasons}");
        foreach(bool central in new[]{true,false})
        {
            int lo=central?8:0,len=central?9:25;
            var range=c.First.AsSpan(lo,len);
            int[] bins=new int[Enum.GetNames<Reason>().Length];
            foreach(var r in range)bins[(int)r]++;
            Check(bins.Sum()==len,"reason conservation");
            int secondaryDepth=c.AlsoDepthWeak.AsSpan(lo,len).Count(true);
            int secondaryOrder=c.AlsoOrder.AsSpan(lo,len).Count(true);
            columns.WriteLine($"{key},{(central?9:25)},{string.Join(',',bins)},{secondaryDepth},{secondaryOrder}");
        }
        return new(value,m.C,gp,gc,bp,cp,stage,c.Before,c.After,reasons);
    }

    private static void Side(StreamWriter f,string id,string side,Spec spec,Entry[] entries,SignalSide actual)
    {
        var a=entries.Select(e=>side=="L"?e.L:e.R).ToArray();
        int Count(Func<Outcome,bool> take)=>a.Count(take);
        foreach(bool c in new[]{false,true})
        {
            double? Value(Outcome r)=>c?r.C:r.Band;
            string GradeOf(Outcome r)=>c?r.CScore:r.BandScore;
            string Pos(Outcome r)=>c?r.CPlace:r.BandPlace;
            int correct=Count(r=>GradeOf(r)=="Correct"),wrong=Count(r=>GradeOf(r)=="Wrong"),
                missing=Count(r=>GradeOf(r)=="Missing"),fp=Count(r=>GradeOf(r)=="False");
            int moved=Count(r=>Pos(r)=="Displaced"),ambig=Count(r=>Pos(r)=="Ambiguous"),
                same=Count(r=>Pos(r)=="Displaced"&&GradeOf(r)=="Correct"),
                exact=Count(r=>Pos(r)=="Aligned"&&GradeOf(r)=="Correct");
            int links=0,jumps=0,streak=0,four=0,breaks=0;
            long duration=0,start=0,max=0;
            double largest=0;
            for(int j=0;j<a.Length;j++)
            {
                if(Value(a[j]) is not {} v)
                {
                    if(streak>0)breaks++;
                    streak=0;continue;
                }
                if(++streak==1)start=entries[j].At;
                else
                {
                    double step=Math.Abs(v-Value(a[j-1])!.Value);
                    links++;if(step>1)jumps++;
                    largest=Math.Max(largest,step);
                    duration+=entries[j].At-entries[j-1].At;
                    max=Math.Max(max,entries[j].At-start);
                }
                if(streak>=4)four++;
            }
            var stat=c?actual.C:actual.Band;
            Check(correct+wrong+fp+missing==a.Length&&a.Length-missing==stat.Count&&
                links==stat.Steps&&four==stat.Four&&max/1000d==stat.LongestMs&&
                (stat.StepMax??0)==largest,"side counts and continuity");
            f.WriteLine($"{id},{side},{(c?"C":"Band")},{spec.Motion},{a.Length},{correct},{wrong},{missing},{fp},"+
                $"{moved},{ambig},{same},{exact},{links},{jumps},{F(largest)},{four},{F(duration/1000d)},{F(max/1000d)},{breaks},"+
                $"{Count(r=>r.Stage=="Before5")},{Count(r=>r.Stage=="TrimBelow5")},{Count(r=>r.Stage=="FinalBelow7")},{Count(r=>r.Stage=="Pass")}");
        }
    }

    internal void Run()
    {
        string label=hold?"holdout":"develop";
        const string prefix="group,trial,swap,side,i";
        using var frames=Csv(label+"-frames",prefix+",level,depth,w,estimatedW,xBias,yBias,fieldLight,fieldContrast,trueWidth,trueTop,trueBottom,"+
            "band,bandScore,bandPlace,bandStage,lowCols,faintCols,witnesses,offWitnesses,c,cScore,cPlace,cTop,cBottom,cStatus,cStage,pre,post,totalSupported,candidateHeight,centralOrder");
        using var witnesses=Csv(label+"-positions",prefix+",column,uPx,topPx,bottomPx,truthTop,truthBottom,observedTop,observedBottom,maxAbsEdgeError");
        using var columns=Csv(label+"-columns",prefix+",scope,"+string.Join(",",Enum.GetNames<Reason>())+",extraDepthWeak,extraOrder");
        using var sides=Csv(label+"-sides","group,trial,swap,side,path,motion,n,correct,wrong,missing,falseBand,displaced,ambiguous,sameWidthDisplaced,jointCorrect,links,jumps,maxJump,four,durationMs,longestMs,breaks,preBelow5,trimBelow5,finalBelow7,pass");
        using var pairs=Csv(label+"-pairs","group,trial,swap,path,requests,recovering,n,both,onlyLeft,onlyRight,neither,four,maxMs,bothMethods,onlyBand,onlyC,neitherMethod");
        int measured=0,swaps=0,controls=0,scenes=0;
        Entry[]? original=null,projected=null;
        foreach(var trial in Trial.All(hold))
        foreach(bool swap in new[]{false,true})
        {
            string id=$"{trial.Group},{trial.Key},{(swap?1:0)}";
            long now=0;
            var eyes=new Eyes(1_000_000,1_000_000+generator.Interval*generator.Count,()=>now,true);
            var entries=new List<Entry>();
            for(int i=0;i<generator.Count;i++)
            {
                var (sites,left,right)=generator.Paint(trial,i,swap);
                now=sites.ReceivedUs+1_000;
                var raw=generator.Pixels;
                eyes.Observe(sites.Key,new Request(i+1,sites),true,default,raw);
                var sample=Signals.Measure(sites,raw);
                var axis=new Light.Axis(sites.Dx,sites.Dy);
                var quality=EyeMeasure.Read(raw,sites.Left,sites.Right,axis.X,axis.Y);
                bool use=i>=3;
                var l=Diagnose(frames,witnesses,columns,id,"L",i,raw,sites.Left!.Value,axis,left,sample.Left,quality.Left!.Value,use);
                var r=Diagnose(frames,witnesses,columns,id,"R",i,raw,sites.Right!.Value,axis,right,sample.Right,quality.Right!.Value,use);
                if(use)entries.Add(new(sites.Key.ArrivalUs,l,r));
                measured+=2;
                if(i%6==5)Thread.Sleep(3);
            }
            var report=eyes.Read();
            var a=entries.ToArray();
            var stats=report.Signals;
            Check(report.Quality.Comparable&&report.Loss.Recovering==3&&report.Loss.Excluded==3&&
                stats.Pair.Count==a.Length&&report.Quality.Count==a.Length,"common denominator");
            if(!swap)original=a;
            else for(int j=0;j<a.Length;j++)
            {
                Check(a[j].L==original![j].R&&a[j].R==original[j].L,"slot exchange "+id);
                swaps++;
            }
            if(!swap&&trial.Key=="twoToOne")projected=a;
            if(!swap&&trial.Key=="projection")
                for(int j=0;j<a.Length;j++)
                    foreach(var (p,q) in new[]{(projected![j].L,a[j].L),(projected![j].R,a[j].R)})
                    {
                        Check(p.Band==q.Band&&p.C==q.C&&p.Reasons==q.Reasons,"projection twin");
                        controls++;
                    }
            Side(sides,id,"L",swap?trial.B:trial.A,a,stats.Left);
            Side(sides,id,"R",swap?trial.A:trial.B,a,stats.Right);
            foreach(bool c in new[]{false,true})
            {
                bool Valid(Outcome o)=>(c?o.C:o.Band).HasValue;
                int both=a.Count(e=>Valid(e.L)&&Valid(e.R)),leftOnly=a.Count(e=>Valid(e.L)&&!Valid(e.R)),
                    rightOnly=a.Count(e=>!Valid(e.L)&&Valid(e.R)),none=a.Count(e=>!Valid(e.L)&&!Valid(e.R));
                var p=c?stats.Pair.C:stats.Pair.Band;
                Check(both==p.Count&&both+leftOnly+rightOnly+none==a.Length,"four-way");
                pairs.WriteLine($"{id},{(c?"C":"Band")},{report.Loss.Requests},3,{a.Length},{both},{leftOnly},{rightOnly},{none},"+
                    $"{p.Four},{F(p.LongestMs)},{stats.Pair.Both},{stats.Pair.BandOnly},{stats.Pair.COnly},{stats.Pair.Neither}");
            }
            scenes++;
        }
        Check(controls>0&&swaps>0,"controls present");
        Console.WriteLine($"PASS {label} scenes={scenes}, requests={measured/2}, exact eye comparisons={measured}, paired slot exchanges={swaps}, identical projection checks={controls}");
    }
}
