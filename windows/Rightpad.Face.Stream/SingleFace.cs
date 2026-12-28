using System;
using Rightpad.Face.Core;

namespace Rightpad.Face.Stream;

// No identity or mirror bit. All coordinates refer to the unmirrored input.
// The numerical adapter reports absent measurements separately from zero.
public enum Sight { Absent, Visible, BriefCover, Uncertain }
public readonly record struct Anchor(double X, double Y, double Width)
{
    public bool Valid => X is >= 0 and <= 1 && Y is >= 0 and <= 1 && Width is > 0 and <= 1;
}
public readonly record struct Region(double X0, double Y0, double X1, double Y1)
{
    public bool Valid => X0 >= 0 && X0 < X1 && X1 <= 1 && Y0 >= 0 && Y0 < Y1 && Y1 <= 1;
    public bool Contains(Anchor a) => a.X >= X0 && a.X < X1 && a.Y >= Y0 && a.Y < Y1;
}

// Signed jaw displacement relative to upper face, positive towards the user's left.
// Geometry is supporting evidence, not a second independent detector.
public readonly record struct Features(double? BlinkLeft, double? BlinkRight, double? InnerUp,
    double? OuterLeft, double? OuterRight, double? JawLeft, double? JawRight,
    double? JawOffset, bool EyesReliable, bool BrowsReliable, bool JawVisible)
{
    private static bool Unit(double? v) => v is null or >= 0 and <= 1;
    public bool Valid => Unit(BlinkLeft) && Unit(BlinkRight) && Unit(InnerUp) &&
        Unit(OuterLeft) && Unit(OuterRight) && Unit(JawLeft) && Unit(JawRight) &&
        JawOffset is null or >= -1 and <= 1;
}
public readonly record struct SingleFace(Sight State, Anchor Center = default, Features Data = default)
{
    public bool Valid => State switch
    {
        Sight.Visible => Center.Valid && Data.Valid,
        Sight.Absent or Sight.BriefCover or Sight.Uncertain => Center == default && Data == default,
        _ => false
    };
}

public readonly record struct SignalBasis(int Model, int Algorithm, int Source, int Width, int Height,
    int Fps, Region Area)
{
    public bool Valid => Model > 0 && Algorithm > 0 && Source > 0 && Width > 0 && Height > 0 && Fps > 0 && Area.Valid;
}

public readonly record struct Endpoint(SignalBasis Basis, double Level);
public readonly record struct SignalRange(Endpoint? Rest = null, Endpoint? Comfort = null)
{
    internal double? Scale(double? raw, SignalBasis basis)
    {
        if (raw == null) return null;
        double low = Rest is { } r && r.Basis == basis && r.Level is >= 0 and < 100 ? r.Level : 0;
        double high = Comfort is { } h && h.Basis == basis && h.Level > low && h.Level <= 100 ? h.Level : 100;
        return Math.Clamp((raw.Value - low) * 100 / (high - low), 0, 100);
    }
}
public sealed record SignalProfile(SignalBasis Basis, SignalRange Left = default, SignalRange Right = default,
    SignalRange Brows = default, SignalRange JawLeft = default, SignalRange JawRight = default)
{
    // Preserve exact hundredths (e.g. 0.55 * 100 is slightly greater than 55).
    // A nearby distinct reading must not be rounded across a threshold.
    private static double Percent(double value)
    {
        double scaled = value * 100;
        double integer = Math.Round(scaled);
        return value == integer / 100 ? integer : scaled;
    }

    // Provisional numerical probes only. No endpoint fitting or automatic gain.
    public FaceSignals Convert(Features f)
    {
        if (!Basis.Valid || !f.Valid) throw new ArgumentException("Invalid feature or source");
        bool eyes = f.EyesReliable && f.BlinkLeft != null && f.BlinkRight != null;
        double? brows = null, left = null, right = null;
        if (f.BrowsReliable && f.InnerUp is double inner && f.OuterLeft is double l && f.OuterRight is double r &&
            Math.Abs(Percent(l) - Percent(r)) <= 40)
            brows = Percent(Math.Min(Math.Min(l, r), inner));
        if (f.JawVisible && f.JawOffset is double offset && f.JawLeft is double j && f.JawRight is double k)
        {
            // Never interpret equal HIGH scores, mask motion or contradictory evidence as neutral.
            double a = Percent(j), b = Percent(k);
            double delta = a - b;
            bool natural = Math.Max(a,b) <= 15 && Math.Abs(offset) <= .02;
            bool directed = Math.Abs(delta) >= 10 && Math.Abs(offset) > .02 && delta * offset > 0;
            if (natural || directed)
            {
                left = JawLeft.Scale(a, Basis);
                right = JawRight.Scale(b, Basis);
                // Per-side calibration may amplify the weaker side. Never reverse the
                // geometric direction or manufacture motion from a quiet anchor.
                if (natural ? left > 15 || right > 15 : (left - right) * offset <= 0)
                    left = right = null;
                else if (natural)
                    // Retain original measurements in Features. A validated
                    // quiet position has no directional strength at any threshold.
                    left = right = 0;
            }
        }
        return new(Left.Scale(eyes ? Percent(f.BlinkLeft!.Value) : null, Basis),
            Right.Scale(eyes ? Percent(f.BlinkRight!.Value) : null, Basis), Brows.Scale(brows, Basis),
            left, right);
    }
}
