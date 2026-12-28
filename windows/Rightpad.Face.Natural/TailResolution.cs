using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Rightpad.Face.Natural;

// Same model raster and eye location convention for both inputs. Native
// measurements read only the current, unrotated BGRA source in this process.
internal sealed class TailResolution(int scale)
{
    internal int Scale { get; }=scale is 1 or 2 ? scale : throw new ArgumentOutOfRangeException();
    private const int W=192,H=128;
    private readonly Histogram[] bins=Enumerable.Range(0,12).Select(_=>new Histogram()).ToArray();
    private readonly float[] tile=new float[W*H];

    internal static void Reduce(ReadOnlyMemory<byte> source,byte[] destination)
    {
        if(source.Length!=3840*2160*4 || destination.Length!=1920*1080*4)
            throw new InvalidDataException("resolution buffers");
        // Average four BGRA pixels, preserving channel boundaries, before rotation.
        Parallel.For(0,1080,new ParallelOptions { MaxDegreeOfParallelism=2 },y=>
        {
            var s=MemoryMarshal.Cast<byte,uint>(source.Span);
            var d=MemoryMarshal.Cast<byte,uint>(destination.AsSpan());
            const uint m=0xff00ff;
            for(int i=y*1920,end=i+1920,p=y*7680;i<end;i++,p+=2)
            {
                uint a=s[p],b=s[p+1],c=s[p+3840],e=s[p+3841];
                uint rb=((a&m)+(b&m)+(c&m)+(e&m)+0x20002)>>2;
                uint g=((a&0xff00)+(b&0xff00)+(c&0xff00)+(e&0xff00)+0x200)>>2;
                d[i]=0xff000000|(rb&m)|(g&0xff00);
            }
        });
    }

    private static double Edge(float[] t)
    {
        double sum=0;
        for(int y=1;y<H-1;y++)
            for(int i=y*W+1,end=(y+1)*W-1;i<end;i++)
            {
                double lap=t[i-1]+t[i+1]+t[i-W]+t[i+W]-4*t[i];
                sum+=lap*lap;
            }
        return Math.Sqrt(sum/((W-2)*(H-2)));
    }

    // Sensor-axis rectangle about the eye center. No second resampling or
    // black rotation corners. Compare equal fields on a 192x128 grid.
    private static (int X,int Y) Original(int x,int y,int angle)
    {
        var (sin,cos)=Math.SinCos(angle*Math.PI/180);
        double a=x-959.5,b=y-539.5;
        return ((int)Math.Round(959.5+cos*a+sin*b),(int)Math.Round(539.5-sin*a+cos*b));
    }
    private static float Luma(ReadOnlySpan<byte> data,int p)=>
        (.114f*data[p]+.587f*data[p+1]+.299f*data[p+2]);

    private (double Luma,double Contrast,double Edge,double Lost) Measure(ReadOnlySpan<byte> raw,int cx,int cy)
    {
        int stride=1920*Scale*4;
        double sum=0,squares=0,residual=0;
        for(int y=0;y<H;y++)
        {
            int p=((cy-H/2+y)*stride+(cx-W/2)*4)*Scale;
            for(int x=0;x<W;x++,p+=4*Scale)
            {
                float v=Luma(raw,p);
                if(Scale==2)
                {
                    float a=v,b=Luma(raw,p+4),c=Luma(raw,p+stride),d=Luma(raw,p+stride+4);
                    v=(a+b+c+d)*.25f;
                    residual+=((a-v)*(a-v)+(b-v)*(b-v)+(c-v)*(c-v)+(d-v)*(d-v))*.25;
                }
                tile[y*W+x]=v;
                sum+=v;
                squares+=v*v;
            }
        }
        var mean=sum/tile.Length;
        var edge=Edge(tile);
        Array.Clear(tile);
        return (mean,Math.Sqrt(Math.Max(0,squares/tile.Length-mean*mean)),edge,Math.Sqrt(residual/tile.Length));
    }

