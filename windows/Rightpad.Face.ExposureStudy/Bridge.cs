// Shared by the standalone fixture and a separately compiled inbox WinRT projection.
// The latter only inspects objects borrowed from an existing session. No device discovery,
// MediaCapture activation, format request, bitmap ownership or setting writes.
using System;
using System.IO;
#if WINRT_BRIDGE
using Windows.Media.Capture.Frames;
using Windows.Media.Devices;
namespace System.Runtime.CompilerServices { internal static class IsExternalInit { } }
#endif

namespace Rightpad.Face.ExposureStudy
{
    internal readonly record struct StreamMode(int Width, int Height, uint Numerator, uint Denominator,
        string Subtype);
    internal readonly record struct FrameInfo(StreamMode Mode, long? SourceTicks, FrameExposure Metadata)
    {
        internal static FrameInfo From(StreamMode source, StreamMode delivered, long? sourceTicks, FrameExposure metadata)
        {
            // The reader can convert NV12 or MJPG to BGRA8. Keep the source's
            // actual subtype and rate fraction while verifying delivered timing.
            if (source.Width <= 0 || source.Height <= 0 ||
                source.Width != delivered.Width || source.Height != delivered.Height ||
                string.IsNullOrWhiteSpace(source.Subtype) || string.IsNullOrWhiteSpace(delivered.Subtype) ||
                source.Numerator == 0 || source.Denominator == 0 ||
                delivered.Numerator == 0 || delivered.Denominator == 0 ||
                (ulong)source.Numerator * delivered.Denominator != (ulong)delivered.Numerator * source.Denominator)
                throw new InvalidDataException("invalid source or delivered frame format");
            return new FrameInfo(source, sourceTicks, metadata);
        }
    }

#if WINRT_BRIDGE
    internal static class BorrowedFrame
    {
        internal static StreamMode Describe(MediaFrameFormat format)
        {
            if (format == null) throw new InvalidDataException("missing media format");
            var rate = format.FrameRate;
            var video = format.VideoFormat;
            if (rate == null || video == null || video.Width > int.MaxValue || video.Height > int.MaxValue)
                throw new InvalidDataException("missing or invalid video format");
            return new StreamMode((int)video.Width, (int)video.Height,
                rate.Numerator, rate.Denominator, format.Subtype);
        }

        internal static FrameInfo Inspect(MediaFrameSource source, MediaFrameReference frame)
        {
            return FrameInfo.From(Describe(source.CurrentFormat), Describe(frame.Format),
                frame.SystemRelativeTime?.Ticks, ExposureReader.ReadFrame(frame));
        }
    }
#endif
}
