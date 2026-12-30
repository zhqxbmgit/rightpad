using Rightpad.Face.Binocular;
using Rightpad.Face.Portable;

namespace Rightpad.Face.PersonalFit;

// Archive only. The existing r4 alignment has already chosen the final site
// (including assisted geometry). Re-read just those two patches from the
// borrowed frame. Require an exact match after applying the original transform.
internal sealed class RawCrop : IDisposable
{
    private readonly double[] gray=new double[EyeCrop.Pair];
    private readonly float[] restored=new float[EyeCrop.Pair];

    internal EyeFrame Read(scoped HeldFrame frame,Location site,long relative,ReadOnlySpan<float> reference)
    {
        if(site.Key!=frame.Key || site.MirroredPreview || frame.MirroredPreview ||
            site.Angle!=EyeCrop.Angle || frame.Pixels.Length!=EyeCrop.Bytes || !site.BothReliable ||
            !site.SingleFace || !Contract.ValidImage(reference))throw new InvalidDataException("Unverified site");
        try
        {
            Sample(frame.Pixels,site.Left,gray.AsSpan(0,EyeCrop.Size));
            Sample(frame.Pixels,site.Right,gray.AsSpan(EyeCrop.Size));
            var result=EyeFrame.Aligned(relative,gray);
            try
            {
                result.ToNetwork(restored);
                if(!reference.SequenceEqual(restored))throw new InvalidDataException("Crop mismatch");
                return result;
            }
            catch { result.Dispose();throw; }
        }
        finally { Array.Clear(gray);Array.Clear(restored); }
    }

    private static void Sample(ReadOnlySpan<byte> raw,Corners corners,Span<double> output)
    {
        var a=corners.A;
        var b=corners.B;
        if(a.X is not (>=0 and <=1919) || b.X is not (>=0 and <=1919) ||
            a.Y is not (>=0 and <=1079) || b.Y is not (>=0 and <=1079))throw new InvalidDataException();
        if(a.X>b.X)(a,b)=(b,a);
        double dx=b.X-a.X,dy=b.Y-a.Y,width=Math.Sqrt(dx*dx+dy*dy);
        if(width is <40 or >192 || Math.Abs(dy)>dx*.7)throw new InvalidDataException();
        var (s,c)=Math.SinCos(EyeCrop.Angle*Math.PI/180);
        double u=2*((a.X+b.X)/2-959.5),v=2*((a.Y+b.Y)/2-539.5);
        double cx=1919.5+c*u+s*v,cy=1079.5-s*u+c*v;
        double step=3*width/EyeCrop.Width;
        double ax=step*(c*(dx/width)+s*(dy/width)),ay=step*(c*(dy/width)-s*(dx/width));
        for(int y=0,k=0;y<EyeCrop.Height;y++)
        {
            double px=cx-63.5*ax-(y-31.5)*ay;
            double py=cy-63.5*ay+(y-31.5)*ax;
            for(int x=0;x<EyeCrop.Width;x++,px+=ax,py+=ay)
            {
                if(px<0 || py<0 || px>=EyeCrop.RawWidth-1 || py>=EyeCrop.RawHeight-1)
                    throw new InvalidDataException("Clipped patch");
                int ix=(int)px,iy=(int)py,p=(iy*EyeCrop.RawWidth+ix)*4,q=p+EyeCrop.RawWidth*4;
                double fx=px-ix,fy=py-iy;
                output[k++]=(Gray(raw,p)*(1-fx)+Gray(raw,p+4)*fx)*(1-fy)+
                    (Gray(raw,q)*(1-fx)+Gray(raw,q+4)*fx)*fy;
            }
        }
        static double Gray(ReadOnlySpan<byte> image,int p)=>.114*image[p]+.587*image[p+1]+.299*image[p+2];
    }

    public void Dispose(){Array.Clear(gray);Array.Clear(restored);}
}
