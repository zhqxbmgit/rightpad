using System.Text.Json.Serialization;

namespace Rightpad.FingerStudy;

internal record CursorPoint(double HostMs, double X, double Y);
internal record Goal(double X, double Y, double Radius)
{
    public bool Contains(CursorPoint p) => double.Hypot(p.X - X, p.Y - Y) <= Radius;
}

internal record HoldAttempt(double StartHostMs, double EndHostMs, string Outcome);

internal sealed record TargetRecord(string Source, DateTimeOffset SavedAt, int Number,
    Screen Screen, Goal Target, CursorPoint[] Cursor, Touch[] Touches, string Layout)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public HoldAttempt[]? Holds { get; init; }
    public int Contacts => Touches.Count(t => t.Action == ActionKind.Down);
    public double DirectPx => double.Hypot(Cursor[0].X - Target.X, Cursor[0].Y - Target.Y);
    public double TravelPx => Cursor.Zip(Cursor.Skip(1), (a,b) => double.Hypot(b.X-a.X,b.Y-a.Y)).Sum();
    public double FirstEntryMs => Cursor.First(Target.Contains).HostMs - Cursor[0].HostMs;
    public double ElapsedMs => Cursor[^1].HostMs - Cursor[0].HostMs;
    public int Entries => Cursor.Zip(Cursor.Skip(1), (a,b) => !Target.Contains(a) && Target.Contains(b)).Count(v => v);

    public void Save(string folder) => Records.SaveNumbered(folder,Number,this);
}

internal enum TargetLayout { Original, Equal, Diagonal, Distance, Precision }

// Zero is an unscored starting point. The diagonal layout repeats one pair.
// The sample clock belongs to this PC. Android kernel time is retained separately.
internal sealed class TargetRun(Screen screen, bool synthetic, TargetLayout layout = TargetLayout.Original)
{
    private static readonly (int X, int Y)[] Route =
        [(0,0), (1,0), (0,-1), (0,0), (-1,1), (-1,0), (0,1), (1,0), (0,0)];
    // Same center-to-center distance for cardinal and diagonal movements.
    private static readonly double D = Math.Sqrt(.5);
    private static readonly double H = (1 + D) / 2;
    private static readonly (double X, double Y)[] Alternate =
        [(-.5,1-H), (D-.5,H), (D+.5,H), (D+.5,H-1), (.5,-H),
         (-.5,-H), (-D-.5,H-1), (-D-.5,H), (-.5,1-H)];
    public static int Count => Route.Length - 1;
    private static readonly int[] Distances = [200,100,50,200,400,50,100,400,600,600];
    // One of each combination in each shuffled block. Negative steps go NW.
    private static readonly int[] PrecisionSteps =
        [-100,200,50,-200,-50,100, 50,-200,100,-50,-100,200, -50,-100,200,100,-200,50];
    public static int Total(TargetLayout layout) => layout switch
    {
        TargetLayout.Distance => Distances.Length,
        TargetLayout.Precision => PrecisionSteps.Length,
        _ => Count
    };
    // Absolute desktop pixels, anchored to the actual sampled cursor, not the last circle.
    public static Goal DistanceGoal(int number, CursorPoint start, TargetLayout layout = TargetLayout.Distance)
    {
        bool precision = layout == TargetLayout.Precision;
        double delta = D * (precision ? PrecisionSteps[number-1] : Distances[number-1] * (number % 2 == 1 ? -1 : 1));
        return new(start.X + delta, start.Y + delta, precision ? 16 : 22);
    }
    public static Goal Layout(int index, double width, double height, TargetLayout layout = TargetLayout.Original)
    {
        var step = Math.Min(width * .24, height * (layout == TargetLayout.Original ? .32 : .36));
        double offset = index % 2 == 0 ? D/2 : -D/2;
        (double x, double y) = layout switch
        {
            TargetLayout.Distance or TargetLayout.Precision => throw new InvalidOperationException("需要当前光标位置。"),
            TargetLayout.Diagonal => (offset, offset),
            TargetLayout.Equal => Alternate[index],
            _ => Route[index]
        };
        return new(width/2 + x*step, height/2 + y*step, 28);
    }

    private readonly List<CursorPoint> cursor = [];
    private readonly List<Touch> touches = [];
    private int index;
    private Goal? target;
    private double? entered;
    private readonly List<HoldAttempt> holds = [];
    private double? insideSince, observingSince;
    private bool Precision => layout == TargetLayout.Precision && index > 0;
    public bool InsideDown => Down && insideSince.HasValue;
    public bool CanLift { get; private set; }

