using System.Diagnostics;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

internal static class StreamComparisonTests
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidDataException("Q test " + label);
    }

    private enum Fault { None, Age, Face, Lost, Blink, Squint, Partial, Clock, Sequence }
    private sealed class Fixture
    {
        internal readonly EyeStudy Guide = new(true, true, true, continuous:true);
        internal StreamComparison Q => Guide.Stream!;
        internal int Time;
        private long seq;
        private static long T(int ms) => Stopwatch.Frequency * (1000L + ms) / 1000;
        internal bool Announce(int index) => Guide.Announce(index, T(Time));
        internal void Feed(double l = 0, double r = 0, Fault fault = Fault.None,
            double? bl = null, double? br = null, double q = 22, int dt = 20)
        {
            double x = 10 - l / 10, y = 10 - r / 10;
            Gaps a = new(50, x, x, x);
            Gaps b = fault switch
            {
                Fault.Lost => new(50, -1, -1, -1),
                Fault.Partial => new(50, y, y, -1),
                _ => new(50, y, y, y)
            };
            var packet = new byte[23 * 8];
            foreach (int i in new[] { 7, 8, 14, 15 })
                BitConverter.TryWriteBytes(packet.AsSpan(i * 8), i == 8 ? x : i == 15 ? y : 50d);
            if (fault == Fault.Sequence) seq++;
            if (fault == Fault.Clock) Time += 60;
            var read = new Reading(T(Time), fault != Fault.Face,
                [fault == Fault.Blink ? -1 : bl ?? l, br ?? r, 0, 0, 0]);
            Guide.Record(read, T(Time + (fault == Fault.Age ? 101 : 20)), packet,
                new(fault == Fault.Squint ? -1 : 50 + q/2, 50 - q/2, a, b), ++seq);
            Time += dt;
        }
        internal void Open(int n = 4) { for (int i=0; i<n; i++) Feed(); }
        internal void Hold(bool left, int n = 10)
        {
            for (int i=0; i<n; i++) Feed(left ? 88 : 48, left ? 48 : 88);
        }
        internal void Blink(bool deep = true)
        {
            Feed(63, 70); Feed(deep ? 84 : 67, deep ? 91 : 74);
            Feed(54, 60); Open();
        }
        internal void Prepare(int count = 5, bool deep = true)
        {
            Check(Announce(0), "start");
            Open(150);
            Check(Announce(1), "reference");
            Open(12);
            for (int i=0; i<count; i++) Blink(deep);
        }
        internal void Evaluate()
        {
            while (Time < 15000) Feed();
            Check(Announce(2), "watch");
            Open();
        }
    }

    // Exercise the actual no-face replies without inventing any natural changes.
    internal static EyeStudy NoFaceGuide()
    {
        var f = new Fixture();
        Check(f.Announce(0), "pattern prep");
        f.Open(150);
        Check(f.Announce(1), "pattern reference");
        f.Time = 15000;
        Check(f.Announce(2) && !f.Q.LegacyReady && f.Q.Center == null, "pattern geometry only");
        return f.Guide;
    }

    private static Fixture Start()
    {
        var f = new Fixture();
        f.Prepare();
        f.Evaluate();
        Check(f.Q.LegacyReady && f.Q.Center != null && f.Q.Reference.Count == 5, "ready");
        return f;
    }

    private static Fixture Full(bool shift)
    {
        var f = new Fixture();
        int step = 0, end = 0;
        // All timings below belong to the test generator. Cue shifts do not change any sample.
        for (int i=0; i<3000; i++)
        {
            int ms = i * 1000 / 60;
            f.Time = ms;
            if (ms >= end)
            {
                Check(f.Announce(step), "full guide step " + step);
                end += 1000 * f.Guide.Cues[step].Seconds;
                if (shift && step == 3) end += 1000;
                if (shift && step == 4) end -= 1000;
                step++;
            }
            int t = ms % 1000;
            if ((ms >= 4000 && ms < 9000 || ms >= 16000 && ms < 18000) && t < 120)
            {
                if (t < 50) f.Feed(63, 70);
                else if (t < 100) f.Feed(84, 91);
                else f.Feed(45, 52);
            }
            else if (ms >= 23000 && (ms-23000)%7000 is >= 500 and < 750)
            {
                bool l = (ms-23000)/7000 % 2 == 0;
                f.Feed(l ? 88 : 48, l ? 48 : 88);
            }
            else f.Feed();
        }
        Check(step == 12 && f.Q.Rows == 2100 && f.Q.Attempts.Count == 6 && f.Q.Reference.Count == 5, "full counts");
        foreach (var name in new[] { "Standard70", "Geometry50", "Geometry80", "Geometry100", "Joint50", "Joint80", "Joint100" })
            Check(f.Q.Votes(name,Side.Left)==2 && f.Q.Votes(name,Side.Right)==2, "full votes " + name);
        foreach (var a in f.Q.Attempts)
            Check(a.End == "rest" && a.Armed && a.Back > a.Start, "complete motion");
        return f;
    }

    private static void ReferenceQuality()
    {
        var low = new Fixture();
        low.Announce(0); low.Open(52); low.Time=3000;
        Check(!low.Announce(1), "44 prep rejected");
        var separate = new Fixture();
        separate.Prepare(deep:false);
        separate.Evaluate();
        separate.Hold(true);
        Check(!separate.Q.LegacyReady && separate.Q.Votes("Standard70",Side.Left)==-1 &&
            separate.Q.Votes("Joint80",Side.Left)==1, "no medium/deep dependency");
        var legacy = new Fixture();
        legacy.Prepare(0);
        for (int i=0;i<3;i++) { legacy.Feed(80,81); legacy.Feed(89,95,Fault.Lost); legacy.Open(); }
        legacy.Evaluate();
        Check(legacy.Q.LegacyReady && legacy.Q.Center==null && legacy.Q.Reference.Rejected("short")==3,
            "legacy can independently qualify");
        var shortRef = new Fixture();
        shortRef.Prepare(2);
        shortRef.Evaluate();
        shortRef.Hold(false);
        Check(shortRef.Q.Center == null && shortRef.Q.Votes("Joint80",Side.Right)==-1 &&
            shortRef.Q.Votes("Geometry80",Side.Right)==1, "no substitute reference");

        var f = new Fixture();
        f.Prepare(0);
        for (int i=0; i<3; i++)
        {
            f.Feed(63,70); f.Feed(84,91); f.Feed(95,98,Fault.Lost); f.Feed(43,61); f.Open();
        }
        f.Feed(65,70); f.Feed(89,95,Fault.Lost); f.Feed(63,72); f.Open();
        f.Feed(65,70); f.Feed(77,85,Fault.Face); f.Open();
        f.Feed(65,70); f.Feed(77,85); f.Open(1); f.Feed(78,93); f.Open();
        f.Hold(false,30); f.Open();
        while (f.Time < 14960) f.Feed();
        f.Feed(63,70); f.Feed(83,90);
        f.Evaluate();
        var c = f.Q.Reference;
        Check(c.Count==3 && c.Rejected("short")==1 && c.Rejected("gap")==1 &&
            c.Rejected("unconfirmed")==1 && c.Rejected("long")==1 && c.Rejected("cut")==1, "reject " + c.Reasons);
        Check(f.Q.Center is {} center && Math.Abs(center.Gap+7)<.01, "no post-loss values");
        bool threw=false;
        try { c.Observe(default,false); } catch (InvalidOperationException) { threw=true; }
        Check(threw, "frozen");
        Console.WriteLine("PASS Q independent references, 44 prep, valid prefix, missing centre, cut, long, no recovery, freeze");
    }

    private static void Protection()
    {
        var order=Start();
        order.Time-=20;
        bool rejected=false;
        try { order.Feed(); } catch (InvalidDataException e) when (e.Message=="comparison order") { rejected=true; }
        Check(rejected, "duplicate capture");
        var interrupted=Start();
        interrupted.Feed(fault:Fault.Face);
        interrupted.Open(1); interrupted.Feed(32,32); interrupted.Open(1);
        interrupted.Hold(false);
        Check(!interrupted.Q.Attempts.Single().Armed && interrupted.Q.Votes("Joint50",Side.Right)==0,
            "isolated rests cannot combine");
        var calibration=new Fixture();
        calibration.Prepare(0);
        calibration.Feed(fault:Fault.Face);
        calibration.Open(1); calibration.Feed(32,32); calibration.Open(1); calibration.Blink();
        calibration.Evaluate();
        Check(calibration.Q.Reference.Count==0, "isolated rests before reference");
        var shortMotion=Start();
        shortMotion.Hold(false,2);
        shortMotion.Feed(48,88,Fault.Lost);
        shortMotion.Open();
        var lost=shortMotion.Q.Attempts.Single();
        Check(lost.Loss-lost.Start==40000 && lost.Traces.Skip(1).All(t=>t.Votes==0) &&
            lost.Traces.Any(t=>t.Early==Side.Right), "lead alone is not a candidate");
        Console.WriteLine("PASS Q duplicate timestamp rejected, right lead then loss at 40 ms, no onset candidate");
        foreach (var fault in new[] { Fault.Age, Fault.Face, Fault.Lost, Fault.Blink, Fault.Squint, Fault.Clock, Fault.Sequence })
        {
            var f = Start();
            f.Hold(false,2);
            f.Feed(48,88,fault);
            f.Hold(false);
            Check(f.Q.Votes("Joint50",Side.Right)==0, "no bridging " + fault);
            f.Open(); f.Hold(true);
            Check(f.Q.Votes("Joint100",Side.Left)==1, "recover " + fault);
        }
        var test = Start();
        test.Blink(); test.Blink(); test.Hold(true); test.Open();
        Check(test.Q.Votes("Joint80",Side.Left)==1, "after two blinks");
        test.Feed(89,93); test.Feed(93,96,Fault.Lost); test.Open(1);
        test.Hold(true,65);
        Check(test.Q.Votes("Joint80",Side.Left)==1, "no new rest");
        test.Open();
        test.Hold(true,2); test.Hold(false); test.Open();
        Check(test.Q.Votes("Joint80",Side.Right)==0, "reversal");
        for (int i=0;i<10;i++) test.Feed(49,85,Fault.Partial);
        Check(test.Q.Votes("Joint80",Side.Right)==1, "partial");
        test.Open();
        for (int i=0;i<10;i++) test.Feed(65,48,bl:40,br:55,q:8);
        Check(test.Q.Votes("Joint80",Side.Left)==1, "score opposition");
        foreach (int n in new[]{4,5})
        {
            var f = Start();
            f.Hold(false,n); f.Feed(90,94); f.Open();
            Check(f.Q.Votes("Joint80",Side.Right)==(n==5 ? 1 : 0), "shared prefix");
            var a = f.Q.Attempts.Single();
            Check(a.Both75-a.Start == n*20_000 && a.Left60==a.Both75, "follower clock");
            Console.WriteLine($"Q_LIMIT followerMs={n*20} votes50/80/100={f.Q.Votes("Joint50",Side.Right)}/{f.Q.Votes("Joint80",Side.Right)}/{f.Q.Votes("Joint100",Side.Right)}");
        }
        var many = Start();
        for (int i=0;i<66;i++) { many.Hold(true); many.Open(); }
        Check(many.Q.Overflow==2 && many.Q.Votes("Joint80",Side.Left)==66, "bounded records");
        many.Guide.Report(false);
        Check(many.Q.Attempts.Count==0 && many.Q.Overflow==0 && many.Q.Votes("Joint80",Side.Left)==0 &&
            !many.Guide.Announce(3,1), "discard");
        Console.WriteLine("PASS Q separate blinks, unconfirmed rest, opposing scores, 7 interruptions, rearm, partial, reversal, overflow and abort");
    }

    internal static void Run()
    {
        ReferenceQuality();
        Protection();
        var a = Full(false);
        var b = Full(true);
        for (int i=0;i<a.Q.Attempts.Count;i++)
        {
            var x=a.Q.Attempts[i]; var y=b.Q.Attempts[i];
            Check(x.Start==y.Start && x.Back==y.Back && x.Traces.Zip(y.Traces).All(t =>
                t.First.Vote==t.Second.Vote && t.First.Side==t.Second.Side && t.First.Lead==t.Second.Lead), "cue leakage");
        }
        a.Guide.Report(true);
        b.Guide.Report(false);
        Console.WriteLine("PASS Q 3000 synthetic captures, 2100 scored, shifted prompts, continuous timing, independent LRLR and closed pairs");
    }
}
