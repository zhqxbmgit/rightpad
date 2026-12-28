using System.Drawing;
using System.Net;
using System.Net.Sockets;
using Rightpad.Receiver.Tests.MStudy;

namespace Rightpad.Receiver.Tests.MStudy
{
    internal static partial class Screening
    {
        internal static IEnumerable<Input[]> TrialPaths()
        {
            foreach(var round in Archives)
            foreach(var item in ReadRound(round))
            foreach(int burst in Deliveries) yield return Deliver(ConvertPath(item),burst);
        }
    }
}

namespace Rightpad.Receiver.Tests
{
    internal static class TrialSuite
    {
        private static void Expect(bool yes,string why)
        {
            if(!yes)throw new InvalidDataException(why);
        }
        private static void Compare(Input[] path,bool b,IReadOnlySet<long>? missed=null)
        {
            var reference=Replay.Play(path,18,filter:b?Kernel.Candidates.Single(k=>k.Id=="M5-L24"):null,missedUs:missed);
            long origin=1_000_000,now=origin;
            var events=new List<Output>();
            var ends=new List<long>();
            using var m=new ResampledMotion((x,y)=>events.Add(new(now-origin,x,y)),18,18,()=>now,origin,
                finiteCriticalMode:MotionMode.M_R1,liveSensitivity:new(18,18));
            Expect(m.TrySelectTrial(b),"cannot select");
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
                    Expect(!m.TrySelectTrial(!b),"changed on contact or UP");
                }
                now=origin+t;
                var (generation,deadline)=m.Schedule;
                if(deadline<=now && missed?.Contains(t)!=true)m.Tick(now,generation);
                if(busy && m.TrialState.Idle){ends.Add(t);busy=false;}
                if(busy && m.ActiveSessionId==null)Expect(!m.TrySelectTrial(!b),"changed while draining");
                if(next==path.Length && !busy)break;
            }
            if(!events.SequenceEqual(reference.Events) || !ends.SequenceEqual(reference.CompletedUs))
            {
                int n=events.Zip(reference.Events).TakeWhile(p=>p.First==p.Second).Count();
                throw new InvalidDataException($"B={b}, inputs={path.Length}, event {n}, actual {events.ElementAtOrDefault(n)}, expected {reference.Events.ElementAtOrDefault(n)}, ends {string.Join(',',ends)} vs {string.Join(',',reference.CompletedUs)}");
            }
            Expect(m.TrialState.Idle && m.TrySelectTrial(!b) && m.OutputEvents==events.Count &&
                m.SubmittedDisplacement()==(events.Sum(o=>o.X),events.Sum(o=>o.Y)),"ledger or post-drain");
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
            Expect(store.Current==(daily with {SensitivityX=18,SensitivityY=18,TouchMode=TouchMode.M_R1,AutoSwitchSensitivity=false}),"other settings changed");
            var native=new VirtualHidTests.FakeNative();
            ResampledMotion? active=null;
            TrialEntry.Attach=m=>Volatile.Write(ref active,m);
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
                string? Stop(RuntimeStatsSnapshot snap,bool b)=>TrialWindow.StopReason(snap,store,s.Presence!,m.BufferOverflows,b,m.TrialState.B);
                async Task HoldWithHeartbeats(bool b,bool touching)
                {
                    long prior=runtime.CaptureSnapshot().InputTimeoutCount;
                    for(int i=0;i<11;i++)
                    {
                        await Send(PresenceTests.Heartbeat(1));
                        await Task.Delay(220);
                        var current=runtime.CaptureSnapshot();
                        Expect(Stop(current,b)==null && (current.ActiveTouchSessionId>=0)==touching &&
                            m.TrialState.Idle!=touching,"silence must preserve contact and trial");
                        if(touching)Expect(!m.TrySelectTrial(!b),"changed while stationary");
                    }
                    Expect(runtime.CaptureSnapshot().InputTimeoutCount>prior,"touch silence diagnostic did not occur");
                }
                uint seq=0;
                foreach(bool b in new[]{false,true})
                {
                    Expect(m.TrySelectTrial(b),"gate");
                    Expect(DesktopTrial.GroupCode(m.TrialState.B)==(b?"B":"A"),"desktop log matches selected motion");
                    long start=m.TotalDx;
                    await Send(PresenceTests.Touch(1,TouchEventType.Down,seq++));
                    await RuntimeTests.Until(()=>runtime.CaptureSnapshot().ActiveTouchSessionId>=0);
                    await HoldWithHeartbeats(b,true);
                    await Send(PresenceTests.Touch(1,TouchEventType.Move,seq++,10,4_000_000));
                    await Send(PresenceTests.Touch(1,TouchEventType.Up,seq++,11,8_000_000));
                    await RuntimeTests.Until(()=>m.TotalDx-start==198 && m.TrialState.Idle);
                    int before=native.Events.Count(e=>e.Kind=="up");
                    await Send(PresenceTests.Touch(1,TouchEventType.Down,seq++));
                    await Send(PresenceTests.Touch(1,TouchEventType.Up,seq++,0,3_000_000));
                    await RuntimeTests.Until(()=>native.Events.Count(e=>e.Kind=="up")>before && m.TrialState.Idle);
                    await HoldWithHeartbeats(b,false);
                    Expect(m.TotalDx-start==198 && s.RunId==runtime.CaptureSnapshot().RunId,"runtime totals");
                }
                Expect(native.Events.Count(e=>e.Kind=="down")==2 && native.Events.Count(e=>e.Kind=="up")==2,"click release");
                var ok=runtime.CaptureSnapshot();
                Expect(Stop(ok with {PresenceTimeouts=1},true)=="disconnected" &&
                    Stop(ok with {Presence=ok.Presence! with {RunId=2}},true)=="sender-changed" &&
                    Stop(ok with {MouseOutputFailures=1},true)=="runtime" && Stop(ok,false)=="group","safety gates");
                await Task.Delay(2400);
                Expect(Stop(runtime.CaptureSnapshot(),true)=="disconnected","lost heartbeat did not stop");
                Console.WriteLine("PASS both groups: real 2.42 s stationary DOWN and idle UP with heartbeats; actual heartbeat loss stops; run, output and group faults stop");
            }
            finally {await runtime.StopAsync();TrialEntry.Attach=null;}
            Expect(File.ReadAllBytes(path).SequenceEqual(original),"settings write");
            Console.WriteLine("PASS loopback, fake HID/pad, 18/18, 2x198 counts + 2 left pairs, one run, original settings copy intact");
        }

        public static async Task<int> Main(string[] args)
        {
            if(args is not ["--mtrial-check",var dir])return await Program.Main(args);
            try
            {
                Expect(TrialEntry.Main([])==2,"entry gate");
                Expect(typeof(ResampledMotion).Assembly.EntryPoint?.DeclaringType==typeof(TrialEntry),"wrong receiver entry point");
                int cases=0;
                foreach(var p in Screening.TrialPaths())
                foreach(bool b in new[]{false,true}){Compare(p,b);cases++;}
                Expect(cases==360,"archive count");
                Console.WriteLine("PASS 360 exact P3 traces incl. 60 targets / 99 strokes x 3 deliveries x 2 arms");
                int boundaries=0;
                foreach(int gap in new[]{0,1,5,8,9,12,24,30,32,40,200})
                foreach(int end in new[]{0,1,2})
                foreach(bool b in new[]{false,true})
                {
                    long t=12000+gap*1000;ulong run=end==1?2ul:1ul;
                    var path=new List<Input>{new(0,0,Contact.Down,7,6),new(5000,5000,Contact.Move,21,2),new(12000,12000,Contact.Up,5,3)};
                    if(end==2)path.Add(new(t,t,Contact.Cancel,0,0));
                    path.AddRange([new(t,t,Contact.Down,1,2,run),new(t+9000,t+9000,Contact.Move,9,1,run),new(t+17000,t+17000,Contact.Up,3,1,run)]);
                    Compare(path.ToArray(),b,new HashSet<long>{9000,10000,21000,32000,33000,34000,42000});boundaries++;
                }
                Console.WriteLine($"PASS {boundaries} tail/rejoin, run changes, cancel, skipped wakes, idle-only switching");
                foreach(var size in new[]{new Size(1920,1080),new Size(1280,720),new Size(900,600)})
                {
                    var targets=TrialWindow.Course(size);
                    Expect(targets.Length==6 && targets.All(t=>t.Center.Y-t.Radius>size.Height/7 && t.Center.Y+t.Radius<size.Height*.8),"target bounds");
                    foreach(var phase in Enum.GetValues<TrialWindow.Phase>())
                    {
                        using var bitmap=new Bitmap(size.Width,size.Height);
                        using var g=Graphics.FromImage(bitmap);
                        TrialWindow.Draw(g,size,phase,false,1,Point.Empty,0,523);
                        bitmap.Save(Path.Combine(dir,$"{size.Width}-{phase}.png"),System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                Console.WriteLine("PASS 15 offscreen renders and entry gate");
                Expect(DesktopTrial.SecondsLeft(0)==900 && DesktopTrial.SecondsLeft(600000)==300 &&
                    DesktopTrial.SecondsLeft(899999)==1 && DesktopTrial.SecondsLeft(900000)==0,"desktop limit");
                Expect(DesktopTrial.CanApply(true,-1,true,350,350) &&
                    !DesktopTrial.CanApply(false,-1,true,450,450) &&
                    !DesktopTrial.CanApply(true,1,true,450,450) &&
                    !DesktopTrial.CanApply(true,-1,false,450,450) &&
                    !DesktopTrial.CanApply(true,-1,true,349,450) &&
                    !DesktopTrial.CanApply(true,-1,true,450,349),"desktop switch gate");
                foreach(int scale in new[]{1,2})
                {
                    Size size=new(294*scale,104*scale);
                    for(int i=0;i<3;i++)
                    {
                        var r=DesktopTrial.Key(size,i);
                        Expect(r.Width>=80*scale && r.Height>=50*scale &&
                            DesktopTrial.Hit(size,new Point(r.Left+r.Width/2,r.Top+r.Height/2))==i &&
                            DesktopTrial.Hit(size,new Point(r.Left,12))<0,"desktop buttons");
                        using var bmp=new Bitmap(size.Width,size.Height);
                        using var graphics=Graphics.FromImage(bmp);
                        DesktopTrial.Draw(graphics,size,i==1,i==2?true:null,i==2?30:900,-1);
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
