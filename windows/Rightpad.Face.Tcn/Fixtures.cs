using Rightpad.Face.Binocular;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Rightpad.Face.Tcn;

internal sealed record Drawing(int Delay,byte[] Half,float[] Check)
{
    internal void Expand(Span<float> pixels)
    {
        if(pixels.Length!=EyeCrop.Pair || Half.Length!=8192)throw new InvalidDataException("Packed eyes");
        for(int y=0;y<64;y++)
        for(int x=0;x<64;x++)
        {
            int at=y*256+x*2;
            float v=BinaryPrimitives.ReadInt16LittleEndian(Half.AsSpan(y*128+x*2))/8192f;
            pixels[at]=pixels[at+1]=pixels[at+128]=pixels[at+129]=v;
        }
    }
}

internal sealed record Clip(string Kind,Target[] Targets,Drawing[] Frames);

internal sealed class Fixtures : IDisposable
{
    internal readonly Graph Image,Time;
    internal readonly List<Clip> Clips=[];
    internal readonly bool HeldOut;
    internal Fixtures(string folder,string log,bool guided=false,bool independent=false)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(log,"learning.json")));
        var root=doc.RootElement;
        string prefix=guided?"guide":"";
        string Digest(string role)=>root.GetProperty(prefix+role+"Digest").GetString()??"";
        HeldOut=root.GetProperty("holdout").GetBoolean();
        if(independent && (guided || !HeldOut))throw new InvalidDataException("Partition");
        string drawings=independent?"blinddrawings":"drawings";
        var data=Path.Combine(folder,prefix+drawings+".bin");
        using var stream=File.OpenRead(data);
        if(stream.Length>48_000_000 || Convert.ToHexString(SHA256.HashData(stream))!=Digest(drawings))
            throw new InvalidDataException("Drawing manifest");
        stream.Position=0;
        using var reader=new BinaryReader(stream);
        int count=guided?8:independent?80:84;
        if(Encoding.ASCII.GetString(reader.ReadBytes(8))!="RPTCN01!" || reader.ReadInt32()!=count)
            throw new InvalidDataException("Fixture contract");
        for(int k=0;k<count;k++)
        {
            var name=Encoding.ASCII.GetString(reader.ReadBytes(16)).TrimEnd('\0');
            int n=reader.ReadInt32(),m=reader.ReadInt32();
            if(n!=(guided?144:k<80?60:15) || m is <0 or >3 || k>=80 && m!=0)
                throw new InvalidDataException("Fixture length");
            var targets=new Target[m];
            for(int j=0;j<m;j++)
                targets[j]=new((Intent)reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32(),reader.ReadInt32());
            var frames=new Drawing[n];
            for(int j=0;j<n;j++)
            {
                int dt=reader.ReadInt32();
                if(j==0?dt!=0:dt is <10000 or >50000)throw new InvalidDataException("Fixture clock");
                var half=reader.ReadBytes(8192);
                var expected=new float[35];
                for(int i=0;i<35;i++) expected[i]=reader.ReadSingle();
                frames[j]=new(dt,half,expected);
            }
            Clips.Add(new(name,targets,frames));
        }
        if(stream.Position!=stream.Length)throw new InvalidDataException("Unexpected trailer");
        byte[] encoded=File.ReadAllBytes(Path.Combine(folder,prefix+"image.onnx"));
        Image=new(encoded,Digest("image"),true);
        try
        {
            Time=new(File.ReadAllBytes(Path.Combine(folder,prefix+"time.onnx")),Digest("time"),false);
            bool Invalid(bool vision,string digest)
            {
                try {using var invalid=new Graph(encoded,digest,vision);return false;}
                catch(InvalidDataException){return true;}
            }
            if(!Invalid(false,Digest("image")) || !Invalid(true,Digest("time")))
                throw new InvalidOperationException("Model roles and hash");
        }
        catch
        {
            Time?.Dispose();
            Image.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Time.Dispose();
        Image.Dispose();
        foreach(var clip in Clips)
        foreach(var frame in clip.Frames){Array.Clear(frame.Half);Array.Clear(frame.Check);}
        Clips.Clear();
    }
}
