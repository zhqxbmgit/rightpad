using Rightpad.Face.LightStudy;

namespace Rightpad.Face.LightStudyNext;

// Analytic test surfaces only. No camera, stored image or meter dependency.
[Flags]
internal enum Fault { Plain = 0, Glint = 1, Lash = 2, Gaze = 4, Blur = 8, Shade = 16 }
internal enum Move { Still, Left, Right, Blink }
internal enum Surface { Target, Grain, Line, Step, Reflection, Washout, Decoy, Twin }

internal readonly record struct Trial(string Group, string Name, Fault Fault, Move Move, double L, double R,
    Surface Surface = Surface.Target)
{
    internal const int Frames = 36;
    public static IEnumerable<Trial> All(bool holdout)
    {
        double high = holdout ? .94 : 1, mid = holdout ? .238 : .266, low = holdout ? .157 : .182;
        foreach (var m in Enum.GetValues<Move>())
        {
            yield return new("bright", m.ToString(), 0, m, high, high);
            yield return new("side", m+"-L", 0, m, low, high);
            yield return new("side", m+"-R", 0, m, high, low);
            yield return new("low", m+"-L", 0, m, low, mid);
            yield return new("low", m+"-R", 0, m, mid, low);
        }
        var effects = new (string Name, Fault Effect)[]
        {
            ("glint", Fault.Glint), ("lash", Fault.Lash), ("gaze", Fault.Gaze),
            ("blur", Fault.Blur), ("shade", Fault.Shade),
            ("mix1", Fault.Glint | Fault.Shade | (holdout ? Fault.Gaze : Fault.Blur)),
            ("mix2", Fault.Lash | Fault.Blur | (holdout ? Fault.Shade : Fault.Gaze))
        };
        foreach (var (key, effect) in effects)
        foreach (var m in new[] { Move.Still, Move.Left, Move.Right })
        {
            string name = key+"-"+m;
            yield return new("stress", name, effect, m, high, high);
            yield return new("lowStress", name+"-L", effect, m, low, mid);
            yield return new("lowStress", name+"-R", effect, m, mid, low);
        }
        yield return new("gap", "loss", 0, Move.Left, high, high);
        foreach (var surface in Enum.GetValues<Surface>())
        {
            if (surface == Surface.Target) continue;
            // Twin is the exact same radiance as a moving target in the low group,
            // with an alternative explanation: projected light on a blank plane.
            if (surface == Surface.Twin)
                yield return new("twin", "projection", 0, Move.Left, low, mid, surface);
            else
                yield return new("absent", surface.ToString(), Fault.Shade, Move.Still, mid, low, surface);
        }
    }
}

internal sealed class Scenes(bool holdout)
{
    internal readonly byte[] Pixels = new byte[3840*2160*4];

    internal Picture Draw(Trial c, int t)
    {
        // Both angles also pass |slope| <= .5 after the existing -22 degree rotation.
        int h = holdout ? 175 : 66;
        var (dy, dx) = Math.SinCos(Math.Atan2(h, 303));
        var axis = new Axis(dx,dy);
        var left = Paint(c,t,true,1920+303,1080+h,axis);
        var right = Paint(c,t,false,1920-303,1080-h,axis);
        long clock = 2_000_000L + (holdout ? t*21_000 + (t%3-1)*1_300 : t*25_000);
        long seq = t+1, age = 11_000;
        if (c.Group == "gap")
        {
            if (t == 6) left = left with { Site = null };
            if (t >= 14) { clock += 72_000; seq += 2; }
            if (t == 23) age = 100_000;
            if (t > 23) age = Math.Max(age, 100_000 - (t-23)*18_000);
        }
        return new(left,right,axis,seq,clock,clock+age);
    }

    private static double Ramp(double x)
    {
        double a = Math.Clamp(x,0,1);
        return a*a*(3-2*a);
    }
    private double Height(Move m, bool left, int t)
    {
        double rest = holdout ? (left ? .183 : .197) : (left ? .207 : .202);
        if (m == Move.Still) return rest;
        bool fellow = m != Move.Blink && left != (m == Move.Left);
        int tick = t - (fellow ? (holdout ? 3 : 1) : 0);
        double wave;
        if (holdout)
        {
            wave = m == Move.Blink ? Ramp((tick-11)/3d)*Ramp((19-tick)/5d) :
                Ramp((tick-5)/10d)*Ramp((31-tick)/12d) * (.94+.06*Math.Cos((tick-15)*.65));
        }
        else wave = m == Move.Blink ? Math.Max(0,1-Math.Abs(tick-16)/5d) :
            Math.Clamp(Math.Min(tick-8,27-tick)/6d,0,1);
        return rest - wave * (m == Move.Blink ? rest-.042 : fellow ? .023 : holdout ? .108 : .121);
    }

