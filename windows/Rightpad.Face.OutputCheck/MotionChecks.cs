using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal static partial class Program
{
    private static void Motion()
    {
        foreach (var cadence in new[] { Cz1Cadence.Hz250, Cz1Cadence.Hz500 })
        {
            (List<(long Time,int X,int Y)> Events, long Missed) Trace(bool withEyes)
            {
                using var r = new Run(One(Key("Right", BindingKind.Mouse, Tap)));
                var events = new List<(long, int, int)>();
                long start = r.Now;
                using var m = new ResampledMotion((x,y) =>
                {
                    r.Desk.Move(x,y);
                    events.Add((r.Now,x,y));
                }, 10,10, () => r.Now, 1_000_000, finiteCriticalMode:MotionMode.M_R1);
                m.RequestProfile(MotionProfile.SmoothBrake);
                m.RequestSmoothBrake(new(SmoothBrakeParameters.Default, cadence));
                Check(m.PeriodMs == (cadence == Cz1Cadence.Hz250 ? 4 : 2), "motion cadence");
                r.Desk.Buttons.Set(MouseButtonSource.Gesture, ModeMouseButton.Left, true);
                for (int i = 0; i <= 750; i++)
                {
                    r.Now = start + 2000L * i;
                    if (m.Schedule.Deadline is long tick && tick <= r.Now) m.Tick(r.Now, m.Schedule.Generation);
                    if (i <= 600)
                    {
                        var type = i == 0 ? TouchEventType.Down : i == 600 ? TouchEventType.Up : TouchEventType.Move;
                        m.Process(new(new(2,type,1,1,(uint)i,1), [new((ulong)i*2_000_000,
                            (float)(200*Math.Sin(i*.012)), (float)(50*Math.Cos(i*.021)))]));
                    }
                    if (withEyes && i % 8 == 0 && i != 0)
                    {
                        r.Feed(i % 112 is 24 or 32 or 40 ? Tcn.Phase.Left : Tcn.Phase.Rest, step:0);
                        r.End.Tick();
                    }
                }
                Check(r.Desk.Mouse(ModeMouseButton.Left) && (!withEyes || r.Desk.Edges.Length > 8), "concurrent drag & clicks");
                Check((r.Desk.Dx, r.Desk.Dy) == m.SubmittedDisplacement(), "all movement submitted to memory");
                return (events, m.MissedTicks);
            }
            var baseline = Trace(false);
            var combined = Trace(true);
            Check(baseline.Events.Count > 50 && baseline.Events.SequenceEqual(combined.Events) && combined.Missed == 0,
                "unchanged timestamps and relative displacement");
            Console.WriteLine($"M {cadence} deterministic events={combined.Events.Count} identical, missed={combined.Missed}");
        }
        Passed("same 250/500 Hz motion samples with and without facial taps, artificial clock");
    }
}
