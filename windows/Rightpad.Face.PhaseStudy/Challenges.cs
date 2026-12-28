using Rightpad.Face.BandStudy;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.MotionStudyNext;

namespace Rightpad.Face.PhaseStudy;

// New scenes vary image motion and synthetic score response separately. No threshold or lamp feedback.
internal sealed class Challenges
{
    private readonly Surfaces surfaces = new(true);
    internal byte[] Raw => surfaces.Raw;

    internal IEnumerable<Test> Cases(bool edge=false)
    {
        foreach (int sign in new[]{1,-1})
        foreach (int brightness in new[]{-2,0,2})
        foreach (int lag in new[]{0,1})
        {
            int on=203+3*brightness, rise=117, hold=193;
            var standard=new Pulse(sign,on,rise,hold,113,9.7,3.0,25);
            string tag=(sign==1?"L":"R")+"_"+brightness+"_"+lag;
            Test SceneFor(string group, Pulse pulse, bool positive=true, Effect fx=Effect.Plain,
                bool dip=false, bool jitter=false, int shift=67, double depth=1.38)
            {
                var id=group+tag;
                var relax=new Pulse(sign,on+pulse.Rise+shift,29,17,37,-depth,0,0);
                var scene=new Scene(id,group,brightness,fx,dip?[pulse,relax]:[pulse],positive);
                double lastL=11, lastR=11;
                Input Draw(int i,int ms)
                {
                    var t=surfaces.Paint(scene,i,ms,false);
                    var l=t.L!.Value;
                    var r=t.R!.Value;
                    double Score(double x, int direction)
                    {
                        double error=jitter ? 2.2*Math.Sin(i*1.17+direction)+1.6*Math.Sin(i*.73-direction) : 0;
                        return Math.Clamp(2*Math.Round((11+82*(1-x/(18.9+.32*direction))+error)/2),0,100);
                    }
                    double a=Score(t.TruthL,1), b=Score(t.TruthR,-1);
                    var input=new Input(new(l.X,l.Y,l.Width),new(r.X,r.Y,r.Width),
                        lag==0 || i==0?a:lastL,lag==0 || i==0?b:lastR);
                    lastL=a; lastR=b;
                    return input;
                }
                return new(id,group,positive?(sign==1?Side.Left:Side.Right):Side.None,
                    on,pulse.Open,pulse.End+pulse.Offset+253,Draw);
            }
            if (edge)
            {
                var action=standard with {Rise=99,Hold=192,Fall=151,Depth=8.2};
                yield return SceneFor("Near",action,dip:true,shift:22,depth:1.24);
                yield return SceneFor("NearJitter",action,dip:true,shift:46,depth:1.61,jitter:true);
                yield return SceneFor("HoldJitter",action,dip:true,shift:93,depth:1.54,jitter:true);
                yield return SceneFor("HoldDeep",action,dip:true,shift:76,depth:2.08);
                yield return SceneFor("Follow",action with {Companion=6.4,Offset=56},jitter:true);
                yield return SceneFor("Gentle",action with {Depth=4.8,Companion=1.7,Fall=177},jitter:true);
                foreach (int skew in new[]{94,169})
                    yield return SceneFor("Blink"+skew,action with
                        {Rise=79,Hold=48,Fall=126,Depth=12.7,Companion=12.1,Offset=skew},false,jitter:true);
                continue;
            }
            yield return SceneFor("Hold",standard);
            yield return SceneFor("Weak",standard with {Depth=5.2,Companion=2.3,Fall=163});
            yield return SceneFor("Slow",standard with {Rise=195,Fall=219});
            yield return SceneFor("Noise",standard,jitter:true);
            yield return SceneFor("Glint",standard,fx:Effect.Glint,jitter:true);
            yield return SceneFor("Dip",standard,dip:true);
            yield return SceneFor("HeavyFollow",standard with {Companion=7.8,Offset=49},jitter:true);
            yield return SceneFor("StrongFollow",standard with {Companion=8.0,Offset=78});
            yield return SceneFor("Short",standard with {Rise=89,Hold=57,Fall=91});
            foreach (int skew in new[]{0,38,74,109,202})
            {
                var blink=standard with {Rise=84,Hold=37,Fall=136,Depth=11.8,Companion=11.5,Offset=skew};
                yield return SceneFor("Blink"+skew,blink,false,jitter:true);
            }
        }
    }
}
