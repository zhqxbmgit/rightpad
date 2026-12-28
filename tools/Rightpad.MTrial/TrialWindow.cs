using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace Rightpad.Receiver;

internal sealed class TrialWindow : Form
{
    internal enum Phase { Waiting, Moving, Rest, Between, Vote }
    internal sealed record Target(Point Center, int Radius, string Prompt);
    internal static Target[] Course(Size size)
    {
        int x=size.Width/2, y=size.Height/2-Math.Clamp((790-size.Height)/5,0,38);
        if (size.Width<900 || size.Height<600) throw new InvalidOperationException("Insufficient screen area");
        return [
            new(new(x-200,y+90),56,"像平时一样移进大圈"),
            new(new(x+120,y-150+Math.Max(0,700-size.Height)/2),44,"顺着宽带，移到另一头"),
            new(new(x+40,y-90+Math.Max(0,700-size.Height)/2),22,"慢慢移进小圈"),
            new(new(x+200,y+30+Math.Max(0,700-size.Height)/2),32,"按习惯移到右下方"),
            new(new(x+120,y-30+Math.Max(0,700-size.Height)/2),22,"折回左上小圈，费劲就跳过"),
            new(new(x-200,y+90),56,"移进大圈，想试轻点也可以")
        ];
    }

    private static readonly string[] Votes = ["甲更稳","乙更稳","差不多","都不好"];
    internal static Rectangle Button(Size size, int i, int count, bool middle=false)
    {
        int w=Math.Min(size.Width-72, Math.Max(846,size.Height)), col=w/count;
        int h=Math.Clamp(size.Height/10,66,108);
        return new((size.Width-col*count)/2+i*col+8, middle ? size.Height/2-h/2 : size.Height-h-28,col-16,h);
    }
    internal static void Draw(Graphics g, Size size, Phase phase, bool b, int index, Point cursor,
        double progress, int seconds, bool leaveFirst=false)
    {
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(13,27,39));
        int x=size.Width/2, y=size.Height/2;
        int u=Math.Clamp(size.Height/36,20,39);
        using var mint=new SolidBrush(Color.FromArgb(108,231,205));
        using var pale=new SolidBrush(Color.FromArgb(180,201,219));
        using var panel=new SolidBrush(Color.FromArgb(35,58,76));
        using var stop=new SolidBrush(Color.FromArgb(116,56,53));
        using var align=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center };
        void TextAt(string s,int cx,int cy,Brush color,int pixels,bool bold=false)
        {
            using var f=new Font("Microsoft YaHei UI",pixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            g.DrawString(s,f,color,cx,cy,align);
        }
        void ActionButton(int i,string caption,bool middle=false)
        {
            var r=Button(size,i,middle?4:3,middle);
            bool primary=middle || (i==0 && phase is Phase.Rest or Phase.Between);
            g.FillRectangle(r.Contains(cursor)||primary?mint:i==2?stop:panel,r);
            TextAt(caption,r.X+r.Width/2,r.Y+r.Height/2,r.Contains(cursor)||primary?Brushes.Black:Brushes.White,u,true);
        }
        var targets=Course(size);
        string group = b?"乙":"甲";
        string label = phase switch { Phase.Between=>"甲组结束", Phase.Vote=>"两组结束",
            Phase.Rest=>group+"组  ·  休息中", Phase.Waiting=>group+"组  ·  准备",
            _=>group+"组  /  "+(index==0?"热身":index+"  /  5") };
        TextAt(label,x,2*u,mint,u+4,true);
        string prompt = phase switch {
            Phase.Between=>"休息一下，准备好再进入乙组", Phase.Rest=>"准备好后，点继续",
            Phase.Waiting=>"请抬起手指，稍等一下", Phase.Vote=>"哪一组更好控制？",
            _=>leaveFirst?"光标已在圈内，先移出来再进圈":targets[index].Prompt };
        TextAt(prompt,x,4*u,Brushes.White,(int)(1.45*u),true);
        if(phase==Phase.Moving)
        {
            var t=targets[index]; var p=t.Center;
            if(index==1)
            {
                using var lane=new Pen(Color.FromArgb(32,66,82),68) {StartCap=LineCap.Round,EndCap=LineCap.Round};
                g.DrawLine(lane,targets[0].Center,p);
                using var path=new Pen(Color.FromArgb(113,153,175),2) {DashStyle=DashStyle.Dash};
                g.DrawLine(path,targets[0].Center,p);
            }
            int r=t.Radius;
            Rectangle circle=new(p.X-r,p.Y-r,r*2,r*2);
            using var rim=new Pen(mint,4);
            using var fill=new SolidBrush(Color.FromArgb(progress>0?104:46,mint.Color));
            g.FillEllipse(fill,circle);g.DrawEllipse(rim,circle);g.FillEllipse(mint,p.X-3,p.Y-3,6,6);
            if(progress>0)
            {
                using var ring=new Pen(Color.FromArgb(255,195,105),6);
                circle.Inflate(10,10);
                g.DrawArc(ring,circle,-90,(float)(360*Math.Min(1,progress)));
            }
            TextAt("进圈抬指，停一下就好   ·   可以分几次滑",x,size.Height-7*u,pale,u);
        }
        else if(phase==Phase.Vote)
        {
            for(int i=0;i<4;i++) ActionButton(i,Votes[i],true);
            TextAt("选好就回日常版，也可以直接结束",x,y+4*u,pale,u);
        }
        else TextAt("随时可以结束，自动回到日常版",x,y,pale,u);
        TextAt("本场还剩 "+seconds/60+" 分 "+(seconds%60).ToString("00")+" 秒",size.Width-6*u,2*u,pale,(int)(.8*u));
        if(phase is not (Phase.Vote or Phase.Waiting))
        {
            ActionButton(0,phase==Phase.Between?"进入乙组":phase==Phase.Rest?"继续":"休息");
            ActionButton(1,phase==Phase.Between?"跳过乙组":"跳过");
        }
        ActionButton(2,"结束");
    }

    private readonly System.Windows.Forms.Timer timer=new() {Interval=16};
    private readonly Stopwatch elapsed, block=new();
    private readonly StreamWriter log;
    private readonly Rectangle area;
    private readonly Target[] targets;
    private readonly ReceiverRuntime runtime;
    private readonly RuntimeSettingsStore settings;
    private readonly ResampledMotion motion;
    private readonly Func<bool> ended;
    private readonly string heartbeat;
    private readonly SenderPresence sender;
    private Phase phase=Phase.Waiting;
    private bool b,inside,started,closing,seenOutside;
    private int index,press=-1,entries;
    private long idleSince=-1,hold=-1,lastFrame,lastBeat=-1000,begin,contacts,samples,outputs;
    private double distance;
    private Point lastPoint;
    private long Now=>elapsed.ElapsedMilliseconds;
    private Point Pointer=>PointToClient(Cursor.Position);
    internal TrialWindow(string root,ReceiverRuntime runtime,RuntimeSettingsStore settings,ResampledMotion motion,Func<bool> ended,Stopwatch elapsed)
    {
        this.runtime=runtime; this.settings=settings; this.motion=motion; this.ended=ended; this.elapsed=elapsed;
        sender=runtime.CaptureSnapshot().Presence!;
        area=Screen.FromPoint(Cursor.Position).Bounds;
        targets=Course(area.Size);
        FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None; Bounds=area; DoubleBuffered=true; TopMost=true;
        Text="rightpad   /   鼠标短测";
        heartbeat=Path.Combine(root,"window-heartbeat");
        log=new StreamWriter(new FileStream(Path.Combine(root,"blocks.jsonl"),FileMode.CreateNew,FileAccess.Write,FileShare.Read));
        Note("open",new {area.Width,area.Height});
        timer.Tick+=(_,_)=>Poll();
        Shown+=(_,_)=>{ Activate(); started=true; timer.Start(); };
        Deactivate+=(_,_)=>{if(started)Finish("focus");};
        FormClosing+=(_,_)=>{ if(!closing)Note("close"); closing=true;timer.Stop(); };
    }

    private void Note(string kind,object? data=null)
    {
        log.WriteLine(JsonSerializer.Serialize(new {ms=Now,kind,b,index,data}));
        if(kind!="point") log.Flush();
    }
    private void Finish(string why)
    {
        if(closing)return;
        closing=true;
        Note("end",new {why,phase=phase.ToString(),unfinished=phase is Phase.Moving or Phase.Rest});
        Close();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){timer.Dispose();log?.Dispose();}
        base.Dispose(disposing);
    }
    private void BeginItem()
    {
        var state=motion.TrialState;var s=runtime.CaptureSnapshot();
        phase=Phase.Moving;begin=Now;hold=-1;inside=seenOutside=false;entries=0;
        contacts=state.Contacts;distance=state.Travel;samples=s.AcceptedSamples;outputs=s.MotionOutputEvents;
        var target=targets[index];
        Point q=Pointer;
        seenOutside=!Inside(q,target);
        Note("target",new {target.Center.X,target.Center.Y,target.Radius,startX=q.X,startY=q.Y,
            score=index!=0,startedInside=!seenOutside,engine=b?"M5-L24":"M-R1",gain=settings.Sensitivity.Current});
    }
    internal static bool Inside(Point q,Target t)
    {
        int x=q.X-t.Center.X,y=q.Y-t.Center.Y;
        return x*x+y*y<=t.Radius*t.Radius;
    }
    private void Advance(string how)
    {
        var state=motion.TrialState; var s=runtime.CaptureSnapshot();
        Note(how,new {elapsedMs=Now-begin,entries,contacts=state.Contacts-contacts,travel=state.Travel-distance,
            accepted=s.AcceptedSamples-samples,output=s.MotionOutputEvents-outputs,activeMs=block.ElapsedMilliseconds});
        if(how!="timeout" && index<targets.Length-1){ index++;BeginItem();return; }
        block.Stop(); phase=b?Phase.Vote:Phase.Between;
        Note("block-end",new {how,unfinished=how=="timeout"?targets.Length-index:0});
    }
    // The ordinary touch log reports two seconds of silence even after UP.
    // Only sender presence (including heartbeats) establishes a disconnect.
    internal static string? StopReason(RuntimeStatsSnapshot s, RuntimeSettingsStore settings,
        SenderPresence sender,long overflows,bool? expectedB,bool actualB)
    {
        if(s.Presence is not { Connected:true } || s.PresenceTimeouts!=0)return "disconnected";
        if(!sender.SameConnection(s.Presence))return "sender-changed";
        if(!TrialEntry.Ready(s,settings))return "runtime";
        if(overflows!=0)return "overflow";
        if(expectedB.HasValue && expectedB.Value!=actualB)return "group";
        return null;
    }
    private void Poll()
    {
        if(closing)return;
        long t=Now;
        if(ended() || t>600000){Finish("stop-or-timeout");return;}
        if(!ContainsFocus || Bounds!=area || Screen.FromHandle(Handle).Bounds!=area || !area.Contains(Cursor.Position))
        { Finish("desktop");return; }
        var s=runtime.CaptureSnapshot();var state=motion.TrialState;
        var reason=StopReason(s,settings,sender,motion.BufferOverflows,phase==Phase.Waiting?null:b,state.B);
        if(reason!=null)
        {
            Note("fault",new {reason,s.InputTimeoutCount,s.PresenceTimeouts,s.MouseOutputFailures,
                s.GamepadFailures,s.GamepadAvailable,s.MouseAvailable,s.ActiveTouchMode,s.ActiveTouchSessionId});
            Finish(reason);return;
        }
        if(t-lastBeat>=500)
        {
            File.WriteAllText(heartbeat,t.ToString());lastBeat=t;
        }
        bool idle=state.Idle && s.ActiveTouchSessionId<0 && MouseButtons==MouseButtons.None;
        if(!idle)idleSince=-1; else if(idleSince<0)idleSince=t;
        if(phase==Phase.Waiting && idleSince>=0 && t-idleSince>=450 &&
            Stopwatch.GetElapsedTime(s.LastAcceptedSampleAtTicks).TotalMilliseconds>=450 && motion.TrySelectTrial(b))
        {
            block.Restart(); BeginItem();
        }
        if(phase==Phase.Moving)
        {
            if(block.ElapsedMilliseconds>=90000){Advance("timeout");Invalidate();return;}
            var q=Pointer;
            if(q!=lastPoint)
            {
                Note("point",new {q.X,q.Y,down=s.ActiveTouchSessionId>=0,edge=q.X<=0||q.Y<=0||q.X>=area.Width-1||q.Y>=area.Height-1});
                lastPoint=q;
            }
            bool next=Inside(q,targets[index]);
            if(!next)seenOutside=true;
            if(next && !inside)entries++;
            inside=next;
            if(!inside || !idle || !seenOutside)hold=-1;
            else if(hold<0)hold=t;
            else if(t-hold>=450)Advance("hit");
        }
        if(t-lastFrame>=33){lastFrame=t;Invalidate();}
    }

    private int Hit(Point q)
    {
        if(phase==Phase.Vote)
            for(int i=0;i<4;i++)if(Button(ClientSize,i,4,true).Contains(q))return i+3;
        for(int i=0;i<3;i++)if((phase is not (Phase.Vote or Phase.Waiting) || i==2) && Button(ClientSize,i,3).Contains(q))return i;
        return -1;
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        press=e.Button==MouseButtons.Left?Hit(e.Location):-1;
        if(phase==Phase.Moving)Note("down",new {e.X,e.Y,inside=Inside(e.Location,targets[index])});
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button!=MouseButtons.Left || closing)return;
        int i=Hit(e.Location);
        if(phase==Phase.Moving)Note("up",new {e.X,e.Y,inside=Inside(e.Location,targets[index])});
        if(i<0 || i!=press)return;
        press=-1;idleSince=hold=-1;
        if(i==2){Finish("user");return;}
        if(i>=3){Note("vote",Votes[i-3]);Finish("vote");return;}
        if(phase==Phase.Between)
        {
            if(i==1){Finish("skip-block");return;}
            phase=Phase.Waiting;b=true;index=0;Note("request");
        }
        else if(phase==Phase.Moving || phase==Phase.Rest)
        {
            if(i==1){block.Start();Advance("skip");}
            else if(phase==Phase.Rest){phase=Phase.Moving; block.Start();Note("resume");}
            else{phase=Phase.Rest;block.Stop();Note("pause");}
        }
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Draw(e.Graphics,ClientSize,phase,b,index,Pointer,hold<0?0:(Now-hold)/450d,
            Math.Max(0,600-(int)elapsed.Elapsed.TotalSeconds),!seenOutside);
    }
}
