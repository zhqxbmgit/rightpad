using System.Globalization;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;

namespace Rightpad.Face.ExposurePair;

// Local consent and receiver are kept separate. No serializer can see a crop,
// timestamp, coordinate, individual sample, personal identifier or arbitrary text.
internal static class Summary
{
    internal const string Prefix="AE_PAIR_SIM_V1 ";
    internal static string Encode(Comparison pair)
    {
        if(pair.Closed) throw new ObjectDisposedException(nameof(Comparison));
        string order=pair.AutoFirst?"auto":"manual";
        var p=pair.Manual.Profile;
        string line=Prefix+$"first={order} fps=60 manualTicks={p.ShutterTicks} manualISO={p.Iso} "+
            Leg(pair.Auto)+" | "+Leg(pair.Manual);
        if(line.Length>1600 || line.Any(c=>c<' ' || c>'~')) throw new InvalidDataException("Invalid line");
        return line;
    }

    private static string Number(double? d,double upper=10000)
    {
        if(!d.HasValue) return "na";
        if(!double.IsFinite(d.Value) || d<0 || d>upper) throw new InvalidDataException("Invalid number");
        return d.Value.ToString("0.##",CultureInfo.InvariantCulture);
    }

    private static string Eye(EyeStats e,int count)
    {
        if(e.Light.Count!=count || !e.Light.Median.HasValue || !e.Light.Swing.HasValue)
            throw new InvalidDataException("Missing side");
        return string.Join('/',Number(e.Light.Median,255),Number(e.Contrast,255),Number(e.Light.Swing,255),
            Number(e.Black,100),Number(e.White,100),Number(e.Edge,1020),Number(e.Residual,255));
    }

    internal static string Counts(int l,int r,int both,int n)
    {
        if(n is <20 or >1024 || l<0 || l>n || r<0 || r>n || both<0 || both>Math.Min(l,r) || l+r-both>n)
            throw new InvalidDataException("Impossible side count");
        return $"{l}/{r}/{both}";
    }

    private static string Leg(Result result)
    {
        var data=result.Data;
        var q=result.Quality;
        var s=result.Paths;
        int n=q.Count,frames=data.Rate.FreshFrames;
        var f=data.Frame;
        if(frames is <2 or >1024 || n<0 || n>frames || f.Polls!=4 ||
           f.BothReported<0 || f.BothReported>Math.Min(f.Time.Count,f.Iso.Count) ||
           f.Time.Count+f.Iso.Count-f.BothReported>frames ||
           q.Comparable!=(n>=20 && q.Coverage>=70))
            throw new InvalidDataException("Bad counts");
        string mode=result.Profile.Auto?"auto":"manual";
        string head=$"{mode} hz={Number(data.Rate.Delivery.Hz)} fresh={frames} "+
            $"ms={Number(f.Time.Median,1000)} iso={Number(f.Iso.Median,uint.MaxValue)} paired={f.BothReported} "+
            $"n={n} coverage={Number(q.Coverage,100)}";
        if(!q.Comparable) return head+" eyes=insufficient";
        if(s.Pair.Count!=n || s.Left.Count!=n || s.Right.Count!=n) throw new InvalidDataException("Denominator");
        string band=Counts(s.Left.Band.Count,s.Right.Band.Count,s.Pair.Band.Count,n);
        string c=Counts(s.Left.C.Count,s.Right.C.Count,s.Pair.C.Count,n);
        return head+$" L={Eye(q.Left!.Value,n)} R={Eye(q.Right!.Value,n)} band={band} C={c}";
    }
}

internal sealed class Handoff : IDisposable
{
    private readonly Comparison pair;
    private readonly long ready;
    private string? pending;
    private bool ended;
    internal Handoff(Comparison pair,long ready)
    {
        this.pair=pair;this.ready=ready;
        if(ready<0 || pair.Closed) throw new InvalidOperationException();
    }
    internal bool Valid(long now,bool focused)=>!ended && !pair.Closed && focused &&
        now>=ready && now-ready<300000;
    internal void Click(long now,bool focused)
    {
        if(!Valid(now,focused) || pending!=null) { Dispose();return; }
        pending=Summary.Encode(pair);
    }
    // Local loopback only. Simulate a single line from the window, requiring
    // exact equality with authorized fields and clean release before delivery.
    internal string? Take(bool clean,params string[] lines)
    {
        try
        {
            if(!clean || ended || pair.Closed || pending==null || lines.Length!=1 ||
                lines[0]!=pending || Summary.Encode(pair)!=pending) return null;
            return pending;
        }
        finally { Dispose(); }
    }
    internal string? ReceiveLocally(bool clean)=>Take(clean,pending??"");
    public void Dispose() { pending=null;ended=true;pair.Dispose(); }
}
