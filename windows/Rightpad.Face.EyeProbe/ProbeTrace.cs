using System.Text.Json;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.EyeActions;

// A diagnostic reader, downstream of Session.Submit. No scores, cues or extra
// landmarks are consulted by acquisition, the network or the light cycle.
internal sealed class ProbeTrace
{
    internal static readonly int[] Cues = [0,1,0,2,0,1,0,2,0];
    internal static long Duration(int i) => i == 0 ? 3_000_000 : Cues[i] == 0 ? 2_200_000 : 2_600_000;
    private readonly Block[] blocks = Cues.Select(c=>new Block(c)).ToArray();
    private readonly Projection[] projection = [new(),new()];
    private readonly object gate = new();
    private int index = -1;
    private long shown, prior;
    private int received, duplicate, located, face, both, cropped, inferred, gaps, assisted;
    private long worstGap;
    private readonly int[] phases = new int[8];
    private int different;
    private (double Left,double Right,double None,double Relax)? lastScore;
    private readonly Side[] optical = [new(),new()];
    internal int Index => Volatile.Read(ref index);
    internal void Show(int i, long now)
    {
        lock (gate)
        {
            shown = now;
            Volatile.Write(ref index,i);
        }
    }

    internal void Arrival(bool fresh, bool queried, Location eyes, bool good)
    {
        received++;
        if (!fresh) duplicate++;
        if (queried) located++;
        if (eyes.SingleFace) face++;
        if (eyes.BothReliable) both++;
        if (good) cropped++;
    }

    internal void Accept(Ticket key, Location site, Location detected, ReadOnlySpan<double> lids,
        byte[] upright, float[] pair, (int Phase,double None,double Left,double Right,double Relax) result,
        Totals before, Totals after)
    {
        if (site.Key != key || detected.Key != key || lids.Length != 24 ||
            after.Frames != before.Frames + 1 || result.Phase is <0 or >7)
            throw new InvalidDataException("Observation identity");
        inferred++;
        phases[result.Phase]++;
        if (site != detected) assisted++;
        if (prior != 0)
        {
            long delta = key.ArrivalUs - prior;
            worstGap = Math.Max(worstGap,delta);
            if (delta >= Ticket.Deadline) gaps++;
        }
        prior = key.ArrivalUs;
        var scores = (result.Left,result.Right,result.None,result.Relax);
        if (lastScore != null && lastScore != scores) different++;
        lastScore = scores;
        int i;
        long age;
        lock (gate) { i = index; age = key.ArrivalUs - shown; }
        if (i < 0 || i >= blocks.Length || age < 0) return;
        var b = blocks[i];
        b.Frames++;
        b.Tcn[result.Phase]++;
        b.Left += after.L.Lights-before.L.Lights;
        b.Right += after.R.Lights-before.R.Lights;
        b.Scores[0].Add(result.None);
        b.Scores[1].Add(result.Left);
        b.Scores[2].Add(result.Right);
        b.Scores[3].Add(result.Relax);
        if (result.Left > result.None && result.Left > result.Right) b.TopLeft++;
        if (result.Right > result.None && result.Right > result.Left) b.TopRight++;
        // The display defines the reporting interval only. Separate ordinary
        // reaction time from the visual comparison; keep all model decisions.
        if (age < (b.Cue == 0 ? 700_000 : 180_000)) return;
        for (int side=0;side<2;side++)
        {
            var c = side == 0 ? site.Left : site.Right;
            var input = pair.AsSpan(side*EyeCrop.Size,EyeCrop.Size);
            var eye = b.Sides[side];
            var marks = lids.Slice(side*12,12);
            SpanEye.Measure(c,marks,upright,input,eye,optical[side]);
            projection[side].Read(input,b.Cue == 0,i,eye,optical[side]);
        }
    }

    internal string Summarize(Session session, bool complete, int confirms)
    {
        foreach (var p in projection) p.Clear();
        var t = session.Summary();
        var cycle = session.CycleCounts();
        if (!t.Balanced || !t.L.Complete || !t.R.Complete || session.Read().Any ||
            phases.Sum() != inferred || inferred != t.Frames || cycle.Starts != t.L.Lights+t.R.Lights)
            throw new InvalidDataException("Unbalanced diagnostic");
        return JsonSerializer.Serialize(new {
            version=1,complete,received,duplicate,located,face,both,cropped,inferred,assisted,
            gaps,worstUs=worstGap,confirms,lost=t.Lost,phases,different,
            light=new[]{t.L.Lights,t.R.Lights},tap=new[]{t.L.Taps,t.R.Taps},release=new[]{t.L.Released,t.R.Released},
            denied=cycle.Denied,
            optics=optical.Select(s=>s.Optics()),
            stages=blocks.Select(b=>b.Result())
        });
    }

