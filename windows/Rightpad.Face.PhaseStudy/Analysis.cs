using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.PhaseStudy;

// A delayed blink can keep exactly the same lamp trace as a single-eye hold,
// even after the synthetic inputs diverge. Check both inputs and outputs.
internal readonly record struct Step(int At, int Now, Output Original, Output Fixed, bool Fallback,
    double ScoreL, double ScoreR, double? HeightL, double? HeightR);

internal static class Analysis
{
    internal const string Header =
        "id,group,expected,source,rule,on,open,focus,usable,reports,first,capture,start,stop,hit,clean,wrong,early,late,shortHold,longHold,delay,release,captureLate";
    internal const string Trace =
        "id,ms,now,source,fallback,usable,Base,Score,Return,Both,falling,widening,catching,Onset,Guarded,strong";

    internal static void Write(Test test, List<Step> data, StreamWriter events, StreamWriter frames)
    {
        foreach (bool original in new[]{true,false})
        {
            Output Get(Step s) => original ? s.Original : s.Fixed;
            string source=original?"Original":"Fixed";
            var focus=data.Where(s=>test.Open==0 || s.At>=test.On && s.At<test.Open).ToArray();
            int usable=focus.Count(s=>Get(s).Usable);
            foreach (var s in data)
            {
                var x=Get(s);
                frames.WriteLine($"{test.Id},{s.At},{s.Now},{source},{s.Fallback},{x.Usable},{x.Base},{x.Score},{x.Return},{x.Both},{x.Falling},{x.Widening},{x.Catching},{x.Onset},{x.Guarded},{x.Strong}");
            }
            foreach (Rule rule in Enum.GetValues<Rule>())
            {
                var eventsSeen=new List<(Side Eye,int Capture,int Start,int Stop)>();
                int start=0, capture=0;
                Side last=Side.None, raw=Side.None;
                foreach (var s in data)
                {
                    var x=Get(s);
                    var lit=x.Get(rule);
                    if ((x.Guarded!=Side.None && x.Guarded!=x.Onset) ||
                        (x.Return!=Side.None && x.Return!=x.Guarded) ||
                        (raw==x.Base && last!=Side.None && rule==Rule.Onset && lit==Side.None))
                        throw new InvalidDataException("inconsistent hold");
                    if (lit!=Side.None && (lit!=x.Base || !x.Usable || (last==Side.None && raw==x.Base)))
                        throw new InvalidDataException("introduced or resumed event");
                    raw=x.Base;
                    if (last==lit) continue;
                    if (last!=Side.None) eventsSeen.Add((last,capture,start,s.Now));
                    last=lit;
                    start=s.Now;
                    capture=s.At;
                }
                if (last!=Side.None) throw new InvalidDataException("truncated "+test.Id);
                var first=eventsSeen.FirstOrDefault();
                bool positive=test.Expected!=Side.None;
                bool hit=positive && first.Eye==test.Expected && first.Start>=test.On && first.Start<test.Open;
                bool clean=hit && eventsSeen.Count==1 && first.Stop>=test.Open && first.Stop<=test.Open+50;
                bool wrong=eventsSeen.Any(x=>x.Eye!=test.Expected);
                bool early=eventsSeen.Any(x=>x.Start<test.On);
                bool late=eventsSeen.Any(x=>test.Open>0 && x.Start>=test.Open);
                bool captureLate=eventsSeen.Any(x=>test.Open>0 && x.Capture>=test.Open);
                events.WriteLine(string.Join(",",test.Id,test.Group,test.Expected,source,rule,test.On,test.Open,
                    focus.Length,usable,eventsSeen.Count,first.Eye,first.Capture,first.Start,first.Stop,hit?1:0,
                    clean?1:0,wrong?1:0,early?1:0,late?1:0,hit&&first.Stop<test.Open?1:0,
                    hit&&first.Stop>test.Open+50?1:0,hit?(first.Start-test.On).ToString():"",
                    hit?(first.Stop-test.Open).ToString():"",captureLate?1:0));
            }
        }
    }
}
