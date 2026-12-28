using Rightpad.Face.LightStudy;

namespace Rightpad.Face.MotionStudyNext;

internal enum Effect { Plain, Lash, Smear, Glint, Shade, Gaze, Exposure, Head, Scale, Offset,
    Mixed, Drop, Blank, Seq, Duplicate, Source, LongGap, Old, Pause }
internal readonly record struct Pulse(int Side,int On,int Rise,int Hold,int Fall,double Depth,double Companion,int Offset)
{
    public int Open=>On+Rise+Hold;
    public int End=>Open+Fall;
}
internal sealed record Scene(string Id,string Group,int Level,Effect Effect,Pulse[] Pulses,
    bool Positive=false,string Link="",int FaultAt=0)
{
    internal static IEnumerable<Scene> Set(bool unseen)
    {
        int on=unseen?237:205;
        int rise=unseen?137:110;
        var normal=new Pulse(1,on,rise,unseen?124:144,unseen?139:120,unseen?10.8:11.6,1.8,unseen?33:20);
        foreach(int side in new[]{1,-1})
        {
            string k=side>0?"L":"R";
            var move=normal with {Side=side};
            foreach(int level in new[]{0,1,-1,2,-2,3})
            {
                var q=move with {On=on+Math.Abs(level)*13};
                yield return new($"base{k}_{level}","Basic",level,Effect.Plain,[q],true);
            }
            foreach(int level in new[]{1,-1})
            {
                var quick=move with {On=on+44,Rise=unseen?59:73,Hold=unseen?38:41,Fall=85,Companion=.4};
                var slow=move with {On=on-19,Rise=unseen?235:211,Hold=87,Depth=6.2,Companion=.9};
                var weak=move with {On=on+27,Depth=unseen?4.3:4.6,Companion=1.6};
                var linked=move with {Depth=9.6,Companion=unseen?4.1:3.6,Offset=unseen?87:61};
                yield return new($"fast{k}_{level}","Speed",level,Effect.Plain,[quick],true);
                yield return new($"slow{k}_{level}","Speed",level,Effect.Plain,[slow],true);
                yield return new($"weak{k}_{level}","Weak",level,Effect.Plain,[weak],true);
                yield return new($"follow{k}_{level}","Follow",level,Effect.Plain,[linked],true);
                foreach(var fx in new[]{Effect.Lash,Effect.Smear,Effect.Glint,Effect.Shade,Effect.Gaze,Effect.Exposure,Effect.Mixed})
                    yield return new($"{fx}{k}_{level}","Disturbed",level,fx,[move],true);
            }
            foreach(var fx in new[]{Effect.Drop,Effect.Blank,Effect.Seq,Effect.Duplicate,Effect.Source,Effect.LongGap,Effect.Old,Effect.Pause})
                yield return new($"break{fx}{k}","Interrupted",1,fx,[move with {Hold=226}],true,"",on+rise+54);
            foreach(int again in new[]{1,-1})
                yield return new($"twice{k}_{again}","Repeat",-1,Effect.Plain,
                    [move,move with {Side=side*again,On=move.End+(unseen?177:204),Rise=rise+16}],true);
            // The fellow eye stays still throughout the common prefix.
            // Small and large concurrent contractions have their own cases.
            var target=move with {Companion=0};
            string link="target"+k;
            yield return new(link,"Basic",1,Effect.Plain,[target],true);
            yield return new("alias"+k,"Projection",1,Effect.Plain,[target],false,link);
            yield return new("late"+k,"LateBlink",1,Effect.Plain,
                [target with {Companion=target.Depth,Offset=unseen?185:166}],false,link);
            foreach(int delay in unseen?new[]{0,24,51,83}:new[]{0,18,39,68})
            foreach(int level in new[]{0,side})
                yield return new($"blink{k}_{delay}_{level}","Blink",level,Effect.Plain,
                    [move with {On=on+delay/3,Rise=unseen?95:81,Depth=13.1,Companion=unseen?12.5:12.8,
                        Offset=delay,Hold=26,Fall=unseen?148:127}]);
            yield return new("both"+k,"Both",side,Effect.Plain,[move with {Companion=9.1,Offset=28}]);
            yield return new("unequal"+k,"Both",0,Effect.Lash,[move with {Companion=6.2,Offset=65}]);
        }
        foreach(int level in new[]{0,1,-1,2,-2,3})
        foreach(var fx in new[]{Effect.Plain,Effect.Gaze,Effect.Exposure,Effect.Shade,Effect.Glint,Effect.Mixed,
            Effect.Head,Effect.Scale,Effect.Offset})
        {
            string g=fx switch { Effect.Plain=>"Static",Effect.Gaze=>"Gaze",
                Effect.Head or Effect.Scale or Effect.Offset=>"Drift", _=>"Light" };
            yield return new($"idle{fx}_{level}",g,level,fx,[]);
        }
    }
}

