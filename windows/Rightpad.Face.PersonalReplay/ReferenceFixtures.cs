using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Fixtures;

namespace Rightpad.Face.Natural;

internal sealed record ReferenceCase(int Id, Observation[] Input, Mark[] Labels);

internal static class ReferenceFixtures
{
    // Small synthetic grey strips in memory only. This does not exercise
    // camera exposure, model localisation or the native 4K pixel extractor.
    private static Patch Strip(int light, int contrast, bool blur)
    {
        Span<byte> row=stackalloc byte[32];
        double sum=0;
        int min=255,max=0,sharp=0;
        for (int i=0;i<row.Length;i++)
        {
            double sign=blur ? Math.Clamp((i-15.5)/10,-1,1) : i<16 ? -1 : 1;
            int value=row[i]=(byte)Math.Clamp(Math.Round(light+sign*contrast/2),0,255);
            sum+=value;
            min=Math.Min(min,value);
            max=Math.Max(max,value);
            if (i>0) sharp=Math.Max(sharp,Math.Abs(value-row[i-1]));
        }
        return new(sum/row.Length,max-min,sharp);
    }

    internal static View Pose(double degrees=22, double width=250, double x=1920,
        int light=120, int contrast=60, bool blur=false, int track=1, double gaze=0, int split=0)
    {
        double t=degrees*Math.PI/180, dx=width*1.2*Math.Cos(t),dy=width*1.2*Math.Sin(t);
        return new(track,new(x+dx,1080+dy,width),new(x-dx,1080-dy,width),
            Strip(light,contrast,blur),Strip(light+split,contrast,blur),gaze);
    }

    // Project a band perpendicular to the eye axis and measure it back in
    // units of this eye's width, allowing the same pattern at different scales.
    private static EyeData Project(EyeData eye, View v, double width)
    {
        if (eye.BandPct is not {} pct) return eye with { WidthPx=width };
        double t=v.Angle*Math.PI/180;
        double dx=-Math.Sin(t)*width*pct/100,dy=Math.Cos(t)*width*pct/100;
        double distance=Math.Sqrt(dx*dx+dy*dy);
        return eye with { WidthPx=width, BandPct=Math.Round(100*distance/width,8) };
    }

    private sealed class Scene(int id)
    {
        private readonly List<Observation> input=[];
        private readonly List<Mark> marks=[];
        private long at=Clock.T(1000),seq;
        internal View Cam=Pose();
        internal EyeData L=Eye(12), R=Eye(25);
        internal void Add(int count, EyeData? left=null, EyeData? right=null, int dt=20, int age=10, int skip=0)
        {
            var l=Project(left??L,Cam,Cam.L.Width);
            var r=Project(right??R,Cam,Cam.R.Width);
            seq+=skip;
            for(int i=0;i<count;++i)
            {
                at+=Clock.T(dt);
                long delivered=at+Clock.T(age);
                input.Add(new(new(++seq,at,delivered-1,delivered,l,r),Cam));
            }
        }
        internal void Part(string name, Action build, Side expected=Side.None)
        {
            int first=input.Count;
            build();
            marks.Add(new(id,name,expected,input[first].Frame.Seq,input[^1].Frame.Seq));
        }
        internal ReferenceCase Finish() => new(id,input.ToArray(),marks.ToArray());
    }