    internal void Inspect(long number,Reading reading,int angle,ReadOnlySpan<byte> raw,byte[] centers,Optics optics,
        TailPixels? pixels=null,bool validationOnly=false)
    {
        if((pixels!=null && (Scale!=2 || validationOnly)) || raw.Length!=1920*1080*4*Scale*Scale || centers.Length!=TailEyeFeed.Bytes ||
           BitConverter.ToInt64(centers)!=number || BitConverter.ToInt64(centers,8)!=reading.At)
            throw new InvalidDataException("resolution ticket");
        for(int side=0;side<2;side++)
        {
            int x=BitConverter.ToInt32(centers,16+side*8),y=BitConverter.ToInt32(centers,20+side*8);
            double Get(int index)=>BitConverter.ToDouble(optics.Buffer,(7+side*7+index)*8);
            if(x==-1 && y==-1 && Get(3)==-1) continue;
            if(!reading.Found || x is <0 or >=1920 || y is <0 or >=1080 ||
               !(Get(0)>=4 && Get(3)>=0)) throw new InvalidDataException("resolution location");
            if(validationOnly) continue;
            var (cx,cy)=Original(x,y,angle);
            if(cx<W/2 || cy<H/2 || cx>1920-W/2 || cy>1080-H/2 || Get(0)>W ||
                Stopwatch.GetElapsedTime(reading.At).TotalMilliseconds>=250) continue;
            var m=Measure(raw,cx,cy);
            int k=side*6;
            bins[k].Add(Get(0)*Scale);
            bins[k+1].Add(m.Luma);
            bins[k+2].Add(m.Contrast);
            bins[k+3].Add(m.Edge);
            if(m.Contrast>=1) bins[k+4].Add(100*m.Edge/m.Contrast);
            if(Scale==2) bins[k+5].Add(m.Lost);
        }
        pixels?.Record(reading,angle,raw,centers,optics);
    }

    internal string Report()
    {
        string[] labels=["WidthProjectedPx","Luma","Contrast","Edge192","EdgePerContrast100","Within2x2Rms"];
        var lines=new List<string> { $"RESOLUTION sourceHeight={1080*Scale} modelHeight=1080 rawPatch={W*Scale}x{H*Scale}" };
        for(int i=0;i<bins.Length;i++)
            if(i%6!=5 || Scale==2) lines.Add(bins[i].SummaryText((i<6 ? "nativeLeft" : "nativeRight")+labels[i%6]));
        return string.Join(Environment.NewLine,lines)+Environment.NewLine;
    }

    internal static void Check()
    {
        static void Require(bool valid) { if(!valid) throw new InvalidDataException("resolution fixture"); }
        var full=new byte[3840*2160*4];
        var hd=new byte[1920*1080*4];
        var a=new TailResolution(1);
        var b=new TailResolution(2);
        Require(Original(360,200,0)==(360,200) && Original(1100,440,-180)==(819,639) &&
            Original(1060,540,-22)==(1052,578));
        for(int y=0;y<2160;y++)
            for(int x=0;x<3840;x+=2)
            {
                int i=(y*3840+x)*4;
                full[i]=(byte)(x<1920 ? 200 : 0);
                full[i+1]=(byte)(y<1080 ? 90 : 0);
                full[i+6]=240;
            }
        Reduce(full,hd);
        Require(hd[0]==100 && hd[1]==45 && hd[2]==120 && hd[3]==255 && hd[^4]==0 && hd[^3]==0 && hd[^2]==120);
        var m=a.Measure(hd,960,540);
        var n=b.Measure(full,960,540);
        Require(m.Edge>0 && Math.Abs(m.Edge-n.Edge)<.01 && Math.Abs(m.Luma-n.Luma)<.01 &&
            n.Lost>0 && b.Measure(full,400,400).Edge<.001);
        var ticket=new byte[32];
        long at=Stopwatch.GetTimestamp();
        BitConverter.TryWriteBytes(ticket.AsSpan(),1L);
        BitConverter.TryWriteBytes(ticket.AsSpan(8),at);
        var optical=new Optics(true,true);
        for(int side=0;side<2;side++)
        {
            BitConverter.TryWriteBytes(ticket.AsSpan(16+8*side),1100-300*side);
            BitConverter.TryWriteBytes(ticket.AsSpan(20+8*side),540);
            BitConverter.TryWriteBytes(optical.Buffer.AsSpan((7+side*7)*8),120d+10*side);
        }
        var r=new Reading(at,true,[10,20,0,0,0]);
        b.Inspect(1,r,-22,full,ticket,optical);
        Require(b.bins[0].UpperQuartile==240 && b.bins[6].UpperQuartile==260);
        bool rejected=false;
        try { b.Inspect(2,r,-22,full,ticket,optical); } catch(InvalidDataException) { rejected=true; }
        Require(rejected && !b.tile.Any(x=>x!=0));
        Console.WriteLine("PASS resolution native patch, rotation, 2x2 reduction, matched edge, frame rejection");
    }
}
