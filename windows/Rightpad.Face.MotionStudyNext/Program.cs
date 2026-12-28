using System.Globalization;
using Rightpad.Face.LightStudy;
using Rightpad.Face.LightStudyNext;
using Rightpad.Face.Natural;
using static Rightpad.Face.MotionStudyNext.Program;

namespace Rightpad.Face.MotionStudyNext;

internal static class Program
{
    internal static string F(double? n) => n?.ToString("0.######", CultureInfo.InvariantCulture) ?? "";
    internal static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidDataException(message);
    }
    internal static StreamWriter Csv(string name, string header)
    {
        var w = new StreamWriter(new FileStream(name+".csv",FileMode.CreateNew,FileAccess.Write));
        w.WriteLine(header);
        return w;
    }
    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Require(args is ["--audit" or "--develop" or "--full"] &&
            new DirectoryInfo(Environment.CurrentDirectory) is {Name:"synthetic", Parent.Name:"evidence"} &&
            !Directory.EnumerateFileSystemEntries(".").Any(), "Only in an empty synthetic task");
        if (args[0] != "--develop") Prior.Replay();
        if(args[0]!="--audit")
        {
            Checks.Tests();
            new Evaluation("develop").Run(false);
            Recount.Verify("develop");
            Checks.Timing();
            if(args[0]=="--full")
            {
                new Evaluation("holdout").Run(true);
                Recount.Verify("holdout");
            }
        }
        Console.WriteLine("PASS generated surfaces only");
    }
}

// Identifies the earliest missing prerequisite. The frozen method is authoritative.
// MotionProbe only exposes each region's mask before the >=2 per-eye rule.
internal sealed class Prior
{
    private readonly TailMotion original = new(true);
    private readonly Queue<(long Time,int Mask)> suffix = new();
    private long last;
    private string restart = "Initial";
    internal static bool Enough(int mask) => mask is 3 or 5 or 6 or 7;
    internal static int Mask(byte[] raw, TailMotion.Site s, Axis a, bool left)
    {
        int mask = MotionProbe.Measure(raw,new(s.X,s.Y,s.Width),a.X,a.Y,left,true)?.Mask ?? 0;
        int live = TailMotion.Measure(raw,s,a.X,a.Y,left,true)?.Mask ?? 0;
        Require(live == (Enough(mask) ? mask : 0), "per-eye parity");
        return mask;
    }

    // Number of original strips that could even pass the first endpoint test.
    // This is necessary, not sufficient for three adjacent dark samples.
    private static int Reference(byte[] raw,TailMotion.Site s,Axis a)
    {
        if (!s.Valid) return -1;
        int r=(int)Math.Round(.26*s.Width), m=r/6, accepted=0;
        for (int col=-12; col<=12; col++)
        {
            double x=col*s.Width/40, cx=s.X+a.X*x, cy=s.Y+a.Y*x;
            int top=0,bottom=0;
            for(int i=0; i<m; i++)
            for(int sign=-1;sign<=1;sign+=2)
            {
                int y=(r-i)*sign;
                int u=(int)Math.Round(cx-a.Y*y),v=(int)Math.Round(cy+a.X*y);
                if(u<1||u>=3839||v<0||v>=2160) return -1;
                int p=4*(3840*v+u),sum=0;
                for(int k=p-4;k<=p+4;k+=4) sum+=29*raw[k]+150*raw[k+1]+77*raw[k+2];
                if(sign<0) top+=sum/768; else bottom+=sum/768;
            }
            if(Math.Min(top,bottom)/m>=24) accepted++;
        }
        return accepted;
    }

    private string Step(Picture pic,byte[] pixels,out int l,out int r,out int refsL,out int refsR,
        out string origin,out double ms,out TailMotion.Result? actual)
    {
        var (left,right,_,_,at,now)=pic;
        var a=Comparison.Original(left.Site);
        var b=Comparison.Original(right.Site);
        double dx=a.X-b.X,dy=a.Y-b.Y,d=Math.Sqrt(dx*dx+dy*dy);
        actual=original.Observe(pixels,a,b,at,now);
        l=r=0;
        refsL=refsR=-1;
        ms=0;
        if(last!=0 && at-last>50_000){suffix.Clear();restart="Gap";}
        last=at;
        string? reason=null;
        if(now-at is <0 or >=100_000) reason="Age";
        else if(!a.Valid||!b.Valid||d<Math.Max(a.Width,b.Width)) reason="Geometry";
        else
        {
            var axis=new Axis(dx/d,dy/d);
            l=Mask(pixels,a,axis,true);
            r=Mask(pixels,b,axis,false);
            refsL=Reference(pixels,a,axis);
            refsR=Reference(pixels,b,axis);
            if(!Enough(l)||!Enough(r)) reason=!Enough(l)?(!Enough(r)?"BothSparse":"LeftSparse"):"RightSparse";
            else if(!Enough(l&r)) reason="Disjoint";
        }
        if(reason!=null)
        {
            suffix.Clear();
            origin=restart=reason;
            Require(actual==null, "prerequisite mismatch");
            return reason;
        }
        while(suffix.Count>=10 || suffix.TryPeek(out var first)&&at-first.Time>120_000) suffix.Dequeue();
        suffix.Enqueue((at,l&r));
        while(!Enough(suffix.Aggregate(7,(m,s)=>m&s.Mask))) {suffix.Dequeue();restart="ChangedMask";}
        ms=(at-suffix.Peek().Time)/1000d;
        bool ready=suffix.Count>=3 && ms>=50;
        Require(ready==actual.HasValue && (!ready||actual!.Value.SpanMs==ms), "window parity");
        origin=ready?"Ready":restart;
        return ready?"Window":suffix.Count<3?"Count":"Span";
    }

