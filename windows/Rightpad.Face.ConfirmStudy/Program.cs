using System.Globalization;
using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.PhaseStudy;

namespace Rightpad.Face.ConfirmStudy;

internal static class Program
{
    private static StreamWriter New(string name) => new(new FileStream(name+".csv",FileMode.CreateNew));
    private static int Main(string[] args)
    {
        if (args is not ["--smoke" or "--full"] || Path.GetFileName(Environment.CurrentDirectory)!="synthetic") return 2;
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool smoke=args[0]=="--smoke";
        using var frames=New("frames");
        using var labels=New("labels");
        frames.WriteLine("id,source,at,now,usable,base,widening,fallback");
        labels.WriteLine("id,group,pace,light,index,on,open,end,expected,lead,fault,faultAt,faultNow");
        var surface=new Surface();
        int count=0,n=0,actions=0;
        foreach (var scene in Scene.Generate(smoke))
        {
            count++;
            var original=new Lane(false);
            var columns=new Lane(true);
            var oldGate=new Reopening();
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
                var one=oldGate.Observe(at,input,a,b,u);
                var two=newGate.Observe(at,input,a,b,columns.FixedOriginal?u:v);
                if (at<0) return;
                if ((missing || now-at>=100) && (one.Usable || two.Usable ||
                    one.Base!=Side.None || two.Base!=Side.None)) throw new InvalidDataException("invalid pair");
                if (original.Read(at+100)!=Side.None || columns.Read(at+100)!=Side.None)
                    throw new InvalidDataException("expired lamp");
                frames.WriteLine($"{count},Original,{at},{now},{one.Usable},{one.Base},{one.Widening},False");
                frames.WriteLine($"{count},Fixed,{at},{now},{two.Usable},{two.Base},{two.Widening},{columns.FixedOriginal}");
                n++;
            }
            for (int at=-3000;at<=0;at+=50) Feed(at,at+9,false);
            foreach (var (at,now,faulted) in scene.Times())
            {
                if (faulted) { faultAt=at; faultNow=now; }
                Feed(at,now,faulted && scene.Fault==Fault.Missing);
            }
            if ((faultAt<0)!=(scene.Fault==Fault.None)) throw new InvalidDataException("fault scheduling");
            for (int j=0;j<scene.Moves.Length;j++)
            {
                var m=scene.Moves[j];
                Side lead=m.Side>0?Side.Left:Side.Right;
                var expected=scene.Negative?Side.None:lead;
                int end=j+1<scene.Moves.Length?scene.Moves[j+1].On:scene.Limit+150;
                labels.WriteLine($"{count},{scene.Name},{scene.Pace},{scene.Light},{j},{m.On},{m.Open},{end},{expected},{lead},{scene.Fault},{faultAt},{faultNow}");
                actions++;
            }
        }
        if (count!=(smoke?2:252)) throw new InvalidDataException("missing cases");
        Console.WriteLine($"PASS synthetic series={count} intervals={actions} sampledPairs={n} changingOpeningPairs={60*count}");
        return 0;
    }
}
