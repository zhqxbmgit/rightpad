using System.Buffers.Binary;
using System.Diagnostics;
using System.Net;
namespace Rightpad.Receiver;

internal enum ModeContactPhase : byte { Idle, Down, Up, Cancel }
internal readonly record struct ModeContact(ulong Run, ulong Generation, uint Sequence, uint Contact, ModeContactPhase Phase,
    ulong Revision=0, byte Selection=0, ModeGeometry? Geometry=null);
internal static class ModeProtocol
{
    public const int ContactSize=32, ReplySize=32;
    public static bool TryDecode(ReadOnlySpan<byte> b,out ModeContact contact)
    {
        contact=default;
        if(b.Length!=ContactSize || b[0]!=2 || b[1]!=8 || b[26]>3 || b[27..].IndexOfAnyExcept((byte)0)>=0) return false;
        contact=new(BinaryPrimitives.ReadUInt64LittleEndian(b[2..]),BinaryPrimitives.ReadUInt64LittleEndian(b[10..]),
            BinaryPrimitives.ReadUInt32LittleEndian(b[18..]),BinaryPrimitives.ReadUInt32LittleEndian(b[22..]),(ModeContactPhase)b[26]);
        return contact.Generation!=0 && (contact.Phase==ModeContactPhase.Idle ? contact.Sequence==0 && contact.Contact==0 : contact.Sequence!=0);
    }
    public static byte[] Reply(ulong run,ulong generation,uint ack,bool ready=false)
    {
        byte[] b=new byte[ReplySize]; "RPMD"u8.CopyTo(b); b[4]=1;b[5]=1;
        BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(8),run);
        BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(16),generation);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(24),ack);b[28]=ready?(byte)1:(byte)0;return b;
    }
}

