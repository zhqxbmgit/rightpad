using System.Globalization;
using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.PhaseStudy;

internal static class Program
{
    private static void Require(bool ok,string why)
    {
        if (!ok) throw new InvalidDataException(why);
    }

    private static List<Step> Run(Test test, byte[] raw, string suite)
    {
        var original=new Lane(false);
        var column=new Lane(true);
        var a=new Reopening();
        var b=new Reopening();
        var data=new List<Step>();
        (Band, Band) Measure(Input frame)
        {
            double x=frame.Left.X-frame.Right.X, y=frame.Left.Y-frame.Right.Y;
            double d=Math.Sqrt(x*x+y*y);
            return (Band.Read(raw,frame.Left,x/d,y/d),Band.Read(raw,frame.Right,x/d,y/d));
        }
        var start=test.Paint(0,0);
        var (l,r)=Measure(start);
        for (int ms=-3000; ms<=0; ms+=30)
        {
            var one=original.Feed(ms,12,raw,start,l,r);
            var two=column.Feed(ms,12,raw,start,l,r);
            Require(one==two && one.Lit==Side.None,"opening");
            a.Observe(ms,start,l,r,one);
            b.Observe(ms,start,l,r,two);
        }
        for (int i=1,ms=0; ms<test.Duration; i++)
        {
            ms+=suite switch
            {
                "dev"=>20, "check"=>(i%3) switch {0=>26,1=>19,_=>23},
                _=>(i%4) switch {0=>17,1=>24,2=>21,_=>18}
            };
            int lag=suite switch { "dev"=>12, "check"=>11+2*(i%3), _=>9+3*(i%4) };
            var input=test.Paint(i,ms);
            (l,r)=Measure(input);
            var one=original.Feed(ms,lag,raw,input,l,r);
            var two=column.Feed(ms,lag,raw,input,l,r);
            Require(original.Read(ms+100)==Side.None && column.Read(ms+100)==Side.None,"age");
            var x=a.Observe(ms,input,l,r,one);
            var y=b.Observe(ms,input,l,r,column.FixedOriginal?one:two);
            if (column.FixedOriginal) Require(x==y,"fallback diverged");
            data.Add(new(ms,ms+lag,x,y,column.FixedOriginal,input.L,input.R,l.Height,r.Height));
        }
        return data;
    }

    private static void Study(string suite,byte[] raw,IEnumerable<Test> tests)
    {
        using var events=new StreamWriter(new FileStream(suite+"-events.csv",FileMode.CreateNew));
        using var frames=new StreamWriter(new FileStream(suite+"-frames.csv",FileMode.CreateNew));
        events.WriteLine(Analysis.Header);
        frames.WriteLine(Analysis.Trace);
        var seen=new Dictionary<string,List<Step>>();
        int prefixes=0,aliases=0,gaps=0;
        foreach (var test in tests)
        {
            var data=Run(test,raw,suite);
            if (test.Link!="")
            {
                var reference=seen[test.Link];
                if (test.Group=="Alias")
                {
                    Require(data.SequenceEqual(reference),"alias");
                    aliases++;
                }
                else
                {
                    int n=data.TakeWhile(x=>x.At<=test.On+(suite=="check"?225:205)).Count();
                    Require(n>0 && reference.Take(n).SequenceEqual(data.Take(n)),"prefix "+test.Id);
                    Require(reference.Zip(data).Skip(n).Any(p=>p.First.ScoreL!=p.Second.ScoreL ||
                        p.First.ScoreR!=p.Second.ScoreR),"missing delayed input "+test.Id);
                    prefixes++;
                }
            }
            if (test.Fault>0)
            {
                var gap=data.First(s=>s.At>=test.Fault);
                Require(!gap.Original.Usable && !gap.Fixed.Usable &&
                    data.Where(s=>s.At>=test.Fault && s.At<test.Fault+90)
                        .All(s=>s.Original.Base==Side.None && s.Fixed.Base==Side.None),"gap");
                gaps++;
            }
            Analysis.Write(test,data,events,frames);
            seen.Add(test.Id,data);
        }
        if (suite=="edge") Require(seen.Count==96,"edge cases");
        else if (suite=="new") Require(seen.Count==168,"new cases");
        else Require(seen.Count==274 && aliases==4 && prefixes==4 && gaps==4,"legacy cases");
        Console.WriteLine($"PASS {suite} cases={seen.Count} frames={seen.Values.Sum(d=>d.Count)} gaps={gaps} aliases={aliases} prefixes={prefixes}");
    }

    private static void Checks()
    {
        static Band BandOf(int height,int count=25,double width=160) =>
            new(10,width,Enumerable.Range(0,25).Select(i=>i<count?height:0).ToArray());
        var narrow=BandOf(10);
        var wider=BandOf(11);
        Require(Reopening.Direction(narrow,BandOf(12,12))==0 &&
            Reopening.Direction(narrow,BandOf(12,13))==1 && Reopening.Direction(wider,narrow)==-1 &&
            Reopening.Direction(narrow,BandOf(11,25,176))==0,"paired support");
        var f=new Reopening();
        Output Feed(int ms,int score,Band strip,Side lit,bool valid=true)=>
            f.Observe(ms,new(default,default,score,10),strip,narrow,new(lit,true,valid,10,10));
        Feed(1,10,wider,Side.None);
        Feed(21,50,narrow,Side.None);
        Require(Feed(71,49,wider,Side.Left).Return==Side.None,"50ms");
        Require(Feed(91,50,narrow,Side.Left).Return==Side.None,"relight");
        Feed(111,50,narrow,Side.None);
        Require(Feed(162,49,wider,Side.Left).Return==Side.Left,"51ms");
        Require(Feed(182,48,wider,Side.Left).Return==Side.Left,"score alone");
        Require(Feed(202,49,wider,Side.None,false)==default,"unavailable");
        Require(Feed(222,46,BandOf(13),Side.Left).Return==Side.Left,"history survived gap");
        bool rejected=false;
        try { Feed(222,45,wider,Side.Left); } catch (InvalidDataException) { rejected=true; }
        Require(rejected,"duplicate");
        foreach (int drop in new[]{7,8})
        {
            f=new Reopening();
            Feed(10,10,wider,Side.None);
            Feed(30,50,narrow,Side.Left);
            var relax=Feed(50,50-drop,wider,Side.Left);
            Require(relax.Return==Side.None && relax.Onset==Side.Left &&
                relax.Guarded==(drop==8?Side.None:Side.Left),"release threshold");
            Require(Feed(70,50,narrow,Side.Left).Guarded==relax.Guarded,"guard resumed");
            Feed(90,10,wider,Side.None);
            Require(Feed(110,50,narrow,Side.Right).Guarded==Side.Right,"failed to rearm");
        }
        Console.WriteLine("PASS index overlap, scale, age window, missing frame, order and no relight");
    }

    public static int Main(string[] args)
    {
        if (args is not ["--develop" or "--full"] || Path.GetFileName(Environment.CurrentDirectory)!="synthetic") return 2;
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        Checks();
        foreach (bool check in new[]{false,true})
        {
            var p=new Patterns(check);
            Study(check?"check":"dev",p.Raw,p.Generate());
        }
        var c=new Challenges();
        Study("new",c.Raw,c.Cases());
        if (args[0]=="--full") Study("edge",c.Raw,c.Cases(edge:true));
        return 0;
    }
}
