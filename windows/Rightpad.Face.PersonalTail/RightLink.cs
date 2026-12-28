extern alias capture;
using System.Diagnostics;
using System.IO;
using Rightpad.Face.Natural;
using Rightpad.Face.EyeStudy;
using Rightpad.Face.PersonalWindow;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalTail;

internal sealed partial class TailLink
{
    public bool RightOnly { get; }
    private RightCourse? rightCourse;
    private Sample? priorRight;
    private long rightCapture;

    // Only P3t's checked launcher selects this factory. Construction is idle.
    internal static TailLink PrepareRight(string runtime,string work) =>
        new((source,token)=>Task.Run(()=>N.Session.ObservePersonal(runtime,work,source,token)),
            Stopwatch.GetTimestamp,false,rightOnly:true);

    internal static TailLink RightFixture(Func<N.PersonalIngress,CancellationToken,Task> run,Func<long> clock) =>
        new(run,clock,true,rightOnly:true);

    private bool ReceiveRight(N.PersonalReading p,long now,bool usable)
    {
        long at=p.At-start;
        long seq=p.Number-excluded;
        long step=at-(priorRight?.At??0);
        if(!opened || confirmed==0 || start==0 || seq!=(priorRight?.Seq??0)+1 ||
            p.Capture<=rightCapture || step<=0 || step>Clock.T(250) ||
            now-start>Clock.T(RightCourse.DurationMs+500) || seq>4096)
            throw new InvalidDataException("Right stream interrupted");

        bool located=!p.Missing && !p.NoSites && p.Left>=0 && p.Right>=0 && now-p.At<Clock.T(100) &&
            CompareSite(anchorL,p.L.Site)==LocationStop.None && CompareSite(anchorR,p.R.Site)==LocationStop.None;
        if(!located || Interrupted || step>Clock.T(65))
        {
            if(!Interrupted)
            {
                steady=0;
                Interlocked.Exchange(ref brokenSince,p.At);
            }
            steady=NextSteady(steady,located && usable,step);
            if(steady>=4) Interlocked.Exchange(ref brokenSince,0);
        }
        TrialFrame row;
        if(Interrupted)
        {
            var empty=new Sample(seq,at,p.Measured-start,now-start,PersonalTrial.Empty,PersonalTrial.Empty);
            row=new(empty,default,default,p.Missing?BreakReason.NoFace:
                p.NoSites?BreakReason.NoSites:BreakReason.Reacquiring);
        }
        else
        {
            (anchorL,anchorR)=(p.L.Site,p.R.Site);
            // No profiles, image coordinates, squint scores or raw image data
            // enter the right-side comparison.
            static EyeData Eye(double score,N.MeasuredEye e)=>new(score,e.Site.Width,e.Band,null);
            static Supplement Gaps(LocalEvidence x)=>new(null,x.JointWidth,x.A,x.B,x.C);
            var f=new Sample(seq,at,p.Measured-start,now-start,Eye(p.Left,p.L),Eye(p.Right,p.R));
            row=new(f,Gaps(Extra(-1,p.Joint.Left,p.L)),Gaps(Extra(-1,p.Joint.Right,p.R)),BreakReason.None);
            row.Left.Validate();
            row.Right.Validate();
        }
        Samples.ValidateFrame(row.Frame,priorRight);
        rightCourse!.Add(row);
        priorRight=row.Frame;
        rightCapture=p.Capture;
        Interlocked.Exchange(ref last,p.At);
        if(Good(row.Frame)) Interlocked.Exchange(ref lastGood,p.At);
        return true;
    }

    public RightStage PollRight()
    {
        lock(gate)
        {
            if(ending || start==0 || rightCourse==null || stop.IsCancellationRequested)
                throw new InvalidOperationException("No right observation");
            return rightCourse.Poll(Now-start);
        }
    }
    public RightSummary FinishRight(Side[] order)
    {
        lock(gate)
        {
            if(!ending || !Completion.IsCompletedSuccessfully || rightCourse==null || Lost)
                throw new InvalidOperationException("No released right observation");
            return rightCourse.Finish(order);
        }
    }
}
