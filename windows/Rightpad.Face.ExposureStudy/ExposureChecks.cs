#nullable enable
using System;
using System.Collections.Generic;

namespace Rightpad.Face.ExposureStudy;

internal static class ExposureChecks
{
    private static void Require(bool condition, string label)
    {
        if (!condition) throw new InvalidOperationException("Exposure fixture " + label);
    }

    internal static void Run()
    {
        Controls();
        Metadata();
    }

    private static void Controls()
    {
        var reader = new ExposureReader();
        var data = new ControlExposure(true, -6, false, 14, false, 1600, 0);
        Require(reader.TryReadControls(data, 0, out var read) && read == data, "raw and extended disagree");
        var faulty = new FaultyControls();
        foreach (long time in new long[] { -1, 0, 1, 999_999 })
            Require(!reader.TryReadControls(faulty, time, out read) && read == default, "no stale fields");
        Require(faulty.Calls == 0, "skipped control access");
        Require(reader.TryReadControls(faulty, 1_000_000, out read) &&
            read == new ControlExposure(null, -5, true, null, null, 800, null), "independent property errors");
        Require(!reader.TryReadControls(data, 1_000_001, out read) && read == default &&
            !reader.TryReadControls(data, 100, out _), "no retries or clock rollback");
        Require(reader.TryReadControls(new ControlExposure(null, double.NaN, null, double.PositiveInfinity,
            null, 0, double.NegativeInfinity), 2_000_000, out read) && read == default, "non-finite fields");
        Require(reader.TryReadControls(new ControlExposure(null, -4, null, 0, true, uint.MaxValue, -1),
            3_000_000, out read) && read == new ControlExposure(null, -4, null, null, true, null, -1),
            "no inferred duration or iso");
        Require(new ExposureReader().TryReadControls(data, 0, out read) && read == data,
            "no shared poll state");
    }

    private sealed class FaultyControls : IExposureControls
    {
        internal int Calls { get; private set; }
        public bool? RawAuto { get { Calls++; throw new NotSupportedException(); } }
        public double? RawLog2Seconds => -5;
        public bool? Auto => true;
        public double? ExposureMs => throw new ObjectDisposedException("control");
        public bool? IsoAuto => null;
        public uint? Iso => 800;
        public double? Ev => throw new InvalidOperationException();
    }

    private static void Metadata()
    {
        // Independent SDK key literals; the generated payload uses 100 ns units,
        // uint ISO and packed little-endian floats 2.5 and 1.25.
        Guid capture = new("2EBE23A8FAF5444AA6A2EB810880AB5D");
        Guid time = new("16B9AE99CD844063879DA28C7633729E");
        Guid iso = new("E528A68FB2E344FE8B6507BF4B5A13FF");
        Guid gains = new("05802AC90E1D41C7A8C87E7369F84E1E");
        byte[] blob = [0, 0, 32, 64, 0, 0, 160, 63];
        var inner = new Dictionary<Guid, object> { [time] = 166_667UL, [iso] = 1250u, [gains] = blob };
        var outer = new Dictionary<Guid, object> { [capture] = inner };
        FrameExposure Read() => ExposureReader.ReadMetadata(outer);
        var sample=Read();
        Require(sample == new FrameExposure(16.6667, 1250, 2.5, 1.25), "capture units and gain order "+sample);
#if PROJECTION_FIXTURE
        // Exercise the actual CLR projection of WinRT scalars and byte arrays, without a camera.
        inner[time] = Windows.Foundation.PropertyValue.CreateUInt64(166_667UL);
        inner[iso] = Windows.Foundation.PropertyValue.CreateUInt32(1250u);
        inner[gains] = Windows.Foundation.PropertyValue.CreateUInt8Array(blob);
        Require(Read()==sample, "projected properties "+Read()+" "+inner[gains].GetType());
#endif
        Require(ExposureReader.ReadMetadata(inner) == default && ExposureReader.ReadMetadata(null) == default,
            "ignore root values or missing frame");
        inner[time] = 200_000u;
        inner.Remove(iso);
        inner.Remove(gains);
        Require(Read() == new FrameExposure(20, null, null, null), "uint time and no last frame carry");
        inner[time] = 200_000;
        inner[iso] = 1250UL;
        inner[gains] = new byte[16];
        Require(Read() == default, "wrong types or extra header");
        inner[time] = ulong.MaxValue;
        inner[iso] = uint.MaxValue;
        inner[gains] = Array.Empty<byte>();
        Require(Read() == default, "overflow and sentinels");
        inner[time] = 0UL;
        inner[iso] = 0u;
        inner[gains] = new byte[8];
        Require(Read() == default, "zero is unavailable");
        inner[iso] = 640u;
        foreach (float bad in new[] { -1f, 0, float.PositiveInfinity, float.NaN })
        {
            foreach (int offset in new[] { 0, 4 })
            {
                var broken = (byte[])blob.Clone();
                BitConverter.GetBytes(bad).CopyTo(broken, offset);
                inner[gains] = broken;
                Require(Read() == new FrameExposure(null, 640, null, null), "malformed gain pair");
            }
        }
        outer[capture] = new object();
        Require(Read() == default, "bad capture map");
        outer[capture] = new FailingMap(iso);
        Require(Read() == new FrameExposure(null, 800, null, null), "one unavailable key");
        Require(ExposureReader.ReadMetadata(new FailingMap(iso)) == default, "closed frame");
    }

    private sealed class FailingMap(Guid available) : Dictionary<Guid, object>, IReadOnlyDictionary<Guid, object>
    {
        bool IReadOnlyDictionary<Guid, object>.TryGetValue(Guid key, out object value)
        {
            if (key != available) throw new ObjectDisposedException("properties");
            value = 800u;
            return true;
        }
    }
}
