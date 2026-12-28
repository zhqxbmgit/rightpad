extern alias capture;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Rightpad.Face.PersonalWindow;
using static Rightpad.Face.PersonalWindow.WindowChecks;
using N=capture::Rightpad.Face.Natural;

namespace Rightpad.Face.PersonalTail;

internal static partial class Program
{
    private static int RightWatch(string work,bool fixture,bool proofOnly,bool imaging=false)
    {
        string key=imaging?"imaging":"right",tag=imaging?"P3v":"P3t";
        string stage=imaging?"p3v-recheck":"p3t";
        var package=new DirectoryInfo(AppContext.BaseDirectory);
        var task=package.Parent!.Parent!;
        string evidence=Path.Combine(task.FullName,"evidence");
        string runtime=Path.Combine(task.FullName,"candidate","natural","runtime");
        if(task.Parent!.FullName!=@"C:\rightpad-artifacts\test-results" ||
            !Regex.IsMatch(task.Name,$@"^20261226-face-personal-{stage}-r[1-9][0-9]*$") ||
            Path.TrimEndingDirectorySeparator(package.FullName)!=Path.Combine(task.FullName,"candidate","personal-preview") ||
            work!=(proofOnly?evidence:Path.Combine(evidence,fixture?key+"-pattern":key+"-once")) ||
            !Directory.Exists(work) || !proofOnly && Directory.EnumerateFileSystemEntries(work).Any() ||
            !File.Exists(Path.Combine(runtime,"natural.py")) || !File.Exists(Path.Combine(package.FullName,"TinyVideo.exe")))
            return 64;
        for(DirectoryInfo? d=new(work);d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0) return 64;
        if(File.ReadLines(Path.Combine(evidence,key+"-check.log")).Last()!=(imaging?"PASS P3v imaging fixtures":"PASS P3s constructed only") ||
            File.ReadLines(Path.Combine(evidence,"check-pattern.log")).Last()!="PASS P3f pattern only")
            return 64;
        if(fixture)
        {
            // The worker selection is fixed here and never depends on the
            // camera environment or the result of another verification.
            if(imaging) return Baseline.NativePattern(runtime,work);
            var pattern=TailLink.RightFixture((source,token)=>Task.Run(()=>
                N.Session.TestPersonalPipeline(runtime,work,source,token)),Stopwatch.GetTimestamp);
            var w=new ObservationWindow(null,true,pattern);
            try
            {
                Click(w,w.Go);
                var timer=Stopwatch.StartNew();
                while(!w.Stopped && timer.ElapsedMilliseconds<55000)
                {
                    Thread.Sleep(24);
                    w.TailTick();
                    if(w.State==PageState.Preview && w.Go.IsEnabled) Click(w,w.Go);
                    Drain();
                }
                Need(w.Stopped && w.PreviewReleased && pattern.Completion.IsCompletedSuccessfully &&
                    pattern.LocationFailure==LocationStop.Opening && timer.ElapsedMilliseconds>=OpeningSummary.LimitMs &&
                    w.State==PageState.Result && w.Message.Text.Contains("没有开始计时") &&
                    !w.RightFinished && pattern.Count==0 && pattern.StartTime==0 && w.CueCount==0 &&
                    w.Raster.Source==null && w.SavedSummary==null && w.CheckSummary==null,
                    "native pattern must end after opening timeout");
            }
            finally
            {
                pattern.Stop();
                try { pattern.Completion.GetAwaiter().GetResult(); }
                finally { Drain();w.Close(); }
            }
            Console.WriteLine("PASS P3t native pattern no face, no report, no recorder, released");
            Console.WriteLine("PASS P3t pattern only");
            return 0;
        }

        var ticket=Path.Combine(evidence,key+"-ready.json");
        using var proof=JsonDocument.Parse(File.ReadAllText(ticket));
        void Verify(string path)
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException();
            var entry=proof.RootElement.EnumerateArray().Single(x=>
                path.Equals(x.GetProperty("Path").GetString(),StringComparison.OrdinalIgnoreCase));
            using var stream=File.OpenRead(path);
            if(entry.GetProperty("Hash").GetString()!=Convert.ToHexString(SHA256.HashData(stream)))
                throw new InvalidDataException("Changed right component");
        }
        foreach(var file in package.GetFiles()) Verify(file.FullName);
        foreach(var name in new[]{key+"-check.log","check-ready.json",key+"-pattern.log","check-pattern.log",
            "preview-ready.json","worker-files.json","preview-files.json"})
            Verify(Path.Combine(evidence,name));
        Verify(Path.Combine(runtime,"natural.py"));
        Verify(Path.Combine(runtime,"python.exe"));
        Verify(Path.Combine(task.FullName,"candidate","natural","model","face_landmarker.task"));
        if(File.ReadLines(Path.Combine(evidence,key+"-pattern.log")).Last()!="PASS "+tag+" pattern only") return 64;
        string receipt="PASS "+tag+" verified offline "+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ticket)));
        if(proofOnly)
        {
            Console.WriteLine(receipt);
            return 0;
        }
        if(!Environment.UserInteractive || string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
            !File.ReadAllLines(Path.Combine(evidence,key+"-proof.log")).SequenceEqual(new[]{receipt})) return 64;

        // All revisions share one empty marker. No retry and no sample file.
        using(new FileStream(Path.Combine(task.Parent.FullName,"20261226-face-personal-"+stage+"-used"),
            FileMode.CreateNew,FileAccess.Write,FileShare.None)) {}
        if(imaging) return Baseline.ShowOnce(runtime,work);
        var link=TailLink.PrepareRight(runtime,work);
        var window=ShowOnce(link);
        if(!window.PreviewStarted)
        {
            Console.WriteLine("STOP P3t not started");
            return 0;
        }
        Need(window.PreviewReleased && window.Stopped && link.Completion.IsCompletedSuccessfully &&
            window.Raster.Source==null && window.SavedSummary==null && window.CheckSummary==null &&
            window.CueCount==0 && link.Count==0 && link.StartTime==0,"right release");
        // Only the technical completion state. Never print scores, prompts,
        // viewing time, counts, the participant's answer or a session summary.
        Console.WriteLine(window.RightFinished?"PASS P3t released complete":"STOP P3t released early");
        return 0;
    }
}
