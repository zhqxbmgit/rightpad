using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.JointStudy;

internal readonly record struct MissingStats(int LowReference,int LowContrast,int Other,
    int AlsoMeasured,RangeStats Light,RangeStats Contrast,RangeStats Time,RangeStats Iso,int BothReported)
{
    internal int Total=>LowReference+LowContrast+Other;
}

internal enum Limit { Reference, Contrast, Other }

// Necessary conditions of the frozen TailPixels.Measure, evaluated only on a miss.
// These are upper bounds on eligible columns, not anatomical or lighting diagnoses.
internal sealed class Missing
{
    private readonly Samples light=new(),contrast=new(),time=new(),iso=new();
    private int low,weak,other,also,both;

    internal static Limit Probe(ReadOnlySpan<byte> raw,EyeSite eye,double dx,double dy)
    {
        int radius=(int)Math.Round(.26*eye.Width),n=2*radius+1,m=radius/6;
        Span<int> column=stackalloc int[203];
        int lit=0,distinct=0;
        for(int i=0;i<25;i++)
        {
            double x=(i-12)*eye.Width/40;
            int top=0,bottom=0;
            for(int j=0;j<n;j++)
            {
                double y=j-radius;
                int u=(int)Math.Round(eye.X+dx*x-dy*y),v=(int)Math.Round(eye.Y+dy*x+dx*y);
                if(u<1 || u>=3839 || v<0 || v>=2160) return Limit.Other;
                int p=(v*3840+u)*4,sum=0;
                for(int k=p-4;k<=p+4;k+=4)
                    sum+=29*raw[k]+150*raw[k+1]+77*raw[k+2];
                column[j]=sum/768;
                if(j<m) top+=column[j];
                if(j>=n-m) bottom+=column[j];
            }
            int skin=Math.Min(top,bottom)/m;
            if(skin<24) continue;
            lit++;
            for(int j=m;j<n-m;j++)
            {
                if(skin-(column[j-1]+column[j]+column[j+1])/3<14) continue;
                distinct++;
                break;
            }
        }
        return lit<4?Limit.Reference:distinct<4?Limit.Contrast:Limit.Other;
    }

    internal void Add(Limit? why,EyeQuality eye,SignalEye result,FrameExposure frame)
    {
        if(why==null) return;
        if(result.Band.HasValue) throw new InvalidDataException("unexpected band");
        if(why==Limit.Reference) low++;
        else if(why==Limit.Contrast) weak++;
        else other++;
        if(result.C.HasValue) also++;
        light.Add(eye.Light);
        contrast.Add(eye.Contrast);
        time.Add(frame.ExposureMs);
        iso.Add(frame.Iso);
        if(frame.ExposureMs.HasValue && frame.Iso.HasValue) both++;
    }

    internal MissingStats Read()=>new(low,weak,other,also,light.Read(),contrast.Read(),time.Read(),iso.Read(),both);
    internal void Clear()
    {
        low=weak=other=also=both=0;
        light.Clear(); contrast.Clear(); time.Clear(); iso.Clear();
    }
}
