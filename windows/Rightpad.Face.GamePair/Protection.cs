using System.Diagnostics;
using System.Text.Json;
using static Rightpad.Face.GameCheck.Controller;

namespace Rightpad.Face.GameCheck;

// The existing one-second receiver snapshot is read with delete sharing.
// No access to a control endpoint and no input activity/stillness heuristic.
internal sealed class Protection(bool fixture)
{
    internal readonly record struct State(int Receiver,long Run,string Sender,long Disconnects,long Failures);
    private State? first;
    private long last, next;
    private readonly byte[] tail=new byte[16384];
    internal bool Failed { get; private set; }
    private void Check(State current,long at,long now,double seenAge)
    {
        Require(at>0 && at>=last && now>=at && now-at<2_500_000 && seenAge is >=0 and <2000 &&
            current.Receiver>0 && current.Sender.Length==16 &&
            (first==null || first==current),"Control lost");
        first=current;
        last=at;
    }
    private void LastSnapshot(int length,bool partial)
    {
        var data=tail.AsSpan(0,length);
        int end=data.LastIndexOf((byte)10);
        while(end>0)
        {
            int begin=data[..end].LastIndexOf((byte)10);
            if (begin<0 && partial) break;
            var row=tail.AsMemory(begin+1,end-begin-1);
            end=begin;
            if (row.Span.IndexOf("\"type\":\"snapshot\""u8)<0) continue;
            using var doc=JsonDocument.Parse(row);
            var root=doc.RootElement;
            JsonElement Field(string key)=>root.GetProperty(key);
            Require(Field("type").ValueEquals("snapshot") && Field("connectionState").ValueEquals("Connected") &&
                Field("runtimeState").ValueEquals("Running"),"Disconnected");
            Check(new(Field("receiverPid").GetInt32(),Field("runtimeRunId").GetInt64(),
                Field("senderRunId").GetString()??"",Field("presenceTimeouts").GetInt64(),
                Field("mouseOutputFailures").GetInt64()),Us(Field("monotonicTicks").GetInt64()),
                Us(Stopwatch.GetTimestamp()),Field("lastSeenAgeMs").GetDouble());
            return;
        }
        throw new InvalidDataException("Missing snapshot");
    }
    internal void Poll(bool force=false)
    {
        if (fixture) return;
        long now=Us(Stopwatch.GetTimestamp());
        Require(!Failed,"Control stopped");
        if(!force && now<next) return;
        next=now+250_000;
        try {
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "rightpad","diagnostics","flight-recorder.log");
            using var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
            long size=input.Length;
            int n=(int)Math.Min(tail.Length,size);
            input.Position=size-n;
            input.ReadExactly(tail,0,n);
            LastSnapshot(n,size>n);
        }
        catch { Failed=true; throw new InvalidDataException("Control stopped"); }
        finally { Array.Clear(tail); }
    }
    internal static void Test()
    {
        State state=new(1,7,"1234567800000000",0,0);
        bool Accepted(State next,long now=2_000_000,double age=10) {
            var monitor=new Protection(true);
            monitor.Check(state,100,120,seenAge:10);
            try { monitor.Check(next,200,now,age); return true; } catch(InvalidDataException){ return false; }
        }
        Require(Accepted(state) && !Accepted(state with {Failures=1}) && !Accepted(state with {Disconnects=1}) &&
            !Accepted(state with {Run=8}) && !Accepted(state,2_500_200) && !Accepted(state,300,2000),"Control checks");
    }
}
