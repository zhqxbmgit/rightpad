using System.Diagnostics;
using System.Numerics;
using Site=Rightpad.Face.Natural.TailMotion.Site;

namespace Rightpad.Face.Natural;

// P3i. Only integer seed noise and parametric contours, no image or model I/O.
internal sealed partial class TailEyeTracker
{
    internal static class Checks
    {
        private static void Need(bool ok,string why)
        {
            if(!ok) throw new InvalidDataException("eye tracking: "+why);
        }

        private enum View { Clear, Covered, CenterCover, Replaced, Smooth, Repeat, BrowShift }
        private sealed class Scene(int randomSeed)
        {
            internal readonly byte[] Raw=new byte[UhdSlots.Bytes];
            private readonly byte[] noise=Noise(randomSeed);
            private static byte[] Noise(int seed)
            {
                byte[] field=new byte[256*256];
                new Random(seed).NextBytes(field);
                return field;
            }
            private double Field(double x,double y)
            {
                int i=(int)Math.Floor(x),j=(int)Math.Floor(y);
                double a=x-i,b=y-j;
                int l=i&255,r=(i+1)&255,t=(j&255)*256,d=((j+1)&255)*256;
                return (1-b)*((1-a)*noise[t+l]+a*noise[t+r])+b*((1-a)*noise[d+l]+a*noise[d+r])-128;
            }

            // Sample a continuous textured surface in eye coordinates, with a
            // different noise phase in the sensor raster on every exposure.
            internal Eyes Draw(double x=0,double y=0,double angle=22,double scale=1,
                double lidL=.19,double lidR=.19,int light=0,int frame=0,View left=View.Clear,
                View right=View.Clear,double split=0)
            {
                var (sin,cos)=Math.SinCos(angle*Math.PI/180);
                Site Paint(int sign,double gap,View view)
                {
                    double w=(sign==1?246:272)*scale;
                    double cx=1920+x+sign*(320*scale*cos+split),cy=1080+y+sign*320*scale*sin;
                    int mx=(int)Math.Round(cx),my=(int)Math.Round(cy);
                    int skin=(sign==1?125:103)+light;
                    TailPixelTests.Paint(Raw,mx,my,w,angle,gap,skin,.10*Math.Sin(frame*.5),frame%3==0);
                    for(int j=my-256;j<=my+256;j++)
                    for(int i=mx-256;i<=mx+256;i++)
                    {
                        double u=((i-cx)*cos+(j-cy)*sin)/w,v=((j-cy)*cos-(i-cx)*sin)/w;
                        bool central=Math.Abs(u)<.51 && Math.Abs(v)<.155;
                        int index=(j*3840+i)*4;
                        if(central && view is not (View.Covered or View.CenterCover)) continue;
                        double value=skin;
                        if(view==View.Covered || view==View.CenterCover && central) value=65;
                        else if(view==View.Repeat) value+=((i/6+j/6)%2==0?24:-24);
                        else if(view!=View.Smooth && (Math.Abs(v)>.265 || Math.Abs(u)>.51))
                        {
                            double a=u*w/scale,b=v*w/scale;
                            if(view==View.BrowShift && v<-.26) b-=11;
                            double origin=sign*48+(view==View.Replaced?102:0);
                            value+=.29*Field(origin+a/9.2,b/9.2)+.09*Field(origin+a/4.7,b/4.7);
                            value+=((i*13+j*37+frame*17)&7)-3;
                        }
                        byte gray=(byte)Math.Clamp((int)value,0,255);
                        Raw[index]=Raw[index+1]=Raw[index+2]=gray;
                        Raw[index+3]=255;
                    }
                    return new(cx,cy,w);
                }
                return new(Paint(1,lidL,left),Paint(-1,lidR,right));
            }
        }

