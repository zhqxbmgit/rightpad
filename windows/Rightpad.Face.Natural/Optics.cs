using System.Diagnostics;

namespace Rightpad.Face.Natural;

// Measured on full resolution, unmirrored, upright input. Histogram bins
// contain no frame sequence, eye crop, coordinates or landmark history.
internal sealed class Optics(bool compare=false,bool rates=false)
{
    internal const int Seconds=20;
    private static readonly string[] Labels=[
        "faceWidthPct","faceHeightPct","leftMarginPct","rightMarginPct","topMarginPct","bottomMarginPct","boxAreaPct",
        "leftWidthPx","leftGapMeanPx","leftGapCenterPx","leftLuma","leftContrast","leftLapRms","leftExtremePct",
        "rightWidthPx","rightGapMeanPx","rightGapCenterPx","rightLuma","rightContrast","rightLapRms","rightExtremePct"
    ];
    private readonly Histogram[] measures=Labels.Select(_=>new Histogram()).ToArray();
    private readonly double[] min=Labels.Select(_=>double.PositiveInfinity).ToArray();
    internal readonly byte[] Buffer=new byte[(Labels.Length+(rates ? 2 : 0))*8];
    private readonly Histogram[] detail=Enumerable.Range(0,8).Select(_=>new Histogram()).ToArray();
    private readonly double[] last=[-1,-1,-1,-1];
    private long previous;
    private void RecordDetails(Reading r,double[] v,bool validationOnly=false)
    {
        for(int i=0;i<2;i++)
        {
            var noise=BitConverter.ToDouble(Buffer,8*(Labels.Length+i));
            if(noise!=-1 && (!r.Found || !(noise is >=0 and <=255.001)) ||
                (noise==-1)!=(v[10+i*7]==-1)) throw new InvalidDataException("residual");
            if(validationOnly) continue;
            detail[i].Add(noise);
            detail[i+2].Add(r.Values[i]);
        }
        if(validationOnly) return;
        // Only the last four scalar values are used for adjacent-sample differences.
        for(int i=0;i<4;i++)
        {
            double x=i<2 ? r.Values[i] : v[i==2 ? 8 : 15];
            if(x>=0 && last[i]>=0 && Stopwatch.GetElapsedTime(previous,r.At).TotalMilliseconds<=100)
                detail[4+i].Add(Math.Abs(x-last[i]));
            last[i]=x;
        }
        previous=r.At;
    }
    private int total, face, box, patches, gaps, stale;
    internal string EyeDetailSummary()=>detail[2].SummaryText("leftBlinkScore100")+Environment.NewLine+
        detail[3].SummaryText("rightBlinkScore100");
    private double worstRadius;
    internal (string Left,string Right) EyeWidths => (measures[7].MedianPixels,measures[14].MedianPixels);
    internal void Record(Reading r)=>Record(r,false);
    internal void Record(Reading r,bool validationOnly)
    {
        double[] v=new double[Labels.Length];
        for(int i=0;i<v.Length;i++)
        {
            double x=BitConverter.ToDouble(Buffer,i*8);
            double limit=i<7 ? 100 : ((i-7)%7) switch { 3 or 4=>255, 5=>1020, 6=>compare ? 1020 : 100, _=>4500 };
            if (x!=-1 && (!r.Found || !(x>=0 && x<=limit+.001))) throw new InvalidDataException("optical range");
            v[i]=x;
        }
        if(v[0]>=0 && (Math.Abs(v[2]+v[0]+v[3]-100)>.001 || Math.Abs(v[4]+v[1]+v[5]-100)>.001 ||
            Math.Abs(v[0]*v[1]/100-v[6])>.001)) throw new InvalidDataException("optical box");
        if(validationOnly)
        {
            if(rates) RecordDetails(r,v,true);
            return;
        }
        if (Stopwatch.GetElapsedTime(r.At).TotalMilliseconds>=250) { stale++; return; }
        total++;
        if(rates) RecordDetails(r,v);
        if(!r.Found) return;
        face++;
        if(v[0]>=0)
        {
            box++;
            double margin=Math.Min(Math.Min(v[2],v[3]),Math.Min(v[4],v[5]));
            worstRadius=Math.Max(worstRadius,50-margin);
        }
        if(v[12]>=0 && v[19]>=0) patches++;
        if(v[8]>=0 && v[15]>=0) gaps++;
        for(int i=0;i<v.Length;i++)
        {
            if(v[i]<0) continue;
            min[i]=Math.Min(min[i],v[i]);
            measures[i].Add(v[i]);
        }
    }

