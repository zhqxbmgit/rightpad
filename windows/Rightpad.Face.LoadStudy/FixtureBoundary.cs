global using System.IO;
global using Guide = Rightpad.Face.LoadStudy.SameFrame;
#if !GAME_PAIR
global using static Rightpad.Face.LoadStudy.Checks;
#endif
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Rightpad.Face.Binocular;
using Rightpad.Face.Manager;
using Rightpad.Face.Demonstration;

#if !GAME_PAIR || TCN_GAME_FIXTURE
// Only the in-memory contracts required by UhdSlots and VideoRotation.
// No capture program, discovery, device adapter or receiver dependency.
namespace Rightpad.Face.Camera
{
    internal interface IUhdTransport { }
    internal enum JointStage { Slot, Source }

    internal sealed class JointTrace(Action<string> report)
    {
        internal void Mark(JointStage stage) { }
        internal void Fail(JointStage stage, Exception _) => report(stage.ToString());
    }

    internal static class Frames
    {
        internal static void Rotate180(Span<byte> data) => MemoryMarshal.Cast<byte,uint>(data).Reverse();
    }
}

#endif

namespace Rightpad.Face.Demonstration
{
    // Bind resource accounting to the verified pipe peer's original safe handle.
    // Never look up a name, enumerate processes, or reopen a recycled PID.
    internal static class LocalWorker
    {
        private static OwnedChild? peer;
        internal static NamedPipeServerStream Server(string name) => Manager.LocalWorker.Server(name);
        internal static bool Matches(NamedPipeServerStream pipe, OwnedChild child)
        {
            if (!Manager.LocalWorker.Matches(pipe,child)) return false;
            return Interlocked.CompareExchange(ref peer,child,null) == null;
        }
        internal static OwnedChild Peer => Volatile.Read(ref peer) ?? throw new InvalidOperationException("No peer");
        internal static void Forget() => Interlocked.Exchange(ref peer,null);
    }
}

namespace Rightpad.Face.LoadStudy
{
    internal sealed class SameFrame
    {
        private readonly EyeAlignment alignment = new();
        private Anchor? first, recent;
        private readonly record struct Anchor(double X, double Y, double Size)
        {
            internal bool Near(Anchor x) => Size > 0 && Size >= .75*x.Size && x.Size >= .75*Size &&
                double.Hypot(X-x.X,Y-x.Y) <= .45*Math.Min(Size,x.Size);
        }

        internal bool Crop(scoped HeldFrame frame, Mesh mesh, Span<float> pair, out Location site)
        {
            if (!alignment.Crop(frame,mesh,Time.Now,pair,out site,out _)) return false;
            var a = site.Right.A;
            var b = site.Left.B;
            var anchor = new Anchor((a.X+b.X)/2,(a.Y+b.Y)/2,double.Hypot(a.X-b.X,a.Y-b.Y));
            if (site.Key != frame.Key || !Contract.ValidImage(pair) ||
                first.HasValue && !anchor.Near(first.Value) || recent.HasValue && !anchor.Near(recent.Value))
            {
                pair.Clear();
                alignment.Reset();
                return false;
            }
            first ??= anchor;
            recent = anchor;
            return true;
        }
        internal void Lost() => alignment.Reset();
        internal void Clear() { Lost(); first = recent = null; }
    }
}