        private sealed class Input : IDisposable
        {
            private readonly UhdSlots slots=new();
            internal readonly TailEyeTracker Tracker;
            private long at=Ms(1000),now;
            internal Input()=>Tracker=new(slots,()=>now);
            internal Result Push(byte[] raw,Eyes? reference=null,int gap=25,int age=36,bool wrong=false)
            {
                at+=Ms(gap);
                now=at+Ms(age);
                slots.PublishFixture(raw,at);
                Need(slots.Take(out var held,out long stamp) && stamp==at,"UHD lease");
                using var lease=new UhdLease(slots,at);
                Guide? fix=reference is {} pair?new(slots.Published+(wrong?1:0),at,pair):null;
                var result=Tracker.Observe(at,held.Span,fix);
                if(result.Estimate==null && result.Status!=State.Seeded)
                    Need(Tracker.seedAt==0 && Tracker.count==0,"stale state on refusal");
                return result;
            }
            internal void TicketChecks(byte[] raw,Eyes start)
            {
                at+=Ms(25);
                now=at+Ms(35);
                slots.PublishFixture(raw,at);
                Need(slots.Take(out var held,out var stamp),"held frame");
                using var lease=new UhdLease(slots,stamp);
                var g=new Guide(slots.Published,stamp,start);
                slots.PublishFixture(raw,stamp+1);
                Need(Tracker.Observe(stamp,held.Span,g).Status==State.Seeded,"original lease survives newer frame");
                Need(Tracker.Observe(stamp,held.Span).Status==State.Timing,"duplicate");
                try { Tracker.Observe(stamp,raw,g);throw new Exception("foreign raster accepted"); }
                catch(InvalidDataException) { Need(Tracker.seedAt==0,"foreign raster reset"); }
            }
            public void Dispose() { Tracker.Dispose();slots.Dispose(); }
        }

        private static void Motion(Input input,int seed,int side)
        {
            var scene=new Scene(seed);
            var initial=scene.Draw();
            Need(input.Push(scene.Raw,initial).Status==State.Seeded,"initial pair");
            double peak=0,sum=0,baseline=0,maxWidth=0;
            int minSupport=8;
            const int frames=44;
            for(int i=1;i<=frames;i++)
            {
                double a=2*Math.PI*i/frames;
                double blink=Math.Clamp(1-Math.Abs(i-31)*.5,0,1);
                double wink=Math.Clamp(1-Math.Abs(i-14)*.25,0,1);
                double left=.19*(1-blink)*(1-wink*(side==1?1:.65));
                double right=.19*(1-blink)*(1-wink*(side==-1?1:.65));
                var truth=scene.Draw(side*27*Math.Sin(a),-14*(1-Math.Cos(a)),22+side*2.6*Math.Sin(a),
                    1+.037*Math.Sin(a*1.5),left,right,(int)(24*Math.Sin(a)),i,
                    left:i is >=13 and <=16?View.BrowShift:View.Clear);
                var result=input.Push(scene.Raw,i==frames?truth:null);
                Need(result.Status==(i==frames?State.Agrees:State.Local),$"motion {seed} frame {i} {result.Status}");
                var found=result.Estimate!.Value;
                minSupport=Math.Min(minSupport,Math.Min(result.LeftSupport,result.RightSupport));
                void Check(Site actual,Site target,Site fixedSite)
                {
                    double error=Vector2.Distance(Point(actual),Point(target));
                    peak=Math.Max(peak,error);
                    sum+=error;
                    maxWidth=Math.Max(maxWidth,Math.Abs(target.Width-actual.Width));
                    baseline+=Vector2.Distance(Point(fixedSite),Point(target));
                }
                Check(found.Left,truth.Left,initial.Left);
                Check(found.Right,truth.Right,initial.Right);
            }
            Need(peak<3 && maxWidth<3 && minSupport>=4 && baseline>sum*5,"independent accuracy");
            Console.WriteLine($"PASS track motion seed={seed} side={side} local={frames-1} checked=1 minSupport={minSupport} "+
                $"centerMeanPx={sum/(2*frames):F3} centerMaxPx={peak:F3} widthMaxPx={maxWidth:F3} frozenMeanPx={baseline/(2*frames):F3}");
        }

