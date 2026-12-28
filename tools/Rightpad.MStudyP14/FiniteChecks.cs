namespace Rightpad.Receiver.Tests.MStudy;

internal static partial class PhaseFourteen
{
    private static IEnumerable<(string Name,Input[] Path,HashSet<long>? Miss)> Cases()
    {
        yield return ("still",[D(),U(700)],null);
        yield return ("held",[D(),M(8,2),M(600,3),U(608,3)],null);
        yield return ("up-only",[D(),U(8,4,-2)],null);
        yield return ("gain",[D(),M(8,1),U(16,2) with {Gain=10}],null);
        yield return ("duplicate",[D(),M(8,2),M(8,3),U(12,3)],null);
        yield return ("fallback",[D(),M(3,1),M(5,2) with {StampUs=1000},U(8,3) with {StampUs=500000}],null);
        yield return ("late",[D(),M(4,3),M(32,21) with {ArrivalUs=70000},U(90,21)],null);
        yield return ("fractional",[D(),M(8,-1,2),U(16,-.375f,.625f)],null);
        yield return ("sub-ms",[D(),new(8426,8426,Contact.Move,1.75f,0),
            new(32100,16700,Contact.Move,2.5f,-1),new(32100,24980,Contact.Move,3,-1),
            new(38040,38040,Contact.Up,3,1)],null);
        yield return ("missed",[D(),M(4,2),U(8,3)],[10000,11000,12000]);
        yield return ("rejoin-mapped",[D(),M(4,4,2) with {StampUs=8000},U(5,10,6) with {StampUs=16000},
            D(6,100,100),U(22,101,99)],[23000,24000,25000]);
        foreach (int ms in new[]{5,12,13,24,40})
            yield return ("rejoin-"+ms,[D(),U(4,.125f),D(ms,100,100),U(ms+4,100.875f,101)],null);
        yield return ("triple",[D(),U(4,.25f),D(6,200,40),U(8,200.5f,40),
            D(22,-30,-15),U(26,-29.75f,-14)],null);
        yield return ("cancel",[D(),M(4,10),Cancel(6)],null);
        yield return ("replacement",[D(),M(4,10),D(7,40),U(10,41)],null);
        yield return ("new-run",[D(),M(4,10),D(7,40) with {Run=2},U(10,41) with {Run=2}],null);
        yield return ("cancel-tail",[D(),U(8,10),Cancel(24),D(30,200),U(38,200,1)],null);
        yield return ("switch-tail",[D(),U(8,10),D(24,200) with {Run=2},U(32,200,1) with {Run=2}],null);
        yield return ("fold",[D(),M(8,40,-12),M(160,40,-12),U(168,10,20)],null);
        yield return ("immediate-fold",[D(),M(8,3,-2),U(16,0)],null);
        yield return ("sparse-trim",[D(),M(8,4),M(160,4,.25f),M(345,4,.5f),U(500,4,2.93f)],null);
        yield return ("pressure",Ramp14(1600),null);
    }

    private static object CheckParity()
    {
        List<object> rows=[];
        var z=Candidate.All.Single(c=>c.Id=="Z-16");
        void Run(string name, Input[] path, HashSet<long>? miss)
        {
            var m=Replay14.Play(path,missed:miss);
            var c=Replay14.Play(path,cinematic:true,missed:miss);
            var t=Replay14.Play(path,FirSpec.All[0],missed:miss);
            Same(m,Replay.Play(path,15,missedUs:miss),name+" M0");
            Same(c,Replay.Play(path,15,cinematic:true,missedUs:miss),name+" C-Z1");
            Same(t,z.Play(path,15,miss),name+" Z-16");
            rows.Add(new {name,input=Digest(path),m0=Digest(m),cz=Digest(c),z16=Digest(t)});
        }
        foreach(var (name,path,miss) in Cases()) Run(name,path,miss);
        foreach(var (name,path) in ShortInputs) Run(name,path,null);
        Console.WriteLine($"PASS M0/C-Z1/Z-16 exact replay {rows.Count} inputs each");
        return rows;
    }

    private static object CheckFormula(FirSpec spec)
    {
        var fir=new Finite14(spec);
        var r=spec.SpacingMs/(double)spec.TauMs;
        double a=0,b=0;
        List<double> weights=[];
        for (int t=0;t<=spec.WindowMs;t+=spec.SpacingMs)
        {
            // Independent scalar second-order recurrence, not a velocity update.
            double p=(t==0 ? r*r : 0)+(2-2*r-r*r)*a+(2*r-1)*b;
            weights.Add(p);
            b=a; a=p;
        }
        double sum=weights.Sum();
        var normalized=weights.Select(w=>w/sum).ToArray();
        double error=normalized.Zip(fir.Weights,(x,y)=>Math.Abs(x-y)).Max();
        Check(error<1e-12 && normalized.Length==fir.Weights.Count &&
              Math.Abs(fir.Weights.Sum()-1)<1e-12 && fir.Weights.All(w=>w>=0),spec.Id+" weights");

