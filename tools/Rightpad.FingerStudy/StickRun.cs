namespace Rightpad.FingerStudy;

// Positive X is right, positive Y up. This vector exists only in the study window.
internal readonly record struct StickPoint(double X, double Y)
{
    public double Radius => double.Hypot(X,Y);
    public double Distance(StickPoint other) => double.Hypot(X-other.X,Y-other.Y);
    public static StickPoint From(Screen screen, Touch origin, Touch sample, PersonalStick? profile = null)
    {
        if (sample.Action == ActionKind.Up) return default;
        double x = (sample.X-origin.X) * screen.XScale;
        double y = (origin.Y-sample.Y) * screen.YScale;
        if (profile != null) return profile.Map(x,y);
        double scale = Math.Max(StickRun.FullPx, double.Hypot(x,y));
        return new(x/scale, y/scale);
    }
}

internal record StickStage(StickPoint Goal, double CueMs, double? HoldMs, double EndMs, string Outcome);
internal record StickRecord(string Source, DateTimeOffset SavedAt, int Number, Lesson Direction,
    Screen Screen, double FullPx, double Tolerance, int[] Percent, StickStage[] Stages,
    double? LiftCueMs, Touch[] Touches, double MaxTickGapMs)
{
    public bool Complete => Stages.Length == Percent.Length && Stages.All(s => s.Outcome == "held");
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PersonalResult? Personal { get; init; }
}

internal enum StickLayout { Standard, Comfort, Short, FourDirections, Personal, PersonalB, PersonalV2A, PersonalV2AOrderA }

internal sealed class StickRun(Screen screen, int number, bool synthetic, StickLayout layout = StickLayout.Standard)
{
    internal const double FullPx = 12.5, Tolerance = .10;
    internal const int SettleMs = 180, HoldDuration = 2000, SearchMs = 8000;
    private readonly PersonalStick? profile = PersonalStick.For(layout);
    internal static readonly Lesson[] Route =
    [
        Lesson.NorthEast, Lesson.East, Lesson.NorthWest, Lesson.South, Lesson.SouthWest,
        Lesson.West, Lesson.SouthEast, Lesson.North,
        Lesson.NorthEast, Lesson.NorthWest, Lesson.East, Lesson.SouthEast
    ];
    // Each block contains both approaches in every direction. Reverse which
    // approach comes first for each direction in the second block.
    internal static readonly (Lesson Direction, bool PauseFirst)[] ComfortRoute =
    [
        (Lesson.NorthEast,false), (Lesson.NorthWest,true), (Lesson.East,false), (Lesson.SouthEast,true),
        (Lesson.NorthEast,true), (Lesson.NorthWest,false), (Lesson.East,true), (Lesson.SouthEast,false),
        (Lesson.East,true), (Lesson.NorthWest,false), (Lesson.NorthEast,true), (Lesson.SouthEast,false),
        (Lesson.East,false), (Lesson.NorthWest,true), (Lesson.NorthEast,false), (Lesson.SouthEast,true)
    ];
    // Signed percent of the unchanged 12.5 px stick. Negative points NW,
    // positive SE. Each target occurs once per block and once in each pair slot.
    internal static readonly int[] ShortRoute =
    [
        -24,44, -40,32, -32,56,
        -40,32, -32,56, -24,44,
        -32,56, -24,44, -40,32
    ];
    // Each block repeats all 12 combinations with the same center and scale.
    internal static readonly (Lesson Direction, int Pixels)[] FourRoute =
    [
        (Lesson.North,4), (Lesson.West,7), (Lesson.South,10), (Lesson.SouthWest,5),
        (Lesson.North,7), (Lesson.West,10), (Lesson.South,4), (Lesson.SouthWest,8),
        (Lesson.North,10), (Lesson.West,4), (Lesson.South,7), (Lesson.SouthWest,11),
        (Lesson.West,4), (Lesson.North,10), (Lesson.SouthWest,8), (Lesson.South,4),
        (Lesson.West,10), (Lesson.North,4), (Lesson.SouthWest,11), (Lesson.South,7),
        (Lesson.West,7), (Lesson.North,7), (Lesson.SouthWest,5), (Lesson.South,10)
    ];
    public Lesson Direction => layout switch
    {
        StickLayout.PersonalB or StickLayout.PersonalV2A => PersonalStick.RouteB[number-1].Direction,
        StickLayout.Personal or StickLayout.PersonalV2AOrderA => PersonalStick.Route[number-1].Direction,
        StickLayout.FourDirections => FourRoute[number-1].Direction,
        StickLayout.Short => ShortRoute[number-1]<0 ? Lesson.NorthWest : Lesson.SouthEast,
        StickLayout.Comfort => ComfortRoute[number-1].Direction,
        _ => Route[number-1]
    };
    public int[] Percent { get; } = layout switch
    {
        StickLayout.PersonalB or StickLayout.PersonalV2A => [PersonalStick.RouteB[number-1].Percent],
        StickLayout.Personal or StickLayout.PersonalV2AOrderA => [PersonalStick.Route[number-1].Percent],
        StickLayout.FourDirections => [checked((int)(FourRoute[number-1].Pixels * 100 / FullPx))],
        StickLayout.Short => [Math.Abs(ShortRoute[number-1])],
        StickLayout.Comfort => ComfortRoute[number-1].PauseFirst ? [20,80] : [80],
        _ => number <= 8 ? [40] : [20,80,20]
    };
    public int Step { get; private set; }
    private readonly List<StickStage> stages = [];
    private readonly List<Touch> touches = [];
    private double cueMs, lastTick, maxGap;
    private double? insideSince, holdMs;
    public double? LiftCueMs { get; private set; }
    public bool TimedOut => stages.Count != 0 && stages[^1].Outcome == "timeout";
    public bool Started => touches.Count > 0;
    public bool Released => Started && touches[^1].Action == ActionKind.Up;
    public StickPoint Current { get; private set; }
    public StickPoint Goal { get; private set; }
    public bool Inside => Current.Distance(Goal) <= Tolerance;
    public double? HoldStart => holdMs;

