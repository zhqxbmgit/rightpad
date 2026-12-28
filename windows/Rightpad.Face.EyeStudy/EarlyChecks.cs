using static Rightpad.Face.EyeStudy.Fixtures;
using static Rightpad.Face.EyeStudy.Checks;

namespace Rightpad.Face.EyeStudy;

internal static class EarlyChecks
{
    // Synthetic offsets deliberately include a higher ordinary right blink
    // and a higher ordinary left squint. No user trace is reconstructed.
    internal static Signals Input(long ms,double l=0,double r=0,double blink=-12,double squint=21)
    {
        double b=21+Math.Max(l,r)*.55, s=31+Math.Max(l,r)*.22;
        return new(At(ms,l,r),b+blink/2,b-blink/2,s+squint/2,s-squint/2);
    }

    internal static Signals[] Calibration(int count=5)
    {
        List<Signals> data=[];
        void Add(double l,double r,double b=-12,double s=21) => data.Add(Input(17*data.Count,l,r,b,s));
        for(int i=0;i<count;i++)
        {
            Add(0,0);
            Add(42,46);
            Add(63-i,70,-10-i,18+2*i);
            Add(81-2*i,90,-10-i,18+2*i);
            Add(35,78,-20,35);
            Add(0,0);
        }
        return data.ToArray();
    }

    internal static (DirectionStudy Baseline,EarlyStudy Model) Fit(Signals[]? reference=null,int rest=60)
    {
        var natural=reference ?? Calibration();
        var geometry=new DirectionStudy(Rest(rest),natural.Select(x=>x.Frame));
        return (geometry,new EarlyStudy(geometry,natural));
    }

    private static void RejectOrder(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("order accepted");
    }

    internal static void Run()
    {
        var (_,model)=Fit();
        Require(model.Support(0)==5 && model.Support(1)==5,"completed cycles");
        static Signals Right(long t)=>Input(t,58,90,-17,20);
        static Signals Left(long t)=>Input(t,85,86,-5,37);
        static Signals Lost(long t)=>Right(t) with { Frame=At(t,58,90) with { Right=default } };
        static Signals Third(long t)
        {
            var s=Right(t);
            return s with {Frame=s.Frame with {Right=s.Frame.Right with {C=-.1}}};
        }

        static Decision End(EarlyStudy m,params Signals[] frames)
        {
            var t=m.Start(Variant.SquintAssist);
            // LINQ can optimize Select(...).Last() to evaluate only the last frame.
            Decision last=default;
            foreach (var signal in frames) last=t.Step(signal);
            return last;
        }
        var open=Input(0);
        Require(End(model,Right(0),Right(40),Right(80)).Reason==Gate.NoRest,"initial rest");
        Require(End(model,open,Right(20),Right(60),Right(89)).Reason==Gate.Accumulating,"69 ms");
        Require(End(model,open,Right(20),Right(60),Right(90)).Candidate==Side.Right,"70 ms");
        foreach(int lead in new[]{29,30})
        {
            var check=model.Start(Variant.RightLead);
            check.Step(open);
            check.Step(Input(10,20,41,-17));
            check.Step(Right(10+lead));
            check.Step(Right(50+lead));
            var d=check.Step(Right(80+lead));
            Require(d.Reason==(lead==29 ? Gate.NoLead : Gate.Right),"lead 29/30");
        }
        Require(End(model,open,Left(20),Left(60),Left(90)).Candidate==Side.Left,"relative left");
        Require(End(model,open,Input(20,85,86,-5,23)).Reason==Gate.SquintOverlap,"ordinary squint");
        Require(End(model,open,Input(20,85,86,-11,42)).Reason==Gate.BlinkOverlap,"squint alone");
        Require(End(model,open,Input(20,58,90,-4)).Reason==Gate.BlinkOverlap,"right guard");
        Require(End(model,open,Input(20,40,41)).Reason==Gate.Shallow,"shallow");
        Require(End(model,open,Input(20,75,90)).Reason==Gate.Natural,"ordinary envelope");
        Require(End(model,open,Input(20,67,90,-17),Input(60,67,90,-17),
            Input(100,67,90,-17)).Reason==Gate.WeakAverage,"weak integrated lead");
        Require(End(model,open,Right(20),Right(71),Right(110)).Reason==Gate.Gap,"51 ms gap");
        Require(End(model,open,Right(20),Right(70),Right(90)).Candidate==Side.Right,"50 ms allowed");
        Require(End(model,open,Right(20),Lost(40),Right(60),Right(100)).Reason==Gate.Missing,"no bridging");
        Require(End(model,open,Right(20),Lost(40),Input(60),Left(80),Left(120),Left(160)).Candidate==Side.Left,
            "rest after loss");
        Require(End(model,open,Left(20),Left(40) with {SquintL=-1}).Reason==Gate.MissingSquint,"missing squint");
        Require(End(model,open,Left(20),Left(40) with {SquintR=double.NaN},Left(60),Left(100)).Candidate==Side.None,
            "squint interruption");
        Require(End(model,open,Left(20) with {BlinkR=double.NaN},Left(40)).Reason==Gate.InvalidBlink,"invalid blink");
        Require(End(model,open,Right(20),Input(40,92,95),Right(60)).Reason==Gate.BothClosed,"bilateral");
        Require(End(model,open,Right(20),Input(40,45,90),Right(60)).Reason==Gate.Reopening,"companion recovery");
        Require(End(model,open,Input(20,66,43,-4),Input(40,67,95,-18)).Reason==Gate.Reversal,"no reversal");
        Require(End(model,open,Right(20),Right(55),Right(90),Left(110)).Reason==Gate.AlreadyReported,"one vote");
        var brief=Enumerable.Range(1,11).Select(i=>Input(20*i,73,86)).ToArray();
        Require(End(model,[open,..brief]).Reason==Gate.Expired,"bounded opportunity");
        Require(End(model,open,Right(20) with {Frame=At(20,58,90) with {Right=new(80,0,20,-1)}}).Reason==Gate.Conflict,"conflict");
        Require(End(Fit(rest:44).Model,open,Right(20)).Reason==Gate.NoBaseline,"insufficient rest");
        Require(End(Fit(Calibration(2)).Model,open,Right(20)).Reason==Gate.NoReference,"insufficient cycles");
        var broken=Calibration().Select((s,i)=>i%6==4 ? s with {SquintL=-1}:s).ToArray();
        Require(Fit(broken).Model.Support(1)==0,"exclude incomplete reference cycles");
        Require(Fit(Calibration(1)[..^1]).Model.Support(0)==0,"unfinished reference");
        Require(Fit(Calibration(1).Select((s,i)=>i==5 ? s with {Frame=At(200,0,0)} :s).ToArray()).Model.Support(0)==0,"calibration gap");
        RejectOrder(()=>End(model,open,Left(20),Right(20)));
        RejectOrder(()=>End(model,open,Right(32),Right(31)));
        RejectOrder(()=>Fit([open,open]));
        var trial=model.Start(Variant.SquintAssist);
        foreach(var s in new[]{open,Third(20),Third(55),Third(90)}) trial.Step(s);
        Require(trial.Counts.Sum()==4 && trial.Counts[(int)Gate.Right]==1 && trial.LongestMs==70 &&
            trial.RightThirdNegative==3 && trial.RightThirdRecovered==3,"site diagnostics");
        Require(model.Support(0)==5 && model.Support(1)==5,"no reference drift");
        Console.WriteLine("PASS early guards, diagnostic reasons, missing fields, frame order, timing edges, direction, site quality, frozen reference");
    }
}