    internal string NearSummary()
    {
        var lines=new List<string> { $"OPTICS fresh={total} face={face} box={box} patches={patches} gaps={gaps} late={stale}" };
        for(int i=0;i<Labels.Length;i++)
        {
            var label=Labels[i].Replace("ExtremePct","CommonEdge");
            lines.Add(measures[i].SummaryText(label)+(double.IsFinite(min[i]) ?
                FormattableString.Invariant($" min={min[i]:F2}") : ""));
        }
        lines.Add(detail[0].SummaryText("leftResidual"));
        lines.Add(detail[1].SummaryText("rightResidual"));
        return string.Join(Environment.NewLine,lines);
    }

    internal void Report(bool offline)
    {
        Console.WriteLine($"OPTICS fresh={total} face={face} box={box} bothPatches={patches} bothGaps={gaps} late={stale}");
        if(offline)
        {
            if(total<(compare ? 3 : 10) || face!=0 || box!=0 || gaps!=0 || patches!=0) throw new InvalidDataException("pattern optics");
            Console.WriteLine("PASS known geometry, sharp edge, flat patch, clipping, absent and invalid metrics");
            return;
        }
        for(int i=0;i<Labels.Length;i++)
            measures[i].Report((compare ? Labels[i].Replace("ExtremePct","CommonEdge") : Labels[i])+
                (double.IsFinite(min[i]) ? FormattableString.Invariant($" min={min[i]:F2}") : ""));
        if(rates)
        {
            string[] names=["leftResidual","rightResidual","leftBlink","rightBlink",
                "leftBlinkDelta","rightBlinkDelta","leftGapDelta","rightGapDelta"];
            for(int i=0;i<detail.Length;i++) detail[i].Report(names[i]);
        }
        if(box>0 && worstRadius>0)
            Console.WriteLine(FormattableString.Invariant($"CENTER_CROP relativeFactorWith5PctBorder={45/worstRadius:F3}"));
    }

    internal static void Test()
    {
        var probe=new Optics();
        double[] fixture=[50,75,25,25,12.5,12.5,37.5,40,12,12,100,0,0,0,40,6,6,100,0,0,0];
        for(int i=0;i<fixture.Length;i++) BitConverter.TryWriteBytes(probe.Buffer.AsSpan(8*i),fixture[i]);
        var rate=new Optics(true,true);
        probe.Buffer.CopyTo(rate.Buffer,0);
        var row=new Reading(Stopwatch.GetTimestamp(),true,[10,20,0,0,0]);
        rate.Record(row);
        rate.Record(row with { At=Stopwatch.GetTimestamp() });
        BitConverter.TryWriteBytes(rate.Buffer.AsSpan(21*8),double.NaN);
        bool rejected=false;
        try { rate.Record(row); }
        catch(InvalidDataException) { rejected=true; }
        if(!rejected) throw new InvalidDataException("bad residual accepted");
        probe.Record(new Reading(Stopwatch.GetTimestamp(),true,[]));
        if(probe.box!=1 || probe.patches!=1 || probe.gaps!=1 || probe.worstRadius!=37.5)
            throw new InvalidDataException("box and eye check");
        var absent=new Reading(Stopwatch.GetTimestamp(),false,[]);
        Array.Fill(probe.Buffer,(byte)255);
        try { probe.Record(absent); }
        catch(InvalidDataException)
        {
            Array.Clear(probe.Buffer);
            try { probe.Record(absent); }
            catch(InvalidDataException) { Console.WriteLine("PASS reject NaN and false zero for no face"); return; }
        }
        throw new InvalidDataException("optics packet");
    }
}