    internal static void Replay()
    {
        using var old=File.OpenText(@"C:\rightpad-artifacts\test-results\20261226-face-lightnext-r6\evidence\synthetic\holdout-frames.csv");
        old.ReadLine();
        using var detail=Csv("prior-frames","group,scene,i,subset,reason,origin,maskL,maskR,common,refsL,refsR,spanMs,leading,bandPair,cPair,fPair,fFour");
        using var totals=Csv("prior-summary","subset,reason,origin,n,less10refs,zeroRefs,fFour,leading");
        var stats=new Dictionary<(string,string,string),int[]>();
        var scenes=new Scenes(true);
        int count=0,extra=0,overlap=0,windows=0;
        foreach(var trial in Trial.All(true))
        {
            var track=new Prior();
            int run=0;
            long lastSeq=0,lastAt=0;
            for(int i=0;i<Trial.Frames;i++)
            {
                var pic=scenes.Draw(trial,i);
                var raw=scenes.Pixels;
                var row=old.ReadLine()!.Split(',');
                var reason=track.Step(pic,raw,out int l,out int r,out int rl,out int rr,out string origin,out double ms,out var actual);
                bool target=pic.Left.Target.HasValue;
                Require(row[0]==trial.Group&&row[1]==trial.Name&&int.Parse(row[2])==i&&
                    long.Parse(row[3])==pic.Sequence&&long.Parse(row[4])==pic.AtUs&&long.Parse(row[5])==pic.NowUs&&
                    row[6]==F(pic.Left.Target)&&row[7]==F(pic.Right.Target)&&row[8]==(actual.HasValue?"1":"0"),"r6 row");
                for(int k=0;k<2;k++)
                {
                    var site=k==0?pic.Left.Site:pic.Right.Site;
                    bool fresh=pic.NowUs-pic.AtUs is >=0 and <100_000;
                    Require(row[9+k]==(fresh?F(Comparison.Read(Pathway.Band,raw,site,pic.Axis).Value):"")&&
                        row[17+k]==(fresh?F(LightMeter.Measure(raw,site,pic.Axis,Method.CenterAgreement).Height):"")&&
                        row[35+k]==(fresh?F(ContourMeter.Measure(raw,site,pic.Axis,Guard.Relative).Height):""),"r6 scalar");
                }
                bool Both(int k)=>row[k]!=""&&row[k+1]!="";
                bool band=Both(9),c=Both(17),f=Both(35);
                if(!f||lastSeq+1!=pic.Sequence||pic.AtUs-lastAt>50_000)run=0;
                if(f)run++;
                lastSeq=pic.Sequence;lastAt=pic.AtUs;
                bool plus=target&&f&&!band;
                string subset=!target?"Absent":plus?"Extra":"OtherTarget";
                if(target&&actual!=null)windows++;
                if(plus){extra++;if(actual!=null)overlap++;}
                int leading=actual is {} w?(int)w.Leading:0;
                var key=(subset,reason,origin);
                if(!stats.TryGetValue(key,out var s))stats[key]=s=new int[5];
                s[0]++;
                if(rl>=0&&rr>=0&&Math.Min(rl,rr)<10)s[1]++;
                if(rl==0||rr==0)s[2]++;
                if(run>=4)s[3]++;
                if(leading!=0)s[4]++;
                detail.WriteLine($"{trial.Group},{trial.Name},{i},{subset},{reason},{origin},{l},{r},{l&r},{rl},{rr},{F(ms)},{leading},{band},{c},{f},{run>=4}");
                count++;
                if(i%8==7)Thread.Sleep(3);
            }
        }
        foreach(var (key,s) in stats)totals.WriteLine($"{key.Item1},{key.Item2},{key.Item3},{string.Join(',',s)}");
        Require(count==3276&&old.EndOfStream&&extra==904&&overlap==0&&windows==751,"r6 totals");
        Console.WriteLine($"PASS r6 frames={count} checks=19656 window flags matched, target windows={windows}, extras={extra} overlap={overlap}");
    }
}
