using Rightpad.Face.GameCheck;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.EyeActions;

internal sealed partial class Panel
{
    private static void SequenceChecks()
    {
        // Feed exactly the same input to the frozen lamp and all four rules.
        FreeStudy Run(string seq,int spacing=25_000,string blink="XX",bool corrupt=false) {
            var test=new FreeStudy();
            var lamp=new Signals();
            long at=1_000_000,n=0;
            void Send(char c) {
                if(c=='|') {test.Break();lamp=new Signals();return;}
                var key=new Ticket(1,++n,at,n,(int)(n%3));
                var e=EvidenceFor(c);
                int prior=lamp.Starts;
                var side=lamp.Receive(key,at,e).Side;
                test.Sample(key,e,side,lamp.Starts==prior?None:side);
            }
            for(int i=0;i<288;i++,at+=25_000) {
                var step=test.Advance(at);
                Require(step.Phase==(i<120?FreePhase.Watch:i<240?FreePhase.Blink:FreePhase.Settle),"Control clock");
                Send(i>=140 && i-140<blink.Length?blink[i-140]:'N');
            }
            Require(test.Advance(at).Phase==FreePhase.Play,"Self-paced entry");
            foreach(char c in seq) {Send(c);at+=spacing;}
            if(corrupt) test.Sample(new(1,++n,at,n,0),Evidence.Rest,Left,None);
            test.Finish();
            Require(test.Valid && test.Complete && test.Different==(corrupt?1:0) &&
                test.WatchFrames==120 && test.BlinkFrames==120,"Free totals "+seq[..Math.Min(60,seq.Length)]);
            return test;
        }
        var fast=Run("NNLLNRRNLLNRR");
        Require(fast.Pick==2 && fast.Groups.SequenceEqual(new[]{1,0,0,2,1,0}) &&
            fast.Rests[1][1]==2 && fast.Rests[2][1]==1 && fast.Ways[0].Denied[2][(int)Block.OneRest]==3 &&
            fast.Ways[0].StrongDenied[1][(int)Block.OneRest]==2 && fast.Ways[1].AddedClean==3 &&
            fast.Ways[1].Recovered[(int)Block.OneRest]==3 && fast.Ways[1].Both[3]==2 &&
            fast.Ways[1].Both[4]==1 && fast.Ways[2].Switch==0,"One-rest LR and RL recovery");
        var direct=Run("NNLLRR");
        Require(direct.Rests[1][0]==1 && direct.Ways.All(w=>w.Denied[2][(int)Block.Conflict]==1),
            "Switch without release blocked");
        var intact=Run("NNLLNNRRNNLLNNRR");
        Require(intact.Ways.All(w=>w.Both[3]==2 && w.Both[4]==1 && w.Near==0) && intact.Pick==0,
            "Clean switches keep original");
        var partial=Run("NNLL?LL");
        Require(partial.Groups.Sum()==1 && partial.Ways.All(w=>w.Starts[0]==1 &&
            w.StrongDenied[0][(int)Block.Rearm]==1),"A split signal does not count twice");
        var veto=Run("NNLLXLL");
        Require(veto.Groups[5]==1 && veto.Same==0 && veto.Ways.All(w=>w.Denied[3][(int)Block.Veto]==1),
            "Veto fragment without new rest");
        var repeat=Run("NNLLNLLNRRNLLNRR");
        Require(repeat.Pick==0 && repeat.Ways[0].Near==0 && repeat.Ways[1].Tight[1]==1 &&
            repeat.Ways[1].NewTight==1 && repeat.Ways[1].AddedClean==3,"No trade for a close double");
        var twice=Run("NNRRNNRR",40_000);
        Require(twice.Groups[2]==1 && twice.Ways.All(w=>w.Tight[2]==1 && w.NewTight==0) &&
            Run("NNRRNNRR",40_001).Ways.All(w=>w.Near==0),"120 ms inclusive");
        string edge="LL"+new string('N',11)+"RR";
        Require(Run(edge,50_000).Switch==1 && Run(edge,50_001).Groups[0]==2,"600 ms inclusive");
        var joined=Run("NNLLNNR?RNNL?LNNR?R");
        Require(joined.Pick==3 && joined.Ways[2].Joined==3 && joined.Ways[2].AddedClean==3 &&
            joined.Ways[2].Recovered[(int)Block.Single]==3 && joined.SingleEnd[1]==3 &&
            joined.Singles.Sum()==0 && Run("NNL?L",40_001).Singles[0]==2,"One-frame bridge attribution");
        var mix=Run("NNLLNR?RNL?LNR?R");
        Require(mix.Pick==4 && mix.Ways[3].AddedClean==3 &&
            Run("NNLLNR?RNL?LNR?R",blink:"XNLL").Pick==0 &&
            Run("NNLLNR?RNL?LNR?R",corrupt:true).Pick==0,"Combined gains, blink and audit veto");
        var isolated=Run("NNLLNRXNNL");
        Require(isolated.Singles[3]==1 && isolated.SingleEnd[2]==1 && isolated.SingleEnd[4]==1 &&
            isolated.Switch==0,"An isolated opposite frame is not a second gesture");
        var split=Run("NNLL|RRNNL|L");
        Require(split.Interruptions==2 && split.Switch==0 && split.Groups[0]==2 &&
            split.Ways.All(w=>w.Starts.Sum()==1 && w.StrongDenied[1][(int)Block.NotReady]==1),
            "Break clears adjacency and candidates");
        var interrupted=new FreeStudy();
        interrupted.Advance(1_000_000);
        interrupted.Break();
        Require(interrupted.Advance(15_000_000) is {Phase:FreePhase.Watch,Seconds:3},"Rebase controls");
        interrupted.Finish();
        Require(interrupted.Valid && !interrupted.Complete && interrupted.Pick==0,"No partial recommendation");
        var late=new FreeStudy();
        late.Advance(1_000_000);
        late.Advance(4_000_000);
        late.Sample(new(1,1,3_990_000,1,1),Evidence.Rest,None,None);
        late.Sample(new(1,2,4_000_000,2,2),Evidence.Rest,None,None);
        Require(late.WatchFrames==1 && late.BlinkFrames==1,"Late result keeps its capture phase");
        var random=new Random(6903);
        foreach(int interval in new[]{16_667,25_000,40_000,50_000,75_000}) {
            const string symbols="NNNNNN?XLLLRRR|";
            Run(new string(Enumerable.Range(0,14_000).Select(_=>symbols[random.Next(symbols.Length)]).ToArray()),interval);
        }
        Console.WriteLine("PASS free sequences, both switches, close doubles, fragments, negative controls, 70000 randomized steps");
    }

