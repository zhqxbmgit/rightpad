using System.Diagnostics;

namespace Rightpad.Face.Natural;

internal static class TailPixelTests
{
    // Synthetic contours in the unrotated source. No camera, model, or saved images.
    internal static void Paint(byte[] raw,int cx,int cy,double width,double tilt,double gap,int skin,
        double gaze=0,bool glint=false)
    {
        var (sin,cos)=Math.SinCos(tilt*Math.PI/180);
        for(int y=-165;y<=165;y++)
        for(int x=-165;x<=165;x++)
        {
            double u=(x*cos+y*sin)/width,v=(y*cos-x*sin)/width;
            double curve=Math.Max(0,1-4*u*u);
            double top=.025-.62*gap*curve,bottom=.025+.38*gap*curve;
            double value=skin;
            if(Math.Abs(u)<.5)
            {
                if(v>top && v<bottom)
                    value=(u-gaze)*(u-gaze)+v*v<.027 ? skin*.33 : skin*1.35;
                if(Math.Abs(v-top)<.014) value=skin*.18;
                if(glint && Math.Abs(u-gaze)<.018 && Math.Abs(v)<.02) value=252;
            }
            int p=4*((cy+y)*3840+cx+x);
            int noise=((x*79+y*37)&7)-3;
            byte luma=(byte)Math.Clamp((int)value+noise,0,255);
            raw[p]=raw[p+1]=raw[p+2]=luma;
            raw[p+3]=255;
        }
    }
    internal static void Check()
    {
        static void Require(bool ok,string name)
        {
            if(!ok) throw new InvalidDataException("pixel fixture "+name);
        }
        var raw=new byte[UhdSlots.Bytes];
        double Band(double gap,int skin,double width,double angle,double gaze=0,bool glint=false)
        {
            Paint(raw,1920,1080,width,angle,gap,skin,gaze,glint);
            var (sin,cos)=Math.SinCos(angle*Math.PI/180);
            return TailPixels.Measure(raw,1920,1080,cos,sin,width) ?? -1;
        }
        foreach(var (width,skin,angle) in new[]{(244,122,22),(281,93,22),(180,76,-9),(320,155,0)})
        {
            double open=Band(.20,skin,width,angle,.09,true);
            double narrow=Band(.09,skin,width,angle,-.08);
            double closed=Band(0,skin,width,angle);
            Require(open is >16 and <26 && narrow is >6 and <14 && closed is >0 and <6,"ordering");
            Console.WriteLine(FormattableString.Invariant($"PIXEL_FIXTURE width={width} skin={skin} angle={angle} open={open:F1} narrow={narrow:F1} closed={closed:F1}"));
        }
        Require(Band(.18,14,244,22)<0,"too dark");
        Array.Fill(raw,(byte)105);
        Require(TailPixels.Measure(raw,1920,1080,1,0,250)==null,"uniform");
        Require(TailPixels.Measure(raw,5,100,1,0,250)==null,"boundary");
        for(int y=1030;y<1110;y++) Array.Clear(raw,4*(3840*y+1918),4*5);
        Require(TailPixels.Measure(raw,1920,1080,1,0,250)==null,"isolated mark");

        // Two sites projected through the actual -22° preview. Keep scores
        // fixed, deliberately omit lid geometry on the left, then swap sides.
        var ticket=new byte[TailEyeFeed.Bytes];
        var optics=new Optics(true,true);
        var analysis=new TailResolution(2);
        void Put(int i,int v)=>BitConverter.TryWriteBytes(ticket.AsSpan(i),v);
        void Metric(int i,double v)=>BitConverter.TryWriteBytes(optics.Buffer.AsSpan(8*i),v);
        Put(0,1); Put(16,1120); Put(20,540); Put(24,800); Put(28,540);
        Metric(7,122); Metric(8,-1); Metric(14,140); Metric(15,20);
        void Inspect(TailPixels target,long sequence=1,bool stale=false)
        {
            var at=Stopwatch.GetTimestamp()-(stale ? Stopwatch.Frequency : 0);
            BitConverter.TryWriteBytes(ticket.AsSpan(8),at);
            analysis.Inspect(sequence,new Reading(at,true,[5,95,0,0,0]),-22,raw,ticket,optics,target);
        }
        foreach(var (lg,rg) in new[]{(0d,.09),(.09,0d),(0d,0d)})
        {
            Paint(raw,2217,1201,244,22,lg,122);
            Paint(raw,1623,961,280,22,rg,93);
            var target=new TailPixels();
            Inspect(target);
            string report=target.Report();
            Require(report.Contains("frames=1 paired=1") && report.Contains("left located=1 measured=1 gapMissing=1 measuredWithoutGap=1") &&
                report.Contains("leftHeightBlink0to25 n=1") && report.Contains("rightHeightBlink75to100 n=1"),"paired");
            foreach(string side in new[]{"left","right"})
            {
                var line=report.Split(Environment.NewLine).Single(x=>x.StartsWith(side+"DarkHeightPct "));
                double value=double.Parse(line.Split("median=")[1].Split(' ')[0],System.Globalization.CultureInfo.InvariantCulture);
                Require((side=="left" ? lg : rg)==0 ? value is >0 and <6 : value is >6 and <14,"side");
            }
        }
        var empty=new TailPixels();
        Inspect(empty,stale:true);
        Require(empty.Empty(1),"stale");
        try { Inspect(empty,2); throw new InvalidOperationException("accepted wrong frame"); }
        catch(InvalidDataException) { }
        Require(empty.Empty(1),"wrong frame");
        // Exercise the real ticket, inverse -22 degree projection, QPC clock
        // and native image path together, including motion before v4 is ready.
        var guided=new TailPixels(cued:true);
        var free=new TailPixels(lamps:true);
        long start=Stopwatch.GetTimestamp()-Stopwatch.Frequency/14;
        guided.Cues!.Advance(start-Stopwatch.Frequency);
        for(int i=0;i<3;i++)
        {
            Paint(raw,2217,1201,244,22,.18-.04*i,122);
            Paint(raw,1623,961,280,22,.18-.01*i,93);
            long at=start+Stopwatch.Frequency*(i*27)/1000;
            BitConverter.TryWriteBytes(ticket.AsSpan(8),at);
            analysis.Inspect(1,new Reading(at,true,[5,95,0,0,0]),-22,raw,ticket,optics,guided);
            analysis.Inspect(1,new Reading(at,true,[5,95,0,0,0]),-22,raw,ticket,optics,free);
        }
        string guidedReport=guided.Report();
        Require(guidedReport.Contains("FLOW rest eligible=3 measured=1 pairedV4=0") &&
            guidedReport.Contains("flowLeft windows=1 runs=1"),"motion mapping");
        Console.WriteLine("PASS guided native projection, 4K left motion, no legacy reference");
        Require(free.Report().Contains("LAMPS v=5 ready=False") &&
            free.Report().Contains("motionWindows=1 strictWindows=1 assisted=0,0"),"free motion mapping");
        Console.WriteLine("PASS hybrid native projection, 4K motion before reference, lamps off");
        var watch=Stopwatch.StartNew();
        const int runs=160;
        for(int i=0;i<runs;i++) empty.Record(new Reading(Stopwatch.GetTimestamp(),true,[15,20,0,0,0]),-22,raw,ticket,optics);
        Console.WriteLine(FormattableString.Invariant($"PIXEL_COST syntheticPairs={runs} meanMs={watch.Elapsed.TotalMilliseconds/runs:F3}"));
        Put(16,-1); Put(20,-1); Metric(10,-1);
        var single=new TailPixels();
        Inspect(single);
        Require(single.Report().Contains("frames=1 paired=0") && single.Report().Contains("right located=1 measured=1"),"one eye missing");
        Array.Clear(raw);
        Console.WriteLine("PASS pixel bands, both sides, accompanying squint, glint, contrast, missing geometry, stale and missing eyes");
    }
}