    private void ResetObservation(double time, string reason)
    {
        if (observingSince is double begin)
            holds.Add(new(begin, Math.Max(begin,time), reason));
        insideSince = observingSince = null;
        CanLift = false;
    }

    private void Observe(CursorPoint p, double gap)
    {
        if (CanLift) return;
        if (gap > 150) ResetObservation(p.HostMs, "gap");
        if (!target!.Contains(p))
        {
            ResetObservation(p.HostMs, "exit");
            return;
        }
        insideSince ??= p.HostMs;
        if (p.HostMs - insideSince < 180) return;
        observingSince ??= p.HostMs;
        if (p.HostMs - observingSince < 1000) return;
        holds.Add(new(observingSince.Value,p.HostMs,"complete"));
        observingSince = null;
        CanLift = true;
    }
    private double lastArrival = -1;
    private long lastKernel = -1;
    public bool Down { get; private set; }
    public bool InCircle => entered.HasValue;
    public bool MissingContact => index > 0 && touches.Count == 0 && InCircle;

    public void Show(int number, Goal goal, CursorPoint start)
    {
        if (Down || number < 0 || number > Total(layout)) throw new InvalidOperationException();
        index = number;
        insideSince = observingSince = null;
        CanLift = false;
        holds.Clear();
        target = goal;
        cursor.Clear();
        cursor.Add(start);
        touches.Clear();
        entered = null;
    }

    public void Clear()
    {
        target = null;
        entered = null;
        touches.Clear();
        cursor.Clear();
    }

    public void Receive(Touch p)
    {
        if (p.TimeUs < lastKernel || p.HostMs < lastArrival || !screen.Contains(p) ||
            (p.Action == ActionKind.Down) == Down || !Enum.IsDefined(p.Action))
            throw new InvalidDataException("触点顺序或坐标异常，已暂停。");
        lastArrival = p.HostMs;
        lastKernel = p.TimeUs;
        Down = p.Action != ActionKind.Up;
        if (target is null) return;
        if (p.HostMs < cursor[0].HostMs)
            throw new InvalidDataException("切换目标时仍有触摸，请松开后继续。");
        entered = null;
        if (index == 0) return;
        if (Precision && p.Action != ActionKind.Move)
            ResetObservation(p.HostMs, p.Action == ActionKind.Up ? "lift" : "new-contact");
        if (touches.Count >= 100000) throw new InvalidDataException("本项记录过长，请休息后继续。");
        touches.Add(p);
    }

    public bool Poll(CursorPoint p)
    {
        if (target == null || p.HostMs < cursor[^1].HostMs) throw new InvalidOperationException();
        if (cursor.Count >= 60000) throw new InvalidDataException("本项记录过长，请休息后继续。");
        var prior = cursor[^1];
        // Keep the two ends of a stationary interval, even during long rests.
        if (!Precision && cursor.Count >= 2 && p.X == prior.X && p.Y == prior.Y &&
            cursor[^2].X == p.X && cursor[^2].Y == p.Y) cursor[^1] = p;
        else cursor.Add(p);
        if (Precision && Down) Observe(p,p.HostMs-prior.HostMs);
        if (Down || !target.Contains(p)) { entered = null; return false; }
        if (p.HostMs - prior.HostMs > 150) entered = null;
        entered ??= p.HostMs;
        return !MissingContact && p.HostMs - entered >= 450;
    }

    public TargetRecord Finish()
    {
        if (index == 0 || target == null || Down || MissingContact || entered is null ||
            cursor[^1].HostMs - entered < 450 || touches[^1].Action != ActionKind.Up)
            throw new InvalidOperationException();
        var result = new TargetRecord(synthetic ? "synthetic-target-v1" : "Xiaomi14-cursor-v1",
            DateTimeOffset.Now, index, screen, target, cursor.ToArray(), touches.ToArray(),
            layout switch
            {
                TargetLayout.Precision => "nw-se-precision-v1",
                TargetLayout.Distance => "nw-se-distance-v1",
                TargetLayout.Diagonal => "nw-se-v1",
                TargetLayout.Equal => "equal-v1",
                _ => "original-v1"
            }) { Holds = Precision ? holds.ToArray() : null };
        Clear();
        return result;
    }
}