        double worst=0;
        for (int phase=0;phase<4;phase++)
        {
            fir.Reset();
            double prev=0;
            for (int t=0;t<spec.WindowMs+32;t++)
            {
                int age=t-5-phase;
                var (p,done)=fir.Step(1000L*t,age<0?default(Point2):new Point2(1,-1));
                double expected=normalized.Where((_,i)=>i*spec.SpacingMs<=age).Sum();
                worst=Math.Max(worst,Axis(p-new Point2(expected,-expected)));
                Check(p.X>=prev-1e-12 && p.X<=1 && p.Y==-p.X &&
                    done==(age<0 || age>=spec.WindowMs),spec.Id+" step response");
                if (age>=spec.WindowMs) Check(p==new Point2(1,-1),"constant drift");
                prev=p.X;
            }
        }
        List<Input> line=[D()];
        for (int ms=4;ms<240;ms+=4) line.Add(M(ms,ms*.25f,-ms*.125f));
        line.Add(U(240,60,-30));
        long ageChecks=0;
        var trace=Replay14.Play(line,spec,observe:f=>
        {
            double time=f.AtUs/1000d-8;
            double expected=normalized.Select((w,i)=>w*Math.Clamp(time-i*spec.SpacingMs,0,240)).Sum();
            worst=Math.Max(worst,Axis(f.P-new Point2(3.75,-1.875)*expected));
            if (time>=spec.WindowMs && time<=240)
            {
                Check(Math.Abs(time-f.P.X/3.75-fir.MeanAgeMs)<1e-9,"ramp mean age");
                ageChecks++;
            }
        });
        Check(worst<1e-8 && ageChecks>0 && Total(trace)==new Point2(900,-450) &&
            trace.CompletedUs.Single()==1000L*(248+spec.WindowMs) &&
            trace.Events.All(e=>e.X>=0 && e.Y<=0),spec.Id+" ramp");
        return new {fir.MeanAgeMs,ageChecks,weights=fir.Weights,weightError=error,worst,ramp=Digest(trace)};
    }

