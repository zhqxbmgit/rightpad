using System.Text.Json;
using Rightpad.Face.EyeStudy;
using static Rightpad.Face.Natural.Fixtures;
using static Rightpad.Face.Natural.Clock;

namespace Rightpad.Face.Natural;

internal static class ReplayChecks
{
    internal static void Require(bool ok, string name)
    {
        if (!ok) throw new InvalidDataException("P1 assertion: " + name);
    }

    internal static void Boundaries()
    {
        TailLampTests.Check(); // Includes the original live trio's numeric checks.
        var rest = new Scene(1,[]);
        rest.Rest(160);
        var start = rest.Frames[^1];
        var active = new Sample(start.Seq+1,start.At+T(20),start.At+T(29),start.At+T(30),Eye(70,11),Eye(48,17));
        Tick Trial(long step, long? age=null, bool skip=false)
        {
            long at = active.At+step, delivery = at+(age??T(10));
            var next = active with { At=at, Measured=delivery, Received=delivery, Seq=active.Seq+(skip?2:1) };
            return Replay.Run([..rest.Frames,active,next])[^1];
        }
        foreach (int offset in new[]{-1,0,1})
        {
            var gap = Trial(T(50)+offset);
            Require(gap.A4.Reset == (offset>0) && gap.L3.Reset == (offset>0) &&
                gap.V5.Probe.Votes == (offset>0 ? 1 : 2) && !gap.V5.Reset, "50ms capture/direction");
            var full = Trial(T(65)+offset);
            Require(full.V5.Reset == (offset>0) && full.V5.Probe.Active == (offset<=0), "65ms reset");
            var stale = Trial(T(20),T(100)+offset);
            Require(stale.A4.Reset == (offset>0) && stale.L3.Reset == (offset>0) &&
                stale.V5.Reset == (offset>=0) && stale.A4.Report == (offset>0 ? Side.None : Side.Left), "100ms age");
        }
        var skipped = Trial(T(20),skip:true);
        Require(skipped.A4.Reset && skipped.L3.Reset && !skipped.V5.Reset, "sequence not a V5 timer");
        // Compact numeric cases from the original left study, including mirrors.
        foreach (bool mirror in new[]{false,true})
        foreach (var (l,r,dt,a4,l3) in new[]{
            (62d,51d,18,true,true),(62d,51d,17,false,true),(62d,51d,12,false,true),
            (62d,51d,11,false,false),(44d,37d,20,false,true),(50d,44.5,20,false,true),
            (84d,80d,40,false,false),(84d,84d,40,false,false)})
        {
            var s = new Scene(1,[]);
            s.Rest(160);
            var x = Eye(mirror?r:l);
            var y = Eye(mirror?l:r);
            s.Add(x,y);
            s.Add(x,y,step:T(dt));
            var last = Replay.Run(s.Frames)[^1];
            var hit = mirror ? Side.Right : Side.Left;
            Require(last.A4.Report == (a4?hit:Side.None) &&
                last.L3.Report == ((mirror?a4:l3)?hit:Side.None), "A4/L3 mirror and confirmation");
        }
        var site = Eye().Regions;
        foreach (var offset in new[]{-1,0,1})
        {
            var m = new TailMotion(true);
            TailMotion.Result? At(long at,long age=0) => m.ObserveProfiles(site,site,at,at+age);
            At(1_000_000); At(1_025_000);
            Require(At(1_050_000) != null && (At(1_100_000+offset)!=null)==(offset<=0), "motion 50ms");
            At(1_125_000); At(1_150_000);
            Require((At(1_175_000,100_000+offset)!=null)==(offset<0), "motion 100ms");
        }
        Console.WriteLine("PASS boundaries A4/L3 mirrors, 12/18ms, gap/age -1,0,+1 tick at 50/65/100ms, motion us, sequence");
    }

