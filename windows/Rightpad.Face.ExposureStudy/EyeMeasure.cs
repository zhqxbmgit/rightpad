using System;

namespace Rightpad.Face.ExposureStudy;

internal readonly record struct EyeSite(double X,double Y,double Width);
internal readonly record struct EyeQuality(double Light,double Contrast,double Edge,
    double Black,double White,double Residual);
internal readonly record struct EyePair(EyeQuality? Left,EyeQuality? Right);

// Input is the entire decoded, unmirrored 4K BGRA raster. The caller owns its
// lifetime and must match the sites to this frame. No crop or pixel survives Read.
internal static class EyeMeasure
{
    private const int Width=3840,Height=2160,Stride=Width*4;

    // Axis points from the subject's right eye toward the subject's left.
    internal static EyePair Read(ReadOnlySpan<byte> bgra,EyeSite? left,EyeSite? right,double dx,double dy)
    {
        double norm=dx*dx+dy*dy;
        if(bgra.Length!=Stride*Height || !(Math.Abs(norm-1)<.001)) return default;
        double length=Math.Sqrt(norm);
        dx/=length; dy/=length;
        EyeQuality? a=Measure(bgra,left,dx,dy), b=Measure(bgra,right,dx,dy);
        if(a.HasValue && b.HasValue && left is {} l && right is {} r &&
            (l.X-r.X)*dx+(l.Y-r.Y)*dy<=0) return default;
        return new(a,b);
    }

    // Keep 1/1000 luminance units through both clipping tests and derivatives.
    private static int Gray(ReadOnlySpan<byte> data,int p)=>
        114*data[p]+587*data[p+1]+299*data[p+2];

    private static EyeQuality? Measure(ReadOnlySpan<byte> data,EyeSite? site,double dx,double dy)
    {
        if(site is not {} s || !(s.Width is >=80 and <=384) ||
            !(s.X is >=0 and <Width) || !(s.Y is >=0 and <Height)) return null;

        // P3u relative field in native coordinates. Select actual pixel centers
        // inside the tilted rectangle; rotating the image would smooth the signal.
        double rx=Math.Round(.625*s.Width),ry=Math.Round(.33*s.Width);
        double ex=rx*Math.Abs(dx)+ry*Math.Abs(dy),ey=rx*Math.Abs(dy)+ry*Math.Abs(dx);
        if(s.X-ex<0 || s.X+ex>Width-1 || s.Y-ey<0 || s.Y+ey>Height-1) return null;
        int x0=(int)Math.Ceiling(s.X-ex),x1=(int)Math.Floor(s.X+ex);
        int y0=(int)Math.Ceiling(s.Y-ey),y1=(int)Math.Floor(s.Y+ey);
        double margin=Math.Abs(dx)+Math.Abs(dy); // full 3x3 neighborhood inside the field
        Span<int> bins=stackalloc int[511];
        bins.Clear();
        int count=0,inner=0,black=0,white=0;
        long sum=0,squares=0,edges=0;
        for(int y=y0;y<=y1;y++)
        {
            double u0=dy*(y-s.Y),v0=dx*(y-s.Y);
            int p=y*Stride+4*x0;
            for(int x=x0;x<=x1;x++,p+=4)
            {
                double u=Math.Abs(dx*(x-s.X)+u0),v=Math.Abs(v0-dy*(x-s.X));
                if(u>rx || v>ry) continue;
                int g=Gray(data,p);
                sum+=g;
                squares+=(long)g*g;
                if(g<=5000) black++;
                if(g>=250000) white++;
                count++;

                if(u>rx-margin || v>ry-margin) continue;
                int east=Gray(data,p+4),south=Gray(data,p+Stride);
                int lap=east+south+Gray(data,p-4)+Gray(data,p-Stride)-4*g;
                edges+=(long)lap*lap;
                int diff=Math.Abs(g+Gray(data,p+Stride+4)-east-south);
                bins[(diff+500)/1000]++;
                inner++;
            }
        }
        if(inner==0) return null;
        double mean=sum/(double)count;
        return new(mean/1000,Math.Sqrt(Math.Max(0,squares/(double)count-mean*mean))/1000,
            Math.Sqrt(edges/(double)inner)/1000,100d*black/count,100d*white/count,Median(bins,inner));
    }

    // Median absolute diagonal difference divided by two, in 0.5-level bins.
    // Like edge energy, this also responds to texture and compression.
    private static double Median(ReadOnlySpan<int> bins,int n)
    {
        int low=-1,seen=0;
        for(int i=0;i<bins.Length;i++)
        {
            seen+=bins[i];
            if(low<0 && seen>(n-1)/2) low=i;
            if(seen>n/2) return (low+i)*.25;
        }
        throw new InvalidOperationException("Incomplete residual histogram");
    }
}
