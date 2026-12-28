using Rightpad.Face.JointWatch;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.ExposurePair;

namespace Rightpad.Face.PairWatch;

internal sealed class Segment : IDisposable
{
    internal WatchFeed Feed {get;}
    internal int Fps=>60;
    private readonly Settings profile;
    private int polls;
    internal Segment(bool auto,Func<long> clock)
    {
        profile=auto?Settings.AutoMode:Settings.ManualMode;
        Feed=new(clock,60,(_,_)=>{},c=>{profile.Verify(c);polls++;});
    }
    internal Result Finish(long stopped)
    {
        var report=Feed.Finish(stopped);
        if(report.Rate.RequestedFps!=60 || report.Frame.Polls!=4 || polls!=4 ||
            report.Rate.FreshFrames<2 || report.Rate.FreshFrames!=report.Light.Count)
            throw new InvalidDataException("Unconfirmed mode or count");
        return new(profile,report,report.Eyes.Quality.Comparable?Feed.TakePicture():null);
    }
    public void Dispose()=>Feed.Dispose();
}
