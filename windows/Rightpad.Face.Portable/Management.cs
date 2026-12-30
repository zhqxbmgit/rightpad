using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Rightpad.Face.Portable;

// Embedded in a separate, authorised management host. Never discovers a user
// store, opens a preview, or initiates an export when the page is constructed.
public sealed class ManagementPanel : Grid, IDisposable
{
    private readonly LocalStore store;
    private readonly StackPanel content=new(){ Margin=new Thickness(44,32,44,20) };
    private readonly CancellationTokenSource lifetime=new();
    private static readonly Brush Mint=new SolidColorBrush(Color.FromRgb(102,226,191));
    private static readonly Brush Blue=new SolidColorBrush(Color.FromRgb(189,209,223));
    private int page;
    private Button? down;
    private long shown;
    private bool disposed;
    private Window? owner;
    private Task? activeWork;
    private readonly LocalStore.ExportSelection[]? export;
    private readonly (LocalStore.ExportSelection Source,Guid[] Versions)[] jobs=[];

    public ManagementPanel(LocalStore selected) : this(selected,[]) { }

    public ManagementPanel(LocalStore selected,params LocalStore.ExportSelection[] selectedSources)
    {
        store=selected;
        Width=1040; Height=700;
        Background=new SolidColorBrush(Color.FromRgb(11,25,38));
        TextElementFont();
        Children.Add(content);
        Loaded+=(_,_)=>{
            owner=Window.GetWindow(this);
            if(owner!=null) owner.Deactivated+=ForgetPress;
        };
        Unloaded+=(_,_)=>Dispose();
        if(selectedSources.Length==0) Home();
        else
        {
            export=selectedSources.ToArray();
            jobs=export.Select(s=>(s,s.Versions.Where(v=>v.Current).Select(v=>v.Id).ToArray())).ToArray();
            Demand(jobs.Length<=2 && jobs.All(j=>j.Versions.Length==1));
            Begin("导出原机当前模型","生成可换机的独立副本，原库保持不变。");
            Location();
            foreach(var (source,_) in jobs) Detail(Label(source.Versions.Single(v=>v.Current).Family)+"   ·   当前版");
            Detail("副本不依赖原 Windows 账户。请自行保管，不放进项目目录。");
            Buttons(("返回",Dismiss),("继续",ConfirmExport));
        }
    }
    private void TextElementFont()=>System.Windows.Documents.TextElement.SetFontFamily(this,
        new FontFamily("Microsoft YaHei UI, Segoe UI"));

#if !PORTABLE_TEST
    public static string? PickFolder(Window owner,bool forExport=false)
    {
        var dialog=new Microsoft.Win32.OpenFolderDialog
        {
            Title=forExport ? "选择存放位置，将在里面新建 face 目录" : "选择本机个人资料目录",
            Multiselect=false
        };
        if(dialog.ShowDialog(owner)!=true)return null;
        return forExport ? Path.Combine(dialog.FolderName,"face") : dialog.FolderName;
    }
#endif

