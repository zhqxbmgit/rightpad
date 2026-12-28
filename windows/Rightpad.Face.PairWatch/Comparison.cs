using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.ExposurePair;

internal readonly record struct Settings(bool Auto,bool Face,int EvThirds,uint Floor,uint Ceiling,
    int ShutterTicks,uint Iso,bool ManualIsoFixed)
{
    internal bool Complete=>EvThirds is >=-9 and <=9 && Floor>0 && Ceiling>=Floor &&
        ShutterTicks is >0 and <=166667 && Iso>0 && ManualIsoFixed;

    internal static Settings AutoMode=>new(true,true,0,100,6400,166667,6400,true);
    internal static Settings ManualMode=>AutoMode with {Auto=false};
    internal void Verify(ControlExposure c)
    {
        if((c.Auto??c.RawAuto)!=Auto || c.RawAuto.HasValue && c.RawAuto!=Auto ||
           c.Auto.HasValue && c.Auto!=Auto || !Auto && (c.IsoAuto==true || c.Iso.HasValue && c.Iso!=Iso ||
           c.ExposureMs is double ms && Math.Abs(ms-1000d/60)>.2))
            throw new InvalidDataException("Conflicting device controls");
    }
}

internal sealed record Comparison(Result Auto,Result Manual) : IDisposable
{
    internal bool AutoFirst=>true;
    internal bool Closed {get;private set;}
    internal bool Suitable=>Auto.Quality.Comparable && Manual.Quality.Comparable;
    internal void Verify()
    {
        if(Closed || Auto.Data.Mode!=Manual.Data.Mode || Auto.Profile!=Settings.AutoMode ||
           Manual.Profile!=Settings.ManualMode || Auto.Data.Frame.Polls!=4 || Manual.Data.Frame.Polls!=4)
            throw new InvalidDataException("Pair mismatch");
    }
    public void Dispose() { Closed=true; Auto.Dispose(); Manual.Dispose(); }
}