    private static object CheckFinite(FirSpec spec)
    {
        var formula=CheckFormula(spec);
        List<object> rows=[];
        Trace Run(string name,Input[] path, HashSet<long>? missed=null)
        {
            string label=spec.Id+" "+name;
            var trace=Replay14.Play(path,spec,missed:missed,observe:f=>
            {
                if (f.Done) Check(f.Released && f.T==f.P && Axis(f.T-f.I)<1,label+" endpoint ledger");
            });
            Same(trace,Replay14.Play(path,spec,missed:missed),label+" repeat");
            Check(trace.Events.Zip(trace.Events.Skip(1)).All(p=>p.First.AtUs<p.Second.AtUs) &&
                trace.Events.All(e=>missed?.Contains(e.AtUs)!=true && (e.X,e.Y)!=(0,0)),label+" output order");
            rows.Add(new {name,input=Digest(path),skippedUs=missed?.Order(),result=Digest(trace),
                total=Total(trace),count=trace.Events.Length,trace.CompletedUs,trace.Missed,trace.Late,
                lastUs=trace.Events.LastOrDefault().AtUs});
            return trace;
        }
        foreach (var (name,path,miss) in Cases())
        {
            var t=Run(name,path,miss);
            void End(double x,double y,int count=1) => Check(Axis(Total(t)-new Point2(x,y))<1 &&
                t.CompletedUs.Length==count,$"{spec.Id} {name} {Total(t)} count={t.CompletedUs.Length}");
            switch(name)
            {
                case "still": End(0,0); Check(t.Events.Length==0,name); break;
                case "held": End(45,0); Check(!t.Events.Any(o=>o.AtUs>(16+spec.WindowMs)*1000&&o.AtUs<600000),name); break;
                case "up-only": End(60,-30); Check(t.CompletedUs.Single()==(16+spec.WindowMs)*1000L,name); break;
                case "gain": End(25,0); break;
                case "duplicate": End(45,0);Check(t.Duplicates==1,name);break;
                case "fallback": End(45,0);break;
                case "late":
                    End(315,0);
                    var early=Replay14.Play([D(),M(4,3),U(90,3)],spec);
                    Check(t.Late>0 && t.Events.Where(o=>o.AtUs<70000).SequenceEqual(
                        early.Events.Where(o=>o.AtUs<70000)),name);break;
                case "fractional": End(-5.625,9.375);break;
                case "sub-ms": End(45,15);Check(t.Late>0,name);break;
                case "missed": End(45,0); Check(t.Missed==3,name);break;
                case "rejoin-mapped": End(165,75); Check(t.Missed==3,name);break;
                case "triple": End(15,15);break;
                case "cancel": End(0,0,0);Check(t.Events.Length==0,name);break;
                case "replacement": case "new-run": End(15,0);break;
                case "cancel-tail": case "switch-tail":
                    Check(t.Events.Any(o=>o.AtUs<24000) && t.Events.Where(o=>o.AtUs>=24000).All(o=>o.X==0)
                        && Total(t).Y==15 && t.CompletedUs.Length==1,name);break;
                case "fold":
                    End(150,300);
                    Check(t.Events.Where(o=>o.AtUs<160000).Sum(o=>o.X)==600 &&
                        t.Events.Any(o=>o.X<0&&o.Y>0),name);break;
                case "immediate-fold":
                    End(0,0);
                    Check(t.Events.Any(o=>o.X>0)&&t.Events.Any(o=>o.X<0),name);break;
                case "sparse-trim":
                    End(60,43.95);
                    Check(t.Events.Where(o=>o.AtUs>=160000).All(o=>o.X==0) &&
                          t.Events.Any(o=>o.Y>0&&o.AtUs<345000),name); break;
                case "pressure":
                    var up=U(320,path[^1].X,path[^1].Y);
                    var abrupt=Run("abrupt",[ ..path[..^2],up]);
                    Check(t.Events.SequenceEqual(abrupt.Events)&&t.Events.All(o=>o.X>=0&&o.Y<=0) &&
                        abrupt.CompletedUs.Single()==(328+spec.WindowMs)*1000L,"pressure release");break;
                default: Check(name.StartsWith("rejoin-"),name); End(15,15);break;
            }
        }
        long bound=(16+spec.WindowMs)*1000L;
        var delayed=Run("missed-end",[D(),U(8,4,-2)],[bound,bound+1000]);
        Check(delayed.CompletedUs.Single()==bound+2000 && Total(delayed)==new Point2(60,-30),"late terminal");
        var separate=Run("separate",[D(),U(4,1),D(200,100,100),U(204,100,101)]);
        Check(separate.CompletedUs.Length==2&&Total(separate)==new Point2(15,15),"separate");
        List<object> shortStrokes=[];
        foreach(var (name,path) in ShortInputs)
        {
            var t=Run(name,path);
            Point2 expected=default;
            for(int i=1;i<path.Length;i++)
                if(path[i].Kind!=Contact.Down) expected+=new Point2(
                    (double)path[i].X-path[i-1].X,(double)path[i].Y-path[i-1].Y)*15;
            Check(t.CompletedUs.Length>0&&Axis(Total(t)-expected)<t.CompletedUs.Length,"short path "+name);
            int first=0,contact=0;
            Check(t.CompletedUs.Length==path.Count(e=>e.Kind==Contact.Up),"unexpected joined strokes "+name);
            foreach(int end in Enumerable.Range(0,path.Length).Where(i=>path[i].Kind==Contact.Up))
            {
                long startUs=path[first].ArrivalUs, endUs=t.CompletedUs[contact++];
                var part=t.Events.Where(e=>e.AtUs>=startUs && e.AtUs<=endUs).ToArray();
                var delta=new Point2(part.Sum(e=>e.X),part.Sum(e=>e.Y));
                var goal=new Point2((double)path[end].X-path[first].X,(double)path[end].Y-path[first].Y)*15;
                Check(Axis(delta-goal)<1 && part.Length>0,"missing short stroke "+name);
                int k=end;
                while(k>first && path[k-1].X==path[end].X) k--;
                // After the full support of the last horizontal change there
                // must still be actual vertical output on the sparse 5-02 leg.
                long tailAt=path[k].StampUs+(8+spec.WindowMs)*1000L;
                var tail=part.Where(e=>e.AtUs>tailAt).ToArray();
                var vertical=new Point2(tail.Sum(e=>e.X),tail.Sum(e=>e.Y));
                if(name=="5-02") Check(k>first && vertical.Y>0 && tail.All(e=>e.X==0),"5-02 trim");
                shortStrokes.Add(new {name,contact,goal,delta,vertical});
                first=end+1;
            }
        }
        Check(shortStrokes.Count==4,"expected four independent short strokes");
        int attempts=0;
        try
        {
            Replay14.Play([D(),U(8,3)],spec,submit:(_,_)=>{if (++attempts==3) throw new IOException("P14 injection");});
            throw new InvalidDataException("No injected failure");
        }
        catch(IOException e) when(e.Message=="P14 injection" && attempts==3) { }
        Check(Total(Run("after-fault",[D(),U(8,0,1)]))==new Point2(0,15),"stale submission");
        Console.WriteLine($"PASS {spec.Id}: formula, ramp, 4 phases, {rows.Count} repeated cases, failure propagation");
        return new {spec,formula,rows,shortStrokes,attempts};
    }
}
