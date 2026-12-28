using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal record Input(long ArrivalUs,long StampUs,int Kind,float X,float Y,ulong Run=1);
internal record Scenario(string Name,Input[] Path,long[] Skips,long SwitchUs=-1);
internal static class Cases
{
    private sealed record Archive(int Round,string Directory,int Tasks,int Contacts,int Samples,string Sha);
    private static readonly Archive[] Archives =
    [
        new(1,"20261218-160218-912-5b30153a",8,16,801,"9BA4AD4982A5F12D35C6F1F5BF423C6CABC216D3B33C5014E50E07DEAA95AE3E"),
        new(2,"20261218-160254-752-5924d52b",8,12,772,"71FB94C831B028B5F4B05D772BF9D1FC0086F6596758D29FFCCE7934CCC0840E"),
        new(3,"20261218-160734-574-7ccc2e41",8,15,796,"709C00C67E4D8714801BBA9E1F7CA2CD52EE43FDA238CB52AD269EB0955754FC"),
        new(4,"20261218-161519-106-336c7327",8,19,951,"BDF984E52922E31486D54EFEFF539F71F2212940C6DDAC5EF8B4E23ADB4EE5E3"),
        new(5,"20261218-162120-503-02312a38",10,15,760,"142B6446AA44C7E527DC65A68597642625AFF11C72F507C4FF46ACE24250FC27"),
        new(6,"20261218-162636-851-223dac18",18,22,1345,"369B04518EDA1F9990B6157BB56F659BC97FAD32D81F0F79A94EEBDE2BC2CD75")
    ];
    private sealed record Raw(long TimeUs,int X,int Y,string Action,double HostMs);
    private sealed record Scale(double XScale,double YScale,int Width,int Height);

    private sealed record TaskData(string Source,int Number,Scale Screen, Raw[] Touches,int Contacts);

    private static string Digest(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
    private static void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}

    public static void Create(string root,string output)
    {
        using var file=new StreamWriter(new FileStream(output,FileMode.CreateNew));
        int reports=0,tasks=0;
        void Add(Scenario c) => file.WriteLine(JsonSerializer.Serialize(c));
        foreach(var a in Archives)
        {
            var files=Directory.GetFiles(Path.Combine(root,a.Directory),"*.json").Order(StringComparer.Ordinal).Select(File.ReadAllBytes).ToArray();
            Require(files.Length==a.Tasks && Digest(Encoding.ASCII.GetBytes(string.Concat(files.Select(Digest))))==a.Sha,"archive digest "+a.Round);
            var records=files.Select(f=>JsonSerializer.Deserialize<TaskData>(f) ?? throw new InvalidDataException("null archive")).ToArray();
            Require(records.Sum(t=>t.Contacts)==a.Contacts && records.Sum(t=>t.Touches.Length)==a.Samples,"archive counts");
            foreach(var t in records){
                Require(t.Source=="Xiaomi14-cursor-v1"&&t.Screen==new Scale(.01,.01,1200,2670),"wrong phone");
                reports+=t.Touches.Length;tasks++;

                var start=t.Touches[0].TimeUs;
                foreach(int batch in new[]{0,16000})
                {
                    var path=t.Touches.Select(t=>{
                        var u=t.TimeUs-start;
                        int kind=t.Action switch{"Down"=>0,"Move"=>1,"Up"=>2,_=>throw new InvalidDataException()};
                        return new Input(batch==0?u:(u+batch-1)/batch*batch,u,kind,(float)(t.X*.01),(float)(t.Y*.01));
                    }).ToArray();
                    Require(path[^1].Kind==2 && path.Count(p=>p.Kind==0)==t.Contacts,"contacts");
                    Add(new($"mi-{a.Round}-{t.Number:00}-{batch}",path,[]));
                }
            }
        }
        Require(tasks==60 && reports==5425,"archive totals");
        foreach(string name in new[]{"scale","slow","pan","turn","diagonal","hold","lift","tap","rejoin","late","stall","cancel","run","switch-held","switch-tail"})
        {
            List<Input> v=[new(0,0,0,0,0)];
            if(name=="scale")v.Add(new(8000,8000,2,11,-7));
            else
            {
                float x=0,y=0;
                for(int k=1;k<=120;k++)
                {
                    long t=k*8000;
                    x+=name switch {
                        "slow"=>.021f,"turn" when k>60=>-4,"diagonal" when k>60=>-2,
                        "hold" when k>32=>0,"lift" or "turn"=>4.8f,_=>1.4f};
                    y+=name=="diagonal"?(k<=60?-1:3):0;
                    v.Add(new(t,t,1,x,y));
                }
                long up=name=="hold"?3_400_000:968000;
                v.Add(new(up,up,2,x,y));
                if(name is "tap" or "rejoin" or "cancel" or "run" or "switch-held" or "switch-tail")
                {
                    if(name=="cancel")v.Add(new(up+8000,up+8000,3,0,0));
                    long again=up+(name.StartsWith("switch")?600000:24000);
                    ulong run=name=="run"?2UL:1UL;
                    v.Add(new(again,again,0,211,142,run));
                    if(name!="tap")v.Add(new(again+8000,again+8000,1,214,140,run));
                    v.Add(new(again+24000,again+24000,2,name=="tap"?211:214,name=="tap"?142:140,run));
                }
            }
            var misses=name switch{
                "late"=>Enumerable.Range(0,17).Select(i=>440000L+1000*i).ToArray(),
                "stall"=>Enumerable.Range(0,270).Select(i=>440000L+1000*i).ToArray(),
                _=>Array.Empty<long>()};
            Add(new(name,v.ToArray(),misses,name=="switch-held"?321000:name=="switch-tail"?980000:-1));
        }
    }
}
