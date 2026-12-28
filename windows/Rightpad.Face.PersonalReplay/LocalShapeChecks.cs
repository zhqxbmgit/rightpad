using static Rightpad.Face.Natural.Clock;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.Natural;

internal static class LocalShapeChecks
{
    private static void Need(bool ok,string name)
    {
        if(!ok) throw new InvalidDataException("Local shape "+name);
    }

    // All three regions can vary independently. Scores and band are fixed.
    private static EyeData Eye(double down=0,double up=0,double shift=0,int mask=7,
        double? inner=null,double? outer=null)
    {
        TailMotion.Edges Region(int bit,double? spanChange)=> (mask&bit)==0 ? default :
            new(-9+shift+down,9+shift+down-(spanChange??(down+up)));
        return new(10,200,18,new(Region(1,inner),Region(2,null),Region(4,outer),mask));
    }

    private static double?[] Make(Func<int,(EyeData Left,EyeData Right)> eyes,
        bool otherCue=false,int end=4000,int late=0,int skip=0,int gap=0)
    {
        long begin=T(7000);
        List<TrialFrame> frames=[];
        for(int ms=20;ms<=end;ms+=20)
        {
            if(ms==skip) continue;
            var (l,r)=eyes(ms);
            long at=begin+T(ms+(gap>0 && ms>=gap?46:0));
            // The twentieth usable reference at 2980 can arrive on the boundary.
            long age=T(ms!=late?8:ms==2980?20:100);
            var f=new Sample(ms/20,at,at+T(4),at+age,l,r);
            Samples.ValidateFrame(f,frames.LastOrDefault()?.Frame);
            frames.Add(new(f,default,default,BreakReason.None));
        }
        var pair=new Pair(begin+T(otherCue?3500:3300),begin+T(6000),
            otherCue?Side.Right:Side.None,PairState.Missing,0,null,null);
        var ticks=Replay.Run(frames.Select(x=>x.Frame));
        var block=new EyeCurves(1,pair,frames.ToArray(),ticks,
            otherCue?Review.Followed:Review.Uncertain,begin);
        var values=LocalShapeEvidence.Extract(block);
        Need(values.Length==ticks.Length,"alignment");
        return values;
    }

    internal static void Run()
    {
        var open=Eye();
        var strong=Eye(5,2);
        var follow=Eye(4,1);
        static int At(int ms)=>ms/20-1;
        (EyeData,EyeData) Closing(int ms)=>ms is >=3400 and <3800?(strong,follow):(open,open);
        var trace=Make(Closing);
        Need(trace[..At(3040)].All(x=>x==null) && trace[At(3040)]==0 &&
            trace[At(3400)]==0 && trace[At(3420)]==2 && trace[At(3780)]==2 &&
            trace[At(3800)]==0,"preparation, sustained evidence and return");
        var reverse=Make(ms=>ms is >=3400 and <3800?(follow,strong):(open,open));
        Need(trace.Select(x=>-x).SequenceEqual(reverse),"swap eyes");
        Need(trace.SequenceEqual(Make(Closing,otherCue:true)) &&
            trace[..(At(3520)+1)].SequenceEqual(Make(Closing,end:3520)),"cue, answer and future independence");
        // A staggered blink has exactly the same observable prefix.
        var catchUp=Make(ms=>ms<3520?Closing(ms):(strong,strong));
        Need(trace[..At(3520)].SequenceEqual(catchUp[..At(3520)]) && catchUp[At(3520)]==0,
            "indistinguishable prefix");
        var shift=Make(ms=>ms is >=3400 and <3800?(Eye(5,2,4),Eye(4,1,4)):(open,open));
        Need(trace.SequenceEqual(shift),"common translation");
        foreach(var pair in new[]{(strong,strong),(Eye(4),open),(Eye(shift:3),open),
                (open,Eye(-1,-1)),(Eye(5,2,inner:0,outer:0),open)})
            Need(Make(ms=>ms<3400?(open,open):pair)[^1]==0,"common, one edge, translation, widening or center only");
        Need(Make(ms=>ms==3500?(strong,open):(open,open)).All(x=>x is null or 0),"single outlier");
        Need(Make(ms=>ms<3400?(Eye(2,1),open):(Eye(7,3),follow))[^1]==2,"asymmetric reference");

        foreach(int mask in new[]{3,6,7})
            Need(Make(ms=>ms<3400?(open,open):(Eye(5,2,mask:mask),follow))[^1]==2,"same flank");
        Need(Make(ms=>ms<3400?(open,open):(Eye(5,2,mask:3),Eye(mask:6)))[^1]==null,"only center in common");
        Need(Make(ms=>ms<3400?(open,open):(Eye(5,2,mask:5),open))[^1]==null,"no center");
        Need(Make(ms=>ms<3400?(open,open):(Eye(5,2,mask:ms%40==0?3:6),open))[^1]==null,"switching flanks");
        Need(Make(Closing,end:3600,late:3600)[^1]==null,"age limit");
        var missing=Make(Closing,end:3600,skip:3540);
        Need(missing[^3]==null && missing[^2]==null && missing[^1]==2,"sequence break");
        var delayed=Make(Closing,end:3600,gap:3560);
        Need(delayed[^3]==null && delayed[^2]==null && delayed[^1]==2,"capture gap with consecutive sequence");
        (EyeData,EyeData) Sparse(int ms)=>ms<2600?(Eye(mask:5),open):Closing(ms);
        Need(Make(Sparse)[^1]==0 && Make(Sparse,late:2980).All(x=>x==null),"reference delivery boundary");
        Console.WriteLine("PASS local shape, paired edges, translation, masks, prefix, delivery and symmetry");
    }
}
