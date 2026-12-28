using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using Rightpad.Face.Binocular;
using Rightpad.Face.Demonstration;

namespace Rightpad.Face.LoadStudy;

// Isolated, fixed geometry. One processing thread. Preserve both stages of
// rounding in VideoRotation.Blend, including the two extreme image edges.
internal sealed class PixelKernel
{
    private const int Width=1920,Height=1080,Unit=65536;
    private readonly byte[] result=new byte[FrameBridge.Reduced];
    private readonly int dx,dy;
    internal PixelKernel()
    {
        if(!Avx2.IsSupported) throw new PlatformNotSupportedException();
        var (sin,cos)=Math.SinCos(EyeCrop.Angle*Math.PI/180);
        dx=(int)Math.Round(Unit*cos);
        dy=(int)Math.Round(-Unit*sin);
    }
    internal void Clear()=>Array.Clear(result);
    internal bool Empty=>result.AsSpan().IndexOfAnyExcept((byte)0)<0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<uint> Sum(Vector256<uint> a,Vector256<uint> b,
        Vector256<uint> c,Vector256<uint> d,uint mask)
    {
        var m=Vector256.Create(mask);
        return (a&m)+(b&m)+(c&m)+(d&m);
    }
    internal static void Reduce(ReadOnlySpan<byte> input,Span<byte> output)
    {
        if (input.Length!=EyeCrop.Bytes || output.Length!=FrameBridge.Reduced || input.Overlaps(output))
            throw new InvalidDataException("UHD geometry");
        ref uint src=ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte,uint>(input));
        ref uint dst=ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte,uint>(output));
        for (int y=0;y<Height;y++)
        for (int i=y*Width,limit=i+Width,j=y*Width*4;i<limit;i+=8,j+=16)
        {
            var a=Vector256.LoadUnsafe(ref src,(nuint)j).AsSingle();
            var b=Vector256.LoadUnsafe(ref src,(nuint)(j+8)).AsSingle();
            var c=Vector256.LoadUnsafe(ref src,(nuint)(j+Width*2)).AsSingle();
            var d=Vector256.LoadUnsafe(ref src,(nuint)(j+Width*2+8)).AsSingle();
            var tl=Avx.Shuffle(a,b,0x88).AsUInt32();
            var tr=Avx.Shuffle(a,b,0xdd).AsUInt32();
            var bl=Avx.Shuffle(c,d,0x88).AsUInt32();
            var br=Avx.Shuffle(c,d,0xdd).AsUInt32();
            var rb=(Sum(tl,tr,bl,br,0xff00ff)+Vector256.Create(0x20002u))>>2;
            var g=(Sum(tl,tr,bl,br,0xff00)+Vector256.Create(0x200u))>>2;
            var color=((rb&Vector256.Create(255u))<<16)|((rb>>16)&Vector256.Create(255u))|
                (g&Vector256.Create(0xff00u))|Vector256.Create(0xff000000u);
            Avx2.Permute4x64(color.AsUInt64(),0xd8).AsUInt32().StoreUnsafe(ref dst,(nuint)i);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<uint> Mix(Vector256<uint> a,Vector256<uint> b,Vector256<uint> t)
    {
        var rbMask=Vector256.Create(0x00ff00ffu);
        var gMask=Vector256.Create(0xff00u);
        var s=Vector256.Create(256u)-t;
        var rb=((a&rbMask)*s+(b&rbMask)*t+Vector256.Create(0x800080u))>>8;
        var g=((a&gMask)*s+(b&gMask)*t+Vector256.Create(0x8000u))>>8;
        return (rb&rbMask)|(g&gMask);
    }

    internal unsafe byte[] Rotate(byte[] reduced)
    {
        if(reduced.Length!=result.Length || ReferenceEquals(reduced,result))
            throw new InvalidDataException("Rotation geometry");
        const int cx=Width-1,cy=Height-1;
        var lanes=Vector256.Create(0,1,2,3,4,5,6,7);
        var xs=lanes*dx;
        var ys=lanes*dy;
        var alpha=Vector256.Create(0xff000000u);
        fixed(byte* bytes=reduced)
        fixed(byte* target=result)
        {
            var src=(uint*)bytes;
            var dst=(uint*)target;
            for(int y=0;y<Height;y++)
            {
                var u=xs+Vector256.Create((cx*(Unit-dx)-(2*y-cy)*dy)/2);
                var v=ys+Vector256.Create((cy*Unit+(2*y-cy)*dx-cx*dy)/2);
                for(int i=y*Width,limit=i+Width;i<limit;i+=8,u+=Vector256.Create(dx*8),v+=Vector256.Create(dy*8))
                {
                    var ok=Vector256.LessThanOrEqual(u.AsUInt32(),Vector256.Create((uint)(cx*Unit))) &
                           Vector256.LessThanOrEqual(v.AsUInt32(),Vector256.Create((uint)(cy*Unit)));
                    if(ok==Vector256<uint>.Zero) { alpha.Store(dst+i); continue; }
                    // Invalid lanes point at (0,0), and are blanked after the
                    // blend. Every 2x2 gather is in bounds, even at an edge.
                    var sx=u.AsUInt32()&ok;
                    var sy=v.AsUInt32()&ok;
                    var x=Vector256.Min(sx>>16,Vector256.Create((uint)(cx-1)));
                    var row=Vector256.Min(sy>>16,Vector256.Create((uint)(cy-1)));
                    var offset=(row*Width+x).AsInt32();
                    var tx=(sx>>8)-(x<<8);
                    var ty=(sy>>8)-(row<<8);
                    var upper=Mix(Avx2.GatherVector256(src,offset,4),Avx2.GatherVector256(src+1,offset,4),tx);
                    var lower=Mix(Avx2.GatherVector256(src+Width,offset,4),Avx2.GatherVector256(src+Width+1,offset,4),tx);
                    ((Mix(upper,lower,ty)&ok)|alpha).Store(dst+i);
                }
            }
        }
        return result;
    }
}
