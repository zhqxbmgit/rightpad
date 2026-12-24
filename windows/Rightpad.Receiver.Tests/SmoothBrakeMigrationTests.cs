using System.Runtime.Loader;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using static Rightpad.Receiver.Tests.Program;

namespace Rightpad.Receiver.Tests;

internal static partial class ReceiverTouchModeTests
{
    private static readonly TouchMode[] ProductModes = [TouchMode.SmoothBrake,TouchMode.SteadyFollow,TouchMode.ReducedInertia];
    private static readonly SmoothBrakeParameters Custom = new(220000,20500,12,1.1,1.65,.36,4.5);
    private static JsonObject Read(string path) => JsonNode.Parse(File.ReadAllText(path))!.AsObject();
    private static string[] Backups(string path) =>
        Directory.GetFiles(Path.GetDirectoryName(path)!,Path.GetFileName(path)+".before-smooth-brake-*.bak");

    // The source is never used as a SettingsFileStore destination. Keep all
    // round trips and the old reader's rollback copy in the task evidence.
    internal static async Task<int> UpgradeCopy(string source,string legacy)
    {
        try
        {
            static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
            Equal("37D45EC5A7F66E2444B24F561C694CD5C50F09A93FC8042E028DFBDE0A8D6216",Hash(legacy),"F1 daily reader");
            string dir=Directory.CreateDirectory(Path.Combine(TestPaths.EvidenceDirectory,"upgrade-copy")).FullName;
            string path=Path.Combine(dir,"settings.json");
            File.Copy(source,path);
            string original=Hash(path);
            var before=Read(path);
            var loaded=SettingsFileStore.Load(path);
            Check(loaded.Warning==null && Hash(path)==original && Backups(path).Length==0,"read only");
            Equal(TouchMode.SmoothBrake,loaded.Settings.TouchMode,"migrate");
            Equal(SmoothBrakeParameters.Default,loaded.Settings.SmoothBrake,"no C carryover");
            for(int i=0;i<2;i++)
            {
                var file=new SettingsFileStore(path);
                Check(await file.SaveNowAsync(loaded.Settings),"explicit save");
                await file.FlushAsync();
                Equal(loaded,SettingsFileStore.Load(path),"re-read");
                var after=Read(path);
                Equal("SmoothBrake",after["touchMode"]!.GetValue<string>(),"product mode");
                Equal(7,after["smoothBrake"]!.AsObject().Count,"parameter count");
                after.Remove("smoothBrake");
                after["touchMode"]=before["touchMode"]!.DeepClone();
                foreach(var field in before)
                    Check(JsonNode.DeepEquals(field.Value,after[field.Key]),"unexpected change "+field.Key);
                Check(JsonNode.DeepEquals(before,after),"unexpected added fields");
            }
            string backup=Backups(path).Single();
            Equal(original,Hash(backup),"exact original");
            string restored=Path.Combine(dir,"restored.json");
            File.Copy(backup,restored);
            var old=new AssemblyLoadContext("pre-upgrade").LoadFromAssemblyPath(Path.GetFullPath(legacy));
            var load=old.GetType("Rightpad.Receiver.SettingsFileStore",true)!.GetMethod("Load")!;
            object OldRead(string name)=>load.Invoke(null,[name])!;
            var result=OldRead(restored);
            Equal(OldRead(backup),result,"old read after restore");
            Check(result.GetType().GetField("Item2")!.GetValue(result)==null,"legacy warning");
            var settings=result.GetType().GetField("Item1")!.GetValue(result)!;
            Equal(before["touchMode"]!.GetValue<string>(),settings.GetType().GetProperty("TouchMode")!.GetValue(settings)!.ToString(),"legacy mode");
            Equal(original,Hash(source),"source unchanged");
            Console.WriteLine($"PASS fields={before.Count} original={original} upgraded={Hash(path)} restored={Hash(restored)} legacyMode={before["touchMode"]}");
            return 0;
        }
        catch(Exception e) { Console.WriteLine(e); return 1; }
    }

