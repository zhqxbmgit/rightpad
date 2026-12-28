using System.Diagnostics;

namespace Rightpad.Face.Natural;

// A single-frame image measurement, independent of lid landmarks and scores.
// The dark band can include lashes even with the eye shut. It is not a lid gap.
internal sealed class TailPixels(bool cued=false,bool lamps=false,bool trio=false)
{
    internal TailTrio? Trio { get; }=trio ? new() : null;
    internal TailLamps? Lamps { get; }=lamps ? new(sustained:true,hybrid:true) : null;
    internal TailCues? Cues { get; }=cued ? new(sustained:true) : null;
    private readonly TailMotion? motion=cued || lamps ? new(allowPartial:lamps) : null;
    private sealed class Eye
    {
        internal readonly Histogram Widths=new(),Low=new(),High=new();
        internal int Located,Measured,MissingGap,Extra;

        internal void Add(double? band,bool gap,double score)
        {
            Located++;
            if(!gap) MissingGap++;
            if(band is not double value) return;
            Measured++;
            if(!gap) Extra++;
            Widths.Add(value);
            // Descriptive bins for comparison only, no action thresholds.
            if(score is >=0 and <=25) Low.Add(value);
            if(score is >=75 and <=100) High.Add(value);
        }
        internal string Report(string side)=>string.Join(Environment.NewLine,
            $"PIXEL {side} located={Located} measured={Measured} gapMissing={MissingGap} measuredWithoutGap={Extra}",
            Widths.SummaryText(side+"DarkHeightPct"),Low.SummaryText(side+"HeightBlink0to25"),
            High.SummaryText(side+"HeightBlink75to100"));
    }

    private readonly Eye left=new(),right=new();
    private readonly Histogram cost=new();
    private int frames,paired;
    internal bool Empty(int expected)=>frames==expected && left.Located==0 && right.Located==0 && paired==0;
    internal string Result=>$"共 {frames} 帧，左右眼都能测到暗带 {paired} 帧";
    internal string Report()=>string.Join(Environment.NewLine,
        $"PIXELS frames={frames} paired={paired}",left.Report("left"),right.Report("right"),
        cost.SummaryText("pixelAnalysisMs"))+(Cues==null ? "" : Environment.NewLine+Cues.Report())+
        (Lamps==null ? "" : Environment.NewLine+Lamps.Report())+
        (Trio==null ? "" : Environment.NewLine+Trio.Report());

    private void Pair(Reading reading,long number,double l,double r,double? a,double? b,ReadOnlySpan<byte> raw=default,
        TailMotion.Site leftSite=default,TailMotion.Site rightSite=default)
    {
        if(motion==null) return;
        long at=reading.At,now=Stopwatch.GetTimestamp();
        // The guided comparison measures both methods independently. For
        // lamps an unusable primary frame must break both histories.
        if(Lamps!=null && !(l is >=0 and <=100 && r is >=0 and <=100 &&
            a is >0 and <=40 && b is >0 and <=40)) leftSite=rightSite=default;
        static long Us(long ticks)=>Stopwatch.GetElapsedTime(0,ticks).Ticks/10;
        var result=motion.Observe(raw,leftSite,rightSite,Us(at),Us(now));
        Cues?.Add(at,l,r,a,b,now,result);
        if(Lamps==null) return;
        long received=Stopwatch.GetTimestamp();
        Lamps.Add(at,l,r,a,b,received,result);
        // Geometry and band availability belong only to the hybrid method.
        Trio?.Add(number,reading,received,Lamps.Read(received));
    }

    internal static TailMotion.Site Site(int x,int y,double width,double sin,double cos)
    {
        double a=2*(x-959.5),b=2*(y-539.5);
        return new(1919.5+cos*a+sin*b,1079.5-sin*a+cos*b,width);
    }

    // Called after TailResolution verifies the ticket and both locations.
    internal void Record(Reading reading,int angle,ReadOnlySpan<byte> raw,byte[] centers,Optics optics)
    {
        frames++;
        long began=Stopwatch.GetTimestamp(),number=BitConverter.ToInt64(centers,0);
        if(!reading.Found || Stopwatch.GetElapsedTime(reading.At,began).TotalMilliseconds>=100)
        {
            Pair(reading,number,-1,-1,null,null);
            return;
        }
        int lx=BitConverter.ToInt32(centers,16),ly=BitConverter.ToInt32(centers,20);
        int rx=BitConverter.ToInt32(centers,24),ry=BitConverter.ToInt32(centers,28);
        // Model-left appears on the right of the unmirrored, upright image.
        // Residual head roll comes from the eye centers, never from lid gaps.
        double roll=0;
        if(lx>=0 && rx>=0)
        {
            if(lx<=rx || Math.Abs(ly-ry)>(lx-rx)*.5)
            {
                Pair(reading,number,-1,-1,null,null);
                return;
            }
            roll=Math.Atan2(ly-ry,lx-rx);
        }
        var (sin,cos)=Math.SinCos(angle*Math.PI/180);
        var (dy,dx)=Math.SinCos(roll-angle*Math.PI/180);
        double? leftBand=null,rightBand=null;
        TailMotion.Site leftSite=default,rightSite=default;
        for(int side=0;side<2;side++)
        {
            int x=side==0 ? lx : rx,y=side==0 ? ly : ry;
            if(x<0) continue;
            int offset=(7+side*7)*8;
            double width=2*BitConverter.ToDouble(optics.Buffer,offset);
            var site=Site(x,y,width,sin,cos);
            double? band=Measure(raw,site.X,site.Y,dx,dy,width);
            (side==0 ? left : right).Add(band,BitConverter.ToDouble(optics.Buffer,offset+8)>=0,reading.Values[side]);
            if(side==0) { leftBand=band; leftSite=site; }
            else { rightBand=band; rightSite=site; }
        }
        if(leftBand.HasValue && rightBand.HasValue) paired++;
        Pair(reading,number,reading.Values[0],reading.Values[1],leftBand,rightBand,raw,leftSite,rightSite);
        cost.Add(Stopwatch.GetElapsedTime(began).TotalMilliseconds);
    }

    // Sample native pixels along 25 narrow vertical strips across the middle
    // 60% of the eye. Each strip uses its own skin reference above and below.
    internal static double? Measure(ReadOnlySpan<byte> raw,double cx,double cy,double dx,double dy,double width)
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
            if(skin<24 || skin-darkest<14) continue;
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
            best=Math.Max(best,group[(count-1)/2]);
        }
        return best==0 ? null : 100d*best/width;
    }
}
