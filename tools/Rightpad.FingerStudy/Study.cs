namespace Rightpad.FingerStudy;

internal enum Lesson
{
    Still, ShortRight, Right, Left, Diagonal, Adjust,
    East, North, NorthEast, NorthWest, West, South, SouthWest, SouthEast
}
internal enum Phase { Move, Hold, Adjust, Lift }
internal enum ActionKind { Down, Move, Up }
internal record Instruction(string Name, string Symbol, string Prompt, string Detail, int? TargetDegrees = null);

internal static class Plan
{
    public static readonly Lesson[] Basic =
        [Lesson.Still, Lesson.ShortRight, Lesson.Right, Lesson.Left, Lesson.Diagonal, Lesson.Adjust];
    // Spread the two most difficult diagonals apart. Each contact is independent.
    public static readonly Lesson[] Directions =
        [Lesson.East, Lesson.North, Lesson.NorthEast, Lesson.NorthWest,
         Lesson.West, Lesson.South, Lesson.SouthWest, Lesson.SouthEast];

    private static readonly Instruction[] Items =
    [
        new("原地轻放", "◎", "自然放下手指", "不用移动，轻松地停在原处"),
        new("向右一小段", "→", "向右挪一小段", "挪一点就好，然后自然停住"),
        new("向右滑动", "→", "自然地向右滑", "滑到舒服的位置就停，不必刻意修正"),
        new("向左滑动", "←", "自然地向左滑", "按左边舒服的距离来，不用和右边一样远"),
        new("顺手的斜向", "↗", "从左下往右上滑", "顺着最轻松的方向滑，角度由你决定"),
        new("向右后微调", "→", "先自然地向右滑", "停住，看到向上的提示再轻轻挪一点"),
        new("向右", "→", "自然地向右滑", "滑到舒服的位置就停，不必刻意修正", 0),
        new("向上", "↑", "自然地向上滑", "只滑一小段也可以，不用刻意走直线", 90),
        new("向右上", "↗", "自然地往右上滑", "从平时落指的位置开始，不用对准角度", 45),
        new("向左上", "↖", "试着往左上挪一点", "只挪到舒服的位置，费力就跳过", 135),
        new("向左", "←", "自然地向左滑", "按左边舒服的距离来，不用和右边一样远", 180),
        new("向下", "↓", "自然地向下滑", "只滑一小段也可以，不用刻意走直线", 270),
        new("向左下", "↙", "自然地往左下滑", "从平时落指的位置开始，不用对准角度", 225),
        new("向右下", "↘", "试着往右下挪一点", "只挪到舒服的位置，费力就跳过", 315)
    ];

    public static Instruction For(Lesson lesson) => Items[(int)lesson];
    public static bool IsDirection(Lesson lesson) => For(lesson).TargetDegrees.HasValue;
    public static int Number(Lesson lesson) => Array.IndexOf(IsDirection(lesson) ? Directions : Basic, lesson) + 1;
}

// Microseconds since boot, as printed by getevent. HostMs is relative to this reader.
internal record Touch(long TimeUs, int X, int Y, ActionKind Action, double HostMs);
internal record Screen(int XMin, int XMax, int YMin, int YMax, int Width, int Height)
{
    public double XScale => (double)Width / (XMax - XMin + 1.0);
    public double YScale => (double)Height / (YMax - YMin + 1.0);
    public bool Contains(Touch p) => p.X >= XMin && p.X <= XMax && p.Y >= YMin && p.Y <= YMax;
    public bool Valid => XMin >= 0 && YMin >= 0 && XMax > XMin && YMax > YMin &&
                         Width is > 0 and <= 16384 && Height > Width && Height <= 32768;
}

internal record Cues(double HoldMs, double? AdjustMs, double LiftMs)
{
    public Phase At(double ms) => ms >= LiftMs ? Phase.Lift :
        ms >= AdjustMs ? Phase.Adjust : ms >= HoldMs ? Phase.Hold : Phase.Move;
}

