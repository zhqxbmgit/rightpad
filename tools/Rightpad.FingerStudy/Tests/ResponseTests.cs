namespace Rightpad.FingerStudy.Tests;

internal static partial class Program
{
    private static void TestV2A()
    {
        var v1 = PersonalStick.V1;
        var v2 = PersonalStick.V2A;
        double East(double travel) => v2.Map(travel*10,0).X;
        double[] percent = [0,5,9.625,13.5,17,20.5,24,28.25,34,40.5,47,53.5,59.625,65];
        for (int i=0; i<percent.Length;i++)
            Check(Math.Abs(East(i*.05)*100-percent[i])<1e-10,"V2-A reference point "+(5*i)+"%");
        Check(East(1e-10)>0 && East(1)==1 && East(2)==1,"V2-A tiny motion and immediate full scale");
        const double eps=1e-6;
        foreach(var x in new[]{.05,.15,.30,.40,.55,.65})
        {
            double left=(East(x)-East(x-eps))/eps;
            double right=(East(x+eps)-East(x))/eps;
            Check(Math.Abs(right-left)<1e-5,"V2-A slope continuity at "+x);
        }
        double last=0;
        for(int i=1; i<=10000; i++)
        {
            double y=East(i/10000.0);
            double slope=10000*(y-last);
            if (!(slope>=.7-1e-9 && slope<=1.3+1e-9))
                throw new Exception("V2-A slope outside range at "+i);
            last=y;
        }
        Check(true,"V2-A monotonic, bounded local sensitivity over 10000 steps");
        double[] samples = [.001,.04,.08,.12,.2,.35,.5,.59,.64,.66,.8,1,1.2];
        for (int i=0;i<3600;i++)
        {
            double a=i*Math.PI/1800;
            if(v1.FullTravel(a)!=v2.FullTravel(a)) throw new Exception("directional travel changed");
            foreach (double input in samples)
            {
                double r=input*v1.FullTravel(a);
                double x=Math.Cos(a)*r,y=Math.Sin(a)*r;
                var old=v1.Map(x,y);
                var current=v2.Map(x,y);
                var expected=new StickPoint(East(input)*Math.Cos(a),East(input)*Math.Sin(a));
                if (!(current.Distance(expected)<1e-12) || ((input<=.05 || input>=.65) && current!=old))
                    throw new Exception("V2-A direction, radial response or limits at "+i+" / "+input);
            }
        }
        Check(true,"V2-A polar mapping at 3600 angles, exact V1 paths in unchanged ranges");

        for(int n=1;n<=24;n++)
        {
            var baseline=new StickRun(Display,n,true,StickLayout.Personal);
            var orderA=new StickRun(Display,n,true,StickLayout.PersonalV2AOrderA);
            baseline.Show(0);
            orderA.Show(0);
            Check(PersonalStick.For(StickLayout.PersonalV2AOrderA)==v2 &&
                baseline.Direction==orderA.Direction && baseline.Goal==orderA.Goal &&
                baseline.Percent.SequenceEqual(orderA.Percent),"V2-A same response, original V1 order A "+n);
            var a=new StickRun(Display,n,true,StickLayout.PersonalB);
            var b=new StickRun(Display,n,true,StickLayout.PersonalV2A);
            a.Show(0);
            b.Show(0);
            Check(a.Direction==b.Direction && a.Goal==b.Goal && a.Percent.SequenceEqual(b.Percent),
                "V2-A identical target and order B "+n);
        }

        var run=new StickRun(Display,1,true,StickLayout.PersonalV2A);
        var free=new StickPractice(Display,v2);
        var trace = new[] { Finger(0,ActionKind.Down),Finger(10,ActionKind.Move,200),
            Finger(12,ActionKind.Move,-180),Finger(15,ActionKind.Move,200),
            Finger(16,ActionKind.Move,500), Finger(25,ActionKind.Move,0,560), Finger(30,ActionKind.Up,0,560) };
        var live=new List<StickPoint>();
        foreach(var sample in trace)
        {
            run.Receive(sample);
            free.Receive(sample);
            if(free.Current!=run.Current) throw new Exception("practice and guided output differ");
            live.Add(run.Current);
        }
        var record=run.Finish();
        Check(Math.Abs(live[1].X-.17)<1e-12 && Math.Abs(live[2].X+.17)<1e-12 &&
            live[3]==live[1] && Math.Abs(live[4].X-.47)<1e-12 && live[^1]==default &&
            record.Personal!.Output.SequenceEqual(live) && record.Personal.Profile==v2 && !record.Complete,
            "V2-A no lag on reversal, saved early-lift trace equals practice and live guided samples");

        // 35% travel becomes 28.25%, so dwell must test the output position.
        var hold=new StickRun(Display,1,true,StickLayout.PersonalV2A);
        hold.Show(0);
        hold.Receive(Finger(0,ActionKind.Down));
        hold.Receive(Finger(10,ActionKind.Move,350));
        hold.Tick(10);
        hold.Tick(189);
        Check(hold.Inside && hold.HoldStart==null,"V2-A 180 ms dwell uses curved position");
        hold.Tick(190);
        for(int t=290;t<=2190;t+=100)hold.Tick(t);
        hold.Receive(Finger(2200,ActionKind.Move,500));
        hold.Receive(Finger(2220,ActionKind.Up));
        var held=hold.Finish();
        Check(held.Tolerance==.10 && held.FullPx==10 && held.LiftCueMs==2190 &&
            held.Stages[0].HoldMs==190 && held.Personal is {StayedInside:true,ExitAfterCue:true}
            && Math.Abs(held.Personal.MeanPercent!.Value-28.25)<1e-10,
            "V2-A unchanged target tolerance and two seconds, post-cue change excluded");
    }
}
