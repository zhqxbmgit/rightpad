// Separate Framework-only fixture using the existing native map generator.
// It has no device/controller reference or capture entry point.
using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using Rightpad.Face.ExposureCheck;
using Rightpad.Face.ExposureStudy;
namespace System.Runtime.CompilerServices { internal static class IsExternalInit {} }

internal static class NativeChecks
{
    [DllImport("NativeMaps.dll", ExactSpelling=true, PreserveSig=false)]
    [return: MarshalAs(UnmanagedType.IInspectable)]
    private static extern object MakeView(int sample);

    [MTAThread]
    private static int Main(string[] args)
    {
        if(args.Length!=1 || args[0]!="--fixture") return 64;
        try
        {
            var probe=new FrameProbe();
            for(int n=1;n<=12;n++)
            {
                var map=(IReadOnlyDictionary<Guid,object>)MakeView(n);
                int reads=0;
                var r=probe.Read(()=>{reads++;return map;});
                var expected=ExposureReader.ReadMetadata((IReadOnlyDictionary<Guid,object>)MakeView(n));
                var root=n switch {3 or 11=>CaptureState.Missing,5=>CaptureState.WrongType,_=>CaptureState.Available};
                FieldState field(bool time)=>n switch
                {
                    3 or 5 or 11=>FieldState.Blocked,
                    4=>FieldState.Missing,
                    6=>FieldState.WrongType,
                    7=>FieldState.Invalid,
                    8 when !time=>FieldState.Missing,
                    9 when time=>FieldState.Missing,
                    _=>time && n!=2?FieldState.UInt64:FieldState.UInt32
                };
                if(reads!=1 || r.Frame!=expected || r.Capture!=root || r.Time!=field(true) || r.Iso!=field(false))
                    throw new InvalidOperationException("native map "+n);
                Console.WriteLine("FIXTURE "+n+" "+r.Capture+" "+r.Time+" "+r.Iso);
            }
            Console.WriteLine("PASS 12 synthetic WinRT maps, same fields as original reader");
            return 0;
        }
        catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
