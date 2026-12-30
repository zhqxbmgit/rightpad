using Rightpad.Face.Binocular;
using Rightpad.Face.Portable;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.PersonalFit;

// Score the held-out third round by cue sequence. Never attach a cue to a
// frame as truth. A single mixed-side start cannot establish which was missed.
internal sealed class Assessment
{
    private sealed class Counts
    {
        internal int Correct,Missed,Wrong,Unclear;
        internal SideResults Read()=>new(Correct+Missed+Wrong+Unclear,Correct,Missed,Wrong,Unclear);
    }
    private readonly Counts left=new(),right=new();
    private int unexpected,repeated,broken;
    private Counts Side(char action)=>action=='L' ? left : right;

    internal void Add(Cue cue,string starts,int outside)
    {
        unexpected+=outside;
        string expected=cue switch
        {
            Cue.Blink or Cue.Watch=>"",
            Cue.HoldLeft=>"L",
            Cue.HoldRight=>"R",
            _=>cue.ToString()
        };
        if(expected.Length==0){unexpected+=starts.Length;return;}
        bool mixed=cue is Cue.LR or Cue.RL;
        if(!mixed)
        {
            char action=expected[0];
            int same=starts.Count(x=>x==action);
            if(expected.Length==1 && same>1)broken++;
            var side=Side(action);
            int correct=Math.Min(same,expected.Length);
            int wrong=Math.Min(starts.Length-same,expected.Length-correct);
            side.Correct+=correct;
            side.Wrong+=wrong;
            side.Missed+=expected.Length-correct-wrong;
            repeated+=Math.Max(0,same-expected.Length);
            unexpected+=starts.Length-same-wrong;
            return;
        }
        if(starts.Length==2)
        {
            for(int i=0;i<2;i++)
                if(starts[i]==expected[i])Side(expected[i]).Correct++;
                else Side(expected[i]).Wrong++;
        }
        else if(starts.Length==0){left.Missed++;right.Missed++;}
        else
        {
            left.Unclear++;right.Unclear++;
            unexpected+=Math.Max(0,starts.Length-2);
        }
    }

    internal Review Report(Guid version,CheckClip[] used)=>new(Guid.NewGuid(),Family.Tcn,version,
        DateTime.UtcNow,used,left.Read(),right.Read(),unexpected,repeated,broken,
        "r4 check only. Hold breaks count repeated same-side starts in a single hold cue.",null,null);

    internal static Review? TryRun(LocalStore owner,Guid lesson,List<EyeFrame>[] frames,CancellationToken stop)
    {
        var pair=new float[EyeCrop.Pair];
        try
        {
            using var model=owner.OpenCurrent(Family.Tcn);
            var stats=new Assessment();
            var used=new List<CheckClip>();
            foreach(var p in Recorder.Plan.Where(p=>p.Check && frames[p.Group].Count>0))
            {
                used.Add(new(lesson,p.Group,Partition.Independent));
                model.Reset();
                string actions="";
                int outside=0;
                foreach(var frame in frames[p.Group])
                {
                    stop.ThrowIfCancellationRequested();
                    frame.ToNetwork(pair);
                    var result=model.Replay(pair,frame.RelativeUs);
                    if(result.Start==0)continue;
                    if(frame.RelativeUs<Prompt.LeadMs*1000L ||
                        frame.RelativeUs>=(Prompt.LeadMs+Prompt.ActionMs)*1000L)outside++;
                    else actions+=result.Start==(int)Intent.Left?'L':'R';
                }
                stats.Add(p.Cue,actions,outside);
            }
            return stats.Report(model.Info.Id,used.ToArray());
        }
        // Unavailable or incompatible current selection: still allow the
        // independently validated demonstration to be saved by itself.
        catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or
            System.Text.Json.JsonException or InvalidOperationException or
            Microsoft.ML.OnnxRuntime.OnnxRuntimeException or KeyNotFoundException) {return null;}
        finally {Array.Clear(pair);}
    }
}
