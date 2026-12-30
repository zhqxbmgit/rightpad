using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal static class KeyMap
{
    // Exact, typed catalog. Never pass VK, scan codes, axes or a HID report over the pipe.
    private static readonly Dictionary<FaceBinding, ModeKey> keys = FaceBinding.All.ToDictionary(k => k, Resolve);
    private static ModeKey Resolve(FaceBinding binding)
    {
        var (kind, id) = binding.Kind switch
        {
            BindingKind.Keyboard => (ModeBindingKind.Keyboard, binding.Key),
            BindingKind.Mouse => (ModeBindingKind.Mouse, binding.Key.ToLowerInvariant()),
            BindingKind.Xbox => (ModeBindingKind.Gamepad, binding.Key switch
                { "L3" => "LS", "R3" => "RS", _ => binding.Key }),
            _ => throw new InvalidDataException()
        };
        return ModeKeys.LeftButtons.Single(k => k.Kind == kind && k.Id == id);
    }

    internal static ModeKey Get(FaceBinding key) => keys.TryGetValue(key, out var mapped)
        ? mapped : throw new InvalidDataException("Unknown face binding");
}
