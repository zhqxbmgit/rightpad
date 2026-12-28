#if CANDIDATE
using System.Reflection;
using System.Runtime.Loader;
using Rightpad.Receiver;

internal static class Candidate
{
    public static void Compare(string f1,string r14,string output,string input,string dir,
        Action<string,string,string,string,int,string?> replay)
    {
        string daily="20261223-dualgain-04";
        string Baseline(string source,string file)=>Path.Combine(f1,"baseline",source,file);
        EqualRows(Baseline(daily,"layer.csv"),Path.Combine(output,"layer.csv"));
        foreach(var mode in new[]{"03","01","M"})
        foreach(int gain in mode=="M"?new[]{10,15}:new[]{10,15,30})
        {
            bool light=mode=="M";
            string source=light?(gain==10?"20261224-mtrial-r16":"20261224-mtrial-r15"):daily;
            string prefix=$"{mode}-{gain}";
            string folder=Path.Combine(output,prefix);
            Directory.CreateDirectory(folder);
            replay(dir,Path.Combine(input,"cases.jsonl"),folder,mode,gain,
                light?Path.Combine(f1,"sealed",source):null);
            foreach(string suffix in new[]{".csv","-steps.csv"})
            {
                string name=prefix+suffix;
                int initialization=light && suffix=="-steps.csv" ? (gain==10?1:2) : 0;
                EqualRows(Baseline(source,name),Path.Combine(folder,name),initialization);
            }
        }
        Protection(r14);
#if !LEGACY_F2
        foreach(int gain in new[]{10,15})
        {
            string folder=Path.Combine(output,"M500-"+gain);
            Directory.CreateDirectory(folder);
            replay(dir,Path.Combine(input,"cases.jsonl"),folder,"M500",gain,null);
        }
#endif
    }

    // r15 selected C then A, r16 selected A. Each experimental selector
    // cleared an empty motion before DOWN. Validate the exact prefix on the
    // archived side. All candidate events and later resets are mandatory.
    static void EqualRows(string expected,string actual,int initialization=0)
    {
        using var a=File.ReadLines(expected).GetEnumerator();
        using var b=File.ReadLines(actual).GetEnumerator();
        string? previous=null;
        int rows=0,skipped=0;
        while(a.MoveNext())
        {
            string id=a.Current.Split(',',2)[0];
            if(initialization>0 && rows>0 && id!=previous)
            {
                for(int i=0;i<initialization;i++)
                {
                    if(a.Current!=$"{id},0,Reset,0,0,0,0,0,0" || !a.MoveNext())
                        throw new InvalidDataException("Unexpected archive prefix "+id);
                    skipped++;
                }
            }
            previous=id;
            rows++;
            if(!b.MoveNext() || a.Current!=b.Current)
                throw new InvalidDataException($"{actual} row {rows} expected [{a.Current}] actual [{b.Current}]");
        }
        if(b.MoveNext() || skipped!=133*initialization)throw new InvalidDataException("Extra data or prefix "+actual);
        Console.WriteLine($"MATCH {Path.GetFileName(actual)} rows={rows-1} pre-DOWN archive resets={skipped}");
    }

    // r14 P uses 20 ms. Compare both continuous position and every integer
    // output against that engine with extra resistance turned off.
    static void Protection(string file)
    {
        var old=new AssemblyLoadContext("r14").LoadFromAssemblyPath(file);
        var type=old.GetType("Rightpad.Receiver.ZhqTrackpadDynamics",true)!;
        var reference=old.GetType("Rightpad.Receiver.ResampledMotion",true)!
            .GetField("ReferenceC",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!;
        var configure=type.GetMethods().Single(m=>m.Name=="Configure" && m.GetParameters().Length==1);
        var select=type.GetMethod("SelectBrake",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var group=Enum.Parse(select.GetParameters()[0].ParameterType,"P");
        var finish=type.GetMethod("FinishRelease",BindingFlags.NonPublic|BindingFlags.Instance)!;
        int paths=0,steps=0;
        foreach(int sign in new[]{-1,1})
        foreach(int speed in new[]{1,4,12,32,56})
        foreach(int lift in new[]{41,50,180})
        {
            var engine=Activator.CreateInstance(type)!;
            configure.Invoke(engine,[reference]);
            select.Invoke(engine,[group]);
            type.GetMethod("Down")!.Invoke(engine,null);
#if LEGACY_F2
            var d=new SmoothBrakeDynamics(20,1);
#else
            var d=new SmoothBrakeDynamics(new(new(TauMs:20,Brake:1),Cz1Cadence.Hz250));
#endif
            int remaining=16;
            for(int i=1;i<=lift+200;i++)
            {
                double x=sign*speed*Math.Min(40,i),y=-sign*speed*Math.Min(32,i)*.5;
                bool done=false;
                if(i>=lift)
                {
                    if(i==lift)d.Lift(i*4000);
                    object[] p=[x,y,remaining];
                    done=(bool)finish.Invoke(engine,p)!;
                    remaining=(int)p[2];
                }
                else
                {
                    type.GetMethod("SetTarget")!.Invoke(engine,[x,y]);
                    type.GetMethod("Step")!.Invoke(engine,null);
                }
                bool stopped=d.Step(i*4000,x,y,x,y);
                var delta=((int X,int Y))type.GetMethod("IntegerDelta")!.Invoke(engine,null)!;
                if(done!=stopped || d.Delta()!=delta || !d.Position.Equals(type.GetProperty("Position")!.GetValue(engine)))
                    throw new InvalidDataException($"r14 P mismatch {sign}/{speed}/{lift} step {i}");
                d.Commit(delta.X,delta.Y);
                type.GetMethod("Commit")!.Invoke(engine,[delta.X,delta.Y]);
                steps++;
                if(done){paths++;break;}
            }
        }
        if(paths!=30)throw new InvalidDataException("release did not finish");
        Console.WriteLine($"MATCH r14 P 20ms brake=1 paths={paths} steps={steps}");
    }
}
#endif
