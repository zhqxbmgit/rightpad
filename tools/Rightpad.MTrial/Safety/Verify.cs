using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

// No mouse hooks, device changes, synthetic input, pointer clipping or key handling.
public sealed class MTrialCheck : Form
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool AllowSetForegroundWindow(int processId);
    readonly Timer clock = new Timer();
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    readonly string title, root;
    readonly bool trial;
    readonly Process receiver;
    readonly Func<bool> idleCheck;
    long clickedAt=-1;
    bool shown, acquired;
    readonly Rectangle screen;
    readonly string display;
    // Windows PowerShell may see a scaled coordinate rounded to exactly
    // Width or Height. Ask Windows which monitor owns the point instead.
    public static bool SameDisplay(string expected, Point point)
    {
        return String.Equals(expected,Screen.FromPoint(point).DeviceName,StringComparison.OrdinalIgnoreCase);
    }
    public string Result = "closed";
    void CancelCheck(string reason)
    {
        Result=reason;
        shown=false;
        DialogResult=DialogResult.Cancel;
        Close();
    }
    Point origin;
    bool moved, down;
    public MTrialCheck(string title,string root,bool trial,Process receiver,Func<bool> idleCheck)
    {
        this.title=title; this.root=root; this.trial=trial; this.receiver=receiver;
        this.idleCheck=idleCheck;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;
        var monitor=Screen.FromPoint(Cursor.Position);
        screen=monitor.Bounds;
        display=monitor.DeviceName;
        Bounds=screen;
        DoubleBuffered=true;
        TopMost=true;
        BackColor=Color.FromArgb(12,33,48);
        ForeColor=Color.White;
        clock.Interval=250;
        clock.Tick+=delegate {
            if(receiver.HasExited){CancelCheck("receiver-exit");return;}
            if(elapsed.Elapsed.TotalSeconds>=45){CancelCheck("timeout");return;}
            if(trial && (System.IO.File.Exists(System.IO.Path.Combine(root,"stop")) ||
               System.IO.File.Exists(System.IO.Path.Combine(root,"recovering.json")))){CancelCheck("stop");return;}
            var current=Screen.FromHandle(Handle);
            if(screen!=current.Bounds || display!=current.DeviceName){CancelCheck("display");return;}
            if(!SameDisplay(display,Cursor.Position)){CancelCheck("pointer-outside");return;}
            // A task-scheduled topmost window can be under the pointer without
            // having received focus yet. The first real click can activate it.
            if(ContainsFocus) acquired=true;
            if(acquired && !ContainsFocus){CancelCheck("focus");return;}
            if(clickedAt>=0 && elapsed.ElapsedMilliseconds-clickedAt>=650 && MouseButtons==MouseButtons.None){
                clock.Stop();
                bool ok=false;
                try {ok=idleCheck();} catch(Exception) {CancelCheck("check-error");return;}
                if(IsDisposed || DialogResult!=DialogResult.None)return;
                if(ok && ContainsFocus && MouseButtons==MouseButtons.None && !receiver.HasExited){
                    if(trial)AllowSetForegroundWindow(receiver.Id);
                    Result="move-down-up";shown=false;DialogResult=DialogResult.OK;Close();return;
                }
                clock.Start();
            }
            Invalidate();
        };
    }
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Bounds=screen;
        origin=Cursor.Position;
        clock.Start();
        Activate(); shown=true; acquired=ContainsFocus;
    }
    protected override void OnDeactivate(EventArgs e)
    {
        base.OnDeactivate(e);
        if(shown && acquired && DialogResult==DialogResult.None) CancelCheck("deactivated");
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        var q=Cursor.Position;
        if(elapsed.ElapsedMilliseconds>200 && Math.Abs(q.X-origin.X)+Math.Abs(q.Y-origin.Y)>12) moved=true;
        base.OnMouseMove(e);
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if(ContainsFocus)acquired=true;
        down=moved && e.Button==MouseButtons.Left;
        base.OnMouseDown(e);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if(moved && down && e.Button==MouseButtons.Left && ContainsFocus && !receiver.HasExited){
            clickedAt=elapsed.ElapsedMilliseconds;
            Invalidate();
        }
        down=false;
        base.OnMouseUp(e);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
        using(var f=new Font("Microsoft YaHei UI",Math.Max(16,ClientSize.Height/32),FontStyle.Bold,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(Color.FromArgb(114,229,207)))
        {
            int x=ClientSize.Width/2,y=ClientSize.Height/2;
            e.Graphics.DrawString(title,f,b,x,y-3*f.Height,format);
            e.Graphics.DrawString(clickedAt>=0 ? "已收到，请抬指稍候" : moved ? "光标已移动，请抬指后轻点一次" : "请在小米普通触控板上滑动一下",f,Brushes.White,x,y,format);
            e.Graphics.DrawString((clickedAt>=0?"正在确认，无需再点":"这里的任意位置都能点")+"   ·   "+Math.Max(0,45-(int)elapsed.Elapsed.TotalSeconds)+" 秒后自动结束",f,Brushes.LightGray,x,y+3*f.Height,format);
        }
    }
    protected override void Dispose(bool disposing){ if(disposing)clock.Dispose();base.Dispose(disposing); }
    public static string Check(string title,string root,bool trial,Process receiver,Func<bool> idleCheck)
    {
        using(var form=new MTrialCheck(title,root,trial,receiver,idleCheck)){
            form.ShowDialog();
            return form.Result;
        }
    }
}
