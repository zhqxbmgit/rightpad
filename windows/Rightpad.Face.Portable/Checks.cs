using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Text.Json;

namespace Rightpad.Face.Portable;

internal static partial class Checks
{
    private static readonly Family[] Families=[Family.LegacyB,Family.Tcn];
    private static readonly Guid Lesson=new("a1000000-2222-3333-4444-555555555555");
    private static readonly Guid TestDay=new("a2000000-2222-3333-4444-555555555555");
    private static readonly Guid Report=new("a3000000-2222-3333-4444-555555555555");
    private static readonly DateTime Day=new(2025,1,1,10,0,0,DateTimeKind.Utc);
    private static string Evidence=>Path.Combine(Directory.GetParent(Scratch)!.FullName,"evidence");
    private static LocalStore Copy(string name)=>LocalStore.Generated(Path.Combine(Scratch,"copies",name));
    private static LocalStore Original=>Copy("portable");
    private static LocalStore Moved=>Copy(@"另一位置\更换电脑后的资料");
    private static LocalStore Only=>Copy(@"models only");
    private static string Proof(string name)=>Path.Combine(Scratch,name);

    [STAThread]
    private static int Main(string[] args)
    {
        if(args.Length!=1 || args[0] is not ("--export" or "--verify" or "--relocated" or "--faults" or "--final"
            or "--pair-preflight" or "--pair-write" or "--pair-compare" or "--pair-restore"))
            return 64;
        System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        Demand(Path.GetFileName(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))=="Verify");
        NoLinks(Evidence);
        switch(args[0])
        {
            case "--pair-preflight":
            case "--pair-write":
            case "--pair-compare":
            case "--pair-restore": PairTest(args[0]); break;
            case "--export": Export(); break;
            case "--verify": Verify(); break;
            case "--relocated": Relocated(); break;
            case "--faults": Faults(); break;
            case "--final":
                CheckInventory(Original);
                CheckInventory(Moved);
                VerifyModels(Only);
                Console.WriteLine("PASS cold final, source copy and restored copy unchanged");
                break;
        }
        Demand(!System.Diagnostics.Process.GetCurrentProcess().Modules.Cast<System.Diagnostics.ProcessModule>()
            .Any(m=>m.ModuleName.StartsWith("nvcuda",StringComparison.OrdinalIgnoreCase) ||
                m.ModuleName.StartsWith("onnxruntime_providers_cuda",StringComparison.OrdinalIgnoreCase)));
        return 0;
    }

    private static void PairTest(string action)
    {
        var copy=Copy(@"first backup\face");
        Demand(copy.Root==Path.Combine(Scratch,"copies","first backup","face"));
        foreach(string path in new[]{ Path.Combine(Scratch,"generated-vault","models.rpe"),
            Path.Combine(Scratch,"generated-tcn","tcn.rpt") }) NoLinks(path);
        switch(action)
        {
            case "--pair-preflight":
                CurrentPair.Run(copy,"source-check");
                Demand(!Path.Exists(copy.Root));
                Reject(()=>CurrentPair.Run(copy,"unsupported"),"unknown operation");
                break;
            case "--pair-write":
                CurrentPair.Run(copy,"write-current");
                var prior=copy.CheckBackup();
                Reject(()=>CurrentPair.Run(copy,"write-current"),"no duplicate current export");
                Demand(copy.CheckBackup()==prior);
                break;
            case "--pair-compare":
                CurrentPair.Run(copy,"compare-current");
                foreach(var f in Families)
                {
                    var source=LocalStore.PreviewOriginal(f);
                    var current=source.Versions.Single(x=>x.Current);
                    Demand(source.Versions.Length==2 && copy.List(f) is [{Current:true,Usable:true} only] &&
                           only.Id==current.Id);
                }
                CopyTree(copy.Root,Copy(@"new computer\face").Root);
                break;
            case "--pair-restore":
                CurrentPair.Run(Copy(@"new computer\face"),"cold-copy");
                break;
        }
        Console.WriteLine("PASS "+action+" generated current pair");
    }

    private static void Export()
    {
        var sources=Families.Select(LocalStore.PreviewOriginal).ToArray();
        Demand(sources.All(s=>s.Versions.Length==2 && s.Versions.Count(v=>v.Current)==1));
        var store=Original;
        using(var panel=new ManagementPanel(store,sources))
        {
            Screenshot(panel,"01-export");
            panel.PreviewExport();
            Screenshot(panel,"02-confirm");
        }
        Demand(!Directory.Exists(store.Root));
        store.Export(sources.Select(s=>(s,s.Versions.Select(v=>v.Id).ToArray())).ToArray());
        Disk.New(Proof("replay.json"),Disk.Encode(Traces(store)));

        var proposed=store.PreviewSamples(Lesson);
        Demand(!Directory.Exists(Path.Combine(store.Root,"samples")));
        proposed.Confirm(Day,"generated 24 clips",Partition.Train,Groups());
        Reject(()=>proposed.Confirm(Day,"",Partition.Train,Groups()),"double confirmation");
        store.PreviewSamples(TestDay).Confirm(Day.AddDays(1),"generated holdout",Partition.Independent,
            [new(0,Omission.None,Frames(0)), new(1,Omission.Interrupted,[])]);
        using var tcn=store.OpenCurrent(Family.Tcn);
        var review=new Review(Report,Family.Tcn,tcn.Info.Id,Day.AddDays(2),
            [new(Lesson,16,Partition.Independent),new(TestDay,0,Partition.Independent)],
            new(0,0,0,0,0),new(0,0,0,0,0),0,0,0,"constructed, no human trial","构造反馈，仅供测试",null);
        Reject(()=>store.SaveReview(review,false),"unconfirmed review");
        store.SaveReview(review,true);
        var inventory=store.InspectAll();
        Demand(inventory is { LegacyVersions:2,TcnVersions:2,Lessons:2,Evaluations:1,
            TrainClips:16,IndependentClips:9,MissingReferences:0,LegacySelected:true,TcnSelected:true });
        var audit=store.CheckBackup();
        Demand(audit.Backup==BackupStatus.NoRecord);
        using(var home=new ManagementPanel(store))
        {
            home.ShowInventory(audit);
            Screenshot(home,"07-before-copy");
        }
        Reject(()=>store.RecordForBackup(audit,false),"unconfirmed backup record");
        store.RecordForBackup(audit,true);
        Disk.New(Proof("inventory.json"),Disk.Encode(inventory));
        Console.WriteLine("PASS two families, four versions, 24+1 usable clips, 16 training, 9 independent, 1 interrupted omitted, one report");
    }

    private static IEnumerable<ClipInput> Groups()
    {
        foreach(var p in Prompt.Plan())yield return new(p.Group,Omission.None,Frames(p.Group));
    }

    // A linear ramp has an analytic bilinear interpolation. Use two different
    // ramps to check order and reproduce the unmodified r4 4K crop's output.
    // Only the aligned gray values leave this method. No raw frame on disk.
    private static EyeFrame ConstructedCrop(long at)
    {
        var bgra=new byte[EyeCrop.Bytes];
        var gray=new double[EyeCrop.Pair];
        var (sin,cos)=Math.SinCos(-22*Math.PI/180);
        for(int e=0;e<2;e++)
        {
            int cx=e==0 ? 1100 : 840;
            double x=1919.5+cos*(2*cx-1919)+sin;
            double y=1079.5-sin*(2*cx-1919)+cos;
            for(int j=-108;j<=108;j++)
            for(int k=-108;k<=108;k++)
            {
                int p=4*(((int)y+j)*EyeCrop.RawWidth+(int)x+k);
                bgra[p]=(byte)(e==0 ? 120+k : 120-j);
                bgra[p+1]=(byte)(e==0 ? 135-j : 135-k);
                bgra[p+2]=81;
                bgra[p+3]=255;
            }
            // The analytic surface validates the image. Persist the actual
            // bilinear samples in the r4 operation order, retaining its rounding
            // at the float boundary as well as the original double moments.
            static double Gray(byte[] image,int p)=>.114*image[p]+.587*image[p+1]+.299*image[p+2];
            double step=180.0/128,ax=step*cos,ay=-step*sin;
            for(int r=0;r<64;r++)
            {
                double px=x-63.5*ax-(r-31.5)*ay,py=y-63.5*ay+(r-31.5)*ax;
                for(int c=0;c<128;c++,px+=ax,py+=ay)
                {
                    int p=4*((int)py*EyeCrop.RawWidth+(int)px),q=p+4*EyeCrop.RawWidth;
                    double fx=px-(int)px,fy=py-(int)py;
                    double sample=(Gray(bgra,p)*(1-fx)+Gray(bgra,p+4)*fx)*(1-fy)+
                        (Gray(bgra,q)*(1-fx)+Gray(bgra,q+4)*fx)*fy;
                    double u=(c-63.5)*step,v=(r-31.5)*step;
                    double k=x-(int)x+u*cos+v*sin,j=y-(int)y-u*sin+v*cos;
                    double analytic=.114*(e==0 ? 120+k : 120-j)+.587*(e==0 ? 135-j : 135-k)+.299*81;
                    Demand(Math.Abs(sample-analytic)<1E-8,"Unexpected reference ramp");
                    gray[e*EyeCrop.Size+r*128+c]=sample;
                }
            }
        }
        var key=new Ticket(1,1,at,1,0);
        var sites=new Location(key,-22,false,true,true,new(new(1070,540),new(1130,540)),new(new(810,540),new(870,540)));
        var expected=new float[EyeCrop.Pair];
        Demand(EyeCrop.TryPair(new HeldFrame(key,bgra,false),sites,at,expected));
        var frame=EyeFrame.Aligned(at,gray);
        var actual=new float[EyeCrop.Pair];
        frame.ToNetwork(actual);
        Demand(actual.AsSpan().SequenceEqual(expected),"Stored grayscale must match EyeCrop exactly");
        return frame;
    }

    private static IEnumerable<EyeFrame> Frames(int group)
    {
        var pair=new float[EyeCrop.Pair];
        var raw=new double[pair.Length];
        for(int i=0;i<80;i++)
        {
            for(int j=0;j<pair.Length;j++)
            {
                pair[j]=((j+i+group)%19-9)*.125f;
                raw[j]=87.375+pair[j]*26.25+(j%7)*.019;
            }
            pair[0]=i is >=12 and <22 ? 1 : -1;
            pair[EyeCrop.Size]=i is >=42 and <53 ? 1 : -1;
            long at=22000L+i*45000L+(i%5)*313;
            if(group==1 && i==0) yield return ConstructedCrop(at);
            else if(group%2==0) yield return EyeFrame.Normalized(at,pair);
            else
            {
                raw[0]=87+pair[0]*16;
                raw[EyeCrop.Size]=87+pair[EyeCrop.Size]*16;
                yield return EyeFrame.Aligned(at,raw);
            }
        }
        Array.Clear(pair);
        Array.Clear(raw);
    }

    private static void VerifyFrames(LocalStore store)
    {
        var before=new float[EyeCrop.Pair];
        var after=new float[EyeCrop.Pair];
        int count=0;
        var meta=store.Inspect(Lesson,false);
        using var cpu=store.OpenCurrent(Family.Tcn);
        foreach(var p in Prompt.Plan())
        {
            var split=p.Check?Partition.Independent:Partition.Train;
            var frames=store.LoadClip(Lesson,p.Group,split);
            Demand(frames.Length==80 && meta.Clips[p.Group].Cue==p.Cue.ToString());
            int n=0;
            var reference=new List<LampStep>();
            cpu.Reset();
            foreach(var input in Frames(p.Group))
            {
                var saved=frames[n++];
                Demand(input.RelativeUs==saved.RelativeUs && saved.Encoding==input.Encoding &&
                    input.Values.Span.SequenceEqual(saved.Values.Span),"Stored eye data changed");
                input.ToNetwork(before);
                saved.ToNetwork(after);
                Demand(before.AsSpan().SequenceEqual(after));
                reference.Add(cpu.Replay(before,input.RelativeUs));
                count++;
            }
            // Replay cold data through the original r4 clip validity gate.
            cpu.Reset();
            using var clip=new GuideClip(p,0);
            long sequence=0;
            foreach(var frame in frames)
            {
                frame.ToNetwork(after);
                clip.Add(new Ticket(1,++sequence,frame.RelativeUs,sequence,0),frame.RelativeUs,after);
            }
            int position=0;
            Demand(clip.Complete(Prompt.SpanMs*1000L,p.Check,(q,at,data)=>
            {
                Demand(q==p && cpu.Replay(data,at)==reference[position++],"CPU replay mismatch");
            }) && position==80 && clip.Empty);
        }
        Demand(count==1920 && store.Inspect(TestDay,false).Clips[1].Excluded==Omission.Interrupted);
        Console.WriteLine("PASS 1920 timestamped pairs exact, 4K EyeCrop reference, raw gray and normalized float, r4 GuideClip and CPU decisions");
    }

    private static string[] Traces(LocalStore store)
    {
        var result=new List<string>();
        var pixels=new float[EyeCrop.Pair];
        foreach(var family in Families)
        {
            var list=store.List(family);
            Demand(list.Length==2 && list.Count(x=>x.Current)==1 && list.All(x=>x.Usable));
            using var current=store.OpenCurrent(family);
            Demand(current.Info.Id==list.Single(x=>x.Current).Id);
            if(family==Family.Tcn)
            {
                using var stream=store.OpenTcnStream();
                Demand(stream.Empty && stream.Info.Id==current.Info.Id);
                var cycle=new Cycle();
                foreach(var frame in Frames(0))
                {
                    frame.ToNetwork(pixels);
                    var p=stream.Observe(pixels,frame.RelativeUs);
                    var d=cycle.Receive(frame.RelativeUs,(Phase)p.Phase);
                    Demand(current.Replay(pixels,frame.RelativeUs)==new LampStep((int)d.Light,(int)d.Start,
                        p.Phase,p.None,p.Left,p.Right,p.Relax),"Original session received different TCN data");
                    frame.Dispose();
                }
                stream.Reset();
                Demand(stream.Empty);
            }
            foreach(var row in list.OrderBy(x=>x.Id))
            {
                using var cpu=store.OpenVersion(family,row.Id);
                List<LampStep> steps=[];
                foreach(var frame in Frames(0))
                {
                    frame.ToNetwork(pixels);
                    steps.Add(cpu.Replay(pixels,frame.RelativeUs));
                }
                Demand(steps.Count(x=>x.Start==1)==1 && steps.Count(x=>x.Start==2)==1,"Lamp starts");
                result.Add(Disk.Digest(JsonSerializer.SerializeToUtf8Bytes(steps)));
            }
        }
        Demand(result.Distinct().Count()==4,"Distinct graph traces required");
        return result.ToArray();
    }

    private static void VerifyModels(LocalStore store)
    {
        Demand(Traces(store).SequenceEqual(Disk.Read<string[]>(Proof("replay.json"))));
        Console.WriteLine("PASS 4 CPU model traces, both sides and version choices, 320 frames, current TCN stream parity");
    }

    private static void CheckInventory(LocalStore store)
    {
        var audit=store.CheckBackup();
        Demand(audit.Backup==BackupStatus.Matches &&
            audit.Found==Disk.Read<Inventory>(Proof("inventory.json")),"Incomplete transfer");
        VerifyModels(store);
        var review=store.ReadReview(Report);
        Demand(review.Feedback=="构造反馈，仅供测试" && review.Accepted==null && review.Checked.Length==2);
    }

    private static void CopyTree(string source,string dest)
    {
        Demand(LocalStore.Under(source,Scratch) && LocalStore.Under(dest,Scratch) &&
            !LocalStore.Under(dest,source) && !Path.Exists(dest));
        NoLinks(source);
        Disk.Folder(dest);
        foreach(var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            NoLinks(entry.FullName);
            var to=Path.Combine(dest,entry.Name);
            if(entry is DirectoryInfo) CopyTree(entry.FullName,to);
            else File.Copy(entry.FullName,to,false);
        }
    }

    private static void Verify()
    {
        var store=Original;
        foreach(var f in Families)
        {
            var snapshot=LocalStore.PreviewOriginal(f);
            store.VerifyOriginal(snapshot,snapshot.Versions.Select(v=>v.Id).ToArray());
        }
        CheckInventory(store);
        VerifyFrames(store);
        CopyTree(store.Root,Moved.Root);
        CopyTree(Path.Combine(store.Root,"models"),Path.Combine(Only.Root,"models"));
        BackupCopies();
        Console.WriteLine("PASS fresh process checked all four sources against their exported data and replay");
    }

    private static void Relocated()
    {
        // Does not open an original encrypted source, use DPAPI, or consult the first copy.
        RestoreCopies();
        var store=Moved;
        CheckInventory(store);
        VerifyFrames(store);
        VerifyModels(Only);
        Demand(!Directory.Exists(Path.Combine(Only.Root,"samples")) && Only.InspectAll().Lessons==0);
        using var panel=new ManagementPanel(store);
        Screenshot(panel,"03-home");
        panel.ShowInventory(store.CheckBackup());
        Screenshot(panel,"04-verified");
        panel.ShowList(Family.Tcn);
        Screenshot(panel,"05-versions");
        var tcn=store.List(Family.Tcn);
        panel.Preview(store.PreviewChange(Family.Tcn,tcn.Single(x=>!x.Current).Id));
        Screenshot(panel,"06-change");
        foreach(var f in Families)
        {
            var versions=store.List(f);
            var previous=versions.Single(v=>v.Current);
            var alternate=versions.Single(v=>!v.Current);
            var change=store.PreviewChange(f,alternate.Id);
            var stale=store.PreviewChange(f,alternate.Id);
            change.Confirm();
            Reject(()=>change.Confirm(),"double selection");
            Reject(()=>stale.Confirm(),"stale preview");
            using var rolled=store.OpenCurrent(f);
            Demand(rolled.Info.Id==alternate.Id);
            var other=Families.Single(x=>x!=f);
            Demand(store.List(other).Single(x=>x.Current).Id==OriginalId(other));
            store.PreviewChange(f,previous.Id).Confirm();
        }
        CheckInventory(store);
        Console.WriteLine("PASS relocated Unicode path, full backup check, models-only, independent rollback, restored selection, eight detached screens");
    }
    private static Guid OriginalId(Family family)=>Only.List(family).Single(x=>x.Current).Id;

    private static void Screenshot(Grid board,string name)
    {
        Demand(PresentationSource.FromVisual(board)==null);
        board.Measure(new Size(1040,700));
        board.Arrange(new Rect(0,0,1040,700));
        board.UpdateLayout();
        void Check(DependencyObject obj)
        {
            if(obj is FrameworkElement el && el is Button or TextBlock)
            {
                var p=el.TranslatePoint(new Point(),board);
                Demand(p.X>=0 && p.Y>=0 && p.X+el.ActualWidth<=1040 && p.Y+el.ActualHeight<=700,
                    "Layout "+name);
                if(el is Button)Demand(el.ActualWidth>=190 && el.ActualHeight>=60);
            }
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(obj);i++) Check(VisualTreeHelper.GetChild(obj,i));
        }
        Check(board);
        var image=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
        image.Render(board);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Open(Path.Combine(Evidence,name+".png"),FileMode.CreateNew);
        encoder.Save(file);
    }
}
