using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;

namespace Rightpad.Face.NightStudy;

internal enum Example { SideLight, Missing, Tradeoff }

// All three scenarios use the same tilted artificial contours. Change a patch
// only inside the synthetic raster. These are invented contrasts and timings,
// not a model of any particular camera or a transformation of a photograph.
internal static class Fixtures
{
    internal static Sites Paint(byte[] raw,FrameKey key,int sample,Example example)
    {
        int fps=key.Stage;
        long step=(key.ArrivalUs-1)%6_000_000;
        int phase=(int)(step*24/1_000_000);
        bool faint=step%1_000_000<(fps switch {60=>700_000,50=>300_000,_=>0});
        bool flat=example==Example.Tradeoff && fps==30;
        var sites=Pattern.Draw(raw,key,key.ArrivalUs+8500,phase,faint?1:0);
        int lift=fps switch {60=>0,50=>10,_=>22};
        static bool Inside(EyeSite eye,int x,int y)=>
            Math.Abs(x-Math.Round(eye.X))<=96 && Math.Abs(y-Math.Round(eye.Y))<=80;
        for(int y=30;y<2160;y+=60)
        for(int x=30;x<3840;x+=60)
        {
            if(Inside(sites.Left!.Value,x,y) || Inside(sites.Right!.Value,x,y)) continue;
            int i=4*(3840*y+x);
            raw[i]=raw[i+1]=raw[i+2]=(byte)Math.Clamp(raw[i]-56+lift,0,255);
        }
        // Re-map the two synthetic pattern fields independently. A brighter
        // field can have weaker contrast, even with nominally longer exposure.
        void Scale(EyeSite site,bool left)
        {
            int cx=(int)Math.Round(site.X),cy=(int)Math.Round(site.Y);
            int baseLevel=(left?35:69)+lift;
            int depth=flat?10:(left?24:43)+lift/2;
            for(int y=-80;y<=80;y++)
            for(int x=-96;x<=96;x++)
            {
                int i=((cy+y)*3840+cx+x)*4;
                int v=baseLevel+(raw[i]-145)*depth/100;
                raw[i]=raw[i+1]=raw[i+2]=(byte)Math.Clamp(v,0,255);
            }
        }
        if(!faint) Scale(sites.Left!.Value,true);
        Scale(sites.Right!.Value,false);
        if(example==Example.Missing && fps==50 && sample>=0 && sample<80)
            sites=sites with {Left=null};
        return sites;
    }

    internal static Results Run(Example example,byte[] raw)
    {
        using var study=new Survey();
        long start=1;
        try
        {
            foreach(int fps in new[]{60,50,30})
            {
                StreamMode mode=new(3840,2160,(uint)fps,1,"NV12");
                study.Begin(fps,mode,start);
                for(int i=-fps;i<4*fps;i++)
                {
                    int index=i+fps;
                    long at=start+index*1_000_000L/fps;
                    FrameKey key=new(fps,index+1,at);
                    var sites=Paint(raw,key,i,example);
                    long? stamp=index*TimeSpan.TicksPerSecond/fps;
                    if(example==Example.Tradeoff && fps==30 && i>=0 && i%12==5)
                        stamp=(index-1)*TimeSpan.TicksPerSecond/fps;
                    if(example==Example.Missing && fps==30)
                    {
                        if(i==9) stamp=null;
                        if(i==21) stamp=(index-1)*TimeSpan.TicksPerSecond/fps;
                    }
                    if(i%fps==0)
                    {
                        bool conflict=example==Example.Missing && fps==30;
                        ControlExposure control=new(true,-7,!conflict,8,true,900,0);
                        study.Poll(Readings.Pack(new PollResult(fps,at,at+1400,control)));
                    }
                    FrameExposure exposure=fps switch
                    {
                        60=>new(16,6400,4,1),
                        50=>new(19,5000,3,1),
                        _=>new(example==Example.Tradeoff?31:22,3200,2,1)
                    };
                    if(example==Example.Missing && fps==60)
                        exposure=i%2==0?new(16,null,null,null):new(null,6400,null,null);
                    if(example==Example.Missing && fps==30 && i==42)
                        exposure=exposure with {ExposureMs=36};
                    if(i<0) exposure=new(80,100,null,null);
                    var packet=Readings.Pack(key,new FrameInfo(mode,stamp,exposure));
                    Located? delivered=i>=0 && (fps==30 || i%2==0)?new(sites,at+10500):null;
                    study.Accept(key,packet,raw,delivered);
                }
                study.End(start+5_000_000,start+5_040_000,true);
                start+=6_000_000;
            }
            return study.Complete();
        }
        finally { Array.Clear(raw); }
    }
}