    public event Action? CloseRequested;
    public event Action? ChooseRequested;
    public event Action? HomeRequested;
    private void ForgetPress(object? sender,EventArgs args)=>down=null;
    private void Dismiss(){ Dispose(); CloseRequested?.Invoke(); }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        if(owner!=null) owner.Deactivated-=ForgetPress;
        owner=null;
        lifetime.Cancel();
        // Await just the background file operation, never the UI continuation.
        // Closing a window must not cut an in-progress publication in half.
        try { activeWork?.GetAwaiter().GetResult(); }
        catch(Exception ex) when (LocalStore.Recoverable(ex) || ex is OperationCanceledException) {}
        lifetime.Dispose();
        down=null;
        IsEnabled=false;
    }
    private static string Label(Family family)=>family==Family.Tcn?"个人 TCN":"旧 B";
    private static TextBlock Text(string title,double size,Brush brush)=>new()
    {
        Text=title,Foreground=brush,FontSize=size,FontWeight=FontWeights.SemiBold,
        TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center,
        Margin=new Thickness(0,5,0,7),ToolTip=title
    };
    private void Detail(string info)=>content.Children.Add(Text(info,22,Blue));
    private void Location(string? folder=null)
    {
        var path=Text(folder??store.Root,21,Blue);
        path.TextWrapping=TextWrapping.Wrap;
        path.MaxHeight=104;
        content.Children.Add(path);
    }
    private void Begin(string title,string hint)
    {
        page++; down=null; shown=Environment.TickCount64;
        content.Children.Clear();
        content.Children.Add(Text((Origin=="constructed-only"?"构造示例   ·   ":"")+"双眼辅助   /   本机资料",22,Mint));
        content.Children.Add(Text(title,36,Brushes.White));
        Detail(hint);
    }
    private Button ActionButton(string label,Action action)
    {
        int here=page;
        var b=new Button { Content=label,Width=216,Height=64,Margin=new Thickness(0,10,14,0),
            Background=Blue,Foreground=Brushes.Black,FontWeight=FontWeights.SemiBold,FontSize=22,
            BorderThickness=new Thickness(0),Focusable=false };
        b.PreviewMouseLeftButtonDown+=(_,_)=>down=Environment.TickCount64-shown>=500 ? b : null;
        b.Click+=(_,_)=>
        {
            bool take=!disposed && here==page && down==b && Window.GetWindow(this)?.IsActive==true;
            down=null;
            if(take) action();
        };
        return b;
    }
    private void Buttons(params (string Label,Action Action)[] actions)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,12,0,0)};
        foreach(var (label,action) in actions)row.Children.Add(ActionButton(label,action));
        content.Children.Add(row);
    }

    private async void Work<T>(Func<CancellationToken,T> operation,Action<T> show,
        string title="正在核对本机资料",string? problem=null)
    {
        Begin(title,"请稍候。摄像头和输入保持关闭。");
        Buttons(("停止并关闭",Dismiss));
        var stop=lifetime.Token;
        try
        {
            var operationTask=Task.Run(()=>operation(stop),stop);
            activeWork=operationTask;
            var result=await operationTask;
            if(!disposed) show(result);
        }
        catch(Exception e) when (LocalStore.Recoverable(e) || e is OperationCanceledException)
        {
            if(disposed)return;
            Begin("本次操作未完成",problem??"请核对目录和文件完整性。不会自动换用其他版本。");
            if(problem!=null)Detail("请检查磁盘空间、写入权限和资料完整性。请保留原备份。");
            if(export==null) Buttons(("返回",()=>Home()),("关闭",Dismiss));
            else Buttons(("关闭",Dismiss));
        }
        finally { activeWork=null; }
    }
    private void ConfirmExport()
    {
        Begin("确认导出当前模型","只写入新的本地目录。已存在的目录不会被覆盖。");
        Location();
        Buttons(("取消",Dismiss),("确认导出",()=>Work(token=>
        {
            store.Export(jobs,token);
            return store.InspectAll(token);
        },x=>
        {
            Begin("导出副本已写入","请在原机独立重载核对后使用一键备份。");
            Location();
            Detail($"个人 TCN  {x.TcnVersions}  版     旧 B  {x.LegacyVersions}  版");
            Buttons(("关闭",Dismiss));
        })));
    }

    private void Home(string? hint=null)
    {
        if(store.IsHome && !store.HasData)
        {
            Begin("恢复个人资料","选一份备份，程序会核对并恢复到下面的本机目录。");
            Location();
            Detail("选备份的上级目录时，自动使用该目录中最新的一份。");
            Buttons(("一键恢复",()=>PickCopy(true)),("选择其他目录",()=>ChooseRequested?.Invoke()),("关闭",Dismiss));
            return;
        }
        Begin("个人资料",hint??"一键备份只需选择存放位置。每次新建一份，保留以前的备份。");
        Location();
        if(store.IsHome)
        {
            Detail("恢复会保留本机原资料。选备份的上级目录时，自动使用最新一份。");
            Buttons(("一键备份",()=>PickCopy(false)),("一键恢复",()=>PickCopy(true)),("检查资料",Check));
        }
        else Buttons(("一键备份",()=>PickCopy(false)),("返回本机",()=>HomeRequested?.Invoke()),("检查资料",Check));
        Buttons(("TCN 版本",()=>Versions(Family.Tcn)),("旧 B 版本",()=>Versions(Family.LegacyB)),
            ("选择其他目录",()=>ChooseRequested?.Invoke()),("关闭",Dismiss));
    }
    private void Check()=>Work(token=>store.CheckBackup(token),Summary);
    private void PickCopy(bool restore)
    {
#if !PORTABLE_TEST
        if(owner==null || disposed)return;
        var dialog=new Microsoft.Win32.OpenFolderDialog {
            Title=restore ? "选择备份目录恢复到本机（选上级目录将使用最新一份）" : "选择备份存放位置（自动新建带日期的文件夹）",
            Multiselect=false
        };
        if(dialog.ShowDialog(owner)==true && !disposed)CopyAt(dialog.FolderName,restore);
#endif
    }
    private void CopyAt(string chosen,bool restore)
    {
        if(restore)
            Work(t=>store.RestoreFrom(chosen,t),r=>Finished(r,true),"正在核对并恢复资料",
                "请选完整的备份目录。清单不一致、资料缺失或目录占用时无法恢复。");
        else
            Work(t=>store.BackupTo(chosen,t),r=>Finished(r,false),"正在备份并核对副本",
                "请选择本地磁盘或移动硬盘上的独立目录，避开资料、项目和同步目录。");
    }
    private void Finished(CopyResult result,bool restore)
    {
        Begin(result.Same?"本机与备份一致":restore?"恢复完成":"备份完成",
            result.Same?"已核对全部资料，无需替换。":restore?"已核对并恢复模型选择、示范和评估。":"已生成清单并核对副本，换机时选择下面的文件夹。");
        Location(restore?store.Root:result.Folder);
        if(restore)Detail("所选备份   "+Path.GetFileName(result.Folder));
        Counts(result.Found);
        if(result.Previous!=null)
        {
            Detail(result.PreviousReady?"恢复前的资料已保留。需要退回时，选择此目录恢复。":"原资料未通过完整核对，已单独保留。请继续使用刚恢复的资料。");
            Location(result.Previous);
        }
        Buttons(("返回首页",()=>Home()),("关闭",Dismiss));
    }
    private void Counts(Inventory i)
    {
        Detail($"个人 TCN  {i.TcnVersions}  版     旧 B  {i.LegacyVersions}  版     示范  {i.Lessons}  场     评估  {i.Evaluations}  份");
        Detail($"训练  {i.TrainClips}  段     开发对照  {i.ComparisonClips}  段     独立检查  {i.IndependentClips}  段");
    }
    private void Summary(Audit audit)
    {
        var i=audit.Found;
        var (title,hint)=audit.Backup switch
        {
            BackupStatus.Matches=>("与备份清单一致","已核对模型、当前选择、示范和评估。"),
            BackupStatus.Changed=>("资料与上次清单有差异","若原机资料有更新，一键备份会为新副本生成清单。请保留旧备份。"),
            BackupStatus.Unreadable=>("无法读取备份清单","请核对原机和副本。现有清单会保留。"),
            _=>("已检查现有资料","此处没有备份清单，无法判断是否漏复制了整个目录。")
        };
        Begin(title,hint);
        Counts(i);
        if(i.TcnVersions>0 && !i.TcnSelected) Detail("个人 TCN 尚未选择当前版本。");
        if(i.LegacyVersions>0 && !i.LegacySelected) Detail("旧 B 尚未选择当前版本。");
        if(i.MissingReferences>0) Detail($"缺少 {i.MissingReferences} 项关联资料，请核对备份。");
        if(i.Lessons==0) Detail("这里没有示范材料，完整的模型仍可单独加载。");
        if(i.MissingReferences==0 && audit.Backup!=BackupStatus.Unreadable)
            Buttons(("返回",()=>Home()),("一键备份",()=>PickCopy(false)),("关闭",Dismiss));
        else Buttons(("返回",()=>Home()),("关闭",Dismiss));
    }
    private void Versions(Family f)=>Work(_=>store.List(f),rows=>ShowVersions(f,rows,0));
    private void ShowVersions(Family f,ModelRow[] rows,int at)
    {
        Begin(Label(f)+"  ·  版本管理",rows.Any(r=>r.Current)?"切换前会再次确认，旧版本仍然保留。":"没有可用的当前版。请选择已通过检查的版本。");
        foreach(var item in rows.Skip(at).Take(4))
        {
            var row=new DockPanel{Height=86};
            var button=ActionButton(!item.Usable?"不可用":item.Current?"当前版":"使用这版",
                ()=>Work(_=>store.PreviewChange(f,item.Id),ConfirmChange));
            button.IsEnabled=item.Usable&&!item.Current;
            DockPanel.SetDock(button,Dock.Right);
            row.Children.Add(button);
            row.Children.Add(Text(Caption(item),22,Brushes.White));
            content.Children.Add(row);
        }
        var actions=new List<(string,Action)>{("返回",()=>Home())};
        if(at>0) actions.Add(("上一页",()=>ShowVersions(f,rows,at-4)));
        if(at+4<rows.Length) actions.Add(("下一页",()=>ShowVersions(f,rows,at+4)));
        Buttons(actions.ToArray());
    }
    private static string Caption(ModelRow row)=>$"{row.CreatedUtc?.ToLocalTime():yyyy-MM-dd HH:mm:ss}   ·   {row.Id.ToString("N")[..8]}";
    private void ConfirmChange(LocalStore.Change change)
    {
        Begin("确认切换版本","只更新所选模型系列。不会改动原机加密库。");
        Detail(Label(change.Family)+"   ·   "+change.Id.ToString("N")[..8]);
        Buttons(("返回",()=>Versions(change.Family)),("确认使用",()=>Work(token=>
        {
            change.Confirm(token);
            return true;
        },_=>Home("已确认切换版本。"))));
    }
#if PORTABLE_TEST
    internal void ShowInventory(Audit i)=>Summary(i);
    internal void PreviewCopy(CopyResult r,bool restore)=>Finished(r,restore);
    internal void TestChoice(string folder,bool restore)=>CopyAt(folder,restore);
    internal bool Busy=>activeWork!=null;
    internal void ShowList(Family f)=>ShowVersions(f,store.List(f),0);
    internal void Preview(LocalStore.Change c)=>ConfirmChange(c);
    internal void PreviewExport()=>ConfirmExport();
#endif
}
