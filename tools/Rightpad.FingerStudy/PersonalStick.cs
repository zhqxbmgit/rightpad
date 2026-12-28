namespace Rightpad.FingerStudy;

// Fixed phone-pixel radii in counterclockwise order from right. The same
// function drives practice, guided trials and saved samples, independent of goal.
internal sealed class PersonalStick
{
    public static PersonalStick V1 { get; } = new(false);
    public static PersonalStick V2A { get; } = new(true);

    public static PersonalStick? For(StickLayout layout) => layout switch
    {
        StickLayout.Personal or StickLayout.PersonalB => V1,
        StickLayout.PersonalV2A or StickLayout.PersonalV2AOrderA => V2A,
        _ => null
    };

    private readonly bool useV2A;
    private PersonalStick(bool useV2A) => this.useV2A = useV2A;

    public string Mapping => "angular-smoothstep-v1";
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Response => useV2A ? "v2a" : null;
    public double East => 10;
    public double NorthEast => 10;
    public double North => 7;
    public double NorthWest => 4;
    public double West => 9;
    public double SouthWest => 10;
    public double South => 7;
    public double SouthEast => 5.5;

    private double Anchor(int sector) => (sector & 7) switch
    {
        0 => East, 1 => NorthEast, 2 => North, 3 => NorthWest,
        4 => West, 5 => SouthWest, 6 => South, _ => SouthEast
    };

    public double FullTravel(double angleRadians)
    {
        double phase = angleRadians * (4 / Math.PI);
        int sector = (int)Math.Floor(phase);
        double t = phase - sector;
        // Zero slope on both sides of every anchor, including the wrap at east.
        double weight = t*t*(3-2*t);
        double a = Anchor(sector);
        return a + (Anchor(sector+1)-a)*weight;
    }

    public double FullTravel(Lesson direction) =>
        FullTravel(Plan.For(direction).TargetDegrees!.Value * Math.PI / 180);

    public StickPoint Map(double x, double y)
    {
        if (x == 0 && y == 0) return default;
        double distance = double.Hypot(x,y);
        double scale = Math.Max(FullTravel(Math.Atan2(y,x)), distance);
        var linear = new StickPoint(x/scale,y/scale);
        if (!useV2A) return linear;
        double r = distance/scale;
        if (r <= .05 || r >= .65) return linear;
        double gain = ResponseV2A(r)/r;
        return new(linear.X*gain,linear.Y*gain);
    }

    // Piecewise integration of slopes 1 -> 0.7 -> 1.3 -> 1.
    // Each transition spans ten percentage points. The magnitude is the
    // only input. Applying the same factor to both axes preserves direction.
    private static double ResponseV2A(double r)
    {
        if (r < .15) return r - 1.5*(r-.05)*(r-.05);
        if (r <= .30) return .70*r + .03;
        if (r < .40) return .24 + .70*(r-.30) + 3*(r-.30)*(r-.30);
        if (r <= .55) return 1.30*r - .18;
        return r - 1.5*(.65-r)*(.65-r);
    }

    // One target per contact, one of each level per direction, mixed levels
    // within each block. Avoid successive hard diagonals.
    public static readonly (Lesson Direction, int Percent)[] Route =
    [
        (Lesson.NorthEast,50), (Lesson.NorthWest,20), (Lesson.East,80), (Lesson.South,50),
        (Lesson.SouthWest,20), (Lesson.SouthEast,50), (Lesson.West,80), (Lesson.North,20),
        (Lesson.West,50), (Lesson.SouthEast,20), (Lesson.SouthWest,80), (Lesson.North,50),
        (Lesson.East,20), (Lesson.NorthWest,80), (Lesson.NorthEast,20), (Lesson.South,80),
        (Lesson.NorthEast,80), (Lesson.NorthWest,50), (Lesson.West,20), (Lesson.North,80),
        (Lesson.SouthWest,50), (Lesson.SouthEast,80), (Lesson.East,50), (Lesson.South,20)
    ];

