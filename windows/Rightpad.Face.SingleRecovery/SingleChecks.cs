using System.Diagnostics;
using Step=Rightpad.Face.Tcn.Phase;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.EyeActions.Checks;

namespace Rightpad.Face.EyeActions;

internal static class SingleChecks
{
    private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    [STAThread]
    private static int Main(string[] args)
    {
        string here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if(!Environment.Is64BitProcess || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            !Regex.IsMatch(here,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-continuity-r[1-9][0-9]*\\candidate\\simulation\z") ||
            args is not ["--verify"] || Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1") return 64;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        try
        {
            var root=Directory.GetParent(here)!.Parent!.FullName;
            Checks.Run();
            Scenarios.Verify();
            BlinkCases.Verify();
            Illustrated.Verify(root);
            Console.WriteLine("PASS SINGLE complete, single CPU VIDEO, constructed phases, memory only");
            return 0;
        }
        catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }


    // Reuse only a drawing and its CPU mesh as a constructed test pattern.
    // Apply geometry faults to the result and advance the same virtual clock
    // for the session, deadline, crop and click. No live inputs or outputs.
    private sealed class Rig : IDisposable
    {
        internal readonly Session S;
        internal readonly SingleRecovery Lane;
        internal readonly ConfirmationNotice Notice=new();
        internal View V=>S.Read();
        internal RecoveryInfo Info=>S.ContinuityReport();
        internal long Now=1_000_000;
        internal int Calls,Changes,History;
        private readonly byte[] raw;
        private readonly Mesh mesh;
        private long n;
        private Step phase;

        internal Rig(byte[] raw,Mesh mesh,TriggerMode mode=Hold)
        {
            this.raw=raw;
            this.mesh=mesh;
            S=new Session(()=>Now);
            Lane=new SingleRecovery(S,(_,_)=>{Calls++;History++;return phase;},()=>History=0,()=>Now);
            var plan=new Plan(Plan.DefaultTaps.LeftEye with {Mode=mode},
                Plan.DefaultTaps.RightEye with {Mode=mode},new());
            Assert(S.Apply(V.Version,plan) && S.Resume(V.Version),"setup");
            Walk("NNNNNNN");
            Assert(V.Target!=0 && V.Changes==0 && !Notice.Visible,"initial lock");
        }
        internal Loss Feed(char pose='N',double offset=0,bool moveHead=true,int dt=20_000,int cost=0)
        {
            Now+=dt;
            S.Pulse(V.Version);
            var job=Lane.Begin();
            var key=new Ticket(1,++n,Now,n,(int)(n%3));
            phase=pose switch {'N'=>Step.Rest,'L'=>Step.Left,'R'=>Step.Right,'X'=>Step.Block,_=>Step.Uncertain};
            var e=mesh.Eyes with {Key=key};
            var support=mesh.Support;
            if(offset!=0)
            {
                double dx=offset*new Position(e.Right.A,e.Left.B).Span;
                Pixel Move(Pixel p)=>new(p.X+dx,p.Y);
                Corners Shift(Corners c)=>new(Move(c.A),Move(c.B));
                e=e with {Left=Shift(e.Left),Right=Shift(e.Right)};
                if(moveHead && support is {} h)
                    support=new(Move(h.Right),Move(h.Left),Move(h.Bridge),Move(h.Top));
            }
            var observation=pose switch {
                '-'=>new Mesh(new(key,-22,false,false,false,default,default),null),
                '!'=>new Mesh(new(key,-22,false,true,false,default,default),null),
                _=>new Mesh(e,support)
            };
            Now+=cost;
            int count=Calls;
            var result=Lane.Complete(job,new HeldFrame(key,pose is '-' or '!' or 'C'?[]:raw,false),
                pose!='D',observation);
            if(result!=Loss.None)
                Assert(!V.Any && Calls==count && History==0,"failed crop, stale action or prediction");
            Assert(Lane.Empty,"retained pixels");
            if(Notice.Refresh(V))Changes++;
            return result;
        }
        internal void Walk(string poses){foreach(char c in poses)Feed(c);}
        public void Dispose()=>Lane.Dispose();
    }

    internal static void VerifyLane(byte[] raw,Mesh mesh)
    {
        foreach(var mode in new[]{Tap,Hold,Toggle})
        foreach(var (loss,expected) in new[]{('-',Loss.NoFace),('D',Loss.SourceGap),('C',Loss.Crop)})
        {
            using var r=new Rig(raw,mesh,mode);
            r.Walk("LLL");
            Assert(r.V.Any,"memory press");
            Assert(r.Feed(loss)==expected && r.V.Target==0 && r.V.Light==None &&
                r.V.Last is {Down:false} up && up.At==r.Now,"immediate release");
            r.Walk("LLLLXNN?NNNN");
            Assert(r.Info is {Automatic:1,Manual:0} && r.V.Changes==2 && r.History==0 &&
                r.V.Target!=0 && r.Changes==0,"neutral-only recovery");
            r.Walk("LLLNNRR");
            Assert(!r.V.Any && r.V.Changes==2,"old gesture or early trigger");
            r.Feed('R');
            Assert(r.V.RightOwner!=null,"fresh gesture");
            r.Dispose();
            Assert(!r.V.Any && r.S.Summary().Complete,"release on close");
        }
        Console.WriteLine("PASS SINGLE release tap, hold, toggle across blank, source gap, crop; clean history, no replay");

        using(var r=new Rig(raw,mesh))
        {
            r.Walk("LLL");
            Assert(r.Feed('R',.22,false)==Loss.Crop && r.Lane.Guard.BeforeGap==1,"eye-only outlier");
            r.Walk("NNNN");
            Assert(r.Info.Automatic==1 && r.Changes==0,"eye-only recovery");
            r.Walk("NNRRR");
            Assert(r.V.Any && r.Feed('R',.24)==Loss.Jump,"locked jump with no blank");
            r.Walk("NNNNNN");
            Assert(r.V.Confirmation!=null && r.Info.Automatic==1 && !r.V.Any,"jump requires user");
        }
        using(var r=new Rig(raw,mesh))
        {
            r.Walk("LLL-");
            r.Feed('N',.24);
            r.Walk("NNNNNN");
            Assert(r.V.Confirmation!=null && r.Info.Automatic==0 && !r.V.Any,"changed return");
        }
        Console.WriteLine("PASS SINGLE jump while locked or returning blocks auto; isolated eye offset still recovers");

        using(var r=new Rig(raw,mesh))
        {
            r.Walk("LLL!NNN");
            Assert(r.Notice.Visible && r.Changes==1 && r.V.Confirmation!=null,"manual request");
            for(int i=0;i<64;i++)
            {
                r.Notice.Press();
                r.Feed('-');
                Assert(r.Notice.Visible && r.V.Confirmation==null,"mounted but no authority");
                r.Walk("NNN");
                Assert(!r.Notice.Release(r.Lane) && r.Changes==1 && !r.V.Any,"stale press");
            }
            Assert(r.Info.Requests==65,"request churn");
            r.Notice.Press();
            Assert(r.Notice.Release(r.Lane),"pending click");
            r.Walk("-NNNN");
            Assert(r.V.Target==0 && r.Notice.Visible && r.Changes==1,"cancel pending on loss");
            r.Notice.Press();
            Assert(r.Notice.Release(r.Lane),"new click");
            r.Feed(dt:100_000);
            r.Walk("NNNN");
            Assert(r.V.Target==0 && r.Notice.Visible,"expired click");
            r.Notice.Press();
            Assert(r.Notice.Release(r.Lane) && !r.Notice.Release(r.Lane),"once per press");
            r.Feed();
            Assert(r.V.Target==1 && r.Changes==2 && !r.Notice.Visible && !r.V.Any && r.Info.Confirmed==1,
                "fresh frame unlock");
            r.Walk("NNLLL!NNN");
            Assert(r.Changes==3 && r.Notice.Visible && !r.V.Any,"new risk, new notice");
        }
        Console.WriteLine("PASS SINGLE notice 65 requests under one persistent prompt, stale press, late click, new risk");

        foreach(int edge in new[]{499999,500000})
        {
            using var r=new Rig(raw,mesh);
            for(int i=0;i<21;i++)r.Feed('-');
            r.Feed(dt:edge-460_000);
            r.Walk("NNN");
            Assert(edge<500000?r.Info.Automatic==1 && r.Changes==0:
                r.Info.Automatic==0 && r.Notice.Visible,"fixed reacquisition deadline");
        }
        using(var r=new Rig(raw,mesh))
        {
            r.Walk("RRR-NNN");
            r.Feed(dt:19999);
            Assert(r.V.Target==0 && !r.V.Any,"short neutral");
            r.Feed(dt:1);
            Assert(r.Info.Automatic==1 && !r.V.Any,"60ms neutral");
            r.Walk("NNLLL");
            Assert(r.V.Any,"before age");
            Assert(r.Feed('L',cost:100000)==Loss.Stale && !r.V.Any,"stale source");
            r.Walk("NNNNNN");
            Assert(r.Info.Automatic==2 && r.Changes==0,"expired recovery");
        }
        using(var r=new Rig(raw,mesh))
        {
            r.Walk("LLL-NN");
            r.S.Interrupt(Cause.Paused);
            int prior=r.Calls;
            r.Walk("NNNNNN");
            Assert(r.Calls==prior && !r.V.Any && r.V.Phase==Phase.Paused,"no work during pause");
            Assert(r.S.Resume(r.V.Version),"explicit resume");
            r.Walk("NNNNNN");
            Assert(r.V.Target==0 && r.Notice.Visible && r.Info.Automatic==0,"manual on resume");
            r.Notice.Press();
            Assert(r.Notice.Release(r.Lane),"click before worker fault");
            r.S.Interrupt(Cause.Device);
            r.Walk("NNN");
            Assert(!r.V.Any && r.V.Phase==Phase.Faulted && !r.Notice.Visible,"device failure cancels click");
        }
        Console.WriteLine("PASS SINGLE pause, resume, pending click cancelled on device failure");
        Console.WriteLine("PASS SINGLE limits 100ms stale, 499999/500000us, neutral 59999/60000us");
    }
}
