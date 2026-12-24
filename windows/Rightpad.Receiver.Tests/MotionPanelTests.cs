using System.Net;
using System.Net.Sockets;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

// Real WPF controls on a detached desktop window. Only fake outputs and loopback UDP.
internal static class MotionPanelTests
{
    private sealed class StartupMemory : IStartupValueStore
    {
        public string? Read(string name) => null;
        public void Write(string name,string command) => throw new InvalidOperationException();
        public void Delete(string name) => throw new InvalidOperationException();
    }
    public static Task Run()
    {
        Exception? failure=null;
        var thread=new Thread(()=>
        {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            try
            {
                app.Resources.MergedDictionaries.Add(new ResourceDictionary
                { Source = new Uri("/Rightpad.Receiver;component/Resources/GravityDockTheme.xaml",UriKind.Relative) });
                var startup=new StartupViewModel(new(new StartupMemory(),@"C:\offline\Rightpad.Receiver.exe"));
                Exercise(startup);
                DockWorkspaceTests.Run(startup,Path.Combine(TestPaths.EvidenceDirectory,"gravity-dock"));
                TrayApplicationBehaviorTests.DialogChoices();
            }
            catch(Exception e){ failure=e; }
            finally { app.Shutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();thread.Join();
        if(failure!=null) throw new InvalidOperationException("Motion controls failed",failure);
        return Task.CompletedTask;
    }

    private static void Exercise(StartupViewModel startup)
    {
        var folder=Directory.CreateTempSubdirectory("smooth-ui-");
        string path=Path.Combine(folder.FullName,"settings.json");
        string pictures=Directory.CreateDirectory(Path.Combine(TestPaths.EvidenceDirectory,"panel-preview")).FullName;
        var store=new RuntimeSettingsStore(RuntimeSettings.Default with {SensitivityX=10,SensitivityY=10});
        var file=new SettingsFileStore(path);
        var settings=new SettingsViewModel(store,file);
        var mouse=new VirtualHidTests.FakeNative();
        var runtime=new ReceiverRuntime(store,TextWriter.Null,MouseBackend.VirtualHid,
            new(IPAddress.Loopback,0),()=>new LibVirtualHidMouseOutput(mouse),
            motionMode:MotionMode.M_R1,useProductMotionSettings:true);
        var model=new MainViewModel(runtime,settings,startup);
        var dock=new DockWorkspace { DataContext=model };
        var window=new Window { Content=dock, Width=1100, Height=720, WindowStyle=WindowStyle.None,
            ResizeMode=ResizeMode.NoResize, ShowActivated=false, ShowInTaskbar=false, Left=-15000, Top=-15000 };
        using var sender=new UdpClient();
        try
        {
            window.Show();
            void Flush()
            {
                Dispatcher.CurrentDispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
                model.Refresh();
                window.UpdateLayout();
            }
            void Wait(Func<bool> ready)
            {
                var start=System.Diagnostics.Stopwatch.StartNew();
                while(!ready() && start.ElapsedMilliseconds<5000) { Flush();Thread.Sleep(5); }
                Flush();
                Check(ready(),"UI wait");
            }
            void Await(Task task) { Wait(()=>task.IsCompleted); task.GetAwaiter().GetResult(); }
            void Send(byte[] data) => sender.Send(data,data.Length,runtime.LocalEndpoint!);
            var nav=(ListBox)dock.FindName("Navigation");
            var scroll=(ScrollViewer)dock.FindName("PageScroll");
            Flush();
            nav.SelectedValue=ReceiverPage.Motion;
            Flush();
            var view=(MotionView)((ContentControl)dock.FindName("PageHost")).Content;
            var panel=Descendants(view).OfType<Border>().Single(b=>AutomationProperties.GetAutomationId(b)=="SmoothPanel");
            var expander=Descendants(view).OfType<Expander>().Single();
            Button Button(string id) => Descendants(dock).OfType<Button>().Single(b=>AutomationProperties.GetAutomationId(b)==id);
            void Click(Button b)
            {
                Check(b.IsVisible && b.IsEnabled,"clickable "+b.Content);
                b.BringIntoView();Flush();
                b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Wait(()=>!settings.IsSaving);
            }
            void Pic(string name,FrameworkElement control, bool detail=false)
            {
                Flush();
                var scale=detail?2:1;
                var image=new RenderTargetBitmap((int)Math.Ceiling(control.ActualWidth*scale),(int)Math.Ceiling(control.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                if(detail)
                {
                    // Draw the nested card at its own origin, without the parent grid column offset.
                    var preview=new DrawingVisual();
                    using(var drawing=preview.RenderOpen())
                        drawing.DrawRectangle(new VisualBrush(control),null,new Rect(control.RenderSize));
                    image.Render(preview);
                }
                else image.Render(control);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
                using var stream=File.Create(Path.Combine(pictures,name+".png"));
                png.Save(stream);
            }
            var dpi=VisualTreeHelper.GetDpi(window);
            Console.WriteLine($"F5 desktop {SystemParameters.PrimaryScreenWidth*dpi.DpiScaleX:G6}x{SystemParameters.PrimaryScreenHeight*dpi.DpiScaleY:G6} scale={dpi.DpiScaleX}");
            Check(!File.Exists(path) && model.ActiveTouchModeText.Contains("未运行"),"offline and no eager save");
            Check(panel.IsVisible && !expander.IsExpanded && !Button("ApplySmooth").IsEnabled,"default");
            Click(Button("SmoothRate500"));
            Check(!File.Exists(path) && settings.SmoothBrake.Selected500,"process only");
            Await(model.StartAsync());
            Check(model.ActiveTouchModeText.Contains("500 Hz"),"actual M frequency");
            Pic("motion",view);
            Click(Button("SmoothRate250"));
            Check(model.ActiveTouchModeText.Contains("250 Hz"),"return to recommended clock");
            Pic("recommended",view);
            Pic("workspace",dock);
            var gains=Descendants(view).OfType<NumericEditor>().Where(e=>e.LargeGain).ToArray();
            void GainStep(int i,string text)=>Click(Descendants(gains[i]).OfType<Button>().Single(b=>Equals(b.Content,text)));
            string GainText(int i)=>Descendants(gains[i]).OfType<TextBox>().Single().Text;
            Equal(4,gains.Length,"ordinary and game editors");
            Equal(("10","30"),(GainText(0),GainText(2)),"integer paired labels");
            Equal("下次落指 · 普通鼠标 10",model.SensitivityStatus,"integer live label");
            var gainCard=(Border)VisualTreeHelper.GetParent(VisualTreeHelper.GetParent(gains[0]));
            Pic("sensitivity",gainCard,detail:true);
            GainStep(0,"+");GainStep(2,"−");
            Equal(("12","28"),(GainText(0),GainText(2)),"paired increments");
            Equal((12d,28d),(settings.DraftSettings.SensitivityY,settings.DraftSettings.GameSensitivityY),"both axes follow");
            Check(!settings.SavedSensitivity.Contains('.') && model.SensitivityStatus.EndsWith(" 10"),"saved and live remain integers");
            GainStep(0,"−");GainStep(2,"+");
            Click(Button("SensitivitySplit"));
            GainStep(0,"−");GainStep(1,"+");GainStep(2,"−");GainStep(3,"−");GainStep(3,"−");
            Equal(("8","12","28","26"),(GainText(0),GainText(1),GainText(2),GainText(3)),"independent integer steps");
            Pic("sensitivity-split",gainCard,detail:true);
            GainStep(0,"+");GainStep(1,"−");GainStep(2,"+");GainStep(3,"+");GainStep(3,"+");
            Click(Button("SensitivitySplit"));
            Check(!settings.HasUnsavedChanges && !settings.SplitAxes,"round trip leaves no changes");
            Click(Button("SmoothRate500"));
            expander.IsExpanded=true;Flush();
            var editors=Descendants(view).OfType<MotionParameterEditor>().ToArray();
            Equal(7,editors.Length,"seven editors");
            string[] plus={"170000","15500","17","1.05","1.3","0.51","2.1"};
            Button Step(int i,string text)=>Descendants(editors[i]).OfType<Button>().Single(b=>Equals(b.Content,text));
            for(int i=0;i<editors.Length;i++)
            {
                var field=settings.SmoothBrake.Fields[i];
                Equal(field.Recommended,field.Input.Text,"default");
                Click(Step(i,"+"));
                Equal(plus[i],field.Input.Text,"one step "+i);
                Click(Step(i,"−"));
                Equal(field.Recommended,field.Input.Text,"undo "+i);
            }
            Click(Step(2,"+"));
            Click(Button("ApplySmooth"));
            Equal(17d,runtime.CaptureSnapshot().ActiveMotionTauMs,"temporary");
            Equal(16d,store.Current.SmoothBrake.TauMs,"disk unchanged");
            Click(Button("RestoreSmooth"));
            Equal(17d,runtime.CaptureSnapshot().ActiveMotionTauMs,"restore only edits");
            Equal(16d,double.Parse(settings.SmoothBrake.Fields[2].Input.Text),"recommended draft");
            Click(Step(2,"−"));
            var normal=Descendants(view).OfType<NumericEditor>().First(e=>e.IsVisible);
            Click(Descendants(normal).OfType<Button>().Single(b=>Equals(b.Content,"+")));
            Check(settings.HasUnsavedChanges && settings.DraftSettings.SensitivityX==12,"normal draft only");
            Click(Button("SelectTouchMode03"));
            Check(!panel.IsVisible && model.ActiveTouchModeText.Contains("250 Hz") && store.Current.SensitivityX==10,"03 fixed");
            Pic("steady",view);
            Click(Button("SelectTouchMode01"));
            Check(!panel.IsVisible && runtime.CaptureSnapshot().NativeOutputCadence=="250 Hz","01 fixed");
            Click(Button("SelectTouchModeM"));
            Check(panel.IsVisible && settings.SmoothBrake.Fields[2].Input.Text=="15" && settings.SmoothBrake.Selected500,"return draft");
            Directory.CreateDirectory(path+".tmp");
            Click(Button("SaveSmooth"));
            Pic("blocked",view);
            Check(settings.SmoothBrake.Notice.Contains("失败") && runtime.CaptureSnapshot().ActiveMotionTauMs==17 &&
                SettingsFileStore.Load(path).Settings.SmoothBrake.TauMs==16 && Button("SaveSmooth").IsEnabled,"failed write");
            Directory.Delete(path+".tmp");
            Click(Button("SaveSmooth"));
            Check(store.Current.SmoothBrake.TauMs==15 && store.Current.SensitivityX==10 && settings.HasUnsavedChanges,"parameter-only save");
            Click(Button("SaveSettings"));
            Equal(12d,store.Current.SensitivityX,"separate general save");
            Send(PresenceTests.Heartbeat(1));
            Send(PresenceTests.Touch(1,TouchEventType.Down,0));
            Wait(()=>runtime.CaptureSnapshot().ActiveTouchSessionId>=0);
            Click(Button("SmoothRate250"));
            Check(model.PendingTouchModeText.Contains("250 Hz") && model.ActiveTouchModeText.Contains("500 Hz"),"pending rate");
            Click(Step(4,"+"));
            Click(Button("ApplySmooth"));
            Check(model.PendingTouchModeText.Contains("参数") && settings.SmoothBrake.Fields[4].Active=="1.25","pending brake");
            Check(settings.SmoothBrake.Status.Contains("等待") && settings.SmoothBrake.RateHint.Contains("等待"),"pending labels");
            Pic("pending",view);
            Click(Button("SelectTouchMode03"));
            Check(model.PendingTouchModeText.Contains("03") && model.ActiveTouchModeText.Contains("500 Hz"),"pending mode");
            Send(PresenceTests.Touch(1,TouchEventType.Up,1,0,8_000_000));
            Wait(()=>runtime.CaptureSnapshot().ActiveTouchMode==TouchMode.SteadyFollow);
            Check(model.PendingTouchModeText=="" && model.ActiveTouchModeText.Contains("250 Hz"),"idle resolves");
            Click(Button("SelectTouchModeM"));
            Equal("1.3",settings.SmoothBrake.Fields[4].Active,"temporary survives round trip");
            var input=Descendants(editors[5]).OfType<TextBox>().Single();
            input.Text="0"; Flush();
            Check(!Button("ApplySmooth").IsEnabled && !Button("SaveSmooth").IsEnabled &&
                settings.SmoothBrake.Status.Contains("位置停止阈值"),"invalid field named");
            Click(Button("SensitivitySplit"));
            var toggle=Descendants(view).OfType<CheckBox>().Single();
            toggle.IsChecked=true;Flush();
            Check(settings.AutoSwitchSensitivity && !store.Current.AutoSwitchSensitivity,"automatic gain draft isolated");
            Click(Button("SaveSettings"));
            Check(store.Current.AutoSwitchSensitivity && settings.SmoothBrake.Fields[4].Active=="1.3","gain save preserves override");
            foreach(var (width,height) in new[]{(860d,600d),(1100d,720d),(SystemParameters.PrimaryScreenWidth,SystemParameters.PrimaryScreenHeight)})
            {
                window.Width=width;window.Height=height;Flush();
                Check(scroll.ExtentWidth<=scroll.ViewportWidth+1,"no horizontal scroll");
                foreach(var b in Descendants(view).OfType<Button>().Where(b=>b.IsVisible))
                {
                    var pt=b.TranslatePoint(new Point(),view);
                    Check(pt.X>=-1 && pt.X+b.ActualWidth<=view.ActualWidth+1,"button fits "+b.Content);
                    if(Equals(b.Content,"+") || Equals(b.Content,"−"))
                        Check(b.ActualHeight>=43 && b.ActualWidth>=43,"large targets");
                }
                scroll.ScrollToBottom();Flush();
                Check(Math.Abs(scroll.VerticalOffset-scroll.ScrollableHeight)<1,"bottom reachable");
                var save=Button("SaveSmooth");
                double y=save.TranslatePoint(new Point(),scroll).Y;
                Check(y>=0 && y+save.ActualHeight<=scroll.ActualHeight+1,"bottom action fully visible");
                Pic("expanded-"+width,view);
            }
            Click(Button("RestoreSmooth"));
            Check(Button("SaveSmooth").IsEnabled && settings.SmoothBrake.Fields.All(f=>f.Input.Text==f.Recommended),"recover invalid entry");
            var restored=new RuntimeSettingsStore(SettingsFileStore.Load(path).Settings);
            Equal(15d,restored.Current.SmoothBrake.TauMs,"saved survives restart");
            Equal(Cz1Cadence.Hz250,restored.RequestedMotion.Smooth.Cadence,"restart frequency");
            Await(runtime.StopAsync());
            Check(model.ActiveTouchModeText.Contains("未运行") && settings.SmoothBrake.Fields.All(f=>f.Active=="—"),"no stale active");
        }
        finally
        {
            runtime.StopAsync().GetAwaiter().GetResult();
            file.FlushAsync().GetAwaiter().GetResult();
            dock.CloseLayout();window.Close();folder.Delete(true);
        }
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++)
        {var child=VisualTreeHelper.GetChild(parent,i);yield return child;foreach(var descendant in Descendants(child))yield return descendant;}
    }
}
