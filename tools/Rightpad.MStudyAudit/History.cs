namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class Screening
{
    private static void AuditPersonal()
    {
        using var tasks=new Rows("history8");
        using var pens=new Rows("pens8");
        foreach(var archive in Archives.OrderBy(a=>a.Round is 3 or 4 or 6))
        foreach(var data in ReadRound(archive))
        {
            string key=$"{archive.Round}-{data.Number:D2}";
            bool confirm=archive.Round is 3 or 4 or 6;
            var path=ConvertPath(data);
            var windows=Windows(path);
            var contacts=path.Select((e,i)=>(e.Kind,i)).Where(t=>t.Kind!=Contact.Move).ToArray();
            Check(contacts.Length==data.Contacts*2,"Invalid contacts");
            foreach(string Id in confirm?ShortList:Field8)
            {
                var trace=Run8(Id,path,out _);
                var events=trace.Events;
                var times=events.Select(e=>e.AtUs).ToArray();
                Point2[] accumulated=new Point2[events.Length+1];
                for(int i=0;i<events.Length;i++) accumulated[i+1]=accumulated[i]+Delta(events[i]);
                Point2 AtTime(long us)
                {
                    int index=Array.BinarySearch(times,us);
                    return accumulated[index>=0?index+1:~index];
                }
                // Fixed offsets from the archived alignment convention. A
                // sensitivity check shifts observation time only, never output.
                int align=Id switch
                {
                    "M0"=>8,"M5-L24"=>20,"C-Z1"=>50,"M-C"=>30,"Z-16"=>34,
                    "M-A"=>25,"M-B"=>28,"M-D"=>33,"M-E"=>37,"Z-12"=>27,"Z-14"=>30,
                    _=>throw new InvalidDataException(Id)
                };
                double? Local(int shift)
                {
                    if(windows.Length<3) return null;
                    Point2 P(int i)=>AtTime(path[i].StampUs+1000L*(align+shift));
                    double sum=0;
                    foreach(var w in windows)
                    {
                        double residual=((P(w.Middle)-P(w.Left))-(P(w.Right)-P(w.Left))*w.Fraction).Dot(w.Normal);
                        sum+=residual*residual;
                    }
                    return Math.Sqrt(sum/windows.Length);
                }
                tasks.Add(new {key,Id,signature=Digest(trace),n=windows.Length,local=Local(0),
                    minus4=Local(-4),plus4=Local(4),trace.Late,trace.Missed,trace.Duplicates,
                    lastLift=Remaining(events,path[^1].ArrivalUs)});
                int cursor=0;
                for(int contact=1;contact<=data.Contacts;contact++)
                {
                    int begin=contacts[contact*2-2].i, end=contacts[contact*2-1].i;
                    Check(path[begin].Kind==Contact.Down && path[end].Kind==Contact.Up,"Contact order");
                    long down=path[begin].ArrivalUs,up=path[end].ArrivalUs;
                    long release=trace.CompletedUs[contact-1];
                    Check(release>=up && (contact==data.Contacts || release<path[contacts[2*contact].i].ArrivalUs),
                        "Incomplete or overlapping releases");
                    int start=cursor;
                    while(cursor<events.Length && times[cursor]<=release) cursor++;
                    var pen=events[start..cursor];
                    Check(pen.All(e=>e.AtUs>=down),"Output between released strokes");
                    var origin=accumulated[start];
                    var points=accumulated[start..(cursor+1)].Select(p=>p-origin).ToArray();
                    var final=points[^1];
                    Point2 target=default;
                    for(int j=begin+1;j<=end;j++)
                        target+=(Position(path[j])-Position(path[j-1]))*Gain8;
                    double err=AxisError(final-target);
                    Check(Id=="C-Z1" || err<1,"Endpoint "+Id+" "+key);
                    int stop=end;
                    while(stop>begin && Position(path[stop])==Position(path[stop-1])) stop--;
                    int trim=stop;
                    while(trim>begin && path[trim].X==path[trim-1].X) trim--;
                    var tail=accumulated[cursor]-AtTime(path[trim].StampUs+align*1000L);
                    pens.Add(new {key,contact,Id,dx=final.X,dy=final.Y,err,
                        px=points.Max(p=>p.X),py=points.Max(p=>p.Y),
                        nx=points.Min(p=>p.X),ny=points.Min(p=>p.Y),
                        wait=(up-path[stop].ArrivalUs)/1000d,tailX=tail.X,tailY=tail.Y,
                        hold=Remaining(pen,path[stop].ArrivalUs),lift=Remaining(pen,up)});
                }
                Check(cursor==events.Length,"Unaccounted output");
            }
        }
    }
}
