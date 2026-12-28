using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

// Hand-built numbers only. All labels identify entire episodes, including the
// recovery tail. No label or segment boundary is provided to a live algorithm.
internal static class Fixtures
{
    internal static EyeData Eye(double? score=10, double? band=20, double contraction=0, int mask=7)
    {
        TailMotion.Edges Region(int bit) => (mask & bit) == 0 ? default :
            new(-9 + .7 * contraction, 9 - .3 * contraction);
        return new(score, 250, band, mask == 0 ? null : new(Region(1),Region(2),Region(4),mask));
    }

    internal sealed class Scene(int id, List<Mark> labels, double baseL=10, double baseR=10)
    {
        internal readonly List<Sample> Frames = [];
        private long seq, at = T(1000);
        internal void Add(EyeData l, EyeData r, int count=1, long? step=null, long? age=null, int skip=0)
        {
            for (int i=0; i<count; ++i)
            {
                at += step ?? T(20);
                long receive = at + (age ?? T(12));
                Frames.Add(new(seq += 1 + skip, at, receive-1, receive, l, r));
            }
        }
        internal void Rest(int count=10) => Add(Eye(baseL),Eye(baseR),count);
        internal void Episode(string name, Side intent, Action build, bool rest=true)
        {
            int first = Frames.Count;
            build();
            if (rest) Rest();
            labels.Add(new(id,name,intent,Frames[first].Seq,Frames[^1].Seq));
        }
        internal Recording Finish() => new(id,Frames.ToArray());
    }

    internal static (Recording[] Runs, Mark[] Labels) Make()
    {
        List<Mark> labels = [];
        var s = new Scene(1,labels);
        var open = Eye();
        var deep = Eye(70,11,7);
        var follow = Eye(48,17,2);
        var lost = new EyeData(null,null,null,null);
        s.Rest(160);
        s.Episode("still", Side.None, () => s.Rest(30));
        s.Episode("sync", Side.None, () => s.Add(deep,deep,7));
        s.Episode("light-left", Side.Left, () => s.Add(Eye(44),Eye(38),6));
        s.Episode("right-follow", Side.Right, () => s.Add(follow,deep,9));
        s.Episode("left-follow", Side.Left, () => s.Add(deep,follow,9));
        s.Episode("right-again", Side.Right, () => s.Add(follow,deep,10));
        s.Episode("stagger-blink", Side.None, () => { s.Add(follow,deep,3); s.Add(deep,deep,5); });
        s.Episode("asymmetric-reopen", Side.None, () => { s.Add(deep,deep,6); s.Add(open,deep,5); });
        s.Episode("reverse", Side.None, () => { s.Add(deep,follow); s.Add(follow,deep,6); });
        s.Episode("right-no-band", Side.Right, () => s.Add(follow,Eye(70,null,7),8));
        s.Episode("right-no-motion", Side.Right, () => s.Add(follow,Eye(70,11,mask:0),8));
        s.Episode("only-motion-support", Side.Right, () =>
            s.Add(Eye(34,15,2,3),Eye(32,14.2,6,3),6));
        s.Episode("same-without-motion", Side.Right, () =>
            s.Add(Eye(34,15,mask:0),Eye(32,14.2,mask:0),6));
        s.Episode("v5-only", Side.Left, () => s.Add(Eye(34,12,5),Eye(32,17,2),7));
        s.Episode("missing-eye", Side.Right, () => { s.Add(follow,deep); s.Add(lost,deep); s.Add(follow,deep,8); });
        s.Episode("missing-both", Side.None, () => s.Add(lost,lost,4));
        s.Episode("skipped", Side.Right, () => { s.Add(follow,deep); s.Add(follow,deep,skip:1); s.Add(follow,deep,7); });
        s.Episode("late", Side.Right, () =>
        {
            s.Add(follow,deep);
            s.Add(follow,deep,age:T(101));
            s.Add(follow,deep,step:T(110));
            s.Add(follow,deep,5);
        });
        s.Episode("same-start-right", Side.Right, () => s.Add(follow,deep,10));
        s.Episode("same-start-blink", Side.None, () => { s.Add(follow,deep,6); s.Add(deep,deep,4); });
        var offset = new Scene(2,labels,12,30);
        offset.Rest(160);
        offset.Episode("shifted-rest", Side.Right, () => offset.Add(follow,deep,9));
        offset.Episode("held-once", Side.Left, () => offset.Add(deep,open,24));
        var cold = new Scene(3,labels);
        cold.Add(deep,deep,160);
        cold.Episode("unready", Side.Right, () => cold.Add(follow,deep,9),rest:false);
        return ([s.Finish(),offset.Finish(),cold.Finish()],labels.ToArray());
    }
}