// Generations fence safety breaks. Ordered acknowledgements make retransmitted
// DOWN/UP idempotent and keep the contact history bounded on both peers.
internal sealed partial class ModeSession : IDisposable
{
    private readonly object gate=new();
    private readonly RuntimeSettingsStore settings;
    private readonly Func<XboxGamepadState,bool> gamepad;
    private readonly Action<ModeMouseButton,bool>? mouse;
    private readonly Func<IModeKeyboard> keyboardFactory;
    private readonly Action<string>? log;
    private readonly Func<long> clock;
    private readonly Action<IPAddress,byte[]> send;
    private readonly Action<IPAddress,ClickFeedback>? haptic;
    private readonly Func<bool> gamepadReady;
    private IModeKeyboard? keyboard;
    private ModeBinding binding;
    private ModeBinding? contactBinding;
    private ulong revision=1, contactRevision;
    private bool extended, gesturePulse, closeContact;
    private ModeGeometry? geometry;
    private long geometryAt;
    internal ModeGeometry? Geometry { get { lock(gate) return presence.Connected &&
        Stopwatch.GetElapsedTime(geometryAt,clock()).TotalSeconds<2 ? geometry : null; } }
    internal string? ValidateGesture(ModeBinding value) => value.Purpose!=ModePurpose.GestureBinding ? null :
        Geometry is { } g ? g.Error(value.Gesture) : "手机布局／输入坐标空间尚未同步，不能应用手势绑定";
    private SenderPresence presence=new();
    private static long generationSource=DateTime.UtcNow.Ticks;
    private ulong generation=(ulong)Interlocked.Increment(ref generationSource);
    private ModeContact last;
    private uint ack,contact;
    private bool touching,held,stopped,armed;
    private long seen,replyAt,releaseAt;
    private string? error;
    private bool menuEnvironmentFault;
    private readonly ModeMenu menu;
    private ModeKey? outputKey;
    private static readonly ModeKey fnShoulder = ModeKeys.All.Single(k => k.Kind == ModeBindingKind.Gamepad && k.Id == "LB");
    private bool fnModePress;
    // One open menu executes at most one slot action; the pulse completes (press
    // then release) before the single best-effort confirmation and the auto-close.
    private bool menuActionAccepted;
    private MenuFeedback? menuFeedback;
    private bool freshTouch;
    private long presentationUntil;
    private readonly record struct MenuFeedback(IPAddress Address,ClickFeedback Click);
    internal Action<bool>? MenuBoundary { get; set; }
    internal ModeMenuSnapshot? MenuSnapshot { get { lock(gate) return menu.Snapshot ?? leftMenu.Snapshot; } }
    internal ModeMenuObservation? MenuObservation { get { lock(gate) return menu.Observation ?? leftMenu.Observation; } }
    internal bool MenuOpen { get { lock(gate) return menu.Open || leftMenu.Open; } }
    public static readonly TimeSpan Lease=TimeSpan.FromMilliseconds(600);
    public ModeSession(RuntimeSettingsStore settings,Func<XboxGamepadState,bool> gamepad,Action<IPAddress,byte[]> send,
        Func<IModeKeyboard>? keyboardFactory=null,Action<string>? log=null,Func<long>? clock=null,Func<bool>? gamepadReady=null,
        IModeMenuCursor? menuCursor=null,Action<IPAddress,ClickFeedback>? haptic=null,Action<ModeMouseButton,bool>? mouse=null,
        Func<XboxGamepadState,bool>? leftGamepad=null,Action<TouchPacket>? submitMouseClick=null,
        Func<(long X, long Y)>? submittedDisplacement=null,Action<ModeMouseButton,bool>? leftMouse=null,FnLayerSound? fnSound=null,
        Func<short?, bool>? steeringAxis=null)
    {
        var initial=settings.Current;
        this.settings=settings;this.gamepad=gamepad;this.send=send;this.keyboardFactory=keyboardFactory??(()=>new NativeModeKeyboard());
        this.log=log;this.clock=clock??Stopwatch.GetTimestamp;binding=initial.ModeControl;
        this.gamepadReady=gamepadReady??(()=>true);this.haptic=haptic;this.mouse=mouse;
        this.steeringAxis=steeringAxis;
        var cursor=menuCursor??new WindowsModeMenuCursor();
        menu=new(cursor,Pulse,UnboundTap,log);
        leftRingCursor=new(cursor,submittedDisplacement??(()=>default));
        leftMenu=new(leftRingCursor,log,isLeftRing: true);this.leftGamepad=leftGamepad;this.leftMouse=leftMouse;this.fnSound=fnSound;
        leftMenuTap=new((_,packet)=> {
            CloseLeftMenu();
            log?.Invoke("left_ring_mouse_dismiss");
            if (!driving && !pendingDriving.HasValue) submitMouseClick?.Invoke(packet);
        },RuntimeSettings.Default,()=>{},()=>{});
        ConfigureLeft(initial);
        ConfigureDriving(initial);
        settings.Published+=Configure;
    }
    public string Status { get { lock(gate) return (held && fnModePress ? fnShoulder.Name : climbMode ? "左右攀爬" : binding.Summary)+" · "+(error is not null?"输出失败："+error:stopped?"已停止":!presence.Connected?"未连接":!armed?"等待同步 / 新接触":menu.Open?"菜单已打开 · 再点 Mode 关闭":held?"保持中（已提交）":"已释放"); } }
    internal bool Held { get { lock(gate) return held; } }
    internal ulong Generation { get { lock(gate) return generation; } }
    internal uint Acknowledged { get { lock(gate) return ack; } }
    private void Configure()
    {
        lock(gate) {
            var current=settings.Current;
            ConfigureDriving(current);
            ConfigureLeft(current);
            var next=current.ModeControl;
            if(next==binding || stopped) return;
            // Both options are receiver-local. A held Samsung key retains its DOWN binding.
            if((binding with {MenuSizePercent=next.MenuSizePercent, ClimbButton=next.ClimbButton})==next) {
                binding=next;
                return;
            }
            // A gesture-only Save preserves the one admitted contact's old binding.
            // A purpose switch or an already-open Ring remains a safety boundary.
            bool retain=touching && !menu.Open && !climbMode && binding.Purpose==ModePurpose.GestureBinding && next.Purpose==binding.Purpose;
            revision++;
            if(!retain) Reset("binding_changed");
            binding=next;error=null;menuEnvironmentFault=false;
        }
    }
    public void UpdatePresence(SenderPresence next)
    {
        lock(gate) {
            if(next.RunId!=presence.RunId || next.RemoteIp!=presence.RemoteIp || next.Connected!=presence.Connected) {
                ResetDrivingPeer();
                ResetFnLayer();
                if(presence.Connected || doubleTapAction == LeftDoubleTapAction.FnLayer) ClearLeftTaps();
                if(presence.Connected) CloseLeftMenu();
                Reset("presence_change");geometry=null;geometryAt=0;extended=false;
            }
            presence=next;
        }
    }
    public void Process(ModeContact packet,IPAddress source,long now)
    {
        lock(gate) {
            TickLocked(now);
            if(stopped || !presence.Connected || packet.Run!=presence.RunId || source.ToString()!=presence.RemoteIp || packet.Generation!=generation) return;
            if(packet.Geometry is { } g) {
                extended=true;
                if(geometry!=g) log?.Invoke($"mode_geometry: id={g.Identity} view={g.Width}x{g.Height} density={g.Density} mode={g.Mode.X},{g.Mode.Y},{g.Mode.Width},{g.Mode.Height} safe={g.Left},{g.Top},{g.Right},{g.Bottom}");
                if(geometry is not null && geometry!=g) {
                    // Layout identities are monotonic within a Sender run. Old work
                    // cannot move the geometry backwards or revive a cancelled UP.
                    if(g.Identity<=geometry.Identity) return;
                    geometry=g;geometryAt=now;Reset("layout_changed");Reply(now,true);return;
                }
                geometry=g;geometryAt=now;
            } else if(extended || UsesRawMode || binding.Purpose == ModePurpose.GestureBinding) return;
            if(packet.Phase==ModeContactPhase.Idle && ack==0) {
                bool nextArmed=ActivePurpose switch {
                    ModePurpose.GestureBinding => packet.Revision==revision && geometry?.Error(binding.Gesture) is null,
                    ModePurpose.FireAndAim or ModePurpose.Climb => packet.Revision==revision && geometry is not null,
                    _ => true
                };
                if(!armed && nextArmed) log?.Invoke($"mode_sync: version={(extended?2:1)} revision={revision} geometry={geometry?.Identity??0} purpose={ActivePurpose}");
                armed=nextArmed;
                seen=now;Reply(now,true);return;
            }
            if(packet.Phase==ModeContactPhase.Cancel) { Reset("cancel");Reply(now,true);return; }
            if(UsesRawMode) return; // Only type 12 carries the origin and raw contact identity.
            if(!armed || (error is not null && !menuEnvironmentFault)) return;
            if(packet==last && packet.Sequence==ack) { seen=now;Reply(now,false);return; }
            if(packet.Sequence!=ack+1 || packet.Sequence==0) { Reply(now,true);return; }
            if(packet.Phase==ModeContactPhase.Down) {
                if(touching || packet.Contact!=contact+1 || packet.Contact==0) return;
                if(gesturePulse || held && (fnModePress || binding.Purpose==ModePurpose.GestureBinding)) return;
                if(binding.Purpose==ModePurpose.GestureBinding && (packet.Revision!=revision || geometry is null || geometry.Error(binding.Gesture) is not null)) {
                    Reset("gesture_not_synchronized");Reply(now,true);return;
                }
                if(binding.Purpose==ModePurpose.SingleBinding && held && binding.Behavior==ModePressBehavior.Momentary) return; // Finish the previous short press first.
                contact=packet.Contact;touching=true;
                fnModePress=fnActive;
                contactBinding=binding;contactRevision=packet.Revision;closeContact=menu.Open;
                if(closeContact) {CloseMenu();SetHeld(false);}
                else if(fnModePress) SetHeld(true,fnShoulder);
                else if(binding.Purpose==ModePurpose.GestureBinding) { /* Selection only; UP is the sole commit. */ }
                else if(binding.Purpose==ModePurpose.ShortcutMenu) ToggleMenu();
                else if(binding.Kind==ModeBindingKind.Driving) ToggleDriving();
                // A climb switch changes the wire generation and commits on this contact's UP.
                else if(binding.Kind!=ModeBindingKind.Climb)
                    SetHeld(binding.Behavior==ModePressBehavior.Momentary || !held);
            } else if(packet.Phase==ModeContactPhase.Up) {
                if(!touching || packet.Contact!=contact) return;
                touching=false;
                if(!fnModePress && contactBinding?.Purpose==ModePurpose.GestureBinding && !closeContact) {
                    if(packet.Revision!=contactRevision) {Reset("gesture_snapshot_mismatch");Reply(now,true);return;}
                    if(packet.Selection is >=1 and <=3) {
                        var action=contactBinding.Gesture[packet.Selection-1];
                        if(action.Menu) ToggleMenu(contactBinding);
                        else if(action.Selected is { IsModeSwitch: true } toggle) ToggleLocalMode(toggle, ClimbTap.Exit);
                        else if(action.Selected is { } key) {gesturePulse=true;SetHeld(true,key);}
                    }
                }
                else if (!fnModePress && !closeContact && contactBinding is { Purpose: ModePurpose.SingleBinding, Kind: ModeBindingKind.Climb })
                    ToggleClimb(ClimbTap.Exit);
                if (generation != packet.Generation) return; // The old UP cannot acknowledge the new wire generation.
                contactBinding=null;closeContact=false;
                if((fnModePress || binding.Purpose==ModePurpose.SingleBinding && binding.Behavior==ModePressBehavior.Momentary) && now>=releaseAt) SetHeld(false);
            } else return;
            last=packet;ack=packet.Sequence;seen=now;
            if(error is not null) Reset("output_error");
            Reply(now,true);
        }
    }
    private void SetHeld(bool next,ModeKey? selected=null)
    {
        if(next==held) return;
        var key=next ? selected??binding.Selected : outputKey;
        if(key is null) return;
        try {
            if(key.Kind==ModeBindingKind.Keyboard) SetKeyboard(key,next,KeyboardOwner.Right);
            else if(key.Kind==ModeBindingKind.Mouse) {
                // Only this session's contribution changes; the shared mouse device
                // keeps every other source's still-required buttons.
                if(mouse is null) throw new IOException("鼠标按键输出不可用");
                mouse(key.Mouse,next);
            }
            else if(!gamepad(next?key.Gamepad:default)) throw new IOException("Xbox360 backend unavailable / submission failed");
            held=next;outputKey=next?key:null;
            if(next) releaseAt=clock()+Stopwatch.Frequency/40;
            log?.Invoke($"mode_output: binding={key.Id} held={held} behavior={(fnModePress ? ModePressBehavior.Momentary : binding.Behavior)}");
        } catch(Exception e) {
            menuEnvironmentFault=false; // A device release failure must keep its output latch.
            error=e.Message;
            held=false;outputKey=null;
            try { gamepad(default); } catch { }
            // Revoke only this session's mouse contribution. A failed attempt may
            // still have reached the device, and the output layer keeps that
            // ambiguous press for its own cleanup release.
            if(key.Kind==ModeBindingKind.Mouse) { try { mouse?.Invoke(key.Mouse,false); } catch { } }
            log?.Invoke("mode_output_error: "+error);
        }
    }
    public void Tick(long now) { lock(gate) TickLocked(now); }
    private void TickLocked(long now)
    {
        if(stopped) return;
        FinishDelayedLeftSwitch(now);
        MaintainDriving(now);
        if ((climbMode || climbing) && (!gamepadReady() || error != null)) Reset("climb_unavailable");
        MaintainLeftRing(now);
        if(menu.Open) {
            try {menu.Refresh();}
            catch(Exception e) {MenuException(e,"maintenance","menu_cursor_error");}
        }
        if(menu.Open && now>=presentationUntil) {error="菜单显示未响应，已恢复正常输入";menuEnvironmentFault=true;Reset("menu_presentation_timeout");}
        if(held && outputKey?.Kind==ModeBindingKind.Gamepad && !gamepadReady()) { Reset("gamepad_unavailable");error="Xbox360 backend unavailable"; }
        if(armed && Stopwatch.GetElapsedTime(seen,now)>=Lease) Reset("lease_expired");
        bool releaseDue = fnModePress ? !touching :
            gesturePulse || menu.Open || binding.Purpose==ModePurpose.ShortcutMenu || (!touching && binding.Behavior==ModePressBehavior.Momentary);
        if(held && now>=releaseAt && releaseDue) {
            bool pulse=menu.Open && menuActionAccepted;
            SetHeld(false);
            gesturePulse=false;
            // A completed menu pulse is the only new feedback source; it never
            // changes the already-completed action and never blocks the close.
            if(pulse && error is null) CompleteMenuAction();
            else if(pulse) Reset("menu_release_error");
        }
        if(error is not null && menu.Open) Reset("menu_output_error");
        Reply(now,false);
    }
    private void Reply(long now,bool immediate)
    {
        if(stopped || !presence.Connected || presence.RunId is not ulong run || presence.RemoteIp is null || (!immediate && now<replyAt)) return;
        replyAt=now+Stopwatch.Frequency/10;
        // v1 remains available for old clients and old uses. A gesture purpose
        // never advertises a usable legacy stream or interprets type8 as actions.
        if(!extended) send(IPAddress.Parse(presence.RemoteIp),ModeProtocol.Reply(run,generation,ack,armed && ActivePurpose is ModePurpose.SingleBinding or ModePurpose.ShortcutMenu));
        send(IPAddress.Parse(presence.RemoteIp),ModeGestureProtocol.Reply(run,generation,ack,armed,binding,revision,geometry?.Identity??0,ActivePurpose));
    }
    private void Reset(string reason, bool keepClimbMode = false)
    {
        EndClimb();
        if (climbMode && !keepClimbMode)
        {
            climbMode = false;
            revision++;
            freshTouch = true;
            log?.Invoke("climb_mode: inactive reason=" + reason);
        }
        if (reason is not ("touch_supersedes_aim" or "left_ring_enter")) EndDriving(reason);
        CloseMenu();
        SetHeld(false);
        if(aimOwnsMotion) AbortAimMotion?.Invoke();
        aimOwnsMotion=false;lastAimEdge=null;
        touching=held=armed=false;ack=contact=0;last=default;releaseAt=replyAt=0;
        contactBinding=null;contactRevision=0;gesturePulse=closeContact=fnModePress=false;
        generation=(ulong)Interlocked.Increment(ref generationSource);
        log?.Invoke($"mode_reset: reason={reason} generation={generation}");
    }
    private void ToggleMenu(ModeBinding? snapshot=null)
    {
        if(leftMenu.Open) return;
        if(menu.Open) {CloseMenu();SetHeld(false);return;}
        try {
            // Do not invalidate RPMD here: opening is an ordinary accepted DOWN.
            // The corresponding normal UP keeps the menu open and is acknowledged.
            // Gesture actions and slots retain their DOWN snapshot. The visual
            // size belongs to the Ring being opened now.
            var configuration=snapshot is null ? binding : snapshot with {MenuSizePercent=binding.MenuSizePercent};
            if (driving) { CenterSteering(); FenceDrivingContact(); }
            freshTouch=true;ClearMenuAction();MenuBoundary?.Invoke(true);menu.Show(configuration);presentationUntil=clock()+2*Stopwatch.Frequency;
            ClearLeftTaps();
            error=null;menuEnvironmentFault=false;
            log?.Invoke("mode_menu_open");
        } catch(Exception e) {
            error=e.Message;menuEnvironmentFault=true;menu.Close();MenuBoundary?.Invoke(false);
            log?.Invoke($"mode_menu_fault: phase=open closeReason=menu_open_error exception={e.GetType().FullName} message={error}");
        }
    }
    private void CloseMenu()
    {
        ClearMenuAction();
        if(!menu.Open) return;
        menu.Close();freshTouch=true;MenuBoundary?.Invoke(false);log?.Invoke("mode_menu_close");
    }
    private void ClearMenuAction() {menuActionAccepted=false;menuFeedback=null;}
    // Exactly one slot action per opening. The tap identity is captured now so a
    // later presence or configuration change cannot retarget the feedback.
    private void Pulse(ModeKey key,ClickFeedback tap)
    {
        // A menu tap must never turn into an ordinary mouse click.
        if(stopped || error is not null || !menu.Open || menuActionAccepted || key.Kind==ModeBindingKind.Mouse) return;
        menuActionAccepted=true;
        if (key.IsModeSwitch) { CloseMenu(); ToggleLocalMode(key, ClimbTap.OpenRing); return; }
        menuFeedback=presence.RemoteIp is null ? null : new(IPAddress.Parse(presence.RemoteIp),tap);
        SetHeld(true,key);
        if(error is not null) Reset("menu_output_error");
    }
    private void CompleteMenuAction()
    {
        var feedback=menuFeedback;menuFeedback=null;
        // Feedback is a best-effort side effect of a fully completed pulse: a send
        // or execution failure is logged and can never replay keys or block close.
        if(feedback is { } f) {
            try {haptic?.Invoke(f.Address,f.Click);log?.Invoke($"mode_menu_feedback: senderRunId={f.Click.SenderRunId:X16} sessionId={f.Click.SessionId} upSequence={f.Click.UpSequence} target={f.Address}");}
            catch(Exception e) {log?.Invoke($"mode_menu_feedback_error: {e.Message}");}
        }
        log?.Invoke("mode_menu_action_complete: press+release=completed");
        CloseMenu();
    }
    // A valid tap on an unbound slot emits nothing except the same ordinary-click
    // confirmation, then closes. No key/gamepad/mouse output, no 25 ms hold, no
    // waiting and no output latch; a feedback failure is logged and still closes.
    private void UnboundTap(ClickFeedback tap)
    {
        if(stopped || error is not null || !menu.Open || menuActionAccepted) return;
        menuActionAccepted=true;
        log?.Invoke($"mode_menu_unbound: sessionId={tap.SessionId} upSequence={tap.UpSequence}");
        if(presence.RemoteIp is { } ip && haptic is { } confirm) {
            var address=IPAddress.Parse(ip);
            try {confirm(address,tap);log?.Invoke($"mode_menu_feedback: senderRunId={tap.SenderRunId:X16} sessionId={tap.SessionId} upSequence={tap.UpSequence} target={address}");}
            catch(Exception e) {log?.Invoke($"mode_menu_feedback_error: {e.Message}");}
        }
        log?.Invoke("mode_menu_unbound_complete: unbound selection confirmed");
        CloseMenu();
    }
    internal void CancelTouch()
    {
        lock(gate) {
            if(aimOwnsMotion || climbing || FnAimContact) Reset("touch_cancel");
            EndDriving("touch_cancel");
            menu.CancelTouch(); leftMenuTap.Reset(); freshTouch=true;
        }
    }
    internal void RouteTouch(TouchPacket packet,RuntimeSettings snapshot,Action movement,Action gestures)
    {
        lock(gate) {
            if(stopped) return;
            rawWatermark = packet.Header.Sequence;
            if (freshTouch && drivingFence is uint floor && packet.Header.Sequence <= floor) return;
            // Raw sequence ordering is shared across both owners. New ordinary input
            // can arrive before a lost aim UP is retried.
            if((touching && aimOwnsMotion) || climbing || FnAimContact) Reset("touch_supersedes_aim", keepClimbMode: true);
            aimOwnsMotion=false;
            if (freshTouch && (driving || pendingDriving.HasValue) && (leftMenu.Open || menu.Open))
            {
                if (packet.Header.EventType != TouchEventType.Down) return;
                freshTouch = false;
            }
            if(leftMenu.Open) {
                movement();
                // A fresh right-hand tap closes the left menu and uses the normal
                // click output. Menu entry/exit fences the ordinary drag chain.
                leftMenuTap.Process(packet, snapshot.TapMaxDurationMs, snapshot.TapMovementThresholdPx, snapshot.ClickHoldMs);
                if(packet.Header.EventType==TouchEventType.Up) leftMenuTap.Reset();
                return;
            }
            if(menu.Open) {
                // Every accepted packet enters the original Motion/HID movement path
                // exactly once. Only ordinary Gesture/button output is withheld, so a
                // menu tap can never leak a left click or double-tap drag.
                movement();
                try {menu.Process(packet,snapshot);}
                catch(Exception e) {MenuException(e,menu.Operation,"menu_navigation_error");}
                return;
            }
            if(freshTouch) {
                if(packet.Header.EventType!=TouchEventType.Down) return;
                freshTouch=false;
            }
            if (pendingDriving.HasValue) return;
            if (driving) { DriveTouch(packet); return; }
            movement();gestures();
        }
    }
    private void MenuException(Exception e,string phase,string reason)
    {
        log?.Invoke($"mode_menu_fault: phase={phase} closeReason={reason} exception={e.GetType().FullName} message={e.Message}");
        error=e.Message;menuEnvironmentFault=true;Reset(reason);
    }
    internal void MenuFault(string message, MenuPlacement? displayed=null)
    {
        lock(gate) {
            if(displayed is not null && !ReferenceEquals(displayed, MenuSnapshot?.Placement)) return;
            if(leftMenu.Open) {LeftMenuFault(message);return;}
            error=message;menuEnvironmentFault=true;Reset("menu_display_error");
        }
    }
    internal void MenuPresented(MenuPlacement? displayed=null)
    {
        lock(gate) {
            var active=MenuSnapshot;
            if(active is not null && (displayed is null || ReferenceEquals(displayed,active.Placement)))
                presentationUntil=clock()+2*Stopwatch.Frequency;
        }
    }
    internal void MenuPresentationDiagnostic(string line) {lock(gate) {try {log?.Invoke(line);} catch { /* Diagnostics must not control input. */ }}}
    public void Dispose()
    {
        lock(gate) {
            if(stopped) return;
            fnSound?.Dispose();
            settings.Published-=Configure;CancelLeftRing();LeftButtonUp();Reset("stop");stopped=true;
            CloseKeyboard();
        }
    }
}
