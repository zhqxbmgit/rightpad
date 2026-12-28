using static Rightpad.Face.Natural.Clock;
using Row=Rightpad.Face.Natural.CandidateReview.Row;
using Side=Rightpad.Face.EyeStudy.Side;

namespace Rightpad.Face.Natural;

internal static class SidePairChecks
{
    private static void Need(bool ok,string reason)
    {
        if(!ok) throw new InvalidDataException("Paired comparison "+reason);
    }

    internal static void Run()
    {
        const Candidate before=Candidate.Aperture,after=Candidate.Agreement;
        const Side l=Side.Left,r=Side.Right,q=Side.None;
        var active=CandidateChecks.Block(_=>(0,0),step:20,age:20,end:5480,mislabeled:-300);
        var quiet=CandidateChecks.Block(_=>(0,0),step:20,age:20,end:5480);
        Row Make(Side group,ObservationPulse[] a,ObservationPulse[] b)
        {
            var data=group==q?quiet:active;
            var flags=Enumerable.Repeat(true,data.Ticks.Length).ToArray();
            var streams=Enum.GetValues<Candidate>().Select(id=>new CandidateStream(flags,flags,
                id==before?a:id==after?b:[])).ToArray();
            return new(new(1,group,data),new(streams,0,0,0,0,0));
        }
        static ObservationPulse P(Side side,int at,int origin)=>new(at/20-1,side,T(origin));
        // The first delivery is exactly 180 ms from the origin. The second
        // arrives later. A different peak in the same block is a separate case.
        var first=P(l,3560,3400);
        var slow=P(l,3580,3400);
        var other=P(l,3960,3800);
        var right=P(r,3560,3400);
        var again=P(r,3960,3800);
        Row[] actions=[
            Make(l,[first],[slow]),Make(l,[first],[other]),
            Make(l,[P(l,3500,3400)],[first]),Make(l,[slow],[first]),
            Make(l,[first],[]),Make(l,[],[first]),
            Make(r,[first],[]),Make(r,[],[first]),
            Make(r,[first,again],[right]),Make(r,[right],[right,again]),
            Make(r,[first],[right,again])
        ];
        var gate=P(l,3000,3000);
        var end=P(r,5480,5300);
        Row[] controls=[
            Make(q,[gate,right],[P(l,3020,3000),first]),
            Make(q,[first],[]),Make(q,[],[first]),
            Make(q,[right],[P(r,3580,3400)]),
            Make(q,[P(l,2980,2900),end],[])
        ];
        var lines=SidePairs.Describe(actions,controls,before,after);
        Need(lines.Length==3 && lines.All(s=>s.StartsWith("paired Aperture->Agreement ")),"summary bound");
        Need(lines[0].Contains("Left soleKeep/Lost/New=4/1/1 sameOrigin=3 slower=2 earlyToLate=1"),
            "same window versus same contraction, slower but still early");
        Need(lines[1].Contains("Right soleKeep/Lost/New=0/1/1") &&
            lines[1].EndsWith("wrong=3/1 multi=1/2 either=2/2"),"mixed, repeated, wrong to repeated");
        Need(lines[2].EndsWith("Left=1/1/2 Right=1/1/0"),
            "match by block, origin and side, include gate, exclude end");

        // Pre-window delivery carry, origin before the window and delivery
        // exactly on the upper bound must not qualify as clean sole results.
        Row[] edges=[
            Make(l,[P(l,2980,2880),first],[first]),
            Make(l,[P(l,3080,2980)],[first]),
            Make(r,[P(r,5460,5300)],[end])
        ];
        var boundary=SidePairs.Describe(edges,[],before,after);
        Need(boundary[0].Contains("soleKeep/Lost/New=0/0/2") &&
            boundary[1].Contains("soleKeep/Lost/New=0/1/0"),"carry, onset and exact cutoff");
        var changed=SidePairs.Describe([],[
            Make(q,[first],[other]),Make(q,[right,right],[right]),
            Make(q,[first with {Origin=null}],[first with {Origin=null}])
        ],before,after);
        Need(changed[2].EndsWith("Left=0/2/2 Right=1/1/0"),"new cancels lost, no reuse or unknown match");
        Console.WriteLine("PASS P3r paired windows, origins, arrival, mixed, natural transitions and boundaries");
    }
}
