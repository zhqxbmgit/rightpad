// The actual WatchFeed is linked with the capture alias pointed here. Only
// the numeric suffix and fake timing flow through. No device, IPC or pixels.
namespace Fixture.Rightpad.Face.Camera
{
    internal enum JointStage { Packet, Controls, Confirmed }
    internal sealed class JointTrace(int fps)
    {
        public int NightFps=>fps;
        public void Mark(JointStage stage) {}
        public void Fail(JointStage stage,Exception ex) {}
    }

    internal interface IUhdTransport
    {
        bool Joint {get;}
        bool Deferred {get;}
        JointTrace Trace {get;}
        void Metadata(int slot,long number,long at,long source,byte[] packet,byte[]? poll);
    }
}

namespace Fixture.Rightpad.Face.Natural
{
    using Fixture.Rightpad.Face.Camera;
    internal delegate void FrameTelemetry(int slot,long number,long at,long source,
        byte[] packet,byte[]? poll,ReadOnlySpan<byte> raw);
    internal delegate bool Observe(PersonalReading p,UhdSlots slots,ReadOnlySpan<byte> raw);
    internal readonly record struct Site(bool Valid,double X,double Y,double Width);
    internal readonly record struct Eye(Site Site);
    internal readonly record struct PersonalReading(long Number,long Capture,long At)
    {
        public bool Missing=>true;
        public bool NoSites=>true;
        public Eye L=>default;
        public Eye R=>default;
    }
    internal sealed class UhdSlots(int slot,long capture,long ticks)
    {
        internal int HeldSlot(long n,long at,ReadOnlySpan<byte> raw) =>
            n==capture && at==ticks ? slot:throw new InvalidDataException("fixture slot");
    }
    internal sealed class FakePreview
    {
        public long Confirmed {get;private set;}
        public int Angle=>-22;
        public bool Confirm(long at) { Confirmed=at;return true; }
        public long Displayed=>0;
        public bool Take(byte[] buffer)=>false;
        public void Clear() { Confirmed=0; }
    }

    internal sealed class PersonalIngress : IUhdTransport
    {
        private readonly FrameTelemetry send;
        private readonly Observe reply;
        private static readonly byte[] Raster=new byte[3840*2160*4];
        internal FakePreview Preview {get;}=new();
        public JointTrace Trace {get;}
        public bool Joint=>true;
        public bool Deferred=>false;
        internal byte[]? LastPacket,LastPoll;
        internal PersonalIngress(Func<PersonalReading,bool> publish,bool markGaps,bool diagnoseSites,
            Observe observer,FrameTelemetry telemetry,int nightFps)
        {
            send=telemetry;
            reply=observer;
            Trace=new(nightFps);
        }
        public void Metadata(int slot,long number,long at,long source,byte[] packet,byte[]? poll)
        {
            LastPacket=packet;
            LastPoll=poll;
            send(slot,number,at,source,packet,poll,Raster);
        }
        // Feed needs a recent reply before releasing a report. Simulate a
        // single no-face response, so no eye algorithm or model ever runs.
        internal bool NoFace(int slot,long n,long at) => reply(new(1,n,at),new(slot,n,at),Raster);
    }
}
