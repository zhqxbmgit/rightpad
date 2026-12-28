using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.Natural;

namespace Rightpad.Face.ConfirmStudy;

internal readonly record struct Movement(int Side, int On, int Rise, int Hold, int Fall,
    double Depth, double Follow, int Offset, int Dip=0)
{
    internal int Open => On+Rise+Hold;
    internal int End => Open+Fall+Offset;
    internal double Get(int eye,double at)
    {
        bool follower=eye!=Side;
        double t=at-On-(follower?Offset:0);
        if (t<=0 || t>=Rise+Hold+Fall) return 0;
        double a=Math.Clamp(Math.Min(t/Rise,(Rise+Hold+Fall-t)/Fall),0,1);
        // A smooth descent and opening, with an optional small relaxation during the hold.
        double value=(follower?Follow:Depth)*a*a*(3-2*a);
        if (!follower && Dip>0)
        {
            double d=Math.Abs(t-Rise-Dip)/43;
            if (d<1) value-=.069*(1-d*d)*(1-d*d);
        }
        return Math.Max(0,value);
    }
}

internal enum Fault { None, Missing, Stale, CaptureGap, DeliveryGap, Silence }
internal sealed record Scene(string Name, int Lead, int Pace, int Light, Movement[] Moves,
    bool Negative=false, Fault Fault=Fault.None)
{
    internal int Limit => Moves[^1].End+290;
    internal static IEnumerable<Scene> Generate(bool smoke)
    {
        if (smoke)
        {
            yield return new("Instrument",1,1,0,[new(1,151,105,223,105,.58,.10,15)]);
            yield return new("Quiet",-1,0,1,[new(-1,145,70,49,77,0,0,0)],true);
            yield break;
        }
        foreach (int side in new[]{-1,1})
        foreach (int pace in new[]{0,1,2})
        foreach (int light in new[]{0,1})
        {
            var a=new Movement(side,217+pace*7+light*11,103,212,128,.48,.17,31);
            var second=a with { On=a.End+147, Rise=94, Hold=167, Depth=.43 };
            var other=second with {Side=-side};
            Scene Make(string name,params Movement[] moves) => new(name,side,pace,light,moves);
            yield return Make("Gentle",a with {Depth=.303,Follow=.158,Rise=138,Hold=151});
            yield return Make("Linked",a with {Depth=.54,Follow=.416,Offset=54});
            yield return Make("Near",a with {Dip=61});
            yield return Make("Relax",a with {Dip=135});
            yield return Make("Brief",a with {Rise=84,Hold=72,Fall=86});
            yield return Make("Same",a,second);
            yield return Make("Alternate",a,other,a with {On=other.End+129,Depth=.34,Follow=.145});
            foreach (int delay in new[]{0,33,69,102,144,191})
            {
                var b=a with {Rise=78,Hold=49,Fall=127,Depth=.65,Follow=.625,Offset=delay};
                yield return new("Blink"+delay,side,pace,light,[b],true);
            }
            // A longer plateau can last beyond a second or third lamp sample.
            foreach (int hold in new[]{79,108,169})
            {
                var b=a with {Rise=91,Hold=hold,Fall=141,Depth=.59,Follow=.51,Offset=126};
                yield return new("Plateau"+hold,side,pace,light,[b],true);
            }
            foreach (Fault fault in Enum.GetValues<Fault>().Skip(1))
                yield return new(fault.ToString(),side,pace,light,[a,other],false,fault);
        }
    }

    internal IEnumerable<(int At,int Now,bool Faulted)> Times()
    {
        int now=-1;
        bool injected=false;
        for (int i=0,t=0; t<Limit; i++)
        {
            int step=Pace switch {0=>16+i%3,1=>21+(3*i+Light)%7,_=>30+(i*5+Light)%9};
            int next=t+step;
            bool faulted=!injected && Fault!=Fault.None && next>=Moves[0].On+225;
            if (faulted)
            {
                injected=true;
                if (Fault==Fault.CaptureGap) next=t+58;
                if (Fault==Fault.Silence) next=t+138;
            }
            t=next;
            int age=10+((i*7+Light*4)%11);
            if (faulted && Fault==Fault.Stale) age=100;
            if (faulted && Fault==Fault.DeliveryGap) age=64;
            now=Math.Max(now+1,t+age);
            yield return (t,now,faulted);
        }
    }
}

// Synthetic BGRA patches in an unmirrored UHD raster. The rendering and the mock score
// have different sampling phases. Neither uses method decisions or expected labels.
internal sealed class Surface
{
    internal byte[] Raw { get; } = new byte[3840*2160*4];

    internal Input Paint(Scene s,int at,bool missing)
    {
        int tilt=s.Light==0?88:-113;
        double norm=Math.Sqrt(600*600+tilt*tilt), dx=600/norm, dy=tilt/norm;
        double change(int eye,double t)
        {
            double sum=0;
            foreach (var m in s.Moves) sum+=m.Get(eye,t);
            return sum;
        }
        double score(int eye)
        {
            double t=at-(s.Light==0?6:27);
            double blink=.78*change(eye,t)+.22*change(eye,t-18);
            return Math.Round(13+eye+81*blink+1.55*Math.Sin(.052*at+eye)+.64*Math.Cos(.094*at+eye));
        }
        TailMotion.Site draw(int eye)
        {
            int cx=1920+eye*300, cy=1080+eye*tilt/2;
            int width=eye>0?147:163;
            double open=(eye>0?.122:.107)+.003*Math.Sin(.026*at+eye);
            double closure=change(eye,at);
            double level=((eye>0)==(s.Light==0)?116:57)+3.6*Math.Sin(.012*at);
            double shift=1.21*Math.Cos(.025*at+eye);
            double xOffset=.4*Math.Sin(.011*at+eye);
            double glint=.18*Math.Cos(.009*at+eye);
            int radius=(int)(width*.42)+5;
            for (int j=-radius;j<=radius;j++)
            for (int k=-radius;k<=radius;k++)
            {
                double u=(dx*k+dy*j)/width, v=dy*(-k)+dx*j-shift;
                double h=width*open*(1-2.9*u*u+.1*eye*u)*(1-closure);
                double top=width*(.019+.022*u*eye)-.69*h;
                double z=Math.Clamp(.5+.41*Math.Min(v-top,top+h-v),0,1);
                double value=level*(1+.14*eye*u-.61*z);
                if (Math.Abs(u-glint)<.026 && Math.Abs(v)<1.8) value+=24;
                int p=4*((cy+j)*3840+cx+k);
                byte b=(byte)Math.Clamp((int)Math.Round(value+((k*23+j*17+at)&3)-1.5),0,255);
                Raw[p]=Raw[p+1]=Raw[p+2]=b; Raw[p+3]=255;
            }
            return new(cx+xOffset,cy+shift*.71,width);
        }
        var left=draw(1);
        var right=draw(-1);
        return new(missing?default:left,right,score(1),score(-1));
    }
}
