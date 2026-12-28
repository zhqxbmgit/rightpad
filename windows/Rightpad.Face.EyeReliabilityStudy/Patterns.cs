using Rightpad.Face.ExposureStudy;
using Axis=Rightpad.Face.LightStudy.Axis;

namespace Rightpad.Face.EyeReliabilityStudy;

internal enum Art { Plain, Lash, Glint, Cover, Blur, Shade, Shift, Flat, Stripe, Projection, Alternating,
                    Dual, Uneven, Occluded, Mixed, Steps }
internal enum Motion { Still, Main, Follow, Sync }
internal readonly record struct Spec(double Level,double Depth,double Size=.142,Art Art=Art.Plain,
    double Noise=0,double Error=1,double X=0,double Y=0,Motion Motion=Motion.Still);
internal sealed record Trial(string Group,string Key,Spec A,Spec B,int Tilt=0,int Width=0)
{
    internal static IEnumerable<Trial> All(bool hold)
    {
        double hi=hold?108:96,lo=hi/2,delta=hold?27:23,weak=hold?12:10;
        var bright=new Spec(hi,delta);
        var dim=new Spec(lo,delta);
        var dark=dim with {Level=hold?20:18,Depth=weak};
        yield return new("light","bright",bright,bright);
        yield return new("light","twoToOne",dim,bright);
        yield return new("light","bothDim",dim,dim);
        yield return new("light","weakContrast",dim with {Depth=weak},bright);
        yield return new("light","bothLowContrast",dim with {Depth=weak},bright with {Depth=weak});
        yield return new("light","darker",dark,dim with {Depth=weak});
        yield return new("light","bothDark",dark,dark);
        yield return new("light","clipped",new(7,4),bright);
        var thin=dim with {Size=hold?.030:.027};
        yield return new("single","small",dim with {Size=hold?.062:.071},bright);
        yield return new("single","thin",thin,bright);
        yield return new("single","bothThin",thin,thin);
        yield return new("single","narrowScale",dim,bright,Width:hold?103:91);
        yield return new("single","wideScale",dim,bright,Width:hold?218:196);
        yield return new("single","widthBias",dim with {Error=hold?1.19:1.22},bright);
        yield return new("single","offY",dim with {Y=hold?.128:.137},bright);
        yield return new("single","offX",dim with {X=.119},bright);
        yield return new("single","tilt",dim,bright,Tilt:hold?39:35);
        yield return new("single","grain",dim with {Noise=hold?6.2:5.1},bright);
        foreach(var art in new[]{Art.Lash,Art.Glint,Art.Cover,Art.Blur,Art.Shade,Art.Uneven,Art.Occluded,Art.Steps})
            yield return new("single",art.ToString(),dim with {Art=art},bright);
        yield return new("pair","follow",dim with {Motion=Motion.Main},bright with {Motion=Motion.Follow});
        yield return new("pair","sync",dim with {Motion=Motion.Sync},bright with {Motion=Motion.Sync});
        yield return new("pair","smallFollow",dim with {Size=.095,Motion=Motion.Main,Noise=1.1},
            bright with {Size=.095,Motion=Motion.Follow,Noise=1.1});
        yield return new("pair","blurNoise",dim with {Art=Art.Blur,Noise=3.2},bright with {Noise=3.2});
        yield return new("pair","mixed",dim with {Art=Art.Mixed,Noise=2.4,Motion=Motion.Follow},
            bright with {Art=Art.Lash,Motion=Motion.Main});
        yield return new("pair","alternate",dim with {Art=Art.Alternating},bright with {Art=Art.Alternating});
        yield return new("position","hidden",dim with {Art=Art.Shift,Size=.079},bright);
        yield return new("position","twoBands",dim with {Art=Art.Dual,Size=.075},bright);
        yield return new("empty","empty",dim with {Art=Art.Flat},bright with {Art=Art.Flat});
        yield return new("empty","hair",dim with {Art=Art.Stripe},bright with {Art=Art.Stripe});
        yield return new("empty","projection",dim with {Art=Art.Projection},bright with {Art=Art.Projection});
    }
}
internal readonly record struct Surface(Spec Spec,double Width,double Extent,double Offset,double Curve)
{
    internal bool Target=>Spec.Art is not (Art.Flat or Art.Stripe or Art.Projection);
    // Geometry is defined independently of any measurements. Local u,v are in true eye widths.
    internal (double Top,double Bottom) Truth(double u)
    {
        double v=Offset+.008*u;
        double h=Extent*(1-Curve*u*u);
        return (v-.57*h,v+.43*h);
    }
    internal double EdgeError(double u,double top,double bottom)
    {
        var expected=Truth(u/Width+Spec.X);
        return 100*Math.Max(Math.Abs(top/Width+Spec.Y-expected.Top),Math.Abs(bottom/Width+Spec.Y-expected.Bottom));
    }
}