    internal void Clear()
    {
        foreach (var p in projection) p.Clear();
        lastScore = null;
    }

    // Fixed-size scalar histograms; no image, sequence of frames, per-frame
    // probabilities or landmark coordinates in a result or in a log.
    private sealed class Metric(double range = 1)
    {
        private readonly int[] bins = new int[501];
        private int n;
        private double sum, max;
        internal void Add(double x)
        {
            if (!double.IsFinite(x)) return;
            n++; sum+=x; max=Math.Max(max,x);
            bins[(int)Math.Round(Math.Clamp(x/range,0,1)*500)]++;
        }
        internal int N => n;
        internal double Avg => n == 0 ? -1 : Math.Round(sum/n,6);
        internal double Max => n == 0 ? -1 : Math.Round(max,7);
        internal double Q(double q)
        {
            if (n == 0) return -1;
            int rank = Math.Max(1,(int)Math.Ceiling(n*q));
            for (int i=0;i<bins.Length;i++)
                if ((rank-=bins[i])<=0) return Math.Round(i*range/500,5);
            return range;
        }
    }

    private sealed class Block(int cue)
    {
        internal readonly int Cue = cue;
        internal int Frames, Left, Right, TopLeft, TopRight;
        internal readonly int[] Tcn = new int[8];
        internal readonly Side[] Sides = [new(),new()];
        internal readonly Metric[] Scores = [new(),new(),new(),new()];
        internal object Result() => new {
            cue=Cue,n=Frames,t=Tcn,lit=new[]{Left,Right},top=new[]{TopLeft,TopRight},
            avg=Scores.Select(m=>m.Avg),peak=Scores.Select(m=>m.Max),
            eyes=Sides.Select(s=>s.Result())
        };
    }

    private sealed class Side
    {
        internal int Outside, Same, InputCount;
        internal readonly Metric Width=new(200), Gap=new(.6), Bright=new(255), Contrast=new(100),
            Edge=new(100), Clip=new(), Correlation=new(), X=new(), Y=new(), Move=new(3), Margin=new(.6);
        internal object Optics() => new {
            n=Width.N,marks=Gap.N,outside=Outside,width=Width.Avg,offset=new[]{X.Q(.95),Y.Q(.95)},
            margin=Margin.Q(.05),luma=Bright.Avg,sd=Contrast.Avg,edge=Edge.Avg,clip=Clip.Avg,
            corr=Correlation.Avg,lowCorr=Correlation.Q(.05),same=Same,changes=InputCount
        };
        internal object Result() => new {
            n=Width.N,gap=new[]{Gap.Q(.05),Gap.Q(.50)},move=new[]{Move.Q(.50),Move.Q(.90)},
            corr=Correlation.Q(.05),luma=Bright.Avg,sd=Contrast.Avg
        };
    }

