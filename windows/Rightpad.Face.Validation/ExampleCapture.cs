using System;
using System.Windows;
using Rightpad.Face.Core;

namespace Rightpad.Face.Validation;

internal enum CaptureOutcome { Success, Rollback, Disconnected }

internal static class ExampleDevices
{
    // Local fixtures. Neither "default" nor refresh ever consults an OS device.
    internal static int Resolved(int id) => id == 0 ? 1 : id;
    internal static string Device(int id) => id == 0 ? "Windows 默认摄像头" : $"示例相机 {id:00}";
    internal static string Format(CaptureRequest c) => $"{c.Width} × {c.Height}  ·  {c.Fps} FPS";
    internal static CaptureRequest[] Formats(int id) =>
    [
        new(id,640,480,30), new(id,640,480,60), new(id,1280,720,30),
        new(id,1280,720,60), new(id,1920,1080,30), new(id,1920,1080,60)
    ];
    internal static bool Supports(CaptureRequest c) => c.Device is >= 0 and <= 2 &&
        (c.Width,c.Height) is (640,480) or (1280,720) or (1920,1080) && c.Fps is 30 or 60;

    internal static ExampleObservation Observe(ExampleFrame frame, CaptureRequest source,
        CaptureArea? area, FaceSignals signals, bool bystander)
    {
        bool Contains(double x, double y) => area == null ||
            (x * source.Width >= area.Left && x * source.Width < area.Right &&
             y * source.Height >= area.Top && y * source.Height < area.Bottom);
        bool target = Contains(.5,.5);
        int inside = (target ? 1 : 0) + (bystander && Contains(.09,.5) ? 1 : 0);
        return new(frame, frame.CapturedAt, bystander ? 2 : 1, inside, target ? 1 : inside > 0 ? 2 : 0,
            target, target ? signals : default);
    }
}

// Source coordinates are pixel edges. Transform exactly once, including for a
// mirrored rectangle whose visual upper-left is its source upper-right.
internal readonly record struct FrameMap(CaptureRequest Source, Size View, bool Mirror)
{
    private double Scale => Math.Min(View.Width / Source.Width, View.Height / Source.Height);
    internal Rect Image => new((View.Width - Source.Width * Scale) / 2, (View.Height - Source.Height * Scale) / 2,
        Source.Width * Scale, Source.Height * Scale);
    internal Point Display(Point source) => new(Image.Left + (Mirror ? Source.Width - source.X : source.X) * Scale,
        Image.Top + source.Y * Scale);
    internal Point? Original(Point cursor)
    {
        if (Scale <= 0 || !Image.Contains(cursor)) return null;
        int x = Math.Clamp((int)Math.Round((cursor.X - Image.Left) / Scale), 0, Source.Width);
        int y = Math.Clamp((int)Math.Round((cursor.Y - Image.Top) / Scale), 0, Source.Height);
        return new Point(Mirror ? Source.Width - x : x, y);
    }
}

internal sealed class RegionDraft(CaptureRequest source)
{
    internal CaptureArea Full => new(0, 0, source.Width, source.Height);
    internal CaptureArea? Box { get; private set; }
    internal Point? Corner { get; private set; }
    internal string? Error { get; private set; }
    internal void Reset(CaptureArea? box = null)
    {
        Box = box;
        Error = null;
        Corner = null;
    }
    internal void Suggest()
    {
        int half = source.Height / 3;
        Reset(new(source.Width / 2 - half, source.Height / 12, source.Width / 2 + half, source.Height * 11 / 12));
    }
    internal void Pick(FrameMap map, Point click)
    {
        if (Box != null || source != map.Source) return;
        if (map.Original(click) is not { } point) { Error = "请点在画面内，避开留边。"; return; }
        Error = null;
        if (Corner is not { } start)
        {
            if (point.Y >= source.Height || (map.Mirror ? point.X <= 0 : point.X >= source.Width))
            { Error = "请在画面内留出右下角的位置。"; return; }
            Corner = point;
            return;
        }
        if (point.X == start.X || point.Y == start.Y) { Error = "区域不能为空，请重新点右下角。"; return; }
        if (point.Y < start.Y || (map.Mirror ? point.X > start.X : point.X < start.X))
        { Error = "方向反了，请点第一个点的右下方。"; return; }
        Reset(new((int)Math.Min(point.X,start.X), (int)start.Y, (int)Math.Max(point.X,start.X), (int)point.Y));
    }

    internal CaptureArea Adjusted(int dx, int dy, int width, int height, bool mirror)
    {
        var b = Box ?? Full;
        int x = Math.Clamp(mirror ? -dx : dx, -b.Left, source.Width - b.Right);
        int y = Math.Clamp(dy, -b.Top, source.Height - b.Bottom);
        int dw = Math.Clamp(width, -(b.Right - b.Left - 1) / 2, Math.Min(b.Left,source.Width - b.Right));
        int dh = Math.Clamp(height, -(b.Bottom - b.Top - 1) / 2, Math.Min(b.Top,source.Height - b.Bottom));
        return new(b.Left + x - dw, b.Top + y - dh, b.Right + x + dw, b.Bottom + y + dh);
    }
}

// A consumer has no queue. Observations rejected by the cap are consumed,
// so delayed work can never replay an old frame or accumulate catch-up credit.
internal sealed class LatestFrame
{
    private long seen = -1;
    private TimeSpan? last;
    internal TimeSpan? Last => last;
    internal long Limited { get; private set; }
    internal long Skipped { get; private set; }
    internal bool Take(long sequence, TimeSpan now, int? rate)
    {
        if (sequence <= seen || now < last) return false;
        if (seen >= 0) Skipped += sequence - seen - 1;
        seen = sequence;
        if (last is { } previous && rate is int fps && (now - previous).Ticks * fps < TimeSpan.TicksPerSecond)
        {
            Limited++;
            return false;
        }
        last = now;
        return true;
    }
}
