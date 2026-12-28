using Rightpad.Face.Natural;

namespace Rightpad.Face.Imaging;

// Five deliberately different stress cases, not simulations of any camera's
// exposure decisions. No file input, worker process, device or model API.
internal sealed class PatternSource : IDisposable
{
    internal static readonly Exposure[] Order=[Exposure.PatternDark,Exposure.PatternShade,
        Exposure.PatternEven,Exposure.PatternBright,Exposure.PatternLoss];
    internal readonly byte[] Pixels=new byte[1920*1080*4], Ticket=new byte[TailEyeFeed.Bytes];
    internal readonly Optics Optics=new(true,true);
    private readonly double[] gray=new double[151*81],tile=new double[40*20];
    private readonly int[] noise=new int[511];
    private long number;
    private bool closed;
    internal long Number=>number;

    // Build the fixture receipt from real pixel arithmetic, using the same
    // inclusive crop, area reduction and residual definitions as natural.py.
    internal void Measure(int side,int x,int y,double width)
    {
        int rx=(int)Math.Round(width*.625),ry=(int)Math.Round(width*.33);
        int w=2*rx+1,h=2*ry+1;
        if(w*h>gray.Length || w<3 || h<3) throw new ArgumentOutOfRangeException();
        double sum=0,squares=0;
        Array.Clear(tile);
        Array.Clear(noise);
        try
        {
            for(int j=0;j<h;j++)
            for(int i=0;i<w;i++)
            {
                int p=((y+j-ry)*1920+x+i-rx)*4;
                double v=(114*Pixels[p]+587*Pixels[p+1]+299*Pixels[p+2])*.001;
                sum+=v;
                squares+=v*v;
                int k=j*w+i;
                gray[k]=v;
                if(i>0 && j>0) noise[(int)Math.Round(Math.Abs(v-gray[k-1]-gray[k-w]+gray[k-w-1]))]++;
                // Area average on a 40 by 20 grid as in the optical worker.
                for(int ty=j*20/h;ty<=((j+1)*20-1)/h;ty++)
                for(int tx=i*40/w;tx<=((i+1)*40-1)/w;tx++)
                {
                    int dx=Math.Min((i+1)*40,(tx+1)*w)-Math.Max(i*40,tx*w);
                    int dy=Math.Min((j+1)*20,(ty+1)*h)-Math.Max(j*20,ty*h);
                    tile[ty*40+tx]+=v*dx*dy/(w*h);
                }
            }
            double sharp=0;
            for(int j=1;j<19;j++)
            for(int i=1;i<39;i++)
            {
                int k=j*40+i;
                double d=tile[k+1]+tile[k-1]+tile[k+40]+tile[k-40]-4*tile[k];
                sharp+=d*d;
            }
            int Median(int rank)
            {
                for(int i=0;i<noise.Length;i++) if((rank-=noise[i])<0) return i;
                throw new InvalidOperationException();
            }
            int half=(w-1)*(h-1)/2;
            int index=7+7*side;
            void Put(int i,double v)=>BitConverter.TryWriteBytes(Optics.Buffer.AsSpan(8*i),v);
            double mean=sum/(w*h);
            Put(index,width);
            Put(index+3,mean);
            Put(index+4,Math.Sqrt(Math.Max(0,squares/(w*h)-mean*mean)));
            Put(index+6,Math.Sqrt(sharp/(38*18)));
            Put(21+side,(Median(half-1)+Median(half))*.25);
            BitConverter.TryWriteBytes(Ticket.AsSpan(16+8*side),x);
            BitConverter.TryWriteBytes(Ticket.AsSpan(20+8*side),y);
        }
        finally { Array.Clear(gray); Array.Clear(tile); Array.Clear(noise); }
    }

    private void Paint(int side,long ms,Exposure group)
    {
        int center=side==0 ? 1120 : 800;
        int width=120;
        double gain=group switch
        {
            Exposure.PatternDark=>.20, Exposure.PatternShade when side==1=>.38,
            Exposure.PatternBright=>1.75, _=>1
        };
        double variation=group==Exposure.PatternShade? .15 : .015;
        gain*=1+variation*Math.Sin(ms*.006);
        double lid=1-.93*Math.Max(0,1-Math.Abs(ms%3000-1720)/120d);
        double glance=5*Math.Sin(ms*.002);
        uint seed=unchecked((uint)(ms+219*side+237));
        for(int j=-66;j<66;j++)
        for(int i=-120;i<120;i++)
        {
            double u=(side==0?i:-i)/60d;
            double a=j+u*3;
            double arch=Math.Max(0,1-u*u);
            double top=-19*arch*lid, bottom=14*arch*lid;
            double iris=(i-glance)*(i-glance)+a*a;
            double b=102+15*arch,g=135+14*arch,r=164+16*arch;
            if(Math.Abs(u)<1 && a>top && a<bottom)
            {
                b=197;g=215;r=220;
                if(iris<286) { b=84;g=102;r=45; }
                if(iris<92 || iris is >248 and <286) { b=36;g=36;r=22; }
                if(Math.Pow(i-glance+5,2)+Math.Pow(a+5,2)<12) { b=244;g=252;r=255; }
            }
            if(Math.Abs(u)<1 && Math.Abs(a-bottom)<1.1) { b=59;g=74;r=107; }
            if(Math.Abs(u)<1.01 && Math.Abs(a-top)<2.2) { b=31;g=32;r=24; }
            if(Math.Abs(u)<.98 && Math.Abs(a-top-6+14*arch)<.9 && a<top-2) { b=82;g=105;r=134; }
            if(Math.Abs(u)<1.17 && Math.Abs(a+32+9*arch)<3.8) { b=40;g=49;r=63; }
            if(group==Exposure.PatternBright)
            {
                b=.48*b+66; g=.48*g+74; r=.48*r+83;
            }
            seed=unchecked(seed*1664525+1013904223);
            double jitter=((seed>>24)/255d-.5)*(group==Exposure.PatternDark?23:4);
            int offset=((j+540)*1920+center+i)*4;
            Pixels[offset]=(byte)Math.Clamp(b*gain+jitter,0,255);
            Pixels[offset+1]=(byte)Math.Clamp(g*gain+jitter,0,255);
            Pixels[offset+2]=(byte)Math.Clamp(r*gain+jitter,0,255);
            Pixels[offset+3]=255;
        }
        Measure(side,center,540,width);
    }

    internal Reading Make(Exposure group,int ms,long at,int missing=0)
    {
        ObjectDisposedException.ThrowIf(closed,this);
        BitConverter.TryWriteBytes(Ticket.AsSpan(),++number);
        BitConverter.TryWriteBytes(Ticket.AsSpan(8),at);
        for(int i=0;i<23;i++) BitConverter.TryWriteBytes(Optics.Buffer.AsSpan(8*i),-1d);
        for(int i=0;i<2;i++)
        {
            if((missing&(1<<i))!=0) Ticket.AsSpan(16+i*8,8).Fill(255);
            else Paint(i,ms,group);
        }
        return new(at,missing!=3,missing==3?[-100,-100,0,0,0]:[0,0,0,0,0]);
    }

    internal bool Send(ImagingRun run,Exposure group,int ms,long at,int missing=0)
    {
        var r=Make(group,ms,at,missing);
        return run.Receive(group,number,r.At,r.Found,r.Values,Optics.Buffer,Pixels,Ticket,at);
    }

    public void Dispose()
    {
        closed=true;
        Array.Clear(Pixels); Array.Clear(Ticket); Array.Clear(Optics.Buffer);
    }
}
