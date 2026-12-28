using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

// Window-lifetime data for one attempt. The memory store only receives Summary().
internal sealed class CalibrationSamples(FaceAction? action)
{
    private readonly int[] consecutive = new int[5];
    private readonly int[] minimum = new int[5], maximum = new int[5], sum = new int[5];
    private readonly int?[] stable = new int?[5];
    private FaceSignals? peak;
    private int observations;
    internal FaceAction? Action => action;
    internal FaceAction Companion => action switch
    {
        FaceAction.LeftEye => FaceAction.RightEye, FaceAction.JawLeft => FaceAction.JawRight,
        FaceAction.JawRight => FaceAction.JawLeft, _ => FaceAction.LeftEye
    };
    internal int Count { get; private set; }
    internal int Rejected { get; private set; }
    internal bool Repeating { get; private set; }
    internal bool Finished => action == null ? Count == 5 || observations >= 10 : Count == 3 || Rejected >= 3;
    internal bool Complete => action == null ? Count > 0 : Count == 3;
    internal int? Rest(FaceAction part) => stable[(int)part];
    internal FaceSignals[] Readings { get; } = new FaceSignals[4];

    // The simulated stream alternates a gesture with returning to rest.
    internal void Accept(FaceSignals signals)
    {
        if (Finished || !signals.Valid) return;
        if (action is not { } part)
        {
            observations++;
            for (int i = 0; i < 5; i++)
            {
                if (stable[i] != null) continue;
                if (signals[(FaceAction)i] is not double raw || raw >= 99.5) { consecutive[i] = 0; continue; }
                int value = (int)Math.Round(raw);
                if (consecutive[i] == 0 || value > minimum[i] + 2 || value < maximum[i] - 2)
                {
                    minimum[i] = maximum[i] = value;
                    sum[i] = consecutive[i] = 0;
                }
                minimum[i] = Math.Min(value, minimum[i]);
                maximum[i] = Math.Max(value, maximum[i]);
                sum[i] += value;
                if (++consecutive[i] == 3)
                {
                    stable[i] = (sum[i] + 1) / 3;
                    Count++;
                }
            }
            return;
        }

        if (observations == 0)
        {
            if (!signals.Available(part)) return;
            Readings[0] = signals;
            observations++;
            return;
        }
        if (!peak.HasValue) { peak = signals; return; }
        var high = peak.Value;
        peak = null;
        double rest = Readings[0][part]!.Value;
        Repeating = !high.Available(part) || !signals.Available(part) ||
            high[part] <= rest + 5 || Math.Abs(signals[part]!.Value - rest) > 2 ||
            (part != FaceAction.Brows && high[Companion] >= high[part]);
        if (Repeating) Rejected++;
        else Readings[++Count] = high;
    }

    private int Value(int i) => (int)Math.Round(Readings[i][action!.Value]!.Value);
    private int Low => Math.Min(Value(1), Math.Min(Value(2), Value(3)));
    private int High => Math.Max(Value(1), Math.Max(Value(2), Value(3)));
    internal int Spread => High - Low;
    internal int Comfort => Value(1) + Value(2) + Value(3) - Low - High;

    internal CalibrationSet? Summary(CalibrationBasis basis)
    {
        if (!Finished || !Complete) return null;
        ActionLevel? Natural(int i) => stable[i] is int value ? new(basis, value) : null;
        if (action == null) return new(Natural: new(Natural(0), Natural(1), Natural(2), Natural(3), Natural(4)));
        var level = new ActionLevel(basis, Comfort);
        return action switch
        {
            FaceAction.LeftEye => new(LeftEye: level), FaceAction.RightEye => new(RightEye: level),
            FaceAction.Brows => new(Brows: level), FaceAction.JawLeft => new(JawLeft: level),
            FaceAction.JawRight => new(JawRight: level), _ => throw new InvalidOperationException()
        };
    }
}

// Deterministic raw input, independent of the estimator. Advance by one step
// per admitted frame. A dispatcher delay never generates catch-up samples.
internal sealed class CalibrationExample(FaceAction? action, bool jawMissing, bool missThird)
{
    private int step;
    private TimeSpan next;
    private FaceSignals current;
    internal CalibrationSamples Samples { get; } = new(action);

    internal FaceSignals Next(TimeSpan at)
    {
        if (at < next || Samples.Finished) return current;
        var rest = new FaceSignals(10, 8, 7, 5, 4);
        if (action == null)
        {
            // Different channels stabilize at different times.
            current = new(step < 4 ? 10 + step % 2 : null, step < 1 ? null : 8, step < 2 ? null : 7,
                jawMissing || step < 4 ? null : 5, jawMissing || step < 5 ? null : 4);
        }
        else if (step % 2 == 0) current = rest;
        else
        {
            int n = Samples.Count;
            int offset = n == 0 ? -4 : n == 1 ? 4 : 0;
            current = action switch
            {
                FaceAction.LeftEye => rest with { LeftEye = 76 + offset, RightEye = 18 + offset * .75 },
                FaceAction.RightEye => rest with { RightEye = 81 + offset, LeftEye = 16 + offset * .75 },
                FaceAction.Brows => rest with { Brows = 68 + offset, LeftEye = 14 + offset * .5 },
                FaceAction.JawLeft => rest with { JawLeft = 72 + offset },
                _ => rest with { JawRight = 74 + offset }
            };
            if (missThird && step == 5) current = rest;
        }
        return current;
    }

    internal bool Admit(TimeSpan at)
    {
        if (at < next || Samples.Finished) return false;
        Samples.Accept(current);
        step++;
        next = at + TimeSpan.FromMilliseconds(action == null ? 375 : 550);
        return true;
    }
}
