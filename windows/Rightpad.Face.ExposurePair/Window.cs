using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Rightpad.Face.ExposurePair;

internal sealed partial class Panel
{
    internal static void Demo()
    {
        var window=new Window{Title="夜间曝光对照 · 仅离线模拟",Background=Ink,
            Width=Math.Min(Width+20,SystemParameters.WorkArea.Width),Height=Math.Min(Height+52,SystemParameters.WorkArea.Height),
            WindowStartupLocation=WindowStartupLocation.CenterScreen};
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(125)};
        using var stop=new CancellationTokenSource();
        Task<Comparison>? work=null;
        bool ended=false;
        Panel view=null!;
        void Leave(bool consent)
        {
            if(ended) return;
            ended=true;
            stop.Cancel();timer.Stop();
            if(consent) view.handoff?.Click(Environment.TickCount64,window.IsActive &&
                window.WindowState!=WindowState.Minimized && view.pair!=null);
            window.Close();
        }
        void Start(Scene next)
        {
            if(ended || work is {IsCompleted:false}) return;
            view.Running();
            var token=stop.Token;
            work=Task.Run(()=>Simulated.Run(next,true,token));
            view.scene=next;
        }
        view=new Panel(Start,Leave);
        window.Content=view.surface;
        window.Deactivated+=(_,_)=>Leave(false);
        window.StateChanged+=(_,_)=>{ if(window.WindowState==WindowState.Minimized) Leave(false); };
        window.Closing+=(_,_)=>{ ended=true;stop.Cancel();timer.Stop(); };
        long tick=Environment.TickCount64;
        timer.Tick+=(_,_)=>
        {
            long now=Environment.TickCount64;
            bool stalled=now-tick>500;
            tick=now;
            if(ended) return;
            if((work!=null && stalled) || view.handoff?.Valid(now,window.IsActive)==false) { Leave(false);return; }
            if(work?.IsCompleted==true)
            {
                if(!work.IsCompletedSuccessfully) { Leave(false);return; }
                view.Ready(work.Result,view.scene);
                work=null;
            }
        };
        try
        {
            timer.Start();window.ShowDialog();
            view.Clear();
            // User sees a simulation. Never emit a line to stdout, logs, files or a service.
            _=view.handoff?.ReceiveLocally(work==null && ended);
        }
        finally
        {
            timer.Stop();stop.Cancel();view.Discard();
            if(work!=null)
            {
                try { work.GetAwaiter().GetResult().Dispose(); }
                catch(OperationCanceledException) { }
            }
        }
    }

    internal static void CheckView(string folder)
    {
        Scene? requested=null;
        bool? consent=null;
        var view=new Panel(s=>requested=s,c=>consent=c);
        int pages=0;
        void Check(bool test)=>Checks.Require(test,"interface");
        void Press(string text)
        {
            var button=view.root.Children.OfType<Button>().Single(b=>Equals(b.Content,text));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
        }
        void Verify(string? filename)
        {
            foreach(int width in new[]{Width,885})
            {
                int height=width*Height/Width;
                view.surface.Measure(new Size(width,height));
                view.surface.Arrange(new Rect(0,0,width,height));
                view.surface.UpdateLayout();
                var labels=view.root.Children.OfType<TextBlock>().Select(x=>x.Text).ToArray();
                Check(labels.Any(t=>t.Contains("无摄像头")));
                Check(view.root.Children.OfType<Button>().All(b=>b.ActualHeight==62 && b.ActualWidth>=204));
                if(view.pair!=null)
                {
                    if(view.page==Selection.Pictures) Check(view.images.Count==(view.pair.Suitable?4:2));
                    else Check(labels.Contains("开  ·  左") && labels.Contains("关  ·  右") &&
                        labels.Contains("不足")!=view.pair.Suitable);
                }
                pages++;
                if(width!=Width || filename==null) continue;
                var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                image.Render(view.surface);
                var encoder=new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(image));
                using var file=File.Open(Path.Combine(folder,filename+".png"),FileMode.CreateNew);
                encoder.Save(file);
            }
        }
        Verify("home");Press("开始模拟对照");
        view.Running();Verify("running");
        Press("停止并丢弃");Check(consent==false);
        foreach(var scene in Enum.GetValues<Scene>())
        {
            Check(requested==scene);
            using var data=Simulated.Run(scene);
            Checks.SceneCheck(data,scene);
            view.Ready(data,scene);
            Verify(scene.ToString());
            Press("分侧明细");
            Verify(scene is Scene.Lift or Scene.Lost or Scene.Equal?"counts-"+scene:null);
            Press("放大对照");
            Press("下个示例");Check(requested==(Scene)(((int)scene+1)%5));
            if(scene==Scene.Dim)
            {
                Press("关闭，不发送");Check(consent==false);
                Check(view.handoff!.ReceiveLocally(true)==null);
            }
            else
            {
                Press("模拟交给助手并关闭");Check(consent==true);
                view.handoff!.Click(Environment.TickCount64,true);
                Check(view.handoff.ReceiveLocally(true)?.StartsWith(Summary.Prefix)==true);
                Check(view.handoff.ReceiveLocally(true)==null);
            }
            view.Discard();Check(data.Closed && view.images.Count==0);
        }
        Console.WriteLine($"PASS {pages} offscreen states, five scenarios, controls, refusal and local handoff");
    }
}
