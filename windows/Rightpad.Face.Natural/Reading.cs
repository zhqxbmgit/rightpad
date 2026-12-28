using System.Diagnostics;
#if !PERSONAL_REPLAY
using Rightpad.Face.Camera;
#endif

namespace Rightpad.Face.Natural;

internal sealed record Reading(long At, bool Found, double[] Values)
{
#if !PERSONAL_REPLAY
    internal static Reading Decode(byte[] packet, long number, long at, byte[] proof, out double inferenceMs,bool direct=false)
    {
        long Long(int i) => BitConverter.ToInt64(packet,i);
        long begin = Long(16), end = Long(24);
        int found = BitConverter.ToInt32(packet,32), flags = BitConverter.ToInt32(packet,36);
        if (Long(0)!=number || Long(8)!=at || begin<at || end<begin || end>Stopwatch.GetTimestamp() ||
            !packet.AsSpan(80).SequenceEqual(proof) || found is not (0 or 1) ||
            flags is <0 or >7 || (found==0 && flags!=0) || (direct && flags!=found))
            throw new InvalidDataException("observation ticket");
        var values = new double[5];
        for (int i=0; i<5; i++)
        {
            int bit = i<2 ? 1 : i==2 ? 2 : 4;
            double value = BitConverter.ToDouble(packet,40+i*8);
            if ((flags & bit)!=0 ? !(value is >=0 and <=1) : value!=-1)
                throw new InvalidDataException("invalid or unpaired score");
            values[i]=direct ? value : 100*value;
        }
        inferenceMs=Stopwatch.GetElapsedTime(begin,end).TotalMilliseconds;
        return new(at,found==1,values);
    }

    internal static void Test()
    {
        long at=Stopwatch.GetTimestamp();
        byte[] packet=new byte[112], proof=new byte[32];
        void Put(int i,long value) => BitConverter.TryWriteBytes(packet.AsSpan(i),value);
        Put(0,1); Put(8,at); Put(16,at); Put(24,at);
        packet[32]=1; packet[36]=7;
        for (int i=0; i<5; i++) Put(40+8*i,BitConverter.DoubleToInt64Bits(1));
        var valid=Decode(packet,1,at,proof,out _);
        if (!valid.Found || valid.Values.Any(v=>v!=100)) throw new InvalidDataException("positive adapter");
        void Reject()
        {
            try { Decode(packet,1,at,proof,out _); }
            catch (InvalidDataException) { return; }
            throw new InvalidDataException("accepted invalid observation");
        }
        foreach (int p in new[]{0,8,32,36,80})
        {
            packet[p]^=1; Reject(); packet[p]^=1;
        }
        Put(40,BitConverter.DoubleToInt64Bits(double.NaN)); Reject();
        var slot=new DisplaySlot();
        var pixels=new byte[Frames.Bytes];
        slot.Post(pixels,valid);
        slot.Clear();
        if (slot.Take(pixels)!=null) throw new InvalidDataException("old display");
        Console.WriteLine("PASS strong scores, mismatched sequence/time/source, invalid flags, NaN, cleared preview");
    }
#endif
}

// Never enqueue images, coordinates or a score timeline. Aggregate in tenths.
internal sealed class Histogram
{
    private readonly int[] bins=new int[10001];
    private int n;
    private double max;
    public void Add(double value)
    {
        if (value<0) return;
        n++;
        bins[Math.Min(bins.Length-1,(int)Math.Round(value*10))]++;
        max=Math.Max(max,value);
    }
    private double P(double p)
    {
        int count=(int)Math.Ceiling(n*p);
        for(int i=0; i<bins.Length; i++) if ((count-=bins[i])<=0) return i/10d;
        throw new InvalidDataException("histogram");
    }
    internal double UpperQuartile => n>0 ? P(.75) : -1;
    internal string MedianPixels => n>0 ? $"{P(.5):F1} px" : "—";
    internal string SummaryText(string name) => n==0 ? name+" n=0" :
        FormattableString.Invariant($"{name} n={n} p05={P(.05):F1} median={P(.5):F1} p95={P(.95):F1} max={max:F1}");
    public void Report(string name) => Console.WriteLine(SummaryText(name));
}

internal sealed class Summary
{
    private readonly Histogram[] levels=Enumerable.Range(0,5).Select(_=>new Histogram()).ToArray();
    private readonly Histogram inference=new(), age=new();
    private int missed, longest, late, over100;
    private long previous;
    private double gap;
    public int Total { get; private set; }
    public int Fresh { get; private set; }
    public int Found { get; private set; }
    public bool Record(Reading reading,double ms)
    {
        Total++;
        inference.Add(ms);
        double elapsed=Stopwatch.GetElapsedTime(reading.At).TotalMilliseconds;
        age.Add(elapsed);
        if (elapsed>100) over100++;
        if (elapsed>=250) { late++; return false; }
        if (previous!=0) gap=Math.Max(gap,Stopwatch.GetElapsedTime(previous,reading.At).TotalMilliseconds);
        previous=reading.At;
        Fresh++;
        if (reading.Found)
        {
            Found++;
            missed=0;
            for (int i=0;i<5;i++) levels[i].Add(reading.Values[i]);
        }
        else longest=Math.Max(longest,++missed);
        return true;
    }
    internal void Report(bool timingOnly=false)
    {
        Console.WriteLine(FormattableString.Invariant($"OBS calls={Total} fresh={Fresh} found={Found} longestEmptyRun={longest} maxFreshGapMs={gap:F1} over100ms={over100} expired={late}"));
        age.Report("ageMs"); inference.Report("inferenceMs");
        if(timingOnly) return;
        string[] names=["blinkLeft","blinkRight","browsMin","jawLeftUnverified","jawRightUnverified"];
        for(int i=0;i<5;i++) levels[i].Report(names[i]);
    }
}

internal sealed class DisplaySlot(int height=720)
{
    private readonly object gate=new();
    private readonly byte[] bytes=new byte[height*16/9*height*4];
    private Reading? current;
    internal void Post(byte[] pixels, Reading reading)
    {
        lock(gate)
        {
            pixels.CopyTo(bytes,0);
            current=reading;
        }
    }
    internal Reading? Take(byte[] target)
    {
        lock(gate)
        {
            var result=current;
            current=null;
            if (result==null || Stopwatch.GetElapsedTime(result.At).TotalMilliseconds>=250) return null;
            bytes.CopyTo(target,0);
            return result;
        }
    }
    internal void Clear()
    {
        lock(gate) { current=null; Array.Clear(bytes); }
    }
}
