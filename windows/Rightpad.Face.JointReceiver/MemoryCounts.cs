using System.Numerics;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal sealed partial class SimulatedDesk
{
    private int padDown, padUp;
    private static uint Mask(XboxGamepadState p) => (uint)p.Buttons |
        (p.LeftTrigger > 0 ? 1u << 16 : 0) | (p.RightTrigger > 0 ? 1u << 17 : 0);
    private void CountPad(XboxGamepadState before)
    {
        uint a = Mask(before), b = Mask(padState);
        padDown += BitOperations.PopCount(b & ~a);
        padUp += BitOperations.PopCount(a & ~b);
    }

    internal (int Down, int Up) Counts()
    {
        lock (padGate) lock (recorder)
            return (padDown + events.Count(e => e.Down), padUp + events.Count(e => !e.Down));
    }
}
