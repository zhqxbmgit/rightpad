using System;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.JointStudy;

// Synthetic optical fields only. The caller can reuse the same UHD buffer.
// Every frame replaces the entire metered area, including the old contours.
internal static class Pattern
{
    internal static Sites Draw(byte[] raw,FrameKey key,long receiptUs,int step,int variant)
    {
        if(raw.Length!=3840*2160*4) throw new ArgumentException("Expected UHD BGRA",nameof(raw));
        if(variant is <0 or >6) throw new ArgumentOutOfRangeException(nameof(variant));
        var sites=Sites.Upright(key,receiptUs,new EyeSite(1040,540,65),new EyeSite(880,540,65),-22);
        int phase=step&31;
        var (wave,drift)=Math.SinCos(phase*Math.PI/16);

        // Paint the 64 x 36 field first so that any overlap samples the patch.
        int level=104+(int)Math.Round(3*wave);
        for(int y=30;y<2160;y+=60)
        for(int x=30;x<3840;x+=60)
            Gray(raw,x,y,(byte)(level+x/480+y/540));

        Paint(raw,sites.Left!.Value,sites.Dx,sites.Dy,phase,wave,drift,variant==2?0:variant);
        int right=variant switch { 2=>1, >=5=>variant, _=>0 };
        Paint(raw,sites.Right!.Value,sites.Dx,sites.Dy,phase,wave,drift,right);
        return sites;
    }

    private static void Paint(byte[] raw,EyeSite eye,double dx,double dy,int phase,double wave,double drift,int effect)
    {
        // Normal, one-sided dimming, or near-black. The same geometry and
        // deterministic noise phase are used across exposure conditions.
        var (background,depth)=effect switch { 1=>(21,15),4=>(4,3),_=>(145,100) };
        int cx=(int)Math.Round(eye.X),cy=(int)Math.Round(eye.Y);
        uint seed=(uint)(cx+phase*7919);
        for(int y=cy-80;y<=cy+80;y++)
        for(int x=cx-96;x<=cx+96;x++)
        {
            double u=((x-eye.X)*dx+(y-eye.Y)*dy)/eye.Width;
            double v=(y-eye.Y)*dx-(x-eye.X)*dy;
            double half=(12.5+.7*wave)*Math.Max(0,1-4*u*u);
            double distance=Math.Abs(v-.4*drift-2*u);
            double opacity=half>0?Math.Clamp(.5+(half-distance)*.6,0,1):0;
            if(effect==3) // Short, thin off-center streak with no central trough.
                opacity=u>-.44 && u<-.13 && Math.Abs(v)<1.8?1:0;
            if(effect==5) // A straight stripe can mimic a supported pair of edges.
                opacity=Math.Clamp(.5+10.5-Math.Abs(v-2),0,1);
            seed=unchecked(1664525u*seed+1013904223u);
            int noise=(int)(seed>>31)-(int)((seed>>30)&1);
            double value=background-depth*opacity+noise;
            if(effect==6 && Math.Abs(u-.025*wave)<.13 && Math.Abs(v-2)<5) value=255;
            Gray(raw,x,y,(byte)Math.Round(value));
        }
    }

    private static void Gray(byte[] raw,int x,int y,byte value)
    {
        int p=4*(y*3840+x);
        raw[p]=raw[p+1]=raw[p+2]=value;
        raw[p+3]=255;
    }
}
