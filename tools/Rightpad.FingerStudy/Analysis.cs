namespace Rightpad.FingerStudy;

internal readonly record struct Offset(double X, double Y)
{
    public static Offset operator -(Offset a, Offset b) => new(a.X - b.X, a.Y - b.Y);
    public double Length => Math.Sqrt(X * X + Y * Y);
    // The raw Y coordinate increases down the phone. Relative offsets already
    // point up; no physical or display rotation is applied.
    public double? Degrees => Length == 0 ? null : (Math.Atan2(Y, X) * 180 / Math.PI + 360) % 360;
    public string Horizontal => Direction(X, "右", "左");
    public string Vertical => Direction(Y, "上", "下");
    private static string Direction(double value, string positive, string negative) =>
        Math.Abs(value) < 0.05 ? "0.0" : $"{(value > 0 ? positive : negative)} {Math.Abs(value):0.0}";
    public override string ToString() => $"{Horizontal}  /  {Vertical}";
}

internal record Reading(double Ms, Offset Position, Phase Phase);

internal sealed class Analysis
{
    public Trial Trial { get; }
    public Reading[] Points { get; }
    public Offset AtHold { get; }
    public Reading? Halfway { get; }
    public Reading? NearEnd { get; }
    public double? Separation => AngularDistance(AtHold.Degrees, Plan.For(Trial.Lesson).TargetDegrees);
    public static double? AngularDistance(double? a, double? b) =>
        a.HasValue && b.HasValue ? Math.Abs(Math.IEEERemainder(a.Value - b.Value, 360)) : null;

    // Compare early movement at equal distances on the screen. Use the first
    // measured point at or beyond each radius, with its actual distance.
    public Reading? FirstAt(double radius) =>
        Points.FirstOrDefault(p => p.Phase == Phase.Move && p.Position.Length >= radius);
    public Offset HoldChange { get; }
    public Offset? Adjustment { get; }
    public double StartMs { get; }
    public double EndMs { get; }
    public int HoldReports { get; }
    public double MaxExcursion { get; }
    public double VerticalSpan { get; }
    public double MaxGapMs { get; }
    public double TimingVariationMs { get; }
    public string Caution { get; }

    public static Offset Relative(Trial t, Touch p) => new(
        (p.X - t.Samples[0].X) * t.Screen.XScale, (t.Samples[0].Y - p.Y) * t.Screen.YScale);

    public Analysis(Trial trial)
    {
        trial.Validate();
        Trial = trial;
        var cues = trial.Cues;
        // Keep the release tail in the raw export, never use it to infer drift.
        Points = trial.Samples.Where(p => p.Action != ActionKind.Up && trial.Time(p) < cues.LiftMs)
            .Select(p => new Reading(trial.Time(p), Relative(trial, p), cues.At(trial.Time(p)))).ToArray();
        Offset Last(double ms) => Points.Last(p => p.Ms <= ms).Position;
        AtHold = trial.Lesson == Lesson.Still ? default : Points.Last(p => p.Phase == Phase.Move).Position;
        // The participant may finish moving long before the hold prompt.
        // Describe horizontal progress independently, without inferring intent.
        int side = trial.Lesson == Lesson.Left ? -1 : 1;
        bool direction = Plan.IsDirection(trial.Lesson);
        if (direction && AtHold.Length > 0)
        {
            var mid = FirstAt(AtHold.Length * .5);
            if (mid != null && mid.Position.Length <= AtHold.Length * .65) Halfway = mid;
            NearEnd = FirstAt(AtHold.Length * .9);
        }
        else if (!direction && side * AtHold.X > 0)
        {
            double target = side * AtHold.X;
            Reading? Cross(double fraction) => Points.FirstOrDefault(p =>
                p.Phase == Phase.Move && side * p.Position.X >= target * fraction);
            NearEnd = Cross(.9);
            var mid = Cross(.5);
            // Do not label the endpoint or a large jump across the range as halfway.
            if (mid != null && side * mid.Position.X <= target * .65) Halfway = mid;
        }

        StartMs = cues.HoldMs + 250;
        EndMs = (cues.AdjustMs ?? cues.LiftMs) - 150;
        var start = Last(StartMs);
        var held = Points.Where(p => p.Ms > StartMs && p.Ms <= EndMs).Select(p => p.Position).ToList();
        HoldReports = held.Count;
        held.Insert(0, start);
        HoldChange = held[^1] - start;
        MaxExcursion = held.Max(p => (p - start).Length);
        VerticalSpan = held.Max(p => p.Y) - held.Min(p => p.Y);
        if (cues.AdjustMs.HasValue)
            Adjustment = Points[^1].Position - Points.Last(p => p.Ms < cues.AdjustMs.Value).Position;
        MaxGapMs = trial.Samples.Zip(trial.Samples.Skip(1), (a, b) => (b.TimeUs - a.TimeUs) / 1000.0).Max();
        TimingVariationMs = trial.Samples.Max(p => Math.Abs(trial.TransportDelta(p)));
        Caution = TimingVariationMs > 100 ? "送达时间波动较大，分段仅供参考，建议重测。" :
            direction && AtHold.Length == 0 ? "提示保持时净位移为零，方向留空。" :
            !direction && trial.Lesson != Lesson.Still && AtHold.X * side <= 0 ? "移动段未记录到预期方向的水平位移，可重测。" :
            HoldReports == 0 ? "期间无坐标更新，沿用最后读数，无法确认完全静止。" :
            "按屏幕提示分段。实际停住和开始微调的时刻可能不同。";
    }
}

// Purposefully exaggerated synthetic examples, never passed to the live writer.
internal static class Example
{
    public static Trial Make(Lesson lesson)
    {
        var screen = new Screen(0, 119999, 0, 266999, 1200, 2670);
        var cues = lesson switch
        {
            Lesson.Still => new Cues(0, null, 2500),
            Lesson.Adjust => new Cues(1700, 3900, 5500),
            _ => new Cues(1700, null, 3900)
        };
        double distance = lesson switch { Lesson.Still => 0, Lesson.ShortRight => 13, Lesson.Left => -42, _ => 48 };
        var points = new List<Touch>();
        for (int t = 0; t <= cues.LiftMs + 200; t += 20)
        {
            double move = Math.Clamp((t - 100) / 1250.0, 0, 1);
            double hold = Math.Clamp((t - cues.HoldMs) / 2000, 0, 1);
            double x = move * distance + Math.Sin(t * .018) * .19;
            double y = (lesson == Lesson.Diagonal ? 22 * move : distance * .16 * move * move)
                + (lesson == Lesson.Still ? .3 : 3.4) * hold + Math.Sin(t * .021) * .23;
            if (Plan.For(lesson).TargetDegrees is int degrees)
            {
                double theta = degrees * Math.PI / 180;
                x = 36 * Math.Cos(theta) * move;
                y = 36 * Math.Sin(theta) * move + .2 * Math.Sin(t * .011);
            }
            if (lesson == Lesson.Adjust) y += 7 * Math.Clamp((t - 4100) / 800.0, 0, 1);
            points.Add(new Touch(t * 1000L, 55000 + (int)(x * 100), 140000 - (int)(y * 100),
                t == 0 ? ActionKind.Down : t == cues.LiftMs + 200 ? ActionKind.Up : ActionKind.Move, t));
        }
        return new Trial(lesson, screen, cues, points.ToArray());
    }
}