internal record Trial(Lesson Lesson, Screen Screen, Cues Cues, Touch[] Samples)
{
    public double Time(Touch p) => (p.TimeUs - Samples[0].TimeUs) / 1000.0;
    public double TransportDelta(Touch p) => p.HostMs - Samples[0].HostMs - Time(p);
    public const int MaxSamples = 20000;

    public void Validate()
    {
        if (!Enum.IsDefined(Lesson) || Screen is not { Valid: true } || Cues is null ||
            Samples is not { Length: >= 2 and <= MaxSamples } || Samples.Any(p => p is null))
            throw new InvalidDataException("测量记录不完整。");
        if (!double.IsFinite(Cues.LiftMs) || !double.IsFinite(Cues.HoldMs) ||
            Cues.HoldMs < 0 || (Lesson == Lesson.Still) != (Cues.HoldMs == 0) ||
            (Lesson == Lesson.Adjust) != Cues.AdjustMs.HasValue ||
            Cues.AdjustMs is double a && (!double.IsFinite(a) || Cues.LiftMs - a < 1000) ||
            (Cues.AdjustMs ?? Cues.LiftMs) - Cues.HoldMs < 1500)
            throw new InvalidDataException("动作提示的时间不完整。");
        for (int i = 0; i < Samples.Length; ++i)
        {
            var p = Samples[i];
            var expected = i == 0 ? ActionKind.Down : i == Samples.Length - 1 ? ActionKind.Up : ActionKind.Move;
            if (p.Action != expected || !Screen.Contains(p) || p.TimeUs < 0 ||
                !double.IsFinite(p.HostMs) || p.HostMs < 0 || i > 0 &&
                (p.TimeUs < Samples[i - 1].TimeUs || p.HostMs < Samples[i - 1].HostMs))
                throw new InvalidDataException("触点顺序或坐标异常，本次不计入结果。");
        }
        if (Time(Samples[^1]) < Cues.LiftMs || Samples[^1].HostMs - Samples[0].HostMs < Cues.LiftMs)
            throw new InvalidDataException("还没到抬指提示。");
    }
}

// Display transitions are stamped when the UI actually advances. Silence is legal
// during a hold. Only a real Up after the final cue can complete this contact.
internal sealed class Guide(Lesson lesson, Screen screen)
{
    private readonly List<Touch> samples = [];
    private double hold, lift;
    private double? adjust;
    public Phase Phase { get; private set; } = lesson == Lesson.Still ? Phase.Hold : Phase.Move;
    public bool InContact => samples.Count != 0;
    public double Elapsed(double now) => now - samples[0].HostMs;

    public bool Advance(double now)
    {
        if (!InContact) return false;
        double t = Elapsed(now);
        switch (Phase)
        {
            case Phase.Move when t >= 1700:
                hold = t;
                Phase = Phase.Hold;
                return true;
            case Phase.Hold when t - hold >= (lesson == Lesson.Still ? 2500 : 2200):
                if (lesson == Lesson.Adjust)
                {
                    adjust = t;
                    Phase = Phase.Adjust;
                }
                else
                {
                    lift = t;
                    Phase = Phase.Lift;
                }
                return true;
            case Phase.Adjust when t - adjust >= 1600:
                lift = t;
                Phase = Phase.Lift;
                return true;
            default:
                return false;
        }
    }

    public Trial? Accept(Touch p)
    {
        if (!screen.Contains(p) || (p.Action == ActionKind.Down) == InContact ||
            samples.Count >= Trial.MaxSamples || InContact &&
            (p.TimeUs < samples[^1].TimeUs || p.HostMs < samples[^1].HostMs))
            throw new InvalidDataException("触点数据中断或超出范围，本次已暂停。");
        samples.Add(p);
        if (p.Action != ActionKind.Up) return null;
        if (Phase != Phase.Lift || (p.TimeUs - samples[0].TimeUs) / 1000.0 < lift || Elapsed(p.HostMs) < lift)
        {
            samples.Clear();
            hold = lift = 0;
            adjust = null;
            Phase = lesson == Lesson.Still ? Phase.Hold : Phase.Move;
            return null;
        }
        var result = new Trial(lesson, screen, new(hold, adjust, lift), samples.ToArray());
        result.Validate();
        return result;
    }
}
