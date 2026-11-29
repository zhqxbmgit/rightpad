using System.Buffers.Binary;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Rightpad.Receiver.Tests.Program;
namespace Rightpad.Receiver.Tests;

internal static class LRConfigTests
{
    public static readonly (string Name, Func<Task> Run)[] Cases = [
        Sync("registry and v2 golden", Registry),
        Sync("legacy and independent field fallback", Loading),
        Sync("boundary settings validation", Boundaries),
        ("right-hand B Save preserves retired X settings and Xbox X bindings", Save),
        Sync("lost X push request recovers whole snapshot", Recovery)
    ];
    static (string, Func<Task>) Sync(string name, Action action) => ("LR config " + name, () => { action(); return Task.CompletedTask; });
    sealed class Files : IDisposable {
        public readonly string Dir = Path.Combine(Path.GetTempPath(), "rightpad-lrconfig-" + Guid.NewGuid().ToString("N"));
        public string PathName => Path.Combine(Dir,"settings.json");
        public Files() => Directory.CreateDirectory(Dir);
        public void Dispose() { foreach(var f in Directory.GetFiles(Dir)) File.Delete(f); Directory.Delete(Dir); }
    }
    static readonly string[] Keys = ["slideLeftThresholdDp","slideRightThresholdDp","slideUpThresholdDp","tapHoldMs","longPressMs"];
    static readonly double[] Defaults = [12,3,2,25,400];
    static readonly double[] Changed = [8,6,4,30,500];
    static double[] Values(SlideControlLRSettings s) => [s.SlideLeftThresholdDp,s.SlideRightThresholdDp,s.SlideUpThresholdDp,s.TapHoldMs,s.LongPressMs];
    static void Registry() {
        Equal(2,ControlDefinitions.All.Count,"two compatible RPCT records");
        Equal(2,ControlDefinitions.All.Select(d=>d.ProtocolId).Distinct().Count(),"unique protocol IDs");
        var x=ControlDefinitions.All.Single(d=>d.Id=="xbox.x.slide_lr");
        Equal((ushort)2,x.ProtocolId,"audited next unused ID"); Equal("x",x.JsonKey,"JSON key"); Equal(ControlBehavior.SlideLR,x.Behavior,"kind2");
        var b=ControlConfigProtocol.Encode(0x0807060504030201,0x1817161514131211,0x2827262524232221,VirtualControlsSettings.Default);
        Equal(62,b.Length,"snapshot 36+12+14");
        Equal("5250435402010000010203040506070811121314151617182122232425262728020000000100010C07001E00190090010200020E78001E00140019009001",Convert.ToHexString(b),"exact shared golden");
        Equal((byte)12,b[39],"B size"); Equal((byte)14,b[51],"LR size");
        Equal(26,ControlConfigTests.Request(7).Length,"request unchanged");
    }
    static void Loading() {
        using var f=new Files();
        File.WriteAllText(f.PathName,"""{"controls":{"b":{"slideUpThresholdDp":1.5,"slideDownThresholdDp":4.2,"tapHoldMs":30,"longPressMs":437}}}""");
        var loaded=SettingsFileStore.Load(f.PathName).Settings;
        Equal(new SlideControlLRSettings(),loaded.Controls.X,"old B-only file loads X defaults");
        Equal(new SlideControlSettings(1.5,4.2,30,437),loaded.Controls.B,"B preserved");
        for(int field=0;field<Keys.Length;field++) foreach(var bad in new string?[]{null,"\"wrong\"","true","null","[]","{}",field<3?"0":"-1",field<3?"50.1":field==3?"201":"2001",field<3?"3.14":"25.5"}) {
            var x=new JsonObject(); for(int i=0;i<Keys.Length;i++) x[Keys[i]]=Changed[i];
            if(bad==null) x.Remove(Keys[field]); else x[Keys[field]]=JsonNode.Parse(bad);
            File.WriteAllText(f.PathName,new JsonObject{["controls"]=new JsonObject{["x"]=x}}.ToJsonString());
            var actual=Values(SettingsFileStore.Load(f.PathName).Settings.Controls.X);
            for(int i=0;i<Keys.Length;i++) Equal(i==field?Defaults[i]:Changed[i],actual[i],$"independent fallback {field}/{bad}/{i}");
        }
    }
    static void Boundaries() {
        using var f=new Files();
        foreach(var s in new[]{new SlideControlLRSettings(.1,.1,.1,1,50),new SlideControlLRSettings(50,50,50,200,2000)}) {
            Check(s.IsValid,"inclusive limits");
            File.WriteAllText(f.PathName,JsonSerializer.Serialize(new { controls=new { x=s } },new JsonSerializerOptions{PropertyNamingPolicy=JsonNamingPolicy.CamelCase}));
            Equal(s,SettingsFileStore.Load(f.PathName).Settings.Controls.X,"boundary JSON roundtrip");
        }
        foreach(var value in new[]{double.NaN,double.PositiveInfinity,.09,50.1,3.14}) {
            Check(!(new SlideControlLRSettings(SlideLeftThresholdDp:value)).IsValid,"invalid left");
            Check(!(new SlideControlLRSettings(SlideRightThresholdDp:value)).IsValid,"invalid right");
            Check(!(new SlideControlLRSettings(SlideUpThresholdDp:value)).IsValid,"invalid up");
        }
        foreach(var s in new[]{new SlideControlLRSettings(TapHoldMs:0),new SlideControlLRSettings(TapHoldMs:201),new SlideControlLRSettings(LongPressMs:49),new SlideControlLRSettings(LongPressMs:2001)}) Check(!s.IsValid,"timing bounds");
    }
    static async Task Save() {
        using var f = new Files();
        var legacyX = new SlideControlLRSettings(8, 6, 4, 30, 500);
        var original = RuntimeSettings.Default with {
            Controls = new() { X = legacyX },
            ModeControl = new(ModeBindingKind.Gamepad, "X"),
            LeftFaceButton = XboxGamepadButtons.X
        };
        var file = new SettingsFileStore(f.PathName);
        var store = new RuntimeSettingsStore(original);
        var vm = new SettingsViewModel(store, file);
        var messages = new List<byte[]>();
        bool diskBeforePublish = false;
        using var channel = new ControlConfigChannel(store, () => new(7, 0, true, IPAddress.Loopback.ToString()),
            (_, bytes) => { diskBeforePublish = SettingsFileStore.Load(f.PathName).Settings == store.Current; messages.Add(bytes); },
            TextWriter.Null);

        vm.BControl.Up.Text = "1.5";
        Check(await vm.SaveAsync() && diskBeforePublish, "editing B saves first, then publishes");
        var saved = SettingsFileStore.Load(f.PathName).Settings;
        Equal(original with { Controls = original.Controls with { B = original.Controls.B with { SlideUpThresholdDp = 1.5 } } },
            saved, "saving B preserves legacy X settings and both hands' Xbox X bindings");
        Check(saved.ModeControl.Selected?.Gamepad.Buttons == XboxGamepadButtons.X, "Xbox X is still a bindable output");
        Equal(2UL, channel.Revision, "one global revision");
        var packet = messages.Single();
        Equal(62, packet.Length, "wire-compatible B and X snapshot");
        Equal((ushort)60, BinaryPrimitives.ReadUInt16LittleEndian(packet.AsSpan(54)), "legacy X threshold preserved on wire");
        await file.FlushAsync();
    }
    static void Recovery() {
        var store=new RuntimeSettingsStore(); var packets=new List<byte[]>(); bool drop=true;
        using var c=new ControlConfigChannel(store,()=>new(7,0,true,IPAddress.Loopback.ToString()),(_,b)=>{if(!drop) packets.Add(b);},TextWriter.Null);
        store.Publish(RuntimeSettings.Default with {Controls=new(){X=new(12,10,2,25,400)}});
        Equal(2UL,c.Revision,"X-only global revision"); drop=false;
        Check(c.Request(new(7,c.Epoch,1),IPAddress.Loopback,0),"request admitted");
        Equal(62,packets[0].Length,"recovered full snapshot"); Equal((ushort)100,BinaryPrimitives.ReadUInt16LittleEndian(packets[0].AsSpan(54)),"latest right10");
        Equal((ushort)7,BinaryPrimitives.ReadUInt16LittleEndian(packets[0].AsSpan(40)),"B retained");
    }
}
