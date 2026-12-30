using System.Diagnostics;
using System.Security.Cryptography;
using Rightpad.Face.Binocular;

namespace Rightpad.Face.Demonstration;

internal readonly record struct Located(Location Eyes,int Count,long Us);
internal readonly record struct Both(Located Single,Located Double);

// Same ticket and ephemeral digest in each half of the reply. Cap tags are
// checked against alternating execution order before returning named results.
internal sealed partial class Locator
{
    // FrameBridge.Take belongs to the single-result reader. The pair role only
    // uses Held and Compare. Never send a single-result request on this wire.
    internal Task<Mesh> Ask(Ticket key,long at,byte[] upright)=>
        throw new NotSupportedException("pair required");
    private const int Stride=226;
    private readonly byte[] joined=new byte[2*Stride];
    internal static Both Split(Ticket key,long number,byte[] request,byte[] joined,byte[] reply,byte[] digest,long now)
    {
        Check(joined.Length==2*Stride && number==BitConverter.ToInt64(request));
        long last=BitConverter.ToInt64(request,16);
        Located Read(int index,int cap)
        {
            int offset=index*Stride;
            Buffer.BlockCopy(joined,offset,reply,0,224);
            var mesh=Decode(key,request,reply,digest,now);
            int faces=joined[offset+225];
            long begin=BitConverter.ToInt64(reply,40),end=BitConverter.ToInt64(reply,48);
            Check(joined[offset+224]==cap && faces<=cap && begin>=last &&
                (faces==0)==!mesh.Eyes.SingleFace && (!mesh.Eyes.BothReliable || faces==1));
            last=end;
            return new(mesh.Eyes,faces,Time.Us(end)-Time.Us(begin));
        }
        bool reverse=number%2==0;
        var first=Read(0,reverse?2:1);
        var second=Read(1,reverse?1:2);
        return reverse?new(second,first):new(first,second);
    }

    internal async Task<Both> Compare(Ticket key,long at,byte[] upright)
    {
        Check(idle && upright.Length==FrameBridge.Reduced);
        Header(request,++sequence,key,at);
        idle=false;
        try
        {
            using var deadline=new CancellationTokenSource(2500);
            var token=deadline.Token;
            await pipe.WriteAsync(request,token);
            await pipe.WriteAsync(upright,token);
            SHA256.HashData(upright,digest);
            await pipe.ReadExactlyAsync(joined,token);
            idle=true;
            return Split(key,sequence,request,joined,reply,digest,Stopwatch.GetTimestamp());
        }
        finally
        {
            Array.Clear(request);
            Array.Clear(reply);
            Array.Clear(digest);
            Array.Clear(joined);
        }
    }
}
