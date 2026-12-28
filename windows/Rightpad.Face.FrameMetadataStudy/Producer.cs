// Framework x64 with the capture build's actual projection and wire code.
// There is no TinyVideo or camera entry point, only an in-memory map factory.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Rightpad.Face.ExposureStudy;
using Bag = System.Collections.Generic.IReadOnlyDictionary<System.Guid, object>;

internal static class Producer
{
    [DllImport("NativeMaps.dll", ExactSpelling=true, PreserveSig=false)]
    [return: MarshalAs(UnmanagedType.IInspectable)]
    private static extern object MakeView(int sample);

    private static readonly Guid Capture = new("2ebe23a8-faf5-444a-a6a2-eb810880ab5d");
    private static readonly Guid Time = new("16b9ae99-cd84-4063-879d-a28c7633729e");
    private static readonly Guid Iso = new("e528a68f-b2e3-44fe-8b65-07bf4b5a13ff");
    private static readonly FrameExposure Both = new(9.75,875,null,null);
    private static readonly FrameExposure OnlyTime = Both with { Iso=null };
    private static readonly FrameExposure OnlyIso = Both with { ExposureMs=null };
    private static readonly ControlExposure Controls = new(true,-7,true,7.8125,true,550,0);
    private static void Need(bool ok,string label)
    {
        if(!ok) throw new InvalidDataException(label);
    }

    // Independent attribution on immutable, reusable fixtures only. No key
    // enumeration, signed coercion or guessing from a different property bag.
    private static string Kind(Bag? bag,Guid key,out object? item)
    {
        item=null;
        try
        {
            if(bag==null || !bag.TryGetValue(key,out item!)) return "absent";
            return item switch
            {
                Bag=>"map", uint v=>v is 0 or uint.MaxValue ? "invalid":"u32",
                ulong v=>key==Time && (v is 0 or >10_000_000) ? "invalid":"u64",
                long=>"i64", _=>"other"
            };
        }
        catch { return "exception"; }
    }

    private static void Inspect(string name,Bag outer,string route,FrameExposure expected)
    {
        var value=ExposureReader.ReadMetadata(outer);
        string path=Kind(outer,Capture,out object? entry);
        if(entry is Bag bag) path+="/"+Kind(bag,Time,out _)+"/"+Kind(bag,Iso,out _);
        Console.WriteLine("MAP "+name+" "+path+" time="+value.ExposureMs.HasValue+" iso="+value.Iso.HasValue);
        Need(path==route && value==expected,name+" actual="+path+" expected="+route);
    }

    private sealed class Broken(Guid fail) : Dictionary<Guid,object>,Bag
    {
        bool Bag.TryGetValue(Guid key,out object value)
        {
            if(key==fail) throw new COMException("synthetic");
            return base.TryGetValue(key,out value);
        }
    }

    private static Bag[] Project()
    {
        var bags=new Bag[13];
        for(int i=1;i<bags.Length;i++)
        {
            var map=MakeView(i);
            Need(Marshal.IsComObject(map) && map is Bag,"expected a projected map "+i+" "+map.GetType());
            bags[i]=(Bag)map;
        }
        Inspect("full64",bags[1],"map/u64/u32",Both);
        Inspect("full32",bags[2],"map/u32/u32",Both);
        Inspect("no-capture",bags[3],"absent",default);
        Inspect("no-keys",bags[4],"map/absent/absent",default);
        Inspect("wrong-bag",bags[5],"u32",default);
        Inspect("wrong-types",bags[6],"map/i64/u64",default);
        Inspect("sentinels",bags[7],"map/invalid/invalid",default);
        Inspect("time-only",bags[8],"map/u64/absent",OnlyTime);
        Inspect("iso-only",bags[9],"map/absent/u32",OnlyIso);
        Inspect("system-media-bag",bags[10],"map/u64/u32",Both);
        Inspect("root-only",bags[11],"absent",default);
        Inspect("near-period-60",bags[12],"map/u64/u32",new(15.75,6400,null,null));
        Inspect("capture-error",new Broken(Capture),"exception",default);
        Inspect("time-error",new Dictionary<Guid,object>{[Capture]=new Broken(Time){[Iso]=875u}},
            "map/exception/u32",OnlyIso);
        Inspect("iso-error",new Dictionary<Guid,object>{[Capture]=new Broken(Iso){[Time]=97500UL}},
            "map/u64/exception",OnlyTime);
        return bags;
    }

    private static void Segment(BinaryWriter output,Bag[] bags,string test,int fps,int seconds)
    {
        StreamMode mode=new(3840,2160,(uint)fps,1,"NV12");
        var wire=new JointWire(mode,fps);
        var reader=new ExposureReader();
        wire.CheckFormat(mode,mode with {Subtype="BGRA8",Numerator=0,Denominator=0});
        long hz=Stopwatch.Frequency;
        long origin=20*hz;
        Need(wire.RequestSlot(16)==0 && !wire.Measuring,"preview");
        wire.Write(output,1,origin-hz/10,1,new(mode,1,default),null);
        for(int i=-fps;i<seconds*fps;i++)
        {
            long tick=origin+hz+i*hz/fps;
            long us=JointWire.ClockUs(tick);
            long number=2+fps+i;
            int slot=(int)((number-1)%3);
            Need(wire.RequestSlot(32+slot)==slot && wire.Measuring,"confirmed");
            // All sequences begin with one second of warm-up. The 60 Hz
            // frames of each pair are byte-identical through second four.
            int variant=test switch
            {
                "dense"=>i%2==0?1:2,
                "absent"=>3,
                "rejected"=>4+(i+fps)%4, // missing fields, wrong map, wrong types, sentinels
                "near"=>12,
                "late"=>i>=4*fps?1:3,
                "warm"=>i<0?2:4,
                "split"=>i%2==0?8:9,
                "one"=>i==0?10:5,
                "stale"=>i==2 || i==3 ? 1:6,
                "time"=>8, "iso"=>9,
                "last"=>i==4*fps-1?1:7,
                _=>throw new InvalidDataException("unknown fixture")
            };
            long stamp=number*10000;
            if(test=="stale" && i==2) stamp-=10000;
            if(test=="stale" && i==3) stamp=-1;
            var metadata=ExposureReader.ReadMetadata(bags[variant]);
            var frame=new FrameInfo(mode,stamp<0?null:stamp,metadata);
            PollResult? poll=reader.TryReadControls(Controls,us,out var c)?new PollResult(fps,us,us+50,c):null;
            wire.Write(output,number,tick,stamp,frame,poll);
        }
    }

    [MTAThread]
    private static int Main(string[] args)
    {
        if(args.Length!=1 || args[0]!="--fixture") return 64;
        try
        {
            var bags=Project();
#if NIGHT_WATCH
            string file="night.bin";
            int[] rates={60,50,30};
            const int seconds=4;
#else
            string file="joint.bin";
            int[] rates={60};
            const int seconds=15;
#endif
            using var data=new FileStream(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,file),
                FileMode.CreateNew,FileAccess.Write);
            using var output=new BinaryWriter(data);
            foreach(string test in new[]{"dense","absent","late","warm","split","one","stale","time","iso","last","rejected","near"})
                foreach(int fps in rates) Segment(output,bags,test,fps,seconds);
            Console.WriteLine("PASS native projections and generated "+file);
            return 0;
        }
        catch(Exception e) { Console.WriteLine(e); return 1; }
    }
}
