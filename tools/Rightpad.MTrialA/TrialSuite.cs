using System.Drawing;
using System.Net;
using System.Net.Sockets;
using Rightpad.Receiver.Tests.MStudy;

namespace Rightpad.Receiver.Tests
{
    internal static class TrialSuite
    {
        private static void Expect(bool yes,string why)
        {
            if(!yes)throw new InvalidDataException(why);
        }
        private static Output[] Compare(Input[] path,TrialGroup b,IReadOnlySet<long>? missed=null)
        {
            var reference=b==TrialGroup.C ? Replay.Play(path,15,cinematic:true,missedUs:missed) : null;
            TrialGroup other=b==TrialGroup.A?TrialGroup.B:TrialGroup.A;
            long origin=1_000_000,now=origin;
            var events=new List<Output>();
            var ends=new List<long>();
            using var m=new ResampledMotion((x,y)=>events.Add(new(now-origin,x,y)),15,15,()=>now,origin,
                finiteCriticalMode:MotionMode.M_R1,liveSensitivity:new(15,15));
            TrialEntry.Initialize(m);
            Expect(m.TrySelectTrial(b) && m.CinematicDynamics.Parameters==ResampledMotion.ParametersFor(b)
                && m.PeriodMs==4 && m.ReconstructionDelayMs==(b==TrialGroup.A?8:12),"cannot select");
            int next=0;uint session=0,seq=0;ulong run=0;
            bool busy=false;
            for(long t=0;t<=path[^1].ArrivalUs+1_000_000;t+=1000)
            {
                while(next<path.Length && path[next].ArrivalUs<=t)
                {
                    var e=path[next++];
                    now=origin+e.ArrivalUs;
                    if(run!=e.Run || e.Kind==Contact.Cancel)
                    {
                        m.Reset(); run=e.Run;busy=false;
                        if(e.Kind==Contact.Cancel)continue;
                    }
                    if(e.Kind==Contact.Down){session++;busy=true;}
                    var type=e.Kind switch {Contact.Down=>TouchEventType.Down,Contact.Move=>TouchEventType.Move,_=>TouchEventType.Up};
                    m.Process(new(new(2,type,1,session,seq++,run),[new((ulong)e.StampUs*1000,e.X,e.Y)]));
                    Expect(!m.TrySelectTrial(other),"changed on contact or UP");
                }
                now=origin+t;
                var (generation,deadline)=m.Schedule;
                if(deadline<=now && missed?.Contains(t)!=true)m.Tick(now,generation);
                if(b!=TrialGroup.C)Expect(!m.CinematicDynamics.Gliding,"glide");
                if(busy && m.TrialState.Idle){ends.Add(t);busy=false;}
                if(busy && m.ActiveSessionId==null)Expect(!m.TrySelectTrial(other),"changed while draining");
                if(next==path.Length && !busy)break;
            }
            if(reference!=null)
                Expect(events.SequenceEqual(reference.Events) && ends.SequenceEqual(reference.CompletedUs),"C mismatch");
            else
            {
                double x=0,y=0;
                Input previous=default;
                bool interrupted=false;
                foreach(var p in path)
                {
                    if(p.Kind==Contact.Cancel || (previous.Run!=0 && p.Run!=previous.Run))interrupted=true;
                    else if(p.Kind!=Contact.Down){x+=15d*(p.X-(double)previous.X);y+=15d*(p.Y-(double)previous.Y);}
                    previous=p;
                }
                if(!interrupted)
                    Expect(Math.Abs(x-m.TotalDx)<=.500001 && Math.Abs(y-events.Sum(o=>o.Y))<=.500001,"earnings");
                else
                {
                    long lastDown=path.Last(p=>p.Kind==Contact.Down).ArrivalUs;
                    var suffix=events.Where(e=>e.AtUs>=lastDown);
                    Expect(suffix.Sum(e=>e.X)==30 && suffix.Sum(e=>e.Y)==-15,"stale motion after cancel/run");
                }
                Expect(events.All(e=>Math.Sqrt((double)e.X*e.X+(double)e.Y*e.Y)<62 &&
                    missed?.Contains(e.AtUs)!=true),"burst or late submit");
            }
            Expect(m.TrialState.Idle && m.TrySelectTrial(other) && m.OutputEvents==events.Count &&
                m.SubmittedDisplacement()==(events.Sum(o=>o.X),events.Sum(o=>o.Y)),"ledger or post-drain");
            return events.ToArray();
        }