    private static async Task Migrate()
    {
        foreach(string code in new[]{"M_R1","C_Z1","SteadyFollow","ReducedInertia","missing"})
        {
            using var files=new Files();
            string path=files.PathName;
            var file=new SettingsFileStore(path);
            var initial=RuntimeSettings.Default with {
                SensitivityX=8.5,SensitivityY=12,GameSensitivityX=28,GameSensitivityY=21,AutoSwitchSensitivity=true,
                LeftMoveEnabled=true,LeftDoubleTapIntervalMs=300,ClickHoldMs=33,TapMaxDurationMs=420,
                Cz1=new(20000,30000,90,.25,10000,.02,9),
                ModeControl=new(ModeBindingKind.Keyboard,"G",ModePressBehavior.Toggle)
            };
            Check(await file.SaveNowAsync(initial),"seed fixture");
            var json=Read(path);
            json.Remove("smoothBrake");
            if(code=="missing") json.Remove("touchMode"); else json["touchMode"]=code;
            json["unknown"]="keep";
            json["cz1"]!["legacyExtension"]=7;
            File.WriteAllText(path,json.ToJsonString());
            string bytes=File.ReadAllText(path);
            var expected=initial with { TouchMode=code switch {
                "SteadyFollow"=>TouchMode.SteadyFollow,"ReducedInertia"=>TouchMode.ReducedInertia,_=>TouchMode.SmoothBrake } };
            var (settings,warning)=SettingsFileStore.Load(path);
            Check(warning==null && settings==expected && File.ReadAllText(path)==bytes && Backups(path).Length==0,"legacy "+code);
            Check(await file.SaveNowAsync(settings),"first save");
            string backup=Backups(path).Single();
            Equal(bytes,File.ReadAllText(backup),"exact upgrade backup");
            var saved=Read(path);
            Check(saved["unknown"]!.GetValue<string>()=="keep" && saved["cz1"]!["legacyExtension"]!.GetValue<int>()==7,"extensions");
            foreach(var mode in ProductModes)
            {
                var custom=expected with {TouchMode=mode,SmoothBrake=Custom};
                Check(await file.SaveNowAsync(custom),"save custom "+mode);
                var restart=SettingsFileStore.Load(path);
                Check(restart.Warning==null && restart.Settings==custom,"restart keeps independent values "+mode);
            }
            Equal(backup,Backups(path).Single(),"do not rotate on later saves");
            var broken=Read(path);
            broken["smoothBrake"]!["tauMs"]=7;
            broken["smoothBrake"]!["brake"]="NaN";
            broken["smoothBrake"]!.AsObject().Remove("velocityThreshold");
            File.WriteAllText(path,broken.ToJsonString());
            var repair=SettingsFileStore.Load(path);
            Equal(expected with {TouchMode=TouchMode.ReducedInertia,SmoothBrake=Custom with {TauMs=16,Brake=1.25,VelocityThreshold=2}},
                repair.Settings,"only bad fields replaced");
            Check(repair.Warning?.Contains("制动力度")==true && repair.Warning.Contains("平滑时间"),"specific warning");
            broken["touchMode"]="unknown";
            File.WriteAllText(path,broken.ToJsonString());
            var unknown=SettingsFileStore.Load(path);
            Check(unknown.Settings==repair.Settings with {TouchMode=TouchMode.SmoothBrake} && unknown.Warning!.Contains("触控模式"),"bad mode");
            broken["touchMode"]="C_Z1";
            File.WriteAllText(path,broken.ToJsonString());
            Equal(SmoothBrakeParameters.Default,SettingsFileStore.Load(path).Settings.SmoothBrake,"legacy ignores stale M block");
            broken["touchMode"]="SmoothBrake";
            broken["smoothBrake"]=null;
            File.WriteAllText(path,broken.ToJsonString());
            var bad=SettingsFileStore.Load(path);
            Check(bad.Warning!=null && bad.Settings==initial,"bad block keeps unrelated settings");
            await file.FlushAsync();
        }
    }

