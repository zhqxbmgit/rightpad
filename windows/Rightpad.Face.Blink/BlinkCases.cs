using Rightpad.Face.Demonstration;
using static Rightpad.Face.EyeActions.Checks;
using Step=Rightpad.Face.Tcn.Phase;

namespace Rightpad.Face.EyeActions;

internal static class BlinkCases
{
    private static readonly Position Center=new(new(800,500),new(1100,500));
    private static Position Shift(double n)=>new(new(800+n,500),new(1100+n,500));
    private static readonly Supports Head=new(new(690,510),new(1210,510),new(950,520),new(950,290));
    private static readonly Plan Both=new(Plan.DefaultTaps.LeftEye with {Mode=Hold},
        Plan.DefaultTaps.RightEye with {Mode=Hold},new());

    private sealed class Run : IDisposable
    {
        internal long At=1_000_000,N;
        internal readonly Session S;
        internal readonly BlinkGuard? Guard;
        internal View V=>S.Read();
        internal RecoveryInfo Info=>S.ContinuityReport();
        internal Run(bool filter=true)
        {
            S=new Session(()=>At);
            S.EnableContinuity();
            if(filter)Guard=new(S);
            Assert(S.Apply(V.Version,Both) && S.Resume(V.Version),"blink start");
            Rest(6);
        }

        internal Ticket Feed(Step step=Step.Rest,Loss why=Loss.None,Position? eyes=null,
            Supports? face=null,bool clipped=false,int us=20_000)
        {
            At+=us;
            S.Pulse(V.Version);
            var key=new Ticket(1,++N,At,N,(int)(N%3));
            var p=eyes??Center;
            if(why==Loss.None && Guard?.Withhold(key,p,clipped?null:face??Head)==true) why=Loss.Crop;
            S.Present(Examples.Generate(V.Version,key,step),p,why);
            return key;
        }
        internal void Rest(int n) {while(n-->0)Feed();}
        internal void Missing()=>Feed(why:Loss.NoFace);
        internal void CloseEye(Step eye)
        {
            for(int i=0;i<4;i++) Feed(eye);
            Assert(V.Any,"hold before interruption");
        }
        public void Dispose() {Guard?.Clear();S.Dispose();}
    }

    private static void Match()
    {
        foreach(bool enabled in new[]{false,true})
        {
            using var r=new Run(enabled);
            r.CloseEye(Step.Left);
            r.Missing();
            Assert(!r.V.Any && r.V.Target==0,"release on first missed face");
            int clean=r.S.Summary().Frames;
            r.Feed(Step.Right,eyes:Shift(66));
            r.Feed(Step.Right);
            r.Feed(Step.Right);
            r.Feed(Step.Block);
            r.Rest(3);
            Assert(!r.V.Any && r.V.Target==0 && r.S.Summary().Frames==clean,"silent until neutral");
            r.Feed();
            if(!enabled)
            {
                Assert(r.Info.Manual==1 && r.V.Confirmation!=null && r.Info.Automatic==0,"baseline manual");
                continue;
            }
            Assert(r.Guard!.Returning==1 && r.Info is {Automatic:1,Manual:0,Requests:0} &&
                r.V is {Any:false,Target:1,Changes:2} && r.S.Summary().Frames==clean,"clean re-entry");
            r.Rest(5);
            r.CloseEye(Step.Right);
            r.Feed(Step.Block,eyes:new(Center.A,new(1050,500)));
            Assert(!r.V.Any && r.Guard.BeforeGap==1,"discard before anchor contamination");
            r.Missing();r.Rest(5);
            Assert(r.Info.Automatic==2 && r.V.Changes==4,"scale glitch then blink");
            r.Missing();r.Feed(eyes:Shift(-42));r.Feed(eyes:Shift(42));
            Assert(r.Guard.Adjacent==1 && r.Info.Manual==0,"opposite marginal offsets");
            r.Rest(5);
            Assert(r.Info is {Automatic:3,Manual:0,Requests:0} && !r.V.Any,"recovery after oscillation");
            for(int i=0;i<8;i++)r.Feed(Step.Block);
            r.Rest(6);
            Assert(r.Info.Episodes==3 && r.V.Changes==4,"bilateral veto alone does not lose target");
        }
        Console.WriteLine("PASS BLINK matched missing + displaced eye return, pre-gap distortion, oscillation and bilateral veto");
    }