        private sealed record Run(string name,Output[] events);
        private sealed record Case(Input[] input,long[] skip,Run[] runs);
        private static void CheckMappings(string dir)
        {
            var file=Path.GetFullPath(Path.Combine(dir,"..","..","20261224-m-study-a-p6-r3","evidence","cases6.jsonl.gz"));
            using var stream=File.OpenRead(file);
            Expect(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream))==
                "A52EB54B09AF2EDD245D6AA6924AF3AC6E251B3EC6E9A07A68BC2A644AC8D561","trial inputs");
            stream.Position=0;
            using var rows=new StreamReader(new System.IO.Compression.GZipStream(stream,System.IO.Compression.CompressionMode.Decompress));
            int count=0;
            for(int key=0;key<=3583;key++)
            {
                string line=rows.ReadLine()!;
                if(key is not (0 or 3 or 2048 or 3075 or 3547 or 3583))continue;
                var a=System.Text.Json.JsonSerializer.Deserialize<Case>(line)!;
                foreach(var (group,id) in new[]{(TrialGroup.C,"C"),(TrialGroup.A,"D"),(TrialGroup.B,"B"),(TrialGroup.D,"U")})
                {
                    var events=Compare(a.input,group,a.skip.ToHashSet());
                    var expected=a.runs.Single(p=>p.name==id).events;
                    Expect(events.SequenceEqual(expected),"held motion mismatch "+key+" "+group);
                    count++;
                }
            }
            Expect(count==24,"button mapping");
            Console.WriteLine("PASS all four groups match held A-P6 integer events on six fixtures");
        }

        private static void CheckRelease()
        {
            foreach(var b in new[]{TrialGroup.A,TrialGroup.B,TrialGroup.D})
            foreach(int sign in new[]{-1,1})
            {
                Input[] path=[new(0,0,Contact.Down,0,0),new(8000,8000,Contact.Up,sign*42,sign*14)];
                var direct=Compare(path,b);
                Expect(direct.All(o=>o.X*sign>=0 && o.Y*sign>=0) && direct[^1].AtUs<=100000,"UP endpoint only");
                foreach(int gap in new[]{4,24,64,80,160})
                {
                    long t=8000+gap*1000;
                    var tap=Compare([..path,new(t,t,Contact.Down,220,170),new(t+48000,t+48000,Contact.Up,220,170)],b);
                    Expect(tap.SequenceEqual(direct),"zero motion tap altered output or restarted tail");
                }
            }
            Console.WriteLine("PASS signed UP-only endpoints, no glide, no re-touch jump or tail restart on tap");
        }

        private static void CheckFaults()
        {
            long now=1_000_000;
            bool fail=false;
            using var m=new ResampledMotion((x,y)=>{ if(fail) throw new IOException("submit failure"); },
                15,15,()=>now,1_000_000,finiteCriticalMode:MotionMode.M_R1,liveSensitivity:new(15,15));
            TrialEntry.Initialize(m);
            foreach(var group in new[]{TrialGroup.B,TrialGroup.C,TrialGroup.A,TrialGroup.D,TrialGroup.B,TrialGroup.A})
            {
                Expect(m.TrySelectTrial(group),"switch at rest");
                m.Process(new(new(2,TouchEventType.Down,1,1,1,1),[new(0,0,0)]));
                m.Process(new(new(2,TouchEventType.Move,1,1,2,1),[new(8_000_000,20,10)]));
                bool caught=false;
                fail=true;
                try
                {
                    for(int i=0;i<120;i++)
                    {
                        now+=1000;
                        var (g,time)=m.Schedule;
                        if(time<=now)m.Tick(now,g);
                    }
                }
                catch(IOException ex) when(ex.Message=="submit failure"){caught=true;}
                finally{fail=false;}
                Expect(caught && m.TrialState.Idle && m.Schedule.Deadline==null,"fault reset "+group);
                m.Reset();
            }
            Console.WriteLine("PASS all cross-group switches and native output fault clears");
        }

        private sealed class Pad : IVirtualGamepad
        {
            public string BackendName=>"test";
            public string DeviceIdentity=>"memory";
            public bool Available=>true;
            public string? LastError=>null;
            public GamepadOutputStats Stats=>default;
            public bool SetState(XboxGamepadState state)=>true;
            public void Dispose(){}
        }
        private static async Task CheckRuntime(string dir)
        {
            string path=Path.Combine(dir,"settings-copy.json");
            File.Copy(SettingsFileStore.DefaultPath,path);
            var original=File.ReadAllBytes(path);
            var store=TrialEntry.ReadSettings(path);
            var daily=SettingsFileStore.Load(path).Settings;
            Expect(store.Current==(daily with {SensitivityX=15,SensitivityY=15,TouchMode=TouchMode.C_Z1,AutoSwitchSensitivity=false}),"other settings changed");
            var native=new VirtualHidTests.FakeNative();
            ResampledMotion? active=null;
            TrialEntry.Attach=m=>{TrialEntry.Initialize(m);Volatile.Write(ref active,m);};
            var runtime=new ReceiverRuntime(store,TextWriter.Null,MouseBackend.VirtualHid,new(IPAddress.Loopback,0),
                ()=>new LibVirtualHidMouseOutput(native),motionMode:MotionMode.M_R1,useProductMotionSettings:true,gamepadFactory:()=>new Pad());
            using var udp=new UdpClient();
            async Task Send(byte[] bytes)=>await udp.SendAsync(bytes,runtime.LocalEndpoint!);
            try
            {
                await runtime.StartAsync();
                await Send(PresenceTests.Heartbeat(1));
                await RuntimeTests.Until(()=>runtime.CaptureSnapshot().Presence?.Connected==true);
                var s=runtime.CaptureSnapshot();
                Expect(TrialEntry.Ready(s,store) && !TrialEntry.Ready(s with {GamepadAvailable=false},store)
                    && !TrialEntry.Ready(s with {MouseOutputFailures=1},store) && !TrialEntry.Ready(s with {Presence=null},store),"runtime gate");
                var m=Volatile.Read(ref active)!;
                string? Stop(RuntimeStatsSnapshot snap,TrialGroup b)=>DesktopTrial.StopReason(snap,store,s.Presence!,m.BufferOverflows,b,m.TrialState.Group);
                async Task HoldWithHeartbeats(TrialGroup b,bool touching)
                {
                    long prior=runtime.CaptureSnapshot().InputTimeoutCount;
                    for(int i=0;i<11;i++)
                    {
                        await Send(PresenceTests.Heartbeat(1));
                        await Task.Delay(220);
                        var current=runtime.CaptureSnapshot();
                        Expect(Stop(current,b)==null && (current.ActiveTouchSessionId>=0)==touching &&
                            m.TrialState.Idle!=touching,"silence must preserve contact and trial");
                        if(touching)Expect(!m.TrySelectTrial(b==TrialGroup.A?TrialGroup.C:TrialGroup.A),"changed while stationary");
                    }
                    Expect(runtime.CaptureSnapshot().InputTimeoutCount>prior,"touch silence diagnostic did not occur");
                }
                uint seq=0;
                foreach(var b in Enum.GetValues<TrialGroup>())
                {
                    Expect(m.TrySelectTrial(b),"gate");
                    Expect(m.TrialState.Group==b && Stop(runtime.CaptureSnapshot(),b)==null,"active group mismatch");
                    Console.WriteLine($"MODE {b} {runtime.CaptureSnapshot().MotionModeName}");
                    long start=m.TotalDx;
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    ulong Stamp()=>checked((ulong)(clock.Elapsed.Ticks*100));
                    await Send(PresenceTests.Touch(1,TouchEventType.Down,seq++));
                    await RuntimeTests.Until(()=>runtime.CaptureSnapshot().ActiveTouchSessionId>=0);
                    await HoldWithHeartbeats(b,true);
                    // Advance the sender clock during a stationary hold too.
                    // Confirm actual movement before releasing the C glide.
                    for(int x=1;x<=11;x++)
                    {
                        await Send(PresenceTests.Touch(1,TouchEventType.Move,seq++,x,Stamp()));
                        await Task.Delay(9);
                    }
                    await RuntimeTests.Until(()=>m.TotalDx>start);
                    Expect(!m.TrySelectTrial(TrialGroup.A),"switched before UP");
                    await Send(PresenceTests.Touch(1,TouchEventType.Up,seq++,11,Stamp()));
                    await RuntimeTests.Until(()=>m.TrialState.Idle);
                    Console.WriteLine($"PASS moving while held, release complete {b}, dx={m.TotalDx-start}");
                    int before=native.Events.Count(e=>e.Kind=="up");
                    await Send(PresenceTests.Touch(1,TouchEventType.Down,seq++));
                    await Send(PresenceTests.Touch(1,TouchEventType.Up,seq++,0,3_000_000));
                    await RuntimeTests.Until(()=>native.Events.Count(e=>e.Kind=="up")>before && m.TrialState.Idle);
                    await HoldWithHeartbeats(b,false);
                    Expect((b==TrialGroup.C?m.TotalDx>start:m.TotalDx-start==165) && s.RunId==runtime.CaptureSnapshot().RunId,"runtime totals");
                }
                Expect(native.Events.Count(e=>e.Kind=="down")==4 && native.Events.Count(e=>e.Kind=="up")==4,"click release");
                var ok=runtime.CaptureSnapshot();
                Expect(Stop(ok with {PresenceTimeouts=1},TrialGroup.D)=="disconnected" &&
                    Stop(ok with {Presence=ok.Presence! with {RunId=2}},TrialGroup.D)=="sender-changed" &&
                    Stop(ok with {MouseOutputFailures=1},TrialGroup.D)=="runtime" && Stop(ok,TrialGroup.A)=="group","safety gates");
                await Task.Delay(2400);
                Expect(Stop(runtime.CaptureSnapshot(),TrialGroup.D)=="disconnected","lost heartbeat did not stop");
                Console.WriteLine("PASS A10 four groups: real 2.42 s stationary DOWN and idle UP with heartbeats; actual heartbeat loss stops; run, output and group faults stop");
            }
            finally {await runtime.StopAsync();TrialEntry.Attach=null;}
            Expect(File.ReadAllBytes(path).SequenceEqual(original),"settings write");
            Console.WriteLine("PASS loopback, fake HID/pad, 15/15, A/B/D 165 counts, C native motion, 4 left pairs, one run, original settings copy intact");
        }

        public static async Task<int> Main(string[] args)
        {
            if(args is not ["--mtrial-check",var dir])return await Program.Main(args);
            try
            {
                Expect(TrialEntry.Main([])==2,"entry gate");
                Expect(typeof(ResampledMotion).Assembly.EntryPoint?.DeclaringType==typeof(TrialEntry),"wrong receiver entry point");
                CheckMappings(dir);
                CheckRelease();
                int boundaries=0;
                foreach(int gap in new[]{0,1,5,8,9,12,24,30,32,40,59,60,64,67,68,69,71,72,73,200})
                foreach(int end in new[]{0,1,2})
                foreach(var b in Enum.GetValues<TrialGroup>())
                {
                    long t=12000+gap*1000;ulong run=end==1?2ul:1ul;
                    var path=new List<Input>{new(0,0,Contact.Down,7,6),new(5000,5000,Contact.Move,21,2),new(12000,12000,Contact.Up,5,3)};
                    if(end==2)path.Add(new(t,t,Contact.Cancel,0,0));
                    path.AddRange([new(t,t,Contact.Down,1,2,run),new(t+9000,t+9000,Contact.Move,9,1,run),new(t+17000,t+17000,Contact.Up,3,1,run)]);
                    Compare(path.ToArray(),b,new HashSet<long>{9000,10000,21000,32000,33000,34000,42000});boundaries++;
                }
                Console.WriteLine($"PASS {boundaries} tail/rejoin, run changes, cancel, skipped wakes, idle-only switching");
                foreach(var group in Enum.GetValues<TrialGroup>())
                    Compare([new(0,0,Contact.Down,0,0),new(2420000,4000,Contact.Move,10,0),
                        new(2420000,8000,Contact.Up,11,0)],group);
                Console.WriteLine("PASS delayed MOVE+UP at 2420 ms with old 4/8 ms stamps");
                foreach(var group in Enum.GetValues<TrialGroup>())
                {
                    foreach(var next in Enum.GetValues<TrialGroup>())
                    {
                        using var request=System.Text.Json.JsonDocument.Parse(DesktopTrial.Event(5,"request",group,next));
                        var log=request.RootElement;
                        Expect(log.GetProperty("group").GetString()==group.ToString() &&
                            log.GetProperty("algorithm").GetString()==DesktopTrial.Code(group) &&
                            log.GetProperty("requestedAlgorithm").GetString()==DesktopTrial.Code(next),"log path");
                    }
                }
                CheckFaults();
                Expect(DesktopTrial.SecondsLeft(0)==900 && DesktopTrial.SecondsLeft(600000)==300 &&
                    DesktopTrial.SecondsLeft(899999)==1 && DesktopTrial.SecondsLeft(900000)==0,"desktop limit");
                Expect(DesktopTrial.CanApply(true,-1,true,100,100) &&
                    !DesktopTrial.CanApply(false,-1,true,450,450) &&
                    !DesktopTrial.CanApply(true,1,true,450,450) &&
                    !DesktopTrial.CanApply(true,-1,false,450,450) &&
                    !DesktopTrial.CanApply(true,-1,true,99,450) &&
                    !DesktopTrial.CanApply(true,-1,true,450,99),"desktop switch gate");
                foreach(int scale in new[]{1,2})
                {
                    Size size=new(560*scale,116*scale);
                    for(int i=0;i<5;i++)
                    {
                        var r=DesktopTrial.Key(size,i);
                        Expect(r.Width>=80*scale && r.Height>=50*scale &&
                            DesktopTrial.Hit(size,new Point(r.Left+r.Width/2,r.Top+r.Height/2))==i &&
                            DesktopTrial.Hit(size,new Point(r.Left,12))<0,"desktop buttons");
                        using var bmp=new Bitmap(size.Width,size.Height);
                        using var graphics=Graphics.FromImage(bmp);
                        DesktopTrial.Draw(graphics,size,(TrialGroup)(i%4),i==4?TrialGroup.B:null,i==2?30:900,-1);
                        bmp.Save(Path.Combine(dir,$"desktop-{scale}-{i}.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                Console.WriteLine("PASS desktop controls, drag area, no switching during held button/contact/tail, 15 minute timeout");
                await CheckRuntime(dir);
                Console.WriteLine("PASS MTrial isolated checks");
                return 0;
            }
            catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
