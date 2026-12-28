extern alias capture;
using System.Diagnostics;
using Rightpad.Face.ExposureStudy;
using Rightpad.Face.JointStudy;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.JointWatch;

internal static class LampChecks
{
    // The fixture varies the score, native strip and model lid distances
    // separately. Swapping sides also swaps the baselines, never the answer.
    internal static void Lids(byte[] pixels)
    {
        int missed=0;
        foreach(bool right in new[]{false,true})
        {
            var lights=new TrialLights();
            long number=0;
            Signal target=right?Signal.Right:Signal.Left;
            void Draw(int cx,int h)
            {
                for(int y=-40;y<40;y++)
                    pixels.AsSpan(4*((1080+y)*3840+cx-60),120*4)
                        .Fill(y>=-h/2 && y<h/2 ? (byte)45 : (byte)155);
            }
            Signal Next(int score=0,int height=24,double gap=1,int other=0,int h=24,double g=1)
            {
                long us=++number*20000L;
                var key=new FrameKey(60,number,us);
                var sites=new Sites(key,us+22000,new(2100,1080,130),new(1700,1080,130),1,0);
                Draw(2100,right?h:height);
                Draw(1700,right?height:h);
                double a=right?g:gap,b=right?gap:g;
                var joint=new N.JointReading(-1,-1,new(65,6*a,8*a,6*a),new(65,4*b,6*b,4*b));
                long T(long t)=>t*Stopwatch.Frequency/1_000_000;
                var reading=new N.PersonalReading(number,number,T(us),T(us+22000),
                    7+(right?other:score),13+(right?score:other),default,default,joint);
                lights.Observe(reading,sites,pixels,new ExposureSlot(key,true,default,0),0,()=>T(us+22000));
                return lights.Read(us+22000);
            }
            void Check(string test,Func<int,Signal> next,bool intent)
            {
                for(int i=0;i<6;i++) Next();
                int onsets=0,wrong=0;
                Signal last=Signal.Ready;
                for(int i=0;i<12;i++)
                {
                    var state=next(i);
                    if(state!=last && state==target) onsets++;
                    if(state!=Signal.Ready && state!=target) wrong++;
                    last=state;
                }
                bool ok=onsets==(intent?1:0) && wrong==0 && last==(intent?target:Signal.Ready) && Next()==Signal.Ready;
                Console.WriteLine($"SYNTHETIC {test} {target} onsets={onsets} wrong={wrong} ok={ok}");
                if(!ok) missed++;
            }
            for(int i=0;i<160;i++) Next();
            Check("weak-score",_=>Next(9,14,.52,6,22,.92),true);
            Check("unchanged-strip",_=>Next(31,24,.52,7,22,.92),true);
            Check("companion-first",i=>i==0?Next(9,22,.91,17,18,.77):Next(35,12,.52,17,18,.77),true);
            Check("one-source-only",_=>Next(0,24,.4),false);
            Check("blink",i=>i<6?Next(40,12,.43,40,12,.43):Next(40,12,.43),false);
            lights.Clear();
        }
        Array.Clear(pixels);
        if(missed!=0) throw new InvalidDataException($"failed lid cases {missed}");
    }

    // Test the real pixel-to-lamp callback with two generated horizontal bars.
    // One 33 ms step breaks video cadence, but both eye measurements are fresh.
    internal static void Native(byte[] pixels)
    {
        var lights=new TrialLights();
        long us=0,number=0;
        int breaks=0;
        void Band(int cx,int height)
        {
            for(int y=-40;y<40;y++)
                pixels.AsSpan(4*((1080+y)*3840+cx-60),120*4)
                    .Fill(y>=-height/2 && y<height/2 ? (byte)45 : (byte)155);
        }
        Signal Frame(bool right,int ms=17,bool fresh=true,bool stripLost=false)
        {
            if(ms>25 || !fresh) breaks++;
            us+=ms*1000L;
            var key=new FrameKey(60,++number,us);
            var sites=new Sites(key,us+22000,new(2100,1080,130),new(1700,1080,130),1,0);
            Band(2100,24);
            Band(1700,stripLost?0:right?16:24);
            long T(long time)=>time*Stopwatch.Frequency/1_000_000;
            var reading=new N.PersonalReading(number,number,T(us),T(us+22000),8,right?34:9,default,default,default);
            lights.Observe(reading,sites,pixels,new ExposureSlot(key,fresh,default,breaks),0,()=>T(us+22000));
            return lights.Read(us+22000);
        }
        try
        {
            for(int i=0;i<190;i++) Frame(false);
            for(int i=0;i<6;i++) Frame(true);
            if(Frame(true)!=Signal.Right || Frame(true,33)!=Signal.Right || Frame(false)!=Signal.Ready)
                throw new InvalidDataException("native closure, single skip or reopening");
            // A single relaxed frame releases the old side. The second arms a new action.
            if(Frame(false)!=Signal.Ready) throw new InvalidDataException("not relaxed");
            for(int i=0;i<6;i++) Frame(true);
            if(Frame(true)!=Signal.Right) throw new InvalidDataException("second right closure not recognized");
            if(Frame(true,fresh:false)!=Signal.Missing)
                throw new InvalidDataException("repeated source retained light");
            for(int i=0;i<8;i++) Frame(false);
            int hits=0,missing=0,switches=0;
            Signal prior=Signal.Ready;
            for(int i=0;i<24;i++)
            {
                var state=Frame(true,stripLost:i%2==0);
                if(state==Signal.Right && prior!=Signal.Right) hits++;
                if(state==Signal.Missing) missing++;
                if((state==Signal.Missing)!=(prior==Signal.Missing)) switches++;
                prior=state;
            }
            Console.WriteLine($"SYNTHETIC interrupted band: onsets={hits} unavailable={missing} stateSwitches={switches}");
            if(hits!=1 || missing!=0 || prior!=Signal.Right || Frame(false)!=Signal.Ready)
                throw new InvalidDataException("intermittent band lost the entire closure");
            for(int i=0;i<6;i++) Frame(false);
            for(int i=0;i<10;i++) Frame(true,stripLost:true);
            if(Frame(true,stripLost:true)!=Signal.Right || Frame(true,stripLost:true,fresh:false)!=Signal.Missing)
                throw new InvalidDataException("score-only direction or stale source");
            for(int i=0;i<8;i++)
                if(Frame(true,stripLost:true)!=Signal.Ready) throw new InvalidDataException("held across source loss");
            Console.WriteLine("PASS native bands: held across a single skipped delivery, reopened, relit, repeated source cleared");
        }
        finally { lights.Clear(); Array.Clear(pixels); }
    }