    internal static ReferenceCase[] Make()
    {
        var deep=Eye(70,11,7);
        var follow=Eye(37,17,2);
        var mild=Eye(35,14,5);
        var companion=Eye(26,17,2);
        var s=new Scene(1);
        s.Part("open",()=>s.Add(175));
        s.Part("before-drift",()=>{s.Add(9,companion,mild);s.Add(15);},Side.Right);
        s.Part("drift",()=>{
            for(int i=1;i<=8;i++) { s.R=Eye(25-i); s.Add(64); }
            s.Add(65);
        });
        s.Part("right-after",()=>{s.Add(9,companion,mild);s.Add(15);},Side.Right);
        s.Part("same-start",()=>{s.Add(6,companion,mild);s.Add(5,deep,deep);s.Add(15);});
        s.Part("sync",()=>{s.Add(8,deep,deep);s.Add(5,deep);s.Add(12);});
        s.Part("left-follow",()=>{s.Add(9,deep,follow);s.Add(15);},Side.Left);
        s.Part("right-follow",()=>{s.Add(9,follow,deep);s.Add(15);},Side.Right);
        s.Part("weaker",()=>{s.Add(12,Eye(24,17),Eye(30,14));s.Add(15);},Side.Right);
        s.Part("limit",()=>s.Add(200,Eye(9,23),Eye(14,23)));

        var h=new Scene(2);
        h.Part("initial",()=>h.Add(175));
        h.Part("held-light",()=>{
            h.Add(10,companion,Eye(38,14,5)); // enough narrowing but below V5's score rise
            h.Cam=Pose(light:170);
            h.Add(201,companion,Eye(38,14,5));
        },Side.Right);
        h.Part("relax-light",()=>h.Add(175));
        h.Part("again",()=>{h.Add(10,follow,deep);h.Add(20);},Side.Right);
        h.Part("reported-hold",()=>{
            h.Add(12,follow,deep);
            h.Cam=Pose(light:100);
            h.Add(185,follow,deep);
        },Side.Right);
        h.Part("after-hold",()=>h.Add(175));
        h.Part("subtle-light",()=>{
            h.Cam=Pose(light:155);
            h.Add(200,right:Eye(27,19.5,.5));
        });
        h.Part("after-subtle",()=>h.Add(180));

        var p=new Scene(3);
        p.Part("setup",()=>p.Add(175));
        void Move(string name, View view)
        {
            p.Part(name,()=>{
                p.Add(4,follow,deep);
                p.Cam=view;
                p.Add(6,follow,deep);
            });
            p.Part("recover-"+name,()=>p.Add(175));
        }
        Move("axis",Pose(32));
        Move("scale",Pose(32,190));
        Move("position",Pose(32,190,2120));
        Move("light",Pose(32,190,2120,160));
        p.Part("after-moves",()=>{p.Add(12,follow,deep);p.Add(15);},Side.Right);
        p.Part("slight",()=>{
            for(int i=0;i<120;i++)
            {
                p.Cam=Pose(32+Math.Sin(i*.1),190+i*.04,2120+i*.05,160+i%3);
                p.Add(1);
            }
        });
        p.Part("slow-shift",()=>{
            for(int i=1;i<=130;i++) { p.Cam=Pose(32+i*.07,190,2120,160);p.Add(1); }
            p.Add(180);
        });

        var q=new Scene(4);
        q.Part("setup-q",()=>q.Add(175));
        void Disturb(string name,View view)
        {
            q.Part(name,()=>{
                q.Add(4,follow,deep);
                q.Cam=view;
                q.Add(12,follow,deep);
                q.Cam=Pose();
                q.Add(4,follow,deep);
            });
            q.Part("recover-"+name,()=>q.Add(175));
        }
        Disturb("dark",Pose(light:18));
        Disturb("glare",Pose(light:240));
        Disturb("uneven",Pose(split:60));
        Disturb("low-contrast",Pose(contrast:8));
        Disturb("blur",Pose(blur:true));
        Disturb("crop",Pose(x:350));
        Disturb("look-down",Pose(gaze:.3));
        Disturb("lost",Pose(track:0));
        q.Part("switch",()=>{
            q.Add(4,follow,deep);
            q.Cam=Pose(track:2);
            q.Add(190,deep,deep);
        });
        q.Part("new-rest",()=>q.Add(180,Eye(25),Eye(10)));

        var b=new Scene(5);
        b.Part("setup-b",()=>b.Add(175));
        void Break(string name, Action cut)
        {
            b.Part(name,()=>{b.Add(4,follow,deep);cut();b.Add(9,follow,deep);});
            b.Part("recover-"+name,()=>b.Add(175));
        }
        Break("skip",()=>b.Add(1,follow,deep,skip:1));
        Break("gap",()=>b.Add(1,follow,deep,dt:51));
        Break("late",()=>{b.Add(1,follow,deep,age:100);b.Add(1,follow,deep,dt:101);});
        Break("no-band",()=>b.Add(1,follow,Eye(70,null)));
        Break("no-score",()=>b.Add(1,Eye(null),deep));
        b.Part("no-flow",()=>b.Add(180,Eye(11,mask:0),Eye(21,mask:0)));
        b.Part("strong-only",()=>{b.Add(10,follow,Eye(70,11,mask:0));b.Add(15);},Side.Right);
        b.Part("long-interval",()=>{b.Add(5,follow,deep,dt:50);b.Add(12);},Side.Right);

        var n=new Scene(6);
        n.Part("closed-start",()=>n.Add(200,deep,deep));
        n.Part("mismatch",()=>n.Add(200,Eye(10),Eye(30,16)));
        n.Part("noise",()=>{for(int i=0;i<165;i++) n.Add(1,Eye(i%2==0?11:18));});
        n.Part("slope",()=>{n.Add(75,Eye(12));n.Add(82,Eye(15));});
        n.Part("start-over",()=>n.Add(190));
        n.Part("gradual-close",()=>{
            for(int i=1;i<=8;i++) n.Add(65,Eye(12+i,20-.4*i),Eye(25+i*1.2,20-.55*i));
        });
        n.Part("recovery-motion",()=>{for(int i=0;i<105;i++) n.Add(1,right:Eye(23,20,i%7));});
        n.Part("fresh-quiet",()=>n.Add(120,right:Eye(23)));

        var a=new Scene(7);
        a.Part("small-moves",()=>{
            for(int i=0;i<220;i++)
            {
                a.Cam=Pose(22+Math.Sin(i*.05),230+i*.03,1920+Math.Cos(i*.12)*5,120+i%4);
                a.Add(1,Eye(12+i%3*.3),Eye(25-i%2*.4),dt:new[]{16,33,20,17}[i%4]);
            }
        });
        a.Part("jitter-right",()=>{a.Add(8,follow,deep,dt:17);a.Add(10);},Side.Right);
        a.Part("jitter-left",()=>{a.Add(6,deep,follow,dt:33);a.Add(10);},Side.Left);
        a.Part("short",()=>{a.Add(5,follow,deep);a.Add(10);});
        a.Part("band-budget",()=>{a.Add(700,Eye(12,23),Eye(25,23));});
        a.Part("band-sensitive",()=>{a.Add(10,Eye(20,20),Eye(47,17.5));a.Add(12);},Side.Right);
        a.Part("band-impostor",()=>{a.Add(10,Eye(20,20),Eye(47,17.5));a.Add(12);});

        var c=new Scene(8);
        c.Part("cold-ambiguous",()=>c.Add(180,Eye(19,19),Eye(27,18)));
        c.Part("view-change",()=>{c.Cam=Pose(34);c.Add(5);});
        c.Part("soft-held",()=>c.Add(200,Eye(19,19),Eye(27,16)));
        c.Part("stable-after",()=>c.Add(175));
        var g=new Scene(9);
        g.Part("ready-idle",()=>g.Add(185));
        void Hole() => g.Add(1,right:Eye(25,null));
        g.Part("periodic-loss",()=>{
            for(int i=0;i<6;i++) { Hole(); g.Add(49); }
        });
        g.Part("after-loss",()=>{g.Add(9,follow,deep);g.Add(40);},Side.Right);
        g.Part("hold-on-return",()=>{Hole();g.Add(186,follow,deep);});
        g.Part("settle",()=>g.Add(180));
        g.Part("two-missing",()=>{Hole();Hole();g.Add(180);});
        g.Part("move-on-return",()=>{Hole();g.Cam=Pose(35);g.Add(180);});
        g.Part("switch-on-return",()=>{Hole();g.Cam=Pose(35,track:2);g.Add(180);});
        return [s.Finish(),h.Finish(),p.Finish(),q.Finish(),b.Finish(),n.Finish(),a.Finish(),c.Finish(),g.Finish()];
    }
}
