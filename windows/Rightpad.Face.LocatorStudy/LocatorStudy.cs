using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.EyeActions;

internal static class LocatorStudy
{
    private const string Runtime=@"C:\rightpad-artifacts\test-results\20261227-face-guided-core-r1\candidate\runtime";
    [STAThread]
    private static int Main(string[] args)
    {
        string here=Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory);
        if(!Environment.Is64BitProcess || !Console.IsOutputRedirected || !Console.IsErrorRedirected ||
            !Regex.IsMatch(here,@"\AC:\\rightpad-artifacts\\test-results\\20[0-9]{6}-face-continuity-r[1-9][0-9]*\\candidate\\simulation\z") ||
            args is not ["--verify"] || Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1") return 64;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
        try
        {
            var root=Directory.GetParent(here)!.Parent!.FullName;
            StopStudy.Verify();
            using var pictures=new Scenes(Directory.CreateDirectory(Path.Combine(root,"evidence","drawn")).FullName);
            var plan=Scenes.Sequence().ToArray();
            var b=Run(2,root,pictures,plan);
            var a=Run(1,root,pictures,plan);
            Compare(root,plan,a,b);
            Console.WriteLine("PASS paired CPU locator, constructed images only");
            return 0;
        }
        catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    private sealed record Row(string Digest,Position? Site,int Faces,long Cost)
    {
        internal string State=>Faces switch {0=>"empty",2=>"two",_=>Site.HasValue?"ok":"invalid"};
    }

    private static Row[] Run(int cap,string root,Scenes pictures,Scene[] plan)
    {
        string work=Directory.CreateDirectory(Path.Combine(root,"scratch","cap"+cap)).FullName;
        var rows=new Row[plan.Length];
        Task.Run(()=>Locator.Run(Runtime,work,true,CancellationToken.None,async locator=>
        {
            for(int i=0;i<plan.Length;i++)
            {
                var video=pictures.Render(plan[i]);
                var hash=Convert.ToHexString(SHA256.HashData(video));
                long ticks=Stopwatch.GetTimestamp();
                var key=new Ticket(1,i+1,Time.Us(ticks),i+1,0);
                var mesh=await locator.Ask(key,ticks,video);
                var eyes=mesh.Eyes;
                if(eyes.Key!=key)throw new InvalidDataException("echo");
                Position? p=eyes.BothReliable?new Position(eyes.Right.A,eyes.Left.B):null;
                rows[i]=new(hash,p,eyes.SingleFace?1:0,0);
            }
        })).GetAwaiter().GetResult();
        // Raw mesh count is recorded before corners() collapses two faces and
        // malformed single results into the same veto. No image or points.
        using var info=new BinaryReader(File.OpenRead(Path.Combine(work,"counts.bin")));
        if(info.ReadByte()!=cap)throw new InvalidDataException("cap");
        for(int i=0;i<rows.Length;i++)
        {
            int count=info.ReadByte();
            long cost=info.ReadInt64();
            if(count>cap || cost<=0 || (count==0)!=(rows[i].Faces==0) || count!=1 && rows[i].Site.HasValue)
                throw new InvalidDataException("locator status");
            rows[i]=rows[i] with {Faces=count,Cost=cost};
        }
        if(info.BaseStream.Position!=info.BaseStream.Length)throw new InvalidDataException("surplus");
        var costs=rows.Zip(plan).Where(t=>t.Second.Pose>=0).Select(t=>t.First.Cost).Order().ToArray();
        Console.WriteLine($"CPU cap={cap} single drawing n={costs.Length} detect p50us={costs[costs.Length/2]} p95us={costs[costs.Length*95/100]}");
        return rows;
    }

    private static void Compare(string root,Scene[] plan,Row[] a,Row[] b)
    {
        using var output=new StreamWriter(File.Open(Path.Combine(root,"evidence","paired.csv"),FileMode.CreateNew));
        output.WriteLine("frame,video_ms,group,pose,sha256,cap1,cap2,corner_delta_px,break1,break2,detect1_us,detect2_us");
        int total=0;
        var lines=new string[plan.Length];
        var single=Enumerable.Range(0,plan.Length).Where(i=>plan[i].Pose>=0).ToArray();
        int shared=single.Count(i=>a[i].Site!=null && b[i].Site!=null);
        int only1=single.Count(i=>a[i].Site!=null && b[i].Site==null);
        int only2=single.Count(i=>b[i].Site!=null && a[i].Site==null);
        Console.WriteLine($"SINGLE n={single.Length} both usable={shared} only1={only1} only2={only2} neither={single.Length-shared-only1-only2}");
        foreach(string baseline in plan.Select(s=>s.Group).Distinct().Where(s=>s.EndsWith("-open")))
        {
            var moving=Enumerable.Range(0,plan.Length).Where(i=>plan[i].Group==baseline[..^5]).ToArray();
            var open=Enumerable.Range(0,plan.Length).Where(i=>plan[i].Group==baseline).ToArray();
            if(open.Length!=moving.Length)throw new InvalidDataException("control length");
            int onlyClosed=0,onlyOpen=0,onlyClosed2=0,onlyOpen2=0,visible=0;
            foreach(var (i,j) in moving.Zip(open))
            {
                if((plan[i] with {Pose=0,Group=baseline})!=plan[j] || plan[i].Pose==0 && a[i].Digest!=a[j].Digest)
                    throw new InvalidDataException("eye-only control");
                if(a[i].Digest!=a[j].Digest)visible++;
                if(b[i].Faces==0 && b[j].Faces>0)onlyClosed2++;
                if(b[j].Faces==0 && b[i].Faces>0)onlyOpen2++;
                if(a[i].Faces==0 && a[j].Faces>0)onlyClosed++;
                if(a[j].Faces==0 && a[i].Faces>0)onlyOpen++;
            }
            Console.WriteLine($"CONTROL {baseline[..^5]} changed={visible} empty only in moving-eye sequence={onlyClosed}/{onlyClosed2}, only in open sequence={onlyOpen}/{onlyOpen2}");
        }
        foreach(var group in Enumerable.Range(0,plan.Length).GroupBy(i=>plan[i].Group))
        {
            int missing1=0,missing2=0,two=0,invalid1=0,invalid2=0,diff=0,break1=0,break2=0,common=0;
            double max=0,sum=0;
            foreach(int i in group)
            {
                if(a[i].Digest!=b[i].Digest)throw new InvalidDataException("different input");
                total++;
                if(a[i].Faces==0)missing1++;
                if(b[i].Faces==0)missing2++;
                if(b[i].Faces==2)two++;
                if(a[i].State=="invalid")invalid1++;
                if(b[i].State=="invalid")invalid2++;
                if(a[i].State!=b[i].State)diff++;
                double? delta=null;
                if(a[i].Site is {} p && b[i].Site is {} q)
                {
                    static double Dist(Pixel u,Pixel v)=>double.Hypot(u.X-v.X,u.Y-v.Y);
                    delta=Math.Max(Dist(p.A,q.A),Dist(p.B,q.B));
                    sum+=delta.Value;
                    max=Math.Max(max,delta.Value);
                    common++;
                }
                bool Jump(Row[] series)=>i>0 && plan[i-1].Group==group.Key && series[i-1].Site is {} prev &&
                    series[i].Site is {} site && !site.Continuous(prev);
                bool x=Jump(a),y=Jump(b);
                if(x)break1++;
                if(y)break2++;
                lines[i]=$"{i+1},{(i+1)*20},{group.Key},{plan[i].Pose},{a[i].Digest},{a[i].State},{b[i].State},{delta:F4},{x},{y},{a[i].Cost},{b[i].Cost}";
            }
            Console.WriteLine($"DRAW {group.Key} n={group.Count()} empty={missing1}/{missing2} two={two} invalid={invalid1}/{invalid2} stateDiff={diff} jump={break1}/{break2} common={common} deltaPx={sum/Math.Max(1,common):F2}/{max:F2}");
            if(group.Key.StartsWith("fixed",StringComparison.Ordinal))
            {
                // Start both sessions only after the shape is stationary.
                int[] held=group.TakeLast(Scenes.FixedLength).ToArray();
                if(held.Length!=Scenes.FixedLength || held.Any(i=>a[i].State is not ("ok" or "empty") ||
                    b[i].State is not ("ok" or "empty"))) throw new InvalidDataException("fixed geometry");
                var one=StopStudy.Replay(held.Select(i=>a[i].Site));
                var twoResult=StopStudy.Replay(held.Select(i=>b[i].Site));
                Console.WriteLine($"REPLAY {group.Key} cap1={one} cap2={twoResult}");
                bool stress=group.Key is "fixed15" or "fixed16";
                if(one!=twoResult || one!=(stress?(4,3,Early.Repeated,4):(0,0,Early.None,0)) ||
                    held.Any(i=>a[i].Site.HasValue!=(plan[i].Pose==0 || !stress) ||
                        b[i].Site.HasValue!=a[i].Site.HasValue))
                    throw new InvalidDataException("fixed control "+group.Key);
            }
            if(group.Key is "normal" or "fixed0" or "fixed0-open" && common!=group.Count() ||
                group.Key is "reset" or "gap" && (missing1!=group.Count() || missing2!=group.Count()) ||
                group.Key=="pair" && (two!=group.Count() || group.Any(i=>a[i].Site==null)))
                throw new InvalidDataException("control "+group.Key);
        }
        if(total!=plan.Length)throw new InvalidDataException("pair count");
        foreach(string line in lines)output.WriteLine(line);
        Console.WriteLine("PASS fixed replay raw outer corners, virtual rest only, no crop or personal inference");
        Console.WriteLine($"PASS paired inputs {total} image hashes, 20 ms synthetic VIDEO stamps; states and position changes counted separately");
    }
}
