using System.Diagnostics;
using Rightpad.Face.Camera;

namespace Rightpad.Face.Natural;

internal readonly struct UhdLease(UhdSlots? slots,long at) : IDisposable
{
    public void Dispose()=>slots?.Release(at);
}

// Synthetic only. Same native worker, rotation, transfer rate, model, hashes,
// and two fixed eye-sized measurement sites. No human data or camera API.
internal sealed class UhdTrial(bool shared,int round)
{
    internal bool Shared=>shared;
    private const int Warmup=20,Count=120;
    private readonly Histogram pickup=new(),age=new(),spacing=new();
    private readonly byte[] locations=new byte[TailEyeFeed.Bytes];
    private readonly Optics fixture=new(true,true);
    private long first,previous,initialPublished;
    private int slow,over100;
    private string? result;
    // Check a whole warm-up frame against an independent pattern, including
    // row boundaries, padding removal, and the moving stripe on the left.
    private static void CheckPattern(ReadOnlySpan<byte> raw)
    {
        int marker=raw[8];
        for(int y=0;y<2160;y++)
        for(int x=0;x<3840;x++)
        {
            if((y==0 && x<2) || (y==2159 && x>=3838) ||
               (y==1080 && (x is 1600 or 1601 or 2240 or 2241))) continue;
            int p=(y*3840+x)*4;
            int green=y>=960 && y<1200 && x==1500+y%128 ? (marker+y)&255 : y<1080 ? 128 : 0;
            if(raw[p]!=(p==8 ? marker : x<1920 ? 255 : 0) || raw[p+1]!=green ||
                raw[p+2]!=(x<1920 ? 0 : 255) || raw[p+3]!=255)
                throw new InvalidDataException("UHD bitmap mismatch");
        }
        Console.WriteLine("PASS UHD complete BGRA fixture");
    }
    internal bool Record(ReadOnlySpan<byte> raw,byte[] hd,Reading reading,long picked,long number,
        TailResolution resolution,long published)
    {
        var at=reading.At;
        if(reading.Found || raw.Length!=UhdSlots.Bytes || BitConverter.ToInt64(raw)!=at ||
            BitConverter.ToInt64(raw[^8..])!=at || BitConverter.ToInt64(raw[(4*(1080*3840+1600))..])!=at ||
            BitConverter.ToInt64(raw[(4*(1080*3840+2240))..])!=at)
            throw new InvalidDataException("UHD timestamps");
        if(number==1) CheckPattern(raw);
        // Independent scalar check of the 2x2 reduction at a changing location.
        int p=4*(1080*3840+1600),q=4*(540*1920+800);
        for(int k=0;k<3;k++,p++,q++)
            if(hd[q]!=(raw[p]+raw[p+4]+raw[p+15360]+raw[p+15364]+2)/4)
                throw new InvalidDataException("UHD mixed frames");
        // Real worker must return no face. Simulate two known valid locations
        // only after the real reply has been checked, to include local ROI cost.
        BitConverter.TryWriteBytes(locations.AsSpan(),number);
        BitConverter.TryWriteBytes(locations.AsSpan(8),at);
        for(int side=0;side<2;side++)
        {
            BitConverter.TryWriteBytes(locations.AsSpan(16+8*side),1108-296*side);
            BitConverter.TryWriteBytes(locations.AsSpan(20+8*side),480+120*side);
            BitConverter.TryWriteBytes(fixture.Buffer.AsSpan((7+side*7)*8),125d);
        }
        resolution.Inspect(number,reading with { Found=true },-22,raw,locations,fixture);
        long now=Stopwatch.GetTimestamp();
        if(number<=Warmup) return true;
        if(first==0) { first=now; initialPublished=published; }
        if(previous!=0)
        {
            double gap=Stopwatch.GetElapsedTime(previous,now).TotalMilliseconds;
            if(gap>50) slow++;
            spacing.Add(gap);
        }
        previous=now;
        pickup.Add(Stopwatch.GetElapsedTime(at,picked).TotalMilliseconds);
        double elapsed=Stopwatch.GetElapsedTime(at,now).TotalMilliseconds;
        if(elapsed>100) over100++;
        age.Add(elapsed);
        if(number<Warmup+Count) return true;
        double span=Stopwatch.GetElapsedTime(first,now).TotalSeconds;
        string label=shared?"shared":"pipe";
        result=FormattableString.Invariant($"BENCH round={round} mode={label} warm={Warmup} results={Count} sourceHz={(published-initialPublished)/span:F2} repliesHz={(Count-1)/span:F2} gapsOver50={slow} ageOver100={over100}");
        return false;
    }
    private void Report()
    {
        if(result==null) throw new InvalidDataException("incomplete UHD round");
        Console.WriteLine(result);
        pickup.Report("steadyPickupMs");
        age.Report("steadyAgeMs");
        spacing.Report("steadySpacingMs");
    }
    internal static int Run(Func<UhdTrial,CancellationToken,Task> observe)
    {
        UhdSlots.Check();
        TailResolution.Check();
        using var bound=new CancellationTokenSource(TimeSpan.FromSeconds(105));
        int round=0;
        foreach(bool useShared in new[]{false,true,true,false})
        {
            bound.Token.ThrowIfCancellationRequested();
            var trial=new UhdTrial(useShared,++round);
            observe(trial,bound.Token).GetAwaiter().GetResult();
            trial.Report();
        }
        Console.WriteLine("PASS UHD transfer offline");
        return 0;
    }
}
