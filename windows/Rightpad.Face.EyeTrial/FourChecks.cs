using Rightpad.Face.GameCheck;
using static Rightpad.Face.GameCheck.Controller;
using E=Rightpad.Face.Binocular.Evidence;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private static E EvidenceFor(char c)=>c switch {
        'N'=>E.Rest,'X'=>E.Veto,'?'=>E.Reject,'L'=>E.Left,'R'=>E.Right,
        _=>throw new InvalidDataException()
    };

    private static void RuleChecks()
    {
        foreach(int spacing in new[]{16_667,40_000,75_000}) {
            for(int code=0;code<15_625;code++) {
                var signals=new Signals();
                var baseline=new TrialRule(false,false);
                int digits=code;
                for(int i=1;i<=8;i++) {
                    var e=i<=2?E.Rest:EvidenceFor("NX?LR"[digits%5]);
                    if(i>2) digits/=5;
                    long at=1_000_000+i*spacing;
                    int starts=signals.Starts;
                    var side=signals.Receive(new(1,i,at,i,i%3),at,e).Side;
                    var v=baseline.Next(at,e);
                    Require(v.Light==side && v.Start==(signals.Starts==starts?None:side),"A parity");
                }
            }
        }
        void Counts(string sequence,string expected,int step=25_000) {
            var test=new FourWays();
            long t=0;
            foreach(char c in sequence) {
                t+=step;
                foreach(var w in test.Ways) w.Sample(t,EvidenceFor(c),Cue.Rest);
            }
            Require(string.Concat(test.Ways.Select(w=>w.Starts.Sum()))==expected,"Branch "+sequence);
        }
        Counts("NLL","0101"); Counts("NRR","0101");
        Counts("NNL?L","0011"); Counts("NNR?R","0011");
        Counts("NL?L","0001"); Counts("NR?R","0001");
        Counts("NNR?R","0011",40_000);Counts("NNR?R","0000",40_001);
        foreach(string seq in new[]{"NNLRR","NNRLL","NNLXXR","NNLXLL","NNRXRR",
            "NNR??R","NNR?L","NNL","NNXRR","NNL?XLL","NN?????????LL"}) Counts(seq,"0000");
        Counts("NNLL?LL","1111");Counts("NNRRRRRR","1111");Counts("NNLLNNLL","2222");
        Counts("NNLLNLL","1212");
        foreach(var (sequence,reason) in new (string,Block)[]{
            ("NN",Block.NoSide),("NNL",Block.Single),("LL",Block.NotReady),("NLL",Block.OneRest),
            ("NNXLL",Block.Veto),("NN?????????LL",Block.Slow),("NNRLL",Block.Conflict),
            ("NNRR?LL",Block.Rearm)}) {
            var w=new WayTotals("A",false,false);
            long t=0;
            foreach(char c in sequence) w.Sample(t+=25_000,EvidenceFor(c),Cue.LeftEye);
            w.Commit(Cue.LeftEye);
            w.Break();
            Require(w.Miss[0][(int)reason]==1 && w.Miss[0].Sum()==1 &&
                (reason==Block.NoSide || w.Denied[0][(int)reason]==1),"Specific reason "+reason);
        }
        var example=new WayTotals("D",true,true);
        long time=0;
        foreach(var (cue,text) in new[]{(Cue.LeftEye,"NNLLNNLLNNRR"),(Cue.Blink,"NNLL"),
            (Cue.Watch,"NNRR")}) {
            foreach(char c in text) example.Sample(time+=25_000,EvidenceFor(c),cue);
            example.Commit(cue);
        }
        Require(example is {Success:1,Repeat:1,Wrong:1,Blink:1,Quiet:1,Risk:4},"Risk categories");
        var choices=new FourWays().Ways;
        int[] all=[4,4,3,2];
        foreach(var way in choices) {way.Hits[0]=3;way.Hits[1]=3;}
        int Pick()=>FourWays.Recommend(choices,all,0,0);
        Require(Pick()==1,"Baseline tie");
        choices[3].Hits[0]=4;
        Require(Pick()==1,"Small gain");
        choices[3].Hits[1]=4;
        Require(Pick()==4,"Useful gain");
        choices[3].Blink=1;
        Require(Pick()==1,"No trade for blink");
        choices[1].Hits[0]=4;choices[1].Hits[1]=2;choices[0].Wrong=1;
        Require(Pick()==3 && FourWays.Recommend(choices,all,1,0)==0 &&
            FourWays.Recommend(choices,all,0,1)==0,"No weaker side, aborted or divergent recommendation");
        Console.WriteLine("PASS four rules, 375000 A frame checks, 8 reasons, blink, rest, reversal, repeat, ranking");
    }

    private static void GuideChecks(string folder)
    {
        RuleChecks();
        long now=1_000_000,n=0;
        using var p=new Panel([],()=>now,guided:true);
        var s=p.session;
        void Snap(string id) {
            p.Shot(null,780,510);
            p.Shot(Path.Combine(folder,id));
        }
        Snap("07-four-ready");
        Require(p.PowerButton.IsEnabled && !p.buttons["key0"].IsEnabled,"Fixed taps");
        p.state=State.Active;
        p.first=now;
        Require(s.Resume(s.Read().Version),"Guided start");
        p.Render();
        void Frame(char c) {
            now+=25_000;
            var v=s.Read();
            s.Pulse(v.Version);
            Scores scores=c switch {
                'N'=>new(.97,.01,.02,.98),'L'=>new(.04,.93,.03,.01),
                'R'=>new(.03,.03,.94,.03),'?'=>new(.44,.28,.28,.40),
                'X'=>new(.94,.03,.03,.01),_=>throw new InvalidDataException()
            };
            s.Submit(new(v.Version,new(1,++n,now,n,(int)(n%3)),1,Sight.Visible,scores));
        }
        var order=new List<Cue>();
        int l=0,r=0,tick=0;
        string pattern="";
        bool snapped=false;
        string Example(int i)=>i switch {1=>"LL",2=>"XNLL",3=>"L?L",_=>"XNL?L"};
        while(n<2200 && p.state==State.Active) {
            var old=p.guideStep.Cue;
            if(p.AdvanceCue()) break;
            var cue=p.guideStep.Cue;
            if(cue!=old) {
                tick=0;
                if(cue!=Cue.Rest) order.Add(cue);
                pattern=cue switch {
                    Cue.LeftEye=>Example(++l),Cue.RightEye=>Example(++r).Replace('L','R'),
                    Cue.Blink=>"LXXR",_=>""
                };
            }
            if(cue==Cue.LeftEye && !snapped) {
                Snap("08-four-prompt");
                snapped=true;
            }
            int pos=tick++-15;
            Frame(pos>=0 && pos<pattern.Length?pattern[pos]:'N');
            if(n%8==0) p.Display(s.Read());
        }
        Require(p.state==State.Ending && order.SequenceEqual(FourWays.Order) && n is >1800 and <2000,
            "Timed prompt order and automatic stop");
        p.End();
        var study=p.study!;
        Require(p.Reportable && study is {Pick:4,Different:0,Interrupted:0,Valid:true} &&
            study.Ways.Select(w=>w.Success).SequenceEqual(new[]{2,4,4,8}) &&
            study.Ways.All(w=>w.Risk==0) && p.downs==2 && p.ups==2,"Only A can tap, D recommendation");
        Require(p.ResultLine().Contains(" cues=4,4,3,2,0,0,4 A=") &&
            study.Ways.All(w=>w.Numbers().Split(',').Length==40),"Numeric summary");
        Snap("09-four-result");
        p.Click("share");
        Require(!p.shared && !Vision.Granted,"Synthetic grant denied");

        var interrupted=new FourWays();
        long at=1_000_000;
        interrupted.Advance(at);
        interrupted.Advance(at+=FourWays.Prepare);
        interrupted.Break();
        interrupted.Finish();
        Require(interrupted.Valid && interrupted.Pick==0 && interrupted.Interrupted==1 &&
            interrupted.Completed.Sum()==0,"No partial credit");
        Console.WriteLine("PASS 13 prompted intervals, automatic stop, private aggregate only, interruption, four scores");
    }

    private static void FullDrawing(byte[] drawing)
    {
        using var p=new Panel(drawing,guided:true);
        p.Shot(null);
        p.Click("power");
        WaitFor(()=>p.state==State.Done || p.buttons.ContainsKey("confirm"),80);
        Require(p.state==State.Done && p.Reportable && p.live==null && p.study is {Different:0,Valid:true} &&
            p.study.Completed.SequenceEqual(new[]{4,4,3,2}) && !p.shared && !Vision.Granted &&
            p.elapsed is >=46_000_000 and <60_000_000,"Real dispatcher, four-way drawing "+p.fault);
        p.Shot(null);
        p.Click("share");
        Require(!p.shared && !Vision.Granted,"No real return");
        Console.WriteLine("PASS end-to-end timed drawing, one inference stream, 13 prompts, automatic close");
    }
}
