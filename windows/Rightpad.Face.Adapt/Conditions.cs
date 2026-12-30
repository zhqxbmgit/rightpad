using static Rightpad.Face.Binocular.EyeCrop;

namespace Rightpad.Face.Adapt;

// Synthetic challenges to existing gray data only. Nothing here is installed
// upstream of recognition. Each condition is fixed across every frame and cue.
internal sealed record Condition(string Name, int X=0, int Y=0, double Angle=0, double Scale=1,
    int Side=-1, double GainL=1, double GainR=1, int LevelL=0, int LevelR=0,
    double Horizontal=0, double Vertical=0, double Band=0, int Blur=0, bool Opposite=false)
{
    internal static readonly Condition[] Plan = [
        new("original"),
        new("dim",GainL:.5,GainR:.5), new("dimL",GainL:.5), new("dimR",GainR:.5),
        new("equal",LevelL:96,LevelR:96), new("lowL",LevelL:64,LevelR:128),
        new("lowR",LevelL:128,LevelR:64), new("bright",GainL:1.5,GainR:1.5),
        new("horizontal-20",Horizontal:-.2), new("horizontal+20",Horizontal:.2),
        new("horizontal-40",Horizontal:-.4), new("horizontal+40",Horizontal:.4),
        new("vertical-20",Vertical:-.2), new("vertical+20",Vertical:.2),
        new("vertical-40",Vertical:-.4), new("vertical+40",Vertical:.4),
        new("shade25",Band:-.25), new("shade50",Band:-.5),
        new("shadeL",Side:0,Band:-.5), new("shadeR",Side:1,Band:-.5),
        new("glare15",Band:.15), new("glare30",Band:.30),
        new("blur3",Blur:1), new("blur7",Blur:3),
        new("x-4",X:-4), new("x+4",X:4), new("x-8",X:-8), new("x+8",X:8),
        new("y-2",Y:-2), new("y+2",Y:2), new("y-4",Y:-4), new("y+4",Y:4),
        new("y-8",Y:-8), new("y+8",Y:8),
        new("yL-4",Y:-4,Side:0), new("yL+4",Y:4,Side:0),
        new("yR-4",Y:-4,Side:1), new("yR+4",Y:4,Side:1),
        new("diag-",X:-2,Y:-1), new("diag+",X:2,Y:1),
        new("angle-5",Angle:-5), new("angle+5",Angle:5),
        new("angle-10",Angle:-10), new("angle+10",Angle:10),
        new("small",Scale:.9), new("large",Scale:1.1),
        new("sizeLR",Scale:.9,Opposite:true), new("sizeRL",Scale:1.1,Opposite:true),
        new("mix-",Y:-2,Vertical:-.2), new("mix+",Y:2,Vertical:.2),
        new("mixStrong-",Y:-4,Vertical:-.4), new("mixStrong+",Y:4,Vertical:.4)
    ];
}

internal sealed class Challenge
{
    private readonly record struct Mapping(int Index,double Fx,double Fy,double Gain,double Bias);
    private readonly Mapping[] map = new Mapping[Pair];
    internal Condition Test { get; }

    internal Challenge(Condition test)
    {
        Test = test;
        var (s,c) = Math.SinCos(test.Angle*Math.PI/180);
        for (int e=0;e<2;e++)
        for (int j=0;j<Size;j++)
        {
            int i=e*Size+j;
            if (test.Side!=-1 && test.Side!=e)
            {
                map[i]=new(j,0,0,1,0);
                continue;
            }
            double x=j%Width-63.5, y=j/Width-31.5;
            // Inverse mapping. Positive X and Y move the content right/down.
            // The edge is replicated inside this eye only, never across eyes.
            double scale = test.Opposite && e==1 ? 2-test.Scale : test.Scale;
            double u=Math.Clamp(63.5+(c*(x-test.X)+s*(y-test.Y))/scale,0,Width-1);
            double v=Math.Clamp(31.5+(c*(y-test.Y)-s*(x-test.X))/scale,0,Height-1);
            double band=test.Band*Math.Exp(-y*y/128);
            double mul=(e==0 ? test.GainL : test.GainR)*
                (1+test.Horizontal*x/63.5+test.Vertical*y/31.5)*(1-Math.Abs(band));
            map[i]=new((int)v*Width+(int)u,u-(int)u,v-(int)v,mul,255*Math.Max(0,band));
        }
    }

    // Center strip shadow or veiling light, directional gradients, residual
    // alignment and scale errors are proxies. No reconstructed full faces.
    internal void Render(ReadOnlySpan<float> pair, Span<double> dest, Span<double> scratch)
    {
        for (int e=0;e<2;e++)
        {
            var src=pair.Slice(e*Size,Size);
            var dst=dest.Slice(e*Size,Size);
            if (Test.Blur!=0) { Smooth(src,dst,scratch,Test.Blur); continue; }
            double gain=1, bias=0;
            int level=e==0 ? Test.LevelL : Test.LevelR;
            if (level>0)
            {
                double sum=0,sq=0;
                foreach (double a in src) {sum+=a;sq+=a*a;}
                double mean=sum/Size;
                gain=28/Math.Sqrt(sq/Size-mean*mean);
                bias=level-mean*gain;
            }
            for (int j=0;j<Size;j++)
            {
                ref readonly var m=ref map[e*Size+j];
                int a=m.Index,b=a%Width==Width-1?a:a+1;
                int dy=a>=Size-Width?0:Width;
                double top=(1-m.Fx)*src[a]+m.Fx*src[b];
                double bottom=(1-m.Fx)*src[a+dy]+m.Fx*src[b+dy];
                double val=top*(1-m.Fy)+bottom*m.Fy;
                dst[j]=Math.Clamp((val*gain+bias)*m.Gain+m.Bias,0,255);
            }
        }
    }

    private static void Smooth(ReadOnlySpan<float> src,Span<double> dst,Span<double> tmp,int r)
    {
        int n=2*r+1;
        for (int y=0;y<Height;y++)
        for (int x=0;x<Width;x++)
        {
            double sum=0;
            for (int d=-r;d<=r;d++) sum+=src[y*Width+Math.Clamp(x+d,0,Width-1)];
            tmp[y*Width+x]=sum/n;
        }
        for (int y=0;y<Height;y++)
        for (int x=0;x<Width;x++)
        {
            double sum=0;
            for (int d=-r;d<=r;d++) sum+=tmp[Math.Clamp(y+d,0,Height-1)*Width+x];
            dst[y*Width+x]=sum/n;
        }
    }
}
