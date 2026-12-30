global using Rightpad.Face.Binocular;
global using Rightpad.Face.Tcn;
global using Rightpad.Face.Portable;
global using static Rightpad.Face.Adapt.Program;
using System.Globalization;
using System.Text.RegularExpressions;

#if ADAPT_ANALYSIS == ADAPT_CHECK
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

        // At most one original clip in memory. The partition is fixed by the
        // schedule. Do not open a parent, a review, another lesson or a list.
        internal static string Run(LocalStore store, CpuReplay model, LessonInfo lesson)
        {
            Require(lesson.Id == Source(model.Info) && Complete(lesson));
            var study = new Comparison();
            foreach (var prompt in Prompt.Plan())
            {
                var rows = store.LoadClip(lesson.Id, prompt.Group,
                    prompt.Check ? Partition.Independent : Partition.Train);
                try
                {
                    Require(rows.Length == lesson.Clips[prompt.Group].Count);
                    study.Compare(model, prompt, rows);
                }
                finally { foreach (var row in rows) row.Dispose(); }
            }
            Require(store.Inspect(lesson.Id,false).Clips.SequenceEqual(lesson.Clips));
            return study.Summary();
        }

        private static int Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            if (!Environment.Is64BitProcess || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
                Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES") != "-1") return 64;
            var here = Regex.Match(AppContext.BaseDirectory,
                @"\AC:\\rightpad-artifacts\\test-results\\(20[0-9]{6}-face-portable-r[1-9][0-9]*)\\candidate\\(Verify|Analysis)\\\z");
            if (!here.Success) return 64;
            try
            {
#if ADAPT_CHECK
                if (args is not ["--verify"] || here.Groups[2].Value != "Verify") return 64;
                Checks.Verify(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,@"..\..\scratch\copies\onset")));
#else
                if (args is not ["--analyze"] || here.Groups[2].Value != "Analysis" ||
                    Environment.GetEnvironmentVariable("RIGHTPAD_ADAPT") != here.Groups[1].Value) return 64;
                Environment.SetEnvironmentVariable("RIGHTPAD_ADAPT",null);
                using var mutex = new Mutex(false,@"Global\Rightpad.EyeTcn.v1");
                try { if (!mutex.WaitOne(0)) return 65; }
                catch (AbandonedMutexException) { }
                string summary;
                try
                {
                    var store = LocalStore.Open(@"C:\rightpad-personal\face",@"C:\rightpad",@"C:\rightpad-artifacts");
                    using var model = store.OpenCurrent(Family.Tcn);
                    var lesson = store.Inspect(Source(model.Info),false);
                    Require(FirstLesson(lesson.CapturedUtc));
                    summary = Run(store,model,lesson);
                }
                finally { mutex.ReleaseMutex(); }
                Console.WriteLine(summary);
#endif
                return 0;
            }
            catch (Exception error)
            {
#if ADAPT_CHECK
                Console.Error.WriteLine(error);
#else
                Console.Error.WriteLine("STOP " + error.GetType().Name);
#endif
                return 1;
            }
        }
    }
}
