using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace Rightpad.Receiver;

// The panel never owns desktop focus. Only explicit left-button releases on
// the panel request a change. No hooks or cursor sampling outside the form.
internal sealed class DesktopTrial : Form
{
    private readonly Stopwatch elapsed;
    private readonly Func<bool> stop;
    private readonly ReceiverRuntime runtime;
    private readonly RuntimeSettingsStore settings;
    private readonly ResampledMotion motion;
    private readonly SenderPresence sender;
    private readonly StreamWriter log;
    private readonly System.Windows.Forms.Timer timer=new(){Interval=50};
    private readonly string heartbeat;
    private readonly Rectangle screen;
    private long beat=-1000,idleSince=-1;
    private int remaining=900,press=-1,hover=-1;
    private bool b,drag,moved,closing;
    private bool? pending;
    private Point offset;
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p=base.CreateParams; p.ExStyle|=0x08000000 | 0x80; return p; }
    }

    internal static int SecondsLeft(long ms)=>Math.Max(0,900-(int)(ms/1000));
    internal static string GroupCode(bool second)=>second?"B":"A";
    internal static bool CanApply(bool idle,long session,bool buttonsUp,long quietMs,double sampleAgeMs) =>
        idle && session<0 && buttonsUp && quietMs>=350 && sampleAgeMs>=350;
    internal static Rectangle Key(Size s,int i)
    {
        int pad=s.Width/36, width=(s.Width-4*pad)/3;
        return new(pad+i*(width+pad),s.Height*2/5,width,s.Height*3/5-pad);
    }
    internal static int Hit(Size s,Point p)
    {
        for(int i=0;i<3;i++)if(Key(s,i).Contains(p))return i;
        return -1;
    }
    internal static void Draw(Graphics g,Size s,bool b,bool? pending,int seconds,int hover)
    {
        g.Clear(Color.FromArgb(16,33,46));
        int u=s.Height;
        using var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};
        using var small=new Font("Microsoft YaHei UI",u*.156f,FontStyle.Bold,GraphicsUnit.Pixel);
        using var bold=new Font("Microsoft YaHei UI",u*.225f,FontStyle.Bold,GraphicsUnit.Pixel);
        using var mint=new SolidBrush(Color.FromArgb(108,231,205));
        using var gray=new SolidBrush(Color.FromArgb(43,65,83));
        using var hot=new SolidBrush(Color.FromArgb(69,96,118));
        using var red=new SolidBrush(Color.FromArgb(134,57,49));
        using var border=new Pen(Color.FromArgb(130,181,196),Math.Max(1,u/70));
        g.DrawRectangle(border,1,1,s.Width-3,s.Height-3);
        string label=pending.HasValue ? "松手切到"+(pending.Value?"乙":"甲") : (b?"乙":"甲")+"组   18 / 18";
        for(int i=0;i<3;i++) g.FillEllipse(Brushes.LightSlateGray,s.Width*.04f,u*(.10f+i*.075f),u*.04f,u*.04f);
        g.DrawString(label,small,Brushes.White,s.Width*.355f,u*.20f,align);
        g.DrawString($"{seconds/60:00}:{seconds%60:00}",small,seconds<=60?Brushes.Orange:mint,s.Width*.802f,u*.20f,align);
        for(int i=0;i<3;i++)
        {
            var box=Key(s,i);
            bool active=i==(b?1:0);
            g.FillRectangle(active?mint:i==2?red:hover==i?hot:gray,box);
            g.DrawString(i==0?"甲":i==1?"乙":"结束",bold,active?Brushes.Black:Brushes.White,box,align);
            if(i==hover)g.DrawRectangle(Pens.White,box);
        }
    }

    public DesktopTrial(string root,ReceiverRuntime runtime,RuntimeSettingsStore settings,
        ResampledMotion motion,Func<bool> stop,Stopwatch elapsed)
    {
        this.runtime=runtime;this.settings=settings;this.motion=motion;this.stop=stop;this.elapsed=elapsed;
        sender=runtime.CaptureSnapshot().Presence ?? throw new InvalidOperationException("Missing sender");
        heartbeat=Path.Combine(root,"window-heartbeat");
        var monitor=Screen.FromPoint(Cursor.Position);
        screen=monitor.Bounds;
        var work=monitor.WorkingArea;
        double scale=Math.Clamp(screen.Height/1080d,1,2.5);
        Text="rightpad   ·   自由体验";
        StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;
        ClientSize=new Size((int)(294*scale),(int)(104*scale));
        Location=new Point(work.Right-Width-(int)(20*scale),work.Bottom-Height-(int)(20*scale));
        log=new StreamWriter(new FileStream(Path.Combine(root,"desktop.jsonl"),FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
        timer.Tick+=(_,_)=>Poll();
        Shown+=(_,_)=>{ Note("start");Poll();if(!closing)timer.Start(); };
        FormClosing+=(_,_)=>{timer.Stop();if(!closing)Note("closed");closing=true;};
    }
    private void Note(string kind)
    {
        log.WriteLine(JsonSerializer.Serialize(new {ms=elapsed.ElapsedMilliseconds,kind,group=GroupCode(b),
            request=pending.HasValue?GroupCode(pending.Value):null,gain=18}));
    }
    private void Finish(string reason)
    {
        if(closing)return;
        closing=true;timer.Stop();Note(reason);Close();
    }
    private void Poll()
    {
        if(closing)return;
        long t=elapsed.ElapsedMilliseconds;
        int left=SecondsLeft(t);
        if(left==0){Finish("timeout");return;}
        if(stop()){Finish("stop");return;}
        if(Screen.FromHandle(Handle).Bounds!=screen){Finish("display");return;}
        var s=runtime.CaptureSnapshot();
        var state=motion.TrialState;
        var fault=TrialWindow.StopReason(s,settings,sender,motion.BufferOverflows,b,state.B);
        if(fault!=null){Finish(fault);return;}
        if(t-beat>=500){File.WriteAllText(heartbeat,t.ToString());beat=t;}
        if(remaining!=left){remaining=left;Invalidate();}
        if(!pending.HasValue)return;
        bool buttonsUp=Control.MouseButtons==MouseButtons.None && !Capture;
        if(!buttonsUp || !state.Idle || s.ActiveTouchSessionId>=0){idleSince=-1;return;}
        if(idleSince<0)idleSince=t;
        if(CanApply(state.Idle,s.ActiveTouchSessionId,buttonsUp,t-idleSince,
            Stopwatch.GetElapsedTime(s.LastAcceptedSampleAtTicks).TotalMilliseconds) &&
            motion.TrySelectTrial(pending.Value))
        {
            b=pending.Value;pending=null;Note("applied");Invalidate();
        }
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        press=Hit(ClientSize,e.Location);drag=e.Y<Height*2/5;offset=e.Location;moved=false;Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(drag && Capture && e.Button==MouseButtons.Left)
        {
            Point pos=Cursor.Position;
            var work=Screen.FromHandle(Handle).WorkingArea;
            Location=new(Math.Clamp(pos.X-offset.X,work.Left,Math.Max(work.Left,work.Right-Width)),
                Math.Clamp(pos.Y-offset.Y,work.Top,Math.Max(work.Top,work.Bottom-Height)));
            return;
        }
        int next=Hit(ClientSize,e.Location);
        if(press>=0 && next!=press)moved=true;
        if(hover!=next){hover=next;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);hover=-1;Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left)return;
        int i=press;
        press=-1;drag=false;Capture=false;
        if(closing || moved || i<0 || i!=Hit(ClientSize,e.Location))return;
        if(i==2){Finish("user");return;}
        pending=(i==1)==b?null:i==1;
        idleSince=-1;Note(pending.HasValue?"request":"keep");Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)=>Draw(e.Graphics,ClientSize,b,pending,remaining,hover);
    protected override void Dispose(bool disposing)
    {
        if(disposing){timer.Dispose();log?.Dispose();}
        base.Dispose(disposing);
    }
}
