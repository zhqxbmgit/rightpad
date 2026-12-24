using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static partial class ReceiverTouchModeTests
{
    private static async Task SmoothDiagnostics()
    {
        string dir=Directory.CreateDirectory(Path.Combine(TestPaths.EvidenceDirectory,"smooth-diagnostics")).FullName;
        var store=new RuntimeSettingsStore();
        store.RequestSmoothBrakeCadence(Cz1Cadence.Hz500);
        var output=new StringWriter();
        var trace=new MotionTrace(dir,MotionMode.M_R1);
        var runtime=new ReceiverRuntime(store,output,MouseBackend.VirtualHid,new(IPAddress.Loopback,0),
            ()=>new LibVirtualHidMouseOutput(new VirtualHidTests.FakeNative()),
            motionMode:MotionMode.M_R1,motionTrace:trace,useProductMotionSettings:true);
        using var sender=new UdpClient();
        try
        {
            await runtime.StartAsync();
            var endpoint=runtime.LocalEndpoint!;
            using(var flight=new FlightRecorder(new RollingFlightRecordStorage(dir)))
            {
                await sender.SendAsync(PresenceTests.Heartbeat(1),endpoint);
                await sender.SendAsync(PresenceTests.Touch(1,TouchEventType.Down,0),endpoint);
                await RuntimeTests.Until(()=>runtime.CaptureSnapshot().ActiveTouchSessionId>=0);
                store.RequestSmoothBrakeCadence(Cz1Cadence.Hz250);
                store.ApplySmoothBrake(new(Brake:1.45));
                flight.Snapshot(runtime.CaptureSnapshot());
                await sender.SendAsync(PresenceTests.Touch(1,TouchEventType.Up,1,20,8_000_000),endpoint);
                await RuntimeTests.Until(()=>runtime.CaptureSnapshot().ActiveSmooth?.PeriodMs==4);
                flight.Snapshot(runtime.CaptureSnapshot());
                foreach(var mode in new[]{TouchMode.SteadyFollow,TouchMode.ReducedInertia})
                {
                    store.Publish(store.Current with {TouchMode=mode});
                    flight.Snapshot(runtime.CaptureSnapshot());
                }
                store.RequestSmoothBrakeCadence(Cz1Cadence.Hz500);
                store.Publish(store.Current with {TouchMode=TouchMode.SmoothBrake});
                flight.Snapshot(runtime.CaptureSnapshot());
            }
            var result=HitchTraceExport.Save(runtime.HitchTrace.Snapshot(),dir);
            Check(result.Error==null,"export");
            string summary=File.ReadAllText(Path.Combine(result.Directory!,"summary.txt"));
            foreach(var expected in new[]{"M — 平滑轻刹 500 Hz (2 ms)","M — 平滑轻刹 250 Hz (4 ms)",
                "03 稳速跟手 250 Hz","01 适度减惯性原版 250 Hz"})
                Check(summary.Contains(expected),"captured "+expected);
            Check(!summary.Contains("M-R1") && !summary.Contains("C-Z1"),"no phantom startup segment");
            var lines=File.ReadAllLines(Path.Combine(dir,RollingFlightRecordStorage.CurrentFileName))
                .Select(line=>JsonSerializer.Deserialize<JsonElement>(line)).ToArray();
            Equal(5,lines.Length,"flight snapshots");
            Check(lines[0].GetProperty("pendingSmoothBrake").GetProperty("PeriodMs").GetInt32()==4 &&
                lines[0].GetProperty("smoothBrake").GetProperty("Brake").GetDouble()==1.25,"old active vs pending");
            for(int i=0;i<5;i++)
            {
                Equal(i is 0 or 4?"500 Hz":"250 Hz",lines[i].GetProperty("nativeOutputCadence").GetString(),"effective clock");
                Equal(i is 2 or 3,lines[i].GetProperty("smoothBrake").ValueKind==JsonValueKind.Null,"active M only");
            }
        }
        finally { await runtime.StopAsync(); trace.Dispose(); }
        File.WriteAllText(Path.Combine(dir,"runtime.log"),output.ToString());
        Check(output.ToString().Contains("motion_mode: name=SmoothBrake quantizer=Java-compatible periodMs=2 playoutDelayMs=12"),"startup identity");
        var meta=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(dir,"metadata.json")));
        var segments=meta.GetProperty("ProfileSegments").EnumerateArray().ToArray();
        Check(segments.Select(x=>x.GetProperty("Profile").GetString()).SequenceEqual(
            new[]{"SmoothBrake","SmoothBrake","SteadyFollow","ReducedInertia","SmoothBrake"}),"profile sequence");
        Check(segments.Select(x=>x.GetProperty("PeriodMs").GetInt32()).SequenceEqual(new[]{2,4,4,4,2}),"metadata sequence");
    }
}
