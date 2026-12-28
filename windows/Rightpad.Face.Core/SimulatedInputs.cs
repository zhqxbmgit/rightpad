using System;
using System.Collections.Generic;

namespace Rightpad.Face.Core;

public interface IFaceHolders
{
    int FaceHolders(FaceBinding key);
}

public enum ExamplePhone { Xiaomi, Samsung }

public readonly record struct SimulatedKey(FaceBinding Key, int FaceHolders, bool Xiaomi, bool Samsung)
{
    public bool Down => FaceHolders > 0 || Xiaomi || Samsung;
    public byte TriggerPressure => Down && Key is { Kind: BindingKind.Xbox, Key: "LT" or "RT" }
        ? byte.MaxValue : (byte)0;
}

// Pure in-memory comparison. No phone protocol, real addresses or device state.
public sealed class SimulatedInputs
{
    private readonly HashSet<FaceBinding> xiaomi = new(), samsung = new();

    public void Set(ExamplePhone phone, FaceBinding key, bool held)
    {
        if (!key.Valid) throw new ArgumentException("Unknown simulated key", nameof(key));
        var buttons = phone switch
        {
            ExamplePhone.Xiaomi => xiaomi,
            ExamplePhone.Samsung => samsung,
            _ => throw new ArgumentOutOfRangeException(nameof(phone))
        };
        if (held) buttons.Add(key);
        else buttons.Remove(key);
    }

    public SimulatedKey Read(ExampleSession face, FaceBinding key) => Read((IFaceHolders)face, key);

    public SimulatedKey Read(IFaceHolders face, FaceBinding key) =>
        new(key, face.FaceHolders(key), xiaomi.Contains(key), samsung.Contains(key));
}
