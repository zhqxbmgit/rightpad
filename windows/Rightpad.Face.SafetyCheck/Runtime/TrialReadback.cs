using System.Windows;
using System.Windows.Controls;
using Rightpad.Receiver;

namespace Rightpad.Face.Output;

internal partial class TrialPanel : UserControl
{
    internal TrialPanel(string letter, string status, string detail)
    {
        InitializeComponent();
        Letter.Text=letter;
        ShowState(status,detail);
    }
    internal void ShowState(string status,string detail)
    {
        Status.Text=status;
        Detail.Text=detail;
    }
}

// One dedicated window and one local trial. Device returns cannot synthesize
// an acknowledgment. Only the window path can supply the two receipts.
internal sealed class TrialReadback
{
    private readonly TrialTarget expected;
    private readonly string letter;
    private readonly Func<int,short?> read;
    private readonly object gate = new();
    private TrialTarget target;
    private int count, scan, downAt, upAt;
    private bool invalid, issued, releasing, bound;
    private static readonly int[] modifiers = [0xA0,0xA1,0xA2,0xA3,0xA4,0xA5,0x5B,0x5C];
    internal TrialReadback(TrialTarget target,string letter,Func<int,short?> read)
    {
        if (letter is not [>= 'A' and <= 'Z']) throw new ArgumentException("Trial letter");
        expected = this.target = target;
        this.letter = letter;
        this.read = read;
    }
    internal bool Issued { get { lock(gate) return issued; } }
    internal bool Bind(TrialTarget fixedTarget,ModeKey key)
    {
        lock(gate)
        {
            if (bound || fixedTarget!=expected || key.Id!=letter || key.VirtualKey!=letter[0] ||
                key.ScanCode!=0 || key.Kind!=ModeBindingKind.Keyboard) return false;
            return bound=true;
        }
    }
    internal static bool ModifiersUp(Func<int,short?> state)
    {
        foreach (var vk in modifiers)
            if (state(vk) is not >= 0) return false;
        return true;
    }
    private bool Clear(bool includeLetter)
    {
        try { return ModifiersUp(read) && (!includeLetter || read(letter[0]) is >= 0); }
        catch { return false; }
    }
    internal TrialTarget Observe()
    {
        bool clear=Clear(false);
        bool before=!Issued;
        bool idle=true;
        if (before)
        {
            try { idle=read(letter[0]) is >= 0; }
            catch { idle=false; }
        }
        lock(gate)
        {
            if (!clear || !issued && !idle) Reject();
            return target;
        }
    }
    private void Reject()
    {
        invalid=true;
        target=target with { ModifiersClear=false };
    }
    internal void Cancel() { lock(gate) Reject(); }
    internal void Update(TrialTarget next)
    {
        lock (gate)
        {
            // Re-activating the window does not undo a safety interruption.
            if (target.Check(expected) != FaceStopReason.None) return;
            target = next;
            if (target.Check(expected) != FaceStopReason.None) invalid = true;
        }
    }
    // Called immediately before the receiver enters Set. An UP must not
    // depend on focus, modifier state, or a working window message loop.
    internal bool BeforeWrite(bool down)
    {
        if (!down)
        {
            lock(gate)
            {
                if (!releasing) upAt=Environment.TickCount;
                releasing=true;
            }
            return true;
        }
        if (!Clear(true)) { lock(gate) Reject(); return false; }
        lock(gate)
        {
            if (!bound || invalid || issued || releasing) return false;
            downAt=Environment.TickCount;
            issued=true;
            return true;
        }
    }

    internal const int Down=0x100, Up=0x101, SysDown=0x104, SysUp=0x105;
    internal void Message(nint hwnd,int msg,nint vk,nint data,int queued,Func<int,short?> queueState)
    {
        if (hwnd!=expected.Window || msg is not (Down or Up or SysDown or SysUp)) return;
        bool down=msg==Down;
        uint bits=unchecked((uint)data);
        int code=(int)(bits>>16)&255;
        // Read only the approved letter and the eight modifiers. The queue's
        // own state must agree with this edge even if both messages arrive late.
        bool clear;
        try
        {
            clear=vk==letter[0] && ModifiersUp(queueState) &&
                queueState(letter[0]) is short keyState && (keyState<0)==down && Clear(false);
        }
        catch { clear=false; }
        lock(gate)
        {
            // Repeat count 1, regular key, no ALT context, matching scan,
            // previous-state and transition bits. Compare wrap-safe tick times.
            if (invalid || !issued || !clear || msg is SysDown or SysUp || vk!=letter[0] ||
                code==0 || (bits & 0xFF00FFFFu)!=(down ? 1u : 0xC0000001u) ||
                (down ? count!=0 : count!=1 || !releasing || scan!=code) ||
                unchecked((uint)(queued-(down ? downAt : upAt)))>100 ||
                unchecked((uint)(Environment.TickCount-queued))>100)
            {
                Reject();
                return;
            }
            count++;
            scan=code;
        }
    }

    internal bool Released()
    {
        lock(gate) if (invalid || count!=2 || !releasing) return false;
        if (!Clear(true)) { lock(gate) Reject(); return false; }
        lock(gate) return !invalid;
    }

    internal bool Confirm(FirstTap trial, ProtectedOutput output)
    {
        return trial.Window==this && output.Confirmed(trial) && Released() &&
            trial.TargetStatus()==FaceStopReason.None;
    }

    internal TrialPanel Panel(bool confirmed)
    {
        string state;
        lock (gate) state = invalid ? "已停止，结果未确认" : count switch
        {
            0 => "等待一次新动作",
            1 => "收到按下，等待松开",
            _ => confirmed ? "已收到一次按下和松开" : "已停止，结果未确认"
        };
        return new(letter,state,"离开窗口即停止，不发送真实按键。");
    }
}
