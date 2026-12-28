using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Rightpad.Face.PairWatch;

// Only fixed stage names and numeric exposure fields. Keep disk I/O outside
// the interval in which the device can be in manual mode.
internal sealed class Diagnostics : IDisposable
{
    private static readonly Stopwatch Clock=Stopwatch.StartNew();
    private static readonly List<string> Events=[];
    private readonly FileStream stream;
    private Diagnostics(string path) => stream=new(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);

    internal static Diagnostics Start(string mode,string id)
    {
        var task=Regex.Match(AppContext.BaseDirectory,@"\\(20261227-face-pairrecovery-r[1-9][0-9]*)\\");
        if(!task.Success) throw new InvalidDataException();
        string folder=@"C:\rightpad-artifacts\test-results\"+task.Groups[1].Value+@"\evidence";
        var journal=new Diagnostics(Path.Combine(folder,mode+"-"+id+".trace"));
        Note("start "+mode);
        return journal;
    }

    internal static void Note(string stage) => Events.Add($"{Clock.ElapsedMilliseconds}ms {stage}");

    public void Dispose()
    {
        using(stream)
        using(var writer=new StreamWriter(stream))
            foreach(var entry in Events) writer.WriteLine(entry);
    }

    internal static double? Number(string? text,bool shutter)
    {
        if(text==null || text.Length>32) return null;
        var match=Regex.Match(text.Trim(),shutter
            ?@"\A(?:1\s*/\s*)?(\d+(?:\.\d+)?)\s*(?:s|秒)?\z"
            :@"\A(?:ISO\s*)?(\d+)\z",RegexOptions.CultureInvariant);
        if(!match.Success || !double.TryParse(match.Groups[1].Value,NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture,out double value)) return null;
        // An explicit seconds value such as "60 s" is not a denominator.
        if(shutter && !text.Contains('/') && (text.Contains('s') || text.Contains('秒'))) return null;
        return value;
    }

    internal static bool Ready(double? denominator,double? iso) => denominator==60 && iso==6400;

    internal static bool AwaitManual(Func<bool> probe,int attempts=8,int pause=100)
    {
        var wait=Stopwatch.StartNew();
        for(int i=0;i<attempts && wait.ElapsedMilliseconds<2500;i++)
        {
            if(probe()) return true;
            if(i+1<attempts) Thread.Sleep(pause);
        }
        return false;
    }

    internal static void Exercise()
    {
        int probes=0;
        if(!Ready(Number("1/60 秒",true),Number("ISO 6400",false)) ||
           !Ready(Number("60.00",true),Number("6400",false)) ||
           Ready(Number("60 s",true),6400) || Ready(Number("1/600",true),6400) ||
           Ready(60,Number("6400 extra",false)) || Ready(null,6400) || Ready(60,640) ||
           !AwaitManual(()=>Ready(++probes<3?null:60,6400),4,0) || probes!=3 ||
           AwaitManual(()=>Ready(60,++probes),3,0) || probes!=6)
            throw new InvalidDataException();
        Console.WriteLine("PASS numeric formats, pending fields, mismatch and timeout");
    }
}
