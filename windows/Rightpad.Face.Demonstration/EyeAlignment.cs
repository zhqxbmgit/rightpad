using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

// All eight points are from the same verified VIDEO reply. Missing support
// disables the alternative geometry without making ordinary crops depend on it.
internal readonly record struct Supports(Pixel Right, Pixel Left, Pixel Bridge, Pixel Top);
internal readonly record struct Mesh(Location Eyes, Supports? Support);

internal sealed class EyeAlignment
{
    // The last direct geometry may supply shape, never an image, a position
    // on its own, or a new reference calculated from another assisted crop.
    internal const long ShapeUs = 600_000;
    private Mesh reference;
    private int consecutive;
    private Ticket previous;
    internal bool Empty => reference == default && previous == default && consecutive == 0;

    internal void Reset()
    {
        reference = default;
        previous = default;
        consecutive = 0;
    }

    private static double Length(Pixel a, Pixel b) => double.Hypot(a.X-b.X, a.Y-b.Y);
    private static Pixel Middle(Corners c) => new((c.A.X+c.B.X)*.5, (c.A.Y+c.B.Y)*.5);
    private static bool Ordered(Location eyes) => eyes.SingleFace && eyes.BothReliable &&
        !eyes.MirroredPreview && eyes.Angle == EyeCrop.Angle &&
        eyes.Right.A.X < eyes.Right.B.X && eyes.Right.B.X < eyes.Left.A.X &&
        eyes.Left.A.X < eyes.Left.B.X;

    private static bool Usable(Location eyes, Supports s)
    {
        double span = Length(s.Left, s.Right);
        double baseline = Length(eyes.Left.B, eyes.Right.A);
        return span > baseline && span < 2.6 * baseline &&
            s.Right.X < eyes.Right.A.X && s.Left.X > eyes.Left.B.X &&
            s.Bridge.X > Middle(eyes.Right).X && s.Bridge.X < Middle(eyes.Left).X &&
            s.Bridge.Y - s.Top.Y > .2 * span && s.Bridge.Y - s.Top.Y < span;
    }

    // Use temple separation for scale / roll. The landmarker's temples can
    // shift together on a blink, so derive translation from the bridge and
    // forehead instead. All four supports and both eye centres must agree.
    private static bool Project(Mesh from, Mesh to, out Location aligned, out bool distorted)
    {
        aligned = default;
        distorted = false;
        if (from.Support is not {} a || to.Support is not {} b) return false;
        double u = a.Left.X-a.Right.X, v = a.Left.Y-a.Right.Y;
        double x = b.Left.X-b.Right.X, y = b.Left.Y-b.Right.Y;
        double squared = u*u+v*v;
        double c = (x*u+y*v)/squared, s = (y*u-x*v)/squared;
        if (c is < .90 or > 1.10 || Math.Abs(s) > .12) return false;
        var origin = Middle(new(a.Top, a.Bridge));
        var target = Middle(new(b.Top, b.Bridge));
        Pixel Move(Pixel p) => new(target.X + c*(p.X-origin.X) - s*(p.Y-origin.Y),
                                   target.Y + s*(p.X-origin.X) + c*(p.Y-origin.Y));
        var left = new Corners(Move(from.Eyes.Left.A), Move(from.Eyes.Left.B));
        var right = new Corners(Move(from.Eyes.Right.A), Move(from.Eyes.Right.B));
        double unit = Math.Min(Length(left.A,left.B), Length(right.A,right.B));
        if (Length(a.Right,b.Right) > .38*unit || Length(a.Left,b.Left) > .38*unit ||
            Length(Move(a.Bridge),b.Bridge) > .07*unit ||
            Length(Move(a.Right),b.Right) > .18*unit || Length(Move(a.Left),b.Left) > .18*unit)
            return false;
        static bool Consistent(Corners seen, Corners expected, out bool changed)
        {
            double width = Length(expected.A,expected.B);
            double ratio = Length(seen.A,seen.B)/width;
            double deviation = Math.Max(Length(seen.A,expected.A), Length(seen.B,expected.B))/width;
            changed = ratio < .87 || deviation > .12;
            return ratio is >= .60 and <= 1.18 && deviation <= .30 &&
                   Length(Middle(seen), Middle(expected)) <= .15*width;
        }
        if (!Consistent(to.Eyes.Left,left,out bool l) || !Consistent(to.Eyes.Right,right,out bool r))
            return false;
        distorted = l || r;
        aligned = to.Eyes with { Left=left, Right=right };
        return true;
    }

    internal bool Crop(scoped HeldFrame frame, Mesh mesh, long now, Span<float> pixels,
        out Location site, out bool assisted)
    {
        site = mesh.Eyes;
        assisted = false;
        pixels.Clear();
        var key = frame.Key;
        if (key != site.Key || key.Run != 1 || !key.Current(now) || !Ordered(site) ||
            frame.MirroredPreview || previous != default && (key.Capture <= previous.Capture ||
            key.ArrivalUs <= previous.ArrivalUs || key.Source <= previous.Source))
        {
            Reset();
            return false;
        }
        if (previous != default && (!previous.Current(now) || key.ArrivalUs-reference.Eyes.Key.ArrivalUs >= ShapeUs))
            Reset();
        bool supported = mesh.Support is {} marks && Usable(site,marks);
        bool projected = Project(reference, mesh, out Location aligned, out bool distorted) && supported;
        bool direct = EyeCrop.TryPair(frame, site, now, pixels);
        if (consecutive >= 3 && projected && (!direct || distorted))
        {
            if (EyeCrop.TryPair(frame, aligned, now, pixels))
            {
                // Keep the new ticket and crop with the held raster. Do not
                // let assisted frames renew the age of the reference shape.
                site = aligned;
                previous = key;
                assisted = true;
                return true;
            }
            if (direct) direct = EyeCrop.TryPair(frame, site, now, pixels);
        }
        if (!direct || !supported) Reset();
        else
        {
            consecutive = projected ? Math.Min(3,consecutive+1) : 1;
            previous = key;
            reference = mesh;
        }
        return direct;
    }
}