// A continuous surface rasterized in two small patches of a native in-memory BGRA buffer.
// The renderer never calls a meter or sees any decision. Motion is defined in continuous ms.
internal sealed class Surfaces(bool unseen)
{
    internal readonly byte[] Raw=new byte[3840*2160*4];
    private static double Ramp(double z)
    {
        z=Math.Clamp(z,0,1);return z*z*(3-2*z);
    }
    internal (double L,double R) Light(int level)
    {
        double high=unseen?133:151,dim=unseen?19:21,mid=unseen?61:68;
        var (a,b)=Math.Abs(level) switch
        {
            0=>(high,high), 1=>(dim,mid), 2=>(unseen?31d:34d,mid), _=>(dim,dim)
        };
        return level<0?(b,a):(a,b);
    }
    private double Narrow(Scene scene,int side,double ms)
    {
        double value=0;
        foreach(var p in scene.Pulses)
        {
            bool fellow=p.Side!=side;
            double t=ms-p.On-(fellow?p.Offset:0);
            double z=Math.Clamp(Math.Min(t/p.Rise,(p.Rise+p.Hold+p.Fall-t)/p.Fall),0,1);
            double wave=unseen ? (1-Math.Cos(Math.PI*Math.Pow(z,1.23)))/2 : .55*z+.45*Ramp(z);
            value+=wave*(fellow?p.Companion:p.Depth);
        }
        return value;
    }
    internal IEnumerable<(int Index,int Ms,Clock Clock)> Times(Scene s)
    {
        int limit=s.Pulses.Length==0?(unseen?923:848):s.Pulses.Max(p=>p.End+p.Offset)+220;
        long receipt=0;
        int jump=0,prev=-1;
        for(int i=0,ms=0;ms<limit;i++,ms+=unseen?((i%4) switch {0=>19,1=>27,2=>21,_=>23}):24)
        {
            bool fault=s.FaultAt>0&&ms>=s.FaultAt&&prev<s.FaultAt;
            if(fault&&s.Effect==Effect.Seq)jump+=2;
            if(fault&&s.Effect==Effect.LongGap) ms+=86;
            long actual=1_000_000L+ms*1000L;
            long lag=unseen?13_000+(i%3)*2_000:12_000;
            if(fault && s.Effect==Effect.Old)lag=100_000;
            if(fault && s.Effect==Effect.Pause)lag=78_000;
            receipt=Math.Max(receipt+1000,actual+lag);
            long capture=fault&&s.Effect==Effect.Duplicate?1_000_000L+prev*1000L:actual;
            long source=fault&&s.Effect==Effect.Source?3_000_000L+prev*1000L:actual+2_000_000;
            yield return (i,ms,new(i+1+jump,capture,source,receipt));
            prev=ms;
        }
    }
    internal (EyeSite? L,EyeSite? R,double TruthL,double TruthR) Paint(Scene s,int i,int ms,bool fault)
    {
        int h=unseen?147:89;
        double phase=(unseen?-.0091:.0078)*ms;
        int shift=s.Effect==Effect.Head?(int)Math.Round(14*Math.Sin(phase)):0;
        if(s.Effect==Effect.Head) h+=(int)Math.Round(8*Math.Cos(phase));
        var (dy,dx)=Math.SinCos(Math.Atan2(h,287));
        var (l,r)=Light(s.Level);
        var a=Eye(s,1,l,2207+shift,1080+h+shift/2,dx,dy,i,ms,fault);
        var b=Eye(s,-1,r,1633+shift,1080-h+shift/2,dx,dy,i,ms,fault);
        return (fault&&s.Effect==Effect.Drop?null:a.Site,b.Site,a.Extent,b.Extent);
    }
    private (EyeSite Site,double Extent) Eye(Scene s,int side,double level,int x,int y,
        double dx,double dy,int i,int ms,bool fault)
    {
        double w=unseen?(side==1?157:169):(side==1?144:136);
        double rest=(unseen?18.9:20.4)+.32*side, extent=rest-Narrow(s,side,ms);
        double phase=(unseen?-.0091:.0078)*ms+.4*side;
        double wobble=Ramp((ms-201)/155d)*Ramp((664-ms)/184d);
        double size=s.Effect==Effect.Scale?1+.18*side*wobble:1;
        double offset=s.Effect==Effect.Offset?side*.128*w*wobble:0;
        var site=new EyeSite(x+offset*.6,y+offset,w*size,side==1);
        bool glint=s.Effect is Effect.Glint or Effect.Mixed, shade=s.Effect is Effect.Shade or Effect.Mixed;
        bool gaze=s.Effect==Effect.Gaze||unseen&&s.Effect==Effect.Mixed;
        bool smear=s.Effect==Effect.Smear, lash=s.Effect==Effect.Lash;
        double light=s.Effect==Effect.Exposure ? .71+.4*Math.Sin(phase-.4*side) : 1;
        double iris=.144*Math.Sin(phase),hx=.16*Math.Cos(phase*1.1),hy=.045*Math.Sin(phase*1.3);
        double cut=.17*Math.Cos(phase), blur=unseen?.022+.008*Math.Cos(phase):.021;
        uint seed=unchecked((unseen?0x8b1a097du:0x35c72491u)^(side==1?0x7c11c521u:0x61e94c0bu)^(uint)i*0x845c2147u);
        int radius=(int)Math.Ceiling(.5*w)+3;
        for(int j=-radius;j<=radius;j++)
        for(int k=-radius;k<=radius;k++)
        {
            double u=(k*dx+j*dy)/w,v=(j*dx-k*dy)/w;
            double arch=unseen?1-1.65*u*u-2.3*u*u*u*u+.055*u*side:1-2.02*u*u;
            double height=extent*.01*arch;
            double upper=.023-(unseen?.66:.61)*height+.021*u*side,lower=upper+height;
            double scale=w/(unseen?3.35:2.65);
            double opacity=Ramp(.5+scale*Math.Min(v-upper,lower-v));
            if(smear)
            {
                double sum=opacity;
                for(int z=1;z<=2;z++)
                {
                    double d=blur*z*.5;
                    sum+=Ramp(.5+scale*Math.Min(v-upper+d,lower-v-d))+
                         Ramp(.5+scale*Math.Min(v-upper-d,lower-v+d));
                }
                opacity=sum*.2;
            }
            double pattern=unseen?Math.Cos(42*u+17*v)*Math.Sin(67*v-11*u+side):Math.Sin(32*u-19*v+side);
            double contrast=(unseen?.535:.56)+.05*pattern;
            if(gaze)
            {
                double d=(u-iris)*(u-iris)+v*v;
                if(d<.004)contrast=.77;
                else if(d>.017)contrast=-.22;
            }
            double value=1+.045*pattern+.095*u*side-.068*v-contrast*opacity;
            if(lash&&Math.Abs(v-upper+.042+.011*Math.Cos(19*u+side))<.009)value-=.76;
            if(shade)value*=.37+.63*Ramp(.5+22*(v+(unseen?-.31:.17)*u-cut));
            if(glint&&(u-hx)*(u-hx)+3*(v-hy)*(v-hy)<.0031)value+=2.3;
            seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
            double noise=((seed&255)+((seed>>8)&255)+((seed>>16)&255)+(seed>>24)-510d)*.0067658;
            double gray=level*value*light+noise*(unseen?1.64:1.25);
            if(fault&&s.Effect==Effect.Blank&&side==1)gray=0;
            int pos=4*((y+j)*3840+x+k);
            byte color=(byte)Math.Clamp(Math.Round(gray),0,255);
            Raw[pos]=Raw[pos+1]=Raw[pos+2]=color;Raw[pos+3]=255;
        }
        return(site,extent);
    }
}
