using System.Text;
using System.Text.Json;

namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    private sealed record Archive(int Round,string Directory,int Tasks,int Contacts,int Samples,string Sha);
    private static readonly Archive[] Archives =
    [
        new(1,"20261218-160218-912-5b30153a",8,16,801,"9BA4AD4982A5F12D35C6F1F5BF423C6CABC216D3B33C5014E50E07DEAA95AE3E"),
        new(2,"20261218-160254-752-5924d52b",8,12,772,"71FB94C831B028B5F4B05D772BF9D1FC0086F6596758D29FFCCE7934CCC0840E"),
        new(3,"20261218-160734-574-7ccc2e41",8,15,796,"709C00C67E4D8714801BBA9E1F7CA2CD52EE43FDA238CB52AD269EB0955754FC"),
        new(4,"20261218-161519-106-336c7327",8,19,951,"BDF984E52922E31486D54EFEFF539F71F2212940C6DDAC5EF8B4E23ADB4EE5E3"),
        new(5,"20261218-162120-503-02312a38",10,15,760,"142B6446AA44C7E527DC65A68597642625AFF11C72F507C4FF46ACE24250FC27"),
        new(6,"20261218-162636-851-223dac18",18,22,1345,"369B04518EDA1F9990B6157BB56F659BC97FAD32D81F0F79A94EEBDE2BC2CD75")
    ];
    private sealed record Raw(long TimeUs,int X,int Y,string Action,double HostMs);
    private sealed record Scale(double XScale,double YScale,int Width,int Height);
    private sealed record Cursor(double X,double Y,double HostMs);
    private sealed record Circle(double X,double Y,double Radius);
    private sealed record TaskData(string Source, int Number, Scale Screen, Raw[] Touches, int Contacts,
        Cursor[] Cursor, Circle Target,double DirectPx,double FirstEntryMs,int Entries);

    // Check the original per-round P1 digest before interpreting any record.
    private static IEnumerable<TaskData> ReadRound(Archive a)
    {
        var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "rightpad","FingerStudy-Targets",a.Directory);
        var files=Directory.GetFiles(root,"*.json").Order(StringComparer.Ordinal).Select(File.ReadAllBytes).ToArray();
        string hash=Hash(Encoding.ASCII.GetBytes(string.Concat(files.Select(Hash))));
        Check(hash==a.Sha && files.Length==a.Tasks,"P1 archive mismatch: "+a.Round);
        var tasks=files.Select(f=>JsonSerializer.Deserialize<TaskData>(f)!).ToArray();
        Check(tasks.Sum(t=>t.Contacts)==a.Contacts && tasks.Sum(t=>t.Touches.Length)==a.Samples &&
            tasks.Select(t=>t.Number).SequenceEqual(Enumerable.Range(1,a.Tasks)),"P1 task counts");
        Console.WriteLine($"P1 round {a.Round} {a.Tasks} targets {a.Contacts} contacts {a.Samples} reports {hash}");
        return tasks;
    }

    private static Input[] ConvertPath(TaskData task)
    {
        Check(task.Source=="Xiaomi14-cursor-v1" && task.Screen==new Scale(.01,.01,1200,2670),"Wrong capture");
        var p=task.Touches.Select(t=>
        {
            long us=t.TimeUs-task.Touches[0].TimeUs;
            return new Input(us,us,Enum.Parse<Contact>(t.Action),(float)(t.X*.01),(float)(t.Y*.01));
        }).ToArray();
        Check(p[0].Kind==Contact.Down && p[^1].Kind==Contact.Up &&
            p.Count(t=>t.Kind==Contact.Up)==task.Contacts,"Incomplete input");
        return p;
    }

    // Output positions at actual grid times, held between integer submissions.
    private static Point2[] Timeline(Trace t)
    {
        var line=new Point2[checked((int)(t.CompletedUs.Last()/1000)+1)];
        foreach(var e in t.Events) line[e.AtUs/1000]+=Delta(e);
        for(int i=1;i<line.Length;i++) line[i]+=line[i-1];
        return line;
    }
    private static Point2 Read(Point2[] line,long us)=>us<0 ? default : line[Math.Min(us/1000,line.Length-1)];

    private readonly record struct Window(int Left,int Middle,int Right,Point2 Normal,double Fraction);
    private static Window[] Windows(Input[] path)
    {
        List<Window> windows=[];
        for(int j=1;j<path.Length-1;j++)
        {
            if(path[j].Kind!=Contact.Move) continue;
            int Find(int sign)
            {
                int best=-1;
                long error=2501;
                for(int i=j+sign;i>=0 && i<path.Length && path[i].Kind==Contact.Move;i+=sign)
                {
                    long dt=(path[i].StampUs-path[j].StampUs)*sign;
                    if(dt>18500 || Math.Abs(path[i].StampUs-path[i-sign].StampUs)>12000) break;
                    long d=Math.Abs(dt-16000);
                    if(d<error) {error=d;best=i;}
                }
                return best;
            }
            int l=Find(-1),r=Find(1);
            if(l<0 || r<0) continue;
            Point2 d=Position(path[r])-Position(path[l]);
            double progress=d.Dot(Position(path[j])-Position(path[l]));
            if (Norm(d)<1e-8 || progress<0 || progress>d.Dot(d)) continue;
            double f=(path[j].StampUs-path[l].StampUs)/(double)(path[r].StampUs-path[l].StampUs);
            windows.Add(new(l,j,r,Normal(d)*(1/Norm(d)),f));
        }
        return windows.ToArray();
    }

    private static object History(string key,TaskData data,Input[] path)
    {
        var g=data.Target;
        double Distance(Cursor p)=>double.Hypot(p.X-g.X,p.Y-g.Y);
        var cursor=data.Cursor;
        double first=cursor.First(p=>Distance(p)<=g.Radius).HostMs;
        int extra=data.Touches.Count(t=>t.Action=="Down" && t.HostMs>first);
        double travel=path.Zip(path.Skip(1),(p,q)=>q.Kind==Contact.Down ? 0 : Norm(Position(q)-Position(p))).Sum();
        var exits=new List<object>();
        int entry=-1;
        for(int i=0;i<cursor.Length;i++)
        {
            if(Distance(cursor[i])<=g.Radius) { if(entry<0) entry=i; continue; }
            if(entry<0) continue;
            int j=i;
            while (j<cursor.Length && Distance(cursor[j])>g.Radius) j++;
            Check(j<cursor.Length,"Unfinished cursor record");
            int start=Enumerable.Range(0,entry).MinBy(k=>Math.Abs(cursor[entry].HostMs-cursor[k].HostMs-60));
            Point2 P(int k)=>new(cursor[k].X,cursor[k].Y);
            var d=P(entry)-P(start);
            Point2 dir=Norm(d)>0 ? d*(1/Norm(d)) : default;
            var shift=P(i)-P(entry);
            exits.Add(new {ms=cursor[j].HostMs-cursor[i].HostMs,
                over=cursor[i..j].Max(Distance)-g.Radius,axis=Norm(d),
                forward=shift.Dot(dir),side=Math.Abs(shift.Dot(Normal(dir)))});
            entry=-1;
        }
        Check(exits.Count+1==data.Entries,"P1 entries mismatch "+key);
        return new {key,data.Contacts,extra,data.DirectPx,data.Entries,g.Radius,travel,exits};
    }

    private static void Personal(bool confirm,Variant[] variants)
    {
        using var history=new Rows("observed");
        using var tasks=new Rows("tasks");
        using var strokes=new Rows("strokes");
        foreach(var a in Archives.Where(a=>(a.Round is 3 or 4 or 6)==confirm))
        foreach(var data in ReadRound(a))
        {
            string key=$"{a.Round}-{data.Number:D2}";
            var raw=ConvertPath(data);
            history.Add(History(key,data,raw));
            Window[] windows=Windows(raw);
            foreach(int gain in Gains)
            foreach(int burst in Deliveries)
            {
                var path=Deliver(raw,burst);
                Point2[]? m0=null;
                Trace? direct=null;
                foreach(var v in variants)
                {
                    var t=v.Apply(path,gain);
                    var line=Timeline(t);
                    direct??=t;
                    m0??=line;
                    long lag=v.Wait*1000L;
                    if(v.Shape?.Shape==Shape.Delay && t.CompletedUs.Length==data.Contacts &&
                       direct.CompletedUs.Length==data.Contacts)
                        Check(t.Events.SequenceEqual(direct.Events.Select(e=>e with {AtUs=e.AtUs+lag})),
                            key+" shifted control "+v.Id);
                    Point2 Q(int index)=>Read(line,path[index].StampUs+8000+lag);
                    var deviations=windows.Select(w=>
                    {
                        var predicted=Q(w.Left)*(1-w.Fraction)+Q(w.Right)*w.Fraction;
                        return (Q(w.Middle)-predicted).Dot(w.Normal);
                    }).ToArray();
                    double peakDifference=0;
                    long worstUs=0;
                    for(int i=0;i<m0.Length;i++)
                    {
                        double d=Norm(m0[i]-Read(line,i*1000L+lag));
                        if(d>peakDifference) {peakDifference=d;worstUs=i*1000L;}
                    }
                    tasks.Add(new {key,gain,burst,v.Id,n=deviations.Length,
                        local=v.IsC || deviations.Length<3 ? (double?)null : Rms(deviations),
                        peakDifference,worstUs,t.Late,t.Missed,t.Duplicates,chains=t.CompletedUs.Length,
                        events=t.Events.Length,dx=line[^1].X,dy=line[^1].Y});
                    // Only claim per-contact endpoint checks for fully separated contacts.
                    if(t.CompletedUs.Length!=data.Contacts) continue;
                    int first=0,contact=0;
                    for(int j=0;j<path.Length;j++)
                    {
                        if(path[j].Kind==Contact.Down) {first=j;continue;}
                        if(path[j].Kind!=Contact.Up) continue;
                        int last=j;
                        while(last>first && Position(path[last])==Position(path[last-1])) last--;
                        long startUs=path[first].ArrivalUs;
                        long endUs=t.CompletedUs[contact++];
                        var events=t.Events.Where(e=>e.AtUs>=startUs && e.AtUs<=endUs).ToArray();
                        var target=(Position(path[j])-Position(path[first]))*gain;
                        Point2 pos=default;
                        double px=0,py=0,nx=0,ny=0,maxStep=0,tMaxX=0;
                        foreach(var e in events)
                        {
                            pos+=Delta(e);
                            if(pos.X>px) { px=pos.X; tMaxX=(e.AtUs-startUs)/1000d; }
                            py=Math.Max(py,pos.Y); nx=Math.Min(nx,pos.X); ny=Math.Min(ny,pos.Y);
                            maxStep=Math.Max(maxStep,Norm(Delta(e)));
                        }
                        double err=AxisError(pos-target);
                        if(!v.IsC) Check(err<1,$"{key} {v.Id} endpoint {contact} {err}");
                        // Last run of a constant raw X. Useful even when every P1 window was missing.
                        int k=last;
                        while(k>first && path[k-1].X==path[last].X) k--;
                        var aligned=Read(line,path[k].StampUs+8000+lag)-Read(line,startUs-1);
                        strokes.Add(new {key,contact,gain,burst,v.Id,target,dx=pos.X,dy=pos.Y,err,
                            px,py,nx,ny,tMaxX,maxStep,
                            hold=Tail(events,path[last].ArrivalUs),lift=Tail(events,path[j].ArrivalUs),
                            wait=(path[j].ArrivalUs-path[last].ArrivalUs)/1000d,
                            tailRaw=(path[last].Y-path[k].Y)*gain,tailX=pos.X-aligned.X,tailY=pos.Y-aligned.Y,
                            afterX=events.Where(e=>e.AtUs>path[k].StampUs+8000+lag).Sum(e=>Math.Abs(e.X))});
                    }
                }
            }
        }
    }

    private static void HighRate()
    {
        using var rows=new Rows("sampling");
        string root=Path.GetFullPath(Path.Combine(Evidence,"..","..","20261104-sampling-offline-replay-r2","evidence"));
        var inputs=new (string Name,int N,string Sha)[]
        {
            ("on-circles",9833,"3F16BB546A0276BCCC69F783259C9468604BE4E726200CE2E58E74A0FDF048AB"),
            ("on-slow-pause",8169,"30F158EB03E20611364C6DA5DD4004F358512B0E285230D84F81C73255396390"),
            ("on-retest",7979,"7052EB29B123EFE675F0F395E31ECB7E3D02B444B033EFDDB4667A14CFA7E606")
        };
        foreach(var sample in inputs)
        {
            var bytes=File.ReadAllBytes(Path.Combine(root,sample.Name,"input.csv"));
            Check(Hash(bytes)==sample.Sha,"Sampling input mismatch");
            var raw=Encoding.UTF8.GetString(bytes).Split('\n',StringSplitOptions.RemoveEmptyEntries)
                .Skip(1).Select(line=>
                {
                    var fields=line.Trim().Split(',');
                    long us=checked((long)Math.Round(double.Parse(fields[0])*1000));
                    return new Input(us,us,Enum.Parse<Contact>(fields[3]),float.Parse(fields[1]),float.Parse(fields[2]));
                }).ToArray();
            Check(raw.Length==sample.N && raw.Count(e=>e.Kind==Contact.Down)==1 &&
                raw[0].Kind==Contact.Down && raw[^1].Kind==Contact.Up,"Unexpected sampling capture "+sample.Name);
            foreach(int burst in Deliveries)
            {
                var path=Deliver(raw,burst);
                long mEnd=0;
                foreach(var v in All)
                {
                    var t=v.Apply(path,18);
                    if (v.Id=="M0") mEnd=t.CompletedUs.Single();
                    CheckSingle(path,18,v,t,mEnd);
                    rows.Add(new {sample.Name,sample.N,burst,v.Id,t.Late,t.Duplicates,t.Missed,
                        error=AxisError(End(t)-(Position(path[^1])-Position(path[0]))*18),
                        maxStep=t.Events.Max(e=>Norm(Delta(e))),after=Tail(t.Events,path[^1].ArrivalUs)});
                }
            }
        }
    }
}
