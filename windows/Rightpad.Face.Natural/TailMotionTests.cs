using System.Diagnostics;
using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.TailMotion;

namespace Rightpad.Face.Natural;

// Generated contours only. No images are loaded, saved or handed to a model.
internal static class TailMotionTests
{
    private static void Require(bool ok,string name)
    {
        if(!ok) throw new InvalidDataException("motion: "+name);
    }

    // Inputs are percent of eye width, independent of position, scale and roll.
    private readonly record struct Pose(double Close=0,double Inner=0,double Outer=0,
        double UpperShare=.65,double Gaze=0,double Shift=0,bool Glint=false);

    private static void Paint(byte[] raw,Site eye,bool left,Pose p,double dx,double dy,int skin)
    {
        int cx=(int)eye.X,cy=(int)eye.Y;
        for(int y=cy-175;y<=cy+175;y++)
        for(int x=cx-175;x<=cx+175;x++)
        {
            double u=((x-eye.X)*dx+(y-eye.Y)*dy)/eye.Width;
            double v=((y-eye.Y)*dx-(x-eye.X)*dy)/eye.Width-p.Shift/100;
            double nasal=left ? -u : u;
            double local=(nasal>0 ? p.Inner : p.Outer)*Math.Clamp((Math.Abs(u)-.10)/.08,0,1);
            double curve=Math.Max(0,1-4*u*u);
            double amount=(p.Close+local)/100;
            double top=(-.088+p.UpperShare*amount)*curve;
            double bottom=(.067-(1-p.UpperShare)*amount)*curve;
            double value=skin*(1+.14*v);
            if(Math.Abs(u)<.5)
            {
                if(v>top && v<bottom)
                    value=(u-p.Gaze)*(u-p.Gaze)+v*v<.026 ? skin*.36 : skin*1.38;
                if(Math.Abs(v-top)<.011) value=skin*.20;
                if(p.Glint && Math.Abs(u-p.Gaze)<.018 && Math.Abs(v)<.017) value=245;
            }
            int index=4*(y*3840+x);
            byte gray=(byte)Math.Clamp((int)value+((x*11+y*17)&7)-3,0,255);
            raw[index]=raw[index+1]=raw[index+2]=gray;
            raw[index+3]=255;
        }
    }

    private sealed class Scene
    {
        internal readonly byte[] Raw=new byte[UhdSlots.Bytes];
        internal Site Left,Right;
        internal double Dx,Dy;
        internal void Draw(Pose left,Pose right,double angle=22,int move=0,double scale=1,int light=0)
        {
            (Dy,Dx)=Math.SinCos(angle*Math.PI/180);
            Left=new(1920+move+330*scale*Dx,1080-move+330*scale*Dy,252*scale);
            Right=new(1920+move-330*scale*Dx,1080-move-330*scale*Dy,278*scale);
            Paint(Raw,Left,true,left,Dx,Dy,127+light);
            Paint(Raw,Right,false,right,Dx,Dy,98+light);
        }
        internal Result? Read(TailMotion study,int ms,int age=35)=>
            study.Observe(Raw,Left,Right,ms*1000L,(ms+age)*1000L);
        internal double OldBand(Site site)=>TailPixels.Measure(Raw,site.X,site.Y,Dx,Dy,site.Width) ??
            throw new InvalidDataException("missing original band");
    }

    private static Result Sequence(Scene scene,string name,Func<int,(Pose L,Pose R)> pose,
        Side expected,bool move=false)
    {
        var study=new TailMotion();
        Result? result=null;
        int[] times=[0,26,53,81,109];
        for(int i=0;i<times.Length;i++)
        {
            var (l,r)=pose(i);
            int shift=move ? i : 0;
            scene.Draw(l,r,22+.5*shift,shift*3,1+.01*shift,shift*4);
            result=scene.Read(study,1000+times[i]);
            if(i<2) Require(result==null,"insufficient history");
            if(expected==Side.None) Require(result==null || result.Value.Leading==Side.None,name+" transient");
        }
        var value=result??throw new InvalidDataException("no measurement "+name);
        var a=value.Left;
        var b=value.Right;
        Console.WriteLine(FormattableString.Invariant($"MOTION {name} spanMs={value.SpanMs:F0} firstMs={a.OnsetMs:F0},{b.OnsetMs:F0} net={a.Travel.Net:F2},{b.Travel.Net:F2} speed={a.Speed:F1},{b.Speed:F1} meanLead={value.MeanLead:F2} leading={value.Leading}"));
        Require(value.Leading==expected,name);
        return value;
    }

