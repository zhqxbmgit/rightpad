using System.Runtime.InteropServices;
using System.Text;
namespace Rightpad.Face.GameCheck;

// During the new-phone trial, no receiver snapshot or phone is required.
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