    private static async Task SaveSmooth()
    {
        using var files=new Files();
        string path=files.PathName;
        var file=new SettingsFileStore(path);
        var store=new RuntimeSettingsStore();
        var vm=new SettingsViewModel(store,file);
        Check(await file.SaveNowAsync(store.Current),"seed");
        foreach(var old in new[]{TouchMode.M_R1,TouchMode.C_Z1})
            Check(!await vm.SelectTouchModeAsync(old) && !(store.Current with {TouchMode=old}).IsProductValid,"no legacy write");
        vm.SensitivityX.Text="8";
        store.ApplySmoothBrake(Custom);
        store.RequestSmoothBrakeCadence(Cz1Cadence.Hz500);
        var temporary=new SmoothBrakeConfiguration(Custom,Cz1Cadence.Hz500);
        Check(await vm.SelectTouchModeAsync(TouchMode.SteadyFollow),"mode only");
        Equal(temporary,store.RequestedMotion.Smooth,"mode retains temporary");
        Equal(7d,store.Current.SensitivityX,"draft not published");
        Check(await vm.SaveAsync(),"sensitivity only");
        Equal(temporary,store.RequestedMotion.Smooth,"gain retains temporary");
        Equal(SmoothBrakeParameters.Default,SettingsFileStore.Load(path).Settings.SmoothBrake,"gain does not save temporary");
        vm.SensitivityX.Text="9";
        int published=0;
        store.Published+=()=>{ Equal(store.Current,SettingsFileStore.Load(path).Settings,"disk first"); published++; };
        Check(await vm.SaveSmoothBrakeAsync(SmoothBrakeParameters.Default),"explicitly end temporary");
        Equal(SmoothBrakeParameters.Default,store.RequestedMotion.Smooth.Parameters,"same saved value overrides temporary");
        Check(await vm.SaveSmoothBrakeAsync(Custom),"M only");
        Check(published==2 && store.Current.SensitivityX==8 && vm.DraftSettings.SensitivityX==9,"isolate other draft");
        store.ApplySmoothBrake(new(TauMs:19));
        var formal=store.Current;
        var active=store.RequestedMotion;
        string disk=File.ReadAllText(path);
        Directory.CreateDirectory(path+".tmp");
        Check(!await vm.SaveSmoothBrakeAsync(new(TauMs:20)) && file.SaveError!=null,"blocked write");
        Check(!await vm.SelectTouchModeAsync(TouchMode.SmoothBrake),"blocked mode");
        Check(!await vm.SaveSmoothBrakeAsync(new(Brake:double.NaN)),"invalid parameter");
        Directory.Delete(path+".tmp");
        await file.FlushAsync();
        Check(disk==File.ReadAllText(path) && store.Current==formal && vm.CommittedSettings==formal &&
            store.RequestedMotion==active && published==2,"failed save cannot publish or retry");
        Check(!disk.Contains("cadence",StringComparison.OrdinalIgnoreCase),"no frequency key");
        var restart=new RuntimeSettingsStore(SettingsFileStore.Load(path).Settings);
        Equal(new SmoothBrakeConfiguration(Custom,Cz1Cadence.Hz250),restart.RequestedMotion.Smooth,"new process resets only clock and temporary");
    }

    private static async Task SwitchSmooth()
    {
        await using var h=new Harness(TouchMode.SmoothBrake);
        await h.Gui.StartAsync();
        var baseline=SmoothBrakeConfiguration.Default;
        var fast=new SmoothBrakeConfiguration(Custom,Cz1Cadence.Hz500);
        var id=h.R.CaptureSnapshot().RunId;
        await h.Send(PresenceTests.Heartbeat(1));
        await h.Send(PresenceTests.Touch(1,TouchEventType.Down,0));
        await RuntimeTests.Until(()=>h.R.CaptureSnapshot().ActiveTouchSessionId>=0);
        h.Store.RequestSmoothBrakeCadence(Cz1Cadence.Hz500);
        h.Store.ApplySmoothBrake(new(TauMs:32));
        foreach(var mode in new[]{TouchMode.SteadyFollow,TouchMode.ReducedInertia,TouchMode.SmoothBrake})
            Check(await h.Gui.SelectTouchModeAsync(mode),"rapid mode save");
        Check(await h.Gui.Settings.SaveSmoothBrakeAsync(Custom),"save while held");
        Equal((fast,baseline,true),h.R.CaptureSmoothBrakeState()!.Value,"last complete request pending");
        var snap=h.R.CaptureSnapshot();
        Check(snap.PendingTouchMode==null && snap.NativeOutputCadence=="250 Hz" && snap.ActiveMotionTauMs==16,"old chain intact");
        await h.Send(PresenceTests.Touch(1,TouchEventType.Up,1,120,8_000_000));
        await RuntimeTests.Until(()=>h.R.CaptureSmoothBrakeState()?.Pending==false);
        Equal((fast,fast,false),h.R.CaptureSmoothBrakeState()!.Value,"idle switch");
        Equal(120,h.Mouse.Events.Sum(e=>e.X),"old chain finishes once");
        await h.Send(PresenceTests.Heartbeat(2));
        await RuntimeTests.Until(()=>h.R.CaptureSnapshot().Presence?.RunId==2);
        Equal((fast,fast,false),h.R.CaptureSmoothBrakeState()!.Value,"sender restart");
        Equal(id,h.R.CaptureSnapshot().RunId,"same receiver");
        await h.R.StopAsync();
        await h.R.StartAsync();
        Equal((fast,fast,false),h.R.CaptureSmoothBrakeState()!.Value,"process-local 500 Hz survives runtime restart");
        Check(h.R.CaptureSnapshot().NativeOutputCadence=="500 Hz" && h.R.CaptureSnapshot().ActiveMotionTauMs==12,"active after restart");
        Equal(120,h.Mouse.Events.Sum(e=>e.X),"no duplicate move after restart");
    }

    private static async Task Pairwise()
    {
        foreach(var from in ProductModes)
        foreach(var to in ProductModes)
            if(from!=to) await Boundary(from,to);
    }
}