    private static class SpanEye
    {
        // Compare a grid in the locator's upright input with the actual 128x64
        // standardized eye supplied to the model. This is independent of the
        // inverse mapping used by EyeCrop, and tests eye order as well as scale.
        internal static void Measure(Corners c, ReadOnlySpan<double> marks, byte[] upright,
            ReadOnlySpan<float> input, Side side, Side all)
        {
            double dx = c.B.X-c.A.X, dy = c.B.Y-c.A.Y, w = double.Hypot(dx,dy);
            double x = (c.A.X+c.B.X)/2, y = (c.A.Y+c.B.Y)/2;
            all.Width.Add(w); side.Width.Add(w);
            double gap = 0, midX = 0, midY = 0, margin = .5;
            bool valid = true;
            for (int p=0;p<6;p++)
            {
                double u = marks[2*p], v = marks[2*p+1];
                if (u<=0 || u>=1920 || v<=0 || v>=1080) { valid=false; break; }
                double a = ((u-x)*dx+(v-y)*dy)/(w*w);
                double b = ((v-y)*dx-(u-x)*dy)/(w*w);
                gap += (p%2 == 0 ? -b : b);
                midX += a; midY += b;
                margin = Math.Min(margin,Math.Min(.75-Math.Abs(a),.375-Math.Abs(b)));
            }
            if (valid)
            {
                all.X.Add(Math.Abs(midX/6)); all.Y.Add(Math.Abs(midY/6));
                if (margin < 0) all.Outside++;
                all.Margin.Add(margin);
                all.Gap.Add(Math.Abs(gap/3)); side.Gap.Add(Math.Abs(gap/3));
            }
            double sum=0, ss=0, z=0, zz=0, cross=0, edge=0;
            int samples=0, clipped=0, edges=0;
            for(int j=1;j<64;j+=2)
            {
                double prev=0;
                for(int k=1;k<128;k+=2)
                {
                    double u = (k-63.5)*1.5/128, v = (j-31.5)*1.5/128;
                    int sx = (int)Math.Round(x+u*dx-v*dy), sy = (int)Math.Round(y+u*dy+v*dx);
                    if ((uint)sx>=1920 || (uint)sy>=1080) continue;
                    int pos=(sy*1920+sx)*4;
                    double a=.299*upright[pos]+.587*upright[pos+1]+.114*upright[pos+2];
                    double b=input[j*128+k];
                    if (a is <= 5 or >= 250) clipped++;
                    if (k>1) {edge+=Math.Abs(a-prev); edges++;}
                    sum+=a; ss+=a*a; z+=b; zz+=b*b; cross+=a*b; samples++;
                    prev=a;
                }
            }
            if(samples == 0) return;
            double mean = sum/samples, variance=Math.Max(0,ss/samples-mean*mean);
            double denom = Math.Sqrt(variance*Math.Max(0,zz/samples-z*z/(samples*(double)samples)));
            double correlation = denom < 1e-9 ? 0 : (cross/samples-mean*z/samples)/denom;
            all.Correlation.Add(correlation); side.Correlation.Add(correlation);
            all.Bright.Add(mean); side.Bright.Add(mean);
            all.Contrast.Add(Math.Sqrt(variance)); side.Contrast.Add(Math.Sqrt(variance));
            all.Clip.Add((double)clipped/samples); all.Edge.Add(edge/Math.Max(1,edges));
        }
    }

    // Signed pooling of the central texture into 64 non-spatial sums.
    // Compare against the immediately preceding relaxed interval. The sums
    // never leave the process and are cleared on exit. No reference image.
    private sealed class Projection
    {
        private readonly double[] center = new double[64];
        private int origin = -1, n;
        private double? signature;
        private static readonly byte[] map = Map();
        private static byte[] Map()
        {
            byte[] result = new byte[EyeCrop.Size];
            new Random(731).NextBytes(result);
            return result;
        }
        internal void Read(ReadOnlySpan<float> pixels, bool rest, int stage, Side side, Side all)
        {
            Span<double> now = stackalloc double[64];
            now.Clear();
            int count = 0;
            for (int j=13;j<51;j++)
            for (int k=17;k<111;k++)
            {
                int p=j*128+k;
                byte h = map[p];
                now[h&63] += (h&64)==0 ? pixels[p] : -pixels[p];
                count++;
            }
            double delta=0, check=0;
            if (rest && origin != stage) { Array.Clear(center); n=0; origin=stage; }
            for(int i=0;i<now.Length;i++)
            {
                check+=now[i]*(1+i);
                double d=now[i]-center[i];
                delta+=d*d;
                if (rest) center[i]+=d/(n+1);
            }
            if (signature == check) all.Same++;
            else all.InputCount++;
            signature=check;
            if (n >= 8) side.Move.Add(Math.Sqrt(delta/count));
            if (rest) n++;
            now.Clear();
        }
        internal void Clear() { Array.Clear(center); signature=null; n=0; }
    }
}

internal sealed partial class Actions
{
    internal (int Starts,int[] Denied) CycleCounts() => (cycle.ByRest+cycle.ByReturn,[..cycle.Denied]);
}

internal sealed partial class Session
{
    internal (int Starts,int[] Denied) CycleCounts() { lock (sync) return actions.CycleCounts(); }
}
