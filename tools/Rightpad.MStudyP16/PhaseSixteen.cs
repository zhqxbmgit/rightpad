using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

// Supplemental probes only. The frozen P15 measurements are read by audit.py,
// without linking P15 scoring or changing the selected set.
internal static class PhaseSixteen
{
    private static readonly FirSpec B = FirSpec.All.Single(v=>v.Id=="B2-20-80");
    private static readonly (string Id,FirSpec? Fir)[] Paths =
        [("C-Z1",null),("M0",null),("Z-16",FirSpec.All.Single(v=>v.Id=="Z-16")),(B.Id,B)];
    private static Input At(int ms,Point2 p,Contact kind=Contact.Move) =>
        new(ms*1000L,ms*1000L,kind,(float)p.X,(float)p.Y);
    private static Point2 XY(Input i) => new(i.X,i.Y);
    private static void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidDataException(label);
    }
    private static StreamWriter FileFor(string name)=>new(File.Open(
        Path.Combine(TestPaths.EvidenceDirectory,name),FileMode.CreateNew,FileAccess.Write));

    private static void Boundaries()
    {
        using var output=FileFor("resets.jsonl");
        int count=0;
        foreach(int cut in new[]{9,12,17,23,36,56,72,87,88,96,200})
        foreach(string kind in new[]{"cancel","new-run","replace"})
        {
            int start=cut+(kind=="cancel"?4:0);
            ulong run=kind=="new-run"?2UL:1UL;
            Input[] next=[At(start,new(117,-81),Contact.Down) with {Run=run},
                At(start+8,new(117,-81.5),Contact.Up) with {Run=run}];
            List<Input> p=[At(0,default,Contact.Down),At(8,new(20,0),kind=="replace"?Contact.Move:Contact.Up)];
            if(kind=="cancel") p.Add(At(cut,default,Contact.Cancel));
            p.AddRange(next);
            var replay=Replay14.Play(p,B);
            var isolated=Replay14.Play(next,B);
            var suffix=replay.Events.Where(e=>e.AtUs>=cut*1000L).ToArray();
            Check(suffix.SequenceEqual(isolated.Events) && suffix.All(e=>e.X==0) &&
                suffix.Sum(e=>e.Y)==-7 && replay.CompletedUs.Last()==isolated.CompletedUs.Last(),"reset leak");
            output.WriteLine(JsonSerializer.Serialize(new {cut,kind,suffix}));
            count++;
        }
        int attempts=0;
        try
        {
            Replay14.Play([At(0,default,Contact.Down),At(8,new(20,0),Contact.Up)],B,
                submit:(_,_)=>{if(++attempts==3) throw new IOException("P16 simulated fault");});
            throw new InvalidDataException("expected throw");
        }
        catch(IOException e) when(e.Message=="P16 simulated fault") {}
        var still=Replay14.Play([At(0,default,Contact.Down),At(5000,default,Contact.Up)],B);
        Check(attempts==3 && still.Events.Length==0 && still.CompletedUs.Single()>=5000000,"idle or recovery");
        Console.WriteLine($"PASS {count} B2 boundaries, third-submit fault, 5 s stationary hold on clean instance");
    }

    private static void Corrections()
    {
        using var writer=FileFor("micro.jsonl");
        int count=0;
        foreach(int speed in new[]{40,100,220})
        for(int a=0;a<8;a++)
        for(int index=0;index<20;index++)
        foreach(double size in new[]{.25,.5,1,2.93})
        foreach(int rest in size==.25 ? new[]{-1,0,40,80} : new[]{-1})
        {
            // Move the plateau by [0,0.95] count per active axis, with exact P15 fixtures at index 0.
            double radians=a*Math.PI/4;
            Point2 u=new(Math.Cos(radians),Math.Sin(radians));
            double offset=index/20d/15/Math.Max(Math.Abs(u.X),Math.Abs(u.Y));
            List<Input> input=[At(0,default,Contact.Down)];
            for(int t=8;t<=320;t+=8) input.Add(At(t,u*(speed*t/1000d+offset*t/320)));
            var origin=XY(input[^1]);
            input.Add(At(620,origin));
            for(int t=8;t<=40;t+=8) input.Add(At(620+t,origin-u*(size*t/40)));
            var target=XY(input[^1]);
            if(rest>=0)
            {
                if(rest!=0) input.Add(At(660+rest,target));
                for(int t=8;t<=40;t+=8) input.Add(At(660+rest+t,target+(origin-target)*(t/40d)));
            }
            input.Add(At((int)(input[^1].StampUs/1000)+300,XY(input[^1]),Contact.Up));
            foreach(var (id,fir) in Paths)
            {
                Point2 initial=default,integer=default;
                long? floatAt=null,halfAt=null,first=null;
                double maxP=0,maxI=0;
                void Watch(Frame14 f)
                {
                    if(f.AtUs==620000) {initial=f.P;integer=f.I;}
                    if(f.AtUs<620000) return;
                    double progress=(initial-f.P).Dot(u),visible=(integer-f.I).Dot(u);
                    if(progress>1e-7) floatAt??=f.AtUs;
                    if(progress>=size*7.5-1e-6) halfAt??=f.AtUs;
                    if(visible>1e-7) first??=f.AtUs;
                    maxP=Math.Max(maxP,progress);
                    maxI=Math.Max(maxI,visible);
                }
                var trace=Replay14.Play(input,fir,cinematic:id=="C-Z1",observe:Watch);
                var pos=new Point2(trace.Events.Sum(e=>e.X),trace.Events.Sum(e=>e.Y));
                var err=pos-XY(input[^1])*15;
                Check(trace.CompletedUs.Length==1 && (id=="C-Z1" ||
                    Math.Max(Math.Abs(err.X),Math.Abs(err.Y))<1),"endpoint");
                writer.WriteLine(JsonSerializer.Serialize(new {id,speed,angle=45*a,index,size,rest,
                    origin,target,initial,integer,floatMs=(floatAt-628000)/1000d,halfMs=(halfAt-628000)/1000d,
                    firstMs=(first-628000)/1000d,maxP,maxI,pos}));
                count++;
            }
        }
        Console.WriteLine($"PASS {count} supplemental correction traces");
    }

    public static int Main(string[] args)
    {
        if (args is not ["--m-study-p16"]) return 2;
        try
        {
            if(PhaseFourteen.Main(["--m-study-p14"])!=0) return 1;
            Boundaries();
            Corrections();
            return 0;
        }
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
}
