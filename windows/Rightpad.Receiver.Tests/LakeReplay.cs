using System.Numerics;
namespace Rightpad.Receiver.Tests;

internal static class LakeReplay
{
    internal static int Compare(string binary)
    {
        int steps = 0, contacts = 0, err1 = 0, err3 = 0, diff = 0;
        LakeMotion a = new(MotionProfile.ReducedInertia), b = new(MotionProfile.SteadyFollow);
        using var rd = new BinaryReader(File.OpenRead(binary));
        while (rd.BaseStream.Position < rd.BaseStream.Length)
        {
            if (rd.ReadBoolean()) { contacts++; a = new(MotionProfile.ReducedInertia); b = new(MotionProfile.SteadyFollow); }
            Vector2 q = new(rd.ReadSingle(), rd.ReadSingle()); bool held = rd.ReadBoolean();
            var x = a.Step(q, held); var y = b.Step(q, held);
            var ex = (rd.ReadInt32(), rd.ReadInt32()); var ey = (rd.ReadInt32(), rd.ReadInt32());
            if (x != ex && ++err1 <= 3) Console.WriteLine($"01 {steps} {x} {ex}");
            if (y != ey && ++err3 <= 3) Console.WriteLine($"03 {steps} {y} {ey}");
            if (x != y) diff++; steps++;
        }
        Console.WriteLine($"steps={steps} contacts={contacts} err01={err1} err03={err3} different={diff}");
        if (err1 + err3 != 0 || steps != 43410 || diff == 0) return 1;
        return 0;
    }
}