    private static void FreeChecks(string folder)
    {
        SequenceChecks();
        long now=1_000_000,n=0;
        using var p=new Panel([],()=>now,freeMode:true);
        var s=p.session;
        var study=p.free!;
        void Snap(string id) {
            p.Shot(null,780,510);
            p.Shot(Path.Combine(folder,id));
        }
        void Feed(string seq) {
            foreach(char c in seq) {
                now+=25_000;
                var v=s.Read();
                s.Pulse(v.Version);
                p.freeStep=s.FreeProgress();
                Scores scores=c switch {
                    'N'=>new(.97,.01,.02,.98),'L'=>new(.04,.93,.03,.01),
                    'R'=>new(.03,.03,.94,.03),'?'=>new(.44,.28,.28,.40),
                    'X'=>new(.94,.03,.03,.01),'!'=>default,_=>throw new InvalidDataException()
                };
                s.Submit(new(v.Version,new(1,++n,now,n,(int)(n%3)),c=='!'?0:1,
                    c=='!'?Sight.Unreliable:Sight.Visible,scores));
            }
            p.Render();
        }
        Snap("10-free-ready");
        Require(!p.buttons["key0"].IsEnabled && p.PowerButton.IsEnabled && !p.StopButton.IsEnabled,
            "Free fixed taps");
        p.state=State.Active;
        p.first=now;
        Require(s.Resume(s.Read().Version),"Free start");
        Feed(new string('N',300));
        Feed("LLNRRNLLNRRNNLLNNLLNNRRNNRRNN");
        Require(p.freeStep.Phase==FreePhase.Play && p.guideAction?.Text=="自由操作" &&
            p.presses.SequenceEqual(new[]{3,2}) && !p.buttons["key0"].IsEnabled,"Free baseline counts");
        Snap("11-free-play");
        Feed("!NNNNLL");
        Require(p.buttons.ContainsKey("confirm") && s.Comparison.Blocked==1 && study.Interruptions==1,
            "Comparison stops during target loss");
        p.Click("confirm");
        Feed("RRNNLL");
        p.Click("release");
        Feed("RRNNLL");
        p.Deactivate();
        now+=1_000_000;
        Require(s.Read().Phase==Phase.Paused && !s.Read().Any && s.Resume(s.Read().Version),"Paused safely");
        Feed("NNNN");
        p.Click("confirm");
        Feed("NNRR");
        p.Click("stop");
        p.End();
        Require(p.Reportable && study is {Valid:true,Complete:true,Interruptions:3,Different:0,Pick:2} &&
            p.downs==8 && p.ups==8 && study.Ways[0].Starts.Sum()==8 && study.Ways[1].Added==3 &&
            study.Ways[0].Near==2 && !p.shared && !s.Read().Any,"Only accepted frames and clean stop");
        var totals=study.Totals();
        Require(p.ResultLine().EndsWith(totals) && totals.Split(' ')[1].Split(',').Length==45 &&
            study.Ways.All(w=>w.Numbers().Split(',').Length==99),"Free summary schema");
        Snap("12-free-result");
        p.Click("share");
        Require(!p.shared && !Vision.Granted,"No synthetic return");
        Console.WriteLine("PASS free panel, interruption, confirmation, pause, release, sealed private summary");
    }

    private static void FreeDrawing(byte[] drawing)
    {
        using var p=new Panel(drawing,freeMode:true);
        try {
            p.Shot(null);
            p.Click("power");
            WaitFor(()=>p.state==State.Done || p.buttons.ContainsKey("confirm") ||
                p.freeStep.Phase==FreePhase.Play,40);
            Require(p.freeStep.Phase==FreePhase.Play && p.state==State.Active,"Live drawing controls "+p.fault);
            long start=Session.Micros();
            WaitFor(()=>Session.Micros()-start>=1_100_000,3);
            p.Click("stop");
            WaitFor(()=>p.state==State.Done,15);
            Require(p.Reportable && p.live==null && !p.loop.IsEnabled && !p.session.Read().Any &&
                p.free is {Valid:true,Complete:true,PlayFrames:>0,Different:0,Interruptions:0} &&
                !p.shared && !Vision.Granted && !p.PowerButton.IsEnabled,"Free end "+p.fault);
            p.Shot(null);
            p.Click("share");
            Require(!p.shared && !Vision.Granted,"No real submission");
            Console.WriteLine("PASS end-to-end free drawing, one stream, controls, self-paced, clean stop");
        }
        finally {p.live?.Dispose();}
    }
}
