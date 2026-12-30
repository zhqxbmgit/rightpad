global using Rightpad.Face.Tcn;
global using Rightpad.Face.Portable;
global using Review = Rightpad.Face.Portable.Review;
global using static Rightpad.Face.Adapt.Program;
using Rightpad.Face.TcnTrial;

// The shared archive scorer refers to Recorder.Plan. Supply only its original
// prompt table, without including the capture, retention or training paths.
namespace Rightpad.Face.TcnTrial
{
    internal static class Recorder
    {
        internal static readonly Prompt[] Plan = Prompt.Plan();
    }
}

namespace Rightpad.Face.Adapt
{
    internal static class Program
    {
        internal static void Require(bool ok)
        {
            if (!ok) throw new InvalidDataException("Adaptation replay contract");
        }

        internal static bool Complete(LessonInfo lesson)
        {
            var plan = Prompt.Plan();
            return lesson.Clips.Length == plan.Length && plan.All(p => {
                var c = lesson.Clips[p.Group];
                return c.Round == p.Pass+1 && c.Group == p.Group && c.Cue == p.Cue.ToString() &&
                    c.Split == (p.Check ? Partition.Independent : Partition.Train) &&
                    c.Excluded == Omission.None && c.Encoding == Pixels.AlignedGrayFloat && c.Count >= 72;
            });
        }

        internal static bool FirstLesson(DateTime utc) =>
            utc.Kind == DateTimeKind.Utc && utc >= new DateTime(2026,12,29,3,20,28,DateTimeKind.Utc) &&
            utc <= new DateTime(2026,12,29,3,22,06,DateTimeKind.Utc);

        // No model store, no selector and no result-dependent retraining.
        internal static Trial Prepare(LocalStore store,out string summary)
        {
            var lesson=store.Inspect(store.Sessions().Single(),false);
#if DESK_LIVE
            Require(FirstLesson(lesson.CapturedUtc));
#else
            Require(lesson.CapturedUtc==DateTime.UnixEpoch);
#endif
            Require(Complete(lesson));
            var rows=new EyeFrame[24][];
            Trial? active=null;
            try
            {
                foreach(var p in Recorder.Plan)
                {
                    rows[p.Group]=store.LoadClip(lesson.Id,p.Group,
                        p.Check?Partition.Independent:Partition.Train);
                    Require(rows[p.Group].Length==lesson.Clips[p.Group].Count);
                }
                active=Trainer.Train("wide",rows[..16],out var accepted,out var weak);
                var cpu=active.Model.Cpu;
                Require(cpu.Empty && cpu.LargestError<=.0003f &&
                    !Directory.EnumerateFiles(Path.Combine(PersonalFit.Host.Scratch,
                        PersonalFit.Host.Claimed?"teach":"generated-teach"),"*",SearchOption.AllDirectories)
                        .Any(p=>PersonalFit.Host.Claimed || Path.GetFileName(p)!="fixture-errors.txt" || new FileInfo(p).Length!=0));
                var run=Study.Evaluate("wide",rows,null,cpu);
                Require(cpu.Empty && store.Inspect(lesson.Id,false).Clips.SequenceEqual(lesson.Clips));
                run.Accepted=accepted;
                run.Weak=weak;
                run.Parity=cpu.LargestError;
                summary=run.Summary();
                Trainer.NoGame();
                return active;
            }
            catch { active?.Dispose(); throw; }
            finally
            {
                foreach(var group in rows)
                    if(group!=null)foreach(var frame in group)frame.Dispose();
            }
        }
    }

    // Derived from the unchanged 10.2 grid. These checks only gate whether
    // a trial may open. They never alter predictions, lamps or timings.
    internal sealed partial class Study
    {
        internal static bool Coverage(int count,int good,int silent,int watch,int stuck) =>
            count>0 && good*10>=9*count*18 && silent==0 && watch==0 && stuck==0;

        internal string Summary()
        {
            var raw=Range(0,1);
            var held=Range(0,1,true);
            var known=Range(1,51);
            var fresh=Range(52,12);
            var all=Range(1,63);
            var vertical=Range(12,2);
            Require(Plan[12].Name=="vertical-20" && Plan[13].Name=="vertical+20" &&
                recipe=="wide" && Accepted.Length==8 && Parity<=.0003f && verified>=24*72);
            bool Covered(Totals t,int n)=>Coverage(n,t.Good,t.Get("silent"),t.Get("watch"),t.Get("stuck"));
            bool safe=raw.Get("exact")==24 && raw.Good==18 && held.Good==6 &&
                vertical.Good==36 && vertical.Control==0 && vertical.Hazard==0 &&
                Covered(known,51) && Covered(fresh,12);
#if DESK_CHECK
            // Illustrations test the pipeline and counts only. They are not
            // expected to model a person's adaptation or pass a field gate.
            Require(verified==3456 && raw.Get("l")>0 && raw.Get("r")>0);
            Require(Coverage(1,17,0,0,0) && !Coverage(1,16,0,0,0) && !Coverage(1,18,1,0,0) &&
                !Coverage(1,18,0,1,0) && !Coverage(1,18,0,0,1));
            Console.WriteLine($"PASS 3456 generated frames, 64 conditions, CPU repeat, admission controls (illustrations {safe})");
#else
            Require(safe);
#endif
            // Retain aggregate numbers only, never per-frame outputs.
            return string.Join(',',verified,raw.Get("l"),raw.Get("r"),raw.Get("exact"),
                held.Get("exact"),known.Good,fresh.Good,vertical.Get("l")+vertical.Get("r"),
                all.Get("l"),all.Get("r"),all.Get("watch"),all.Get("blink"),all.Get("wrong"),
                all.Get("extra"),all.Get("repeat"),all.Get("interrupt"),all.Get("short"),
                all.Get("stuck"),all.Get("silent"),all.Export()[33],all.Get("twice"),all.Get("switch"));
        }
    }
}
