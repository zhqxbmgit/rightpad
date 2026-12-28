using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rightpad.Face.Camera;

// Clockwise relative to the original camera stream. No zoom, no mirror.
// Sample at pixel centers, filling out-of-frame corners with opaque black.
internal sealed class VideoRotation
{
    // Tiny 3 mounting as seen in the 2026-12-16 near preview, relative to raw.
    internal const int NearClockwise=36;
    private readonly int width,height;
    private readonly byte[] rotated;
    private readonly ParallelOptions options=new() { MaxDegreeOfParallelism=2 };
    internal VideoRotation(int w,int h)
    {
        if(w<2 || h<2 || w>1920 || h>1080) throw new ArgumentOutOfRangeException();
        (width,height)=(w,h);
        rotated=new byte[w*h*4];
    }

    internal static int Normalize(int degrees) => ((degrees%360+540)%360)-180;
    internal void Clear()=>Array.Clear(rotated);

    private static uint Blend(uint a,uint b,uint t)
    {
        const uint mask=0x00ff00ff;
        uint rb=((a&mask)*(256-t)+(b&mask)*t+0x00800080)>>8;
        uint g=((a&0xff00)*(256-t)+(b&0xff00)*t+0x8000)>>8;
        return (rb&mask)|(g&0xff00)|0xff000000;
    }

    internal byte[] Apply(byte[] source,int degrees)
    {
        if(source.Length!=rotated.Length || ReferenceEquals(source,rotated)) throw new InvalidDataException("rotation buffer");
        int angle=Normalize(degrees);
        if(angle==0) return source;
        if(angle==-180)
        {
            source.CopyTo(rotated,0);
            Frames.Rotate180(rotated);
            return rotated;
        }
        var (sin,cos)=Math.SinCos(angle*Math.PI/180);
        const int unit=1<<16;
        int dx=(int)Math.Round(unit*cos),dy=(int)Math.Round(-unit*sin);
        int cx=width-1,cy=height-1;
        Parallel.For(0,height,options,y=>
        {
            var src=MemoryMarshal.Cast<byte,uint>(source.AsSpan());
            var dst=MemoryMarshal.Cast<byte,uint>(rotated.AsSpan());
            int u=(cx*(unit-dx)-(2*y-cy)*dy)/2;
            int v=(cy*unit+(2*y-cy)*dx-cx*dy)/2;
            for(int i=y*width,end=i+width;i<end;i++,u+=dx,v+=dy)
            {
                if((uint)u>cx*unit || (uint)v>cy*unit) { dst[i]=0xff000000; continue; }
                int x0=u>>16,y0=v>>16;
                int p=y0*width+x0,q=y0==cy?p:p+width,right=x0==cx?0:1;
                uint t=(uint)(u>>8)&255;
                dst[i]=Blend(Blend(src[p],src[p+right],t),Blend(src[q],src[q+right],t),(uint)(v>>8)&255);
            }
        });
        return rotated;
    }

    internal static void Check()
    {
        static void Require(bool ok) { if(!ok) throw new InvalidDataException("rotation check"); }
        Require(Normalize(185)==-175 && Normalize(-181)==179 && Normalize(360)==0);
        foreach(int h in new[]{720,1080})
        {
            int w=h*16/9;
            var rot=new VideoRotation(w,h);
            var src=new byte[w*h*4];
            var pixels=MemoryMarshal.Cast<byte,uint>(src.AsSpan());
            pixels.Fill(0xff203040);
            for(int y=h/2-3;y<=h/2+3;y++)
                pixels.Slice(y*w+w/2+97,7).Fill(0xffa27037);
            Require(ReferenceEquals(src,rot.Apply(src,0)));
            foreach(int d in new[]{-180,-125,-90,-35,-1,1,30,35,NearClockwise,40,90,155})
            {
                var target=MemoryMarshal.Cast<byte,uint>(rot.Apply(src,d).AsSpan());
                int x=(int)Math.Round(w/2d-.5+100.5*Math.Cos(d*Math.PI/180)-.5*Math.Sin(d*Math.PI/180));
                int y=(int)Math.Round(h/2d-.5+100.5*Math.Sin(d*Math.PI/180)+.5*Math.Cos(d*Math.PI/180));
                Require(target[y*w+x]==0xffa27037 && target[h/2*w+w/2]==0xff203040);
                if(d!=-180) Require(target[0]==0xff000000);
            }
            Require(pixels[0]==0xff203040 && pixels[h/2*w+w/2+100]==0xffa27037);
            var t=Stopwatch.StartNew();
            for(int i=0;i<12;i++) rot.Apply(src,NearClockwise);
            Console.WriteLine($"PASS rotation {w}x{h} center, direction, identity, no mirror, meanMs={t.Elapsed.TotalMilliseconds/12:F2}");
            rot.Clear();
        }
    }
}
