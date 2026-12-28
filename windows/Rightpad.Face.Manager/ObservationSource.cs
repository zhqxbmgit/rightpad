using System.Buffers.Binary;
using System.Diagnostics;
using Rightpad.Face.Core;
using Rightpad.Face.Stream;

namespace Rightpad.Face.Manager;

// These are developer scenarios. No camera path or file input is accepted.
public enum ObservationCase
{
    Model, Constructed, WrongCapability, WrongBody, WrongProof, WrongTime,
    WrongPicture, Stamp, Miss, Slow, Delayed, InvalidModel, Stall, Abort, StopBusy, SlowClose, Recovery
}
public enum EvidenceSource { Model, Constructed }
public enum SignalQuality { NoFace, Missing, Unreliable, Conflict, Available }

public sealed record ObservationReading(CaptureStamp Frame, EvidenceSource Source, Sight Sight,
    Anchor? Center, FaceSignals Signals, SignalQuality Eyes, SignalQuality Brows, SignalQuality Jaw,
    TimeSpan Completed, TimeSpan Received, TimeSpan Evaluated);

public sealed partial class WorkerRun
{
    // The synthetic adapter has fixed, unmirrored 640 x 480 inputs and no calibration.
    private static readonly SignalProfile ObservationProfile = new(new(1,1,1,640,480,30,new(0,0,1,1)));
    private ObservationReading? reading;

    public ObservationReading? Reading
    {
        get
        {
            lock (gate) return stream.Active && reading != null &&
                Elapsed(Stopwatch.GetTimestamp()) - reading.Frame.Taken < PictureAge ? reading : null;
        }
    }

    internal bool ObservationIsolated
    {
        get
        {
            lock (gate) return ObservationOnly && vectors == null && !stream.Confirmed &&
                stream.Candidate == null && !stream.Held && stream.Changes == 0;
        }
    }

    private void Observe(CaptureStamp frame, SingleFace face, TimeSpan completed, TimeSpan received)
    {
        var f = face.Data;
        bool visible = face.State == Sight.Visible;
        var signals = visible ? ObservationProfile.Convert(f) : default;
        SignalQuality Quality(bool reliable, bool missing, bool available) =>
            !visible ? SignalQuality.NoFace : !reliable ? SignalQuality.Unreliable :
            missing ? SignalQuality.Missing : available ? SignalQuality.Available : SignalQuality.Conflict;
        reading = new(frame, probe!.Observation == ObservationCase.Constructed ?
            EvidenceSource.Constructed : EvidenceSource.Model, face.State, visible ? face.Center : null, signals,
            Quality(f.EyesReliable, f.BlinkLeft == null || f.BlinkRight == null, signals.LeftEye.HasValue),
            Quality(f.BrowsReliable, f.InnerUp == null || f.OuterLeft == null || f.OuterRight == null, signals.Brows.HasValue),
            Quality(f.JawVisible, f.JawLeft == null || f.JawRight == null || f.JawOffset == null, signals.JawLeft.HasValue),
            completed,received,stream.Now);
    }

    // Independent oracle for synthetic.py's moving pattern. The source CRC was
    // already verified at dispatch and inference. Here validate every displayed
    // sample, including both copies of the embedded source ticket, outside gate.
    private static void VerifySyntheticThumbnail(ReadOnlySpan<byte> pixels, long number, long taken)
    {
        Span<byte> ticket = stackalloc byte[24];
        BinaryPrimitives.WriteInt64LittleEndian(ticket,1);
        BinaryPrimitives.WriteInt64LittleEndian(ticket[8..],number);
        BinaryPrimitives.WriteInt64LittleEndian(ticket[16..],taken);
        int x0 = (int)(number * 13 % 450);
        int i = 0;
        for (int y = 0; y < 480; y += 2)
        for (int x = 0; x < 640; x += 2)
        {
            int rgb = 0;
            int offset = y == 0 && x < 8 ? x*3 : y == 2 && x < 16 ? x/2*3 : -1;
            if (offset >= 0)
                rgb = ticket[offset]<<16 | ticket[offset+1]<<8 | ticket[offset+2];
            else if (number % 2 == 0)
            {
                if (y % 16 == 0 && x < 200) rgb = 0xffffff;
                else if (y >= 60 && y < 220 && x >= x0 && x < x0+150) rgb = 0xd27832;
                else if (y >= 290 && y < 410 && x >= 470 && x < 575) rgb = 0x0050f0;
            }
            if (BinaryPrimitives.ReadUInt32LittleEndian(pixels[i..]) != (0xff000000u | (uint)rgb))
                throw new InvalidDataException("Synthetic thumbnail differs from inference source");
            i += 4;
        }
    }
}
