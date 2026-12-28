using Rightpad.Face.Natural;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.MotionStudyNext;

namespace Rightpad.Face.MotionStudyNext
{
    // Only required by the linked generator's time grid. No clock or device APIs.
    internal readonly record struct Clock(long Seq, long Capture, long Source, long Receipt);
}

namespace Rightpad.Face.BandStudy
{
    internal sealed record Test(string Id, string Group, Side Expected, int On, int Open,
        int Duration, Func<int,int,Input> Paint, string Link = "", int Fault = 0);

    // Monochrome curved strips on a flat field. No camera, model or participant data.
    internal sealed class Patterns(bool holdout)
    {
        private readonly Surfaces surfaces = new(holdout);
        internal byte[] Raw => surfaces.Raw;
        private enum Mask { None, Fixed, Local, Broad, Limited, NarrowDuring, Absent }
        private static double Curve(double value)
        {
            double x = Math.Clamp(value, 0, 1);
            return x*x*(3 - 2*x);
        }
        private TailMotion.Site Draw(bool isLeft, int light, double rest, double close, Mask mask)
        {
            int x = isLeft ? 2210 : 1630;
            int width = holdout ? (isLeft ? 167 : 151) : (isLeft ? 160 : 140);
            int radius = (int)Math.Ceiling(width * .34);
            double offset = holdout ? -.104 : .08;
            for (int k = -radius; k <= radius; k++)
            {
                double u = (double)k / width;
                double h = rest * (1 - 1.8*u*u);
                double v = h * (1 - close);
                double distance = Math.Abs(u - offset);
                // Keep a patch at resting thickness, or change only a patch.
                if (mask == Mask.Fixed && distance < .084) v = rest;
                if (mask == Mask.Broad && distance < .202) v = rest;
                if (mask == Mask.Local && distance > .084) v = h;
                if ((mask == Mask.Limited || mask == Mask.NarrowDuring && close > .15) && Math.Abs(u) > .105) v = 0;
                if (mask == Mask.Absent) v = 0;
                double middle = .012*u + .15*(h-v);
                double top = width*(middle-v/2), bottom = width*(middle+v/2);
                for (int j = -radius; j <= radius; j++)
                {
                    double opacity = Math.Clamp(Math.Min(j-top,bottom-j) + .5, 0, 1);
                    byte tone = (byte)Math.Round(light * (1 - .69 * opacity));
                    int p = 4*((1080+j)*3840+x+k);
                    Raw[p] = Raw[p+1] = Raw[p+2] = tone;
                    Raw[p+3] = 255;
                }
            }
            return new(x,1080,width);
        }
        internal IEnumerable<Test> Generate()
        {
            int on = holdout ? 191 : 200, rise = holdout ? 109 : 80;
            int open = on + rise + (holdout ? 141 : 160);
            int fall = holdout ? 127 : 100;
            double wave(int ms) => Curve(Math.Min((ms-on)/(double)rise,(open+fall-ms)/(double)fall));
            foreach (bool left in new[]{true,false})
            foreach (bool dim in new[]{true,false})
            {
                Side target = left ? Side.Left : Side.Right;
                string tag = (left ? "L" : "R") + (dim ? "Dim" : "Bright");
                int darker = holdout ? 51 : 63, brighter = holdout ? 123 : 132;
                double rest = holdout ? .094 : .105;
                Test Make(string group, double depth, double follow, int delay = 0,
                    Mask mask = Mask.None, bool positive = true, double gain = 86, string link = "", int fault = 0)
                {
                    Input Paint(int index, int ms)
                    {
                        double a = depth * wave(ms), b = follow * wave(ms-delay);
                        var primary = Draw(left, dim ? darker : brighter, rest, a,
                            fault > 0 && ms >= fault && ms < fault+45 ? Mask.Absent : mask);
                        var fellow = Draw(!left, dim ? brighter : darker, rest*1.12, b, Mask.None);
                        double x = 11 + a*gain, y = 11 + b*gain;
                        return left ? new(primary,fellow,x,y) : new(fellow,primary,y,x);
                    }
                    return new(group+tag,group,positive ? target : Side.None,on,open,open+fall+410,Paint,link,fault);
                }
                yield return Make("Plain",.47,0);
                yield return Make("Follow",.47,.24,35);
                yield return Make("Weak",.25,.14);
                yield return Make("LowScore",.47,.14,gain:28);
                yield return Make("Patch",.47,.14,mask:Mask.Fixed);
                yield return Make("Broad",.47,.14,mask:Mask.Broad);
                yield return Make("Local",.47,.14,mask:Mask.Local);
                yield return Make("Limited",.47,.14,mask:Mask.Limited);
                yield return Make("NarrowDuring",.47,.14,mask:Mask.NarrowDuring);
                yield return Make("Break",.47,.14,fault:open-35);
                yield return Make("Blink",.56,.56,positive:false);
                yield return Make("PatchBlink",.56,.56,mask:Mask.Fixed,positive:false);
                yield return Make("SkewBlink",.56,.56,holdout ? 67 : 60,positive:false);
                yield return Make("LateBlink",.47,.47,holdout ? 225 : 205,positive:false,link:"Plain"+tag);
                yield return Make("Alias",.47,0,positive:false,link:"Plain"+tag);
                yield return Make("Idle",0,0,positive:false);
            }
            // Transfer: old public motion textures, without changing their rasterizer.
            foreach (var old in Scene.Set(holdout))
            foreach (bool lift in new[]{false,true})
            {
                if (lift && Math.Abs(old.Level) != 1) continue;
                var s = lift ? old with { Level = 2*old.Level } : old;
                if (s.Group is "Interrupted" or "Repeat" or "LateBlink" or "Projection") continue;
                var p = s.Pulses.FirstOrDefault();
                var side = !s.Positive ? Side.None : p.Side == 1 ? Side.Left : Side.Right;
                Input Render(int i, int ms)
                {
                    var t = surfaces.Paint(s,i,ms,false);
                    var l = t.L!.Value;
                    var r = t.R!.Value;
                    double rest = holdout ? 18.9 : 20.4;
                    // Fixed, synthetic score response to each side's geometric closure.
                    return new(new(l.X,l.Y,l.Width),new(r.X,r.Y,r.Width),
                        11+86*(1-t.TruthL/(rest+.32)),11+86*(1-t.TruthR/(rest-.32)));
                }
                yield return new((lift?"lift_":"old_")+s.Id, (lift?"Lift":"Old")+s.Group,side,p.On,p.Open,
                    Math.Max(930,p.End + p.Offset + 230),Render);
            }
        }
    }
}
