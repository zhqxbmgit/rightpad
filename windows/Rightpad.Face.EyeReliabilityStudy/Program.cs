using System.Globalization;
using Rightpad.Face.JointStudy;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.Natural;

// Only the two immutable value types used by linked arithmetic.
// Exposure is always absent. No device or metadata reader is referenced.
namespace Rightpad.Face.ExposureStudy
{
    internal readonly record struct FrameKey(int Stage,long Number,long ArrivalUs);
    internal readonly record struct FrameExposure(double? ExposureMs,uint? Iso,double? AnalogGain,double? DigitalGain);
}

namespace Rightpad.Face.EyeReliabilityStudy
{
internal static class Program
{
    internal static void Check(bool condition,string message)
    {
        if(!condition)throw new InvalidDataException(message);
    }
    internal static string F(double? n)=>n?.ToString("0.######",CultureInfo.InvariantCulture)??"";
    internal static StreamWriter Csv(string name,string header)
    {
        var w=new StreamWriter(new FileStream(name+".csv",FileMode.CreateNew,FileAccess.Write));
        w.WriteLine(header);
        return w;
    }
    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Check(args is ["--develop" or "--full"] &&
            new DirectoryInfo(Environment.CurrentDirectory) is {Name:"synthetic",Parent.Name:"evidence"} &&
            !Directory.EnumerateFileSystemEntries(".").Any(),"new isolated task required");
        History();
        Gates();
        new Study(false).Run();
        if(args[0]=="--full")new Study(true).Run();
        Console.WriteLine("PASS synthetic eye reliability only");
    }

    private static void History()
    {
        const string root=@"C:\rightpad-artifacts\test-results\20261226-face-";
        using var output=Csv("previous","task,group,method,n,bothOrHit,leftOrClean,rightOrMiss,neither");
        var rows=new Dictionary<(string,string,string),int[]>();
        void Add(string task,string group,string method,bool l,bool r)
        {
            var key=(task,group,method);
            if(!rows.TryGetValue(key,out var a))rows[key]=a=new int[5];
            a[0]++;a[l?(r?1:2):(r?3:4)]++;
        }
        var pairs=new Dictionary<(string,string,string,string),bool>();
        foreach(string line in File.ReadLines(root+@"lightstudy-r4\evidence\synthetic\holdout-frames.csv").Skip(1))
        {
            var x=line.Split(',');
            if(x[7] is not ("Band" or "C"))continue;
            var id=(x[0],x[1],x[2],x[7]);
            if(x[6]=="L")pairs.Add(id,x[11]!="");
            else
            {
                Check(x[6]=="R"&&pairs.ContainsKey(id),"r4 pair");
                Add("r4",x[0],x[7],pairs[id],x[11]!="");pairs.Remove(id);
            }
        }
        Check(pairs.Count==0&&rows[("r4","asymmetric","Band")][1]==512&&rows[("r4","asymmetric","C")][1]==1016&&
            rows[("r4","stress","Band")][1]==352&&rows[("r4","stress","C")][1]==160,"frozen r4");
        foreach(string line in File.ReadLines(root+@"lightnext-r6\evidence\synthetic\holdout-frames.csv").Skip(1))
        {
            var x=line.Split(',');
            Add("r6",x[0],"Band",x[9]!="",x[10]!="");
            Add("r6",x[0],"C",x[17]!="",x[18]!="");
        }
        Check(rows[("r6","lowStress","C")][1]==69&&rows[("r6","lowStress","Band")][1]==0,"frozen r6");
        foreach(var (key,a) in rows)output.WriteLine($"{key.Item1},{key.Item2},{key.Item3},{string.Join(',',a)}");
        var events=File.ReadLines(root+@"motionnext-r5\evidence\synthetic\holdout-events.csv").Skip(1)
            .Select(l=>l.Split(',')).Where(x=>x[11]=="C"&&x[13]=="1"&&x[14]=="1").ToArray();
        int hit=events.Sum(x=>int.Parse(x[17])),clean=events.Sum(x=>int.Parse(x[19]));
        Check(events.Length==76&&hit==44&&clean==14,"old event denominators");
        output.WriteLine($"r5,noWindow,C,{events.Length},{hit},{clean},{events.Length-hit},");
        Console.WriteLine("PASS existing nonpersonal ledgers: lightstudy r4, lightnext r6, motionnext r5");
    }

