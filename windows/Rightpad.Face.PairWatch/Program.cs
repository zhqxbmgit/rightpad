using System.Globalization;
using System.Text.RegularExpressions;
using Rightpad.Face.ExposurePair;

namespace Rightpad.Face.PairWatch;

internal static class Program
{
    private static bool Isolated(string path)
    {
        if(!Regex.IsMatch(path,@"\AC:\\rightpad-artifacts\\test-results\\"+SingleUse.Series+@"-r[1-9][0-9]*\\evidence\\patterns\z") ||
            File.Exists(Path.Combine(AppContext.BaseDirectory,"TinyVideo.exe"))) return false;
        for(DirectoryInfo? d=new(path);d!=null;d=d.Parent)
            if(!d.Exists || (d.Attributes&FileAttributes.ReparsePoint)!=0) return false;
        return !Directory.EnumerateFileSystemEntries(path).Any();
    }
    private static int Once(string runtime,string work)
    {
        // Never write raw worker lines to the console or evidence. Only
        // retain the exact identity and exit fields needed for release checks.
        var output=Console.Out;
        Console.SetOut(new TechnicalOutput(output));
        try
        {
            int exit=NightWindow.ShowOnce(new NightSession(runtime,work),out var approved);
            // A single explicit opt-in goes to the supervising process, never
            // through TechnicalOutput. The launcher must verify release first.
            if(exit==0 && approved!=null) output.WriteLine(approved);
            return exit;
        }
        finally { Console.SetOut(output); }
    }
    private sealed class TechnicalOutput(TextWriter writer) : TextWriter
    {
        private const string Stage=@"(?:Waiting|Acquired|Format|Metadata|Pixels|Controls|Sent|Header|Packet|Slot|Published|Preview|Confirmed|Timing|Source|Shutdown|Request|Camera|Model|Session|Window|Clock|Cancelled)";
        public override System.Text.Encoding Encoding=>writer.Encoding;
        public override void WriteLine(string? line)
        {
            if(line==null) return;
            var id=Regex.Match(line,@"\A(READY source=NightUhd(?:60|50|30) pid=\d+ width=3840 height=2160|MODEL pid=\d+ official=1\.4\.0 VIDEO=1 CPU=1) ");
            if(id.Success) writer.WriteLine(id.Groups[1].Value+" checked");
            else if(Regex.IsMatch(line,@"\AJOINT (?:stage="+Stage+"|fault="+Stage+@" hr=0x[0-9A-F]{8})\z"))
                writer.WriteLine(line);
            else if(Regex.IsMatch(line,@"\A((MODEL_)?EXIT pid=\d+ ack=(True|False) forced=(True|False) code=-?\d+|STOP Night (not started|released early)|PASS Night released complete|FAIL Night release)\z"))
                writer.WriteLine(line);
        }
    }
    private static void CheckOutput()
    {
        using var saved=new StringWriter(CultureInfo.InvariantCulture);
        var filter=new TechnicalOutput(saved);
        filter.WriteLine("READY source=NightUhd60 pid=7 width=3840 height=2160 rate=60/1 extra=fixture");
        filter.WriteLine("MODEL pid=8 official=1.4.0 VIDEO=1 CPU=1 startupMs=1 extra=fixture");
        filter.WriteLine("READ_ONLY frame=1 exposureMs=9");
        filter.WriteLine(Summary.Prefix+"untrusted");
        filter.WriteLine("VIDEO frames=900");
        filter.WriteLine("READY source=TailUhd60 pid=7 width=3840 height=2160 private");
        filter.WriteLine("READY source=NightUhd55 pid=7 width=3840 height=2160 private");
        filter.WriteLine("JOINT stage=Private");
        filter.WriteLine("JOINT fault=Format hr=0x80004005 extra=fixture");
        filter.WriteLine("JOINT fault=Header hr=0x1234");
        filter.WriteLine("JOINT stage=Waiting");
        filter.WriteLine("JOINT fault=Format hr=0x80004005");
        filter.WriteLine("EXIT pid=7 ack=True forced=False code=0 extra=fixture");
        filter.WriteLine("EXIT pid=7 ack=True forced=False code=0");
        filter.WriteLine("MODEL_EXIT pid=8 ack=True forced=False code=0");
        filter.WriteLine("STOP Night released early");
        string[] expected=["READY source=NightUhd60 pid=7 width=3840 height=2160 checked",
            "MODEL pid=8 official=1.4.0 VIDEO=1 CPU=1 checked","JOINT stage=Waiting","JOINT fault=Format hr=0x80004005",
            "EXIT pid=7 ack=True forced=False code=0",
            "MODEL_EXIT pid=8 ack=True forced=False code=0","STOP Night released early"];
        if(!saved.ToString().Split(Environment.NewLine,StringSplitOptions.RemoveEmptyEntries).SequenceEqual(expected))
            throw new InvalidDataException("technical output filter");
        Console.WriteLine("PASS simulated output filter");
    }
    [STAThread]
    private static int Main(string[] args)
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        bool fixture=args is ["--fixture",_,_];
        bool generatedOnly=args is ["--pattern",_];
        try
        {
            if(args is ["--guard-test"]) return Sentinel.Host();
            if(args is ["--scheduled",var lease,var kind]) return Independent.Run(lease,kind);
            if(args is ["--task-test"]) { Independent.Exercise();return 0; }
            if(args is ["--inspect",var evidence])
            {
                if(SingleUse.Open(evidence,true,Once)!=0) return 64;
                using var probe=new Independent("Inspect");
                probe.Finish();
                Console.WriteLine("PASS controls read twice, no toggle, no capture");
                return 0;
            }
            if(generatedOnly) return SingleUse.RunPattern(args[1]);
            if(args is ["--once" or "--proof",var work])
                return SingleUse.Open(work,args[0]=="--proof",Once);
            if(args is not ["--fixture",var folder,var wire] || !Isolated(folder) || wire.Length!=684) return 64;
            SingleUse.Check(folder);
            CheckOutput();
            byte[] raw=new byte[3840*2160*4];
            Comparison generated;
            try
            {
                generated=FeedChecks.Run(raw,Convert.FromBase64String(wire));
            }
            finally { Array.Clear(raw); }
            using(generated) WindowChecks.Run(folder,generated);
            ForegroundChecks.Run();
            Sentinel.Fixtures();
            Console.WriteLine("PASS pair watch fixtures");
            return 0;
        }
        catch(Exception e)
        {
            if(args is ["--scheduled",_,"Fixture"]) return 78;
            Console.Error.WriteLine(fixture || generatedOnly || args is ["--task-test"]?"FAIL generated night check "+e:"FAIL Night stopped");
            return 1;
        }
    }
}