    internal static void Integrity(Index meta, Recording[] runs, byte[] labels)
    {
        int cases=0;
        void Reject(string name, Action tryIt)
        {
            try { tryIt(); }
            catch (Exception e) when (e is InvalidDataException or JsonException)
            {
                ++cases;
                Console.WriteLine($"REJECT {name}: {e.Message}");
                return;
            }
            throw new InvalidDataException("Accepted " + name);
        }
        var bytes = Samples.Encode(runs);
        void Header(string key, Index bad) => Reject(key,()=>Samples.Parse(Samples.Encode(bad),bytes));
        Header("version",meta with {Version=2});
        Header("source",meta with {Source="unknown"});
        Header("clock",meta with {Frequency=meta.Frequency+1});
        Header("units",meta with {Units="ms;fractions"});
        Header("missing page",meta with {Frames=meta.Frames+1});
        Reject("truncated",()=>Samples.Parse(Samples.Encode(meta),bytes[..^1]));
        var broken = (byte[])bytes.Clone();
        broken[^7]^=1;
        Reject("modified",()=>Samples.Parse(Samples.Encode(meta),broken));
        Reject("labels",()=>Samples.Labels(meta,runs,labels[..^1]));
        Sample a=runs[0].Frames[0], b=runs[0].Frames[1];
        void Bad(string name, Sample changed)
        {
            var data = Samples.Encode(new Recording[]{new(1,[a,changed])});
            var index = meta with {Sessions=1,Frames=2,DataHash=Samples.Hash(data)};
            Reject(name,()=>Samples.Parse(Samples.Encode(index),data));
        }
        Bad("duplicate sequence",b with { Seq=a.Seq });
        Bad("duplicate capture",b with { At=a.At });
        Bad("backward capture",b with { At=a.At-1 });
        Bad("early delivery",b with { Received=b.At-1 });
        Bad("backward delivery",b with { At=a.At+T(2),Measured=a.At+T(3),Received=a.At+T(4) });
        Bad("bad score",b with { Left=Eye(101) });
        Bad("zero band",b with { Right=Eye(15,0) });
        Bad("missing width",b with { Left=b.Left with {WidthPx=null} });
        Bad("invalid mask",b with { Right=Eye(mask:1) });
        Bad("masked value",b with { Left=b.Left with {Regions=b.Left.Regions!.Value with {Mask=3}} });
        Console.WriteLine($"PASS integrity rejected={cases}");
    }

    internal static void Episodes(Dictionary<int,Tick[]> traces, Mark[] marks)
    {
        Tick[] Get(string name)
        {
            var m=marks.Single(t=>t.Name==name);
            return traces[m.Session].Where(t=>t.Seq>=m.First && t.Seq<=m.Last).ToArray();
        }
        void Reports(string name,string a,string b,string c)
        {
            var rows = Get(name);
            for (int i=0;i<3;i++)
            {
                var reports=string.Concat(rows.Select(t=>t.Row(i).Report).Where(side=>side!=Side.None)
                    .Select(side=>side==Side.Left?"L":"R"));
                Require(reports==new[]{a,b,c}[i],$"{name} row={i} got={reports}");
            }
        }
        Reports("sync","","","");
        Reports("light-left","","L","");
        Reports("left-follow","L","L","L");
        Reports("right-follow","R","R","R");
        Reports("right-again","R","R","R");
        Reports("stagger-blink","R","R","");
        Reports("right-no-band","R","R","");
        Reports("right-no-motion","R","R","R");
        Reports("only-motion-support","","","R");
        Reports("same-without-motion","","","");
        Reports("v5-only","","","L");
        Reports("held-once","L","L","L");
        Reports("unready","","","");
        Require(Get("only-motion-support").Any(t=>t.V5.Report==Side.Right &&
            t.V5.Probe.Assisted==1 && t.Motion is { Left.Travel.Mask:3 }), "numeric partial region assist");
        Require(Get("unready").All(t=>!t.Common) && Get("missing-both").Take(4).All(t=>!t.Common), "unavailable");
        var early=Get("same-start-right");
        var blink=Get("same-start-blink");
        Require(early.Take(6).Select(t=>(t.A4.Report,t.L3.Report,t.V5.Report))
            .SequenceEqual(blink.Take(6).Select(t=>(t.A4.Report,t.L3.Report,t.V5.Report))) &&
            blink[5].V5.Report==Side.Right,"same opening can give same false event");
        Require(Get("right-follow").First(t=>t.A4.Report==Side.Right).A4.Probe.Active &&
            Get("right-follow").Any(t=>t.V5.End && t.V5.Rearmed) &&
            Get("right-follow").Any(t=>t.A4.End && t.A4.Rearmed),"observed recovery");
        Console.WriteLine("PASS events independent scores, missing band, assisted V5, abstention, recovery, no repeated hold");
    }
}
