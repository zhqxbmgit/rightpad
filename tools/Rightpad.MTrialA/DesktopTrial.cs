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
    private bool drag,moved,closing;
    private TrialGroup active=TrialGroup.C;
    private TrialGroup? pending;
    private Point offset;
    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get { var p=base.CreateParams; p.ExStyle|=0x08000000 | 0x80; return p; }
    }

    internal static int SecondsLeft(long ms)=>Math.Max(0,900-(int)(ms/1000));
    internal static string Code(TrialGroup group)=>group switch
    {
        TrialGroup.C=>"C-Z1",TrialGroup.A=>"8ms",TrialGroup.B=>"240k",TrialGroup.D=>"320k",_=>throw new ArgumentOutOfRangeException()
    };
    internal static string Title(TrialGroup group)=>group switch
    {
        TrialGroup.C=>"原版",TrialGroup.A=>"8 ms",TrialGroup.B=>"24 万",TrialGroup.D=>"32 万",_=>throw new ArgumentOutOfRangeException()
    };
    internal static bool CanApply(bool idle,long session,bool buttonsUp,long quietMs,double sampleAgeMs) =>
        idle && session<0 && buttonsUp && quietMs>=100 && sampleAgeMs>=100;
    internal static Rectangle Key(Size s,int i)
    {
        int pad=s.Width/50, width=(s.Width-6*pad)/5;
        return new(pad+i*(width+pad),s.Height*2/5,width,s.Height*3/5-pad);
    }
    internal static int Hit(Size s,Point p)
    {
        for(int i=0;i<5;i++)if(Key(s,i).Contains(p))return i;
        return -1;
    }
    internal static void Draw(Graphics g,Size s,TrialGroup group,TrialGroup? pending,int seconds,int hover)
    {
        g.Clear(Color.FromArgb(16,33,46));
        int u=s.Height;
        using var align=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
            FormatFlags=StringFormatFlags.NoWrap};
        using var small=new Font("Microsoft YaHei UI",u*.14f,FontStyle.Bold,GraphicsUnit.Pixel);
        using var bold=new Font("Microsoft YaHei UI",u*.168f,FontStyle.Bold,GraphicsUnit.Pixel);
        using var mint=new SolidBrush(Color.FromArgb(108,231,205));
        using var gray=new SolidBrush(Color.FromArgb(43,65,83));
        using var hot=new SolidBrush(Color.FromArgb(69,96,118));
        using var red=new SolidBrush(Color.FromArgb(134,57,49));
        using var border=new Pen(Color.FromArgb(130,181,196),Math.Max(1,u/70));
        g.DrawRectangle(border,1,1,s.Width-3,s.Height-3);
        string label=pending.HasValue ? "等待抬指和收尾   →   "+Title(pending.Value)
            : "正在用   "+Title(group)+"     15 / 15";
        for(int i=0;i<3;i++)g.FillEllipse(Brushes.LightSlateGray,s.Width*.035f,u*(.1f+i*.075f),u*.04f,u*.04f);
        g.DrawString(label,small,pending.HasValue?Brushes.Orange:Brushes.White,s.Width*.396f,u*.2f,align);
        g.DrawString($"{seconds/60:00}:{seconds%60:00}",small,seconds<=60?Brushes.Orange:mint,s.Width*.88f,u*.2f,align);
        for(int i=0;i<5;i++)
        {
            var box=Key(s,i);
            bool current=i==(int)group;
            g.FillRectangle(current?mint:i==4?red:hover==i?hot:gray,box);
            g.DrawString(i==4?"结束":Title((TrialGroup)i),bold,current?Brushes.Black:Brushes.White,box,align);
            if(i==hover)g.DrawRectangle(Pens.White,box);
        }
    }
    internal static string? StopReason(RuntimeStatsSnapshot s,RuntimeSettingsStore settings,
        SenderPresence sender,long overflows,TrialGroup expected,TrialGroup? actual)
    {
        if(s.Presence is not {Connected:true} || s.PresenceTimeouts!=0)return "disconnected";
        if(!sender.SameConnection(s.Presence))return "sender-changed";
        if(overflows!=0)return "overflow";
        if(expected!=actual)return "group";
        if(!TrialEntry.Ready(s,settings,expected))return "runtime";
        return null;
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
        ClientSize=new Size((int)(560*scale),(int)(116*scale));
        Location=new Point(work.Right-Width-(int)(20*scale),work.Bottom-Height-(int)(20*scale));
        log=new StreamWriter(new FileStream(Path.Combine(root,"desktop.jsonl"),FileMode.CreateNew,FileAccess.Write,FileShare.Read)){AutoFlush=true};
        timer.Tick+=(_,_)=>Poll();
        Shown+=(_,_)=>{ elapsed.Restart();Note("start");Poll();if(!closing)timer.Start(); };
        FormClosing+=(_,_)=>{timer.Stop();if(!closing)Note("closed");closing=true;};
    }
    private void Note(string kind)
    {
        log.WriteLine(Event(elapsed.ElapsedMilliseconds,kind,active,pending));
    }
    internal static string Event(long ms,string kind,TrialGroup group,TrialGroup? request)
    {
        return JsonSerializer.Serialize(new {ms,kind,group=group.ToString(),algorithm=Code(group),
            request=request?.ToString(),requestedAlgorithm=request.HasValue?Code(request.Value):null,gain=15});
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
        var fault=StopReason(s,settings,sender,motion.BufferOverflows,active,state.Group);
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
            active=pending.Value;pending=null;
            if(motion.TrialState.Group!=active || !TrialEntry.Ready(runtime.CaptureSnapshot(),settings,active))
            { Finish("switch-failed");return; }
            Note("applied");Invalidate();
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
        if(i==4){Finish("user");return;}
        pending=i==(int)active?null:(TrialGroup)i;
        idleSince=-1;Note(pending.HasValue?"request":"keep");Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)=>Draw(e.Graphics,ClientSize,active,pending,remaining,hover);
    protected override void Dispose(bool disposing)
    {
        if(disposing){timer.Dispose();log?.Dispose();}
        base.Dispose(disposing);
    }
}