    private static void Profiles(Scene scene)
    {
        // Same final aperture, opposite contributions of the two boundaries.
        var edges=Sequence(scene,"top-vs-bottom",i=>(new(i,UpperShare:1),new(i,UpperShare:0)),Side.None);
        var a=edges.Left.Travel.Center;
        var b=edges.Right.Travel.Center;
        Console.WriteLine(FormattableString.Invariant($"EDGES downUpLeft={a.Down:F2},{a.Up:F2} downUpRight={b.Down:F2},{b.Up:F2}"));
        Require(Math.Abs(a.Down-4)<.65 && Math.Abs(a.Up)<.65 &&
                Math.Abs(b.Up-4)<.65 && Math.Abs(b.Down)<.65,"independent vertical edges");

        // The unchanged central band dominates the original single number.
        scene.Draw(new(),new());
        double bandL=scene.OldBand(scene.Left),bandR=scene.OldBand(scene.Right);
        var local=Sequence(scene,"local-only",i=>(new(Inner:i),new(Outer:i)),Side.None);
        var l=local.Left.Travel;
        var r=local.Right.Travel;
        double oldL=bandL-scene.OldBand(scene.Left),oldR=bandR-scene.OldBand(scene.Right);
        Console.WriteLine(FormattableString.Invariant($"LOCAL deltaOld={oldL:F2},{oldR:F2} innerMidOuterLeft={l.Inner.Net:F2},{l.Center.Net:F2},{l.Outer.Net:F2} innerMidOuterRight={r.Inner.Net:F2},{r.Center.Net:F2},{r.Outer.Net:F2}"));
        Require(Math.Abs(oldL)<.6 && Math.Abs(oldR)<.6 && l.Inner.Net>2 && r.Outer.Net>2 &&
            Math.Abs(l.Outer.Net)+Math.Abs(l.Center.Net)+Math.Abs(r.Inner.Net)+Math.Abs(r.Center.Net)<.6,
            "recover local motion lost in single band");
        var reverse=Sequence(scene,"local-mirror",i=>(new(Outer:i),new(Inner:i)),Side.None);
        Require(reverse.Left.Travel.Outer.Net>2 && reverse.Right.Travel.Inner.Net>2,"nasal-temporal order");
        var brief=Sequence(scene,"local-return",i=>(new(Inner:i is 0 or 4 ? 0 : 4),new(Outer:i is 0 or 4 ? 0 : 4)),Side.None);
        Require(brief.Left.Travel.Net==0 && brief.Right.Travel.Net==0 &&
            brief.Left.Mean.Inner.Net>1.5 && brief.Left.Mean.Outer.Net==0 &&
            brief.Right.Mean.Outer.Net>1.5 && brief.Right.Mean.Inner.Net==0,"local history despite identical end");
        Sequence(scene,"gaze",i=>(new(Gaze:-.10+.05*i,Glint:true),new(Gaze:-.08+.04*i)),Side.None);
        Sequence(scene,"head",_=> (new(),new()),Side.None,true);
        Sequence(scene,"vertical-drift",i=>(new(Shift:i*.5),new(Shift:-i*.4)),Side.None);
        Sequence(scene,"blink",i=>(new(i*3),new(i*3)),Side.None,true);
        Sequence(scene,"reopening",i=>(new(10-i),new(10-2*i)),Side.None);
        Console.WriteLine("PASS motion profiles, upper/lower, mirrored regions, gaze, glare, drift, tracked head, synchronous blink");
    }

