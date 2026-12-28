namespace Rightpad.Face.Binocular;

internal enum Evidence { Reject, Rest, Veto, Left, Right, Missing }
internal readonly record struct Scores(double None, double Left, double Right, double Relax)
{
    internal static Scores FromLogits(ReadOnlySpan<float> logits)
    {
        if (logits.Length != 4) throw new InvalidDataException("Output size");
        foreach (var x in logits)
            if (!float.IsFinite(x)) throw new InvalidDataException("Nonfinite output");
        double max = Math.Max(logits[0], Math.Max(logits[1], logits[2]));
        double n = Math.Exp(logits[0] - max), l = Math.Exp(logits[1] - max), r = Math.Exp(logits[2] - max);
        double total = n + l + r;
        return new(n / total, l / total, r / total, 1 / (1 + Math.Exp(-(double)logits[3])));
    }

    internal Evidence Decide()
    {
        if (!(None is >= 0 and <= 1 && Left is >= 0 and <= 1 && Right is >= 0 and <= 1 &&
            Relax is >= 0 and <= 1 && Math.Abs(None + Left + Right - 1) <= 1e-5))
            throw new InvalidDataException("Invalid scores");
        if (None >= .80 && Relax >= .80) return Evidence.Rest;
        if (None >= .80 && Relax <= .20) return Evidence.Veto;
        if (Relax > .20) return Evidence.Reject;
        if (Left >= .75 && Left - Math.Max(Right, None) >= .55) return Evidence.Left;
        if (Right >= .75 && Right - Math.Max(Left, None) >= .55) return Evidence.Right;
        return Evidence.Reject;
    }
}

internal static class Contract
{
    internal const string Format = "rp-synthetic-v1";
    internal const string Classes = "none,left,right|relaxed";
    internal const string Policy = "rest80-veto20-action75-margin55-rearm2-age100-v1";
    internal const double Tolerance = .0002;
    internal static bool ValidImage(ReadOnlySpan<float> image)
    {
        if (image.Length != EyeCrop.Pair) return false;
        for (int eye = 0; eye < 2; eye++)
        {
            float min = 3, max = -3;
            foreach (float value in image.Slice(eye * EyeCrop.Size, EyeCrop.Size))
            {
                if (!(value is >= -3 and <= 3)) return false;
                min = Math.Min(min, value);
                max = Math.Max(max, value);
            }
            if (max - min < .1f) return false;
        }
        return true;
    }
}
