using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

// Unlabelled local motion, measured separately for each eye. Registration
// affects only these temporary descriptors, never the source for a label.
internal sealed class Appearance(int count) : IDisposable
{
    private const int Width = EyeCrop.Width;
    private const int Columns = 24, Rows = 20, Size = Rows * Columns;
    private readonly float[] pixels = new float[2 * Size * count];
    private readonly float[] anchors = new float[2*Size];
    private Span<float> Eye(int i, int side) => pixels.AsSpan((2*i+side)*Size,Size);

    // Compare only the rim outside the middle patch. An eyelid moving within
    // the patch must not be 'corrected' as if the entire eye were moving.
    private static int Offset(ReadOnlySpan<float> anchor, ReadOnlySpan<float> current)
    {
        int best = 0;
        double cost = double.MaxValue;
        for (int dy=-2; dy<=2; dy++)
        for (int dx=-2; dx<=2; dx++)
        {
            int shift = dy*Width + dx;
            float sum = 0, squared = 0;
            int n = 0;
            for (int y=4; y<62; y+=4)
            for (int x=4; x<126; x+=4)
            {
                if (y is >= 12 and < 52 && x is >= 16 and < 112) continue;
                int p = y*Width+x;
                float d = current[p+shift]-anchor[p];
                sum += d;
                squared += d*d;
                n++;
            }
            double score = Math.Max(0, squared - sum*sum/n);
            if (score < cost || (score == cost && shift == 0)) { cost = score; best = shift; }
            if (shift == 0 && score == 0) return 0;
        }
        return best;
    }

    private static void Reduce(ReadOnlySpan<float> frame, int shift, Span<float> output)
    {
        float total = 0;
        for (int p = 0, y = 12; y < 52; y+=2)
        for (int x = 16; x < 112; x+=4)
        {
            int j = y*Width+x+shift, k = j+Width;
            float value = (frame[j]+frame[j+1]+frame[j+2]+frame[j+3]+
                           frame[k]+frame[k+1]+frame[k+2]+frame[k+3])*.125f;
            output[p++] = value;
            total += value;
        }
        float mean = total/Size;
        for (int p=0; p<Size; p++) output[p] -= mean;
    }

    private static double Distance(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        float sum = 0;
        for (int j=0; j<Size; j++) sum += Math.Abs(a[j]-b[j]);
        return sum/Size;
    }

    // Pick a real pre-cue frame near the middle of the cloud. The sum of
    // distances, rather than squared distances, bounds the influence of a blink.
    private int Medoid(int first, int side)
    {
        Span<double> costs = stackalloc double[first];
        costs.Clear();
        for (int i=0; i<first; i++)
        for (int j=0; j<i; j++)
        {
            double d = Distance(Eye(i,side),Eye(j,side));
            costs[i] += d;
            costs[j] += d;
        }
        int best = 0;
        for (int i=1; i<first; i++) if (costs[i] < costs[best]) best = i;
        costs.Clear();
        return best;
    }

    internal void Measure(List<(Ticket Key, float[] Pair)> frames, int first)
    {
        for (int side=0; side<2; side++)
        {
            ReadOnlySpan<float> Raw(int i) => frames[i].Pair.AsSpan(side*EyeCrop.Size,EyeCrop.Size);
            for (int i=0; i<first; i++) Reduce(Raw(i),0,Eye(i,side));
            int rest = Medoid(first,side);
            var anchor = Raw(rest);
            var basis = Eye(rest,side);
            // A shadow, brow or mask can change the contrast of one central
            // patch even after full-crop normalization. Use that eye's own
            // pre-cue contrast once, not a gain re-estimated in each pose.
            double energy = 0;
            foreach (float value in basis) energy += value*value;
            float scale = (float)(1/Math.Max(.1,Math.Sqrt(energy/Size)));
            for (int k=0; k<Size; k++) basis[k] *= scale;
            basis.CopyTo(anchors.AsSpan(side*Size));
            for (int i=0; i<frames.Count; i++)
            {
                if (i == rest) continue;
                var output = Eye(i,side);
                Reduce(Raw(i),Offset(anchor,Raw(i)),output);
                for (int k=0; k<Size; k++) output[k] = output[k]*scale - basis[k];
            }
            basis.Clear();
        }
    }

    internal Change Between(int i, int j) =>
        new(Distance(Eye(i,0), Eye(j,0)), Distance(Eye(i,1), Eye(j,1)));

    // The same image distance can result from a strong local flicker or
    // weaker texture motion over a larger area. Measure both the average
    // change and its vertical spread. No absolute lid position or aperture.
    internal readonly record struct Motion(double Amount, double Reach, double Pattern);
    internal Motion Read(int i, int side)
    {
        var residual = Eye(i,side);
        var rest = anchors.AsSpan(side*Size);
        double absolute = 0, energy = 0, first = 0, second = 0;
        double rows = 0, texture = 0;
        for (int y=0; y<Rows; y++)
        {
            double row = 0, meanRow = 0;
            for (int x=0; x<Columns; x++)
            {
                int p = y*Columns+x;
                float d = residual[p], value = rest[p]+d;
                meanRow += value;
                texture += value*value;
                absolute += Math.Abs(d);
                row += d*d;
            }
            rows += meanRow*meanRow;
            energy += row;
            first += y*row;
            second += y*y*row;
        }
        if (energy <= 0) return default;
        double mean = first/energy;
        double spread = Math.Sqrt(Math.Max(0, second/energy - mean*mean));
        // Fraction of texture shared across columns, independent of overall
        // contrast. It helps separate near-equal movement from a common pose.
        return new(absolute/Size, absolute/Size * spread, texture == 0 ? 0 : rows/(Columns*texture));
    }

    public void Dispose() { Array.Clear(pixels); Array.Clear(anchors); }
}