internal sealed class Patterns(bool hold)
{
    internal readonly byte[] Pixels=new byte[3840*2160*4];
    internal int Count=>hold?29:25;
    internal long Interval=>hold?32_000:27_000;
    internal (Sites Sites,Surface Left,Surface Right) Paint(Trial trial,int i,bool swap,bool mirror=false)
    {
        int w=trial.Width!=0?trial.Width:hold?167:144;
        int h=mirror?0:(int)Math.Round(320*Math.Tan(Math.PI/180*(trial.Tilt!=0?trial.Tilt:hold?27:17)));
        double d=Math.Sqrt(320d*320+h*h);
        Axis a=new(320/d,h/d);
        int j=swap?1:0;
        var l=Draw(swap?trial.B:trial.A,j,2240,1080+h,w,a,i,mirror&&swap);
        var r=Draw(swap?trial.A:trial.B,1-j,1600,1080-h,w,a,i,mirror&&swap);
        var key=new FrameKey(30,i+1,1_000_000+i*Interval);
        return (new(key,key.ArrivalUs+11_000,new(2240,1080+h,w*l.Spec.Error),
            new(1600,1080-h,w*r.Spec.Error),a.X,a.Y),l,r);
    }

    private static double Ease(double x)
    {
        x=Math.Clamp(x,0,1);return x*x*(3-2*x);
    }

    private Surface Draw(Spec s,int slot,int cx,int cy,int w,Axis a,int i,bool mirror)
    {
        double z=(i-3d)/(Count-4);
        double wave=hold?Ease((z-.09)*3.7)*Ease((.91-z)*3.2):Math.Clamp(Math.Min(z-.13,.93-z)*4,0,1);
        if(s.Motion==Motion.Follow)wave=Ease((z-.18)*3.4)*Ease((1-z)*3.8);
        double extent=s.Size-wave*(s.Motion switch {Motion.Main=>.073,Motion.Follow=>.031,Motion.Sync=>.094,_=>0});
        bool hidden=s.Art is Art.Shift or Art.Dual;
        var surface=new Surface(s,w,extent,hidden?-.066:.013,hold?1.07:.82);
        double phase=i*(hold?-.36:.29)+slot*.73;
        double spot=.122*Math.Sin(phase),sweep=.134*Math.Cos(phase);
        double scale=w/(hold?1.96:1.5);
        bool wide=s.Art is Art.Blur or Art.Mixed;
        double spread=hold?.033:.029;
        uint seed=unchecked((hold?0x8fec1531u:0x73db218bu)^(uint)i*0x5bfa275du^(uint)slot*0x3a6541d7u);
        int radius=(int)Math.Ceiling(.72*w*s.Error)+4;
        for(int y=-radius;y<=radius;y++)
        for(int x=-radius;x<=radius;x++)
        {
            double u=(a.X*x+a.Y*y)/w+s.X,v=(a.X*y-a.Y*x)/w+s.Y;
            var (t,b)=surface.Truth(u);
            if(s.Art==Art.Shift){t+=.148;b+=.148;}
            if(s.Art==Art.Steps&&u>.022){t+=.063;b+=.063;}
            double alpha=Ease(.5+scale*Math.Min(v-t,b-v));
            if(wide)alpha=(alpha+Ease(.5+scale*Math.Min(v-t+spread,b-v-spread))+
                                  Ease(.5+scale*Math.Min(v-t-spread,b-v+spread)))/3;
            double texture=hold?1.3*Math.Cos(41*u-25*v)*Math.Sin(53*v+11*u):.9*Math.Cos(29*u+14*v);
            double level=s.Level+texture+2*u;
            double value=level-s.Depth*alpha;
            if(s.Art==Art.Flat)value=level;
            if(s.Art==Art.Stripe)value=level-(Math.Abs(v-.04)<.006?s.Depth:0);
            if(s.Art==Art.Dual&&Math.Abs(v-.082)<.047)value=level-1.24*s.Depth;
            if(s.Art is Art.Lash or Art.Mixed && Math.Abs(v-t+.043+.009*Math.Sin(22*u))<.009)
                value=level-1.54*s.Depth;
            if(s.Art is Art.Glint or Art.Mixed && (u-spot)*(u-spot)+3*(v-.023)*(v-.023)<.003)
                value+=154;
            if(s.Art==Art.Shade)value*=.39+.61*Ease(.5+24*(v-sweep+.19*u));
            if((s.Art==Art.Cover&&Math.Abs(u)<.122)||(s.Art==Art.Occluded&&u>.047&&u<.127)||
               (s.Art==Art.Alternating&&((i/3)&1)==slot&&Math.Abs(u)<.123))
                value=level;
            if(s.Art==Art.Uneven && v<t && v>t-.055)value-=.42*s.Depth;
            if(s.Noise!=0)
            {
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
                value+=s.Noise*((seed&255)+((seed>>8)&255)+((seed>>16)&255)+(seed>>24)-510d)*.0067658;
            }
            int index=4*(3840*(cy+y)+cx+(mirror?-x:x));
            byte g=(byte)Math.Clamp(Math.Round(value),0,255);
            Pixels[index]=Pixels[index+1]=Pixels[index+2]=g;Pixels[index+3]=255;
        }
        return surface;
    }
}
