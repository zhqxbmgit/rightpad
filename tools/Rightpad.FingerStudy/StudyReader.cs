namespace Rightpad.FingerStudy;

internal static class StudyReader
{
    public static string Why(Exception e) => e switch
    {
        InvalidDataException or FileNotFoundException => e.Message,
        IOException io when io.Message.StartsWith("ADB") || io.Message.StartsWith("小米")
            || io.Message.StartsWith("等待小米") => io.Message,
        _ => "读取或保存遇到问题，已暂停。请检查连接和本机存储空间。"
    };

    public static async Task Watch(IReader input, CancellationToken token)
    {
        while (true)
        {
            await Task.Delay(3500, token);
            await input.CheckForeground(token);
        }
    }
}
