using static Rightpad.Face.EyeStudy.Fixtures;
using static Rightpad.Face.EyeStudy.Checks;
using static Rightpad.Face.EyeStudy.EarlyChecks;

namespace Rightpad.Face.EyeStudy;

internal static class RightChecks
{
    internal static Signals Sample(long ms,double l,double r,double bl,double br)=>
        new(At(ms,l,r),bl,br,36,23);

    internal static Signals Occluded(long ms,double l=56,double bl=48,double br=69)
    {
        var s=Sample(ms,l,97,bl,br);
        return s with {Frame=s.Frame with {Right=new(80,-.1,-.1,-.1)}};
    }

    // Only the lengths of the qualifying runs and the approximate crossing
    // differences come from the session summaries. All samples are invented.
    private static Signals[] Prefix(bool brief,int lead=33,int span=17)=>
    [
        Sample(0,0,0,12,13), Sample(20,17,44,20,39),
        brief ? Sample(37,28,61,30,38) : Sample(37,24,61,29,50),
        brief ? Sample(20+lead,51,65,36,47) : Sample(20+lead,40,74,36,54),
        Sample(70,52,88,42,61), Sample(70+span,54,96,45,65)
    ];

    private static RightStudy New(RightPlan plan)
    {
        var (g,m)=Fit();
        return new(g,m,plan);
    }

    private static Side Play(RightStudy trial,IEnumerable<Signals> input)
    {
        Side seen=Side.None;
        foreach(var s in input)
        {
            Side value=trial.Step(s);
            if(value==Side.None) continue;
            Require(seen==Side.None,"more than one candidate");
            seen=value;
        }
        return seen;
    }

    private static void Anchors()
    {
        foreach(bool brief in new[]{false,true})
        foreach(var plan in Enum.GetValues<RightPlan>())
        {
            var trial=New(plan);
            var prefix=Prefix(brief);
            var (geometry,model)=Fit();
            var origin=model.Start(Variant.SquintAssist);
            if(!brief && plan==RightPlan.Standard70)
                Console.WriteLine($"J_BOUNDARY nominal60={geometry.Read(At(37,24,60),true).Peak:R}");
            foreach(var f in prefix)
            {
                var d=origin.Step(f);
                if(plan==RightPlan.Standard70)
                    Console.WriteLine($"J_PREFIX brief={brief} ms={f.Frame.Ms} peak={geometry.Read(f.Frame,true).Peak:R} gate={d.Reason} longest={origin.LongestMs}");
            }
            Require(origin.LongestMs==(brief ? 17 : 50),"constructed evidence length");
            long at=-1;
            foreach(var s in prefix.Concat([Occluded(103),Occluded(120),Occluded(137)]))
            {
                var side=trial.Step(s);
                if(side==Side.None) continue;
                Require(at<0 && side==Side.Right,"anchor direction");
                at=s.Frame.Ms;
            }
            long expected=plan switch
            {
                RightPlan.Joint=>brief ? 87 : 70,
                RightPlan.Confirm=>120,
                RightPlan.Short when !brief=>87,
                _=>-1
            };
            Require(at==expected,$"anchor {brief}/{plan} at {at}");
            if(plan==RightPlan.Confirm)
                Require(trial.StrongSpan==(brief ? 17 : 34) && trial.CheckSpan==17 && trial.ConfirmSamples==2,
                    "missing time is never added to strong geometry");
            Console.WriteLine($"ANCHOR originalSpan={origin.LongestMs} plan={plan} path={trial.Path} from60Ms={(at<0 ? "-" : (at-37).ToString())}");
        }
    }

