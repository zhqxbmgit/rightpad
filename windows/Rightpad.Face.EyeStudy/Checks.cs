using static Rightpad.Face.EyeStudy.Fixtures;

namespace Rightpad.Face.EyeStudy;

internal static class Checks
{
    public static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidDataException(label);
    }

    private static void Near(double actual, double expected, string label) =>
        Require(Math.Abs(actual - expected) < 1e-8, label);

    public static void Geometry()
    {
        Require(!default(Pair).Valid && !default(Pair).Relaxed, "missing pair cannot qualify");
        var (left, right) = Aperture.Prepare(Rest());
        foreach (double scale in new[] { .5, 1, 2.35 })
        foreach (double amount in new[] { 0, 12.3, 30, 67, 93.8, 100 })
        foreach (int point in new[] { -1, 0, 1, 2 })
        {
            var f = At(0, amount, amount, scale);
            foreach (var (eye, raw) in new[] { (left, f.Left), (right, f.Right) })
            {
                var g = point < 0 ? raw : Remove(raw, point);
                var q = eye.Read(g, true);
                Require(q.Valid && (point < 0) == (q.Status == Status.Full), "partial quality");
                Near(q.Closure, amount, "per-subset reference");
                var strict = eye.Read(g, false);
                Require(strict.Valid == (point < 0), "three-point comparison");
                if (strict.Valid)
                {
                    double prior = Math.Clamp(100 - 10000 * ((g.A+g.B+g.C)/3) / g.Width / 20, 0, 100);
                    Near(strict.Closure, prior, "3C arithmetic");
                }
            }
        }

        var rest = At(0, 0, 0);
        var g0 = rest.Left;
        Require(new Gaps(50, -1, 51, double.NaN).Inspect() == new Quality(true, 1, 2, 4), "site flags");
        foreach (var g in new Gaps[] { new(3,1,1,1), new(double.NaN,0,0,0), new(double.PositiveInfinity,0,0,0),
                     new(50,-1,0,-1), new(50,51,52,53), new(50,0,double.NaN,double.PositiveInfinity) })
        {
            var m = left.Read(g, true);
            Require(m.Status == Status.Insufficient && double.IsNaN(m.Closure), "invalid is unknown");
        }
        foreach (var g in new Gaps[] { new(50,8,0,-1), new(50,8,25,-1), new(50,8,14,1) })
            Require(left.Read(g, true).Status == Status.Disagreement, "disagreement");
        var few = Rest(45);
        few[0] = few[0] with { Right = default };
        Require(Aperture.Prepare(few).Left.Read(g0, true).Status == Status.NoReference, "44 pairs");
        var q75 = Rest(45);
        for (int i=0; i<30; i++) q75[i] = At(i*16, 50, 50);
        Near(Aperture.Prepare(q75).Left.Read(g0, true).Closure, 0, "quartile");
        Near(Aperture.Prepare(q75).Left.Read(At(0,50,50).Left,true).Closure, 50, "45 pairs");
        var zero = Aperture.Prepare(Rest().Select(f => At(f.Ms,100,100)));
        Require(!zero.Left.Read(g0, true).Valid, "zero reference");
        Console.WriteLine("PASS geometry: 144 scale/point/eye combinations, masks, conflict, references");
    }

    private static Side[] Run(DirectionStudy study, IEnumerable<Frame> frames)
    {
        var t = study.Start(Method.Personal);
        return frames.Select(f => t.Step(f).Candidate).Where(c => c != Side.None).ToArray();
    }

    private static void RejectOrder(Action action)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new InvalidDataException("accepted bad order");
    }

    public static void Timing()
    {
        Frame open = At(0, 0, 0);
        var study = new DirectionStudy(Rest(), Reference());
        Require(study.Cycles(0)==5 && study.Cycles(1)==5, "separate cycles");
        // Purely growing signals can still swap direction without either eye reopening.
        Require(Run(study, [open, At(15,63,40), ..Hold(64,95)]).Length==0, "direction reversal");
        var uneven = open with { Left = new Gaps(50, 5.44, 10.64, 6.08) };
        Require(Run(study, [uneven, ..Hold(90,55)]).Length==0, "uncertain rest");
        var split = Hold(90,80).Select(f => f with { Left = new Gaps(50,.8,2.24,-1) });
        Require(Run(study, [open,..split]).Length==0, "only one retained point supports direction");
        var oneBand = new DirectionStudy(Rest(), Reference().Where((f,i) => i%6!=3));
        Require(oneBand.Cycles(0)==5 && oneBand.Cycles(1)==0 &&
            Run(oneBand,[open,..Hold(79,44)]).Length==0, "no support near band edge");
        var broken = new DirectionStudy(Rest(), Reference().Select((f,i)=>i%6==4 ? Mask(f,1,1) : f));
        Require(broken.Cycles(0)==0 && broken.Cycles(1)==0, "no learning from partial cycles");
        foreach (int sign in new[] { 1,-1 })
        {
            bool mirror = sign < 0;
            var fit = new DirectionStudy(Rest(), Reference(mirror));
            Side[] Pulse(double l, double r) => Run(fit, [open, ..Hold(mirror ? r : l, mirror ? l : r)]);
            Require(Pulse(75,91).Length == 0 && Pulse(72,91).Length == 0, "inside or near reference");
            Require(Pulse(51,70).SequenceEqual([mirror ? Side.Left : Side.Right]), "matched band");
            Require(Pulse(91,81).SequenceEqual([mirror ? Side.Right : Side.Left]), "personal side");
            Require(Pulse(94,93).Length == 0 && Pulse(95,91).Length == 0, "both closed");
        }
        var longOne = new DirectionStudy(Rest(), [open, ..Hold(75,91,50), At(870,0,0)]);
        Require(longOne.Cycles(1)==1, "a plateau is one cycle");
        foreach (var reference in new Frame[][] { [], Reference(false,2), Reference()[..17],
                     [open, ..Hold(75,91), At(300,0,0)], [open, ..Hold(75,91), new(220,default,default), At(230,0,0)] })
        {
            var sparse = new DirectionStudy(Rest(), reference);
            Require(sparse.Cycles(1)<3 && Run(sparse,[open,..Hold(96,50)]).Length==0, "insufficient complete cycles");
        }
        Require(Run(study, Hold(90,50)).Length == 0, "no initial rest");
        Require(Run(study,[open,..Hold(90,50,2,50)]).Length == 0, "two samples");
        var edge = study.Start(Method.Personal);
        edge.Step(open);
        foreach (int ms in new[]{10,50,79,80,120})
            Require(edge.Step(At(ms,90,50)).Candidate == (ms==80 ? Side.Left : Side.None), "70ms, once");
        var continuity = study.Start(Method.Personal);
        continuity.Step(open);
        foreach (int ms in new[]{10,30,50,70,90,110,130,150,170})
        {
            var vote = continuity.Step(At(ms,90,ms==70 ? 89 : 50)).Candidate;
            Require(vote == Side.None, "reopening cannot vote");
        }
        var wait = study.Start(Method.Personal);
        wait.Step(open);
        foreach (int ms in new[]{10,30,50,70,90,110,130,150,170})
        {
            var vote = wait.Step(ms==70 ? At(ms,62,60) : ms<70 ? At(ms,62,44) : At(ms,90,60)).Candidate;
            Require(vote == (ms==170 ? Side.Left : Side.None), "restart continuous evidence");
        }
        foreach (var bad in new Frame[] { new(65,default,default), At(65,95,92), At(65,51,94),
                     At(65,90,50) with { Right = new(80,0,14,-1) } })
        {
            var events = Run(study,[open, ..Hold(90,50,3,20), bad, ..Hold(94,55,12,20).Skip(3),
                At(260,0,0), ..Hold(50,94).Select(f=> f with { Ms = f.Ms + 260 })]);
            Require(events.SequenceEqual([Side.Right]), "interrupt and re-arm");
        }
        var gap = Run(study,[open,..Hold(94,44,3,20),..Hold(94,44).Select(f=>f with { Ms=f.Ms+94 })]);
        Require(gap.Length==0, "51ms breaks");
        Require(Run(study,[open,..Hold(94,44,3,50)]).SequenceEqual([Side.Left]), "50ms permitted");
        Require(Run(study,[open, At(20,78,92), ..Hold(37,92).Skip(1)]).Length==0,"one eye reopens");
        Require(Run(study,[open, ..Hold(90,50), ..Hold(57,94).Select(f=>f with {Ms=f.Ms+205})])
            .SequenceEqual([Side.Left]), "no handover");
        RejectOrder(()=>Run(study,[open, open]));
        RejectOrder(()=>Run(study,[open, At(40,70,50), At(39,70,50)]));
        RejectOrder(()=>new DirectionStudy([open,open], Reference()));
        RejectOrder(()=>new DirectionStudy(Rest(), [open,open]));
        Require(study.Cycles(0)==5 && study.Cycles(1)==5, "frozen");
        Console.WriteLine("PASS timing: mirror, support, uncertainty, onset, loss, recovery, no handover, order");
    }
}
