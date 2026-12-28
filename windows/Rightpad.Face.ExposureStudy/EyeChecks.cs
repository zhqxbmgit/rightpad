using System;

namespace Rightpad.Face.ExposureStudy;

internal static class EyeChecks
{
    private static void Need(bool valid,string name)
    {
        if(!valid) throw new InvalidOperationException("4K eye measurement: "+name);
    }

    internal static void Run()
    {
        byte[] pixels=new byte[3840*2160*4];
        var left=new EyeSite(2200,1080,80);
        var right=new EyeSite(1640,1080,80);
        void Paint(Func<int,int,int> pattern)
        {
            for(int y=-60;y<=60;y++)
            for(int x=-60;x<=60;x++)
            {
                int p=4*((1080+y)*3840+2200+x);
                pixels[p]=pixels[p+1]=pixels[p+2]=checked((byte)pattern(x,y));
                pixels[p+3]=(byte)((x+y)&255); // alpha never contributes
            }
        }
        EyeQuality Measure(EyeSite site,double dx=1,double dy=0)=>
            EyeMeasure.Read(pixels,site,null,dx,dy).Left ??
            throw new InvalidOperationException("Missing generated eye region");

        var dark=new EyeQuality(0,0,0,100,0,0);
        Paint((_,_)=>250);
        var white=new EyeQuality(250,0,0,0,100,0);
        Need(EyeMeasure.Read(pixels,left,right,1,0)==new EyePair(white,dark),"unmirrored sides and white boundary");
        Need(EyeMeasure.Read(pixels,right,left,1,0)==default,"swapped sites");
        Need(EyeMeasure.Read(pixels,left,left,1,0)==default,"coincident sites");
        Need(EyeMeasure.Read(pixels,null,right,1,0)==new EyePair(null,dark),"missing left clears independently");
        Need(EyeMeasure.Read(pixels.AsSpan(4),left,right,1,0)==default,"short raster");
        Need(EyeMeasure.Read(pixels,left,right,double.NaN,0)==default &&
            EyeMeasure.Read(pixels,left,right,1,1)==default,"invalid axes");
        foreach(var bad in new EyeSite[]{new(0,0,80),new(3800,1080,80),new(2200,2150,80),
            new(2200,1080,79),new(2200,1080,385),new(double.NaN,800,80),
            new(2200,double.PositiveInfinity,80),new(2200,1080,double.NaN)})
            Need(EyeMeasure.Read(pixels,bad,right,1,0)==new EyePair(null,dark),"missing site");
        Need(Measure(new(50,26,80))==dark && Measure(new(3599,2032,384))==dark,"inclusive corners and widths");
        Need(EyeMeasure.Read(pixels,null,new(50,26,80),.8,.6)==default,"tilted corner clips");
        Need(Measure(left,.8,.6)==white,"tilted flat field");

        Paint((_,_)=>5);
        Need(Measure(left)==new EyeQuality(5,0,0,100,0,0),"black boundary");
        int center=4*(1080*3840+2200);
        pixels[center]++; // one blue step takes luma from 5 to 5.114
        const int area=101*53;
        var single=Measure(left);
        Need(Math.Abs(single.Light-(5+.114/area))<1e-10 && single.Black==100d*(area-1)/area,
            "unrounded BGRA clipping");
        Paint((x,_)=>100+x);
        var ramp=Measure(left);
        Need(ramp.Light==100 && Math.Abs(ramp.Contrast-Math.Sqrt(850))<1e-10 &&
            ramp.Edge==0 && ramp.Residual==0,"linear ramp");
        Need(Math.Abs(Measure(left,0,1).Contrast-Math.Sqrt(234))<1e-10,"rotated extent");

        Paint((x,y)=>((x+y)&1)*255);
        var pattern=Measure(left);
        Need(pattern.Edge==1020 && pattern.Residual==255 && pattern.Black==100d*((area+1)/2)/area &&
            pattern.White==100d*(area/2)/area,"checkerboard bounds");
        // 98 interior columns, half with a zero cross difference and half with 8.
        Paint((x,y)=>56+(x<=1 ? 0 : ((x-1)&1)*(y&1)*8));
        Need(Measure(left with { X=2200.5 }).Residual==2,"even median");
        Array.Clear(pixels);
        Need(Measure(left)==dark,"no previous image");
    }
}
