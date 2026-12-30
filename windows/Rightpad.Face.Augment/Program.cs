global using Rightpad.Face.Binocular;
global using Rightpad.Face.Tcn;
global using Rightpad.Face.Portable;
global using Review = Rightpad.Face.Portable.Review;
global using static Rightpad.Face.Adapt.Program;
using System.Globalization;
using Rightpad.Face.TcnTrial;
using System.Text.RegularExpressions;

#if AUGMENT_ANALYSIS == AUGMENT_CHECK
#error Choose exactly one isolated build.
#endif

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
        private const string Purpose = "TCN 轻闭方案 B · onset · 第 1、2 轮训练 · 第 3 轮回归";
        internal static void Require(bool ok)
        {
            if (!ok) throw new InvalidDataException("Adaptation replay contract");
        }

        internal static Guid Source(ModelInfo model)
        {
            Require(model.Family == Family.Tcn && model.Purpose == Purpose && model.Parent.HasValue &&
                model.Parent != model.Id && model.TrainingSessions.Length == 1 &&
                model.TrainingSessions[0] != Guid.Empty);
            return model.TrainingSessions[0];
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

        private static string Run(LocalStore store)
        {
            var rows=new EyeFrame[24][];
            try
            {
                LessonInfo lesson;
                var runs=new List<Study>();
                using (var current=store.OpenCurrent(Family.Tcn))
                {
                    lesson=store.Inspect(Source(current.Info),false);
#if AUGMENT_ANALYSIS
                    Require(FirstLesson(lesson.CapturedUtc));
#endif
                    Require(Complete(lesson));
                    foreach(var p in Recorder.Plan)
                    {
                        rows[p.Group]=store.LoadClip(lesson.Id,p.Group,
                            p.Check?Partition.Independent:Partition.Train);
                        Require(rows[p.Group].Length==lesson.Clips[p.Group].Count);
                    }
                    runs.Add(Study.Evaluate("current",rows,current,null));
                }
                Console.WriteLine("COMPLETE current");
                // Predetermine every recipe. No scoring feedback, evaluation
                // tensors, held clips or earlier model is passed to training.
                var training=rows[..16];
                foreach (var name in new[]{"light","mixed","wide"})
                {
                    using (var trial=Trainer.Train(name,training,out var accepted,out var weak))
                    {
                        var run=Study.Evaluate(name,rows,null,trial.Model.Cpu);
                        run.Accepted=accepted;
                        run.Weak=weak;
                        run.Parity=trial.Model.Cpu.LargestError;
                        runs.Add(run);
                    }
                    Console.WriteLine("COMPLETE "+name);
                }
                Require(store.Inspect(lesson.Id,false).Clips.SequenceEqual(lesson.Clips) &&
                    runs.Skip(1).All(x=>x.Accepted.SequenceEqual(runs[1].Accepted) && x.Weak==runs[1].Weak));
                return Study.Report(runs);
            }
            finally
            {
                foreach(var group in rows) if(group!=null)foreach(var frame in group)frame.Dispose();
            }
        }

        private static int Main(string[] args)
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            if (!Environment.Is64BitProcess || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
                Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1")return 64;
            var here=Regex.Match(AppContext.BaseDirectory,
                @"\AC:\\rightpad-artifacts\\test-results\\(20[0-9]{6}-face-portable-r[1-9][0-9]*)\\candidate\\(check|once)\\\z");
            if(!here.Success)return 64;
#if AUGMENT_CHECK
            if(args is not ["--verify"] || here.Groups[2].Value!="check")return 64;
#else
            if(args is not ["--compare"] || here.Groups[2].Value!="once" ||
                Environment.GetEnvironmentVariable("RIGHTPAD_AUGMENT")!=here.Groups[1].Value)return 64;
            Environment.SetEnvironmentVariable("RIGHTPAD_AUGMENT",null);
#endif
            try
            {
                using var mutex=new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
                try { if(!mutex.WaitOne(0))return 65; }
                catch(AbandonedMutexException) {}
                try
                {
                    Trainer.NoGame();
#if AUGMENT_CHECK
                    var store=LocalStore.Generated(Path.Combine(PersonalFit.Host.Scratch,"copies","onset"));
                    Checks.Verify(store);
#else
                    var store=LocalStore.Open(@"C:\rightpad-personal\face",@"C:\rightpad",@"C:\rightpad-artifacts");
#endif
                    string json=Run(store);
#if AUGMENT_CHECK
                    Checks.Validate(json);
#endif
                    Console.WriteLine("SUMMARY "+json);
                    return 0;
                }
                finally {mutex.ReleaseMutex();}
            }
            catch(Exception error)
            {
#if AUGMENT_CHECK
                Console.Error.WriteLine(error);
#else
                Console.Error.WriteLine("STOP "+error.GetType().Name);
#endif
                return 1;
            }
        }
    }
}
