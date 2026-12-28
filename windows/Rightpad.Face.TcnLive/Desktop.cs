using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Interop;
using System.Windows.Media;
using Rightpad.Face.Demonstration;
using System.Windows;
using Rightpad.Face.PersonalFit;
using Rightpad.Face.TcnTrial;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

internal static class Controller
{
    internal static long Us(long ticks)=>Time.Us(ticks);
    internal static void Require(bool ok,string step)
    {
        if(!ok) throw new InvalidDataException(step);
    }
}

internal static class Desktop
{
    [DllImport("user32.dll")]
    private static extern nint OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    private static extern bool GetUserObjectInformation(nint obj,int index,StringBuilder name,int bytes,out int used);
    [DllImport("user32.dll")]
    private static extern bool CloseDesktop(nint desktop);
    internal static bool Available()
    {
        // DESKTOP_READOBJECTS, UOI_NAME. No switching, activation or input.
        var handle=OpenInputDesktop(0,false,1);
        if(handle==0) return false;
        try {
            var name=new StringBuilder(64);
            return GetUserObjectInformation(handle,2,name,128,out _) &&
                string.Equals(name.ToString(),"Default",StringComparison.OrdinalIgnoreCase);
        }
        finally { CloseDesktop(handle); }
    }
}
