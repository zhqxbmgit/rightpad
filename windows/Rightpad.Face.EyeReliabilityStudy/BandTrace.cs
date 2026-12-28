using Rightpad.Face.Natural;
namespace Rightpad.Face.EyeReliabilityStudy;

// Instrumented local copy of Baseline.cs. One instance per measurement.
// A tie has no unique provenance, so retain every compatible median witness.
internal readonly record struct Witness(int Column,double U,double Top,double Bottom);
internal sealed class BandTrace
{
    internal int Low,Faint;
    private readonly int[] begins=new int[25];
    internal readonly SortedDictionary<int,Witness> Winners=new();
    // Sample native pixels along 25 narrow vertical strips across the middle
    // 60% of the eye. Each strip uses its own skin reference above and below.
    internal double? Measure(ReadOnlySpan<byte> raw,double cx,double cy,double dx,double dy,double width)
    {
        if(raw.Length!=UhdSlots.Bytes || !(width is >=80 and <=384)) return null;
        int radius=(int)Math.Round(.26*width);
        Span<int> column=stackalloc int[203];
        Span<int> heights=stackalloc int[25];
        Span<int> centers=stackalloc int[25];
        heights.Clear();
        for(int i=0;i<25;i++)
        {
            double x=(i-12)*width/40;
            int n=2*radius+1;
            for(int j=0;j<n;j++)
            {
                double y=j-radius;
                int u=(int)Math.Round(cx+dx*x-dy*y),v=(int)Math.Round(cy+dy*x+dx*y);
                if(u<1 || u>=3839 || v<0 || v>=2160) return null;
                int p=(v*3840+u)*4;
                int sum=0;
                for(int k=p-4;k<=p+4;k+=4) sum+=29*raw[k]+150*raw[k+1]+77*raw[k+2];
                column[j]=sum/(3*256);
            }
            int margin=radius/6,top=0,bottom=0;
            for(int j=0;j<margin;j++) { top+=column[j]; bottom+=column[n-1-j]; }
            int skin=Math.Min(top,bottom)/margin;
            int darkest=255;
            for(int j=margin;j<n-margin;j++)
            {
                // Write the smoothed signal one sample behind the read head.
                int value=(column[j-1]+column[j]+column[j+1])/3;
                column[j-1]=value;
                darkest=Math.Min(darkest,value);
            }
            if(skin<24) { Low++;continue; }
            if(skin-darkest<14) { Faint++;continue; }
            int threshold=darkest+(skin-darkest)*3/5;
            int start=-1;
            for(int j=margin;j<n-margin;j++)
            {
                if(column[j-1]<threshold)
                {
                    if(start<0) start=j;
                    continue;
                }
                if(start>margin && j-start>=3 && j-start>heights[i] &&
                    Math.Abs(start+j-1-2*radius)<=radius && j-start<=.39*width)
                {
                    heights[i]=j-start;
                    centers[i]=(start+j-1)/2;
                    begins[i]=start;
                }
                start=-1;
            }
        }
        // A single dark speck or a glint must not set the result. Keep the
        // thickest band supported by neighboring columns at a similar height.
        Span<int> group=stackalloc int[5];
        int best=0;
        for(int i=2;i<23;i++)
        {
            if(heights[i]==0) continue;
            int count=0;
            for(int k=i-2;k<=i+2;k++)
                if(heights[k]>0 && Math.Abs(centers[k]-centers[i])<=width*.06)
                    group[count++]=heights[k];
            if(count<4) continue;
            group[..count].Sort();
            int candidate=group[(count-1)/2];
            if(candidate>best) { best=candidate;Winners.Clear(); }
            if(candidate==best)
                for(int k=i-2;k<=i+2;k++)
                    if(heights[k]==best && Math.Abs(centers[k]-centers[i])<=width*.06)
                        Winners[k]=new(k,(k-12)*width/40,begins[k]-radius-.5,begins[k]+best-radius-.5);
        }
        return best==0 ? null : 100d*best/width;
    }
}
