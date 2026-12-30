global using Review=Rightpad.Face.Portable.Review;
global using Rightpad.Face.Binocular;
global using Rightpad.Face.Tcn;
global using Rightpad.Face.Portable;
global using Rightpad.Face.TcnTrial;
global using static Rightpad.Face.Ease.Program;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Rightpad.Face.Ease
{
    internal static class Program
    {
        internal static void Require(bool value,string why="contract")
        {
            if(!value)throw new InvalidDataException(why);
        }
        private static int Main(string[] args)
        {
            CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
            if(args is not ["--verify" or "--diagnose" or "--compare" or "--final"] || !Environment.Is64BitProcess ||
                Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
                !Regex.IsMatch(AppContext.BaseDirectory,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-ease-r[1-9][0-9]*\\candidate\\(check|once)\\\z"))
                return 64;
            bool generated=args[0]=="--verify";
            if(generated==PersonalFit.Host.Claimed)return 64;
            try
            {
                if(generated){Replay.Test();Coach.Test();return 0;}
                if(Environment.GetEnvironmentVariable("RIGHTPAD_EASE")!=args[0] ||
                    !Console.IsOutputRedirected || !Console.IsErrorRedirected)return 64;
                Environment.SetEnvironmentVariable("RIGHTPAD_EASE",null);
                using var lesson=new Lesson();
                lesson.Load(false);
                var dev=Replay.Current(lesson,lesson.Development);
                if(args[0]=="--diagnose")
                {
                    Replay.Diagnose(lesson.Development,dev);
                    Coach.Profile(lesson.Development);
                }
                else Comparison.Run(lesson,dev,args[0]=="--final");
                lesson.VerifySource();
                Console.WriteLine(lesson.Held.Count==0?"PASS development-only replay":"PASS independent replay, source unchanged");
                return 0;
            }
            catch(Exception ex)
            {
                Console.Error.WriteLine(generated?ex.ToString():"STOP "+ex.GetType().Name);
                return 1;
            }
        }
    }

    internal sealed class Lesson : IDisposable
    {
        internal readonly LocalStore Store;
        internal readonly LessonInfo Info;
        internal readonly Guid Version;
        private readonly string digest;
        internal readonly List<Clip> Development=[],Held=[];
        internal Lesson()
        {
            Store=LocalStore.Open(@"C:\rightpad-personal\face",@"C:\rightpad",@"C:\rightpad-artifacts");
            Guid session=Store.Sessions().Single();
            Info=Store.Inspect(session,false);
            Require(Info.CapturedUtc>=new DateTime(2026,12,29,3,20,28,DateTimeKind.Utc) &&
                Info.CapturedUtc<=new DateTime(2026,12,29,3,22,06,DateTimeKind.Utc));
            using var model=Store.OpenCurrent(Family.Tcn);
            Version=model.Info.Id;
            digest=model.Info.PayloadSha256;
        }
        internal void Load(bool check)
        {
            var list=check?Held:Development;
            Require(list.Count==0 && (!check || Development.Count==16));
            foreach(var p in Recorder.Plan.Where(x=>x.Check==check))
            {
                var split=check?Partition.Independent:Partition.Train;
                var record=Info.Clips[p.Group];
                Require(p.Check==(p.Group>=16) && record.Cue==p.Cue.ToString() && record.Split==split &&
                    record is {Excluded:Omission.None,Encoding:Pixels.AlignedGrayFloat});
                var rows=Store.LoadClip(Info.Id,p.Group,split);
                try
                {
                    var clip=new Clip(p);
                    list.Add(clip);
                    foreach(var row in rows)
                    {
                        var pixels=new float[EyeCrop.Pair];
                        row.ToNetwork(pixels);
                        clip.Add(row.RelativeUs,pixels,row.Values.Span);
                    }
                }
                finally {foreach(var row in rows)row.Dispose();}
            }
            Require(list.Count==(check?8:16));
        }
        internal void VerifySource()
        {
            using var model=Store.OpenCurrent(Family.Tcn);
            Require(model.Info.Id==Version && model.Info.PayloadSha256==digest &&
                Store.Inspect(Info.Id,false).Clips.SequenceEqual(Info.Clips));
        }
        public void Dispose()
        {
            foreach(var c in Development.Concat(Held))c.Dispose();
        }
    }

    internal readonly record struct Quality(double Mean,double Deviation,double Edge,double Clipping)
    {
        internal static Quality Read(ReadOnlySpan<float> gray)
        {
            double sum=0,sq=0,energy=0,clip=0;
            for(int i=0;i<gray.Length;i++)
            {
                double a=gray[i];
                sum+=a;sq+=a*a;
                if(a<=2 || a>=253)clip++;
                if(i>=EyeCrop.Width && i%EyeCrop.Width!=0)
                    energy+=Math.Abs(a-gray[i-1])+Math.Abs(a-gray[i-EyeCrop.Width]);
            }
            double mu=sum/gray.Length,sd=Math.Sqrt(Math.Max(0,sq/gray.Length-mu*mu));
            return new(mu,sd,energy/(2*gray.Length),clip/gray.Length);
        }
    }

    internal sealed record Frame(long Us,float[] Pixels,Quality Left,Quality Right);
    internal sealed class Clip(Prompt prompt) : IDisposable
    {
        internal Prompt Prompt {get;}=prompt;
        internal List<Frame> Rows {get;}=[];
        internal void Add(long us,float[] pixels,ReadOnlySpan<float> gray)
        {
            Require(Contract.ValidImage(pixels) && gray.Length==EyeCrop.Pair);
            Rows.Add(new(us,pixels,Quality.Read(gray[..EyeCrop.Size]),Quality.Read(gray[EyeCrop.Size..])));
        }
        public void Dispose(){foreach(var row in Rows)Array.Clear(row.Pixels);Rows.Clear();}
    }
}