    private static void OriginalContours(Scene scene)
    {
        // Cross-check with the older, independent image generator and both
        // directions. With the same contour on each side no lead is expected.
        foreach(int direction in new[]{0,1,-1})
        {
            var study=new TailMotion();
            Result? result=null;
            for(int i=0;i<5;i++)
            {
                double fast=.18-.013*i,slow=.18-.005*i;
                TailPixelTests.Paint(scene.Raw,2217,1201,244,22,direction<0 ? slow : fast,122,.05,true);
                TailPixelTests.Paint(scene.Raw,1623,961,280,22,direction>0 ? slow : fast,93,-.06);
                long at=1_000_000L+i*25_000L;
                result=study.Observe(scene.Raw,new(2217,1201,244),new(1623,961,280),at,at+37_000);
            }
            Require(result?.Leading==(direction==0 ? Side.None : direction>0 ? Side.Left : Side.Right),"original contours");
        }
        Console.WriteLine("PASS motion cross-check, original pixel fixtures, paired and mirrored narrowing");
    }

    private static void Timing(Scene scene)
    {
        double[] fast=[0,1.6,2.8,3.4,3.6],follow=[0,.1,.35,1.2,3.6];
        var left=Sequence(scene,"left-follow",i=>(new(fast[i]),new(follow[i])),Side.Left);
        var right=Sequence(scene,"right-follow",i=>(new(follow[i]),new(fast[i])),Side.Right,true);
        Require(left.Left.OnsetMs<left.Right.OnsetMs && right.Right.OnsetMs<right.Left.OnsetMs &&
                Math.Abs(left.Left.Travel.Net-left.Right.Travel.Net)<.5 &&
                Math.Abs(right.Left.Travel.Net-right.Right.Travel.Net)<.5,"order despite equal finish");
        Require(Math.Abs(left.Left.Speed*left.SpanMs/1000-left.Left.Travel.Net)<.001,"actual elapsed time");

        // Two possible endings share the same prefix. A late opposite-eye
        // blink can look exactly like a wink before the eyes reopen.
        var hold=new TailMotion();
        var reopen=new TailMotion();
        Result? prefix=null;
        for(int i=0;i<5;i++)
        {
            scene.Draw(new(fast[i]),new(follow[i]));
            prefix=scene.Read(hold,1000+27*i);
            Require(prefix==scene.Read(reopen,1000+27*i),"future data affected prefix");
        }
        Require(prefix?.Leading==Side.Left,"shared evidence");
        scene.Draw(new(3.6),new(3.6));
        var kept=scene.Read(hold,1135);
        scene.Draw(new(),new());
        var opened=scene.Read(reopen,1135);
        Require(kept!=null && opened!=null && kept!=opened,"different later movement");
        Console.WriteLine("LIMIT synthetic wink and staggered blink share a 108ms prefix, motion does not establish intent");

        var study=new TailMotion();
        scene.Draw(new(),new());
        Require(scene.Read(study,2000)==null && scene.Read(study,2025)==null &&
            scene.Read(study,2050)!=null && scene.Read(study,2100)!=null,"clock boundaries");
        Require(scene.Read(study,2151)==null && scene.Read(study,2176)==null &&
            scene.Read(study,2201)!=null,"gap clears motion");
        Require(scene.Read(study,2226,100)==null && scene.Read(study,2251)==null &&
            scene.Read(study,2276)==null && scene.Read(study,2301,99)!=null,"age clears motion");
        Require(study.Observe(scene.Raw,scene.Left,default,2326000,2330000)==null &&
            scene.Read(study,2351)==null && scene.Read(study,2376)==null,"missing eye breaks history");
        try { scene.Read(study,2376); throw new InvalidOperationException("duplicate accepted"); }
        catch(InvalidDataException) { }
        Require(scene.Read(study,2401)==null && scene.Read(study,2426)==null,"bad timestamp clears history");
        Require(Measure(scene.Raw,new(1,1,240),1,0,true)==null &&
            Measure(scene.Raw,scene.Left,double.NaN,0,true)==null &&
            Measure(scene.Raw.AsSpan(1),scene.Right,1,0,false)==null,"bounds");
        int runs=200;
        var clock=Stopwatch.StartNew();
        for(int i=0;i<runs;i++) Require(scene.Read(study,2451+i*25) is {SpanMs:<=120,Leading:Side.None},"bounded interval");
        Console.WriteLine(FormattableString.Invariant($"MOTION_COST syntheticPairs={runs} meanMs={clock.Elapsed.TotalMilliseconds/runs:F3}"));
        Array.Fill(scene.Raw,(byte)110);
        Require(scene.Read(study,7451)==null,"no contrast");
        Console.WriteLine("PASS motion timing, left and right, shared prefix, stale, gaps, order, missing eye, bounds, flat raster");
    }