        private static void InitialError(Input input)
        {
            // Offset both seeds via the actual upright -> native projection.
            // Only gaze, aperture and light change. A stable track may still
            // be inaccurate and even pass a later coarse agreement check.
            var s=new Scene(5103);
            var target=s.Draw();
            var (sin,cos)=Math.SinCos(-22*Math.PI/180);
            var guide=new Eyes(TailPixels.Site(1122,541,246,sin,cos),TailPixels.Site(802,541,272,sin,cos));
            double bias=Vector2.Distance(Point(guide.Left),Point(target.Left));
            Need(bias>5 && input.Push(s.Raw,guide).Status==State.Seeded,"offset seed");
            double drift=0,residual=0;
            for(int i=1;i<=32;i++)
            {
                double amount=Math.Clamp(1-Math.Abs(i%8-4)*.5,0,1);
                s.Draw(lidL:.19-amount*(i<8?.12:.19),lidR:.19-amount*(i>=16?.12:.19),
                    light:i%2==0?12:-12,frame:i);
                var result=input.Push(s.Raw,i==32?target:null);
                Need(result.Status==(i==32?State.Agrees:State.Local),"static blink");
                var pair=result.Estimate!.Value;
                drift=Math.Max(drift,Math.Max(Vector2.Distance(Point(pair.Left),Point(guide.Left)),
                    Vector2.Distance(Point(pair.Right),Point(guide.Right))));
                residual=Vector2.Distance(Point(pair.Left),Point(target.Left));
            }
            Need(drift<2 && residual>4,"stationary eyes and independent estimate");
            Console.WriteLine($"PASS track stationary initialErrorPx={bias:F3} maxDriftPx={drift:F3} finalErrorPx={residual:F3}");
        }

        private static void Refusals(Input input)
        {
            var s=new Scene(1921);
            void Seed()
            {
                var pair=s.Draw();
                Need(input.Push(s.Raw,pair).Status==State.Seeded,"start clean");
            }
            void Refuse(string name,Result r,State state)
            {
                Need(r.Status==state && r.Estimate==null,$"{name} expected {state} got {r.Status}");
                s.Draw();
                Need(input.Push(s.Raw).Status==State.Unseeded,"cannot resume without anchor");
                Console.WriteLine($"PASS track refuse {name} {r.Status}");
            }
            foreach(var view in new[]{View.Covered,View.CenterCover,View.Replaced})
            {
                Seed();
                s.Draw(left:view,right:view==View.Replaced?view:View.Clear);
                var value=input.Push(s.Raw);
                var reason=view switch { View.CenterCover=>State.NoBand,View.Covered=>State.Geometry,_=>State.Uncertain };
                Refuse(view.ToString(),value,reason);
            }
            var smooth=s.Draw(left:View.Smooth);
            Refuse("no-texture",input.Push(s.Raw,smooth),State.WeakTexture);
            var pattern=s.Draw(left:View.Repeat,right:View.Repeat);
            Need(input.Push(s.Raw,pattern).Status==State.Seeded,"periodic seed");
            Refuse("ambiguous",input.Push(s.Raw),State.Uncertain);
            Seed();
            s.Draw(split:15);
            Refuse("separate-motions",input.Push(s.Raw),State.Geometry);
            Seed();
            s.Draw(x:94,y:22);
            Refuse("jump",input.Push(s.Raw),State.Uncertain);
            Seed();
            for(int j=1;j<=28;j++)
            {
                s.Draw(x:4*j);
                var r=input.Push(s.Raw);
                if(j<28) Need(r.Status==State.Local,"bounded translation");
                else Refuse("drift",r,State.Geometry);
            }
            var start=s.Draw();
            Seed();
            Need(input.Push(s.Raw).Status==State.Local,"local before resync");
            Refuse("return-conflict",input.Push(s.Raw,start with { Right=start.Right with { X=start.Right.X+36 } }),State.Disagrees);
            Seed();
            Refuse("return-scale",input.Push(s.Raw,start with { Left=start.Left with { Width=300 } }),State.Disagrees);
            Refuse("swapped",input.Push(s.Raw,new(start.Right,start.Left)),State.InvalidGuide);
            Refuse("wrong-ticket",input.Push(s.Raw,start,wrong:true),State.InvalidGuide);
            Seed();
            Need(input.Push(s.Raw,gap:65,age:99).Status==State.Local,"timing inside limit");
            Refuse("stale",input.Push(s.Raw,gap:65,age:100),State.Timing);
            Seed();
            Refuse("gap",input.Push(s.Raw,gap:66),State.Timing);
            Seed();
            for(int i=1;i<30;i++) Need(input.Push(s.Raw,gap:50).Status==State.Local,"before expiry");
            Refuse("expired",input.Push(s.Raw,gap:50),State.Expired);
            input.TicketChecks(s.Raw,start);
            Console.WriteLine("PASS track tickets held, superseded, foreign, duplicate, explicit reseed");
        }

