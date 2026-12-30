using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rightpad.Face.Binocular;
using Rightpad.Face.Tcn;
using Rightpad.Face.TcnTrial;

namespace Rightpad.Face.TcnTrial
{
    internal sealed partial class Trial
    {
        internal static Trial Generated()=>new Trial(new CancellationTokenSource(),new Simulated(),true);
        private sealed class Simulated:IRecognizer
        {
            public bool Empty{get;private set;}=true;
            public void Reset()=>Empty=true;
            public Prediction Predict(ReadOnlySpan<float> pair,long at)
            {
                Empty=false;
                return new(new Scores(1,0,0,1),Phase.Rest);
            }
        }
    }
}

namespace Rightpad.Face.PersonalFit
{
    internal static class Live
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if(args is not ["--verify"] || !Host.Here.EndsWith(@"\candidate\check") ||
                Environment.GetEnvironmentVariable("CUDA_VISIBLE_DEVICES")!="-1" ||
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")) ||
                !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("RIGHTPAD_ONSET_ONCE")))return 64;
            try
            {
                RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                Checks.Run();
                app.Shutdown();
                return 0;
            }
            catch(Exception error){Console.Error.WriteLine(error);return 1;}
        }
    }

    internal static class Checks
    {
        internal static long Clock=1_000_000;
        private static volatile LiveSource? active;
        private static long serial;
        private static byte[] source=[];
        private static void Expect(bool ok,string why)
        {
            if(!ok)throw new InvalidDataException(why);
        }
        internal static async Task Capture(LiveSource input,bool lighting,CancellationToken stop)
        {
            Expect(active==null && lighting && !Host.Claimed,"Generated only");
            active=input;
            try {await Task.Delay(Timeout.Infinite,stop);}
            catch(OperationCanceledException)when(stop.IsCancellationRequested){}
            finally{active=null;}
        }
        private static void Wait(FitWindow w,Func<bool> ready)
        {
            var timer=Stopwatch.StartNew();
            while(!ready() && timer.ElapsedMilliseconds<5000){Thread.Sleep(5);w.Refresh();}
            Expect(ready(),"Timeout "+w.FixtureTrial.Page);
        }
        private static void Draw(int g,int n,Span<float> pair)
        {
            var a=MemoryMarshal.Cast<byte,short>(source.AsSpan((g*144+n)*8192,8192));
            for(int y=0;y<64;y++)
            for(int x=0;x<64;x++)
            {
                int k=y*256+x*2;
                pair[k]=pair[k+1]=pair[k+128]=pair[k+129]=a[y*64+x]/8192f;
            }
        }
        private static void Shot(FitWindow w,string name)
        {
            Expect(!w.IsLoaded && PresentationSource.FromVisual(w.Board)==null,"Detached only");
            w.Board.Measure(new Size(1040,700));
            w.Board.Arrange(new Rect(0,0,1040,700));
            w.Board.UpdateLayout();
            Expect(w.MainButton.ActualWidth>=190 && w.MainButton.ActualHeight>=60,"Small target");
            var bitmap=new RenderTargetBitmap(1040,700,96,96,PixelFormats.Pbgra32);
            bitmap.Render(w.Board);
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var file=File.Open(Path.Combine(Host.TaskFolder,"evidence",name+".png"),FileMode.CreateNew);
            encoder.Save(file);
        }
        private static void Exercise(Trial trial,string mode)
        {
            var input=new LiveSource(true);
            var w=FitWindow.OpenOnset(trial,input);
            var pair=new float[EyeCrop.Pair];
            void Feed(int g,int i)
            {
                Clock+=25000;
                var k=new Ticket(1,++serial,Clock,serial,(int)(serial%3));
                var location=new Location(k,EyeCrop.Angle,false,true,true,
                    new(new(1050,539.25),new(1120,541.5)),new(new(880,541),new(950,540.25)));
                Draw(g,i,pair);
                input.Receive(k,location,pair);
                Array.Clear(pair);
                w.Refresh();
            }
            try
            {
                Clock+=550000;w.Refresh();
                if(mode=="close")
                {
                    w.RequestClose();Expect(w.Ended && trial.Clean && w.Shared==null && active==null,"Close");return;
                }
                if(mode=="share")Shot(w,"01-ready");
                w.Click(w.MainButton,true);Expect(trial.Page==Step.Ready,"Stale press");
                w.Click(w.MainButton);
                Wait(w,()=>active==input && input.Attached);
                for(int i=0;i<28;i++)Feed(0,i);
                Expect(trial.Page==Step.Preview && w.MainButton.IsEnabled,"Preview");
                w.Click(w.MainButton);
                Expect(trial.Page==Step.Lights,"Confirmation");
                if(mode=="stop")
                {
                    Feed(0,1);w.RequestClose();
                    Wait(w,()=>w.Ended);
                    Expect(w.Shared==null && w.Empty && trial.Clean && input.Empty,"Stop");return;
                }
                bool left=false,right=false;
                foreach(int g in new[]{18,22})
                for(int i=0;i<144;i++)
                {
                    Feed(g,i);
                    if(w.LeftTile.Lit && !left){left=true;Shot(w,"02-left");}
                    if(w.RightTile.Lit && !right){right=true;Shot(w,"03-right");}
                }
                w.Click(w.MainButton);
                for(int i=0;i<6;i++){Clock+=100000;w.Refresh();}
                Wait(w,()=>trial.Page==Step.Done);
                Expect(w.Shared==null && trial.Clean && w.Empty && input.Empty && active==null &&
                    trial.Saved==null && trial.Current==null,"Premature result");
                Clock+=550000;w.Refresh();
                if(mode=="exit")
                {
                    w.RequestClose();Expect(w.Ended && w.Shared==null,"Share on cancel");return;
                }
                Shot(w,"04-finished");
                Expect(left && right && w.SecondButton.Visibility==Visibility.Collapsed,"Missing lamp or unexpected save");
                w.Click(w.MainButton);
                Expect(w.Ended && w.Shared is {Left:1,Right:1,Frames:288,Losses:0},"Handback");
            }
            finally{w.Release();}
        }

        internal static void Run()
        {
            source=File.ReadAllBytes(@"C:\rightpad-artifacts\test-results\20261228-face-tcnlibrary-r105\candidate\check\drawings.bin");
            Expect(Convert.ToHexString(SHA256.HashData(source))==
                "1E6E837B673B01D6D73A284C96E0008EE454B6427776EF7352B6FA3123A6606D","Drawings");
            var pair=new float[EyeCrop.Pair];
            Draw(0,0,pair);
            using var bad=new Examples();
            bad.Add(Recorder.Plan[16],12500,pair);
            try{using var unexpected=Onset.Fit(bad,CancellationToken.None);throw new Exception("Held accepted");}
            catch(InvalidDataException e)when(e.Message=="Training partition"){}
            Expect(bad.Empty,"Bad clip disposal");
            foreach(var mode in new[]{"close","stop","exit"})Exercise(Trial.Generated(),mode);
            Console.WriteLine("PASS isolated close, stale, preview, interruption, no share on exit and invalid partition");
            using var set=new Examples();
            for(int g=0;g<16;g++)
            for(int i=0;i<144;i++)
            {
                Draw(g,i,pair);
                set.Add(Recorder.Plan[g],12500+i*25000,pair);
            }
            using var trial=Onset.Fit(set,CancellationToken.None);
            Expect(set.Empty,"Training disposal");
            Exercise(trial,"share");
            Console.WriteLine("PASS onset, CPU parity, 288 live-style frames, both lamps, released before explicit share, no save");
        }
    }
}