    private static void Guards()
    {
        var prefix=Prefix(true);
        foreach(var plan in new[]{RightPlan.Joint,RightPlan.Confirm})
        {
            foreach(int lead in new[]{19,20})
            foreach(int span in new[]{14,15})
            {
                var trace=Prefix(true,lead,span).Concat([Occluded(103),Occluded(120)]);
                Require(Play(New(plan),trace)==(lead>=20 && span>=15 ? Side.Right : Side.None),"joint boundary");
            }
            foreach(int index in new[]{0,1,2,3})
            {
                var trace=Prefix(true);
                if(index==0) trace[1]=trace[1] with { BlinkL=37 };
                if(index==1) trace[1]=trace[1] with { Frame=At(20,36,44) };
                if(index==2) trace[4]=trace[4] with { BlinkR=55 };
                if(index==3) trace[4]=trace[4] with { Frame=At(70,52,79) };
                Require(Play(New(plan),trace.Concat([Occluded(103),Occluded(120)]))==Side.None,"independent evidence "+index);
            }
            var (g,m)=Fit(Calibration(2));
            Require(Play(new(g,m,plan),prefix.Concat([Occluded(103),Occluded(120)]))==Side.None,"low reference");
            var noBase=Fit(rest:44);
            Require(Play(new(noBase.Baseline,noBase.Model,plan),prefix.Concat([Occluded(103),Occluded(120)]))==Side.None,
                "no baseline");
        }
        foreach(int start in new[]{137,138})
        foreach(int span in new[]{14,15,30,31})
        {
            var vote=Play(New(RightPlan.Confirm),prefix.Concat([Occluded(start),Occluded(start+span)]));
            Require(vote==(start==137 && span is >=15 and <=30 ? Side.Right : Side.None),"50/51, 14/15 and 80/81 bounds");
        }
        var loss=Occluded(120);
        var bad=new[]{
            loss with {BlinkL=double.NaN}, loss with {BlinkR=-1}, Occluded(120,bl:60,br:80),
            Occluded(120,bl:69,br:67), Occluded(120,l:85), Occluded(120,l:40),
            loss with {Frame=new(120,default,default)},
            loss with {Frame=loss.Frame with {Right=new(80,-1,-1,81)}},
            loss with {Frame=loss.Frame with {Right=new(80,-1,double.NaN,-1)}},
            loss with {Frame=loss.Frame with {Left=new(50,-1,6.3,3.6)}},
            Sample(120,56,95,48,70), Sample(120,96,98,77,80)
        };
        foreach(var b in bad)
            Require(Play(New(RightPlan.Confirm),prefix.Concat([Occluded(103),b,Occluded(137),Occluded(154)]))==Side.None,
                "invalid confirmation "+b);
        Require(Play(New(RightPlan.Confirm),[Sample(0,0,0,11,13),Occluded(17),Occluded(34),Occluded(51)])==Side.None,
            "no origin from scores");
        foreach(var plan in Enum.GetValues<RightPlan>())
        {
            var trial=New(plan);
            var threat=new[]{Sample(0,0,0,8,9),Sample(17,21,43,23,40),Sample(34,30,68,31,53),
                Sample(50,44,80,43,65),Sample(67,97,56,73,51),Sample(83,98,58,74,51)};
            Require(Play(trial,threat)==Side.None,"reversal");
            var mid=Sample(70,51,92,43,67) with { Frame=new(70,default,default),BlinkL=-1,BlinkR=-1 };
            Require(Play(New(plan),prefix[..4].Concat([mid,Occluded(87),Occluded(103),Occluded(120)]))==Side.None,"lost face");
            Require(Play(New(plan),prefix[1..].Concat([Occluded(103),Occluded(120)]))==Side.None,"missing initial rest");
            var clean=New(plan);
            Play(clean,prefix);
            bool threw=false;
            try { clean.Step(prefix[^1]); } catch(InvalidDataException) { threw=true; }
            Require(threw,"clock order");
            var repeated=New(plan);
            Require(Play(repeated, [..prefix,Occluded(103),Occluded(120)])==
                (plan is RightPlan.Joint or RightPlan.Confirm ? Side.Right : Side.None),"first excursion");
            Require(Play(repeated,[Sample(150,0,0,9,11),Sample(170,93,55,69,50),
                Sample(205,93,55,69,50),Sample(239,93,55,69,50)])==Side.None,"left wait unchanged");
            Require(repeated.Step(Sample(240,93,55,69,50))==Side.Left,"left after rearm");
        }
        Console.WriteLine("PASS right guards, separate clocks, no bridging, bilateral, invalid signals, order, reference, rearm and left timing");
    }

    internal static void Run()
    {
        Anchors();
        Guards();
    }
}
