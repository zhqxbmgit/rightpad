using Rightpad.Face.ConfirmStudy;

namespace Rightpad.Face.DynamicsStudy;

// A target and a nuisance can have identical early observations. Scene is the shared renderer.
// Only Expectation is used by scoring. The decision function cannot access either object.
internal sealed record Trial(Scene Scene, Movement[] Intervals, string Link="", int Until=-1)
{
    internal static IEnumerable<Trial> Public()
    {
        foreach(var s in Scene.Generate(false)) yield return new(s,s.Moves);
    }

    internal static IEnumerable<Trial> Fresh()
    {
        foreach(int side in new[]{1,-1})
        foreach(int pace in new[]{0,1,2})
        foreach(int light in new[]{0,1})
        {
            int on=246+13*pace+5*light;
            var a=new Movement(side,on,118,187,117,.425,.175,46);
            Trial Single(string name,Movement m,bool negative=false,string link="",int until=-1) =>
                new(new(name,side,pace,light,[m],negative),[m],link,until);
            Trial Split(string name,Movement primary,Movement follower,bool negative=false)
            {
                // Represent the two lids with independent durations and velocities.
                var x=primary with {Follow=0,Offset=0};
                var y=follower with {Side=-side,Follow=0,Offset=0};
                var pair=x.End>y.End?new[]{y,x}:new[]{x,y};
                return new(new(name,side,pace,light,pair,negative),[x]);
            }
            yield return Single("Faint",a with {Depth=.275,Follow=.125,Rise=109,Hold=128});
            yield return Single("Swift",a with {Rise=68,Hold=83,Fall=82,Depth=.525,Offset=11});
            yield return Single("SwiftDeep",a with {Rise=72,Hold=135,Fall=93,Depth=.633,Offset=14});
            yield return Single("Slow",a with {Rise=209,Hold=158,Fall=188,Depth=.385});
            yield return Single("DipEarly",a with {Dip=43});
            yield return Single("DipLate",a with {Dip=112});
            yield return Split("FollowFast",a,a with {On=on+76,Depth=.333,Rise=68,Hold=150});
            yield return Split("FollowSlow",a,a with {On=on+18,Depth=.312,Rise=182,Hold=90});
            yield return Split("FollowStrong",a with {Depth=.547},a with {On=on+39,Depth=.462,Rise=128});
            var plain=a with {Follow=0,Offset=0,Hold=254};
            yield return Single("Solo",plain);
            yield return Single("Alias",plain,true,"Solo",int.MaxValue);
            yield return Single("Prefix",plain with {Offset=248,Follow=plain.Depth},true,"Solo",on+248);
            foreach(int same in new[]{-1,1})
            {
                var b=a with {On=a.End+98,Side=same*side,Rise=97,Hold=130,Depth=.361};
                Movement[] series=[a,b,a with {On=b.End+119,Rise=81,Hold=145}];
                yield return new(new(same==1?"Repeat":"Switch",side,pace,light,series),series);
            }
            foreach(int skew in new[]{5,49,87,136,174})
            {
                var blink=a with {Depth=.58,Hold=62,Rise=86,Fall=109};
                yield return Split("Skew"+skew,blink,blink with {On=on+skew,Depth=.55,Rise=75},true);
            }
            foreach(int delay in new[]{26,103,152})
            {
                var both=a with {Depth=.44,Hold=176,Rise=143,Fall=151};
                yield return Split("SlowBoth"+delay,both,both with {On=on+delay,Rise=114,Depth=.425},true);
            }
            yield return Single("Asymmetric",a with {Depth=.61,Follow=.476,Offset=95,Rise=84,Hold=143},true);
            yield return Single("Quiet",a with {Depth=0,Follow=0},true);
        }
    }

    internal IEnumerable<(int At,int Now,bool Bad)> Schedule(bool fresh)
    {
        if(!fresh)
        {
            foreach(var tick in Scene.Times()) yield return tick;
            yield break;
        }
        for(int t=0,i=0;t<Scene.Limit;i++)
        {
            t+=new[]{17,22,31}[Scene.Pace]+(i*7+Scene.Light)%5-2;
            yield return (t,t+9+(5*i+Scene.Light)%12,false);
        }
    }
}
