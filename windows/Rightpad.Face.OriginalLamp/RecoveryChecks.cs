using Rightpad.Face.Binocular;
using Rightpad.Face.GameCheck;
using static Rightpad.Face.GameCheck.Controller;
using static Rightpad.Face.Binocular.Intent;

namespace Rightpad.Face.PersonalFit;

internal static partial class Checks
{
    private static void RecoveryChecks()
    {
        (LampStats A,SameView T) Run(ReadOnlySpan<char> seq,int spacing=25_000,string open="NNNNNNNN")
        {
            long t=1_000_000,n=0;
            var a=new Signals();
            var raw=new LampStats();
            var test=new SameView();
            foreach(char c in open)
            {
                var s=Example(c);
                test.Reference.Preview(t+=25_000,s,Decisions.Decide(s));
            }
            test.Confirm();
            Require(test.Motion.Light==None && test.Motion.Starts==0,"No preview priming");
            foreach(char c in seq)
            {
                t+=c=='!'?125_000:spacing;
                var key=new Ticket(1,++n,t,n,(int)(n%3));
                if(c=='|')
                {
                    a.Receive(key,t,Evidence.Missing);
                    test.Lost(false);
                    raw.Lost(false);
                    continue;
                }
                var scores=Example(c=='!'?'R':c);
                var e=Decisions.Decide(scores);
                int prior=a.Starts;
                var light=a.Receive(key,t,e);
                raw.Observe(key,t,scores,e,light,a.Starts);
                test.Observe(key,t,scores,e,raw,a.Starts!=prior);
                test.Present(light);
                Require(test.Motion.Light==None ||
                    test.Motion.Light==Left && e==Evidence.Left ||
                    test.Motion.Light==Right && e==Evidence.Right,"Only firm signals can light");
            }
            a.Stop();
            raw.Seal(t-1_000_000,a.Starts);
            test.Seal(t-1_000_000,raw);
            Require(test.Valid && test.Empty && test.Motion.Denied[(int)RecoveryBlock.Other]==0,
                $"Same frames and totals {seq[..Math.Min(seq.Length,48)].ToString()} A={raw.Valid} E={test.Adapt.Counts.Valid} F={test.Full.Counts.Valid} light={test.Motion.Starts} blocked={test.Motion.Denied.Sum()} pairs={raw.Strong.Sum()}");
            return (raw,test);
        }
        void Expect(string seq,int original,int adapted,int full,int interval=25_000,string open="NNNNNNNN")
        {
            var (a,t)=Run(seq,interval,open);
            Require(a.Left+a.Right==original && t.Adapt.Starts==adapted && t.Full.Starts==full,
                $"Recovery sequence {seq} expected {original},{adapted},{full} got {a.Left+a.Right},{t.Adapt.Starts},{t.Full.Starts}");
        }

        // Preview medians actually change the rule. Too little trustworthy
        // evidence, sustained closure or veto-heavy previews cannot lower it.
        Expect("ppppLL",0,1,1,open:"nnnnnnnn");
        Expect("ppppLL",0,0,0);
        foreach(var profile in new[]{"","NNNN","RLRLRLRL","XXXXXXXX","NNNNNXXXXXXXXXXXX"})
            Expect("nnnnnLL",0,0,0,open:profile);
        Expect("LL",0,0,0);
        Expect("NNRR",1,1,1);
        Expect("nnnnnRR",0,1,1);
        Expect("NNRRnnnnRR",1,2,2);
        Expect("NNRRmmmmRR",1,1,2);
        Expect("NNLLmmmmRRmmmmLL",1,1,3);
        Expect("NNLLmmmmRRmmmmLL",1,1,1,open:"XXXX");
        Expect("NNLLNNRRNNLL",3,3,3);
        Expect("NNLLNLL",1,1,1);
        Expect("NNLLNNLL",2,2,1);
        Expect("NNLLNNLL",2,2,1,40_000);
        Expect("NNLLNNLL",2,2,2,40_001);
        Expect("NNRRnnRRRRRRRRRRRRRR",1,2,1);
        Expect("NNRRnnnnRR",1,2,1,16_667);
        Expect("NNRRnnnnnnnnRR",1,2,2,16_667);
        Expect("NNRRmmmmmRR",1,1,1,16_667);
        Expect("NNRRmmmmmmmRR",1,1,2,16_667);
        Expect("NNRRmmRR",1,1,1);
        Expect("NNRRnnnnnnnnLLLLNNNNRR",2,3,3);
        Expect("NNRR"+new string('R',1500),1,1,1);
        Expect("NNRR"+new string('r',12)+"RRRR",1,1,1);
        Expect("NNRR"+new string('?',20)+"RRRR",1,1,1);
        Expect("NN"+new string('u',11)+"RR",0,0,1);
        Expect("NN"+new string('u',11)+"LL",0,0,0);
        Expect("NN"+new string('u',17)+"RR",0,0,0);
        Expect("NN"+new string('?',11)+"RR",0,0,0);
        Expect("NNR!R",0,0,0);
        Expect("NNR|RR",0,0,0);
        Expect("NNRR|RRNNLL",2,2,2);
        Expect("NNRR||RRNNLL|LLNNRR",3,3,3);
        foreach(string seq in new[]{"NNXRR","NNLXXR","NNLXR","NNRXLL","NNXXNNXNN","NNRLL","NNLRR",
            "NNRXmmmmLL","NNXmmmmRR","NNNNLRNN","NNNNR?RNN","nnnnLXLL","nnnRXRR",
            "NNRNNLNNRNN","NNL??XRR","NNXLRX","NNXnRR","NNR|RNN"})
            Expect(seq,0,0,0);
        var (refLamp,study)=Run("NNRRmmmmRRnnnnnLLNNNNNRR");
        Require(refLamp.Right==2 && study.Full.Counts is {Left:1,Right:3} &&
            study.Motion.Relative==1 && study.Full.Added.Sum()==2 && study.Full.Lost.Sum()==0 &&
            study.Full.Recovered.Sum()==2 && study.Full.Close==0 &&
            study.Full.Totals().Split(',').Length==21 && study.Totals().Contains(" denied="),"Matched gains");
        Console.WriteLine("PASS preview reference, recovery, veto, duplicate and loss protections");

        char[] row=new char[8];
        row[0]=row[1]='N';
        foreach(int spacing in new[]{16_667,40_000,75_000})
        for(int code=0;code<15_625;code++)
        {
            int k=code;
            for(int j=2;j<8;j++){row[j]="NX?LR"[k%5];k/=5;}
            var (a,t)=Run(row,spacing);
            // No near-natural evidence in this alphabet. No additional trigger
            // is possible, including after veto, reversal and an isolated frame.
            Require(t.Full.Added.Sum()==0 && t.Adapt.Added.Sum()==0 && t.Adapt.Lost.Sum()==0 &&
                t.Full.Close==0 && t.Full.Starts<=a.Left+a.Right,"No manufactured action");
        }
        var rng=new Random(838);
        const string symbols="NNnnnnpppmm?X!|LRRRLLLuv";
        foreach(int spacing in new[]{16_667,25_000,33_333,40_000,75_000})
            Run(new string(Enumerable.Range(0,3600).Select(_=>symbols[rng.Next(symbols.Length)]).ToArray()),spacing);
        Console.WriteLine("PASS three-way comparison, 375000 frames, independent release, 18000 mixed steps");
    }