    // One-based original item numbers. Change both block and position while
    // preserving each actual target, with at least two easier directions
    // between the NW/SE attempts.
    private static readonly int[] OrderB =
    [
        13,11,15,14,12,16,10,9,
        20,19,18,17,24,23,22,21,
        3,6,5,1,8,4,2,7
    ];
    public static readonly (Lesson Direction, int Percent)[] RouteB =
        Array.ConvertAll(OrderB,number => Route[number-1]);
}

// Saved only for personal single-ring trials. One simulated point per raw report,
// including the return to center. The hold excludes the release cue and later motion.
internal record PersonalResult(PersonalStick Profile, StickPoint[] Output,
    bool? StayedInside, double? MeanPercent, double? MaxDriftPercent, bool? ExitAfterCue)
{
    public static PersonalResult Analyze(PersonalStick profile, Screen screen, Touch[] samples, StickStage stage, double? liftCue)
    {
        var points = Array.ConvertAll(samples,p => StickPoint.From(screen,samples[0],p,profile));
        if (stage.Outcome != "held" || stage.HoldMs is not double start)
            return new(profile,points,null,null,null,null);

        bool inside = true, exit = false;
        double sum = 0, drift = 0;
        StickPoint? initial = null;
        for (int i=0; i<points.Length-1; i++)
        {
            double at = samples[i].HostMs;
            double until = samples[i+1].HostMs;
            var p = points[i];
            bool outside = p.Distance(stage.Goal) > StickRun.Tolerance;
            if (liftCue.HasValue && until > liftCue && outside) exit = true;
            if (until <= start || at >= stage.EndMs) continue;
            initial ??= p;
            if (outside) inside = false;
            drift = Math.Max(drift,p.Distance(initial.Value));
            sum += p.Radius * (Math.Min(until,stage.EndMs)-Math.Max(at,start));
        }
        return new(profile,points,inside,100*sum/(stage.EndMs-start),100*drift,exit);
    }
}

// A stationary touch is a legitimate sustained deflection. Integrate piecewise
// at input timestamps, and project to the paint time without changing the anchor.
// A delayed UI paint must not apply a new speed to the preceding interval.
internal sealed class StickPractice(Screen screen, PersonalStick profile)
{
    public StickPractice(Screen screen) : this(screen,PersonalStick.V1) { }
    public const double UnitsPerSecond = 160;
    public const double Tile = 144;
    private Touch? origin, last;
    private double offsetX, offsetY;
    public StickPoint Current { get; private set; }
    public double DistancePx { get; private set; }
    public double FullPx { get; private set; }
    public bool Down => origin != null;

    public (double X, double Y) Offset(double now)
    {
        double dt = last == null ? 0 : Math.Max(now-last.HostMs,0)/1000;
        return ((offsetX-Current.X*dt*UnitsPerSecond)%Tile,
                (offsetY+Current.Y*dt*UnitsPerSecond)%Tile);
    }

    public void Receive(Touch sample)
    {
        if (!screen.Contains(sample) || !Enum.IsDefined(sample.Action) || !double.IsFinite(sample.HostMs)
            || (sample.Action == ActionKind.Down) == Down ||
            last != null && (sample.TimeUs < last.TimeUs || sample.HostMs < last.HostMs))
            throw new InvalidDataException("触点时序或位置异常，请松手后继续。");

        (offsetX,offsetY) = Offset(sample.HostMs);
        last = sample;
        if (sample.Action == ActionKind.Up)
        {
            origin = null;
            Current = default;
            DistancePx = FullPx = 0;
            return;
        }
        origin ??= sample;
        double x = (sample.X-origin.X)*screen.XScale;
        double y = (origin.Y-sample.Y)*screen.YScale;
        DistancePx = double.Hypot(x,y);
        FullPx = DistancePx == 0 ? 0 : profile.FullTravel(Math.Atan2(y,x));
        Current = profile.Map(x,y);
    }
}