    private static void Gates()
    {
        var gen=new Patterns(false);
        var test=new Trial("gate","gate",new(88,31),new(88,31));
        var site=gen.Paint(test,0,false).Sites;
        using var log=Csv("gates","case,requests,badSource,face,site,age,bounds,movement,skipped,recovering,n,coverage,published,bandPairs,cPairs,cFour,cLongestMs");
        foreach(var (name,hz) in new[]{("steady60",30),("steady50",25),("steady30",30),("loss",30),("limited",30)})
        {
            long now=0;
            var eyes=new Eyes(1_000_000,5_000_000,()=>now,true);
            int number=0;
            for(int i=0;i<4*hz;i++)
            {
                long at=1_000_000+1_000_000L*i/hz;
                var key=new FrameKey(name=="steady60"?60:hz==25?50:30,i+1,at);
                var s=site with {Key=key,ReceivedUs=at+11_000};
                now=at+13_000;
                bool found=true,fresh=true;
                if(name=="loss")
                {
                    switch(i)
                    {
                        case 8:fresh=false;break;
                        case 24:s=s with {Left=null,Right=null};found=false;break;
                        case 40:s=s with {Right=null};break;
                        case >=56 and <=59:
                            s=s with {ReceivedUs=at+100_000-(i-56)*31_000};
                            now=s.ReceivedUs+1000;break;
                        case 72:s=s with {Left=s.Left!.Value with {Width=205}};break;
                        case 88:number++;break;
                        case 104:eyes.Break();break;
                    }
                }
                if(name=="limited"&&i%6==0)s=s with {Left=null};
                eyes.Observe(key,new Request(++number,s,found),fresh,default,gen.Pixels);
                if(i%8==7)Thread.Sleep(2);
            }
            var report=eyes.Read();var m=report.Loss;var q=report.Quality;var stats=report.Signals.Pair;
            Check(m.Requests==m.Excluded+q.Count,"gate conservation");
            if(name.StartsWith("steady",StringComparison.Ordinal))
                Check(q.Comparable&&m.Recovering==3&&q.Count==4*hz-3&&stats.C.Count==q.Count&&
                    stats.Band.Count==q.Count&&stats.C.Four==q.Count-3,"control coverage");
            if(name=="loss")Check(m.Source==1&&m.Face==1&&m.Site==1&&m.Movement==1&&m.Age==1&&
                m.Skipped==1&&m.Recovering==24&&q.Count==91,"loss accounting");
            if(name=="limited")Check(!q.Comparable&&q.Count==40&&stats.Count==0,"publication suppression");
            log.WriteLine($"{name},{m.Requests},{m.Source},{m.Face},{m.Site},{m.Age},{m.Bounds},{m.Movement},{m.Skipped},"+
                $"{m.Recovering},{q.Count},{F(q.Coverage)},{q.Comparable},{stats.Band.Count},{stats.C.Count},{stats.C.Four},{F(stats.C.LongestMs)}");
        }
        var edge=new Eyes(0,1_000_000,()=>21000,true);
        var border=site with {Key=new(30,1,1000),ReceivedUs=20000,
            Left=site.Left!.Value with {X=650},Right=site.Right!.Value with {X=10}};
        edge.Observe(border.Key,new(1,border),true,default,gen.Pixels);
        Check(edge.Read().Loss.Bounds==1,"one field outside");
        var up=Sites.Upright(new(30,1,1000),2000,new(1100,555,84),new(788,540,85),-22);
        var (sn,cs)=Math.SinCos(-22*Math.PI/180);
        // Sites.Upright takes the width on the half-resolution image.
        // TailPixels.Site maps x/y but takes width already in native pixels.
        var half=TailPixels.Site(1100,555,84,sn,cs);
        var p=TailPixels.Site(1100,555,168,sn,cs);
        Check(up.Left==new EyeSite(p.X,p.Y,p.Width)&&half.X==p.X&&half.Y==p.Y&&
            2*half.Width==p.Width,"inverse mapping");
        Console.WriteLine("PASS same center: upright width 84 -> native 168; Site(width=84) stays 84; Site(width=168) matches");
        var mirror=new Trial("mirror","mirror",new(50,22,Noise:2.8),new(103,37,Art:Art.Glint),Width:160);
        for(int i=0;i<16;i++)
        {
            var a=Signals.Measure(gen.Paint(mirror,i,false,true).Sites,gen.Pixels);
            var b=Signals.Measure(gen.Paint(mirror,i,true,true).Sites,gen.Pixels);
            Check(a.Left==b.Right&&a.Right==b.Left,"horizontal mirror "+i);
        }
        var track=new Signals();
        SignalEye valid=new(8,8,7,LightStudy.Failure.None);
        foreach(int t in new[]{1,50_001,100_001,150_001,200_002})track.Add(new(30,t,t),new(valid,valid));
        Check(track.Read().Pair.C.Four==1&&track.Read().Pair.Band.LongestMs==150,"50 ms boundary");
        Console.WriteLine("PASS linked Eyes and Signals, normalization, 16 true mirrors, publication, continuity");
    }
}
}
