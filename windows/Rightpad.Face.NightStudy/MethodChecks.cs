using System;
using System.IO;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.NightStudy;

internal static class MethodChecks
{
    private static void Need(bool value,string name)
    {
        if(!value) throw new InvalidDataException("night methods: "+name);
    }

    private static void Reject(Action attempt)
    {
        try { attempt(); }
        catch(InvalidDataException) { return; }
        throw new InvalidDataException("night method accepted invalid pair");
    }

    internal static void Run(byte[] raw)
    {
        Need(raw.Length==3840*2160*4,"UHD fixture");
        var methods=new Methods();
        var left=new EyeSite(2100,1080,200);
        var right=new EyeSite(1700,1080,200);
        int number=0;
        void Stripe(EyeSite eye,int level,int depth,bool bright=false)
        {
            for(int y=-68;y<=68;y++)
            for(int x=-126;x<=126;x++)
            {
                int i=4*(((int)eye.Y+y)*3840+(int)eye.X+x);
                int shade=level-(Math.Abs(y)<=10 ? depth : 0);
                // Only one central column sees this competing bright stripe.
                if(bright && Math.Abs(x)<=1 && y is >=-28 and <=-22) shade=180;
                raw[i]=raw[i+1]=raw[i+2]=(byte)shade;
                raw[i+3]=255;
            }
        }
        Sites Pair(FrameKey k)=>new(k,k.ArrivalUs+5000,left,right,1,0);
        void Frame(long at)
        {
            var key=new FrameKey(50,++number,at);
            methods.Add(key,Pair(key),raw);
        }
        try
        {
            // Projected flat bars have no eyelid. Continuous output is not a
            // correctness score, even if all three methods produce a reading.
            Stripe(left,80,40);
            Stripe(right,80,40);
            for(int j=0;j<5;j++) Frame(j*50_000);
            var run=new MethodRow(5,5,5,2,200);
            Need(methods.Read()==new MethodStats(5,run,run,run),"false support on projected bars");
            Frame(250_001);
            Frame(270_001);
            methods.Break();
            Frame(290_001);
            Frame(310_001);
            var gaps=new MethodRow(9,9,9,2,200);
            Need(methods.Read()==new MethodStats(9,gaps,gaps,gaps),"breaks at 50.001 ms and explicit loss");

            methods.Clear();
            Need(methods.Read()==default,"clear");
            Stripe(left,20,12);
            Frame(0);
            var present=new MethodRow(1,1,1,0,0);
            Need(methods.Read()==new MethodStats(1,new(0,1,0,0,0),present,present),"dim left");
            Stripe(left,80,40,true);
            Frame(20_000);
            Need(methods.Read()==new MethodStats(2,new(1,2,1,0,0),new(2,2,2,0,20),new(1,2,1,0,0)),
                "F relative veto independent of C");
            Stripe(left,80,40);
            Stripe(right,0,0);
            Frame(40_000);
            Stripe(left,0,0);
            Frame(60_000);
            var missing=methods.Read();
            Need(missing==new MethodStats(4,new(2,2,1,0,0),new(3,2,2,0,20),new(2,2,1,0,0)),
                "missing right, then both, shared denominator");

            var next=new FrameKey(50,number+1,80_000);
            Reject(()=>methods.Add(next,Pair(next with {Number=number}),raw));
            Reject(()=>methods.Add(next,Pair(next) with {ReceivedUs=180_000},raw));
            Reject(()=>methods.Add(next,Pair(next) with {Left=null},raw));
            Reject(()=>methods.Add(next,Pair(next) with {Dx=-1},raw));
            Reject(()=>methods.Add(next,Pair(next),raw.AsSpan(4)));
            var swapped=next with {Stage=30};
            Reject(()=>methods.Add(swapped,Pair(swapped),raw));
            Need(methods.Read()==missing,"rejected pairs changed totals");
        }
        finally { methods.Clear();Array.Clear(raw); }
        Console.WriteLine("PASS same-frame original/C/F, projected false support, dim side, F veto, gaps and exclusions");
    }
}