    private void Aim(double now)
    {
        double angle = Plan.For(Direction).TargetDegrees!.Value * Math.PI / 180;
        double r = Percent[Step]/100.0;
        Goal = new(r*Math.Cos(angle), r*Math.Sin(angle));
        cueMs = now;
        insideSince = holdMs = null;
    }

    public void Show(double now)
    {
        if (Started) throw new InvalidOperationException();
        lastTick = now;
        Aim(now);
    }

    public void Receive(Touch p)
    {
        if (Released || !screen.Contains(p) || !Enum.IsDefined(p.Action) ||
            (p.Action == ActionKind.Down) == Started || p.HostMs < cueMs && !Started ||
            Started && (p.TimeUs < touches[^1].TimeUs || p.HostMs < touches[^1].HostMs))
            throw new InvalidDataException("触点时序或位置异常，请松手后继续。");
        if (touches.Count >= 50000) throw new InvalidDataException("记录过长，请休息后继续。");
        touches.Add(p);
        Current = StickPoint.From(screen,touches[0],p,profile);
        if (!Inside) insideSince = null;
        if (Released && !LiftCueMs.HasValue)
            stages.Add(new(Goal,cueMs,holdMs,Math.Max(cueMs,p.HostMs),"early-lift"));
    }

    public void Tick(double now)
    {
        if (now < lastTick || Released) throw new InvalidOperationException();
        double gap = now-lastTick;
        lastTick = now;
        if (!Started || LiftCueMs.HasValue) return;
        maxGap = Math.Max(maxGap,gap);
        if (gap > 250) throw new InvalidDataException("画面更新中断，已暂停。可重新测这一项。");
        // A short dwell starts a fixed, unfiltered observation. Leaving afterwards
        // does not restart it. Include departures and re-entry in the record.
        if (Inside) insideSince ??= now;
        if (insideSince is double enter && now-enter >= SettleMs) holdMs ??= now;
        if (holdMs.HasValue)
        {
            if (now-holdMs.Value < HoldDuration) return;
            stages.Add(new(Goal,cueMs,holdMs,now,"held"));
            if (Step + 1 < Percent.Length)
            {
                Step++;
                Aim(now);
                return;
            }
        }
        else
        {
            if (now-Math.Max(touches[0].HostMs,cueMs) < SearchMs) return;
            stages.Add(new(Goal,cueMs,null,now,"timeout"));
        }
        LiftCueMs = now;
    }

    public StickRecord Finish()
    {
        if (!Released || stages.Count == 0) throw new InvalidOperationException();
        string source = (synthetic ? "synthetic" : "Xiaomi14") + (layout switch
        {
            StickLayout.PersonalV2AOrderA => "-stick-personal-v2a-order-a-v1",
            StickLayout.PersonalV2A => "-stick-personal-v2a-v1",
            StickLayout.PersonalB => "-stick-personal-b-v1",
            StickLayout.Personal => "-stick-personal-v1",
            StickLayout.FourDirections => "-stick-four-v1",
            StickLayout.Short => "-stick-short-v1",
            StickLayout.Comfort => "-stick-comfort-v1",
            _ => "-stick-v1"
        });
        var samples = touches.ToArray();
        var personal = profile == null ? null :
            PersonalResult.Analyze(profile,screen,samples,stages.Single(),LiftCueMs);
        return new(source, DateTimeOffset.Now,number,Direction,screen,
            personal?.Profile.FullTravel(Direction) ?? FullPx,Tolerance,Percent,stages.ToArray(),
            LiftCueMs,samples,maxGap) { Personal = personal };
    }
}