    internal static void Run()
    {
        static void Need(bool ok,string name)
        {
            if(!ok) throw new InvalidDataException("lamp check "+name);
        }
        foreach(int step in new[]{17,33})
        {
            var lights=new TrialLights();
            long at=0;
            void Frame(double left,double right,Signal expected,string test,bool valid=true)
            {
                // Fractional narrowing drives the synthetic model score and thickness independently of time.
                at+=step*1000;
                lights.Sample(0,at,at+22000,8+left*85,9+right*85,valid?20*(1-left):null,18*(1-right),tracked:valid);
                Need(lights.Read(at+22000)==expected,test+" "+step);
            }
            for(long i=0;i<3_000_000;i+=step*1000) lights.Sample(0,i,i+22000,8,9,20,18);
            at=3_000_000;
            void Rest()
            {
                for(int i=0;i<5;i++) Frame(0,0,Signal.Ready,"rest");
            }
            void Close(bool right)
            {
                Rest();
                var target=right?Signal.Right:Signal.Left;
                Frame(right?.09:.26,right?.26:.09,Signal.Ready,"no instantaneous trigger");
                for(int i=1;i<=5;i++)
                {
                    // The first entirely flat native window can occur on different frames.
                    at+=step*1000;
                    double l=right?.09:.26,r=right?.26:.09;
                    lights.Sample(0,at,at+22000,8+l*85,9+r*85,20*(1-l),18*(1-r));
                    Signal shown=lights.Read(at+22000);
                    Need(shown==target || (i<5 && shown==Signal.Ready),"directed closure");
                }
            }
            Close(true);
            Frame(.09,.20,Signal.Right,"ease slightly");
            Frame(.09,.17,Signal.Ready,"early reopen");
            Frame(.09,.26,Signal.Ready,"no rebound");
            Close(false);
            Frame(.26,.09,Signal.Missing,"lost sight",false);
            for(int i=0;i<6;i++) Frame(.26,.09,Signal.Ready,"held through gap");
            Rest();
            for(int i=0;i<6;i++) Frame(.4,.39,Signal.Ready,"both closing");
            Close(true);
            Need(lights.Read(at+100000)==Signal.Missing,"stale display");
            at+=100000;
            Frame(.09,.26,Signal.Ready,"stale re-entry");
            lights.Clear();
            Need(lights.Read(at+22000)==Signal.Missing,"erase");
            at=0;
            Signal Score(double l,double r)
            {
                at+=step*1000;
                lights.Sample(0,at,at+22000,l,r,null,null);
                return lights.Read(at+22000);
            }
            while(at<3_100_000) Score(11,12);
            for(int i=0;i<10;i++) Need(Score(50,51)==Signal.Ready,"bilateral blink without strips");
            for(int i=0;i<5;i++) Need(Score(11,12)==Signal.Ready,"rest without strips");
            for(int i=0;i<8;i++) Score(39,20);
            Need(Score(39,20)==Signal.Left && Score(11,12)==Signal.Ready,"left with companion squint without strips");
            lights.Clear();
        }
        Console.WriteLine("PASS lamps: right and left, companion squint, small dip, reopen, repeated action, bilateral blink, gap, timeout and clear");
    }
}
