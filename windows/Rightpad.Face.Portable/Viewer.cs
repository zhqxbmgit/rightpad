using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rightpad.Face.Portable;

internal static class Viewer
{
#if PORTABLE_VIEWER
    [STAThread]
    private static int Main(string[] args)
    {
        if(args.Length!=0 || !Environment.UserInteractive)return 64;
        RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;
        return Show(false);
    }
#endif

    internal static int Show(bool choose)
    {
        var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
        var window=new Window {
            Title="rightpad · 双眼辅助 · 本机资料",WindowStartupLocation=WindowStartupLocation.CenterScreen,
            Width=Math.Min(1080,SystemParameters.WorkArea.Width*.96),
            Height=Math.Min(760,SystemParameters.WorkArea.Height*.94),
            Background=new SolidColorBrush(Color.FromRgb(11,25,38))
        };
        ManagementPanel? panel=null;
        void Open(bool select)
        {
            try
            {
                string? path=select ? ManagementPanel.PickFolder(window) : LocalStore.DefaultFolder;
                if(path==null)return;
                var store=LocalStore.Open(path,@"C:\rightpad",@"C:\rightpad-artifacts");
                // A new PC has no live directory yet. Let the user restore it
                // directly without asking them to create or locate it first.
                if(select && !store.HasData)throw new DirectoryNotFoundException();
                panel=new ManagementPanel(store);
                panel.CloseRequested+=()=>window.Close();
                panel.ChooseRequested+=()=>Open(true);
                panel.HomeRequested+=()=>Open(false);
                window.Content=new Viewbox{Child=panel,Stretch=Stretch.Uniform};
            }
            catch(Exception ex) when(LocalStore.Recoverable(ex))
            {
                MessageBox.Show(window,"请选择包含 models、samples 或 evaluations 的本机资料目录。","无法打开资料");
            }
        }
        // The window has no content yet. Waiting for ContentRendered here
        // leaves the first page blank, including the new-PC restore page.
        window.Loaded+=OpenInitialPage;
        void OpenInitialPage(object sender,RoutedEventArgs args)
        {
            window.Loaded-=OpenInitialPage;
            Open(choose);
            if(panel==null)window.Close();
        }
        try{ window.ShowDialog();return 0; }
        finally{panel?.Dispose();app.Shutdown();}
    }
}