    private static void Safety()
    {
        foreach(var (name,eyes,head,clip,why) in new (string,Position,Supports,bool,Loss)[]{
            ("bridge",Shift(66),Head with {Bridge=new(985,520)},false,Loss.None),
            ("temple",Shift(66),Head with {Right=new(640,490)},false,Loss.None),
            ("top",Shift(66),Head with {Top=new(980,290)},false,Loss.None),
            ("missing",Shift(66),Head,true,Loss.None),
            ("invalid",Shift(66),Head with {Top=new(double.NaN,290)},false,Loss.None),
            ("large",Shift(100),Head,false,Loss.None),
            ("multi",Center,Head,false,Loss.Ambiguous),
            ("id",Center,Head,false,Loss.Changed),
            ("jump",Center,Head,false,Loss.Jump),
            ("order",Center,Head,false,Loss.Invalid)})
        {
            using var r=new Run();
            r.CloseEye(Step.Right);r.Missing();
            r.Feed(Step.Rest,why,eyes,head,clip);
            r.Rest(8);
            Assert(r.Info is {Automatic:0,Manual:1} && r.V.Confirmation!=null && !r.V.Any,"manual "+name);
            var stale=r.V.Confirmation!.Value;
            r.Missing();r.Rest(3);
            var newest=r.Feed();
            Assert(!r.S.ConfirmFresh(stale,newest) && r.S.ConfirmFresh(r.V.Confirmation!.Value,newest) &&
                r.V.Target==1 && !r.V.Any,"stale then fresh "+name);
        }
        using(var r=new Run())
        {
            r.Feed(clipped:true);r.Missing();
            r.Feed(eyes:Shift(65));r.Rest(6);
            Assert(r.Info.Manual==1 && r.Guard!.WithoutSupport==1,"cannot reuse previous support");
        }
        using(var r=new Run())
        {
            // A discarded duplicate racing the observer cannot replace the
            // trusted head with a different set of landmarks.
            var replay=new Ticket(1,r.N,r.At,r.N,(int)(r.N%3));
            Assert(!r.Guard!.Withhold(replay,Center,null),"ignore duplicate");
            r.Missing();
            r.Feed(eyes:Shift(61));
            r.Rest(5);
            Assert(r.Info.Automatic==1 && r.Guard.Returning==1,"no duplicate contamination");
            r.Guard.Clear();
            r.Missing();r.Feed(eyes:Shift(61));r.Rest(5);
            Assert(r.Info.Manual==1 && r.Info.Automatic==1,"clearing removes prior geometry");
        }
        foreach(int edge in new[]{499999,500000})
        {
            using var r=new Run();
            r.Missing();
            for(int i=0;i<20;i++)r.Feed(eyes:Shift(66));
            r.Feed(us:edge-460000);
            r.Rest(4);
            Assert(edge<500000 ? r.Info.Automatic==1 && r.Info.Requests==0 :
                r.Info.ManualCauses[(int)Recheck.Timeout]==1 && r.V.Confirmation!=null,
                "original time bound");
        }
        using(var r=new Run())
        {
            r.Missing();
            for(int i=0;i<30;i++)r.Feed(eyes:Shift(66));
            r.Rest(8);
            Assert(r.Info.Manual==1 && r.Info.Automatic==0 && r.V.Confirmation!=null,"persistent drift");
        }
        using(var r=new Run())
        {
            r.Missing();r.Feed(eyes:Shift(64));r.Rest(2);
            r.S.Interrupt(Cause.Paused);
            Assert(r.S.Resume(r.V.Version),"user resume");
            r.Rest(8);
            Assert(r.Info.Automatic==0 && r.V.Confirmation!=null,"explicit pause cannot become recovery");
        }
        Console.WriteLine("PASS BLINK anchor disagreement, missing data, large jump, ambiguity, old click, timeout at 500ms, pause");
    }

    private static void Duration()
    {
        using var r=new Run();
        var at=r.At;
        for(int i=0;i<1800;i++)
        {
            var side=i%2==0?Step.Left:Step.Right;
            for(int j=0;j<50;j++)
            {
                var prediction=j is >=5 and <13 ? side : j is 13 or 14 ? Step.Block : Step.Rest;
                var loss=j>=9 && j<10+i%3?Loss.NoFace:Loss.None;
                int delta=(61+i%29)*(i%2==0?1:-1);
                var eyes=j==12 ? Shift(delta) : Center;
                var head=Head with {Bridge=new(950+i%13-6,520+j%9-4),Top=new(950,290+i%17-8)};
                r.Feed(prediction,loss,eyes,head);
                if(j==8)Assert(r.V.Any,"expected hold");
                if(j>=9)Assert(!r.V.Any,"no replay");
                Assert(r.V.Confirmation==null && r.V.Phase==Phase.Running,"no manual wait");
            }
        }
        var total=r.S.Summary();
        Assert(r.At-at==1_800_000_000 && total is {Complete:true,L.Holds:900,R.Holds:900} &&
            r.Guard!.Returning==1800 && r.Info is {Episodes:1800,Automatic:1800,Manual:0,Requests:0} &&
            r.V.Changes==3600,"long blink stream");
        Console.WriteLine("PASS BLINK virtual 30min / 90000 frames / 1800 noisy returns / 1800 releases / 1800 auto / 0 requests");
    }

    internal static void Verify()
    {
        Match();
        Safety();
        Duration();
    }
}
