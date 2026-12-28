using System;
using System.IO;
using Rightpad.Face.ExposureStudy;

namespace Rightpad.Face.NightStudy;

internal static class LimitChecks
{
    private static void Require(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("night limit fixture " + reason);
    }

    private static void Reject(Action invalid)
    {
        try { invalid(); }
        catch(InvalidDataException) { return; }
        throw new InvalidDataException("night limit mismatch accepted");
    }

    private static FrameExposure Frame(double? ms,uint? iso)=>new(ms,iso,null,null);
    private static ControlExposure Poll(bool? raw,bool? auto)=>new(raw,null,auto,20,true,6400,0);
    private static RateReport Rate(int frames)=>new(50,50,1,frames,0,0,default,default);

    internal static void Run()
    {
        var limits=new Limits();
        void Add(int n,double? ms,uint? iso)
        {
            for(int i=0;i<n;i++) limits.Add(Frame(ms,iso),20);
        }

        // Identical exposure and ISO distributions, with and without overlap.
        Add(100,20,6400);
        Add(100,8,800);
        var together=limits.Read(Rate(200),[]);
        limits.Clear();
        Add(100,20,800);
        Add(100,8,6400);
        var apart=limits.Read(Rate(200),[Poll(true,true)]);
        Require(together.BothHigh==100 && apart is {Paired:200,NearPeriod:100,BothHigh:0} &&
            together.Finding.Contains("未过半") && apart.Finding==together.Finding,"staggered ISO");

        limits.Clear();
        Add(100,20,null);
        Add(100,null,6400);
        var missing=limits.Read(Rate(200),[Poll(true,true)]);
        Require(missing is {Paired:0,NearPeriod:100,BothHigh:0,Mode:"自动"} &&
            missing.Finding.Contains("不足"),"no substitution");
        string Mode(params ControlExposure[] polls)=>limits.Read(Rate(200),polls).Mode;
        Require(Mode(Poll(null,null))=="未知" && Mode(Poll(false,null),default)=="手动" &&
            Mode(Poll(true,false))=="冲突" && Mode(Poll(true,null),Poll(null,false))=="冲突" &&
            Mode(Poll(null,true),Poll(null,false))=="更改","exposure controls");

        limits.Clear();
        Add(139,18,6400);
        Require(limits.Read(Rate(139),[]).Finding.Contains("不足"),"sparse but fully paired");
        Add(1,20.1,6401);
        var edge=limits.Read(Rate(200) with {MissingSource=30,RepeatedSource=30},[]);
        Require(edge is {BothHigh:140,OverPeriod:0} && edge.Finding.Contains("ISO 高") &&
            edge.Finding.Length<=17,"inclusive 70 percent and rounding allowance");
        Require(limits.Read(Rate(201) with {MissingSource=61},[]).Finding.Contains("不足"),
            "sparse relative to deliveries");
        Add(1,Math.BitIncrement(20.1),6400);
        Add(1,Math.BitDecrement(18d),6400);
        Add(1,19,6399);
        var over=limits.Read(Rate(143),[]);
        Require(over is {NearPeriod:141,BothHigh:140,OverPeriod:1} &&
            over.Finding.Contains("超过"),"separate overrun and low ISO");

        limits.Clear();
        Add(100,18,6400);
        Add(40,18,6399);
        Add(60,null,null);
        var partial=limits.Read(Rate(200),[]);
        Require(partial.BothHigh==100 && partial.Finding=="多数帧曝光接近帧周期",
            "majority against fresh frames");

        limits.Clear();
        Add(100,20,800);
        Add(40,8,800);
        Add(60,null,800);
        Require(limits.Read(Rate(200),[]).Finding.Contains("无法判断"),"unknown half");

        foreach(int fps in new[]{30,60})
        foreach(bool fractional in new[]{false,true})
        {
            limits.Clear();
            uint d=fractional?1001u:1u,n=(uint)fps*(fractional?1000u:1u);
            var rate=new RateReport(fps,n,d,2,0,0,default,default);
            double threshold=900d*d/n;
            limits.Add(Frame(threshold-.0001,6400),rate.FrameMs);
            limits.Add(Frame(threshold,6400),rate.FrameMs);
            Require(limits.Read(rate,[]) is {Paired:2,NearPeriod:1,BothHigh:1},
                "integer or fractional period");
        }
        Reject(()=>limits.Read(Rate(2),[]));
        limits.Clear();
        Reject(()=>limits.Add(Frame(double.NaN,100),20));
        Reject(()=>limits.Add(Frame(20,uint.MaxValue),20));
        Reject(()=>limits.Read(Rate(1),[]));
        Require(limits.Read(Rate(0),[]) is {Paired:0,NearPeriod:0,BothHigh:0,OverPeriod:0},"clear");
        Console.WriteLine("PASS exposure pairing, control modes, coverage, integer and fractional boundaries");
    }
}
