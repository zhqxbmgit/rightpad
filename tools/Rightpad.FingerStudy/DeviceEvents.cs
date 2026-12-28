using System.Globalization;
using System.Text.RegularExpressions;

namespace Rightpad.FingerStudy;

internal record TouchDevice(string Path, Screen Screen);

// Only a verified, already connected Xiaomi transport and a single direct
// portrait touch surface. Never reuse a historical IP, transport or event number.
internal static class DeviceInfo
{
    public static int SelectTransport(string devices)
    {
        var candidates = new List<int>();
        foreach (string row in devices.Split('\n'))
        {
            if (!Regex.IsMatch(row, @"^\S+\s+device\s+") ||
                !Regex.IsMatch(row, @"\b(?:device:houji|model:23127PN0C[CG])\b")) continue;
            if (int.TryParse(Regex.Match(row, @"\btransport_id:(\d+)").Groups[1].Value, out int id) && id > 0)
                candidates.Add(id);
        }
        return candidates.Count switch
        {
            1 => candidates[0],
            0 => throw new InvalidDataException("没有找到已连接 ADB 的小米 14。日常触控仍可照常使用。"),
            _ => throw new InvalidDataException("发现多条小米 14 连接，已暂停，避免读错设备。")
        };
    }

    public static bool IsForeground(string activities)
    {
        var top = Regex.Matches(activities, @"(?m)^[ \t]*topResumedActivity\s*[:=][^\r\n]*");
        if (top.Count == 0)
            top = Regex.Matches(activities, @"(?m)^[ \t]*mResumedActivity\s*[:=][^\r\n]*");
        return top.Count > 0 && top.All(m => Regex.IsMatch(m.Value,
            @"\scom\.rightpad\.capture/(?:com\.rightpad\.capture)?\.MainActivity(?:\s|\})"));
    }

    public static TouchDevice FindSurface(string size, string devices)
    {
        var sizes = Regex.Matches(size, @"(?:Physical|Override) size:\s*(\d+)x(\d+)");
        if (sizes.Count == 0) throw new InvalidDataException("读不到小米的屏幕尺寸。");
        int width = int.Parse(sizes[^1].Groups[1].Value, CultureInfo.InvariantCulture);
        int height = int.Parse(sizes[^1].Groups[2].Value, CultureInfo.InvariantCulture);
        var candidates = new List<TouchDevice>();
        foreach (string block in Regex.Split(devices, @"(?m)(?=^\s*add device \d+:)"))
        {
            string path = Regex.Match(block, @"^\s*add device \d+:\s*(/dev/input/event\d+)\s").Groups[1].Value;
            if (path.Length == 0 || !block.Contains("ABS_MT_TRACKING_ID") ||
                !block.Contains("INPUT_PROP_DIRECT") && !block.Contains("synaptics_tcm_touch")) continue;
            Match Range(string axis) => Regex.Match(block,
                @"ABS_MT_POSITION_" + axis + @"\s*:[^\r\n]*?\bmin\s+(-?\d+),\s*max\s+(-?\d+)");
            var x = Range("X");
            var y = Range("Y");
            if (!x.Success || !y.Success) continue;
            int Value(Match m, int i) => int.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
            var screen = new Screen(Value(x, 1), Value(x, 2), Value(y, 1), Value(y, 2), width, height);
            if (screen.Valid) candidates.Add(new(path, screen));
        }
        return candidates.Count == 1 ? candidates[0] :
            throw new InvalidDataException("未能唯一确认小米触摸屏的坐标范围。没有开始采集。");
    }
}

internal sealed class DeviceEvents
{
    private static readonly Regex Line = new(
        @"^\[\s*(\d+)\.(\d{1,6})\]\s+(?:/dev/input/event\d+:\s+)?EV_\w+\s+(\w+)\s+(\S+)",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private int? x, y;
    private long lastUs;
    private bool active, starting, ending, changed;

    // Android type B: axes absent in an update retain their last value. A new
    // tracking id must establish its own coordinates. Commit once per SYN_REPORT.
    public Touch? Read(string line, double arrivalMs)
    {
        if (string.IsNullOrWhiteSpace(line)) return null;
        var m = Line.Match(line);
        if (!m.Success) throw new InvalidDataException("小米触点流格式异常或没有读取权限。");
        string code = m.Groups[3].Value, value = m.Groups[4].Value;
        int Hex() => int.Parse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        switch (code)
        {
            case "SYN_DROPPED":
                throw new InvalidDataException("触摸报告有缺失，请重新测这一项。");
            case "ABS_MT_SLOT" when Hex() != 0:
            case "SYN_MT_REPORT":
                throw new InvalidDataException("检测到其他触点，请只用一根手指。");
            case "ABS_MT_TRACKING_ID":
                if (Hex() == -1)
                {
                    if (starting || ending) throw new InvalidDataException("触点结束顺序异常。");
                    ending = active;
                }
                else
                {
                    if (active || starting || ending) throw new InvalidDataException("检测到重叠的触点。");
                    starting = true;
                    x = y = null;
                }
                break;
            case "ABS_MT_POSITION_X":
                x = Hex();
                changed = true;
                break;
            case "ABS_MT_POSITION_Y":
                y = Hex();
                changed = true;
                break;
            case "SYN_REPORT":
                long us = checked(long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 1_000_000L +
                                  int.Parse(m.Groups[2].Value.PadRight(6, '0'), CultureInfo.InvariantCulture));
                if (us < lastUs) throw new InvalidDataException("触点时间倒退。");
                lastUs = us;
                Touch? sample = null;
                if (starting || active && (ending || changed))
                {
                    if (!x.HasValue || !y.HasValue) throw new InvalidDataException("缺少落指坐标。");
                    sample = new(us, x.Value, y.Value,
                        starting ? ActionKind.Down : ending ? ActionKind.Up : ActionKind.Move, arrivalMs);
                    active = !ending;
                }
                starting = ending = changed = false;
                return sample;
        }
        return null;
    }
}