        private static void Cost()
        {
            // Pre-render three independent input rasters. Time only the CPU
            // kernel, including the two band checks. No copy, camera or model.
            var a=new Scene(412);
            var b=new Scene(412);
            var c=new Scene(412);
            var start=a.Draw();
            b.Draw(4,-5,22.6,1.01,.03,.09,12,1);
            c.Draw(-4,-3,21.5,.99,.09,0,-8,2);
            using var input=new Input();
            Need(input.Push(a.Raw,start).Status==State.Seeded,"cost seed");
            var t=input.Tracker;
            byte[][] sequence=[b.Raw,c.Raw,a.Raw];
            const int count=600;
            var times=new double[count];
            using var proc=Process.GetCurrentProcess();
            for(int i=0;i<90;i++) Need(t.Evaluate(sequence[i%3],1,null).Status==State.Local,"warm up");
            var cpu=proc.TotalProcessorTime;
            var before=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<count;i++)
            {
                long first=Stopwatch.GetTimestamp();
                var result=t.Evaluate(sequence[i%3],1,null);
                times[i]=Stopwatch.GetElapsedTime(first).TotalMilliseconds;
                Need(result.Status==State.Local,"cost track");
            }
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            double perPair=(proc.TotalProcessorTime-cpu).TotalMilliseconds/count;
            Array.Sort(times);
            var reseed=Stopwatch.StartNew();
            for(int i=0;i<100;i++)
            {
                t.Clear();
                Need(t.Evaluate(a.Raw,1,start).Status==State.Seeded,"cost seed");
            }
            reseed.Stop();
            Console.WriteLine($"TRACK_COST constructedPairs={count} kernelMeanMs={times.Average():F3} "+
                $"p50Ms={times[count/2]:F3} p95Ms={times[count*95/100-1]:F3} maxMs={times[^1]:F3} "+
                $"processCpuMsPerPair={perPair:F3} loopAllocatedBytes={allocated} reseedMeanMs={reseed.Elapsed.TotalMilliseconds/100:F3}");
            t.Dispose();
            try { input.Push(a.Raw,start);throw new InvalidDataException("disposed tracker"); }
            catch(ObjectDisposedException) { Need(t.seedAt==0,"disposed template"); }
        }

        internal static void Run()
        {
            using(var input=new Input()) Motion(input,1607,1);
            using(var input=new Input()) Motion(input,9271,-1);
            using(var input=new Input()) InitialError(input);
            using(var input=new Input()) Refusals(input);
            Cost();
            Console.WriteLine("PASS P3i constructed UHD tracking only");
        }

        internal static (byte[] Raw,Eyes Pair) Fixture(int shift)
        {
            var scene=new Scene(337);
            var pair=scene.Draw(x:shift,y:-shift);
            return (scene.Raw,pair);
        }
    }
}
