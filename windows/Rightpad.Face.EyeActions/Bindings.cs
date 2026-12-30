global using System.IO;
global using Rightpad.Face.Binocular;
global using Rightpad.Face.Core;
#if !TCN_ACTIONS
global using Rightpad.Face.PersonalFit;
#endif
global using static Rightpad.Face.Binocular.Intent;
global using static Rightpad.Face.Core.TriggerMode;

namespace Rightpad.Face.EyeActions;

// Duration belongs to the output policy. No legacy eye strength or sensitivity input.
internal sealed record Binding(FaceBinding? Key=null, bool Enabled=false, TriggerMode Mode=Tap,
    int DelayMs=0, int TapMs=25)
{
    internal bool Valid => (Key?.Valid ?? !Enabled) && Enum.IsDefined(Mode)
        && DelayMs is >=0 and <=1000 && TapMs is >=1 and <=200;
}

internal sealed record Plan(Binding LeftEye, Binding RightEye, FaceSafety Safety)
{
    internal static readonly Plan Empty=new(new(),new(),new());
    internal static readonly Plan DefaultTaps=new(new(new(BindingKind.Xbox,"A"),true,Tap),
        new(new(BindingKind.Xbox,"B"),true,Tap),new());
    internal bool Valid => LeftEye?.Valid==true && RightEye?.Valid==true && Safety?.Valid==true &&
        (LeftEye.Key==null || LeftEye.Key!=RightEye.Key);
    internal Binding this[Intent side]=>side switch {
        Left=>LeftEye, Right=>RightEye, _=>throw new ArgumentOutOfRangeException(nameof(side))
    };
    internal Plan Set(Intent side,Binding value)=>side switch {
        Left=>this with {LeftEye=value}, Right=>this with {RightEye=value},
        _=>throw new ArgumentOutOfRangeException(nameof(side))
    };
}

internal enum Phase { Paused, Running, Faulted, Closed }
internal enum Cause {
    None, Ready, Press, Relaxed, Conflict, Unlock, TapEnd, Rebound, ReleasedAll, Paused,
    FocusLost, TargetLost, Missing, Expired, InvalidFrame, CoveredTooLong, MouseTimeout,
    Device, Worker, Channel, Control, Heartbeat, NoProgress, Clock, Prediction, Timer, Closed
}
// Target is a session-local continuity token. Only explicit, verified same-target cover permits grace.
internal enum Sight { Unknown, Visible, Covered, Lost, Unreliable }
internal readonly record struct VersionTag(long Run,long Revision);
#if !TCN_ACTIONS
internal readonly record struct Frame(VersionTag Version,Ticket Key,long Target,Sight Sight,Scores Scores);
#endif
internal readonly record struct Request(VersionTag Version,long Candidate);
internal readonly record struct Owner(long Id,Intent Eye,FaceBinding Key,TriggerMode Mode,long Since,
    long TapUntil,long MouseUntil);
internal readonly record struct Change(long Sequence,VersionTag Version,long Holder,Intent Eye,FaceBinding Key,
    bool Down,long At,Cause Cause,long Since);
internal readonly record struct View(VersionTag Version,Phase Phase,Plan Plan,Cause Reason,
    long Target,Request? Confirmation,bool NeedConfirmation,long CoverUntil,Intent Light,
    Owner? LeftOwner,Owner? RightOwner,long Changes,Change? Last,long Due)
{
    internal Owner? Owned(Intent side)=>side switch {
        Left=>LeftOwner, Right=>RightOwner, _=>throw new ArgumentOutOfRangeException(nameof(side))
    };
    internal bool Any=>LeftOwner.HasValue || RightOwner.HasValue;
}
