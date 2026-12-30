using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Diagnostics;

namespace Rightpad.Face.PersonalFit
{
    // The linked r4 worker has no version storage in this executable.
    internal enum Use { Train,Memory }
    internal static class Host
    {
        internal static bool Claimed=>AppContext.BaseDirectory.EndsWith(@"\once\",StringComparison.Ordinal);
        internal static Use Mode=>Use.Memory;
        internal static string Scratch=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,@"..\..\scratch"));
    }
}

namespace Rightpad.Face.TcnTrial
{
    internal sealed class Review
    {
        internal int Complete,CheckClips,Reason,Weak;
        internal readonly int[] Accepted=new int[8];
        internal void Evaluate(Examples set,Neural cpu,CancellationToken stop)
        {
            // Check material is not opened until all training and selection end.
            stop.ThrowIfCancellationRequested();
            Require(set.FitCount==16 && Complete==16 && set.CheckCount==0 && CheckClips==0 && cpu.Empty);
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
}

namespace Rightpad.Face.Ease
{
    internal static class Coach
    {
        internal static void Profile(List<Clip> clips)
        {
            Require(clips.Select(c=>c.Prompt).SequenceEqual(Recorder.Plan.Take(16)));
            var setup=new ProcessStartInfo(Teach.Python)
            {
                WorkingDirectory=PersonalFit.Host.Scratch,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            setup.Environment["RIGHTPAD_EASE_RECIPE"]="paired";
            foreach(string part in new[]{"-I","-B","-S","-u",Path.Combine(AppContext.BaseDirectory,"profile_clips.py")})
                setup.ArgumentList.Add(part);
            using var child=Process.Start(setup)??throw new IOException();
            var output=child.StandardOutput.ReadToEndAsync();
            var errors=child.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(40));
            using var stop=timeout.Token.Register(()=>{try{if(!child.HasExited)child.Kill();}catch(InvalidOperationException){}});
            try
            {
                using(var sink=new BinaryWriter(child.StandardInput.BaseStream))
                foreach(var c in clips)
                {
                    sink.Write(c.Prompt.Group);
                    sink.Write(c.Rows.Count);
                    foreach(var row in c.Rows)sink.Write(checked((int)row.Us));
                    foreach(var row in c.Rows)sink.Write(MemoryMarshal.AsBytes(row.Pixels.AsSpan()));
                }
                child.WaitForExit();
                if(!PersonalFit.Host.Claimed && errors.Result.Length>0)Console.Error.WriteLine(errors.Result);
                Require(child.ExitCode==0 && errors.Result.Length==0);
                var summary=output.Result.Split('\n',StringSplitOptions.RemoveEmptyEntries);
                Require(summary.Length is 16 or 1 && summary.All(s=>s.StartsWith("PROFILE ") && s.Length<420));
                foreach(var s in summary)Console.WriteLine(s.TrimEnd());
            }
            finally
            {
                if(!child.HasExited)child.Kill();
                child.WaitForExit();
            }
        }
        internal static Trial? Train(List<Clip> clips,string recipe="paired")
        {
            Require(clips.Select(c=>c.Prompt).SequenceEqual(Recorder.Plan.Take(16)),"Only two full rounds");
            using var data=new Examples();
            foreach(var c in clips)
            {
                Require(!c.Prompt.Check && c.Rows.Count is >=72 and <=256);
                foreach(var f in c.Rows)data.Add(c.Prompt,f.Us,f.Pixels);
            }
            Require(data.FitCount==16 && data.CheckCount==0);
            var review=new TcnTrial.Review();
            Require(recipe is "paired" or "onset" or "quiet" or "r4");
            Trial? result;
            Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE",recipe);
            try {result=Teach.Run(data,review,CancellationToken.None).GetAwaiter().GetResult();}
            finally {Environment.SetEnvironmentVariable("RIGHTPAD_EASE_RECIPE",null);}
            try
            {
                Require(data.Empty && review.CheckClips==0 && (review.Reason==0)==(result!=null));
                Console.WriteLine($"training {recipe} selected={string.Join(',',review.Accepted)} weak={review.Weak} reason={review.Reason} held=0");
                if(result!=null)
                    Console.WriteLine($"PASS CPU replay parity max={result.Model.Cpu.LargestError:G4}");
                return result;
            }
            catch {result?.Dispose();throw;}
        }

        internal static void Test()
        {
            Require(!PersonalFit.Host.Claimed);
            // Read only the pinned, detached procedural drawings. No old executable.
            var drawings=File.ReadAllBytes(@"C:\rightpad-artifacts\test-results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin");
            Require(Convert.ToHexString(SHA256.HashData(drawings))==
                "1E6E837B673B01D6D73A284C96E0008EE454B6427776EF7352B6FA3123A6606D");
            var clips=new List<Clip>();
            foreach(var p in Recorder.Plan)
            {
                var c=new Clip(p);
                clips.Add(c);
                for(int i=0;i<144;i++)
                {
                    var pair=new float[EyeCrop.Pair];
                    var a=MemoryMarshal.Cast<byte,short>(drawings.AsSpan((p.Group*144+i)*8192,8192));
                    for(int y=0;y<64;y++)
                    for(int x=0;x<64;x++)
                    {
                        int k=y*256+x*2;
                        pair[k]=pair[k+1]=pair[k+128]=pair[k+129]=a[y*64+x]/8192f;
                    }
                    c.Rows.Add(new(12500+i*25000,pair,default,default));
                }
            }
            try
            {
                bool rejected=false;
                try {using var bad=Train(clips);}
                catch(InvalidDataException e) when(e.Message=="Only two full rounds"){rejected=true;}
                Require(rejected);
                Profile(clips.Take(16).ToList());
                using var trial=Train(clips.Take(16).ToList(),"quiet")??throw new InvalidDataException("Fixture training");
                var check=clips.Skip(16).ToList();
                var traces=Replay.Run(trial.Model.Cpu,check);
                var again=Replay.Run(trial.Model.Cpu,check);
                Require(traces.Zip(again).All(x=>x.First.Steps.SequenceEqual(x.Second.Steps)));
                Require(traces.All(x=>x.Exact),"Fixture order");
                Comparison.Test(clips,trial.Model.Cpu,traces);
                Console.WriteLine("PASS generated GPU training, split guard, CPU repeatability and 8 held clips");
            }
            finally {foreach(var c in clips)c.Dispose();}
        }
    }
}