    private Truth Paint(Trial c, int t, bool left, int x, int y, Axis a)
    {
        double w = holdout ? (left ? 203 : 179) : (left ? 156 : 168);
        double extent = Height(c.Move,left,t);
        int side = left ? 1 : -1;
        var f = c.Fault;
        bool glint = (f & Fault.Glint) != 0, lash = (f & Fault.Lash) != 0, gaze = (f & Fault.Gaze) != 0;
        bool shade = (f & Fault.Shade) != 0, blur = (f & Fault.Blur) != 0;
        double gain = left ? c.L : c.R;
        double phase = holdout ? -t*.237 + side*.75 + .4 : t*.179 + side*.4;
        double iris = (holdout ? .138 : .116)*Math.Sin(phase);
        double hx = .154*Math.Cos(phase*1.5), hy = .031*Math.Sin(phase+.5);
        double cut = .154*Math.Sin(phase*.91), tilt = holdout ? -.41 : .22;
        double smear = blur ? (holdout ? .022+.014*Math.Cos(phase) : .026) : 0;
        double sharp = w/(holdout ? 3.1 : 2.6);
        double texturePhase = (left ? .77 : -.35);
        // Independent eyes, same realization across matched illuminations.
        uint seed = unchecked((holdout ? 0xa38f214du : 0x53861d27u) ^ (left ? 0x931ba4c1u : 0xb2e751d9u)
            ^ ((uint)t*0x72f31e45u));
        int radius = (int)Math.Ceiling(w*.48)+4;
        for (int j = -radius; j <= radius; j++)
        for (int i = -radius; i <= radius; i++)
        {
            double u = (i*a.X+j*a.Y)/w, v = (j*a.X-i*a.Y)/w;
            double arch = holdout ? 1 - 1.56*u*u - 3.7*u*u*u*u + .067*u*side : 1 - 2.15*u*u;
            double h = extent*Math.Max(0,arch);
            double top = (holdout ? .039-.69*h : .017-.59*h) + side*(holdout ? -.025 : .014)*u;
            double bottom = top+h;
            double tex = holdout ? Math.Sin(53*u-32*v+texturePhase)*Math.Cos(83*v+21*u) :
                Math.Sin(39*u+25*v+texturePhase);
            double background = 147 + side*16*u - 11*v + 4*tex;
            double value = background;
            if (c.Surface is Surface.Target or Surface.Twin)
            {
                double band = Ramp(.5 + sharp*Math.Min(v-top,bottom-v));
                if (blur)
                {
                    double sum = band;
                    for (int k = 1; k <= 2; k++)
                    {
                        double offset = smear*k*.5;
                        sum += Ramp(.5+sharp*Math.Min(v-top+offset,bottom-v-offset)) +
                            Ramp(.5+sharp*Math.Min(v-top-offset,bottom-v+offset));
                    }
                    band = sum*.2;
                }
                double contrast = 76 + (holdout ? 13 : 9)*tex;
                if (gaze)
                {
                    double d = (u-iris)*(u-iris) + .92*v*v;
                    contrast = d < .0041 ? 106 : d < .019 ? contrast : -32;
                    if (Math.Abs(v-top) < .009) contrast = 94;
                }
                value -= contrast*band;
                if (lash && Math.Abs(v-top+.043 + .012*Math.Cos(26*u+texturePhase) + .008*u) < .009)
                    value -= 104;
                if (glint && (u-hx)*(u-hx)+4*(v-hy)*(v-hy) < (holdout ? .0029 : .0019))
                    value += holdout ? 380 : 225;
            }
            else
            {
                value = c.Surface switch
                {
                    Surface.Grain => 121 + 10*tex,
                    Surface.Line => background - (Math.Abs(v-.1*u) < .011 ? 104 : 0),
                    Surface.Step => background - 78*Ramp((v+.03+.15*u)*80),
                    Surface.Reflection => background + (Math.Abs(v-cut) < .056 ? 330 : 0),
                    Surface.Washout => 3200,
                    Surface.Decoy => background - (Math.Abs(v-cut*.45) < .064 ? 71 : 0),
                    _ => throw new InvalidOperationException()
                };
            }
            double light = shade ? .34 + .66*Ramp(.5 + (v + tilt*u - cut) * (holdout ? 17 : 28)) : 1;
            if (holdout && shade) light *= .91+.09*Math.Sin(phase*2.4+9*u);
            double noise = Noise(ref seed)*(c.Surface == Surface.Grain ? 13 : holdout ? 2.1 : 1.55);
            double y0 = gain*value*light+noise;
            int p = 4*((y+j)*3840+x+i);
            Pixels[p] = Byte(y0-6*gain);
            Pixels[p+1] = Byte(y0+gain);
            Pixels[p+2] = Byte(y0+4*gain);
            Pixels[p+3] = 255;
        }
        return new(new EyeSite(x,y,w,left),w,c.Surface == Surface.Target ? 100*extent : null,gain);
    }

    private static byte Byte(double x) => (byte)Math.Clamp(Math.Round(x),0,255);
    private static double Noise(ref uint seed)
    {
        seed ^= seed << 13;
        seed ^= seed >> 17;
        seed ^= seed << 5;
        return ((seed & 255) + ((seed>>8)&255) + ((seed>>16)&255) + (seed>>24) - 510d)*.0067658;
    }
}
