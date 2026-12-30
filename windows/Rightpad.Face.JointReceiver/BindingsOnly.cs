using System.Text.Json;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

// Read a single snapshot from an already saved file. No runtime connection,
// file watcher, backup, migration, default fallback on error, or setting writer.
internal static class BindingsOnly
{
    internal static RuntimeSettings Load(string task)
    {
#if DESK_LIVE
        string path = SettingsFileStore.DefaultPath;
        for (string? part = path; part != null; part = Path.GetDirectoryName(part))
            if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0) throw new IOException("Redirect");
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (input.Length is < 2 or > 1_048_576) throw new InvalidDataException("Size");
        using var json = JsonDocument.Parse(input, new() { MaxDepth=32, AllowDuplicateProperties=false });
#else
        using var json = JsonDocument.Parse("""
            {"leftFaceButton":4,"leftMoveEnabled":false,"leftCustomEnabled":false,
             "leftMoveOutput":0,"leftDoubleTapAction":0,"leftCustomBinding":{},"leftRing":{},
             "modeControl":{"kind":1,"key":"G"},"driving":{}}
            """);
#endif
        var root = json.RootElement;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        T Read<T>(string name) => root.GetProperty(name).Deserialize<T>(options) ?? throw new InvalidDataException();
        var mode = Read<ModeBinding>("modeControl");
        var settings = RuntimeSettings.Default with
        {
            LeftFaceButton = Read<XboxGamepadButtons>("leftFaceButton"),
            LeftMoveEnabled = Read<bool>("leftMoveEnabled"),
            LeftMoveOutput = Read<LeftMoveOutputMode>("leftMoveOutput"),
            LeftCustomEnabled = Read<bool>("leftCustomEnabled"),
            LeftCustomBinding = Read<LeftButtonBinding>("leftCustomBinding"),
            LeftRing = Read<LeftRingSettings>("leftRing"),
            LeftDoubleTapAction = Read<LeftDoubleTapAction>("leftDoubleTapAction"),
            Driving = Read<DrivingSettings>("driving"),
            ModeControl = mode.Purpose == ModePurpose.Climb ? mode with { Purpose = ModePurpose.SingleBinding } : mode
        };
        if (!settings.IsProductValid || settings.LeftCustomEnabled && settings.LeftCustomBinding.Selected == null)
            throw new InvalidDataException("Invalid phone bindings");
        return settings;
    }
}
