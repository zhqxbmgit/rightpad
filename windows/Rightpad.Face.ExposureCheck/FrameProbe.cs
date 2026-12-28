#nullable enable
using System;
using System.Collections.Generic;
using Rightpad.Face.ExposureStudy;
using Bag = System.Collections.Generic.IReadOnlyDictionary<System.Guid,object>;

namespace Rightpad.Face.ExposureCheck;

internal enum CaptureState { Available, NoProperties, PropertiesError, Missing, Error, WrongType }
internal enum FieldState { Blocked, Missing, Error, WrongType, Invalid, UInt32, UInt64 }
internal readonly record struct Reading(CaptureState Capture,FieldState Time,FieldState Iso,FrameExposure Frame);

// Only the two requested fields cross the boundary. Read each original property
// once, classify failures, and let the existing parser validate the two scalars.
// A probe belongs to one synchronous producer. Neither source map is retained.
internal sealed class FrameProbe
{
    internal static readonly Guid Capture=new("2ebe23a8-faf5-444a-a6a2-eb810880ab5d");
    internal static readonly Guid Time=new("16b9ae99-cd84-4063-879d-a28c7633729e");
    internal static readonly Guid Iso=new("e528a68f-b2e3-44fe-8b65-07bf4b5a13ff");
    private readonly Dictionary<Guid,object> scalars=new(2);
    private readonly Dictionary<Guid,object> envelope;

    internal FrameProbe() => envelope=new() { [Capture]=scalars };

    private FieldState Copy(Bag bag,Guid key)
    {
        object value;
        try { if(!bag.TryGetValue(key,out value!)) return FieldState.Missing; }
        catch(Exception) { return FieldState.Error; }
        var state=value switch
        {
            uint=>FieldState.UInt32,
            ulong when key==Time=>FieldState.UInt64,
            _=>FieldState.WrongType
        };
        if(state!=FieldState.WrongType) scalars.Add(key,value);
        return state;
    }

    internal Reading Read(Func<Bag?> getProperties)
    {
        static Reading Block(CaptureState status)=>new(status,FieldState.Blocked,FieldState.Blocked,default);
        Bag? properties;
        try { properties=getProperties(); }
        catch(Exception) { return Block(CaptureState.PropertiesError); }
        if(properties==null) return Block(CaptureState.NoProperties);
        object entry;
        try { if(!properties.TryGetValue(Capture,out entry!)) return Block(CaptureState.Missing); }
        catch(Exception) { return Block(CaptureState.Error); }
        if(entry is not Bag bag) return Block(CaptureState.WrongType);
        try
        {
            var time=Copy(bag,Time);
            var iso=Copy(bag,Iso);
            var frame=ExposureReader.ReadMetadata(envelope);
            if(!frame.ExposureMs.HasValue && scalars.ContainsKey(Time)) time=FieldState.Invalid;
            if(!frame.Iso.HasValue && scalars.ContainsKey(Iso)) iso=FieldState.Invalid;
            return new(CaptureState.Available,time,iso,frame);
        }
        finally { scalars.Clear(); }
    }
}