    private static void Partial(Scene scene)
    {
        // Camera level for this fixture. Remove one entire outer or nasal
        // patch including its background, leaving the center untouched.
        void Mask(Site eye,int sign)
        {
            int x=(int)(eye.X+(sign>0 ? .12 : -.38)*eye.Width);
            for(int y=(int)eye.Y-110;y<=(int)eye.Y+110;y++)
                Array.Fill(scene.Raw,(byte)125,4*(3840*y+x),4*(int)(.26*eye.Width));
        }
        var strict=new TailMotion();
        var partial=new TailMotion(allowPartial:true);
        int extra=0;
        Result? value=null;
        for(int i=0;i<10;i++)
        {
            scene.Draw(new(i*.25),new(i*1.35),0);
            if(i is 1 or 4) Mask(scene.Left,1);
            int ms=1000+i*25;
            var original=scene.Read(strict,ms);
            value=scene.Read(partial,ms);
            Require((value?.StrictAvailable==true)==(original!=null),"full-only comparison");
            if(i<2) continue;
            Require(value is {Leading:Side.Right},"paired partial contraction");
            if(original==null) extra++;
        }
        Require(extra==5 && value is {StrictAvailable:true,Left.Travel.Mask:7},"full recovery");
        scene.Draw(new(),new(),0);
        Mask(scene.Left,1);
        Mask(scene.Right,1);
        Require(scene.Read(partial,1250)==null,"only center in common");
        for(int i=0;i<6;i++)
        {
            scene.Draw(new(Outer:7),new(),0);
            if(i%2==1) Mask(scene.Left,1);
            value=scene.Read(partial,1275+i*25);
            if(i>=2) Require(value is {Leading:Side.None,Left.Travel.Mask:3} &&
                value.Value.Left.Travel.Net==0,"mask change must not create motion");
        }
        scene.Draw(new(),new(),0);
        Mask(scene.Right,1);
        Require(scene.Read(partial,1425)==null && scene.Read(partial,1450)==null &&
            scene.Read(partial,1475) is {Left.Travel.Mask:6,Leading:Side.None},"restart after common set changes");
        Console.WriteLine($"PASS motion partial, same regions throughout, strict comparison, extra={extra}, no motion from mask changes");
    }

    private static void HybridScene(Scene scene)
    {
        // Feed both image measurements from one raster to the actual lamps.
        // A small central difference, more contraction at the right edges.
        var study=new TailMotion(allowPartial:true);
        var lamps=new TailLamps(true,true);
        long Tick(int ms)=>ms*Stopwatch.Frequency/1000;
        scene.Draw(new(),new());
        for(int i=0;i<=166;i++)
        {
            int ms=1000+i*20;
            if(i==160) scene.Draw(new(4),new(4.8,Inner:4,Outer:4));
            double score=i<160 ? 12 : 35;
            double a=scene.OldBand(scene.Left),b=scene.OldBand(scene.Right);
            var measurement=scene.Read(study,ms);
            lamps.Add(Tick(ms),score,score,a,b,Tick(ms+35),measurement);
            if(i<165) Require(lamps.Read(Tick(ms)).Lit==Side.None,"hybrid contour duration");
        }
        Console.WriteLine("HYBRID contours "+lamps.Report());
        Require(lamps.Read(Tick(4320)) is {Left:0,Right:1,Lit:Side.Right} &&
            lamps.Report().Contains("assisted=0,1"),"hybrid raw right contraction");
    }

    internal static void CheckMotion()
    {
        var scene=new Scene();
        try { Profiles(scene); OriginalContours(scene); Timing(scene); Partial(scene); HybridScene(scene); }
        finally { Array.Clear(scene.Raw); }
    }

    internal static int Check()
    {
        TailPixelTests.Check();
        TailLampTests.Check();
        TailCues.Check();
        CheckMotion();
        Console.WriteLine("PASS synthetic Tail motion");
        return 0;
    }
}
