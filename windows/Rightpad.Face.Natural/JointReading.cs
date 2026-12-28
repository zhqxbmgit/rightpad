using Rightpad.Face.EyeStudy;

namespace Rightpad.Face.Natural;

// RFJ1 fixed trailer, following the original frame receipt and optical data.
internal readonly record struct JointReading(double SquintL,double SquintR,Gaps Left,Gaps Right)
{
    internal const int Bytes=96;
    internal bool HasSquint=>SquintL>=0 && SquintR>=0;

    internal static JointReading Decode(byte[] data,long number,long at,bool found)
    {
        if(data.Length!=Bytes || BitConverter.ToInt64(data,0)!=number || BitConverter.ToInt64(data,8)!=at)
            throw new InvalidDataException("joint ticket");
        double Get(int n)=>BitConverter.ToDouble(data,16+n*8);
        double Squint(int n)
        {
            double v=Get(n);
            if(v==-1) return -1;
            if(!found || !(v is >=0 and <=1)) throw new InvalidDataException("joint score");
            return v*100;
        }
        Gaps Eye(int n)
        {
            const double absent=-4096;
            double w=Get(n);
            if(w==absent && Get(n+1)==absent && Get(n+2)==absent && Get(n+3)==absent)
                return default;
            if(!found || !(w is >=4 and <=2204)) throw new InvalidDataException("joint width");
            double Gap(int index)
            {
                double v=Get(index);
                if(v==absent) return double.NaN;
                if(!(v is >=-2204 and <=2204)) throw new InvalidDataException("joint gap");
                return v;
            }
            return new(w,Gap(n+1),Gap(n+2),Gap(n+3));
        }
        return new(Squint(0),Squint(1),Eye(2),Eye(6));
    }

    internal static void Fixture(byte[] bytes)
    {
        var j=Decode(bytes,0,0,true);
        if(j.SquintL!=70 || j.SquintR!=20 || j.Left.Inspect().Negative!=4 ||
            Math.Abs(j.Left.C+1)>.001 || j.Right.Inspect().Mask!=7 ||
            Math.Abs(j.Left.B-12)>.001 || Math.Abs(j.Right.B-9)>.001)
            throw new InvalidDataException("joint fixture");
        void Reject(byte[] b,long num=0,long at=0,bool found=true)
        {
            try { Decode(b,num,at,found); }
            catch(InvalidDataException) { return; }
            throw new InvalidDataException("accepted invalid joint");
        }
        Reject(bytes,1); Reject(bytes,0,1); Reject(bytes,found:false); Reject(bytes[..^1]);
        foreach(int i in new[]{16,24,32,40,72,88})
        {
            var copy=bytes.ToArray();
            BitConverter.TryWriteBytes(copy.AsSpan(i),double.NaN);
            Reject(copy);
        }
        BitConverter.TryWriteBytes(bytes.AsSpan(16),-1d);
        BitConverter.TryWriteBytes(bytes.AsSpan(48),-4096d);
        var missing=Decode(bytes,0,0,true);
        if(missing.HasSquint || missing.Left.Inspect().Missing!=2)
            throw new InvalidDataException("joint missing");
        Console.WriteLine("PASS RFJ1 Python/C# fixture, signed projection, squint labels, missing and invalid fields, frame ticket");
    }
}