    // Simulate a confirmation during a prediction, without a device or model.
    private static void LatePreview()
    {
        long now=1_000_000,seq=0;
        var pixels=new float[EyeCrop.Pair];
        for(int i=0;i<pixels.Length;i++) pixels[i]=i%2;
        using var blocked=new ManualResetEventSlim();
        using var unblock=new ManualResetEventSlim();
        Scores Predict(ReadOnlySpan<float> pair)
        {
            if(seq==11) {blocked.Set();Require(unblock.Wait(3000),"Resume preview");}
            return Example(seq>10?'L':'N');
        }
        using var run=new FitRun((_,_,stop)=>Task.Delay(Timeout.Infinite,stop),Predict,()=>now);
        void Submit()
        {
            now+=32_000;
            var key=new Ticket(1,++seq,now-1,seq,(int)(seq%3));
            var site=new Location(key,EyeCrop.Angle,false,true,true,
                new(new(1050,540),new(1120,540)),new(new(880,540),new(950,540)));
            run.Receive(key,site,pixels);
        }
        Require(run.Begin(),"Preview begin");
        for(int i=0;i<10;i++) {Submit();run.Pulse();}
        var job=Task.Run(Submit);
        try
        {
            Require(blocked.Wait(3000) && run.ConfirmPreview(run.Snapshot.Token),"Confirm during preview");
        }
        finally {unblock.Set();job.GetAwaiter().GetResult();}
        Submit();Submit();
        Require(run.Comparison.Reference.Frames==10 && run.Comparison.Reference.Frozen &&
            run.Stats.Classes.Sum()==2 && run.Stats.Left==0 && run.Comparison.Full.Starts==0,"No spillover");
        run.Stop();
        Array.Clear(pixels);
        Require(run.Comparison.Empty && !Vision.Granted && !run.Reportable,"Discard preview and suppress return");
        Console.WriteLine("PASS late preview never arms or mutates a confirmed session");
    }
}
