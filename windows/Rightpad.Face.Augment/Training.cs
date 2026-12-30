using System.Diagnostics;
using Rightpad.Face.Adapt;

namespace Rightpad.Face.PersonalFit
{
    internal enum Use { Train, Memory }
    internal static class Host
    {
#if AUGMENT_CHECK
        internal static bool Claimed=>false;
#else
        internal static bool Claimed=>true;
#endif
        internal static Use Mode=>Use.Memory;
        internal static string Scratch=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,@"..\..\scratch"));
    }
}

namespace Rightpad.Face.TcnTrial
{
    // The training transport owns normalized copies. Borrow gray from the
    // same checked frame without making another archive or transmitting IDs.
    internal sealed class Examples : IDisposable
    {
        internal sealed record Sample(long Time,float[] Pair,ReadOnlyMemory<float> Gray);
        internal readonly List<Sample>[] Groups=Enumerable.Range(0,16).Select(_=>new List<Sample>()).ToArray();
        internal int FitCount=>Groups.Count(g=>g.Count>0);
        internal int CheckCount=>0;
        internal void Add(Prompt prompt, EyeFrame[] rows)
        {
            Require(!prompt.Check && prompt.Group==FitCount && prompt.Group<16 &&
                prompt==Recorder.Plan[prompt.Group] && rows.Length is >=72 and <=256);
            long previous=0;
            foreach(var row in rows)
            {
                Require(row.Encoding==Pixels.AlignedGrayFloat && row.RelativeUs>previous &&
                    row.RelativeUs-previous<Ticket.Deadline);
                previous=row.RelativeUs;
                var item=new Sample(previous,new float[EyeCrop.Pair],row.Values);
                Groups[prompt.Group].Add(item);
                row.ToNetwork(item.Pair);
            }
            Require(previous<Prompt.SpanMs*1000L && Prompt.SpanMs*1000L-previous<Ticket.Deadline);
        }
        public void Dispose()
        {
            foreach(var group in Groups)
            {
                foreach(var row in group) Array.Clear(row.Pair);
                group.Clear();
            }
        }
    }

    internal sealed class Review
    {
        internal int Complete,CheckClips,Reason,Weak;
        internal readonly int[] Accepted=new int[8];
        internal void Evaluate(Examples set,Neural cpu,CancellationToken stop)
        {
            stop.ThrowIfCancellationRequested();
            Require(set.Groups.Length==16 && set.FitCount==16 && Complete==16 &&
                CheckClips==0 && cpu.Empty && cpu.LargestError<=.0003f);
        }
    }

    internal sealed class Trial : IDisposable
    {
        internal Network Model {get;}
        internal Trial(Network model,Frozen? keep,Review report)
        {
            Require(keep==null && report.Reason==0 && report.CheckClips==0);
            Model=model;
        }
        public void Dispose()=>Model.Dispose();
    }

    internal static class Trainer
    {
        internal static void NoGame()
        {
            var processes=Process.GetProcessesByName("Cyberpunk2077");
            foreach(var process in processes) process.Dispose();
            Require(processes.Length==0 &&
                Convert.ToInt64(Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Valve\Steam","RunningAppID",0))==0);
        }

        private static void CheckLoad()
        {
            NoGame();
            var info=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe"),
                "--query-gpu=name,utilization.gpu,memory.used --format=csv,noheader,nounits")
            {
                CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true
            };
            for(int retry=0;retry<10;retry++)
            {
                using var p=Process.Start(info)??throw new InvalidOperationException();
                if(!p.WaitForExit(8000)){p.Kill();p.WaitForExit();throw new TimeoutException();}
                var values=p.StandardOutput.ReadToEnd().Trim().Split(", ");
                Require(p.ExitCode==0 && values.Length==3 && values[0]=="NVIDIA GeForce RTX 4080 SUPER");
                NoGame();
                if(int.Parse(values[1])<=25 && int.Parse(values[2])<=6000)return;
                Thread.Sleep(1000);
            }
            throw new InvalidOperationException("GPU busy");
        }

        internal static Trial Train(string recipe, EyeFrame[][] training,out int[] accepted,out int weak)
        {
            Require(recipe is "light" or "mixed" or "wide" && training.Length==16);
            using var data=new Examples();
            for(int i=0;i<training.Length;i++)data.Add(Recorder.Plan[i],training[i]);
            Require(data.FitCount==16 && data.CheckCount==0);
            CheckLoad();
            var review=new Review();
            using var cancel=new CancellationTokenSource();
            Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE","onset");
            Environment.SetEnvironmentVariable("RIGHTPAD_AUGMENT_RECIPE",recipe);
            try
            {
                var task=Teach.Run(data,review,cancel.Token);
                while(!task.IsCompleted)
                {
                    try {NoGame();} catch {cancel.Cancel();break;}
                    Thread.Sleep(350);
                }
                var trial=task.GetAwaiter().GetResult()??throw new InvalidDataException("No fit");
                accepted=review.Accepted;
                weak=review.Weak;
                if(cancel.IsCancellationRequested || data.FitCount!=0)
                {
                    trial.Dispose();
                    throw new OperationCanceledException();
                }
                return trial;
            }
            finally
            {
                Environment.SetEnvironmentVariable("RIGHTPAD_AUGMENT_RECIPE",null);
                Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE",null);
            }
        }
    }
}
