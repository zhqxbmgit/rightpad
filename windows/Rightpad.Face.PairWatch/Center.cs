using System.Diagnostics;
using System.Windows.Automation;
using System.Runtime.InteropServices;
using System.Globalization;

namespace Rightpad.Face.PairWatch;

// The only permitted press is the verified foreground exposure switch.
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

    internal nint Handle=>window;
    internal int ProcessId=>app.Id;
    private readonly ExposureTransition transition=new();

    // Require both numeric representations to agree when supplied. The r4
    // foreground trial verified these two fields in 39 consecutive readings.
    private static bool Matches(AutomationElement element,int expected,bool shutter)
    {
        if(!element.Current.IsEnabled) return false;
        bool present=false;
        if(element.TryGetCurrentPattern(RangeValuePattern.Pattern,out object range))
        {
            if(((RangeValuePattern)range).Current.Value!=expected) return false;
            present=true;
        }
        if(element.TryGetCurrentPattern(ValuePattern.Pattern,out object value))
        {
            if(!ExposureTransition.Numeric(((ValuePattern)value).Current.Value,expected,shutter)) return false;
            present=true;
        }
        return present;
    }

    private (bool Auto,AutomationElement Toggle) Read(bool restoring)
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
        _=(TogglePattern)switcher.GetCurrentPattern(TogglePattern.Pattern);
        bool auto=Checked(switcher);
        if(auto)
        {
            var face=One("pbAutoExposureMode").FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.NameProperty,"人脸")).Cast<AutomationElement>().Single();
            Need(Checked(face) && Value(One("dsbCompensation"))==0 &&
                One("lbISORangeLower").Current.Name=="100" && One("lbISORangeUpper").Current.Name=="6400");
        }
        else if(!restoring)
            Need(Matches(One("dsbShutter"),60,true) && Matches(One("sbISO"),6400,false));
        Need(Checked(switcher)==auto);
        return (auto,switcher);
    }

    public bool ReadAuto()=>Read(false).Auto;
    public void Change(bool auto)
    {
        var before=Read(auto);
        if(auto && before.Auto) return;
        Need(before.Auto!=auto);
        bool emergency=auto && Desktop.GetForegroundWindow()!=window;
        bool minimize=emergency && Desktop.IsIconic(window);
        try
        {
            if(emergency) Desktop.Bring(window,app.Id);
            else Desktop.RequireFront(window,app.Id);
            var current=Read(auto);
            if(auto && current.Auto) return;
            Need(current.Auto!=auto);
            transition.Apply(auto,()=>Desktop.Press(window,app.Id,current.Toggle,!auto),
                ()=>Desktop.GetForegroundWindow()==window && ReadAuto()==auto,()=>Thread.Sleep(90));
        }
        finally
        {
            if(minimize) Desktop.Minimize(window,app.Id);
        }
    }
}

// A delayed page may still expose the previous fields for a few polls.
// Never press a second time to compensate for a stale read or a timeout.
internal sealed class ExposureTransition
{
    private bool manualSent,restoreSent;
    internal static bool Numeric(string text,int expected,bool shutter)
    {
        string s=text.Trim();
        if(shutter && s.StartsWith("1/",StringComparison.Ordinal)) s=s[2..];
        return decimal.TryParse(s,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var v) && v==expected;
    }

    internal void Apply(bool auto,Action press,Func<bool> valid,Action delay)
    {
        if(auto ? !manualSent || restoreSent : manualSent || restoreSent)
            throw new InvalidOperationException("Repeated transition");
        if(auto) restoreSent=true;else manualSent=true;
        press();
        var watch=Stopwatch.StartNew();
        int stable=0;
        for(int i=0;i<12 && watch.ElapsedMilliseconds<3200;i++)
        {
            try
            {
                stable=valid()?stable+1:0;
                if(stable>=2) return;
            }
            catch(Exception ex) when(ex is InvalidOperationException or InvalidDataException or
                FormatException or COMException or ElementNotAvailableException) { stable=0; }
            delay();
        }
        throw new InvalidDataException("Exposure page unconfirmed");
    }
}
