using System.Diagnostics;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Globalization;

namespace Rightpad.Face.PairWatch;

// No preview, simulated input, window activation, generic setters or slider writes.
// Only the named exposure toggle can be used, after an exact profile read.
internal interface ICenter
{
    bool ReadAuto();
    void Change(bool auto);
}

internal sealed class Center : ICenter
{
    private readonly Process app;
    private readonly nint window;
    private readonly string instance;
    private const string Binary=@"C:\Program Files\OBSBOT Center\bin\OBSBOT_Main.exe";

    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    private static extern uint CM_Locate_DevNodeW(out uint dev,string id,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    private static extern uint CM_Get_DevNode_Status(out uint status,out uint problem,uint dev,uint flags);

    internal Center()
    {
        instance=Environment.GetEnvironmentVariable("RIGHTPAD_TAIL_INSTANCE")??"";
        if(!System.Text.RegularExpressions.Regex.IsMatch(instance,@"\A[A-Za-z0-9&_%.-]+\z"))
            throw new InvalidOperationException();
        app=Process.GetProcessesByName("OBSBOT_Main").Single();
        window=app.MainWindowHandle;
        if(window==0 || app.MainModule?.FileName!=Binary || app.SessionId!=Process.GetCurrentProcess().SessionId ||
            FileVersionInfo.GetVersionInfo(Binary).FileVersion!="2.0.18") throw new InvalidOperationException();
    }

    private static void Need(bool ok)
    {
        if(!ok) throw new InvalidDataException("Cannot verify exposure controls");
    }

    private static bool Checked(AutomationElement element)
    {
        if(element.TryGetCurrentPattern(TogglePattern.Pattern,out object t))
            return ((TogglePattern)t).Current.ToggleState switch
            {
                ToggleState.On=>true, ToggleState.Off=>false,_=>throw new InvalidOperationException()
            };
        return ((SelectionItemPattern)element.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected;
    }

    private static double Value(AutomationElement element)
    {
        if(element.TryGetCurrentPattern(RangeValuePattern.Pattern,out object r))
            return ((RangeValuePattern)r).Current.Value;
        return double.Parse(((ValuePattern)element.GetCurrentPattern(ValuePattern.Pattern)).Current.Value,
            CultureInfo.InvariantCulture);
    }

    private bool restoreSent;

    private static double? Field(AutomationElement[] controls,string id,bool shutter)
    {
        try
        {
            var matches=controls.Where(c=>c.Current.AutomationId.Split('.').Last()==id).ToArray();
            var enabled=matches.Where(c=>c.Current.IsEnabled).ToArray();
            if(enabled.Length!=1)
            {
                Diagnostics.Note($"{id} count={matches.Length} enabled={enabled.Length}");
                if(matches.Length==0)
                {
                    foreach(var other in controls.Select(c=>c.Current.AutomationId.Split('.').Last()).Distinct())
                        if(System.Text.RegularExpressions.Regex.IsMatch(other,@"\A[a-zA-Z]{0,8}(?:Shutter|ISO)[a-zA-Z0-9_]{0,15}\z"))
                            Diagnostics.Note("relatedControl="+other);
                }
                return null;
            }
            var element=enabled[0];
            var numbers=new List<double>();
            void Collect(string kind,double? value)
            {
                string label=value?.ToString("G12",CultureInfo.InvariantCulture)??"unreadable";
                Diagnostics.Note($"{id} {kind}={label}");
                if(value.HasValue) numbers.Add(value.Value);
            }
            if(element.TryGetCurrentPattern(RangeValuePattern.Pattern,out object range))
                Collect("range",((RangeValuePattern)range).Current.Value);
            if(element.TryGetCurrentPattern(ValuePattern.Pattern,out object text))
                Collect("value",Diagnostics.Number(((ValuePattern)text).Current.Value,shutter));
            if(numbers.Count==0)
            {
                var edits=element.FindAll(TreeScope.Descendants,
                    new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
                if(edits.Count==1 && edits[0].TryGetCurrentPattern(ValuePattern.Pattern,out object edit))
                    Collect("edit",Diagnostics.Number(((ValuePattern)edit).Current.Value,shutter));
                if(numbers.Count==0) Collect("name",Diagnostics.Number(element.Current.Name,shutter));
            }
            return numbers.Distinct().Count()==1?numbers[0]:null;
        }
        catch(Exception ex) when(ex is ElementNotAvailableException or COMException or InvalidOperationException)
        {
            Diagnostics.Note(id+" transient="+ex.GetType().Name);
            return null;
        }
    }

    private (bool Auto,TogglePattern Toggle,bool Ready) Read(bool restoring)
    {
        app.Refresh();
        Need(!app.HasExited && app.MainWindowHandle==window &&
             CM_Locate_DevNodeW(out uint dev,@"USB\VID_3564&PID_FEFD&MI_00\"+instance,0)==0 &&
             CM_Get_DevNode_Status(out uint flags,out uint problem,dev,0)==0 && problem==0 && (flags&8)!=0);
        var root=AutomationElement.FromHandle(window);
        Need(root.Current.ProcessId==app.Id && root.Current.AutomationId=="WindowBasic");
        var controls=root.FindAll(TreeScope.Descendants,Condition.TrueCondition).Cast<AutomationElement>().ToArray();
        AutomationElement One(string name)=>controls.Single(c=>c.Current.AutomationId.Split('.').Last()==name);
        Need(Checked(One("pbSelect0")) && Enumerable.Range(1,3).All(i=>!One("pbSelect"+i).Current.IsEnabled));
        Need(Checked(One("pbDevImage")));
        if(!restoring) Need(!Checked(One("pbVideoPreview")));
        var switcher=One("pbAutoExposure");
        Need(switcher.Current.IsEnabled);
        var toggle=(TogglePattern)switcher.GetCurrentPattern(TogglePattern.Pattern);
        bool auto=Checked(switcher);
        Diagnostics.Note($"auto={auto} restoring={restoring}");
        bool ready=true;
        if(auto)
        {
            var face=One("pbAutoExposureMode").FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.NameProperty,"人脸")).Cast<AutomationElement>().Single();
            Need(Checked(face) && Value(One("dsbCompensation"))==0 &&
                One("lbISORangeLower").Current.Name=="100" && One("lbISORangeUpper").Current.Name=="6400");
            Diagnostics.Note("verified face EV=0 ISO=100..6400");
        }
        else if(!restoring)
        {
            double? speed=Field(controls,"dsbShutter",true);
            double? iso=Field(controls,"sbISO",false);
            ready=Diagnostics.Ready(speed,iso) && !Checked(switcher);
            Diagnostics.Note($"manualFieldsConfirmed={ready}");
        }
        return (auto,toggle,ready);
    }

    public bool ReadAuto()=>Read(false).Auto;

    internal (bool Auto,bool Ready) Sample()
    {
        var current=Read(false);
        return (current.Auto,current.Ready);
    }

    // A foreground comparison can only be started by the operator's click.
    // The independent deadline can request auto once, never manual.
    public void Change(bool auto)
    {
        Need(auto);
        if(restoreSent) return;
        var state=Read(true);
        if(state.Auto) return;
        restoreSent=true;
        Diagnostics.Note("emergency request on");
        state.Toggle.Toggle();
    }
}
