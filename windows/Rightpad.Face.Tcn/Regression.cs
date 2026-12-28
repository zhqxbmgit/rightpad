using Rightpad.Face.Binocular;
using static Rightpad.Face.Binocular.Intent;

namespace Rightpad.Face.Tcn;

internal static partial class Checks
{
    private static Phase Parse(char ch)=>ch switch
    {
        'N'=>Phase.Rest,'L'=>Phase.Left,'R'=>Phase.Right,'a'=>Phase.ReleaseLeft,'b'=>Phase.ReleaseRight,
        'm'=>Phase.Moving,'X'=>Phase.Block,'?'=>Phase.Uncertain,_=>throw new InvalidDataException("Phase")
    };
    private static void Cycles()
    {
        void Check(string stream,string expected,int dt=23000)
        {
            var c=new Cycle();
            string starts="";
            long t=1_000_000;
            foreach(char ch in stream)
            {
                t+=dt;
                if(ch=='|'){c.Break();continue;}
                var d=c.Receive(t,Parse(ch));
                if(d.Start!=None)starts+=d.Start==Left?'L':'R';
            }
            Require(starts==expected,$"Cycle {stream[..Math.Min(46,stream.Length)]} expected {expected} got {starts}");
            c.Break();
            Require(c.Idle,"Cycle after loss");
        }
        Check("LLLNNRRR","R");
        Check("NNLLLaaammmLLL","LL");
        Check("NNRRRbbmmRRRbbmmLLLaammRRR","RRLR");
        Check("NNLLLaaammmRRRbbbmmmLLL","LRL");
        Check("NNLLLaaaNmmRRRbbb?NmmLLL","LRL");
        Check("NNmXm?LLL?LaaaammmmRRRRbbbbmLLLLLL","RL");
        Check("NNXLLLaaammLLL","L");
        foreach(string s in new[]{"XLLLaaammRRR","NN|XLLLaaammRRR","NNXLLaaammRRR",
            "NNXLLLbbbmmRRR","NNXLLLaammRRR","NNXLLLaaamRRR","NNXLLLaaaRRRRR",
            "NNXLLLaaam?mRRR","NNXLLLaaammXRRR","NNXLLLaaa|mmRRR","NNXLLLaaa?LLL"})
            Check(s,"");
        Check("NNLLLRRRR","L");
        Check("NNRRRaaammmLLL","R");
        Check("NNRRRbbRRRRRRRR","R");
        Check("NNRRRbmmRRRRRRRR","R");
        Check("NNRRRXXbbbmmRRR","R");
        Check("NNRRRbbmmRRRRRRRRRRR","R",16000);
        Check("NNRRRbbmmRRR","R",17142);
        Check("NNRRRbbmmRRR","RR",17143);
        Check("NNRRRbbmmLLL","RL",16000);
        Check("NNLLLaaa"+new string('m',24)+"RRR","L");
        Check("NNLLL"+new string('L',5000),"L");
        foreach(string s in new[]{"NNLLXRRRR","NNXRLLL","NNRXLL","NNLL?LL","NNLL|LLL","NLLL",
            "NNLLRRRR","NNXaaammmLLL","NNXXXLLL","NNLLmLL","NNRRbbRR","NNRR?RR"})Check(s,"");
        long count=0;
        foreach(int dt in new[]{16667,25000,40000})
        {
            // An uninterrupted hold with uncertainty, brief weakening,
            // veto or a bare return can never become a second closure.
            foreach(var side in new[]{Left,Right})
            for(int code=0;code<15625;code++)
            {
                var c=new Cycle();
                long tick=dt;
                int total=0;
                void Step(Phase p)
                {
                    if(c.Receive(tick,p).Start!=None)total++;
                    tick+=dt;
                    count++;
                }
                Step(Phase.Rest);Step(Phase.Rest);
                for(int k=0;k<3;k++)Step(side==Left?Phase.Left:Phase.Right);
                int v=code;
                for(int k=0;k<6;k++,v/=5)
                    Step(Parse((side==Left?"L?XaR":"R?XbL")[v%5]));
                Require(total==1,"Duplicate or direct reversal");
            }
        }
        Console.WriteLine($"PASS {count} phase steps, sustained closure, direct reversal, release and veto");
    }
    private static void GuideChecks(Clip clip)
    {
        var prompts=Prompt.Plan();
        Require(prompts.Length==24 && prompts.Select(p=>p.Group).Distinct().Count()==24 &&
            prompts.GroupBy(p=>p.Pass).All(p=>p.Select(c=>c.Cue).Distinct().Count()==8) &&
            prompts.Count(p=>p.Check)==8,"Group partition");
        var pair=new float[EyeCrop.Pair];
        clip.Frames[0].Expand(pair);
        int seen=0;
        foreach(var q in prompts)
        {
            using var guide=new GuideClip(q,0);
            for(int i=1;i<=143;i++)guide.Add(new(1,i,i*25000,i,i%3),i*25000,pair);
            Require(guide.Complete(3600000,q.Check,(cue,t,p)=>
            {
                Require(cue==q && t>0 && p.SequenceEqual(pair),"Clip ownership");
                seen++;
            }) && guide.Empty && !guide.Complete(3600000,q.Check,(_,_,_)=>{}),"Single use");
        }
        for(int mode=0;mode<4;mode++)
        {
            using var guide=new GuideClip(prompts[0],0);
            for(int i=1;i<=143;i++)
            {
                if(mode==0 && i is >=40 and <=43)continue;
                guide.Add(new(1,i,i*25000,mode==1 && i==28?27:i,i%3),i*25000,pair);
            }
            Require(!guide.Complete(mode==2?3400000:3600000,mode==3,(_,_,_)=>throw new InvalidOperationException())
                && guide.Empty,"Invalid, incomplete or cross-partition clip");
        }
        Array.Clear(pair);
        Require(seen==3432,"Group count");
        Console.WriteLine("PASS guided 24 whole clips, label isolation, interruption and cleanup");
    }
    private static void RunRegression(Fixtures f)
    {
        Cycles();
        GuideChecks(f.Clips[0]);
    }
}
