using System.Globalization;
using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.PhaseStudy;

using Rightpad.Face.ConfirmStudy;

namespace Rightpad.Face.DynamicsStudy;

internal static class Program
{
    private static StreamWriter New(string name) => new(new FileStream(name+".csv",FileMode.CreateNew));
    private static int Main(string[] args)
    {
        if (args is not ["--develop" or "--full"] || Path.GetFileName(Environment.CurrentDirectory)!="synthetic") return 2;
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Checks();
        Run("public",false,Trial.Public());
        if(args[0]=="--full") Run("fresh",true,Trial.Fresh());
        return 0;
    }
    private static void Checks()
    {
        foreach(Method m in Enum.GetValues<Method>())
        {
            var d=new Dynamics(m);
            Side Next(int at,double closure,int age=10,bool valid=true) =>
                d.Feed(new(at,at+age,valid,new(closure*85,closure),default));
            for(int i=0;i<15;i++) Next(20*i,i<4?0:.42);
            if(d.Lit!=Side.Left || Next(300,.42,100)!=Side.None) throw new InvalidDataException("expiry");
            for(int t=420;t<=600;t+=20)
                if(Next(t,.42)!=Side.None) throw new InvalidDataException("gap rearm");
            for(int t=620;t<=960;t+=20) Next(t,t<690?0:.43);
            if(d.Lit!=Side.Left || Next(980,.43,10,false)!=Side.None) throw new InvalidDataException("missing");
            bool rejected=false;
            try { Next(980,0); } catch(InvalidDataException) { rejected=true; }
            if(!rejected) throw new InvalidDataException("duplicate");
        }
        Console.WriteLine("PASS expiration, missing, recovery, no bridging and duplicate checks");
    }
    private static void Run(string name,bool fresh,IEnumerable<Trial> trials)
    {
        using var frames=New(name+"-frames");
        using var labels=New(name+"-labels");
        frames.WriteLine("id,at,now,usable,base,widening,fallback,scoreL,scoreR,bandL,bandR,Level,Wait,Own,Motion");
        labels.WriteLine("id,group,pace,light,index,on,open,end,expected,lead,fault,faultAt,faultNow,link,until");
        var surface=new Surface();
        int count=0,n=0,actions=0;
        foreach (var trial in trials)
        {
            var scene=trial.Scene;
            var baseline=new Opening();
            var detectors=Enum.GetValues<Method>().Select(m=>new Dynamics(m)).ToArray();
            count++;
            var original=new Lane(false);
            var columns=new Lane(true);
            var newGate=new Reopening();
            bool? fallback=null;
            int faultAt=-1,faultNow=-1;

            void Feed(int at,int now,bool missing)
            {
                var input=surface.Paint(scene,at,missing);
                double x=input.Left.X-input.Right.X,y=input.Left.Y-input.Right.Y;
                double length=Math.Sqrt(x*x+y*y);
                var a=Band.Read(surface.Raw,input.Left,x/length,y/length);
                var b=Band.Read(surface.Raw,input.Right,x/length,y/length);
                var u=original.Feed(at,now-at,surface.Raw,input,a,b);
                var v=columns.Feed(at,now-at,surface.Raw,input,a,b);
                if (u.Ready) fallback??=columns.FixedOriginal;
                if (fallback.HasValue && fallback.Value!=columns.FixedOriginal)
                    throw new InvalidDataException("changed opening choice");
                var selected=columns.FixedOriginal?u:v;
                var two=newGate.Observe(at,input,a,b,selected);
                if(at<0) { baseline.Sample(input,u); return; }
                if(at==0) baseline.Freeze();
                var p=baseline.Read(at,now,input,selected);
                if (p.Valid!=two.Usable) throw new InvalidDataException("opening mismatch");
                var results=detectors.Select(d=>d.Feed(p)).ToArray();
                if(!p.Valid && results.Any(s=>s!=Side.None)) throw new InvalidDataException("invalid pair");
                frames.WriteLine(string.Join(",",count,at,now,two.Usable,two.Base,two.Widening,columns.FixedOriginal,
                    p.L.Score,p.R.Score,p.L.Band,p.R.Band,string.Join(",",results)));
                n++;
            }
            for (int at=-3000;at<=0;at+=50) Feed(at,at+9,false);
            foreach (var (at,now,faulted) in trial.Schedule(fresh))
            {
                if (faulted) { faultAt=at; faultNow=now; }
                Feed(at,now,faulted && scene.Fault==Fault.Missing);
            }
            if ((faultAt<0)!=(scene.Fault==Fault.None)) throw new InvalidDataException("fault scheduling");
            for (int j=0;j<trial.Intervals.Length;j++)
            {
                var m=trial.Intervals[j];
                Side lead=m.Side>0?Side.Left:Side.Right;
                var expected=scene.Negative?Side.None:lead;
                int end=j+1<trial.Intervals.Length?trial.Intervals[j+1].On:scene.Limit+150;
                labels.WriteLine($"{count},{scene.Name},{scene.Pace},{scene.Light},{j},{m.On},{m.Open},{end},{expected},{lead},{scene.Fault},{faultAt},{faultNow},{trial.Link},{trial.Until}");
                actions++;
            }
        }
        if (count!=(fresh?288:252)) throw new InvalidDataException("missing cases");
        Console.WriteLine($"PASS {name} synthetic series={count} intervals={actions} sampledPairs={n} changingOpeningPairs={60*count}");
    }
}
