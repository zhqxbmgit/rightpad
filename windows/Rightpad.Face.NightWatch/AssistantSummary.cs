using System.Globalization;
using Rightpad.Face.NightStudy;

namespace Rightpad.Face.NightWatch;

// Deliberately no general object serializer, free text, dates, frame series,
// identifiers, coordinates or image access. Only called after an explicit click.
internal static class AssistantSummary
{
    internal const string Prefix="NIGHT_SUMMARY_V1 ";
    private static string Number(double? value,int decimals=1)
    {
        if(value==null) return "na";
        if(!double.IsFinite(value.Value) || value<0 || value>uint.MaxValue)
            throw new InvalidDataException("summary range");
        return value.Value.ToString("F"+decimals,CultureInfo.InvariantCulture);
    }

    private static string Segment(StageResult s,int expected)
    {
        if(s.Fps!=expected || s.Rate.FreshFrames<=0 || s.Limit.Paired<0 || s.Limit.Paired>s.Rate.FreshFrames)
            throw new InvalidDataException("summary interval");
        var l=s.Limit;
        string mode=l.Mode switch
        {
            "自动"=>"auto","手动"=>"manual","更改"=>"changed","冲突"=>"conflict",_=>"unknown"
        };
        int frames=s.Rate.FreshFrames;
        string exposure=!Analysis.Enough(s)?"insufficient":l.OverPeriod>0?"overPeriod":
            l.BothHigh*2>frames?"nearHighIso":l.NearPeriod*2>frames?"nearPeriod":
            (l.NearPeriod+frames-s.Exposure.TimeMs.Count)*2>frames?"uncertain":"notMajority";
        var e=s.Eyes;
        string head=$"fps={s.Fps} deliveredHz={Number(s.Rate.Delivery.Hz)} mode={mode} exposure={exposure} "+
            $"ms={Number(s.Exposure.TimeMs.Median,2)} ISO={Number(s.Exposure.Iso.Median,0)} paired={l.Paired}/{frames} "+
            $"nearHighIso={l.BothHigh} over={l.OverPeriod} coveragePct={Number(e.Coverage)}";
        if(!e.Comparable) return head+" eyes=insufficient";
        var m=s.Methods;
        if(e.Count!=m.Count || m.Count<20 || e.Coverage<70 || Math.Max(m.Original.Both,m.C.Both)>m.Count)
            throw new InvalidDataException("summary counts");
        string side=e.Direction switch {-1=>"leftDarker",1=>"rightDarker",_=>"noFixedSide"};
        string availability=m.Original.Both==m.C.Both?"equal":m.Original.Both>m.C.Both?"originalMore":"CMore";
        var left=e.Left!.Value;
        var right=e.Right!.Value;
        return head+$" eyes={side} lightLR={Number(left.Light.Median)}/{Number(right.Light.Median)} "+
            $"contrastLR={Number(left.Contrast)}/{Number(right.Contrast)} availability={availability} "+
            $"original={m.Original.Both}/{m.Count} C={m.C.Both}/{m.Count}";
    }

    internal static string Encode(Results data)=>
        Prefix+Segment(data.Fast,60)+" | "+Segment(data.Middle,50)+" | "+Segment(data.Slow,30);
}
