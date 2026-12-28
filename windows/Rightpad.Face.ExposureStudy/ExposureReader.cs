#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
#if WINRT_BRIDGE
using Windows.Media.Capture.Frames;
using Windows.Media.Devices;
#endif

namespace Rightpad.Face.ExposureStudy;

// Polls are neither atomic nor synchronized with frame exposure. Keep both APIs'
// answers even when they disagree. They must never fill gaps in FrameExposure.
internal readonly record struct ControlExposure(bool? RawAuto, double? RawLog2Seconds,
    bool? Auto, double? ExposureMs, bool? IsoAuto, uint? Iso, double? Ev) : IExposureControls;

internal readonly record struct FrameExposure(double? ExposureMs, uint? Iso,
    double? AnalogGain, double? DigitalGain);

internal interface IExposureControls
{
    bool? RawAuto { get; }
    double? RawLog2Seconds { get; }
    bool? Auto { get; }
    double? ExposureMs { get; }
    bool? IsoAuto { get; }
    uint? Iso { get; }
    double? Ev { get; }
}

internal sealed class ExposureReader
{
    // Windows SDK mfapi.h: MFSampleExtension_CaptureMetadata and the three
    // MF_CAPTURE_METADATA_* attributes. No enumeration of unrelated metadata.
    private static readonly Guid Capture = new("2ebe23a8-faf5-444a-a6a2-eb810880ab5d");
    private static readonly Guid Time = new("16b9ae99-cd84-4063-879d-a28c7633729e");
    private static readonly Guid IsoSpeed = new("e528a68f-b2e3-44fe-8b65-07bf4b5a13ff");
    private static readonly Guid Gains = new("05802ac9-0e1d-41c7-a8c8-7e7369f84e1e");

    private long? lastUs;
    private int polling;

    // One reader per session. True means a poll was attempted. Even a failed
    // poll consumes its slot. No previous fields are returned on any path.
    internal bool TryReadControls(IExposureControls source, long nowUs, out ControlExposure snapshot)
    {
        snapshot = default;
        if (source == null || nowUs < 0 || Interlocked.CompareExchange(ref polling, 1, 0) != 0)
            return false;
        try
        {
            if (lastUs is long last && nowUs - last < 1_000_000) return false;
            lastUs = nowUs;
            snapshot = new ControlExposure(Read(() => source.RawAuto), Finite(Read(() => source.RawLog2Seconds)),
                Read(() => source.Auto), Milliseconds(Read(() => source.ExposureMs)), Read(() => source.IsoAuto),
                ValidIso(Read(() => source.Iso)), Finite(Read(() => source.Ev)));
            return true;
        }
        finally { Volatile.Write(ref polling, 0); }
    }

    private static T? Read<T>(Func<T?> property) where T : struct
    {
        try { return property(); }
        catch (Exception) { return null; } // One unsupported/closed control cannot erase its peers.
    }

    private static double? Finite(double? x) => x is double v && !double.IsNaN(v) && !double.IsInfinity(v) ? v : null;
    // A full second is already far beyond any period studied here. Keep modest
    // overruns visible to the rate checks, but reject impossible values/sentinels.
    private static double? Milliseconds(double? x) => x is > 0 and <= 1000 ? x : null;
    private static uint? ValidIso(uint? x) => x is > 0 and < uint.MaxValue ? x : null;

    internal static FrameExposure ReadMetadata(IReadOnlyDictionary<Guid, object>? properties)
    {
        if (Lookup(properties, Capture) is not IReadOnlyDictionary<Guid, object> metadata) return default;

        // Microsoft Learn specifies UINT64 (100 ns). SDK 26100 mfapi.h also
        // describes UINT32 for this field. Do not coerce signed/floating values.
        ulong ticks = Lookup(metadata, Time) switch { ulong t => t, uint t => t, _ => 0UL };
        double? ms = Milliseconds(ticks / (double)TimeSpan.TicksPerMillisecond);
        uint? iso = Lookup(metadata, IsoSpeed) is uint value ? ValidIso(value) : null;
        // CapturedMetadataISOGains is a pair of little-endian FLOATs. There is
        // no KSCAMERA_METADATA_ITEMHEADER in the projected attribute payload.
        if (BitConverter.IsLittleEndian && Lookup(metadata, Gains) is byte[] { Length: 8 } bytes)
        {
            float analog = BitConverter.ToSingle(bytes, 0);
            float digital = BitConverter.ToSingle(bytes, 4);
            if (analog > 0 && digital > 0 && !float.IsInfinity(analog) && !float.IsInfinity(digital))
                return new FrameExposure(ms, iso, analog, digital);
        }
        return new FrameExposure(ms, iso, null, null);
    }

    private static object? Lookup(IReadOnlyDictionary<Guid, object>? map, Guid key)
    {
        try
        {
            if (map == null || !map.TryGetValue(key, out var item)) return null;
            // The Framework projection unboxes scalar and array values. Direct references
            // to its non-public IPropertyValue projection fail with TypeAccessException.
            return item;
        }
        catch (Exception) { return null; }
    }

#if WINRT_BRIDGE
    // Only reads caller-owned objects while they are valid. Neither retains a
    // frame nor starts a stream. No probing, subscriptions or setters.
    internal static FrameExposure ReadFrame(MediaFrameReference frame)
    {
        try { return ReadMetadata(frame.Properties); }
        catch (Exception) { return default; }
    }

    internal bool TryReadControls(VideoDeviceController controller, long nowUs, out ControlExposure snapshot)
        => TryReadControls(new WinControls(controller), nowUs, out snapshot);

    private sealed class WinControls(VideoDeviceController device) : IExposureControls
    {
        public bool? RawAuto => device.Exposure.TryGetAuto(out bool enabled) ? enabled : null;
        public double? RawLog2Seconds => device.Exposure.TryGetValue(out double raw) ? raw : null;
        public bool? Auto => device.ExposureControl.Supported ? device.ExposureControl.Auto : null;
        public double? ExposureMs => device.ExposureControl.Supported ? device.ExposureControl.Value.TotalMilliseconds : null;
        public bool? IsoAuto => device.IsoSpeedControl.Supported ? device.IsoSpeedControl.Auto : null;
        public uint? Iso => device.IsoSpeedControl.Supported ? device.IsoSpeedControl.Value : null;
        public double? Ev => device.ExposureCompensationControl.Supported ? device.ExposureCompensationControl.Value : null;
    }
#endif
}
