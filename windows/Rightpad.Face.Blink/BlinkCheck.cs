using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.Demonstration;
using Rightpad.Face.LoadStudy;
using static Rightpad.Face.EyeActions.Checks;

namespace Rightpad.Face.EyeActions;

internal static class BlinkCheck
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
            Checks.Run();
            Scenarios.Verify();
            BlinkCases.Verify();
            Illustrations.Verify(root);
            Compare(root);
            Console.WriteLine("PASS continuity, constructed sources, CPU only, no device, no real input");
            return 0;
        }
        catch(Exception error) { Console.Error.WriteLine(error); return 1; }
    }

    // Only procedural images. Raw BGRA is reduced and rotated exactly once.
    private static byte[] Picture(byte[] raw)
    {
        var kernel=new PixelKernel();
        var small=new byte[FrameBridge.Reduced];
        try { PixelKernel.Reduce(raw,small);return kernel.Rotate(small); }
        finally { Array.Clear(small); }
    }

    private static void Render(byte[] picture,byte[] video,double scale,int shift,double shade,int angle,bool glasses,int span,int black,int dy,bool mask)
    {
        var a=MemoryMarshal.Cast<byte,uint>(picture);
        var b=MemoryMarshal.Cast<byte,uint>(video.AsSpan());
        uint border=(uint)(black+span/8)*0x10101|0xff000000;
        b.Fill(border);
        var tone=Enumerable.Range(0,256).Select(x=>(uint)(black+(x*span+127)/255)).ToArray();
        var (sin,cos)=Math.SinCos(angle*Math.PI/180);
        for(int y=0;y<1080;y++)
        {
            for(int x=0;x<1920;x++)
            {
                int ox=(int)Math.Round(((x-960-shift)*cos+(y-500-dy)*sin)/scale)+960;
                int oy=(int)Math.Round(((y-500-dy)*cos-(x-960-shift)*sin)/scale)+500;
                if((uint)ox>=1920 || (uint)oy>=1080) continue;
                uint color=a[oy*1920+ox];
                if(glasses && oy>360 && oy<610)
                {
                    int t=Math.Abs(ox-960);
                    int v=(t-139)*(t-139)+2*(oy-490)*(oy-490);
                    if(v is >13000 and <16200 || (t<26 || t is >=264 and <320) && Math.Abs(oy-475)<7)
                        color=0xff272732;
                    else if(v<13000 && Math.Abs(t+oy-600)<19)color=0xffb3b9bd;
                }
                if(mask && oy>570+Math.Abs(ox-960)/3 && Math.Abs(ox-960)<290)
                    color=0xffddc498;
                if(shade!=1)
                {
                    double factor=shade+(1-shade)*Math.Clamp((ox-700)/520d,0,1);
                    color=0xff000000|(uint)((color&255)*factor)|((uint)((color>>8&255)*factor)<<8)|
                          ((uint)((color>>16&255)*factor)<<16);
                }
                b[y*1920+x]=0xff000000|tone[color&255]|(tone[color>>8&255]<<8)|(tone[color>>16&255]<<16);
            }
        }
    }

    private static void Compare(string root)
    {
        string folder=Directory.CreateDirectory(Path.Combine(root,"evidence","drawn")).FullName;
        byte[][] raw=Enumerable.Range(0,4).Select(x=>DrawnFace.Create(folder,x)).ToArray();
        byte[][] scenes=raw.Select(Picture).ToArray();
        var buffer=new byte[FrameBridge.Reduced];
        try
        {
            const string role="video";
            var work=Directory.CreateDirectory(Path.Combine(root,"scratch",role)).FullName;
            Task.Run(()=>Locator.Run(Runtime,work,true,CancellationToken.None,async locator=>
            {
                long n=await BlinkStream.Verify(locator,raw,scenes);
                var costs=new List<long>();
                foreach(var (scale,shade,roll,glasses,dy,mask,span,black) in new[]{
                    (1d,1d,0,false,0,false,255,0),(.8,.55,10,true,0,true,255,0),
                    (.95,.5,-15,true,130,true,255,0),(1.12,.65,8,true,200,true,255,0),(.95,.5,-15,true,0,false,75,8)})
                {
                    int missed=0,ambiguous=0,noSupport=0,disagree=0,closed=0,rest=0;
                    double largest=0;
                    Position? prior=null;
                    foreach(var dx in new[]{0,-165,215})
                    foreach(int pose in new[]{0,0,0,3,3,3,0,0,0,1,0,2,0,0})
                    {
                        Render(scenes[pose],buffer,scale,dx,shade,roll,glasses,span,black,dy,mask);
                        long ticks=Stopwatch.GetTimestamp();
                        var k=new Ticket(1,++n,Time.Us(ticks),n,0);
                        var mesh=await locator.Ask(k,ticks,buffer);
                        costs.Add(Time.Now-k.ArrivalUs);
                        if(!mesh.Eyes.BothReliable)
                        {
                            if(mesh.Eyes.SingleFace) ambiguous++;
                            else { missed++; if(pose==3)closed++;if(pose==0)rest++; }
                            continue;
                        }
                        if(mesh.Support==null)noSupport++;
                        var p=new Position(mesh.Eyes.Right.A,mesh.Eyes.Left.B);
                        if(prior is {} last && (costs.Count-1)%14!=0)
                        {
                            if(!p.Continuous(last))disagree++;
                            largest=Math.Max(largest,Math.Abs(p.Span/last.Span-1));
                        }
                        prior=p;
                    }
                    Assert(missed==0 && ambiguous==0 && disagree==0 && noSupport==0,
                        "illustrated blink lost, ambiguous or displaced");
                    Console.WriteLine($"DRAW {role} x{scale:F2} range={span} dy={dy} mask={mask} missing={missed}/42 closed={closed}/9 open={rest}/27 amb={ambiguous} noAnchors={noSupport} discontinuous={disagree} maxScaleDiff={largest:F3}");
                }
                costs.Sort();
                Console.WriteLine($"CPU {role} {costs.Count} frames p95us={costs[costs.Count*95/100]}");
            })).GetAwaiter().GetResult();
        }
        finally
        {
            foreach(var scene in scenes)Array.Clear(scene);
            foreach(var input in raw)Array.Clear(input);
            Array.Clear(buffer);
        }
    }
}
